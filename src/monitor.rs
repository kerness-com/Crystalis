use std::{collections::HashMap,mem::{size_of,zeroed},ptr::null_mut};
use windows_sys::Win32::{Foundation::*,Security::*,System::{Diagnostics::ToolHelp::*,ProcessStatus::*,Threading::*,SystemInformation::*,Performance::*}};
pub type Key=(u32,u64);
#[derive(Clone,Default)]
pub struct Row{pub key:Key,pub parent:u32,pub name:String,pub mem:u64,pub cpu:Option<f32>,pub gpu:Option<f32>,pub threads:u32}
#[derive(Default)]
pub struct Snapshot {pub rows:Vec<Row>,pub cpu:Option<f32>,pub gpu:Option<f32>,pub ram:f32,pub total:u64}
struct Handle(HANDLE);
impl Drop for Handle{fn drop(&mut self){unsafe{CloseHandle(self.0);}}}
fn time(t:FILETIME)->u64{(t.dwHighDateTime as u64)<<32|t.dwLowDateTime as u64}
unsafe fn identity(h:HANDLE)->Option<(Vec<u8>,u32)>{
let mut token=null_mut();
if OpenProcessToken(h,TOKEN_QUERY,&mut token)==0{return None}
let token=Handle(token);
let mut buf=[0usize;128];let mut n=0;
let mut session=0u32;
if GetTokenInformation(token.0,TokenUser,buf.as_mut_ptr().cast(),size_of::<[usize;128]>() as _,&mut n)==0||GetTokenInformation(token.0,TokenSessionId,(&mut session as *mut u32).cast(),4,&mut n)==0{return None}
let sid=(*(buf.as_ptr() as *const TOKEN_USER)).User.Sid;
Some((std::slice::from_raw_parts(sid.cast::<u8>(),GetLengthSid(sid) as usize).to_vec(),session))
}
unsafe fn inspect(pid:u32,access:u32,owner:&(Vec<u8>,u32))->Option<(Handle,u64,u64)>{
if pid<=4||pid==std::process::id(){return None}
let p=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION|access,0,pid);
if p.is_null(){return None}
let h=Handle(p);
let mut critical=0;
if IsProcessCritical(p,&mut critical)==0||critical!=0||identity(p)?.ne(owner){return None}
let mut t:[FILETIME;4]=zeroed();
if GetProcessTimes(p,&mut t[0],&mut t[1],&mut t[2],&mut t[3])==0{return None}
Some((h,time(t[0]),time(t[2])+time(t[3])))
}
pub fn stop(key:Key)->bool{unsafe{
identity(GetCurrentProcess()).and_then(|owner|inspect(key.0,PROCESS_TERMINATE,&owner)).is_some_and(|(h,start,_)|start==key.1&&TerminateProcess(h.0,1)!=0)
}}
#[derive(Default)]
pub struct Monitor{query:isize,counter:isize,last:(u64,u64),prev:HashMap<Key,u64>}
impl Drop for Monitor{fn drop(&mut self){unsafe{if self.query!=0{PdhCloseQuery(self.query);}}}}
impl Monitor{
unsafe fn gpu(&mut self)->Option<(f32,HashMap<u32,f32>)>{
if self.query==0{
let path:Vec<_>=r"\GPU Engine(*)\Utilization Percentage".encode_utf16().chain([0]).collect();
if PdhOpenQueryW(null_mut(),0,&mut self.query)!=0||PdhAddEnglishCounterW(self.query,path.as_ptr(),0,&mut self.counter)!=0{return None}
}
if self.counter==0||PdhCollectQueryData(self.query)!=0{return None}
let(mut bytes,mut count)=(0,0);
PdhGetFormattedCounterArrayW(self.counter,PDH_FMT_DOUBLE,&mut bytes,&mut count,null_mut());
if bytes==0{return None}
let mut data=vec![0u64;(bytes as usize).div_ceil(8)];
let items=data.as_mut_ptr().cast::<PDH_FMT_COUNTERVALUE_ITEM_W>();
if PdhGetFormattedCounterArrayW(self.counter,PDH_FMT_DOUBLE,&mut bytes,&mut count,items)!=0{return None}
let mut engines=HashMap::new();let mut processes=HashMap::<u32,f32>::new();
for item in std::slice::from_raw_parts(items,count as usize){
if item.FmtValue.CStatus>1||item.szName.is_null(){continue}
let v=item.FmtValue.Anonymous.doubleValue as f32;
if !v.is_finite(){continue}
let mut len=0;while *item.szName.add(len)!=0{len+=1}
let name=String::from_utf16_lossy(std::slice::from_raw_parts(item.szName,len));
if let Some((pid,engine))=name.strip_prefix("pid_").and_then(|s|s.split_once('_')){
if let Ok(pid)=pid.parse::<u32>(){
*engines.entry(engine.to_owned()).or_insert(0f32)+=v;
let entry=processes.entry(pid).or_default();*entry=entry.max(v).min(100.);
}}
}
Some((engines.into_values().reduce(f32::max)?.min(100.),processes))
}
pub fn read(&mut self)->Snapshot{unsafe{
let mut s=Snapshot::default();
let mut ram:MEMORYSTATUSEX=zeroed();ram.dwLength=size_of::<MEMORYSTATUSEX>() as _;
if GlobalMemoryStatusEx(&mut ram)!=0{s.ram=ram.dwMemoryLoad as f32;s.total=ram.ullTotalPhys}
let mut t:[FILETIME;3]=zeroed();
if GetSystemTimes(&mut t[0],&mut t[1],&mut t[2])==0{return s}
let total=time(t[1])+time(t[2]);let dt=total.saturating_sub(self.last.0);
if self.last.0>0&&dt>0{s.cpu=Some((100.-100.*time(t[0]).saturating_sub(self.last.1) as f32/dt as f32).clamp(0.,100.))}
self.last=(total,time(t[0]));
let gpu=self.gpu();s.gpu=gpu.as_ref().map(|g|g.0);
let Some(owner)=identity(GetCurrentProcess()) else{return s};
let snap=CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS,0);
if snap==INVALID_HANDLE_VALUE{return s}
let _snap=Handle(snap);
let mut e:PROCESSENTRY32W=zeroed();e.dwSize=size_of::<PROCESSENTRY32W>() as _;
let mut ok=Process32FirstW(snap,&mut e);
let mut next=HashMap::new();
while ok!=0{
let pid=e.th32ProcessID;let parent=e.th32ParentProcessID;let threads=e.cntThreads;
let name=String::from_utf16_lossy(e.szExe.split(|c|*c==0).next().unwrap()).trim_end_matches(".exe").to_owned();
ok=Process32NextW(snap,&mut e);
if include_str!("protected.txt").lines().any(|n|n.eq_ignore_ascii_case(&name)){continue}
let Some((h,start,ticks))=inspect(pid,0,&owner) else{continue};
let key=(pid,start);
let mut m:PROCESS_MEMORY_COUNTERS=zeroed();
if K32GetProcessMemoryInfo(h.0,&mut m,size_of::<PROCESS_MEMORY_COUNTERS>() as _)==0{continue}
next.insert(key,ticks);
s.rows.push(Row{key,parent,name,threads,mem:m.WorkingSetSize as u64,cpu:self.prev.get(&key).filter(|_|dt>0).map(|p|(100.*ticks.saturating_sub(*p) as f32/dt as f32).min(100.)),gpu:gpu.as_ref().map(|g|g.1.get(&pid).copied().unwrap_or(0.))});
}
self.prev=next;s
}}
}
pub fn groups(rows:&[Row])->Vec<Vec<usize>>{
let ids:HashMap<_,_>=rows.iter().enumerate().map(|(i,r)|(r.key.0,i)).collect();
let mut groups=HashMap::new();
for (i,r) in rows.iter().enumerate(){
let mut root=i;
while let Some(&p)=ids.get(&rows[root].parent){
if rows[p].key.1>=rows[root].key.1{break}
root=p;
}
let group=groups.entry(root).or_insert_with(||vec![root]);
if i!=root{group.push(i)}
}
groups.into_values().collect()
}

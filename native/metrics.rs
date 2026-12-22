use core::mem::{size_of, MaybeUninit};

#[repr(C)]
pub struct Metrics {
    started: u64,
    cpu: u64,
    working_set: usize,
}

#[repr(C)]
struct MemoryCounters {
    size: u32,
    faults: u32,
    peak: usize,
    working_set: usize,
    quotas_and_pagefile: [usize; 6],
}

// TOKEN_USER followed by a SID with up to 15 subauthorities (SECURITY_MAX_SID_SIZE).
#[repr(C)]
struct UserBuffer {
    sid: *const u8,
    attributes: u32,
    padding: u32,
    storage: [u8; 68],
}

#[link(name = "advapi32", kind = "raw-dylib")]
unsafe extern "system" {
    fn OpenProcessToken(process: isize, access: u32, token: *mut isize) -> i32;
    fn GetTokenInformation(token: isize, class: u32, info: *mut UserBuffer, size: u32, used: *mut u32) -> i32;
    fn GetLengthSid(sid: *const u8) -> u32;
    fn EqualSid(left: *const u8, right: *const u8) -> i32;
}

#[link(name = "kernel32", kind = "raw-dylib")]
unsafe extern "system" {
    fn GetProcessTimes(process: isize, start: *mut u64, end: *mut u64, kernel: *mut u64, user: *mut u64) -> i32;
    fn K32GetProcessMemoryInfo(process: isize, counters: *mut MemoryCounters, size: u32) -> i32;
}

// The caller supplies a borrowed process handle and a pinned binary SecurityIdentifier.
// This entry point only reads metrics. It never acquires termination rights.
#[unsafe(no_mangle)]
pub unsafe extern "system" fn read_metrics(
    process: isize, owner: *const u8, length: u32, output: *mut Metrics, stride: u32,
) -> i32 {
    if owner.is_null() || !(8..=68).contains(&length) || output.is_null() ||
        !output.is_aligned() || stride as usize != size_of::<Metrics>() { return 0; }

    let mut token = 0;
    if unsafe { OpenProcessToken(process, 8, &mut token) } == 0 { return 0; }
    let token = super::OwnedHandle(token);
    let mut info = MaybeUninit::<UserBuffer>::uninit();
    let mut used = 0;
    // On success the SID pointer refers to data inside info, valid until this call returns.
    unsafe {
        if GetTokenInformation(token.0, 1, info.as_mut_ptr(), size_of::<UserBuffer>() as u32, &mut used) == 0 {
            return 0;
        }
        let sid = (*info.as_ptr()).sid;
        if sid.is_null() || GetLengthSid(sid) != length || EqualSid(sid, owner) == 0 { return 0; }
    }
    let (mut started, mut end, mut kernel, mut user) = (0, 0, 0, 0);
    let mut memory = MaybeUninit::<MemoryCounters>::uninit();
    unsafe {
        if GetProcessTimes(process, &mut started, &mut end, &mut kernel, &mut user) == 0 || end != 0 ||
            K32GetProcessMemoryInfo(process, memory.as_mut_ptr(), size_of::<MemoryCounters>() as u32) == 0 {
            return 0;
        }
        output.write(Metrics {
            started, cpu: kernel.saturating_add(user), working_set: (*memory.as_ptr()).working_set,
        });
    }
    1
}

#[repr(C)]
struct MemoryStatus {
    size: u32,
    load: u32,
    total: u64,
    remaining_fields: [u64; 6],
}

#[repr(C)]
pub struct SystemSample {
    idle: u64,
    total: u64,
    physical: u64,
    ram: u32,
    valid: u32,
}

#[link(name = "kernel32", kind = "raw-dylib")]
unsafe extern "system" {
    fn GetSystemTimes(idle: *mut u64, kernel: *mut u64, user: *mut u64) -> i32;
    fn GlobalMemoryStatusEx(status: *mut MemoryStatus) -> i32;
}

// The two counters can fail independently. Bit 0 indicates CPU times, bit 1 memory.
#[unsafe(no_mangle)]
pub unsafe extern "system" fn read_system(out: *mut SystemSample, stride: u32) {
    if out.is_null() || !out.is_aligned() || stride as usize != size_of::<SystemSample>() { return; }
    let (mut idle, mut kernel, mut user) = (0, 0, 0);
    let mut memory = MemoryStatus {
        size: size_of::<MemoryStatus>() as u32, load: 0, total: 0, remaining_fields: [0; 6],
    };
    let cpu_ok = unsafe { GetSystemTimes(&mut idle, &mut kernel, &mut user) } != 0;
    let ram_ok = unsafe { GlobalMemoryStatusEx(&mut memory) } != 0 && memory.total > 0;
    unsafe {
        out.write(SystemSample {
            idle, total: kernel.saturating_add(user), physical: memory.total, ram: memory.load,
            valid: cpu_ok as u32 | ((ram_ok as u32) << 1),
        });
    }
}

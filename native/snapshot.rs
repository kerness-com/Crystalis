#![no_std]
mod metrics;
use core::{mem::size_of, panic::PanicInfo};

#[panic_handler]
fn panic(_: &PanicInfo) -> ! { unsafe { core::arch::asm!("ud2", options(noreturn)) } }

#[repr(C)]
pub struct Entry {
    size: u32, usage: u32, pid: u32, heap: usize, module: u32,
    threads: u32, parent: u32, priority: i32, flags: u32, name: [u16; 260],
}

#[link(name = "kernel32", kind = "raw-dylib")]
unsafe extern "system" {
    fn CreateToolhelp32Snapshot(flags: u32, id: u32) -> isize;
    fn Process32FirstW(handle: isize, entry: *mut Entry) -> i32;
    fn Process32NextW(handle: isize, entry: *mut Entry) -> i32;

    fn GetLastError() -> u32;
    fn CloseHandle(handle: isize) -> i32;
}

struct OwnedHandle(isize);
impl Drop for OwnedHandle {
    fn drop(&mut self) { unsafe { CloseHandle(self.0); } }
}

// Caller pins capacity initialized records for this synchronous call.
// Nonnegative result is a count. Negative results are Win32 errors.
#[unsafe(no_mangle)]
pub unsafe extern "system" fn collect(out: *mut Entry, capacity: u32, stride: u32) -> i32 {
    if out.is_null() || !out.is_aligned() || stride as usize != size_of::<Entry>() ||
        capacity == 0 || capacity > 1_048_576 { return -87; }
    let entries = unsafe { core::slice::from_raw_parts_mut(out, capacity as usize) };
    let raw = unsafe { CreateToolhelp32Snapshot(2, 0) };
    if raw == -1 { return -(unsafe { GetLastError() } as i32); }
    let handle = OwnedHandle(raw);
    let mut first = true;
    let mut count = 0;
    for slot in entries {
        loop {
            slot.size = stride;
            let ok = unsafe {
                if first { Process32FirstW(handle.0, slot) } else { Process32NextW(handle.0, slot) }
            };
            first = false;
            if ok == 0 {
                let error = unsafe { GetLastError() };
                return if error == 18 { count } else { -(error as i32) };
            }

            if slot.pid > 4 {
                count += 1;
                break;
            }
        }
    }
    -122
}



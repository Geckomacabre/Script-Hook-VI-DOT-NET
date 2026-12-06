//! ScriptHookVIDotNet.asi: Script Hook VI .NET's native side. Script Hook VI loads it like any
//! plugin; on its own thread (never under the loader lock, never on the title's thread) it starts
//! .NET 8 through hostfxr with `dotnet\ScriptHookVIDotNet.runtimeconfig.json` next to this file,
//! loads `dotnet\ScriptHookVIDotNet.dll` and calls `GTA.Host.Init(dir)`. Everything
//! else (scripts, ticks, natives) is managed.
//!
//! The runtime is found through `DOTNET_ROOT`, else `%ProgramFiles%\dotnet` (host\fxr\<newest>).
#![allow(non_snake_case, clippy::missing_safety_doc)]

use std::ffi::c_void;
use std::path::{Path, PathBuf};

use windows_sys::Win32::System::LibraryLoader::{GetModuleFileNameW, GetModuleHandleA, GetProcAddress, LoadLibraryW};

fn wide(p: &Path) -> Vec<u16> {
    use std::os::windows::ffi::OsStrExt;
    p.as_os_str().encode_wide().chain(Some(0)).collect()
}

fn wstr(s: &str) -> Vec<u16> {
    s.encode_utf16().chain(Some(0)).collect()
}

/// A line in ScriptHookVI.log, through Script Hook VI's own export.
fn log(s: &str) {
    // SAFETY: ScriptHookVI.dll is loaded (it loaded us); shviLog takes a NUL-terminated string.
    unsafe {
        let m = GetModuleHandleA(c"ScriptHookVI.dll".as_ptr().cast());
        if let Some(f) = GetProcAddress(m, c"shviLog".as_ptr().cast()) {
            let f: unsafe extern "C" fn(*const u8) = std::mem::transmute(f);
            let mut b = format!(".NET host: {s}").into_bytes();
            b.push(0);
            f(b.as_ptr());
        }
    }
}

fn hostfxr_path() -> Option<PathBuf> {
    let root = std::env::var_os("DOTNET_ROOT")
        .map(PathBuf::from)
        .unwrap_or_else(|| PathBuf::from(std::env::var_os("ProgramFiles").unwrap_or_else(|| "C:\\Program Files".into())).join("dotnet"));
    let fxr = root.join("host").join("fxr");
    let version = |p: &Path| -> Vec<u64> {
        p.file_name().and_then(|n| n.to_str()).unwrap_or("").split(['.', '-']).map(|x| x.parse().unwrap_or(0)).collect()
    };
    let newest = std::fs::read_dir(&fxr).ok()?.flatten().map(|e| e.path()).filter(|p| p.join("hostfxr.dll").exists()).max_by_key(|p| version(p))?;
    Some(newest.join("hostfxr.dll"))
}

type InitForConfig = unsafe extern "C" fn(*const u16, *const c_void, *mut *mut c_void) -> i32;
type GetDelegate = unsafe extern "C" fn(*mut c_void, i32, *mut *mut c_void) -> i32;
type LoadAndGet = unsafe extern "system" fn(*const u16, *const u16, *const u16, *const u16, *mut c_void, *mut *mut c_void) -> i32;
const HDT_LOAD_ASSEMBLY_AND_GET_FUNCTION_POINTER: i32 = 5;
const UNMANAGEDCALLERSONLY_METHOD: *const u16 = usize::MAX as *const u16;

fn start(dir: PathBuf) {
    let managed = dir.join("dotnet");
    let (config, assembly) = (managed.join("ScriptHookVIDotNet.runtimeconfig.json"), managed.join("ScriptHookVIDotNet.dll"));
    if !assembly.exists() {
        log(&format!("no {}: Script Hook VI .NET not started", assembly.display()));
        return;
    }
    let Some(fxr) = hostfxr_path() else {
        log("no .NET runtime found (DOTNET_ROOT or Program Files\\dotnet\\host\\fxr): install the .NET 8 Desktop Runtime");
        return;
    };
    // SAFETY: hostfxr's documented exports and calling sequence.
    unsafe {
        let m = LoadLibraryW(wide(&fxr).as_ptr());
        if m.is_null() {
            log(&format!("{} not loaded", fxr.display()));
            return;
        }
        let (Some(init), Some(get)) = (
            GetProcAddress(m, c"hostfxr_initialize_for_runtime_config".as_ptr().cast()),
            GetProcAddress(m, c"hostfxr_get_runtime_delegate".as_ptr().cast()),
        ) else {
            log("hostfxr lacks its exports");
            return;
        };
        let (init, get): (InitForConfig, GetDelegate) = (std::mem::transmute(init), std::mem::transmute(get));
        let mut handle = std::ptr::null_mut();
        let rc = init(wide(&config).as_ptr(), std::ptr::null(), &mut handle);
        if !(0..=2).contains(&rc) || handle.is_null() {
            log(&format!("runtime not started ({rc:#x}); is the .NET 8 Desktop Runtime installed?"));
            return;
        }
        let mut load = std::ptr::null_mut();
        let rc = get(handle, HDT_LOAD_ASSEMBLY_AND_GET_FUNCTION_POINTER, &mut load);
        if rc != 0 || load.is_null() {
            log(&format!("no load delegate ({rc:#x})"));
            return;
        }
        let load: LoadAndGet = std::mem::transmute(load);
        let mut entry = std::ptr::null_mut();
        let rc = load(
            wide(&assembly).as_ptr(),
            wstr("GTA.Host, ScriptHookVIDotNet").as_ptr(),
            wstr("Init").as_ptr(),
            UNMANAGEDCALLERSONLY_METHOD,
            std::ptr::null_mut(),
            &mut entry,
        );
        if rc != 0 || entry.is_null() {
            log(&format!("Host.Init not found ({rc:#x})"));
            return;
        }
        let entry: unsafe extern "system" fn(*const u16) -> i32 = std::mem::transmute(entry);
        log(&format!("runtime started ({}); handing over", fxr.parent().and_then(|p| p.file_name()).and_then(|n| n.to_str()).unwrap_or("?")));
        let rc = entry(wide(&dir).as_ptr());
        if rc != 0 {
            log(&format!("Host.Init returned {rc}"));
        }
    }
}

#[unsafe(no_mangle)]
pub unsafe extern "system" fn DllMain(module: *mut c_void, reason: u32, _: *mut c_void) -> i32 {
    if reason == 1 {
        let mut buf = [0u16; 1024];
        // SAFETY: our module, a buffer of its length.
        let n = unsafe { GetModuleFileNameW(module, buf.as_mut_ptr(), buf.len() as u32) } as usize;
        let path = PathBuf::from(String::from_utf16_lossy(&buf[..n]));
        // The .asi may sit in scripts\ or next to ScriptHookVI.dll; the managed files are in <root>\dotnet.
        let mut dir = path.parent().map(PathBuf::from).unwrap_or_default();
        if !dir.join("dotnet").exists() && dir.file_name().is_some_and(|n| n.eq_ignore_ascii_case("scripts")) {
            dir.pop();
        }
        let _ = std::thread::Builder::new().name("shvi-dotnet-start".into()).spawn(move || start(dir));
    }
    1
}

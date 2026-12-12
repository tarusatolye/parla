use super::{DisplayInfo, DisplayMode};
use core_foundation_sys::base::{kCFAllocatorDefault, CFRelease, CFTypeRef};
use core_foundation_sys::dictionary::{
    CFDictionaryGetCount, CFDictionaryGetKeysAndValues, CFDictionaryGetValue, CFDictionaryRef,
};
use core_foundation_sys::string::{
    kCFStringEncodingUTF8, CFStringCreateWithCString, CFStringGetCString, CFStringRef,
};
use std::collections::HashMap;
use std::ffi::{c_char, c_void, CStr, CString};
use std::process::Command;
use std::sync::{Arc, Mutex, OnceLock};
use std::thread::sleep;
use std::time::Duration;

type IoService = u32;
type IoReturn = i32;
const K_IO_RETURN_SUCCESS: IoReturn = 0;

#[link(name = "IOKit", kind = "framework")]
extern "C" {
    fn IOServiceMatching(name: *const c_char) -> *mut c_void;
    fn IOServiceGetMatchingServices(main_port: u32, matching: *mut c_void, iter: *mut u32) -> i32;
    fn IOIteratorNext(iter: u32) -> IoService;
    fn IOObjectRelease(obj: u32) -> i32;
    fn IORegistryEntryCreateCFProperty(
        entry: IoService,
        key: CFStringRef,
        alloc: CFAllocatorRef,
        options: u32,
    ) -> CFTypeRef;
    fn IOAVServiceCreateWithService(
        alloc: core_foundation_sys::base::CFAllocatorRef,
        service: IoService,
    ) -> CFTypeRef;
    fn IOAVServiceReadI2C(
        svc: CFTypeRef,
        chip: u32,
        offset: u32,
        out: *mut c_void,
        size: u32,
    ) -> IoReturn;
    fn IOAVServiceWriteI2C(
        svc: CFTypeRef,
        chip: u32,
        offset: u32,
        input: *const c_void,
        size: u32,
    ) -> IoReturn;
}

use core_foundation_sys::base::CFAllocatorRef;

#[link(name = "CoreGraphics", kind = "framework")]
extern "C" {
    fn CGGetOnlineDisplayList(max: u32, ids: *mut u32, count: *mut u32) -> i32;
    fn CGDisplayIsBuiltin(id: u32) -> u32;
    fn CGDisplayVendorNumber(id: u32) -> u32;
    fn CGDisplayModelNumber(id: u32) -> u32;
    fn CGDisplaySerialNumber(id: u32) -> u32;
    fn CGSetDisplayTransferByTable(
        id: u32,
        n: u32,
        r: *const f32,
        g: *const f32,
        b: *const f32,
    ) -> i32;
    fn CGDisplayRestoreColorSyncSettings();
}

static SOFT_STATE: OnceLock<Mutex<HashMap<String, (i32, i32, i32)>>> = OnceLock::new();

fn soft_map() -> &'static Mutex<HashMap<String, (i32, i32, i32)>> {
    SOFT_STATE.get_or_init(|| Mutex::new(HashMap::new()))
}

fn cfstr(s: &str) -> CFStringRef {
    let c = CString::new(s).unwrap();
    unsafe { CFStringCreateWithCString(kCFAllocatorDefault, c.as_ptr(), kCFStringEncodingUTF8) }
}

fn cfstring_to_string(s: CFStringRef) -> Option<String> {
    if s.is_null() {
        return None;
    }
    let mut buf = [0 as c_char; 256];
    let ok = unsafe { CFStringGetCString(s, buf.as_mut_ptr(), buf.len() as _, kCFStringEncodingUTF8) };
    if ok == 0 {
        return None;
    }
    Some(unsafe { CStr::from_ptr(buf.as_ptr()) }.to_string_lossy().into_owned())
}

struct Ddc {
    service: usize,
    lock: Mutex<()>,
}
impl Drop for Ddc {
    fn drop(&mut self) {
        if self.service != 0 {
            unsafe { CFRelease(self.service as CFTypeRef) };
        }
    }
}

fn checksum(bytes: &[u8]) -> u8 {
    bytes.iter().fold(0x6E ^ 0x51, |a, b| a ^ b)
}

impl Ddc {
    fn set(&self, vcp: u8, value: i32) -> bool {
        let _g = self.lock.lock().unwrap();
        let v = value.clamp(0, 0xFFFF) as u16;
        let mut packet = vec![0x84u8, 0x03, vcp, (v >> 8) as u8, (v & 0xFF) as u8];
        packet.push(checksum(&packet));
        for _ in 0..3 {
            let r = unsafe {
                IOAVServiceWriteI2C(
                    self.service as CFTypeRef,
                    0x37,
                    0x51,
                    packet.as_ptr() as *const c_void,
                    packet.len() as u32,
                )
            };
            sleep(Duration::from_millis(10));
            if r == K_IO_RETURN_SUCCESS {
                return true;
            }
            sleep(Duration::from_millis(20));
        }
        false
    }

    fn get(&self, vcp: u8) -> Option<(i32, i32)> {
        let _g = self.lock.lock().unwrap();
        let mut request = vec![0x82u8, 0x01, vcp];
        request.push(checksum(&request));
        for _ in 0..3 {
            let mut reply = [0u8; 12];
            let w = unsafe {
                IOAVServiceWriteI2C(
                    self.service as CFTypeRef,
                    0x37,
                    0x51,
                    request.as_ptr() as *const c_void,
                    request.len() as u32,
                )
            };
            sleep(Duration::from_millis(50));
            let r = unsafe {
                IOAVServiceReadI2C(
                    self.service as CFTypeRef,
                    0x37,
                    0x51,
                    reply.as_mut_ptr() as *mut c_void,
                    reply.len() as u32,
                )
            };
            if w == K_IO_RETURN_SUCCESS && r == K_IO_RETURN_SUCCESS && reply[2] == 0x02 && reply[3] == 0x00 {
                let max = (reply[6] as i32) << 8 | (reply[7] as i32);
                let cur = (reply[8] as i32) << 8 | (reply[9] as i32);
                return Some((cur, max));
            }
            sleep(Duration::from_millis(30));
        }
        None
    }
}

fn external_channels() -> Vec<Arc<Ddc>> {
    let mut out = vec![];
    unsafe {
        let matching = IOServiceMatching(b"DCPAVServiceProxy\0".as_ptr() as *const c_char);
        if matching.is_null() {
            return out;
        }
        let mut iter: u32 = 0;
        if IOServiceGetMatchingServices(0, matching, &mut iter) != 0 {
            return out;
        }
        let key = cfstr("Location");
        loop {
            let entry = IOIteratorNext(iter);
            if entry == 0 {
                break;
            }
            let loc = IORegistryEntryCreateCFProperty(entry, key, kCFAllocatorDefault, 0);
            let is_external =
                !loc.is_null() && cfstring_to_string(loc as CFStringRef).as_deref() == Some("External");
            if !loc.is_null() {
                CFRelease(loc);
            }
            if is_external {
                let svc = IOAVServiceCreateWithService(kCFAllocatorDefault, entry);
                if !svc.is_null() {
                    out.push(Arc::new(Ddc {
                        service: svc as usize,
                        lock: Mutex::new(()),
                    }));
                }
            }
            IOObjectRelease(entry);
        }
        CFRelease(key as CFTypeRef);
        IOObjectRelease(iter);
    }
    out
}

fn symbol(lib: &str, name: &str) -> Option<*mut c_void> {
    let l = CString::new(lib).ok()?;
    let n = CString::new(name).ok()?;
    unsafe {
        let h = libc::dlopen(l.as_ptr(), libc::RTLD_LAZY);
        if h.is_null() {
            return None;
        }
        let p = libc::dlsym(h, n.as_ptr());
        if p.is_null() { None } else { Some(p) }
    }
}

const DS_PATH: &str = "/System/Library/PrivateFrameworks/DisplayServices.framework/DisplayServices";
type DsGet = unsafe extern "C" fn(u32, *mut f32) -> i32;
type DsSet = unsafe extern "C" fn(u32, f32) -> i32;

fn ds_get(id: u32) -> Option<i32> {
    let f: DsGet = unsafe { std::mem::transmute(symbol(DS_PATH, "DisplayServicesGetBrightness")?) };
    let mut v: f32 = 0.0;
    if unsafe { f(id, &mut v) } == 0 {
        Some((v * 100.0).round() as i32)
    } else {
        None
    }
}

fn ds_set(id: u32, pct: i32) -> bool {
    match symbol(DS_PATH, "DisplayServicesSetBrightness") {
        Some(p) => {
            let f: DsSet = unsafe { std::mem::transmute(p) };
            unsafe { f(id, pct.clamp(0, 100) as f32 / 100.0) == 0 }
        }
        None => false,
    }
}

fn display_name(id: u32) -> Option<String> {
    type InfoFn = unsafe extern "C" fn(u32) -> CFDictionaryRef;
    let f: InfoFn = unsafe {
        std::mem::transmute(symbol(
            "/System/Library/Frameworks/CoreDisplay.framework/CoreDisplay",
            "CoreDisplay_DisplayCreateInfoDictionary",
        )?)
    };
    unsafe {
        let dict = f(id);
        if dict.is_null() {
            return None;
        }
        let key = cfstr("DisplayProductName");
        let names = CFDictionaryGetValue(dict, key as *const c_void) as CFDictionaryRef;
        let mut result = None;
        if !names.is_null() {
            let en = cfstr("en_US");
            let mut v = CFDictionaryGetValue(names, en as *const c_void);
            CFRelease(en as CFTypeRef);
            if v.is_null() {
                let count = CFDictionaryGetCount(names) as usize;
                if count > 0 {
                    let mut keys = vec![std::ptr::null::<c_void>(); count];
                    let mut vals = vec![std::ptr::null::<c_void>(); count];
                    CFDictionaryGetKeysAndValues(names, keys.as_mut_ptr(), vals.as_mut_ptr());
                    v = vals[0];
                }
            }
            if !v.is_null() {
                result = cfstring_to_string(v as CFStringRef);
            }
        }
        CFRelease(key as CFTypeRef);
        CFRelease(dict as CFTypeRef);
        result
    }
}

fn online_ids() -> Vec<u32> {
    let mut count: u32 = 0;
    unsafe { CGGetOnlineDisplayList(0, std::ptr::null_mut(), &mut count) };
    let mut ids = vec![0u32; count as usize];
    unsafe { CGGetOnlineDisplayList(count, ids.as_mut_ptr(), &mut count) };
    ids.truncate(count as usize);
    ids
}

fn key_of(id: u32) -> String {
    unsafe {
        format!(
            "{}-{}-{}",
            CGDisplayVendorNumber(id),
            CGDisplayModelNumber(id),
            CGDisplaySerialNumber(id)
        )
    }
}

fn find_cg_and_ddc(device_id: &str) -> Option<(u32, bool, Option<Arc<Ddc>>)> {
    let externals = external_channels();
    let mut ext_idx = 0;
    for cg in online_ids() {
        let builtin = unsafe { CGDisplayIsBuiltin(cg) } != 0;
        let ddc = if !builtin && ext_idx < externals.len() {
            let c = externals[ext_idx].clone();
            ext_idx += 1;
            Some(c)
        } else {
            None
        };
        if key_of(cg) == device_id {
            return Some((cg, builtin, ddc));
        }
    }
    None
}

pub fn enumerate_displays() -> Vec<DisplayInfo> {
    let externals = external_channels();
    let mut ext_idx = 0;
    let map = soft_map().lock().unwrap();
    let mut list = Vec::new();
    for cg in online_ids() {
        let id = key_of(cg);
        let builtin = unsafe { CGDisplayIsBuiltin(cg) } != 0;
        let name = display_name(cg).unwrap_or_else(|| {
            if builtin {
                "Dahili Ekran".to_string()
            } else {
                format!("Harici Ekran ({})", id)
            }
        });
        let (saved_b, saved_c, saved_t) = map.get(&id).copied().unwrap_or((80, 50, 6500));

        let mut mode = DisplayMode::Software;
        let mut brightness = saved_b;
        let mut contrast = saved_c;

        if builtin {
            if let Some(b) = ds_get(cg) {
                mode = DisplayMode::Builtin;
                brightness = b;
            }
        } else if ext_idx < externals.len() {
            let ddc = &externals[ext_idx];
            ext_idx += 1;
            mode = DisplayMode::Ddc;
            if let Some((cur, max)) = ddc.get(0x10) {
                if max > 0 {
                    brightness = ((cur as f64 / max as f64) * 100.0).round() as i32;
                }
            }
            if let Some((cur, max)) = ddc.get(0x12) {
                if max > 0 {
                    contrast = ((cur as f64 / max as f64) * 100.0).round() as i32;
                }
            }
        }

        list.push(DisplayInfo {
            id,
            name,
            builtin,
            mode,
            brightness: brightness.clamp(0, 100),
            contrast: contrast.clamp(0, 100),
            temperature: saved_t,
        });
    }
    list
}

pub fn apply_display_values(
    device_id: &str,
    brightness: i32,
    contrast: i32,
    temperature: i32,
    use_hw_ddc: bool,
) {
    let b = brightness.clamp(0, 100);
    let c = contrast.clamp(0, 100);
    let t = temperature.clamp(1800, 6500);
    {
        let mut map = soft_map().lock().unwrap();
        map.insert(device_id.to_string(), (b, c, t));
    }

    let Some((cg, builtin, ddc)) = find_cg_and_ddc(device_id) else {
        return;
    };

    let mut hw_brightness_ok = false;
    let mut hw_contrast_ok = false;

    if builtin {
        hw_brightness_ok = ds_set(cg, b);
    } else if use_hw_ddc {
        if let Some(d) = ddc {
            hw_brightness_ok = d.set(0x10, b);
            hw_contrast_ok = d.set(0x12, c);
        }
    }

    let (r, g, bl) = crate::color::kelvin_to_rgb(t as f64);
    let soft_scale = if hw_brightness_ok {
        1.0
    } else {
        0.10 + 0.90 * (b as f64 / 100.0)
    };
    let soft_contrast = if hw_contrast_ok { 50 } else { c };

    let rt = crate::color::ramp(r * soft_scale, soft_contrast);
    let gt = crate::color::ramp(g * soft_scale, soft_contrast);
    let bt = crate::color::ramp(bl * soft_scale, soft_contrast);
    unsafe {
        CGSetDisplayTransferByTable(cg, 256, rt.as_ptr(), gt.as_ptr(), bt.as_ptr());
    }
}

pub fn restore_all() {
    unsafe {
        CGDisplayRestoreColorSyncSettings();
    }
}

pub fn foreground_app() -> Option<String> {
    let front = Command::new("/usr/bin/lsappinfo").arg("front").output().ok()?;
    let asn = String::from_utf8_lossy(&front.stdout).trim().to_string();
    if asn.is_empty() {
        return None;
    }
    let info = Command::new("/usr/bin/lsappinfo")
        .args(["info", "-only", "name", &asn])
        .output()
        .ok()?;
    let text = String::from_utf8_lossy(&info.stdout);
    let v = text.split('=').nth(1)?.trim().trim_matches('"').to_string();
    if v.is_empty() || v == "[ NULL ]" {
        None
    } else {
        Some(v)
    }
}

pub fn is_on_battery() -> Option<bool> {
    let out = Command::new("/usr/bin/pmset").args(["-g", "batt"]).output().ok()?;
    let text = String::from_utf8_lossy(&out.stdout);
    if text.contains("Battery Power") {
        Some(true)
    } else if text.contains("AC Power") {
        Some(false)
    } else {
        None
    }
}

pub fn local_hhmm() -> String {
    unsafe {
        let t = libc::time(std::ptr::null_mut());
        let mut tm: libc::tm = std::mem::zeroed();
        libc::localtime_r(&t, &mut tm);
        format!("{:02}:{:02}", tm.tm_hour, tm.tm_min)
    }
}

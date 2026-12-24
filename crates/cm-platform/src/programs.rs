//! What a program file says about itself, its picture, and letting the user pick one.

use std::path::{Path, PathBuf};

use cm_core::launcher::LaunchRecipe;
use windows::Win32::Foundation::{ERROR_CANCELLED, HWND, SIZE};
use windows::Win32::Graphics::Gdi::{
    BI_RGB, BITMAP, BITMAPINFO, BITMAPINFOHEADER, DIB_RGB_COLORS, DeleteObject, GetDC, GetDIBits, GetObjectW, HBITMAP, ReleaseDC,
};
use windows::Win32::Security::WinTrust::{
    WINTRUST_ACTION_GENERIC_VERIFY_V2, WINTRUST_DATA, WINTRUST_DATA_0, WINTRUST_FILE_INFO, WTD_CACHE_ONLY_URL_RETRIEVAL, WTD_CHOICE_FILE,
    WTD_REVOKE_NONE, WTD_UI_NONE, WinVerifyTrust,
};
use windows::Win32::Storage::FileSystem::{GetFileVersionInfoSizeW, GetFileVersionInfoW, VerQueryValueW};
use windows::Win32::System::Com::{CLSCTX_INPROC_SERVER, CoCreateInstance, CoTaskMemFree, IPersistFile, STGM_READ};
use windows::Win32::UI::Shell::Common::COMDLG_FILTERSPEC;
use windows::Win32::UI::Shell::{
    FOS_FILEMUSTEXIST, FOS_FORCEFILESYSTEM, FOS_NOCHANGEDIR, FOS_NODEREFERENCELINKS, FOS_PATHMUSTEXIST, FileOpenDialog, IFileOpenDialog,
    IShellItemImageFactory, IShellLinkW, SHCreateItemFromParsingName, SIGDN_FILESYSPATH, SIIGBF_ICONONLY, SLGP_RAWPATH, ShellLink,
};
use windows::core::{Interface, PCWSTR};

use crate::com;
use crate::text::{expand, from_wide, wide};

#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct Details {
    pub product: String,
    pub description: String,
    pub original_name: String,
    pub version: String,
}

/// The version block of a program, in the first language it comes in.
pub fn details(path: &Path) -> Option<Details> {
    let path = wide(&path.to_string_lossy());
    // SAFETY: the block is as large as Windows asked for, and every pointer it returns points into it with
    // the length given beside it.
    unsafe {
        let size = GetFileVersionInfoSizeW(PCWSTR(path.as_ptr()), None);
        if size == 0 {
            return None;
        }
        let mut data = vec![0u8; size as usize];
        GetFileVersionInfoW(PCWSTR(path.as_ptr()), None, size, data.as_mut_ptr().cast()).ok()?;
        let query = |name: &str| {
            let (name, mut value, mut length) = (wide(name), std::ptr::null_mut(), 0);
            (VerQueryValueW(data.as_ptr().cast(), PCWSTR(name.as_ptr()), &mut value, &mut length).as_bool()
                && !value.is_null()
                && length > 0)
                .then_some((value.cast::<u16>(), length as usize))
        };
        let (languages, bytes) = query(r"\VarFileInfo\Translation")?;
        let languages = std::slice::from_raw_parts(languages, bytes / 2).to_vec();
        let text = |field: &str| {
            let (pairs, _) = languages.as_chunks::<2>();
            pairs
                .iter()
                .find_map(|[language, codepage]| {
                    let (value, length) = query(&format!(r"\StringFileInfo\{language:04x}{codepage:04x}\{field}"))?;
                    Some(from_wide(std::slice::from_raw_parts(value, length)).trim().to_string()).filter(|t| !t.is_empty())
                })
                .unwrap_or_default()
        };
        Some(Details {
            product: text("ProductName"),
            description: text("FileDescription"),
            original_name: text("OriginalFilename"),
            version: text("FileVersion"),
        })
    }
}

/// Whether the file carries a signature Windows accepts. Offline: nothing is looked up on the network.
pub fn is_signed(path: &Path) -> bool {
    let path = wide(&path.to_string_lossy());
    let mut file =
        WINTRUST_FILE_INFO { cbStruct: size_of::<WINTRUST_FILE_INFO>() as u32, pcwszFilePath: PCWSTR(path.as_ptr()), ..Default::default() };
    let mut data = WINTRUST_DATA {
        cbStruct: size_of::<WINTRUST_DATA>() as u32,
        dwUIChoice: WTD_UI_NONE,
        fdwRevocationChecks: WTD_REVOKE_NONE,
        dwUnionChoice: WTD_CHOICE_FILE,
        Anonymous: WINTRUST_DATA_0 { pFile: &mut file },
        dwProvFlags: WTD_CACHE_ONLY_URL_RETRIEVAL,
        ..Default::default()
    };
    let mut action = WINTRUST_ACTION_GENERIC_VERIFY_V2;
    // SAFETY: both structures announce their size and outlive the call; no state is kept open.
    unsafe { WinVerifyTrust(HWND(-1isize as *mut _), &mut action, (&raw mut data).cast()) == 0 }
}

/// Pixels in blue, green, red, alpha order, not multiplied by alpha.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Picture {
    pub width: u32,
    pub height: u32,
    pub pixels: Vec<u8>,
}

/// The icon Windows shows for a program file or, as `shell:AppsFolder\<id>`, for a packaged app.
pub fn icon(name: &str, size: i32) -> Option<Picture> {
    let name = wide(name);
    com::run(|| {
        // SAFETY: the name outlives the call; the bitmap is ours and is deleted after being copied.
        unsafe {
            let item: IShellItemImageFactory = SHCreateItemFromParsingName(PCWSTR(name.as_ptr()), None)?;
            let bitmap = item.GetImage(SIZE { cx: size, cy: size }, SIIGBF_ICONONLY)?;
            let picture = copy(bitmap);
            let _ = DeleteObject(bitmap.into());
            Ok(picture)
        }
    })
    .ok()
    .flatten()
}

fn copy(bitmap: HBITMAP) -> Option<Picture> {
    let mut shape = BITMAP::default();
    // SAFETY: the pixel buffer holds height rows of width 32-bit pixels, as the header asks for.
    let pixels = unsafe {
        if GetObjectW(bitmap.into(), size_of::<BITMAP>() as i32, Some((&raw mut shape).cast())) == 0 {
            return None;
        }
        let (width, height) = (shape.bmWidth, shape.bmHeight.abs());
        if !(1..=1024).contains(&width) || !(1..=1024).contains(&height) {
            return None;
        }
        let mut info = BITMAPINFO {
            bmiHeader: BITMAPINFOHEADER {
                biSize: size_of::<BITMAPINFOHEADER>() as u32,
                biWidth: width,
                biHeight: -height,
                biPlanes: 1,
                biBitCount: 32,
                biCompression: BI_RGB.0,
                ..Default::default()
            },
            ..Default::default()
        };
        let mut pixels = vec![0u8; (width * height * 4) as usize];
        let screen = GetDC(None);
        let rows = GetDIBits(screen, bitmap, 0, height as u32, Some(pixels.as_mut_ptr().cast()), &mut info, DIB_RGB_COLORS);
        ReleaseDC(None, screen);
        if rows != height {
            return None;
        }
        pixels
    };
    Some(finish(shape.bmWidth as u32, shape.bmHeight.unsigned_abs(), pixels))
}

/// The shell multiplies colors by alpha; old icons come without any alpha at all.
fn finish(width: u32, height: u32, mut pixels: Vec<u8>) -> Picture {
    let (all, _) = pixels.as_chunks_mut::<4>();
    let without_alpha = all.iter().all(|[.., alpha]| *alpha == 0);
    for [colors @ .., alpha] in all {
        if without_alpha {
            *alpha = 255;
            continue;
        }
        let share = u32::from(*alpha);
        for color in colors {
            *color = (u32::from(*color) * 255 + share / 2).checked_div(share).map_or(*color, |c| c.min(255) as u8);
        }
    }
    Picture { width, height, pixels }
}

/// The user's choice of a file, or None when they closed the dialog. `filter`: its name and patterns. Runs
/// its own dialog loop, so it belongs on a thread of its own.
pub fn pick(owner: isize, title: &str, filter: (&str, &str)) -> Result<Option<PathBuf>, String> {
    let _com = com::Apartment::single();
    let (title, name, pattern) = (wide(title), wide(filter.0), wide(filter.1));
    let show = || -> windows::core::Result<Option<PathBuf>> {
        // SAFETY: the texts outlive the dialog; the path it returns is freed after being copied.
        unsafe {
            let dialog: IFileOpenDialog = CoCreateInstance(&FileOpenDialog, None, CLSCTX_INPROC_SERVER)?;
            dialog.SetTitle(PCWSTR(title.as_ptr()))?;
            // a shortcut is read as such, not followed
            dialog.SetOptions(FOS_FILEMUSTEXIST | FOS_PATHMUSTEXIST | FOS_FORCEFILESYSTEM | FOS_NOCHANGEDIR | FOS_NODEREFERENCELINKS)?;
            dialog.SetFileTypes(&[COMDLG_FILTERSPEC { pszName: PCWSTR(name.as_ptr()), pszSpec: PCWSTR(pattern.as_ptr()) }])?;
            match dialog.Show(Some(HWND(owner as *mut _))) {
                Err(e) if e.code() == ERROR_CANCELLED.to_hresult() => return Ok(None),
                other => other?,
            }
            let path = dialog.GetResult()?.GetDisplayName(SIGDN_FILESYSPATH)?;
            let text = path.to_string();
            CoTaskMemFree(Some(path.0.cast()));
            Ok(Some(PathBuf::from(text?)))
        }
    };
    show().map_err(|e| e.message())
}

/// What a shortcut starts. The link is only read: resolving it could search disks or the network.
pub fn read_shortcut(path: &Path) -> Option<LaunchRecipe> {
    if std::fs::metadata(path).ok()?.len() > 1024 * 1024 {
        return None;
    }
    let file = wide(&path.to_string_lossy());
    let (program, arguments, folder) = com::run(|| {
        let (mut program, mut arguments, mut folder) = ([0u16; 1024], [0u16; 4096], [0u16; 1024]);
        // SAFETY: the buffers carry their own lengths, and the file name outlives the call.
        unsafe {
            let link: IShellLinkW = CoCreateInstance(&ShellLink, None, CLSCTX_INPROC_SERVER)?;
            link.cast::<IPersistFile>()?.Load(PCWSTR(file.as_ptr()), STGM_READ)?;
            link.GetPath(&mut program, std::ptr::null_mut(), SLGP_RAWPATH.0 as u32)?;
            link.GetArguments(&mut arguments)?;
            link.GetWorkingDirectory(&mut folder)?;
        }
        Ok((from_wide(&program), from_wide(&arguments), from_wide(&folder)))
    })
    .ok()?;
    LaunchRecipe::new(&expand(&program), &arguments, &expand(&folder)).ok()
}

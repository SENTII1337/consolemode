//! Getting and installing an update. The rules are `cm_core::update`; nothing runs before its SHA-256
//! matches the one GitHub published.

use std::fs::{self, File};
use std::io;
use std::path::{Path, PathBuf};
use std::process::Command;
use std::time::Duration;

use cm_core::log;
use cm_core::update::{self, Asset, INSTALLER_ARGUMENTS, MAX_DOWNLOAD, Package, Update};

use crate::folders::Folders;
use crate::web::{self, WebError};

/// Tells the new version to wait until this process is gone.
pub const AFTER_ARGUMENT: &str = "--after";

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum UpdateError {
    Web(WebError),
    /// The file isn't the one that was published. It was deleted.
    WrongFile,
    Disk(String),
    /// Windows or the user didn't let the installer start.
    NotStarted,
}

impl std::fmt::Display for UpdateError {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        match self {
            Self::Web(e) => e.fmt(f),
            Self::WrongFile => f.write_str("o SHA-256 do arquivo não confere"),
            Self::Disk(e) => f.write_str(e),
            Self::NotStarted => f.write_str("o instalador não iniciou"),
        }
    }
}

impl From<WebError> for UpdateError {
    fn from(e: WebError) -> Self {
        Self::Web(e)
    }
}
impl From<io::Error> for UpdateError {
    fn from(e: io::Error) -> Self {
        Self::Disk(e.to_string())
    }
}

pub fn check(current: &str, wants_tests: bool, package: Package) -> Result<Option<Update>, String> {
    update::pick(&web::github(&update::feed()).map_err(|e| e.to_string())?, current, wants_tests, package)
}

/// A downloaded and verified file in a folder of its own. Deleted when dropped, unless it was handed over.
pub struct Staged {
    folder: PathBuf,
    pub file: PathBuf,
    keep: bool,
}

impl Staged {
    pub fn fetch(asset: &Asset, progress: &mut dyn FnMut(f32) -> bool) -> Result<Self, UpdateError> {
        let staged = Self::folder(&asset.name)?;
        web::download(&asset.url, &mut File::create_new(&staged.file)?, asset.size, MAX_DOWNLOAD, progress)?;
        if update::sha256_file(&staged.file)? != asset.sha256 {
            return Err(UpdateError::WrongFile);
        }
        Ok(staged)
    }

    /// A new folder each time: nothing that was lying in a shared one can be mistaken for the download.
    fn folder(name: &str) -> io::Result<Self> {
        let base = std::env::temp_dir();
        for attempt in 0..100 {
            let folder = base.join(format!("ConsoleModeUpdate-{}-{attempt}", std::process::id()));
            match fs::create_dir(&folder) {
                Ok(()) => return Ok(Self { file: folder.join(name), folder, keep: false }),
                Err(e) if e.kind() == io::ErrorKind::AlreadyExists => {}
                Err(e) => return Err(e),
            }
        }
        Err(io::ErrorKind::AlreadyExists.into())
    }

    /// The installer still needs the file after this app has closed.
    pub fn hand_over(mut self) {
        self.keep = true;
    }
}

impl Drop for Staged {
    fn drop(&mut self) {
        if self.keep {
            return;
        }
        let _ = fs::remove_file(&self.file);
        let _ = fs::remove_dir(&self.folder);
    }
}

fn beside(program: &Path, kind: &str) -> PathBuf {
    program.with_extension(format!("{kind}.exe"))
}

/// Installs the update. On success the app has to close: the new version is already waiting for it.
pub fn apply(staged: Staged, asset: &Asset, folders: &Folders) -> Result<(), UpdateError> {
    if folders.package == Package::Installed {
        let recipe = cm_core::launcher::LaunchRecipe::new(&staged.file.to_string_lossy(), INSTALLER_ARGUMENTS, "")
            .map_err(|_| UpdateError::NotStarted)?;
        crate::processes::start(&recipe).map_err(|_| UpdateError::NotStarted)?;
        staged.hand_over();
        return Ok(());
    }
    // a running program can't be overwritten, but it can be renamed
    let (program, new, old) = (&folders.program, beside(&folders.program, "new"), beside(&folders.program, "old"));
    cm_core::storage::remove(&new)?;
    cm_core::storage::remove(&old)?;
    fs::copy(&staged.file, &new)?;
    if update::sha256_file(&new)? != asset.sha256 {
        let _ = fs::remove_file(&new);
        return Err(UpdateError::WrongFile);
    }
    fs::rename(program, &old)?;
    let back = |e: UpdateError| {
        let _ = fs::rename(program, &new);
        let _ = fs::rename(&old, program);
        e
    };
    fs::rename(&new, program).map_err(|e| back(e.into()))?;
    Command::new(program).args([AFTER_ARGUMENT, &std::process::id().to_string()]).spawn().map_err(|_| back(UpdateError::NotStarted))?;
    log!("Atualização: arquivo trocado, abrindo a nova versão");
    Ok(())
}

/// At the start: waits for the version this one replaces, then removes what it left.
pub fn finish(program: &Path, arguments: &[String]) {
    if let Some(id) = arguments.iter().position(|a| a == AFTER_ARGUMENT).and_then(|i| arguments.get(i + 1)?.parse::<u32>().ok()) {
        crate::processes::wait_until_gone(id, Duration::from_secs(60));
    }
    for kind in ["old", "new"] {
        let _ = fs::remove_file(beside(program, kind));
    }
}

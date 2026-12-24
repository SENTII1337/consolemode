//! Gives the program its icon and version, and passes on the optional RTSS helper when it is there.

fn main() {
    println!("cargo::rerun-if-changed=assets/icon.ico");
    if std::env::var_os("CARGO_CFG_WINDOWS").is_none() {
        return;
    }
    let version = std::env::var("CARGO_PKG_VERSION").unwrap_or_default();
    let mut resource = winresource::WindowsResource::new();
    resource
        .set_icon("assets/icon.ico")
        .set("ProductName", "Console Mode")
        .set("FileDescription", "Console Mode")
        .set("InternalName", "ConsoleMode")
        .set("OriginalFilename", "ConsoleMode.exe")
        .set("CompanyName", "Console Mode contributors")
        .set("LegalCopyright", "AGPL-3.0-only")
        .set("ProductVersion", &version);
    if let Err(problem) = resource.compile() {
        println!("cargo::warning=the program has no icon: {problem}");
    }
}

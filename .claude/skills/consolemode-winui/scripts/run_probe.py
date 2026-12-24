"""Build the settings probe in a fresh temporary tree. Windows + .NET SDK 8."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def replace_once(path, old, new):
    text = path.read_text(encoding="utf-8-sig")
    require(text.count(old) == 1, f"Source differs from probe fixture: {path.name}, {old[:64]}")
    path.write_text(text.replace(old, new), encoding="utf-8")


def replace_region(path, left, right, value):
    text = path.read_text(encoding="utf-8-sig")
    require(text.count(left) == 1, f"Cannot locate {left} in {path.name}")
    start = text.index(left)
    end = text.index(right, start+len(left))
    replace_once(path, text[start:end], value)


def prepare(root, work):
    app = work / "src/ConsoleMode"
    require((root / "ConsoleMode.sln").is_file(), "Expected the Console Mode repository")
    paths = subprocess.check_output(
        ["git","ls-files","-z","--cached","--others","--exclude-standard","--","src/ConsoleMode","assets/icon.ico"],
        cwd=root).decode().split("\0")
    for item in filter(None, paths):
        src = root/item
        if not src.is_file():
            continue
        rel = Path(item)
        require(not rel.is_absolute() and ".." not in rel.parts and src.resolve().is_relative_to(root)
                and not ({"bin","obj","consolemode_data"} & {s.lower() for s in rel.parts}),
                f"Unwanted path {item}")
        target = work/rel
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, target)
    launch = app/"App.xaml.cs"
    marker = "protected override async void OnLaunched(LaunchActivatedEventArgs args)\n    {"
    replace_region(launch, marker, "\n    }", marker+"""
        _window = null;
        _instanceMutex = null;
        _tray = null;
        _control = null;
        await RunAuditAsync();""")
    require("new Mutex(" not in launch.read_text(encoding="utf-8"), "Unexpected normal app startup")
    paths = app/"Services/AppPaths.cs"
    replace_once(paths, "PortableProfiles.Fallback(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ExeDir)",
                 'Path.Combine(ExeDir, "ConsoleMode_Data", "fallback")')
    vm = app / "ViewModels"
    for suffix in ["GameProfiles","History"]:
        file = vm/f"MainViewModel.{suffix}.cs"
        s = file.read_text(encoding="utf-8-sig")
        check = "App.MainWindowInstance?.Content?.XamlRoot is not { } root"
        require(check in s and "XamlRoot = root" in s, "Dialog root fixture is out of date")
        file.write_text(s.replace(check, "App.ProbeRoot is not { } root"), encoding="utf-8")
    replace_once(vm/"MainViewModel.Setup.cs","try { return await dialog.ShowAsync(); }",
                 """try
        {
            if (_realDialogs) return await dialog.ShowAsync();
            await Task.Yield();
            if (++_dialogs > 50) throw new Exception("Too many dialogs");
            return _dialogAction!(dialog);
        }""")
    replace_once(vm/"MainViewModel.cs", "\n            ConfigService.Save(config);",
                 '\n            if (_denyWrite) throw new IOException("Synthetic denial");\n            ConfigService.Save(config);')
    replace_region(vm/"MainViewModel.GameProfiles.cs",
                   "            var (modes, current, hdr, outputs) = await Task.Run(() =>","            if (!Current()) return;",
                   """            await Task.Yield();
            _onEnumerate?.Invoke();
            SavedDisplayMode[] modes = [];
            LayoutEntry? current = null;
            bool hdr = false;
            AudioDevice[] outputs = [];
""")
    for name in ("PlayHistoryDialog","ConsoleSearchDialog"):
        replace_once(app/"Views"/(name+".cs"), "internal sealed class "+name, "internal sealed partial class "+name)
    replace_once(app/"Views/ConsoleHomeView.xaml.cs", "var listen = _windowActive && IsEnabled;", "var listen = false;")
    for fixture in ("UiProbe.cs","Layout.cs"):
        require(not (app/fixture).exists(), "Probe files already present in source")
        shutil.copyfile(HERE/fixture, app/fixture)
    return app


def run(root, out, sdk):
    require(os.name == "nt", "Windows is required")
    require(not out.exists(), "Use a fresh output directory")
    require(not out.is_relative_to(root/"src"), "Keep output outside src")
    out.mkdir(parents=True)
    env = {**os.environ, "DOTNET_CLI_UI_LANGUAGE":"en", "DOTNET_NOLOGO":"1"}
    if sdk:
        env["DOTNET_ROOT"] = str(sdk)
        env["PATH"] = str(sdk) + os.pathsep + env["PATH"]
    version = subprocess.check_output(["dotnet","--version"], cwd=root, env=env, text=True).strip()
    require(version.startswith("8."), f"Select a .NET 8 SDK. Got {version}")
    with tempfile.TemporaryDirectory(prefix="CM-WinUI-") as folder:
        work = Path(folder).resolve()
        require(work.parent == Path(tempfile.gettempdir()).resolve() and work.name.startswith("CM-WinUI-")
                and not work.is_relative_to(root) and not any(work.iterdir()), "Invalid temporary workspace")
        app = prepare(root, work)
        print("Building isolated settings probe with", version, flush=True)
        with (out/"build.log").open("w",encoding="utf-8") as log:
            result = subprocess.run(["dotnet","build",str(app/"ConsoleMode.csproj"),"-c","Release",
                                     "-p:Platform=x64","-r","win-x64","--nologo","--disable-build-servers"],
                                    env=env, cwd=work, stdout=log, stderr=subprocess.STDOUT, timeout=600)
        require(result.returncode == 0, f"Build failed, see {out/'build.log'}")
        matches = list((app/"bin/x64/Release").glob("net8.0-windows*/win-x64/ConsoleMode.exe"))
        require(len(matches) == 1, "Expected exactly one x64 probe executable")
        exe = matches[0].resolve(strict=True)
        d = exe.parent
        require(exe.is_relative_to(app) and not any((d/x).exists() for x in
                ("ConsoleMode_Data","ConsoleMode.installed","config.json","audit.out","settings-pl.png")),
                "Unexpected data in output tree")
        (d/".probe-ready").touch(exist_ok=False)
        env["CM_WINUI_PROBE"] = str(d)
        print("Running offscreen XAML checks", flush=True)
        try:
            result = subprocess.run([str(exe)],cwd=d,env=env,timeout=90,creationflags=subprocess.CREATE_NO_WINDOW)
        finally:
            for file in [d/"audit.out", *d.glob("*-??.png")]:
                if file.is_file():
                    shutil.copyfile(file,out/file.name)
        require(result.returncode == 0 and (out/"audit.out").is_file(), "No successful probe exit")
        lines = (out/"audit.out").read_text(encoding="utf-8-sig").splitlines()
        bad = [x for x in lines if x.startswith(("FAIL ","ERROR"))]
        require(not bad, "\n".join(bad))
        require(lines[-1:] == ["DONE"] and lines.count("FAILURES 0") == 1 and lines.count("LAYOUT_FAILURES 0") == 1,
                "Incomplete check run")
        for test in ("layout","search above categories"):
            wanted = {f"PASS {test} {lang} {size}" for lang in ("pl-PL","en-US","pt-BR","es-ES","fr-FR","de-DE","ru-RU")
                      for size in ("1920x1080","1280x720","1050x670")}
            require(wanted.issubset(lines), f"Missing checks for {test}")
        require((out/"settings-pl.png").read_bytes().startswith(b"\x89PNG\r\n\x1a\n"), "Missing UI image")
    print("PASS",sum(x.startswith("PASS ") for x in lines),"checks;",out)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path.cwd())
    parser.add_argument("--out", type=Path, required=True, help="New folder for log and image")
    parser.add_argument("--sdk", type=Path, help="Directory containing .NET 8 dotnet.exe")
    args = parser.parse_args()
    try:
        run(args.root.resolve(),args.out.resolve(),args.sdk.resolve() if args.sdk else None)
    except (OSError, ValueError, RuntimeError, subprocess.SubprocessError) as error:
        print("FAIL", error, file=sys.stderr)
        sys.exit(1)

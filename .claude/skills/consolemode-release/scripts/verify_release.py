"""Read-only checks for Console Mode x64 releases. Never launch a package."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import tempfile
import urllib.request as web
from urllib.parse import urlsplit
from zipfile import ZipFile, BadZipFile

REPO = "SENTII1337/consolemode"
API = f"https://api.github.com/repos/{REPO}"
PORTABLE, ARCHIVE, SETUP = ("ConsoleMode-Portable-x64.exe", "ConsoleMode-Portable-x64.zip",
                           "ConsoleMode-Setup-x64.exe")
SUMS = "SHA256SUMS.txt"
FILES = (PORTABLE, ARCHIVE, SETUP, SUMS)


def check(ok, reason):
    if not ok:
        raise ValueError(reason)


def sha(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


class GitHubOnly(web.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        url = urlsplit(newurl)
        check(urlsplit(req.full_url).hostname != "api.github.com"
              and url.scheme == "https"
              and url.netloc in ("release-assets.githubusercontent.com", "objects.githubusercontent.com"),
              "Unexpected GitHub redirect")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def request(url):
    req = web.Request(url, headers={"User-Agent": "ConsoleMode-ReleaseVerifier",
                                   "Cache-Control": "no-cache"})
    return web.build_opener(GitHubOnly()).open(req, timeout=60)


def api(endpoint):
    with request(API + endpoint) as response:
        return json.loads(response.read(4 * 1024 * 1024))


def github(version, commit, latest):
    tag = "v" + version
    release = api("/releases/tags/" + tag)
    check(release["tag_name"] == tag and release["draft"] is False
          and release["prerelease"] is ("-" in version) and release["published_at"],
          "Wrong GitHub tag, channel or publication state")
    check(release["html_url"] == f"https://github.com/{REPO}/releases/tag/{tag}",
          "Unexpected release URL")
    ref = api("/git/ref/tags/" + tag)["object"]
    if ref["type"] == "tag":
        ref = api("/git/tags/" + ref["sha"])["object"]
    check(ref["type"] == "commit" and ref["sha"] == commit, "Tag does not point at expected commit")
    if latest or "-" in version:
        stable = api("/releases/latest")
        check(not stable["prerelease"] and not stable["draft"] and "-" not in stable["tag_name"],
              "Invalid latest stable release")
        if latest:
            check(stable["id"] == release["id"], "This release is not latest")
        print("Latest stable", stable["tag_name"])
    assets = {x["name"]: x for x in release["assets"]}
    check(len(assets) == len(release["assets"]) and set(assets) == set(FILES),
          "Unexpected or missing release assets")
    for name, a in assets.items():
        check(a["browser_download_url"] == f"https://github.com/{REPO}/releases/download/{tag}/{name}"
              and a["state"] == "uploaded" and 0 < a["size"] <= (4096 if name == SUMS else 2**30)
              and re.fullmatch("sha256:[a-f0-9]{64}", a.get("digest") or ""),
              f"Invalid metadata for {name}")
    print("GitHub", tag, ref["sha"], "preview" if release["prerelease"] else "stable")
    return assets


def download(directory, assets):
    directory.mkdir(exist_ok=True, parents=True)
    check(not any(directory.iterdir()), "Choose an empty directory")
    for name, a in assets.items():
        out = directory / name
        remaining = a["size"]
        with request(a["browser_download_url"]) as response, out.open("xb") as dest:
            while data := response.read(1024 * 1024):
                remaining -= len(data)
                check(remaining >= 0, f"Excess bytes for {name}")
                dest.write(data)
        check(remaining == 0 and "sha256:" + sha(out) == a["digest"], f"Download mismatch for {name}")
        print("Downloaded", name, flush=True)


def checksums(directory, assets):
    for name in FILES:
        path = directory / name
        check(path.is_file() and not path.is_symlink() and path.resolve().parent == directory
              and 0 < path.stat().st_size <= (4096 if name == SUMS else 2**30), f"Invalid {name}")
        if assets:
            a = assets[name]
            check(path.stat().st_size == a["size"] and "sha256:" + sha(path) == a["digest"],
                  f"GitHub size or digest mismatch for {name}")
    found = set()
    for line in (directory / SUMS).read_text(encoding="utf-8-sig").splitlines():
        match = re.fullmatch(r"([a-fA-F0-9]{64}) [ *](.+)", line)
        check(match is not None, "Invalid checksum line")
        digest, name = match.groups()
        check(name in FILES[:3] and name not in found, f"Invalid checksum entry {name}")
        check(sha(directory / name) == digest.lower(), f"Checksum mismatch for {name}")
        print(digest, name)
        found.add(name)
    check(found == set(FILES[:3]), "Incomplete checksum list")


def x64(f):
    check(f.read(2) == b"MZ", "Missing PE header")
    f.seek(60)
    start, = struct.unpack("<I", f.read(4))
    check(64 <= start <= 2**20, "Invalid PE offset")
    f.seek(start)
    check(f.read(6) == b"PE\x00\x00\x64\x86", "Expected an x64 executable")


def versions(directory, version, commit):
    # FileVersionInfo reads PE resources without starting the program.
    command = """$ErrorActionPreference='Stop'
    $v=[Diagnostics.FileVersionInfo]::GetVersionInfo($env:CM_FILE)
    @($v.ProductName.Trim(),$v.ProductVersion.Trim(),$v.FileVersion.Trim()) | ConvertTo-Json -Compress"""
    for name in (PORTABLE, SETUP):
        out = subprocess.check_output(["powershell.exe", "-NoProfile", "-NonInteractive", "-Command", command],
                                      env={**os.environ, "CM_FILE": str(directory / name)}, timeout=30)
        product, info, numeric = json.loads(out)
        ver, _, revision = info.partition("+")
        check(product == "Console Mode" and ver == version and numeric == version.split("-")[0]+".0",
              f"Unexpected product or version in {name}: {product} {info} {numeric}")
        if commit and revision:
            check(revision == commit, f"Unexpected embedded source revision for {name}")
        print(name, product, info, numeric)


def install_check(tool, setup, expected):
    def run(*args):
        return subprocess.check_output([str(tool), *args], stderr=subprocess.STDOUT, timeout=180)
    listing = run("-s", "-b", "-h", "-u", str(setup)).decode("utf-8", errors="replace")
    files = [line.strip().replace("\\","/") for line in listing.splitlines() if line.strip().startswith("{")]
    check(files and all(not blocked(x) for x in files), "Unexpected installer files")
    check("{app}/ConsoleMode.installed" in files and "{tmp}/Apply-OptionalWindowsSettings.ps1" in files,
          "Installer marker or helper missing")
    check({x[6:] for x in files if x.startswith("{app}/")} == set(expected) | {"ConsoleMode.installed"},
          "Installer and ZIP file lists differ")
    run("-t", "-b", "-q", str(setup))
    with tempfile.TemporaryDirectory(prefix="cm-setup-check-") as temp:
        dest = Path(temp).resolve()
        check(dest.parent == Path(tempfile.gettempdir()).resolve(), "Unexpected extraction directory")
        names = ["ConsoleMode.exe", "ConsoleMode.dll", "ConsoleMode.deps.json"]
        run("-e", "-b", "-q", "-d"+str(dest), str(setup), *["{app}\\"+s for s in names])
        for name in names:
            check(sha(dest / name) == expected[name], f"ZIP and installer disagree on {name}")
    print("Inno integrity, file list, installed application and runtime manifest verified")


def blocked(name):
    parts = name.lower().split("/")
    return ("consolemode_data" in parts or ".." in parts or "." in parts or "" in parts
            or "\\" in name or ":" in name or "consolemode.controlleraccess" in name.lower()
            or "consolemode.signinprobe" in name.lower() or any(
                p.endswith((".pfx", ".key", ".pem", ".p12")) for p in parts))


def packages(directory, version, innounp):
    with (directory / PORTABLE).open("rb") as f:
        x64(f)
    root = "ConsoleMode-" + version + "/"
    with ZipFile(directory / ARCHIVE) as z:
        names = z.namelist()
        check(0 < len(names) < 10000 and len(set(n.casefold() for n in names)) == len(names)
              and sum(i.file_size for i in z.infolist()) < 2**31
              and all(n.startswith(root) and not blocked(n) for n in names),
              "Invalid ZIP directory, duplicate names or unexpected payload")
        check(z.testzip() is None, "Failed ZIP CRC")
        check(root + "ConsoleMode.installed" not in names, "Installer marker in portable ZIP")
        with z.open(root + "ConsoleMode.exe") as f:
            x64(f)
        deps = json.loads(z.read(root + "ConsoleMode.deps.json"))
        check(deps["runtimeTarget"]["name"].endswith("/win-x64")
              and "ConsoleMode/" + version in deps["libraries"], "Wrong ZIP architecture or version")
        expected = {n[len(root):]: None for n in names}
        for name in ("ConsoleMode.exe", "ConsoleMode.dll", "ConsoleMode.deps.json"):
            expected[name] = hashlib.sha256(z.read(root+name)).hexdigest()
    print("ZIP", version, "win-x64,", len(names), "files, CRC OK")
    if innounp:
        install_check(innounp.resolve(strict=True), directory / SETUP, expected)
    else:
        print("Installer content not checked. Supply --innounp to compare it to ZIP.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", required=True)
    parser.add_argument("--dist", type=Path, required=True)
    parser.add_argument("--github", action="store_true", help="Check public metadata and all GitHub digests")
    parser.add_argument("--commit", help="Full expected commit SHA, required for --github")
    parser.add_argument("--download", action="store_true", help="Fetch to an empty --dist with --github")
    parser.add_argument("--latest", action="store_true", help="Require latest stable with --github")
    parser.add_argument("--innounp", type=Path, help="Local trusted innounp.exe")
    a = parser.parse_args()
    check(re.fullmatch(r"\d+\.\d+\.\d+(?:-(?:beta|rc)\.\d+)?", a.version, re.ASCII), "Invalid version")
    check(not a.latest or "-" not in a.version, "A preview cannot be latest stable")
    check(not a.github or re.fullmatch("[0-9a-f]{40}", a.commit or ""), "Expected --commit SHA")
    check(a.github or not (a.download or a.latest or a.commit), "Use --github for remote checks")
    check(os.name == "nt", "Windows is required for PE resource checks")
    directory = a.dist.resolve()
    assets = github(a.version, a.commit, a.latest) if a.github else None
    if a.download:
        download(directory, assets)
    checksums(directory, assets)
    versions(directory, a.version, a.commit)
    packages(directory, a.version, a.innounp)
    print("PASS", directory)


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, TypeError, OSError, subprocess.SubprocessError, BadZipFile, struct.error) as error:
        print("FAIL", error, file=sys.stderr)
        sys.exit(1)

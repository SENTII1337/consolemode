"""Read-only, targeted checks for Console Mode settings and catalog drift."""
from __future__ import annotations

import argparse
import collections
import json
from pathlib import Path
import re
import subprocess
import sys
import xml.etree.ElementTree as ET


def source(path: Path) -> str:
    return path.read_text(encoding="utf-8-sig")


def git(path: Path, *args: str) -> str:
    try:
        return subprocess.run(["git", "--no-optional-locks", "-C", str(path), *args],
                              capture_output=True, text=True, timeout=8, check=True).stdout.strip()
    except (OSError, subprocess.SubprocessError):
        return ""


def root_for(path: Path) -> Path:
    path = path.resolve()
    nested = path / "artifacts/fork-prep/consolemode"
    candidates = [p for p in (path, nested) if (p / "src/ConsoleMode/ConsoleMode.csproj").is_file()]
    if not candidates:
        raise ValueError("Brak src/ConsoleMode/ConsoleMode.csproj w podanym katalogu i kopii forka.")
    return next((p for p in candidates if (p / ".git").exists()), candidates[0])


def body(code: str, name: str) -> str:
    # Block-bodied members only. Stop explicitly if the C# layout has changed.
    match = re.search(r"^    (?:private|internal|public) [^\n=;]+\b" + name +
                      r"\([^\n]*\)\s*\n    \{\n(.*?)^    \}", code, re.M | re.S)
    if not match:
        raise ValueError(f"Nie rozpoznano metody {name}. Sprawdź strukturę kodu.")
    return re.sub(r"(?m)^\s*//.*$", "", match[1])


def cases(text: str) -> set[str]:
    clauses = re.findall(r'(?m)^\s*case\s+("[^"]+"(?:\s+or\s+"[^"]+")*)\s*(?:when [^\n:]+)?\s*:', text)
    return {key for clause in clauses for key in re.findall(r'"([^"]+)"', clause)}


def arms(text: str) -> set[str]:
    return set(re.findall(r'(?m)^\s*"([^"]+)"\s*(?:when [^\n=]+)?\s*=>', text))


def routes(app: Path, errors: list[str]) -> int:
    views = app / "ViewModels"
    ui = source(views / "MainViewModel.ConsoleUi.cs")
    panel = source(views / "MainViewModel.SessionMenu.cs")
    toggles = body(ui, "CycleSetting")
    assignments = dict(re.findall(r'case\s+"(\w+)"(?:\s+when [^:\n]+)?:\s*(\w+)\s*=\s*!\2\s*;', toggles))
    apply = body(panel, "PickSessionOptionAsync")
    session_keys = cases(apply) | set(re.findall(r'(?:_sessionPickerKey|\bkey)\s*==\s*"(\w+)"', apply))
    valid = {
        "CycleSettingCommand": (cases(toggles),),
        "OpenPickerCommand": (arms(body(ui, "OpenPickerAsync")), cases(body(ui, "PickOptionAsync"))),
        "OpenShortcutEditorCommand": (arms(body(ui, "OpenShortcutEditor")),),
        "OpenSessionPickerCommand": (cases(body(panel, "OpenSessionPickerAsync")), session_keys),
    }
    counts = collections.Counter()
    for path in [app / "Views/ConsoleHomeView.xaml", app / "SessionMenuView.xaml"]:
        for node in ET.parse(path).iter():
            binding = re.search(r"ViewModel\.(\w+Command)\b", node.get("Command", ""))
            if not binding or binding[1] not in valid:
                continue
            command = binding[1]
            counts[command] += 1
            key = node.get("CommandParameter", "").split(":")[0]
            where = f"{path.name} {command} {key or '(brak parametru)'}"
            for index, choices in enumerate(valid[command]):
                if key not in choices:
                    errors.append(f"{where} – " + ("brak obsługi" if index == 0 else "brak obsługi wybranej wartości"))
            if command == "CycleSettingCommand" and key in assignments:
                rows = [child.get("Text", "") for child in node.iter()]
                shown = re.findall(r"OnOff\(ViewModel\.(\w+)\)", " ".join(rows))
                if shown and assignments[key] not in shown:
                    errors.append(f"{where} – zmienia {assignments[key]}, wyświetla {shown}")
    for name in valid:
        if not counts[name]:
            errors.append(f"Brak rozpoznanych powiązań dla {name}")
    print("Powiązania", ", ".join(f"{key}={counts[key]}" for key in valid))
    return counts.total()


def catalogs(app: Path, errors: list[str]) -> int:
    languages = {}
    for path in sorted((app / "Resources").glob("Strings.*.json")):
        def unique(pairs):
            obj = {}
            for key, value in pairs:
                if key in obj:
                    errors.append(f"{path.name} – powtórzony klucz {key}")
                if not isinstance(value, str) or not value.strip():
                    errors.append(f"{path.name} – brak tekstu dla {key}")
                obj[key] = value if isinstance(value, str) else ""
            return obj
        languages[path.stem.split(".")[-1]] = json.loads(source(path), object_pairs_hook=unique)
    missing = {"de-DE", "en-US", "es-ES", "fr-FR", "pl-PL", "pt-BR", "ru-RU"} - languages.keys()
    if missing:
        errors.append("Brak katalogów " + ", ".join(sorted(missing)))
    base = languages.get("en-US", {})
    if not base:
        raise ValueError("Brak katalogu bazowego en-US.")
    def params(text):
        return collections.Counter(re.findall(r"(?<!\{)\{(\d+)(?:[,:][^{}]+)?\}(?!\})", text))
    for code, values in languages.items():
        for key in sorted(base.keys() ^ values.keys()):
            errors.append(f"{code} – {'nadmiarowy' if key in values else 'brakujący'} klucz {key}")
        for key in sorted(base.keys() & values.keys()):
            if params(base[key]) != params(values[key]):
                errors.append(f"{code} – różne parametry {key}")
    pattern = re.compile(r'\bLocalizationService\.Get\(\s*"(\w+)"\s*[,)]')
    for path in sorted(app.rglob("*.cs")):
        rel = path.relative_to(app)
        if {"obj", "bin"} & set(rel.parts):
            continue
        for key in sorted(set(pattern.findall(source(path))) - base.keys()):
            errors.append(f"{rel} – nieznany klucz {key}")
    print(f"Katalogi {len(languages)}, klucze en-US {len(base)}")
    return len(base)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path.cwd())
    parser.add_argument("--installed-version", help="ProductVersion z właściwości zainstalowanego EXE")
    options = parser.parse_args()
    errors = []
    try:
        root = root_for(options.root)
        app = root / "src/ConsoleMode"
        version = ET.parse(app / "ConsoleMode.csproj").findtext(".//Version")
        commit = git(root, "rev-parse", "HEAD") if (root / ".git").exists() else ""
        branch = git(root, "branch", "--show-current") if commit else ""
        print(f"Źródła {root}\nWersja {version}, Git {branch or '-'} {commit[:12] or 'brak metadanych'}")
        if options.installed_version:
            installed, _, build = options.installed_version.partition("+")
            if installed != version:
                errors.append(f"Inna wersja w instalacji ({installed}) i w źródłach ({version}).")
            if re.fullmatch(r"[a-fA-F0-9]{7,40}", build) and commit and not commit.startswith(build.lower()):
                print("Uwaga, kod instalacji i bieżący HEAD mają różne identyfikatory.")
        routes(app, errors)
        catalogs(app, errors)
    except (OSError, ValueError, ET.ParseError) as error:
        print(f"Nie udało się dokończyć kontroli. {error}", file=sys.stderr)
        return 2
    for error in errors[:40]:
        print("!", error)
    print(f"Liczba problemów w sprawdzonym zakresie {len(errors)}")
    return int(bool(errors))


if __name__ == "__main__":
    sys.exit(main())

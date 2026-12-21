"""Export reviewed Console Mode instructions and skills locally. Uses only Python's standard library."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import re
import stat
import sys
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

# Files are opt-in. Never walk the working tree or the home directory to collect context.
SKILLS = {
    "audit": ("check_options.py",),
    "build": (),
    "cleanup": (),
    "dev": (),
    "handoff": ("export_context.py",),
    "perf": (),
    "release": ("verify_release.py", "Test-ReleaseFeed.ps1"),
    "rtss": (),
    "tv": (),
    "winui": ("Layout.cs", "UiProbe.cs", "run_probe.py"),
}
EXCLUDE = (
    r"(?i)(?:[a-z]:[\\/]+(?:Users|Documents and Settings)[\\/]+|/(?:Users|home)/)[^/\\\s]+",
    r"(?i)-----BEGIN (?:[A-Z0-9 ]+ )?PRIVATE KEY-----",
    r"(?:gh[pousr]_|github_pat_|sk-ant-|sk-proj-)[a-zA-Z0-9_-]{12,}",
    r"(?i)\b(?:password|passwd|passphrase|pin|hasło|haslo|api[_-]?key|secret|token)\s*[:=]\s*['\x22]?[^\s'\x22]{3,}",
    r"(?i)https?://[^/\s]+:[^/\s]+@|[?&](?:access_token|sig|token|key)=[^&\s]+",
    r"(?i)\bS-1-5-21-(?:\d+-){2,}\d+\b",
    r"(?i)\b[\w.+-]+@[\w-]+(?:\.[\w-]+)+\b",
)

INTRO = """Console Mode • przeniesienie kontekstu

Pierwsza wiadomość do wklejenia

Przejmij kontekst Console Mode. Odpowiedz po polsku. Na podstawie przekazanych materiałów podsumuj stan projektu, wskaż najważniejszą niewiadomą i zaproponuj jeden test bez sprzętu. Na razie niczego nie zmieniaj, nie uruchamiaj prób ręcznych i niczego nie publikuj.

Claude w przeglądarce
Dodaj ConsoleMode-Kontekst.txt do wiedzy projektu lub załącz go do pierwszej rozmowy. Wklej wiadomość powyżej. Jeżeli asystent ma tylko tekst, nie zakładaj, że widzi aktualne pliki, terminal lub Git. Po zmianie etapu zastąp stary skrót aktualnym.
https://support.claude.com/en/articles/9519177-how-can-i-create-and-manage-projects

Opcjonalne instrukcje projektu dla kolejnych rozmów
Rozmawiaj ze mną po polsku. Zacznij od ConsoleMode-Kontekst.txt i sprawdź datę. Oddziel historię od bieżącego zlecenia. Jeśli pracujesz tylko w czacie, po zakończeniu etapu przygotuj krótki wpis do HANDOFF.md z decyzjami, zmianami, wynikami testów i następnym krokiem. Nie zakładaj, że pliki lub inne rozmowy aktualizują się automatycznie.

Claude Code
Na tym komputerze otwórz właściwy folder Git zawierający CLAUDE.md, CONTEXT.md i ConsoleMode.sln. W starszym układzie to podfolder artifacts/fork-prep/consolemode. Możesz wkleić tę samą wiadomość.
Na innym komputerze pobierz repozytorium https://github.com/SENTII1337/consolemode i porównaj zawartość ConsoleMode-Claude-Code.zip z katalogiem głównym klonu. Dodaj pliki z ZIP, w tym ukryty katalog .claude, zachowując ewentualne własne zmiany. Zestaw wymaga klonu z AGENTS.md. Sam ZIP zawiera instrukcje i narzędzia, bez kodu aplikacji i bez historii Git.
https://code.claude.com/docs/en/memory
https://code.claude.com/docs/en/skills

Wspólna praca
Na początek możesz zlecić jednemu asystentowi przegląd, a drugiemu implementację. Przy równoległej edycji rozdziel zakres i drzewa robocze. Po każdym etapie aktualizuj HANDOFF.md, a przy zmianie bieżącego stanu także CONTEXT.md. Nową paczkę lokalną przygotuje /consolemode-handoff. Eksport nie synchronizuje rozmów i nie wysyła plików do żadnej usługi.
"""


def verify(condition, message):
    if not condition:
        raise ValueError(message)


def load(root, name):
    path = root / name
    verify(path.is_file() and path.resolve() == path and path.stat().st_size <= 256 * 1024, f"Invalid input: {name}")
    for ancestor in (path, *path.parents):
        if ancestor == root:
            break
        attributes = getattr(ancestor.lstat(), "st_file_attributes", 0)
        verify(not ancestor.is_symlink() and not attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT, f"Link: {name}")
    raw = path.read_bytes()
    text = raw.decode("utf-8-sig")
    verify(bool(text.strip()) and "\x00" not in text, f"Missing text: {name}")
    for rule in EXCLUDE:
        verify(not re.search(rule, text), f"Review potentially private content in {name}")
    if name.endswith(".py"):
        compile(text, name, "exec")
    if name.endswith("SKILL.md"):
        front = text.replace("\r\n", "\n").split("---\n", 2)
        verify(len(front) == 3 and not front[0] and f"name: {path.parent.name}" in front[1].splitlines()
               and re.search(r"^description: \S", front[1], re.M), f"Invalid skill metadata: {name}")
    return raw


def collect(root):
    verify((root / "ConsoleMode.sln").is_file() and (root / "AGENTS.md").is_file(), "Expected the project root")
    names = ["CLAUDE.md", "CONTEXT.md"]
    for slug, scripts in SKILLS.items():
        folder = f".claude/skills/consolemode-{slug}"
        names.append(f"{folder}/SKILL.md")
        names.extend(f"{folder}/scripts/{f}" for f in scripts)
    bundle = {name: load(root, name) for name in names}
    instructions = bundle["CLAUDE.md"].decode("utf-8-sig")
    imports = [line.strip() for line in instructions.splitlines() if line.strip().startswith("@")]
    context = bundle["CONTEXT.md"].decode("utf-8-sig")
    verify(imports == ["@AGENTS.md", "@CONTEXT.md"] and instructions.count("@") == 2
           and "@" not in context, "Review the Claude imports")
    verify("SENTII1337/consolemode" in context and "HANDOFF.md" in context, "Wrong context")
    return bundle


def export(root, out):
    verify(out != root and root not in out.parents, "Choose an output path outside the repository")
    verify(not out.exists(), "Use a new folder to preserve previous exports")
    files = collect(root)
    out.mkdir(parents=True, exist_ok=False)
    (out / "START.txt").write_bytes(INTRO.encode("utf-8"))
    (out / "ConsoleMode-Kontekst.txt").write_bytes(files["CONTEXT.md"])
    package = out / "ConsoleMode-Claude-Code.zip"
    with ZipFile(package, "x") as z:
        for name, data in files.items():
            # A handoff rebuilt after extraction should match, irrespective of local file times.
            entry = ZipInfo(name)
            entry.create_system = 3
            entry.external_attr = 0o100644 << 16
            z.writestr(entry, data, compress_type=ZIP_DEFLATED, compresslevel=9)
    with ZipFile(package) as z:
        verify(z.testzip() is None and z.namelist() == list(files), "ZIP manifest mismatch")
        for name, data in files.items():
            verify(z.read(name) == data, f"ZIP mismatch for {name}")
    print(f"PASS {len(SKILLS)} skills, {len(files)} verified ZIP entries")
    for path in sorted(out.iterdir()):
        print(sha256(path.read_bytes()).hexdigest(), path.name)


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path.cwd())
    parser.add_argument("--out", type=Path, required=True, help="New directory outside the project")
    args = parser.parse_args()
    try:
        export(args.root.resolve(), args.out.resolve())
    except (OSError, ValueError, SyntaxError) as error:
        print("FAIL", error, file=sys.stderr)
        sys.exit(1)

---
name: consolemode-handoff
description: Przenoszenie kontekstu Console Mode między Claude Code, czatem Claude, Codex i Gemini. Użyj przy zmianie asystenta lub prośbie o odświeżenie notatek i przygotowanie lokalnej paczki do kontynuacji.
---

# Przekazanie projektu Console Mode

## Aktualny stan

- Odszukaj repozytorium `SENTII1337/consolemode` z `ConsoleMode.sln`. Przy dwóch kopiach na pulpicie właściwa jest w `artifacts/fork-prep/consolemode`. Potwierdź przez Git i odczytaj lokalne zmiany.
- Porównaj `CONTEXT.md`, początek `HANDOFF.md`, historię Git i `ROADMAP.md`. Rozdziel kod roboczy, ostatnie zweryfikowane wydanie i instalację użytkownika. Jeśli brakuje dostępu do stanu bieżącego, zachowaj datę ostatniej weryfikacji. Wcześniejsze zgody są ograniczone do zadań, dla których zostały udzielone.
- Jeżeli zadanie obejmuje zapis, dopisz u góry `HANDOFF.md` sprawdzone wyniki, decyzje, blokady oraz dalsze kroki. Przy zmianie stanu projektu zaktualizuj skrót `CONTEXT.md`. Uwzględnij wykonawcę i rewizję. Przeczytaj początek dziennika ponownie przed zapisem, aby zachować wpisy współpracowników.
- Dostosuj `CLAUDE.md` lub `GEMINI.md` tylko wtedy, gdy zmienia się sposób pracy. Zachowaj wspólne zasady z `AGENTS.md`. Użytkownik może chcieć samej informacji o stanie. W takim przypadku wystarcza odczyt.

## Przenośny eksport

Po sprawdzeniu treści do udostępnienia uruchom ręcznie z katalogu repozytorium w PowerShell (Python 3.11+). Wybierz nowy folder wynikowy poza repozytorium.

    $folder = 'ConsoleMode-Claude-' + (Get-Date -Format 'yyyyMMdd-HHmmss')
    $out = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) $folder
    python -B .claude/skills/consolemode-handoff/scripts/export_context.py --root . --out $out

Skrypt pobiera tylko `CONTEXT.md`, `CLAUDE.md` oraz wskazane instrukcje i narzędzia z `.claude/skills`. Przygotowuje TXT dla czatu, krótki start i ZIP do uzupełnienia klonu. Nie wysyła danych i nie nadpisuje starszych paczek. Po zmianie zestawu skilli sprawdź jawny wykaz plików w `.claude/skills/consolemode-handoff/scripts/export_context.py`.

Nie dokładaj całego dziennika, katalogu domowego, logów VM, ustawień aplikacji, zrzutów pulpitu, sekretów ani tożsamości kont. Filtr wykrywa tylko typowe wzorce. Obejrzyj tekst, listę plików ZIP i wynik weryfikacji. Podaj użytkownikowi ścieżki do gotowych plików oraz jedno krótkie polecenie startowe.

---
name: consolemode-dev
description: Zmiany funkcji, naprawy błędów sesji, testy i lokalizacja w aplikacji Windows Console Mode (SENTII1337/consolemode).
---

# Console Mode — Rozwój i testy

Pracuj w katalogu z ConsoleMode.sln i właściwym repozytorium Git. W układzie z kopią na pulpicie sprawdź też artifacts/fork-prep/consolemode. Potwierdź gałąź i stan zmian.

Przeczytaj AGENTS.md i bieżące zadania w ROADMAP.md. Zabezpiecz lokalne zmiany i pracuj na osobnej gałęzi. Sprawdź istniejące usługi przed dodaniem następnej.

- Przy błędach powrotu do pulpitu prześledź ConsoleEngine, SessionOperations, SessionJournal i SessionRecovery. Sprawdź przerwane wejście, powtórne wyjście i odmowę odczytu dziennika. Zachowaj ostatni poprawny stan do czasu przywrócenia lub wyraźnej decyzji użytkownika. Limit ponowień automatycznych nie powinien blokować ręcznego odzyskania.
- Wydziel logikę niezależną od Win32 do pliku dołączonego w tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj. Najpierw odtwórz błąd testem. Po poprawce uruchom pełny zestaw.
- Teksty interfejsu dodaj do wszystkich Strings.*.json w Resources, w tym pl-PL. Zachowaj parametry formatowania. Logi AppLog pisz po portugalsku.
- Aktualizuj oba changelogi dla zmian widocznych w aplikacji, odpowiednie tłumaczenia dokumentacji i postęp w ROADMAP.md. Użyj rzeczywistego numeru PR, gdy istnieje. Twórz tematyczne commity po angielsku w formacie Conventional Commits.

Testy uruchom poleceniem `dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj` po zmianach kodu. WinUI 3 kompiluj na Windows. Niewykonane próby sprzętowe zapisz po portugalsku jako checklistę w docs/TESTING.md.

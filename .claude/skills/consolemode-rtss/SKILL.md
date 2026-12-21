---
name: consolemode-rtss
description: Wykrywanie RivaTuner Statistics Server (RTSS lub RTTS), instalacja przez WinGet, brak FPS w nakładce lub przywracanie limitu w Console Mode.
---

# Console Mode — RTSS i nakładka

Pracuj w katalogu z ConsoleMode.sln i właściwym repozytorium Git. W układzie z kopią na pulpicie sprawdź też artifacts/fork-prep/consolemode. Potwierdź gałąź i stan zmian.

Prześledź RtssDiscovery, RtssSetup i RtssService. Zbierz osobno ścieżkę instalacji, wersję, działanie procesu i obecność rtss-cli.exe. W RtssStatus Installed zależy od ścieżki, a Ready od instalacji i CLI. Sprawdź aktualne definicje w kodzie. Sam proces nie dowodzi dostępności odczytu FPS.

Przy braku odczytu sprawdź RtssSharedMemory i RtssOverlay. Przy problemach z limitem sprawdź RtssLimitSession, poprzedni limit i jego przywrócenie po anulowaniu lub awarii.

W interfejsie instalacja przez WinGet zaczyna się po kliknięciu użytkownika. Przy braku pakietu zachowaj propozycję strony Guru3D. Nie uruchamiaj instalacji podczas samej diagnostyki. RtssInstallAttempt może pozostać aktywna po upływie czasu oczekiwania interfejsu. Sprawdź powtórne kliknięcie, ręczne odświeżenie po zakończeniu i anulowanie instalatora. Do testów używaj kontrolowanego zadania zamiast rzeczywistego instalatora.

Testy uruchom poleceniem `dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj` po zmianach kodu. WinUI 3 kompiluj na Windows. Niewykonane próby sprzętowe zapisz po portugalsku jako checklistę w docs/TESTING.md.

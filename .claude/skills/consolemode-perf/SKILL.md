---
name: consolemode-perf
description: Pomiar i optymalizacja CPU, RAM, uchwytów i pracy w tle Console Mode w trakcie gry, w menu lub zasobniku.
---

# Console Mode — Wydajność

Pracuj w katalogu z ConsoleMode.sln i właściwym repozytorium Git. W układzie z kopią na pulpicie sprawdź też artifacts/fork-prep/consolemode. Potwierdź gałąź i stan zmian.

Przeczytaj docs/PERFORMANCE.md, jeśli jest dostępny. Wybierz PID po ścieżce i wersji pliku. Odnotuj, czy mierzysz instalację użytkownika, czy lokalny build. Pozwól procesowi się ustabilizować.

W PowerShell ustaw $targetId na sprawdzony PID. Przykład pomiaru

    ./build/Measure-ConsoleMode.ps1 -TargetProcessId $targetId -Scenario Tray -Samples 5 -Seconds 10

Tray, Menu, Game i ControllerMouse są etykietami. Skrypt nie przełącza stanu aplikacji. Porównuj ten sam scenariusz, kontroler, układ ekranów, tryb kompilacji i ustawienia. CPUOneCorePct odnosi się do jednego rdzenia logicznego. Podaj medianę i zakres próbek, WorkingSetMB i PrivateMB osobno. Sprawdź trend Handles i Threads po kilku cyklach otwarcia i zamknięcia menu.

Przy wzroście kosztu sprawdź czas życia timerów, anulowanie, subskrypcje, HardwareMonitor i OverlayUpdates. Zachowaj reakcję na kontroler. Po zmianie powtórz pomiar. Wynik CPU nie jest pomiarem FPS. Gdy brak porównywalnego procesu, jasno oddziel obserwacje kodu od wyników pomiaru.

Testy uruchom poleceniem `dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj` po zmianach kodu. WinUI 3 kompiluj na Windows. Niewykonane próby sprzętowe zapisz po portugalsku jako checklistę w docs/TESTING.md.

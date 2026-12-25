---
name: consolemode-tv
description: Diagnoza wybudzania, wyboru HDMI, 4K, HDR, VRR i przywracania ekranów w Console Mode dla Samsung Tizen, Android TV lub Google TV.
---

# Console Mode — Telewizory i ekrany

Pracuj w katalogu z ConsoleMode.sln i właściwym repozytorium Git. W układzie z kopią na pulpicie sprawdź też artifacts/fork-prep/consolemode. Potwierdź gałąź i stan zmian.

Rozdziel wykrycie urządzenia, wybudzenie, autoryzację, wybór wejścia i ustawienie trybu Windows. Ustal ostatni potwierdzony etap. Zacznij w src/ConsoleMode/Services/Tv od TvControlService i ITvController.

- Samsung Tizen prowadzi przez SamsungDiscovery, SamsungIpControl, SamsungPairingStore i SamsungInputService. Rozróżnij brak odpowiedzi, odmowę parowania i nieobsługiwane wejście.
- Android TV i Google TV prowadzą przez AndroidTvController, AdbClient i AdbShellOutput. Rozróżnij dostępność hosta i autoryzację ADB. Nie ujawniaj kluczy ani tokenów.
- Po stronie Windows sprawdź identyfikację DisplayIdentity, dopasowanie DisplayModeMatch, HdrSession, VrrSession i DisplayRestorePlan. Samo wykrycie HDMI nie potwierdza dostępności 120 Hz, HDR ani VRR.

Przy pracy nad kodem korzystaj z atrap odpowiedzi i testów dopasowania ekranów. Polecenia sterujące rzeczywistym TV lub pulpitem wykonuj wyłącznie w zakresie zleconego testu. Uwzględnij niedostępny TV, opóźnione pojawienie się ekranu, anulowanie i powrót do poprzedniego układu.

Testy uruchom poleceniem `dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj` po zmianach kodu. WinUI 3 kompiluj na Windows. Niewykonane próby sprzętowe zapisz po portugalsku jako checklistę w docs/TESTING.md.

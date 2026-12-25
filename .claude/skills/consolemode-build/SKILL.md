---
name: consolemode-build
description: Budowanie i weryfikacja instalatora Inno Setup, Portable EXE i ZIP oraz przygotowanie wydania forka SENTII1337/consolemode.
---

# Console Mode — Instalator i paczki

Pracuj w katalogu z ConsoleMode.sln i właściwym repozytorium Git. W układzie z kopią na pulpicie sprawdź też artifacts/fork-prep/consolemode. Potwierdź gałąź i stan zmian.

Sprawdź wersję w src/ConsoleMode/ConsoleMode.csproj, aktualny commit i lokalne zmiany. Zachowaj wcześniejsze paczki przed ponownym użyciem dist. Przygotowując wydanie forka, sprawdź numeryczną wersję i adres aktualizacji w UpdateChannel oraz UpdateService. Zachowaj historyczne tagi.

Uruchom testy. Na Windows sprawdź parametry build/Publish-ConsoleMode.ps1 i dostępność .NET SDK oraz kompilatora Inno Setup dla instalatora. Przykład dla samego instalatora w oddzielnej kopii źródeł

    ./build/Publish-ConsoleMode.ps1 -Runtime x64 -Target Installer

Dostępne cele sprawdź w ValidateSet. Portable buduje pojedynczy EXE, PortableZip tworzy ZIP, All przygotowuje komplet. Po udanym zakończeniu sprawdź świeżość i architekturę wyników w dist, wylicz SHA-256 poleceniem Get-FileHash i zweryfikuj zawartość ZIP, jeśli powstał. Sprawdź brak ConsoleMode_Data w paczkach. ZIP aktualizuje się ręcznie.

Budowanie kończy się przekazaniem ścieżek do paczek. Instalacja, zatrzymanie działającej aplikacji oraz publikacja wymagają odpowiedniego zlecenia. Przed zleconą publikacją potwierdź właściciela forka, commit i wersję. Push tagu v* lub workflow release z publish uruchamia publikację.

Testy uruchom poleceniem `dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj`.

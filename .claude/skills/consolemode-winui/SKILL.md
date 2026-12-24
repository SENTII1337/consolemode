---
name: consolemode-winui
description: Izolowany test regresji interfejsu Console Mode na Windows. Sprawdza faktyczne wiązania WinUI, nawigację, fokus dialogów, edycję profili i historii, klawiaturę oraz pozycję wyszukiwarki nad kategoriami w siedmiu językach.
---

# Test ustawień Console Mode

Użyj przy zmianach w `ConsoleHomeView`, dialogach, modelu ustawień lub układzie na telewizorze. Statyczny audyt obejmuje inne kwestie, takie jak martwe opcje i powiązania konfiguracji.

Uruchom w sesji graficznej Windows w katalogu zaufanego repozytorium z `ConsoleMode.sln`. Skrypt wymaga Pythona 3.11+, Git i .NET 8. Ścieżka `--sdk` wskazuje katalog z dotnet.exe i może być pominięta, gdy aktywny jest odpowiedni SDK. Wybierz nowy folder wyników poza źródłami aplikacji.

    python .claude/skills/consolemode-winui/scripts/run_probe.py --root KATALOG_REPO --out NOWY_KATALOG --sdk KATALOG_DOTNET

Skrypt kopiuje bieżące źródła do nowego folderu tymczasowego. Zastępuje start aplikacji przebiegiem testowym tylko w tej kopii. Wykorzystuje syntetyczne profile i urządzenia, zapisuje konfigurację w kopii przenośnej, odłącza odczyt pada, renderuje okno poza ekranem i wywołuje kontrolki przez nawigator. Nie włącza sesji konsolowej. Program testowy wymaga obecności znacznika z tego uruchomienia. Nie uruchamiaj go w katalogu użytkowej instalacji.

- `audit.out` zawiera wyniki testów. Sukces wymaga końcowego `DONE`, obu zerowych liczników błędów oraz pełnej macierzy układu i położenia wyszukiwania. Obejrzyj też zrzuty `*-pl.png`, `*-de.png` i `*-ru.png` (karty, dialogi, małe okna i `menu-*` z panelem nad grą) pod kątem ucięcia tekstu i kontrastu.
- W razie niezgodności z nowym źródłem sprawdź komunikat skryptu i `build.log`. Dostosuj odpowiedni fragment w `.claude/skills/consolemode-winui/scripts/run_probe.py`, `.claude/skills/consolemode-winui/scripts/UiProbe.cs` lub `.claude/skills/consolemode-winui/scripts/Layout.cs`. Zachowaj izolację procesu i danych. Zmiany produkcyjne wprowadzaj tylko dla potwierdzonego błędu aplikacji.
- Przekaż wynik oddzielnie od testów .NET i sprzętowych. Fizyczne pady, skalowanie na TV, przełączanie ekranów, Steam Input i rzeczywiste launchery wymagają prób opisanych w `docs/TESTING.md`.

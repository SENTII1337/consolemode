---
name: consolemode-audit
description: Audyt błędnych, martwych i niespójnych opcji w Console Mode na Windows. Używaj do kontroli XAML i poleceń MVVM, zapisu profilu, regresji po zmianie wersji, menu sesji oraz tłumaczeń w forku SENTII1337/consolemode.
---

# Audyt ustawień Console Mode

## Ustal wersję

Sprawdź katalog z `ConsoleMode.sln`, gałąź i `git status --short --branch`. Przeczytaj `AGENTS.md`. Na pulpicie może istnieć starszy ZIP z repozytorium wewnątrz `artifacts/fork-prep/consolemode`. Zweryfikuj ścieżkę źródeł wypisaną przez skrypt przed edycją. Jeśli są dwie kopie Git, wskaż właściwą wprost.

Z katalogu projektu uruchom w PowerShell kontrolę bez zapisu. Użyj Pythona 3.10 lub nowszego. Parametr `--installed-version` jest opcjonalny.

    $env:PYTHONUTF8 = '1'
    $audit = Join-Path (Get-Location) '.claude/skills/consolemode-audit/scripts/check_options.py'
    $exe = Join-Path $env:LOCALAPPDATA 'Programs/Console Mode/ConsoleMode.exe'
    if (Test-Path -LiteralPath $exe) {
        python $audit --root . --installed-version (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
    } else {
        python $audit --root .
    }

Porównaj wersję i skrót commitu. Ta sama wersja liczbowa może obejmować lokalne poprawki. Skrypt sprawdza stałe parametry przełączników, list i skrótów, część par wyświetlana wartość / polecenie, bezpośrednie klucze tłumaczeń i zgodność katalogów. Kod 0 oznacza brak wykrytych rozbieżności w tym zakresie, 1 wykrytą rozbieżność, 2 niepełną kontrolę. Po zmianie struktury C# zweryfikuj dopasowania ręcznie. Polecenia dynamiczne i faktyczne działanie kontrolek wymagają oddzielnej próby.

## Odtwórz i zweryfikuj

1. Prześledź opcję z `Views/ConsoleHomeView.xaml` albo `SessionMenuView.xaml` przez `MainViewModel.*`, `BuildConfig`, `ConfigStore`, silnik oraz ponowne `Apply`. Porównaj stan widoczny, zapisany i rzeczywiście zastosowany.
2. Użyj syntetycznego profilu w osobnym katalogu. Zasymuluj odmowę zapisu i opóźnioną odpowiedź. Przetestuj zmianę innego ustawienia, anulowanie, restart i zmianę języka. Sprawdź pulpit, aktywne menu natywne oraz powrót. Dla każdej niedostępnej opcji porównaj `IsEnabled`, `CanExecute` i warunek wewnątrz metody.
3. Dla TV sprawdź Samsung → Android TV → wyłączone → Samsung, ten sam telewizor bez MAC lub identyfikatora oraz inne urządzenie ze starym IP. Dla RTSS rozdziel instalację, dostępność CLI, ustawienie gry i ręczny limit zewnętrzny. Zastępuj usługi systemowe kontrolowanymi atrapami. Zwykła druga instancja może przekazywać polecenia do działającej aplikacji.
4. Jeżeli zlecono poprawki, dodaj test regresji i uruchom `dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj`. Kod niezależny od WinUI dołącz do projektu testowego. Na Windows zbuduj także aplikację. Dla sprzętu zapisz procedurę w `docs/TESTING.md`. Przeprowadź ponownie kontrolę powiązań i zanotuj zakres, wynik oraz ograniczenia.
5. Oddziel ustalenia potwierdzone od hipotez. Pomijaj adresy sieciowe, identyfikatory sprzętu, tokeny i pełne logi. W raporcie rozróżnij gałąź lokalną, bieżącą instalację i opublikowane wydanie.

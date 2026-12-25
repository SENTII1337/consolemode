# Console Mode — przekazanie prac

## Optymalizacja wersji w Rust — 25.12.2026

- **Zakres.** Autor: Claude Code, na zlecenie użytkownika (opis „Rust Performance & Optimization Overhaul”). Gałąź `claude/project-thread-lbsavn`, [PR #6](https://github.com/SENTII1337/consolemode/pull/6), od `31fab42` do `9e59f4d`. Kodu C# nie zmieniano. Pełny opis, liczby i lista poprawionych błędów: [OPTIMIZATION_REPORT.md](OPTIMIZATION_REPORT.md).
- **Zmiany.** Zdarzenia Windows zamiast odpytywania w sesji i przy padach. Karta graficzna zwalniana po zamknięciu okna. Czekanie na stan ekranu zamiast stałych przerw. Odzyskiwanie pulpitu po zabiciu programu (strażnik obok sesji), zaniku prądu (wpis `ConsoleModeRecovery` w autostarcie na czas sesji), błędzie wewnętrznym i zamknięciu Windows. Wydanie kompilowane pod rozmiar, a rysowanie i obrazy pod szybkość.
- **Wyniki.** 293 testy w `crates/cm-core/tests` (wcześniej zero), CI zielone dla `9e59f4d`. Na serwerze GitHub z Windows 11, bez karty graficznej, pada i TV: w grze 0,5 zamiast 6,1–6,3 budzenia na sekundę, w zasobniku po zamknięciu okna 14 zamiast 65 MB, plik 25,3 zamiast 29,6 MB. Wejście w tryb konsoli jest dłuższe o 1–2 ms.
- **Pomiary.** `crates/cm-measure` mierzy gotowy program z zewnątrz. Zadanie „Measure the Rust version” porównuje dwa commity i rusza samo po zmianie w `crates/cm-measure` lub `Cargo.toml`.
- **Ograniczenia.** Nic nie było sprawdzone na prawdziwym PC z padem i TV. Wpływu na gry nie zmierzono. Próby w Wine używały udawanego pada, a przełączanie ekranów przeszło tylko testy na udawanym komputerze.
- **Następny krok.** Kompilacja na PC według [crates/README.md](crates/README.md) i próby z `docs/TESTING.md`, sekcja „Versão em Rust”, od wejścia, powrotu i zabicia programu w sesji. Do tego czasu nie scalać PR #6.

## Wersja w Rust uruchomiona naprawdę w Wine, poprawki — 24.12.2026

- **Zakres.** Autor: Claude Code, na zlecenie użytkownika („Kontynuuj”). Gałąź `claude/project-thread-lbsavn`, [PR #6](https://github.com/SENTII1337/consolemode/pull/6). Prawdziwy program, nie podgląd, przeszedł pod Wine całą drogę: pierwsza konfiguracja, zasobnik, wejście w tryb konsoli, panel, powrót, odzyskanie przerwanej sesji i skrót awaryjny. Potem to samo z udawanym padem Xbox (zastępcza biblioteka XInput) i z trzema udawanymi ekranami: dwa na biurku i telewizor, który włącza się dopiero na start.
- **Naprawione, start.** Program zamykał się zaraz po starcie (COM), okno się nie otwierało, ustawienia nie zapisywały się drugi raz, karty dało się klikać pod pierwszą konfiguracją.
- **Naprawione, sesja.** Panel w grze i pytanie o obraz się nie pokazywały. Po zmianie rozdzielczości klawiatura trafiała do gry, a panel wystawał poza ekran. Pytanie o obraz przepadało, gdy Windows przez chwilę nie widział żadnego ekranu. Po sesji okno wraca na ten ekran biurka, na którym było. Gdy telewizor znika i wraca, panel i menu idą za ekranem, a zasłony nie zabierają klawiatury.
- **Naprawione, ustawienia.** Wybór rozdzielczości dla wyłączonego telewizora ustawiał najwyższą zgadywaną częstotliwość (300 Hz) i sesja nie ruszała. Test telewizora mówił, że telewizor odpowiedział, gdy wysłał tylko sygnał wybudzenia.
- **Naprawione, pad.** Zaznaczenie trafiało w złą kategorię, w panelu nie było go widać, prawa gałka nic nie przewijała, a „Dalej” w pierwszej konfiguracji nie brało proponowanego ekranu.
- **Próba na PC.** Użytkownik zaktualizował Rust do 1.101. Kompilacja stanęła na braku CMake (`winget install Kitware.CMake`). Wyniku dalszej próby jeszcze nie ma.
- **Ograniczenia.** Wine to nie Windows. Zmiany ekranów były udawane, bo Wine nie ma `SetDisplayConfig`. Niesprawdzone pozostają: prawdziwy Windows, pad, telewizor, HDR, VRR, RTSS, dźwięk i przełączanie kont.
- **Następny krok.** Optymalizacja całego kodu Rust według nowego opisu użytkownika z 24.12.2026. Ten opis znosi wcześniejszy zakaz testów i pomiarów. Wypychać wolno tylko gałąź PR #6. Scalanie, `main` i wydania pozostają decyzją użytkownika.

## Nowa wersja w Rust: ekrany, teksty i pierwsza kompilacja — 24.12.2026

- **Zmiany.** Autor: Claude Code, na zlecenie użytkownika. Gałąź `claude/project-thread-lbsavn`, wyprowadzona z `przeniesienie-rust` (`7215999`), [PR #6](https://github.com/SENTII1337/consolemode/pull/6) do `main`. Kod jest w `crates/` (`cm-app`, `cm-ui`, `cm-core`, `cm-platform`), wersja 2.0.0-alpha.1. Doszły arkusze (listy, pytania, klawiatura ekranowa, wyszukiwanie, nagrywanie skrótu, test pada), Sesja i System, panel w grze, okna pytań i dymków, pierwsze uruchomienie, animacje startowe, start programu i obsługa okien. Teksty są w 7 językach w `crates/cm-app/locales`, a kompilacja przerywa się, gdy w którymś brakuje klucza lub znacznika.
- **CI.** Nowe zadanie „Build the Rust version” kompiluje program na Windows. Dotychczasowych kontroli nie zmieniono.
- **Wyniki.** Kompilacja na Windows w GitHub Actions przeszła dla `54eaa90`, tak samo dotychczasowe CI wersji C#. Przechodzi też kompilacja z Linuksa (cel `x86_64-pc-windows-gnu`). Program w trybie podglądu, z udawanym komputerem, uruchomiono pod Wine. Obejrzano karty, wszystkie kategorie, arkusze, pytania, cztery kroki pierwszego uruchomienia, trzy animacje startowe i panel z całym przewodnikiem, na zmianę w różnych językach, w motywie jasnym i czarnym, w wysokim kontraście i z tekstem 150%.
- **Naprawione po obejrzeniu.** Przyciski w komunikatach nie odcinały się od tła. Długie nazwy kategorii były ucięte. Start nie mieścił się przy 1280 × 720 i nie miał paska przewijania. Przechodzenie padem: przewodnik po panelu utykał na drugim kroku, „w dół” z ostatniej kategorii przeskakiwało do ustawień obok, z listy trafiało się na „Skonfiguruj później” zamiast na „Dalej”, a pierwsze uruchomienie zaznacza teraz sugerowany ekran, także gdy lista wczyta się z opóźnieniem.
- **Ograniczenia.** Testów automatycznych nie uruchamiano ręcznie ani nie zmieniano, bo zabrania tego opis zadania. Wersja Rust nie ma własnych testów w CI. Programu nie uruchomiono na prawdziwym Windows, więc niesprawdzone są: sesja, przełączanie ekranów, dźwięk, pad, TV, HDR, RTSS, przełączanie kont, czytnik ekranu i przywracanie pulpitu. Podgląd pod Wine używał zastępczego kroju zamiast Segoe UI. Wersji Release i instalatora nie budowano. Dzienniki zmian i README opisują nadal wersję C#, bo żadna paczka nie zawiera jeszcze wersji Rust.
- **Narzędzia.** Potrzebny jest nowszy Rust niż 1.97 (`rustup update stable`), CMake i narzędzia C++ z Visual Studio. Podgląd: `cargo run -p cm-app --features preview -- --preview pl-PL home 1280x720 obraz.png`. Dopisek `press=down,confirm` naciska przyciski udawanego pada.
- **Następny krok.** Kompilacja na PC (`cargo build --release -p cm-app`) i próba według `docs/TESTING.md`, sekcja „Versão em Rust”. Do tego czasu nie scalać PR #6.

## Poprawki po próbie i instalator 1.7.6-beta.2 — 23.12.2026

- **Zmiany.** Autor: Claude Code, na zlecenie użytkownika. Gałąź `docs/claude-project-context` na `4d64486`, lokalnie, bez commita. Naprawiono trzy błędy z próby poniżej. (1) Lewy przycisk przewodnika w menu ma szerokość `Auto`, główny resztę (ucięty był też tekst rosyjski). (2) Wartości w Sesji zawijają się do dwóch linii. (3) Nowy `Controls/RowName.cs`, włączony w stylu `ConsoleRow`, nazywa wiersze dla czytnika ekranu według pierwszego tekstu. Własne `AutomationProperties.Name` ma pierwszeństwo.
- **Sonda.** Nowe kontrole: teksty w Sesji i przyciski przewodnika w 7 językach oraz nazwy przycisków na kartach, w kategoriach i w menu. Na starym kodzie wykrywają wszystkie trzy błędy.
- **Wyniki.** 2181/2181 testów Release, 174/174 kontroli WinUI, audyt bez rozbieżności. Paczka sprawdzona w prawdziwym oknie: kolejne starty ok. 0,6 s, pierwszy start świeżej paczki 3,2 s.
- **Instalator.** `dist/1.7.6-beta.2` z sumą SHA-256. Bez podpisu, taga i publikacji. Nie uruchamiano go i nie instalowano.
- **Ograniczenia.** Bez sesji, pada, TV i próby z Narratorem. Czytnik dostaje nazwę wiersza, bez bieżącej wartości.
- **Następny krok.** Instalacja i próba sesji przez użytkownika według `docs/TESTING.md`, sekcja „Interface nova”.

## Próba 1.7.6-beta.1 w prawdziwym oknie — 23.12.2026

- **Zakres.** Autor: Claude Code. Zbudowana aplikacja z kopią ustawień użytkownika (bez sekcji `tv` i bez dźwięków), w trybie przenośnym. Sesji nie uruchamiano, kodu nie zmieniano.
- **Działa.** Okno po ok. 0,6 s, trzy karty, wykrycie 3 ekranów, `status` i `show` przez pipe, `consolemode://menu` z drugiej instancji, otwarcie i zamknięcie menu, zamknięcie okna do zasobnika przy ustawionym skrócie pada.
- **Znalezione, nienaprawione.** (1) Po polsku przycisk „Rozpocznij przewodnik” w zaproszeniu do przewodnika menu jest ucięty (`TourPrimaryButton` w `SessionMenuView.xaml`). (2) W Sesji ucięta jest wartość „Wyjście pojawiające się po podłączeniu…”. (3) Kategorie w Systemie i wiersze menu w grze nie mają nazw dla czytnika ekranu.

## Poprawki po teście i instalator 1.7.6-beta.1 — 23.12.2026

- **Zmiany.** Autor: Claude Code, na zlecenie użytkownika. Gałąź `docs/claude-project-context` na `4d64486`, lokalnie, bez commita. (1) Pytanie „Zamknąć to okno?” i powrót na listę okien ustawiają fokus jako `Keyboard`. Przy `Programmatic` WinUI rysował obwódkę zależnie od ostatniego urządzenia, więc na zrzutach raz była, raz nie. (2) Dymek używa `PanelBrush`. (3) Opisy ControlFS i JoyChromium odświeżają się przy zmianie języka i zawijają się, bo niemiecki był ucięty.
- **Sonda.** Nowe kontrole: obwódka w pytaniu i po powrocie oraz opisy w Narzędziach w 7 językach. Kontrola języka wykrywa stary kod. Kontrola obwódki nie zawsze, bo stary błąd był zmienny.
- **Wyniki.** 2181/2181 testów Release, 148/148 kontroli WinUI, audyt ustawień bez rozbieżności.
- **Instalator.** `dist/1.7.6-beta.1` z sumą SHA-256, z motywem Kino. Numer nadano tylko przy budowaniu. Bez podpisu, taga i publikacji. Zbudowana aplikacja startuje w zasobniku, samego instalatora nie uruchamiano.
- **Następny krok.** Próba użytkownika z padem i na TV według `docs/TESTING.md`, sekcja „Interface nova”.

## Pełny test bieżącego kodu — 23.12.2026

- **Zakres.** Autor: Claude Code, na zlecenie użytkownika. Gałąź `docs/claude-project-context` na `4d64486` + zmiany lokalne (Kino). Kodu nie zmieniano, `dist` nietknięty.
- **Wyniki.** 2181/2181 testów w Release i Debug, 139/139 kontroli WinUI poza ekranem, audyt ustawień bez rozbieżności, 12/12 testów opcji instalatora na atrapach, kompilacja jak w CI bez ostrzeżeń. Instalator, ZIP i Portable budują się w kopii. ZIP i Portable startują w zasobniku z pustym profilem i wykrywają 3 ekrany oraz 5 wyjść dźwięku.
- **Znalezione, nienaprawione.** (1) `SessionMenuView.xaml.cs:832`: pytanie „Zamknąć to okno?” ustawia fokus jako `Programmatic`, na zrzucie nie widać obwódki. (2) `SessionHintWindow.cs:95`: dymek ma stały granat zamiast `PanelBrush`. (3) `OnLanguageChanged` nie odświeża `ControlFsRowText` i `JoyChromiumRowText`, widoczne tylko przy zmianie języka z otwartym menu.
- **Uwaga do narzędzi.** W tymczasowej kopii SDK 8.0.428 brakuje `singlefilehost.exe`, więc Portable się na niej nie buduje. Pomaga `NetCoreTargetingPackRoot=C:\Program Files\dotnet\packs`.
- **Ograniczenia.** Bez uruchomienia instalatora, pada, TV, HDR, gry i prawdziwej sesji. Nie sprawdzano aktualizatora na żywym GitHub.

## Motyw Kino w aplikacji — 23.12.2026

- **Zmiany.** Autor: Claude Code, na zlecenie użytkownika („dodaj pierwszy motyw do projektu”). Gałąź `docs/claude-project-context` na `4d64486`, lokalnie, bez commita. Kino zastąpiło poprzedni wygląd, nie ma przełącznika motywów.
- **Start.** Krajobraz launchera na cały ekran, jego nazwa dużą czcionką i poziomy rząd kafelków. Kafelek z fokusem rośnie. „Wróć do gry” i „Wróć do PC” są przyciskami nad rzędem. `+` ma teraz własny tytuł (`PointedTile` obejmuje też ten kafelek).
- **Reszta.** Nowe kolory i biała obwódka fokusu (`FocusRingBrush`) w `App.xaml`, także w Sesji, Systemie, dialogach i menu w grze. Układ tych ekranów się nie zmienił. Font Geologica (OFL) zamiast Inter. Tło „Zorza” nazywa się teraz „Krajobraz”.
- **Grafiki.** Cztery własne pliki w `Assets/Home` (razem 0,57 MB), wskazuje je `LaunchArt.Scene`. Generuje je `artifacts/design-styles/src/home-scenes.py`. Własne aplikacje mają wspólny szary krajobraz. Tryb niskiego zużycia zwalnia obrazy.
- **Wyniki.** 2181/2181 testów Release i 139/139 kontroli WinUI poza ekranem. Obejrzano zrzuty Startu, Sesji, Systemu, menu, przewodnika i konfiguratora.
- **Ograniczenia.** Bez próby z padem, TV, HDR, wysokiego kontrastu i jasnego własnego tła. Płynności przejść, pamięci i czasu startu z nowymi obrazami nie mierzono. Instalator `dist/1.7.6-beta.0` zawiera jeszcze poprzedni wygląd. Obrazy w README też.
- **Zabezpieczenie.** Stan sprzed zmiany jest w `artifacts/pre-kino`.
- **Następny krok.** Ocena przez użytkownika, potem nowy instalator testowy i próby z `docs/TESTING.md`, sekcja „Interface nova”.

## Makiety stylów do wyboru — 23.12.2026

- **Zmiany.** Autor: Claude Code, na zlecenie użytkownika. Gałąź `docs/claude-project-context` na `4d64486`. Sześć stylów w PNG 1920 × 1080 (Start i menu w grze) oraz plansza `0-porownanie.png` w `artifacts/design-styles`: Kino, Biała konsola, Plansza TV, Wzmacniacz, Plakat, Handheld. Źródła HTML i `render.py` są w podkatalogu `src`. Kodu aplikacji nie zmieniano.
- **Ograniczenia.** To obrazy, nie WinUI. Nie ma ekranów Sesja i System, dialogów, wysokiego kontrastu ani innych języków. Fonty pochodzą z Google Fonts, licencje trzeba sprawdzić przed dołączeniem do aplikacji. Tła są wygenerowane. W Handheldzie litery ą i ę są mało czytelne.
- **Następny krok.** Użytkownik wybiera styl lub połączenie stylów. Potem makiety Sesji i Systemu w tym stylu, a dopiero po akceptacji zmiany w `App.xaml` i widokach.

## Instalator testowy 1.7.6-beta.0 — 23.12.2026

- **Zmiany.** Autor: Claude Code, na zlecenie użytkownika. Instalator z niezacommitowanego drzewa roboczego (`4d64486` + zmiany lokalne) jest w `dist/1.7.6-beta.0`, z sumą SHA-256. Numer nadano tylko przy budowaniu, w `.csproj` nadal jest 1.7.5. Bez podpisu, taga i publikacji. Oficjalne pliki 1.7.5 w `dist` są nietknięte.
- **Odinstalowano 1.7.4** z komputera użytkownika. Ustawienia w `%LOCALAPPDATA%\ConsoleMode` zostały, kopia jest w `Backups\before-1.7.6-beta.0-20261223-111456`. Autostart zniknął razem z instalacją.
- **Narzędzia.** Inno Setup 6.7.4 w trybie przenośnym i SDK 8.0.428, oba w katalogu tymczasowym.
- **Ograniczenia.** Samego instalatora nie uruchamiano. Instaluje i testuje użytkownik.
- **Następny krok.** Poprawki błędów zgłoszonych przez użytkownika.

## Nowy wygląd całej aplikacji i przebudowa obu menu — 23.12.2026

- **Zmiany.** Autor: Claude Code. Gałąź `docs/claude-project-context` na `4d64486`, lokalnie, bez commita i wysyłki. Układ: lista po lewej, ekran po prawej, wiersz z fokusem świeci na jasno. Kolory i style są w `App.xaml` (wariant domyślny i wysoki kontrast). Zmieniono Start, Sesję, System, dialogi, konfigurator, przewodniki, okno „Czy widzisz ten ekran?” i dymek.
- **Decyzje użytkownika.** A / ✕ na launcherze od razu uruchamia sesję. Z Sesji zniknął wybór launchera, a ze Startu karty skrótów i przycisk „Graj teraz” (skróty są w System → Pad). Menu w grze to zawsze boczny panel z kartami Szybkie, Okna i Narzędzia pod L1 / R1. ControlFS i JoyChromium są w Narzędziach.
- **Kod.** `SessionMenuTab` zastąpił tryb szybki i pełny. `SessionMenuTour.TabFor` przypisuje przystanek przewodnika do karty. Usunięto `GameWindowRules.cs` (nieużywany filtr „tylko gry”), a potrzebna część jest w `QuickMenuOptions.cs`. Naprawiono starszy błąd: ostatni krok przewodnika w grze pokazywał `[GotIt]`.
- **Dokumentacja.** README i GUIDE w 7 językach, oba dzienniki zmian, `docs/TESTING.md`. Obrazy i zwiastun w README pokazują stary wygląd.
- **Wyniki.** 2176/2176 testów Release i 137/137 kontroli WinUI poza ekranem, w tym fokus, karty, zamykanie okien i przewodnik menu w grze. Zrzuty obejrzano po polsku, wybrane po niemiecku i rosyjsku.
- **Ograniczenia.** Bez próby z padem, TV, HDR, panelu nad prawdziwą grą i wysokiego kontrastu. Przypadkowe A na launcherze od razu przełącza ekrany.
- **Zabezpieczenie.** Stan sprzed przebudowy jest w `artifacts/pre-menu-redesign`.
- **Następny krok.** Ocena wyglądu przez użytkownika, potem próby z `docs/TESTING.md`, sekcja „Interface nova”. Commit i PR po jego zgodzie.

## Optymalizacja startu i pracy w tle — 22.12.2026

- **Zmiany.** Autor: Claude Code. Gałąź `docs/claude-project-context` na `4d64486`, lokalnie, bez commita i wysyłki. (1) `build/Publish-ConsoleMode.ps1` buduje wersję folderową (instalator i ZIP) z ReadyToRun. Pojedynczy EXE bez zmian. (2) Nowy `Services/XInputSlots.cs`: puste gniazdo pada jest czytane raz na sekundę zamiast co 20 ms (gesty, `ControllerHoldWatcher`) i co 8 ms (`ControllerMouse`). Podłączony pad jest czytany jak dotąd. (3) Ten sam skrypt nie tworzył ZIP w Windows PowerShell 5.1, bo nie ładował `System.IO.Compression`. Poprawione.
- **Wyniki.** Ukryty start 587 → 464 ms (−20,8%), pierwsze otwarcie Startu 224 → 142 ms (−36,7%), 7 z 7 par. ZIP 70,3 → 85,3 MB (+21,3%), pamięć prywatna o ok. 6 MiB większa. Gesty −30,5% i mysz −70,6% cykli procesu bez podłączonego pada. Metoda i zakresy są w `docs/PERFORMANCE.md`.
- **Sprawdzone.** 2178/2178 testów Release, 109/109 kontroli WinUI poza ekranem, skrypt pakowania w kopii na SDK 9.0.321 i 8.0.428 z kontrolą manifestu. Oficjalne pliki w `dist` i działająca instalacja 1.7.4 pozostały nietknięte.
- **Ograniczenia.** Bez prób z padem, widocznego pierwszego ekranu, instalatora (brak Inno Setup, rozmiar ok. 58 MB to szacunek) i startu z zimnego dysku. Gesty nadal zużywają ok. 28 mln cykli/s, dwa razy więcej niż mysz, która działa w osobnym wątku. Przyczyny nie badano.
- **Uwaga do narzędzi.** `run_probe.py --sdk` w Windows i tak wybiera `dotnet` z `PATH` procesu wywołującego. Przed uruchomieniem dodaj katalog SDK 8 na początek `PATH`.
- **Następny krok.** Próby z `docs/TESTING.md`, sekcja „Refatoração de amostras e atalhos”, po wznowieniu prób ręcznych. Przy PR uzupełnić jego numer w dziennikach zmian. Eksport `ConsoleMode-Claude` na pulpicie nie był odświeżany.

## Błędy sesji przy blokadzie i UAC — 22.12.2026

- **Przegląd kodu i naprawa.** Autor: Claude Code. Gałąź `docs/claude-project-context` na `4d64486`, zmiany lokalne bez commita i wysyłki. Błędy znaleziono przez czytanie kodu, nie odtworzono ich na sprzęcie.
- **Naprawione.** (1) Blokada lub UAC w trakcie startu przerywały go bez przywrócenia pulpitu i bez przycisku powrotu. Teraz pulpit wraca po odblokowaniu (`SessionLifecycle.AfterInterruption`, `ResumeInterruptedSession`). (2) Pętla sesji kończyła się, gdy Windows odmówił przywrócenia. Teraz działa dalej i ponawia próbę. (3) Po UAC flaga `WindowsSession.IsInteractive` mogła zostać na `false`. Teraz stan jest sprawdzany co sekundę, dopóki pulpit nie wróci. (4) Zepsute kodowanie komunikatu sumy kontrolnej ADB.
- **Wyniki.** 2177/2177 testów w Release (6 nowych). WinUI x64 kompiluje się bez błędów. Aplikacji nie uruchamiano.
- **Ograniczenia.** Niesprawdzona własna aplikacja wymagająca administratora: jej UAC może przerwać start i cofnąć sesję do pulpitu. Nie przeczytano w całości widoków XAML, części `Native` i `tools`.
- **Następny krok.** Próby z `docs/TESTING.md`, sekcja „Interrupção na preparação”, po wznowieniu prób ręcznych przez użytkownika. Commit i PR po jego zgodzie, wtedy dopisać numer PR w dziennikach zmian.

## Przejęcie przez Claude Code — 21.12.2026

- **Etap 1. Przejęcie kontekstu zakończone.** Autor: Claude Code. Gałąź `docs/claude-project-context` na `4d64486`, bez commita i wysyłki. Kod aplikacji i testów jest identyczny z `f58e3c5` (1.7.5). Publiczne API GitHub potwierdza `main` na `f58e3c5`, najnowsze wydanie v1.7.5, udane CI, CodeQL i Release oraz brak otwartych zgłoszeń. Robocze PR #3 i #4 nadal są otwarte. Nie zmieniano ich stanu.
- **Wynik testów.** 2171/2171 w Release, w kopii `4d64486` w katalogu tymczasowym poza repozytorium. Nie kompilowano WinUI, nie uruchamiano aplikacji, sondy ani prób sprzętowych. Zainstalowanej wersji nie sprawdzano ponownie.
- **Lustracja myszy w launcherze (tylko odczyt).** Testy obejmują dopasowanie ścieżki (`LauncherPointerPolicy`), odczyt profilu Steam, dzierżawę po przekazaniu do Galaxy oraz spóźniony odczyt profilu (`LauncherPointerSession`). Bez testów jest decyzja łącząca profil z oknem na pierwszym planie: `LauncherPointerTarget.Read`, `RefreshLauncherPointer` i `CanSend` w `MainViewModel.Pointer.cs`. Dotyczy to utraty fokusu, Alt+Tab, powrotu do Steam i zmiany profilu przy otwartym oknie. Nie stwierdzono błędu działania, tylko brak pokrycia.
- **Następny krok, czeka na zgodę użytkownika.** Wydzielić tę decyzję do czystej klasy bez zmiany zachowania i dodać testy na danych syntetycznych. Nie wyjaśni to `LauncherFrames=0`. Do tego potrzebna jest próba z prawdziwym REDlauncherem. Eksport `ConsoleMode-Claude` na pulpicie nie był odświeżany po zmianie `CONTEXT.md`.

## Współpraca z Claude — 21.12.2026

- **Etap 1.** Przygotowanie przenośnego kontekstu dla Claude Code i zwykłego czatu. Lokalna gałąź `docs/claude-project-context` wychodzi z `main` na `f58e3c5` (1.7.5). Zachowano wcześniejsze notatki. W głównym folderze pulpitu jest starsza kopia. Właściwe repozytorium pozostaje w `artifacts/fork-prep/consolemode`. Zweryfikowano raport wydania, stan zainstalowanej wersji 1.7.4, dziewięć dotychczasowych skilli oraz zakres zamkniętych prób sprzętowych. Bez publikacji, instalacji lub wysyłania plików do zewnętrznej usługi.
- **Etap 2.** Dodano `CLAUDE.md` we właściwym repozytorium i wskazówkę w starszej kopii. Claude Code wczytuje zasady `AGENTS.md` i współdzielony skrót `CONTEXT.md`. Jest w nim stan wydania, mapa kodu, decyzje dotyczące interfejsu i pada, granice prób VM oraz nierozstrzygnięte pochodzenie myszy w REDlauncherze. Do rozmowy wystarczy skrót. Starsza historia w HANDOFF.md jest przeznaczona do odczytu lokalnego według potrzeb.
- **Etap 3.** Przeniesiono dziewięć dotychczasowych skilli do projektowego `.claude/skills` i dodano dziesiąty, `consolemode-handoff`, także do lokalnych skilli Codex. Wersje dla Claude korzystają ze ścieżek względem właściwego repozytorium i zawierają potrzebne skrypty. AGENTS.md i GEMINI.md kierują do tego samego skrótu. Skrypt eksportu jest uruchamiany ręcznie i obejmuje wyłącznie określone pliki. Nie wykonuje połączeń z usługami zewnętrznymi.
- **Etap 4.** Codex przygotował lokalny folder `ConsoleMode-Claude` na pulpicie. `ConsoleMode-Kontekst.txt` odpowiada zawartości `CONTEXT.md`, `START.txt` zawiera instrukcję dla czatu i Claude Code, a `ConsoleMode-Claude-Code.zip` jest dodatkiem do istniejącego klonu. Sprawdzono format 10 skilli dla obu narzędzi, 7 przenoszonych skryptów, 19 plików ZIP, wykluczenie dodatkowych plików i odrzucanie 10 syntetycznych przykładów danych prywatnych. Eksport pomija pełną historię HANDOFF, ustawienia lokalne, pliki użytkownika i kopie programu. Paczki nie wysyłano do Claude ani do GitHub.
- **Etap 5.** Izolowana próba na czystych źródłach z `main` przy `f58e3c5` potwierdziła poprawność importów, odtworzenie 19 plików z ZIP oraz ponowny eksport bez odwołań do profilu Codex. Przeniesione skrypty potwierdziły 0 problemów w audycie ustawień, integralność paczek 1.7.5, 18 reguł wyboru wydania i opisy dla 7 języków. Przeszło 2171 testów .NET Release oraz 109 kontroli WinUI poza ekranem. Przy ponownym eksporcie różniły się znaczniki czasu ZIP. Ustalono je niezależnie od komputera. Dodano przykład eksportu do nowego folderu, opis skilli w skrócie i propozycję instrukcji projektu w zwykłym czacie.
- **Etap 6.** Końcowy eksport sprawdzono w drugiej izolowanej kopii źródeł. Po ponownym eksporcie trzy pliki są identyczne bajt po bajcie, także przy innych datach plików, spacjach i znakach diakrytycznych. Odrzucono dodatkowe odwołania do dziennika w obu dokumentach. Wszystkie 269 lokalnych odnośników i odwołania w mapie kodu są poprawne. Powtórzone testy .NET i WinUI przeszły, polski podgląd pokazuje wyszukiwanie nad listą, profile i historię bez obciętych etykiet. Brak polecenia `claude` w PATH, więc sprawdzono paczkę i skrypty bez uruchamiania klienta lub logowania do usługi. Następny krok dla użytkownika to otwarcie repozytorium lub dołączenie TXT i wklejenie wiadomości ze START.txt. Brak zmian aplikacji, instalacji, publikacji i wznowienia prób sprzętowych.
- **Etap 7.** Lokalny commit `4d64486` na `docs/claude-project-context` zawiera instrukcje, skille i nowy wpis do dziennika. Wcześniejsze lokalne dopiski pozostały poza commitem i zostały zachowane bez zmian. Na osobnej kopii tego commita z końcami wierszy Windows potwierdzono poprawne pliki importów, 10 skilli oraz zgodność treści ponownie wygenerowanego zestawu. `main` i tag 1.7.5 nadal wskazują `f58e3c5`. Gałąź nie została wysłana na GitHub. Przy przekazaniu kontekstu do czatu użyj tekstu z `ConsoleMode-Claude`, bez dołączania pełnego dziennika.

## Wydanie stabilne 1.7.5 — 21.12.2026

- **Etap 1.** Użytkownik wybrał stabilne 1.7.5 dla wszystkich użytkowników. Gałąź `release/1.7.5` wychodzi z `fb64607` i zawiera zmiany z PR #2, #3 oraz #4. Przed pracami `main` i tag v1.7.4 wskazywały `3fb7f60`, ostatnią wersją testową była 1.7.5-beta.1. Sprawdzono cel aktualizatora i brak tagu v1.7.5. Moduł logowania pozostaje oddzielnym eksperymentem VM. Publikacja nie obejmuje instalacji na PC ani wznowienia prób sprzętowych.
- **Etap 2.** Wersja produktu i wersja informacyjna to 1.7.5. Zaktualizowano oba dzienniki zmian, siedem README i siedem poradników. Usunięto sprzeczne informacje o PS / Guide i funkcjach dostępnych dotąd w becie. Zaliczone 2171 testów .NET, w tym 4 nowe przypadki wyboru stabilnego wydania, oraz 12 symulowanych testów instalatora. Kompilacja w oddzielnej kopii dała trzy pakiety x64 bez błędów i ostrzeżeń. Sprawdzono oba manifesty WinUI. Kontrola 33 plików Markdown i 260 odnośników nie wykazała błędów.
- **Etap 3.** Dodano lokalny skill `consolemode-release`. Sprawdził wersję i architekturę x64, trzy sumy SHA-256, CRC 466 plików ZIP, integralność instalatora i zgodność zawartości aplikacji. Powtórzono kontrolę dla istniejącej bety z metadanymi GitHuba. Próby negatywne wykryły zmodyfikowany plik, powtórzoną sumę i katalog danych użytkownika w testowym ZIP. Wydanie stabilne ma zostać zweryfikowane ponownie na paczkach z CI.
- **Etap 4.** Lokalny skill `consolemode-winui` działa w kopii tymczasowej z odłączonym odczytem pada i fikcyjnymi profilami. W pierwszej próbie 13 sprawdzeń zawiodło, ponieważ część testów uruchamiała się przed załadowaniem korzenia XAML. Po oczekiwaniu na `Loaded` w samym teście zaliczono 109/109 sprawdzeń bez zmian w kodzie aplikacji. W tym 21 wariantów położenia wyszukiwarki nad kategoriami oraz 21 wariantów układu profili i historii, w 7 językach. Oba nowe skille zweryfikowano i opisano w GEMINI.md.
- **Etap 5.** Drugi pełny przebieg skilla WinUI potwierdził 109/109 sprawdzeń, kompilację bez ostrzeżeń oraz polski podgląd. Przygotowano opisy wydania w siedmiu językach. Pierwsze wpisy dzienników mieszczą się w limicie aktualizatora wynoszącym 140 znaków. Kontrola 38 dokumentów i 262 odnośników nie wykazała błędów. Przed tagowaniem wymagane jest sprawdzenie CI, zgodności gałęzi głównej i testów. Wynik publicznego wydania można potwierdzić na [stronie wydania](https://github.com/SENTII1337/consolemode/releases/tag/v1.7.5) i w workflow Release.
- **Etap 6.** Po 2171 zaliczonych testach wysłano `22b7dca` na `release/1.7.5`. Otwarty [PR #5](https://github.com/SENTII1337/consolemode/pull/5) do `main` zachowuje historię zmian z PR #2–#4. GitHub uruchomił [CI](https://github.com/SENTII1337/consolemode/actions/runs/50884569001) oraz [CodeQL](https://github.com/SENTII1337/consolemode/actions/runs/50884569096).
- **Etap 7.** PR #5 przeszedł CI na Windows i CodeQL. Został scalony do `main` jako `f58e3c5cec67b13de4d3d56c6efd5b49c7bac24f`. Potwierdzono identyczne drzewo plików z przygotowaną gałęzią, obecność wszystkich zmian z PR #2–#4 oraz 28 odnośników do właściwych paczek. Zaliczone 2171 testów także w Debug, kompilacje obu narzędzi logowania bez ich instalowania i sprawdzenie braku symboli LAB w osobnym module. Audyt 71 powiązań oraz 7 katalogów po 647 kluczy nie wykazał błędów w 1.7.5. Zainstalowana wersja pozostaje 1.7.4. Na próbnych metadanych potwierdzono 18 wyników aktualizatora i 7 tłumaczeń.
- **Etap 8.** Na `main` ponownie zaliczono 2171 testów przed wysłaniem tagu. Zweryfikowany zdalny tag `v1.7.5` wskazuje `f58e3c5`. Uruchomił się [Release](https://github.com/SENTII1337/consolemode/actions/runs/50885287570). Sprawdzić wynik workflow, publiczną stronę /latest, komplet pobranych paczek wraz z SHA-256 i wybór aktualizacji na rzeczywistej liście wydań. Kopie wcześniejszych lokalnych paczek zachowano w `dist/before-1.7.5`.
- **Etap 9.** Opublikowano [Console Mode 1.7.5](https://github.com/SENTII1337/consolemode/releases/tag/v1.7.5) 21.12.2026 o 19:57 UTC. GitHub `/releases/latest` zwraca `v1.7.5`, identyfikator 491766057, `draft=false`, `prerelease=false`, stan `uploaded` dla wszystkich 4 plików. [CI](https://github.com/SENTII1337/consolemode/actions/runs/50885140264), [CodeQL](https://github.com/SENTII1337/consolemode/actions/runs/50885140112) i [Release](https://github.com/SENTII1337/consolemode/actions/runs/50885287570) na `f58e3c5` zakończone powodzeniem. Weryfikacja rzeczywistej listy 15 wydań przez `UpdateService.SelectRelease` zaliczyła 18 przypadków oraz 7 lokalizacji `ReleaseNotes.FirstLine`. Instalator i przenośny EXE pobierają właściwy plik, ZIP prowadzi do strony wydania. Wersja 1.7.5 nie jest proponowana ponownie.
- **Etap 10. Wydanie zweryfikowane.** Pobrano wszystkie 4 załączniki z GitHuba. Rozmiary, sumy SHA-256 trzech paczek i cztery skróty z API są zgodne. Przenośny EXE ma wersję `1.7.5+f58e3c5cec67b13de4d3d56c6efd5b49c7bac24f`. Potwierdzono poprawność CRC ZIP i integralność instalatora Inno Setup. Wszystkie 466 plików aplikacji (179 940 825 bajtów) są identyczne po SHA-256. Dwa dodatki instalatora, `ConsoleMode.installed` i `Apply-OptionalWindowsSettings.ps1`, pasują do tagu po normalizacji końców linii. Oba EXE pozostają bez podpisu Authenticode. Oficjalne pliki zastąpiły kopie robocze w `dist`, a raport jest w `dist/1.7.5/verification.json`. Nowe skille `consolemode-release` i `consolemode-winui` są lokalne. Sprawdzono także archiwum obu skilli z 9 plikami.
- **Stan końcowy i dalsze próby.** `main`, `origin/main` i `v1.7.5` wskazują `f58e3c5`. PR #2 i #5 są scalone. GitHub nadal pokazuje robocze PR #3 i #4 kierowane do wcześniejszych gałęzi, choć ich commity są w wydaniu. Nie zmieniano osobno ich stanu. Instalacja na komputerze pozostała w wersji 1.7.4. Nie instalowano modułu logowania na hoście. Ewentualne dalsze testy na fizycznym padzie i TV, rozdzielenie Steam Input od myszy Console Mode w REDlauncherze, osobny GOG i transporty logowania w VM wymagają wznowienia prób sprzętowych. Kod produkcyjny nie zawiera wstawek testowych WinUI. W katalogach źródeł brak `bin` i `obj`. Po `dotnet clean` pozostaje około 875,5 MB w `%TEMP%/CM175Stable-21dec-8fb70` poza projektem. Automatyczna kontrola odrzuciła próbę usunięcia kopii testowych z powodu zasad środowiska. Nie używać zmodyfikowanych próbek z podkatalogu `negative`.

## Uproszczenie nawigacji i ustawień gier — 21.12.2026

- Użytkownik potwierdził usunięcie karty Biblioteka oraz całego widoku gier. Historia i profile mają pozostać w ustawieniach. Gałąź `feat/simplify-navigation-and-game-settings` pochodzi z `55300ed`.
- Etap 1 zakończony. Zostały Start, Sesja i System. Usunięto widok kafelków gier, skróty do niego i wybór strony początkowej. Stare wartości `library` i `favorites` otwierają Start. Zachowano zapisane dane, obsługę launcherów oraz wyszukiwanie ustawień. Wstępnie 3 z 5 prób wykazały dawną nawigację lub blokadę profili na TV. Po zmianach zaliczono 67 testów wybranych funkcji.
- Etap 2 zakończony. W System → Przy wchodzeniu w tryb konsoli są Profile gier i Historia gry. Dodano podgląd i edycję zachowanych profili, instrukcję dla pustej listy oraz potwierdzenie usunięcia z ustawień. Edytor sprawdza aktualność wskazanego profilu. Zmiana nagrywania historii używa kopii konfiguracji, aby błąd zapisu nie przełączał opcji. Zaktualizowano 7 katalogów językowych i samouczek. Kontrola powiązań ustawień bez błędów, na tym etapie 2163 testy .NET zakończone powodzeniem.
- Etap 3 zakończony. Wycofano pamięć podręczną kafelków, śledzenie uruchomień z Biblioteki, jej import, sortowanie i osobną ścieżkę argumentów. Pozostawiono walidację starej konfiguracji oraz odczyt instalacji Steam dla podglądu okien i profili launcherów. Po wycofaniu testów przeznaczonych wyłącznie dla usuniętego widoku zaliczono 2155 testów. WinUI Release x64 w kopii poza repozytorium zbudowano bez błędów i ostrzeżeń.
- Etap 4 zakończony. Izolowana próba WinUI wykazała 2 usterki edycji tekstu w wyszukiwaniu ustawień. Wpisywanie z ekranowej klawiatury pomijało zaznaczenie, a cofanie usuwało znak z końca zamiast sprzed kursora. Po zmianie 30 wybranych testów i 41/41 sprawdzeń WinUI przeszło. Sprawdzono rzeczywiste powiązania XAML w 7 językach, konfigurację na dysku testowym, powrót do Startu, równobrzmiące profile, brak sprzętu, utratę aktualności danych, anulowanie, błąd zapisu, strony i czyszczenie historii. W kopii testowej wybory w dialogach, stan TV i listy urządzeń były symulowane. Nie uruchamiano sesji na sprzęcie użytkownika.
- Etap 5 zakończony. 7 README i 7 poradników opisuje nową nawigację. Dodano portugalską checklistę do docs/TESTING.md. Kontrola 33 plików Markdown i 257 odnośników nie wykazała błędów. W próbie z renderowaniem okien WinUI odkryto, że historia i instrukcja pustego profilu po zamknięciu oddają fokus wyszukiwarce. Zostawiono przycisk otwierający dostępny dla fokusu i zabezpieczono wywołania przed powtórzeniem. Po zmianie 82/82 sprawdzenia przeszły, w tym 21 wariantów języka i rozmiaru, obsługa okna i rozwijanej listy oraz powrót fokusu. Dodatkowe komponenty logowania skompilowano w kopii poza repozytorium, bez instalowania i uruchamiania na hoście.
- Etap 6 zakończony. Osobny test wykazał, że tytuły edytorów dwóch gier o tej samej nazwie były identyczne. Lista, okno i potwierdzenie rozróżniają teraz Steam po identyfikatorze, a równobrzmiące aplikacje po numerze niezależnym od kolejności wpisów. Etykiety nie nadpisują oryginalnej nazwy. Weryfikacja końcowa obejmuje 2167 testów .NET bez pominięć, kompilację Release x64 bez ostrzeżeń i błędów oraz 83/83 sprawdzenia WinUI. Kontrola 7 katalogów po 646 kluczy i powiązań ustawień bez problemów.
- Etap 7. Za zgodą użytkownika utworzono roboczy [PR #4](https://github.com/SENTII1337/consolemode/pull/4) do gałęzi `perf/controller-polling-refactor` z PR #3. Kod `4c79215`, dokumentacja `d8d9874`. Nie scalono zmian i nie utworzono wydania. Instalacja na PC pozostała w wersji 1.7.4. Pozostałe próby na fizycznym padzie, TV i launcherach są w docs/TESTING.md. Użytkownik wcześniej zakończył testy ręczne. Moduł logowania pozostaje ograniczony do środowiska testowego. Zainstalowana aplikacja w wersji 1.7.4 i opublikowana beta pozostają oddzielne od tej gałęzi.
- Etap 8. Na podglądzie odkryto nieaktualne podpowiedzi pada i mylącą nazwę selektora EXE. Test odtworzył trzy błędne stany paska. System pokazuje teraz wyszukiwanie i powrót do Startu, a baner aktualizacji ukrywa niedostępne skróty. Wybór pliku Playnite, usuwanie ścieżki i czyszczenie wyszukiwania mają osobne etykiety. Po zmianie zaliczono 88/88 sprawdzeń WinUI oraz 2167 testów .NET. Siedem katalogów ma po 647 kluczy. Poprzedni przebieg CI dla `04df49a` zakończył się pomyślnie. Wynik najnowszego commita można sprawdzić w [PR #4](https://github.com/SENTII1337/consolemode/pull/4/checks).
- Etap 9 zakończony lokalnie. Ostatni commit `fb64607` w otwartym roboczym [PR #4](https://github.com/SENTII1337/consolemode/pull/4) przeszedł [CI na Windows](https://github.com/SENTII1337/consolemode/actions/runs/50879038601). Zaliczone testy, kompilacja aplikacji i obu składników logowania. Zweryfikowano zgodność plików z kompilacją, 14 dokumentów w 7 językach i 257 odnośników. Repozytorium pozostaje bez wynikowych folderów `bin` oraz `obj`. Po `dotnet clean` w `%TEMP%\ConsoleMode-Settings-21dec-a71b` pozostało około 267 MB tymczasowych kopii i wyników, których usunięcie zablokowały reguły środowiska. Wersja na PC pozostaje 1.7.4. Pozostałe próby sprzętowe wymagają odrębnego wznowienia przez użytkownika.

## Porządki lokalne — zakończone, 21.12.2026

- Usunięto **5261 plików z 22 rozpoznanych katalogów wynikowych**, łącznie **1793464359 B (1,79 GB)**. Dotyczy to `bin`/`obj` projektów aplikacji, testów i narzędzi, wyników `artifacts/publish`, kompilacji ControllerAccess w `artifacts/resume` i `artifacts/perf-polling` oraz `artifacts/signin-probe-secure`. Źródła eksperymentów i logi pomiarów pozostały.
- Cały katalog pulpitu miał **4973743986 B / 7637 plików**, po sprzątaniu **3180279627 B / 2376 plików** (pomiar przed dopisaniem tej notatki). Właściwe repozytorium pozostaje w `artifacts/fork-prep/consolemode`, gałąź `perf/controller-polling-refactor`, kod `35c3ea1` + dokumentacja `55300ed`.
- Sumy SHA-256 wszystkich **2376 zachowanych plików** zgadzały się z pomiarem sprzed operacji. Ochrona objęła `.git`, oba drzewa źródeł, `dist`, trailery i multimedia, oficjalne pliki wydania, materiały weryfikacji, lokalne narzędzia oraz konfigurację i kopie ekranów w zewnętrznym `src/ConsoleMode/bin/.../ConsoleMode_Data`. Zainstalowana aplikacja działa poza katalogiem projektu.
- Pliki najpierw przeniesiono poza projekt, z zachowaniem ścieżek względnych i kontrolą granic. **Żądanie Windows `SendToRecycleBin` zakończyło się bez wyjątku, lecz Kosz nie zachował zawartości — wygenerowane wyniki zostały usunięte trwale.** Potwierdzono pusty widok Kosza i brak danych w katalogu Kosza bieżącego użytkownika. Nie ma kopii do odzyskania z Kosza; wyniki trzeba odtworzyć kompilacją. Nie dotyczy to źródeł ani danych użytkownika.
- Raport, manifest inwentaryzacji i dziennik przeniesień są w `C:/Users/z/AppData/Local/ConsoleModeCleanup/20261221/` (`verified-result.json`, `manifest.json`, `moves.jsonl`, `README.txt`). Manifest nie jest kopią zapasową. Obserwowany wzrost wolnego miejsca całego dysku wyniósł 1722392576 B; obejmuje także aktywność innych procesów i różnice alokacji, więc nie jest dokładnym pomiarem odzyskanego miejsca tych plików.
- Skill `consolemode-cleanup` uzupełniono o obowiązkową, potwierdzoną próbę Kosza na bezwartościowym pliku. Bez takiego potwierdzenia przyszłe porządki mają zatrzymać pliki w kwarantannie. Archiwalnego skryptu sprzątania z raportu nie uruchamiać ponownie.
- Git przed i po usuwaniu był bez zmian. Jedyną późniejszą celową zmianą śledzoną jest ta notatka w `HANDOFF.md`. Nie uruchamiano kompilacji ani testów odtwarzających właśnie usunięte wyniki; kod aplikacji ma niezmienione sumy, a poprzednie wyniki 2164 testów pozostają zapisane.

## Refaktoryzacja wydajności — kod i weryfikacja zakończone, 21.12.2026

- Pełne zestawy po refaktoryzacji mają **2164/2164 w Release i Debug**. WinUI x64, oba warianty modułu ControllerAccess i SignInProbe zbudowane bez ostrzeżeń/błędów. Logi: `artifacts/perf-polling/release-tests.log`, `debug-tests.log`, `winui-build.log`, `access-build.log`, `access-lab-build.log`, `probe-build.log`.
- Pierwszy pełny przebieg wykazał jednorazowe 5408 B w jednym pomiarze testu, przy zerowych wynikach osobnych benchmarków i prób wybranych. Guard alokacji sprawdza teraz trzy okna i wymaga zerowego okna po rozgrzaniu; nadal wykrywa alokację przy każdym odczycie. Pierwszy log zachowano w `release-tests-first.log`. Nie uznano tego zdarzenia za błąd produktu ani nie przypisano go do zmiany urządzenia.
- Raport z metodą i ograniczeniami jest w `docs/PERFORMANCE.md`, dane w `docs/benchmarks/controller-polling.json`. Zaktualizowano odpowiadające opisy w siedmiu parach README/poradników. Nowych prób sprzętowych nie wykonywano.

- Nowe zlecenie dotyczy optymalizacji kodu. Gałąź `perf/controller-polling-refactor`, baza `a01f910`; opublikowany tag i załączniki beta nie są zmieniane. Nadal obowiązuje zakończenie prób ręcznych i testowanie logowania tylko w VM.
- Odtworzono 11 regresji alokacji/buforowania przed refaktoryzacją. Po zmianach wybrany zestaw ma 47/47 zaliczeń (`artifacts/perf-polling/regressions-before.log`, `regressions-after.log`).
- `ControllerPointerOwner` używa indeksów zamiast enumeratorów interfejsu. `ControllerAccessGesture` ponownie wykorzystuje bufor projekcji zamiast LINQ/ToArray i przechwytującego First. Zachowano wybór źródła, kolejność i neutralny start.
- `SteamShortcutLookup` pamięta wynik odczytu niezmiennej kopii VDF i identyfikatora, także brak wpisu. Native reader czyści go po zmianie pliku. Rozwiązywanie ścieżki EXE pozostaje oddzielne i ponawiane po braku pliku; test potwierdza wykrycie EXE utworzonego później.
- Izolowane procesy Release z identycznym wejściem: po trzy procesy przed/po, siedem prób na scenariusz, runtime .NET 8.0.34, TieredCompilation=0. Wyniki w `artifacts/perf-polling/summary.json`: wybór pada 80 → 0 B/odczyt; logowanie z dwoma padami 528 → 0 B; ponowne odczytanie brakującego wpisu w syntetycznym VDF z 20 skrótami 110272 → 0 B. Kontrola 20000 ramek ma identyczny digest `E8414C0CB7CF1402` we wszystkich sześciu procesach. To pomiar wybranych funkcji, bez HID/Win32, interfejsu i pomiaru FPS.
- Kod i dokumentację zapisano w `35c3ea1` i wypchnięto na `perf/controller-polling-refactor`. Utworzono roboczy [PR #3](https://github.com/SENTII1337/consolemode/pull/3) do `release/1.7.5-beta.1`, aby przegląd obejmował tylko tę refaktoryzację. Przed wysłaniem pełne 2164 testy Release przeszły ponownie (`artifacts/perf-polling/pre-push-tests.log`).
- Etap implementacji i lokalnej weryfikacji zakończony. Pozostają przegląd PR i przyszłe próby sprzętowe z checklisty. Nie instalować nowych modułów, nie podmieniać hostowej kopii i nie publikować kolejnego wydania w ramach tej refaktoryzacji.

## Opublikowano 1.7.5-beta.1 — 21.12.2026

- **Zlecenie publikacji wykonane.** Publiczne wydanie [Console Mode 1.7.5-beta.1](https://github.com/SENTII1337/consolemode/releases/tag/v1.7.5-beta.1), ID `491605863`, ma `prerelease=true`, `draft=false`. Tag wskazuje **`3ae9b64a556221b2f7775cbc5801560b0fd632c0`**. Gałąź wydania: `release/1.7.5-beta.1`; PR [#2](https://github.com/SENTII1337/consolemode/pull/2) pozostaje roboczy. Stabilny main i `/releases/latest` nadal odpowiadają 1.7.4.
- Oficjalny workflow [Release 50860656417](https://github.com/SENTII1337/consolemode/actions/runs/50860656417) zbudował i opublikował komplet: `ConsoleMode-Setup-x64.exe`, `ConsoleMode-Portable-x64.exe`, `ConsoleMode-Portable-x64.zip`, `SHA256SUMS.txt`. Testy i oba kroki pakowania zakończyły się sukcesem; zadania Legacy i WinGet zostały prawidłowo pominięte.
- **Wszystkie cztery załączniki pobrano i zweryfikowano**: rozmiary i SHA-256 zgadzają się z metadanymi GitHub oraz opublikowanym SHA256SUMS. EXE wskazują wersję 1.7.5-beta.1 i commit tagu; siedem katalogów zasobów ma po 679 kluczy zgodnych ze źródłami. Dowody: `artifacts/beta-published-verification.json`, pobrane pliki `artifacts/beta-published`.
- Algorytm aktualizatora skompilowany z plików produkcyjnych w projekcie testowym sprawdzono na rzeczywistym feedzie wydania: stabilna 1.7.4 bez zgody na bety nie widzi aktualizacji; z włączonymi testami wybiera 1.7.5-beta.1 i instalator; bieżąca beta nie proponuje samej siebie (`artifacts/beta-updater-verification.json`). To kontrola wyboru metadanych, bez uruchamiania aktualizacji hosta. Bezpośrednie wywołanie z DLL WinUI w PowerShell wymaga bootstrapu aplikacji, więc kontrola używa czystego zestawu testowego, a nie uruchamia aplikacji.
- Lokalne testy: **2153 Release i 2153 Debug**, 12 testów instalatora z atrapami; CI i CodeQL przygotowania zakończone sukcesem. Audyt opcji bez problemów. W wydaniu są jawnie wymienione otwarte próby fizycznych gestów PS, REDlaunchera i natywnych transportów logowania.
- Nie uruchomiono instalatora i nie podmieniono EXE hosta. Moduł logowania nie jest częścią paczek i nie został zainstalowany na hoście; VM pozostaje Saved. Użytkownik zakończył próby ręczne — nie wznawiać ich bez nowego zlecenia. Nie publikować ponownie tego tagu ani nie zastępować załączników lokalnymi plikami: oficjalne pliki powstały w GitHub Actions i mają własne sumy, inne niż wcześniejsza lokalna kontrola.

## Przygotowanie publikacji pre-release — 1.7.5-beta.1

### Kontrola paczek zakończona, uruchamiana publikacja

- PR roboczy [#2](https://github.com/SENTII1337/consolemode/pull/2) zawiera komplet zmian; oba changelogi odsyłają do rzeczywistego PR. CI `50859754844` i CodeQL `50859755139` dla przygotowania `55f55b7` zakończyły się sukcesem.
- Ponownie zaliczono 2153 testy Release i Debug, 12 testów instalatora z atrapami oraz audyt opcji bez problemów. Lokalne paczki x64 zbudowano z `c1f32dd` jako 1.7.5-beta.1. Sprawdzono oba osadzone manifesty WinUI, wersje plików 1.7.5.0 i siedem osadzonych katalogów po 679 kluczy zgodnych ze źródłami.
- Integralność ZIP i zgodność wszystkich **466 plików** z publikacją i rozpakowanym instalatorem potwierdzona. Instalator dodaje tylko `ConsoleMode.installed`; paczki nie zawierają profilu użytkownika ani komponentu logowania. Logi i sumy są w `artifacts/beta-package-verification.json`, `beta-embedded-resources.json`, `beta-publish.log` i `dist/SHA256SUMS.txt`.
- Tag v1.7.5-beta.1 ma uruchomić istniejący workflow Release. Kolejny krok: potwierdzić jego powodzenie, flagę prerelease=true, cztery załączniki oraz zgodność opublikowanych sum. Paczki GitHub Actions będą budowane z tagu i mogą mieć inne hashe niż lokalna kontrola. Instalacja hosta i próby ręczne nie są częścią tego etapu.

- Użytkownik jawnie zlecił nowe wydanie pre-release. Gałąź wydania: `release/1.7.5-beta.1`, baza funkcjonalna `f662e13`. Jest zgoda na publikację tej wersji, utworzenie i push nowego tagu oraz plików GitHub Release. Nie dotyczy to instalacji modułu logowania na hoście ani wznowienia zakończonych prób ręcznych.
- Potwierdzono repozytorium `SENTII1337/consolemode`; bieżące stabilne wydanie i main to 1.7.4 / `3fb7f60914eb9b24b1d409d5584813d07057ae06`. Tag `v1.7.5-beta.1` nie istniał. Autoryzację push sprawdzono bez zapisu przez `git push --dry-run`.
- Zmieniono wersję projektu na 1.7.5-beta.1 (Assembly/FileVersion 1.7.5.0). Dotychczasowe Unreleased przeniesiono do tej wersji w obu changelogach. Siedem README ma jawny link do bety i zakres otwartych testów. Normalne paczki nie zawierają opcjonalnego modułu logowania.
- Starsze cztery paczki z dist zachowano w `dist/before-1.7.5-beta.1`. Następne kroki: ponowne testy, lokalne paczki i weryfikacja, commit/push gałęzi i tagu, obserwacja workflow Release oraz kontrola flagi prerelease i opublikowanych plików. Nie aktualizować stabilnego main przez przypadek.

## Stan aktualny — 21.12.2026, po zakończeniu prób ręcznych

### Najnowszy zakończony etap kodu — trzy gesty PS / Guide

- Użytkownik doprecyzował: PS raz → Steam Big Picture na pulpicie, normalna nakładka Steam w grze; PS dwa razy → **główne okno Console Mode, bez startu sesji i zmiany ekranów**; PS przytrzymany **5 sekund** → nakładka Console Mode.
- Dodano czysty `GuideButtonGesture` i integrację z istniejącym próbkowaniem Sony/XInput/HID. Okno dwukliku ma 350 ms od pierwszego puszczenia, każde krótkie naciśnięcie mniej niż 700 ms. Przytrzymanie otwiera nakładkę raz po 5000 ms, bez późniejszego pojedynczego kliknięcia. Jeden pad kończy cały gest; rozłączenie, wznowienie, blokada, przechwytywanie skrótu i zmiana ustawienia zerują stan. Zmiana czasu wstecz odrzuca gest.
- `GuideButtonGestures` jest domyślnie włączone, ma trwały przełącznik w System → Pad. Nadpisuje dawne skróty z samym Guide; kombinacje pozostają dostępne. Wyłączenie przywraca dawne przypisania. Aplikacja pozostaje w zasobniku po zamknięciu okna, żeby rozpoznawać gesty. Globalny odczyt ma 20 ms w tym trybie i wraca do 100 ms po wyłączeniu; korzysta z istniejących buforów.
- Pojedynczy gest otwiera Big Picture tylko bez rozpoznanej gry i przy bezpiecznie znanym stanie Steam. W grze i przy nieznanym stanie działający Steam zachowuje swoją nakładkę. Nie blokuje się fizycznego Guide, nie zmienia konfiguracji Steam, Game Bar ani sterowników; Steam może niezależnie widzieć pierwszy fizyczny PS także podczas dwukliku.
- **Pełne testy Debug i Release: po 2153/2153**, zero błędów i pominięć (`artifacts/guide-release.log`, `guide-debug.log`); WinUI x64 bez ostrzeżeń/błędów (`guide-winui-build.log`). Nowych regresji gestów jest 19, w tym odczyt XInput bez jakichkolwiek dawnych przypisań. Siedem katalogów ma po **679** kluczy; audyt opcji bez problemów (`guide-audit.log`).
- Opisy są w siedmiu README/poradnikach oraz obu changelogach. Nowych gestów nie testowano fizycznie, ponieważ użytkownik zakończył próby ręczne; nie oznaczać ich jako odebranych sprzętowo. Nie podmieniono zainstalowanego EXE hosta. Poprzednie poprawki: `032a8ce` (krzyżak), `05438ae` (Steam/CDPR), dokumentacja/VM: `12983f0`.

**Użytkownik zakończył na teraz próby ręczne. Wszystkie mostki i LauncherProbe zatrzymane. VM ConsoleMode-SignIn-c04ed440 ma stan Saved. Nie wznawiać prób wymagających użytkownika bez nowego zlecenia.**

### Zakończone zmiany i potwierdzone wyniki

- W VM użytkownik potwierdził hasło, działanie pada po blokadzie, odblokowanie testowym PIN-em, mieszczącą się klawiaturę oraz płynny, szybszy ruch przytrzymanym krzyżakiem. Moduł jest osobnym AT, a uwierzytelnia natywny Windows. Testowy transport LAB nie dowodzi natywnego USB/Bluetooth przed logowaniem.
- Właściwy LAB w VM: `8C51BD6A9BF8F3FB7397`; staging `C:/CM-Lab/payload-resume`; bieżące źródła artefaktów `artifacts/resume/controller-access-lab`. Zastane poprawki mutexu i licznika krzyżaka zostały zachowane. Po kolejnych bootach widziano pojedynczy proces modułu; pełne przełączanie kont i usunięcie pozostają do próby.
- Dodano rozpoznawanie wspólnej instalacji REDlaunchera użytkownika i zainstalowanych wersji Steam Cyberpunka 2077 / Wiedźmina 3 (1091500/292030), oprócz skrótów GOG/Galaxy aktywnego konta Steam. Metadane, folder i rzeczywisty obraz gry są weryfikowane bez zmiany poleceń startu czy konfiguracji Steam. Cztery dodatnie regresje wspólnego REDlaunchera nie przechodziły przed poprawką.
- **Końcowe Debug i Release: po 2134/2134, zero błędów i pominięć**, po zmianie siedmiu tekstów pomocy. Logi `artifacts/resume-release-final.log` i `resume-debug-final.log`. WinUI x64: zero ostrzeżeń/błędów, `resume-winui-final.log`.
- Oba warianty modułu zbudowane. Normalny DLL nie zawiera LabCursor, AddLabInput, RunLabProof, Windows Forms ani LabBridge; `artifacts/resume-production-separation.json`. Manifesty obu EXE sprawdzone: `asInvoker`, `uiAccess=true`.
- Audyt ustawień: zero problemów, siedem katalogów po 677 kluczy (`resume-audit.log`). Zaktualizowano siedem README i poradników, oba changelogi, ROADMAP, TESTING i GEMINI. Kontrola 258 odsyłaczy w 33 dokumentach: zero braków (`resume-docs.json`). Siedem README pozostaje bez wzmianki RDR2. Zachowano zakończenia niezmienionych linii.
- Host nadal ma EXE `1.7.4+3fb7f60914eb9b24b1d409d5584813d07057ae06`. Nie podmieniono go, nie publikowano wydania, nie instalowano modułu logowania ani zaufania certyfikatowi na hoście.

### Otwarty odbiór Steam / GOG — nie przedstawiać jako zakończony

- Na hoście jest Cyberpunk **Steam**, nie potwierdzono zainstalowanej gry GOG. Czytnik produkcyjnego DLL rozpoznał rzeczywistą instalację w drugiej bibliotece i aktywny profil gry.
- Użytkownik potwierdził, że launcher działa padem, a gra zachowuje zwykłe sterowanie. **Jednak oba pomiary automatycznego kursora mają `LauncherFrames=0`** (`resume-launcher-live.log`, `resume-launcher-diagnostic.log`). To nie potwierdza włączania myszy Console Mode; sterowanie mógł zapewnić Steam Input. Nie dopisywać pozytywnego odbioru na podstawie samej deklaracji przepływu.
- W drugim odczycie widziano `steamwebhelper`, później niesklasyfikowane okno. Dodatkowy diagnostyczny automat pokazujący nazwę procesu uruchomiono, ale użytkownik zakończył dalsze próby (`resume-launcher-focus.log` ma `ProfileFrames=0`). Nie odtworzono ostatecznie przyczyny. Nie rozszerzać polityki na dowolne procesy ani nie dodawać wymuszania fokusu bez dowodu.
- Izolowany `artifacts/resume/launcher-probe` używa rzeczywistego DLL produkcji i metod SteamLauncherPointerReader, LauncherPointerTarget oraz ControllerMouse. Nie uruchamia ConsoleEngine, nie przełącza ekranów, nie zapisuje ustawień Steam/hosta. Ma limit sześciu minut i plik `stop` w katalogu EXE; przed ponownym uruchomieniem usunąć tylko ten plik. Odczyty logują stan, kategorie/nazwy procesów i agregaty, bez pól okien czy surowych przycisków.
- Następna interaktywna próba: faktyczny REDlauncher z fokusem (ew. Alt+Tab), przez chwilę bez naciskania Graj, odczyt procesu/ścieżki i decyzji produkcyjnej polityki. Potem przejście do gry, powrót do Steam i osobny scenariusz GOG/Galaxy z chmurą/modami. Pozostają również Xbox, natywne USB/Bluetooth przed logowaniem oraz drugie konto i odinstalowanie modułu w osobnym środowisku testowym.

## Historia wznowienia — 21.12.2026 (poniższe opisy nie są bieżącym punktem wznowienia)

### Zakończony etap interaktywnego logowania w VM

- Użytkownik potwierdził: krzyżak porusza kursorem, zalogowanie na CMPlayer; następnie **pad działa po blokadzie i PIN odblokowuje**. To rzeczywista próba użytkownika w konsoli VM, z wejściem transportowanym mostkiem LAB. Nie jest dowodem natywnego USB/Bluetooth przed logowaniem.
- Na prośbę użytkownika zastąpiono kroki i opóźnienie powtarzania krzyżaka **ciągłym ruchem** przez `PointerMotion` w każdej klatce. Prędkość wynosi około 0,63 wysokości ekranu/s, przekątna ma taką samą prędkość jak kierunek prosty. Puszczenie zatrzymuje ruch, neutralny start i jeden właściciel są zachowane.
- Użytkownik odebrał płynność i szybkość jako poprawne. Najnowszy podpisany LAB w VM to **`8C51BD6A9BF8F3FB7397`**. `artifacts/resume-dpad.log`: 20 testów modułu zaliczonych. VM zapisano po zakończeniu mostka.
- Wyjaśniono, że Cyberpunk na hoście jest **wersją Steam**, z dodatkowym REDlauncherem. Odczyt samego `shortcuts.vdf` nie obejmował takiego startu. Dodano `SteamLauncherProfiles` dla lokalnych, zainstalowanych gier Steam 1091500/292030, z kontrolą manifestu, faktycznego obrazu gry i ograniczonym wyszukiwaniem w bibliotekach. Cztery nowe testy przeszły (`artifacts/resume-native-steam.log`). Rzeczywista próba jest kolejnym etapem.

- Repozytorium pozostaje na `feat/session-controller-launch`, commit bazowy `7b8ea18`. Zachowano zastane zmiany `Program.cs`, `LabInput.cs` i tego pliku. Zainstalowana aplikacja hosta i zaufanie certyfikatów hosta pozostają bez zmian.
- Pierwszy pełny zestaw Release po wznowieniu: **2123/2123**, log `artifacts/resume-release-tests.log`. Wariant LAB z zastanymi poprawkami mutexu, scan-code i licznika krzyżaka wdrożono wyłącznie w VM jako `28AB8D183F50003B886B`; po czystym restarcie działał jako SYSTEM na Winlogon.
- Użytkownik potwierdził ruch gałką i dopasowanie klawiatury, zgłosił brak działania krzyżaka. Licznik LAB wykazał `LabDpadFrames=46`, `Rejected=0`: przyciski docierały, ale emulowane strzałki nie zapewniały nawigacji po natywnym OSK.
- Zmieniono krzyżak na małe kroki kursora (8–48 px, zależnie od wysokości ekranu), z istniejącym opóźnieniem i powtarzaniem oraz neutralnym startem. Nie odczytuje pól, tekstu ani układu klawiatury. Cztery nowe testy obejmują skalę, brak kierunku i znoszenie przeciwnych kierunków.
- Przebudowany i podpisany wewnątrz VM LAB `6B7338564BF6C7A9BFD3` uruchomił się automatycznie po czystym restarcie: SYSTEM, Winlogon, `InputEligible=true`, bez błędów. Ręczna próba nowego krzyżaka i logowania trwa. Mostek ma limit 10 minut; przed zakończeniem zatrzymać jego proces i zapisać/wyłączyć VM.
- Odtworzono błąd wspólnego REDlaunchera poza folderem gry: cztery dodatnie przypadki regresji nie przechodziły. Polityka dopuszcza teraz dokładny `%LOCALAPPDATA%/Programs/CD Projekt Red/REDlauncher/REDlauncher.exe`, tylko dla wybranej recepty Galaxy/CDPR; nadal odrzuca pliki o tej samej nazwie w innym miejscu, inne gry i pliki gry. Łącznie 29 testów wybranych przeszło (`artifacts/resume-focused.log`).
- Aktualne pliki LAB są w `artifacts/resume/controller-access-lab`; gość ma staging `C:/CM-Lab/payload-resume`. Instalator zweryfikowano SHA-256 przed uruchomieniem w VM. Powtórne wdrożenie skopiowało wyłącznie dwa zmienione pliki.
- Automatyzacja podglądu okna (`@oai/sky`/node_repl) nie startuje: `CreateProcessWithLogonW failed: 3`, również po resecie. VMConnect działa; użytkownik wykonuje próby fizycznie. Nie próbować automatycznie wpisywać danych logowania.
- Pozostają: odbiór nowego krzyżaka, blokada/odblokowanie, testowy PIN i drugie konto; sprawdzenie pasywnych instancji; prawdziwy GOG/Steam (zapytano o dostępną grę); pełne testy obu konfiguracji, oba warianty modułu, WinUI, audyt i aktualizacja dokumentacji. Starsze sekcje poniżej opisują historię, a nie aktualny punkt wznowienia.

Instrukcja przejęcia pracy przez Gemini jest w [GEMINI.md](GEMINI.md), wraz z listą siedmiu lokalnych skilli i ich ścieżkami. Zewnętrzny folder startowy ma również GEMINI.md przekierowujący do właściwego repozytorium. Dodanie instrukcji nie zmienia stanu implementacji ani wyników testów.

## CHECKPOINT PRZED LIMITEM — 21.12.2026

### Aktualizacja po wznowieniu (21.12.2026 — etap wdrożenia FitKeyboard LAB do VM)

- Przebudowano wariant LAB `ConsoleMode.ControllerAccess` (bez zmiany ExecutionPolicy) z `ControllerAccessPolicy.FitKeyboard` oraz strażą zerowego prostokąta. Skopiowano go do `C:\CM-Lab\payload-lab` i zweryfikowano zgodność SHA-256 `Install.ps1` (`2F91995432F92E7449637982001A8EA8F0C86E9DF39E0C038924D14F54C07BD5`).
- Wewnątrz VM podpisano EXE i DLL istniejącym certyfikatem `CN=Console Mode isolated VM test publisher` (`515184EC28181A6750F4F19575F09027A732A407`, status `Valid`) i zainstalowano wersję `6BB244368A7F793FC053`.
- Pierwszy twardy restart (`Restart-VM -Force`) cofnął `StartExe` do poprzedniej wersji i zostawił niekompletny folder, co wykryła weryfikacja sum `Install.ps1`. Po usunięciu częściowego folderu, ponownej instalacji (`464` pliki) i czystym `Restart-Computer -Force` wewnątrz gościa moduł `6BB244368A7F793FC053` uruchomił się sam po boocie jako `SYSTEM` w sesji 1 na `Winlogon` (`InputEligible=true`, `Rejected=0`, `Error=null`, `LogonUI` aktywny). Rozdzielczość VM to `1024×768`.
- Audyt opcji `check_options.py` zwrócił `0` problemów (7 katalogów, po 677 kluczy). Otwarto VMConnect (`PID 11496`, unikalny tytuł `ConsoleMode-SignIn-c04ed440 na localhost - połączenie z maszyną wirtualną`) i uruchomiono testowy mostek `Relay-Pad.ps1` (`VM controller relay ready; host input remains read-only`, limit 10 min).

### Aktualizacja po próbie logowania i dodaniu D-pad (21.12.2026)

- **POTWIERDZONE logowanie hasłem na konsoli VM**: `quser` wewnątrz VM potwierdził `cmplayer console 1 Active 21/12/2026 16:28` (UTC) po serii `LabPackets=6123`, `LabMotionFrames=1051`, `Rejected=0`, `Error=null` i uruchomieniu `osk.exe`. (Hasło fikcyjnego konta `CMPlayer` zostało tymczasowo zresetowane wyłącznie w VM i nie jest zapisywane w Git ani `HANDOFF.md`.)
- **Przyczyna błędu `"To sign in remotely..."`**: zmiana rozdzielczości w VMConnect przełączyła go w **Enhanced session (RDP)**, a zwykłe konto `CMPlayer` nie należy do `Remote Desktop Users` (test ma pozostać na lokalnej sesji konsoli, dlatego należy wyłączyć `View → Enhanced session`).
- Dodano obsługę krzyżaka (D-pad) dla DualSense i Xbox w `ConsoleMode.ControllerAccess`:
  - `ControllerMapping.SonyDpad` odczytuje wyłącznie hat-switch (bez mieszania wychylenia lewej gałki z `SonyButtons`).
  - `SonyPointerSource.Dpad` udostępnia bity D-pad dla `ConsoleMode.ControllerAccess` i `LabBridge`.
  - `ControllerAccessGesture` obsługuje `Up/Down/Left/Right` z powtarzaniem przy przytrzymaniu (`420 ms` / `130 ms`), neutralnym startem i zerowaniem przy rozłączeniu lub zmianie pada.
  - `Program.cs` wysyła atomowe pary `KEYEVENTF_EXTENDEDKEY` dla `VK_UP`/`VK_DOWN`/`VK_LEFT`/`VK_RIGHT` (wyłącznie `SYSTEM` na `Winlogon`).
  - `LabInput.cs` i `LabBridge/Program.cs` przekazują opcjonalne flagi D-pad (tylko LAB); `LabCursor.cs` odświeża `TopMost`, żeby żółty kursor nie chował się za `osk.exe` (tylko LAB).
  - Dodano testy regresji w `ControllerAccessTests.cs` (`19/19` zaliczonych). Przebudowano `LabBridge`, oba warianty `ConsoleMode.ControllerAccess` (`LAB` i normalny) oraz `ConsoleMode.SignInProbe` bez ostrzeżeń i błędów.
  - Wdrożono i podpisano wewnątrz VM (`Valid`) nową wersję LAB **`C827F47DE480DF8B987D`**. Sesja `cmplayer` (`console 1`) pozostała aktywna.
  - Podczas próby blokady (`Win+L` o `16:36:08` UTC, bez wcześniejszego restartu po podmianie `StartExe`) moduł nie uruchomił się (`AtBroker` nie działał, brak `state-1-Winlogon.json` dla nowej wersji; `HKLM` i wszystkie gałęzie `HKU` miały poprawną `Configuration=ConsoleModeControllerAccess`). Zanotowano też `state-2-Winlogon.json` z `DesktopNotActive` w sesji RDP 2.
  - Wzmocniono `Relay-Pad.ps1` przed przejściowym `IOException` (`File.Replace` / `Remove-Item`), wykonano czysty restart VM (`Restart-Computer -Force`, boot `16:38:48` UTC) i potwierdzono automatyczny start **`C827F47DE480DF8B987D`** jako `SYSTEM` w sesji 1 na `Winlogon` (`PID 4708`, `InputEligible=true`, `Rejected=0`, `Error=null`).
  - **Potwierdzone drugie logowanie hasłem po czystym boocie (`C827F47DE480DF8B987D`)**: użytkownik potwierdził działanie („dziala ale nie sprawdzalem d-pad”), `LabPackets=643`, `LabMotionFrames=107`, `Rejected=0`, `quser`: `cmplayer console 1 Active 21/12/2026 16:40` UTC. (Do sprawdzenia w kolejnym kroku: D-pad, testowy PIN, blokada `Win+L` oraz dlaczego na `Default` pojawiły się dwa procesy pasywne `ConsoleMode.ControllerAccess`.)
  - Następny krok użytkownika: w `Settings → Accounts → Sign-in options` na `CMPlayer` ustawić testowy PIN, zablokować (`Win+L`) i sprawdzić **D-pad**, dopasowanie OSK, kursor nad OSK oraz odblokowanie PIN-em.
- Uwaga do kolejnego etapu GOG/Steam: na hoście istnieje `%LOCALAPPDATA%\Programs\CD Projekt Red\REDlauncher\REDlauncher.exe`, a `LauncherPointerPolicy.IsOwnedImage` akceptuje obecnie `REDlauncher.exe` tylko w folderze gry.

Użytkownik poprosił teraz o zapis postępu. Zlecenie dokończenia logowania padem i automatycznego GOG w Steam Big Picture NADAL TRWA. Nie oznaczać go jako zakończonego.

### Obowiązujące decyzje

- **Użytkownik wybrał wyłącznie testy modułu logowania w VM. Nie ma zgody na instalację ani zaufanie certyfikatowi na hoście. Nie wykonywać tych czynności.**
- Zainstalowana aplikacja hosta pozostaje publiczną 1.7.4. Nie publikowano i nie podmieniano EXE.
- Do przygotowania artefaktu utworzono niezaufany certyfikat deweloperski w Cert:\CurrentUser\My z nieeksportowalnym kluczem. Odcisk publiczny to 1B403A9A2F42F28C9902156F28901C34F1754C3C. Nie dodano go do Root/TrustedPublisher hosta. Nie eksportować klucza.
- Wszystkie zaufane certyfikaty testowe, instalacje AT i fikcyjne konta dotyczą tylko osobnej VM.

### Ścieżki i stan środowiska

- Repozytorium C:/Users/z/Desktop/consolemode-main/artifacts/fork-prep/consolemode, gałąź feat/session-controller-launch, baza tego etapu 15e690e.
- VM ConsoleMode-SignIn-c04ed440 została teraz zapisana poleceniem Save-VM. **Stan Saved**, bez zajmowania RAM. Wznowienie przez Start-VM -Name ConsoleMode-SignIn-c04ed440.
- Katalog VM C:/Users/z/AppData/Local/ConsoleModeBuildTools/labs/SignIn-c04ed440. Dynamiczny VHDX 90 GiB, Windows 11 Pro 26300, Secure Boot, vTPM, 4 vCPU, dynamiczny RAM 3–8 GiB, Default Switch.
- Źródłowy ISO od użytkownika C:/Users/z/Desktop/chatgpt-win11/Windows11_Client_x64_en-gb_26300_9457.iso jest nadal zamontowany jako F tylko do odczytu. Nie zmieniano partycji fizycznych hosta.
- Fikcyjne konta to CMAdmin i CMPlayer. PowerShell Direct działa z admin.credential.xml w katalogu VM. Nie ujawniać i nie przenosić poświadczeń do repozytorium. **player.credential.xml jest nieaktualny**, bo zmieniono hasło fikcyjnego konta do ręcznej próby i podano je użytkownikowi w rozmowie.
- Bieżące artefakty C:/Users/z/AppData/Local/Temp/ConsoleMode-Completion-c04ed440. Nie mylić z poprzednimi ConsoleMode-Verify-*.
- Folder controller-access ma starszą normalną kompilację, podpisaną niezaufanym wydawcą hosta. Folder controller-access-lab ma najnowszy LAB z poprawką rozmiaru OSK, ale ostatnia poprawka **nie została jeszcze wdrożona do VM**.
- Zarejestrowany folder modułu w VM należy odczytać z StartExe w HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Accessibility\ATs\ConsoleModeControllerAccess. Instalator wylicza katalog wersji z hashy, nie zgadywać nazwy.
- VMConnect pozostaje otwarty. Ostatni PID 21352 nie musi być aktualny po wznowieniu. Sky zwracał jeden tytuł zawierający nazwę VM i aplikację process:C:\Windows\System32\vmconnect.exe.
- **LabBridge i relay są zatrzymane**. Skrypt wznowienia Relay-Pad.ps1 jest w katalogu VM, a pliki mostka w katalogu prób /bridge.

### Co jest w kodzie

- SteamShortcuts czyta ograniczony binarny shortcuts.vdf aktywnego konta i wybranego skrótu. Rozumie DWORD ze znakiem, odrzuca błędne/niejednoznaczne wpisy, pliki powyżej 2 MiB i UNC. GOG/Galaxy/REDlauncher oraz wskazane gry są rozpoznawane bez dowolnego launcher.exe.
- SteamLauncherPointerReader czyta metadane w tle. SteamLauncherLease zachowuje profil przez maksymalnie 90 sekund przekazania Galaxy; zmiana konta, inna gra lub nieznany stan kasują dopasowanie.
- LauncherPointerSession publikuje cały profil pod krótką blokadą i odrzuca spóźniony wynik po wyłączeniu, zmianie launchera i przywracaniu. Odczyt plików nie blokuje UI.
- Dodano SteamLauncherMouse, domyślnie true tylko jako funkcję sesji konsolowej, osobny przycisk w ustawieniach pada i dwie frazy we wszystkich siedmiu katalogach. Teraz po 677 kluczy.
- tools/ConsoleMode.ControllerAccess to osobny moduł UIAccess z natywnymi zasobami siedmiu języków. Nie jest Credential Providerem. Nie czyta pól logowania i nie przechowuje haseł/PIN-ów. Native Windows i jego OSK wykonują uwierzytelnienie.
- Normalny wariant jest pasywny na Default. Wejście wysyła wyłącznie SYSTEM na aktywnym Winlogon do chronionego LogonUI, LockApp lub OSK. A/✕ to pełne kliknięcie jednym pakietem, Menu/Options otwiera OSK, B/○ to Escape. Po podłączeniu wymagany neutralny stan.
- Build.ps1 kompiluje RC i moduł, opcjonalnie podpisuje. Install.ps1 wymaga administratora i zaufanych podpisów EXE/DLL, chroni Program Files i instaluje wersjonowane foldery. Zachowuje inne aplikacje dostępności.
- Zimny start działa po dopisaniu nazwy AT do Configuration w HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Accessibility. Sam wpis w .DEFAULT nie wystarczał. HKCU jest obsługiwany osobno, a HKLM Run konfiguruje kolejne konta przy ich zwykłym logowaniu.
- Zdrowie modułu jest zapisywane pod chronionym folderem wersji, w podfolderze state. **Nie wracać do zapisu SYSTEM do niezweryfikowanego ProgramData.**
- LabInput, LabProof, LabCursor i UseWindowsForms są objęte symbolem CONTROLLER_ACCESS_LAB. Nie włączać go w produkcji. Zwykła kompilacja nie ma wejścia z pliku ani testowego znacznika kursora.

### Potwierdzone wyniki i problemy

- WinUI x64 po zmianach silnika kompiluje się z zerem błędów i ostrzeżeń. Log artifacts/steam-integration-build.log.
- Wcześniejszy pełny zestaw miał 2100 zaliczeń. Późniejsze 27 wybranych testów przeszło, log artifacts/completion-focused.log. **Końcowy pełny zestaw Release w tym checkpoincie ma 2116 zaliczeń, zero błędów i pominięć**, log artifacts/completion-checkpoint-tests.log. Obejmuje ostatnią straż FitKeyboard dla zerowego prostokąta. Debug na najnowszym kodzie jest jeszcze do uruchomienia.
- W VM Windows po restarcie sam uruchomił podpisany moduł jako SYSTEM w sesji 1 na Winlogon, z InputEligible=true.
- Wariant LAB --lab-proof, uruchomiony przez ten sam manager AT po boot, potwierdził MoveAccepted=true, CursorChanged=true, SystemKeyboardVisible=true, bez błędu klawiatury.
- Hyper-V nie przekazuje Sony HID bezpośrednio. Mostek LAB czyta fizycznego pada na hoście i przekazuje stan przez PowerShell Direct do chronionego pliku w VM. To **testowy transport, nie dowód natywnego HID/Bluetooth przed logowaniem**.
- Hostowa część mostka nie wysyła wejścia na hoście. Działa tylko przy aktywnym oknie wybranej VM. Pakiety nie są logowane, wygasają po 600 ms, a plik jest usuwany po zakończeniu. W Relay-Pad.ps1 File.Replace musi dostać [NullString]::Value, nie $null.
- Użytkownik początkowo zgłosił brak ruchu, potem doprecyzował: „OPTIONS DZIALA, galka tez dziala wtedy ale klawiatura wychodzi poza i nie moge nic zrobic jesli poza jest”. Dotarcie kliknięcia, Options i ruch przy OSK są potwierdzone. **Nie potwierdzono zalogowania hasłem ani PIN-em.**
- Hyper-V może maskować kursor gościa kursorem hosta. Dlatego tylko LAB dostał nieaktywny, przepuszczający kliknięcia żółty znacznik kursora i liczniki LabPackets/LabMotionFrames w health JSON.
- Rzeczywisty, tylko odczytowy wywołany produkcyjny reader Steam na hoście nie zgłosił wyjątku. Nie było wybranego wspieranego launchera. To nie jest pełna próba GOG.

### Dokładny punkt wznowienia

1. Najnowszy kod dodaje ControllerAccessPolicy.FitKeyboard i okresowe ograniczanie pozycji/rozmiaru natywnego OSK do obszaru roboczego monitora. Test obejmuje zmianę rozdzielczości, ujemne współrzędne i zerowy prostokąt. LAB skompilował się, lecz po ostatniej drobnej straży dla zera należy przebudować i dopiero wdrożyć.
2. Wznowić VM. Przebudować Build.ps1 -Lab do controller-access-lab. Skopiować jego zawartość do C:/CM-Lab/payload-lab oraz aktualny instalator do C:/CM-Lab/Install.ps1 w VM.
3. W VM podpisać EXE/DLL istniejącym certyfikatem CN=Console Mode isolated VM test publisher z Cert:\LocalMachine\My i sprawdzić Valid. Uruchomić instalator i zrestartować wyłącznie VM. StartParams dla próby interaktywnej to --accessibility.
4. W świeżym gościu pliki skryptów mają Restricted. Nie zmieniać polityk hosta i nie wyłączać zabezpieczeń. Wcześniej wykonano przeglądnięty skrypt instalatora jako ScriptBlock przez PowerShell Direct po porównaniu SHA-256 z repozytorium. Import TrustedPublisher gościa był odrzucany, ale Root gościa i podpisy EXE/DLL działają.
5. Po boot odczytać health JSON z folderu StartExe/state i sprawdzić SYSTEM, Winlogon, InputEligible. Następnie wznowić Relay-Pad.ps1. Zweryfikować nowy PID i filtr tytułu VMConnect, bo bridge wymaga --window-pid. Relay ma limit 10 minut.
6. Powtórzyć z użytkownikiem próbę zmieszczonej klawiatury. Hasło/PIN dotyczy tylko fikcyjnego konta. Następnie odebrać wejście na pulpit hasłem, przygotować testowy PIN przez natywne ustawienia Windows i sprawdzić blokadę/odblokowanie padem. Oba scenariusze są nadal NIEODEBRANE.
7. Dokończyć odbiór GOG/Steam w izolowanym scenariuszu, najlepiej z rzeczywistym skrótem. Automatyczna polityka jest zaimplementowana, pełna gra i obsługa okien launchera nie przeszły próby.
8. Uaktualnić siedem poradników/README, oba changelogi i ROADMAP zgodnie z rzeczywistym wynikiem. Poprzednie opisy nadal mówią o braku integracji Steam. Uruchomić audyt opcji, pełne testy Debug/Release, kompilację obu wariantów modułu oraz kontrolę, że produkcja nie ma kodu LAB.
9. Zatrzymać relay i zapisać/wyłączyć VM przed końcem kolejnego etapu. Nie instalować na hoście i nie publikować bez nowego zlecenia.

## Trwające dokończenie logowania i GOG ze Steam Big Picture

Użytkownik zlecił dokończenie obu funkcji i pełne próby. Prace są w toku, poniższe wcześniejsze podsumowania nie oznaczają odbioru tej nowej implementacji.

- Dodano ograniczony parser `shortcuts.vdf`, odczyt wyłącznie aktywnego konta i skrótu Steam oraz współdzielony profil automatycznej myszy. Silnik odczytuje metadane w tle. Kursor nadal wymaga dokładnego dopasowania ścieżki launchera i pierwszego planu. W ustawieniach pada jest osobny przełącznik, domyślnie włączony tylko dla sesji konsolowej. Dodano dwie frazy do siedmiu katalogów, teraz po 677 kluczy.
- Pierwszych 12 testów skrótów Steam przeszło, w tym ucięte pliki, duplikaty, identyfikatory DWORD ze znakiem i odrzucanie nieznanych programów. Pełny zestaw ma na tym etapie 2100 zaliczeń. WinUI x64 buduje się bez ostrzeżeń. Próba prawdziwego Steam/GOG nadal jest do wykonania.
- Użytkownik wskazał obraz `C:/Users/z/Desktop/chatgpt-win11/Windows11_Client_x64_en-gb_26300_9457.iso`. Zamontowano go jako F. Zbudowano osobny VHDX z edycją Pro bez zmiany dysków systemowych hosta. Maszyna `ConsoleMode-SignIn-c04ed440` działa, ma Secure Boot, wirtualny TPM i dwa fikcyjne konta lokalne. Host ma 32 GB RAM, maszyna korzysta dynamicznie z 3–8 GB.
- Pliki VM, dziennik instalacji i zaszyfrowane poświadczenia wyłącznie fikcyjnych kont są w `C:/Users/z/AppData/Local/ConsoleModeBuildTools/labs/SignIn-c04ed440`. Nie kopiować haseł ani plików poświadczeń do repozytorium i raportów. Obrazu źródłowego nie zmieniano.
- Powstaje oddzielny `tools/ConsoleMode.ControllerAccess`, z manifestem UIAccess i natywnymi zasobami siedmiu języków. A / ✕ ma wysyłać pełne kliknięcie, Options / Menu uruchamiać systemowe OSK, B / ○ wracać. Program nie czyta pól logowania ani nie zapisuje przycisków, haseł czy PIN-ów. Na normalnym pulpicie pozostaje pasywny.
- Pierwsza kompilacja modułu powstała. Zweryfikowano manifest. Tylko w VM utworzono testowego wydawcę, podpisano moduł, zaufano certyfikatowi i zainstalowano pliki pod Program Files z prywatnymi uprawnieniami zapisu. Podpisy mają status Valid. Rejestracja i start przed logowaniem są obecnie sprawdzane po restartach VM. Konfiguracja logowania, magazyny certyfikatów i konta na hoście pozostają nietknięte.
- Używać `C:/Users/z/AppData/Local/Temp/ConsoleMode-Completion-c04ed440` jako bieżącego katalogu roboczego prób. Nie mylić z poprzednimi `ConsoleMode-Verify-*`. Żadna nowa paczka nie została opublikowana ani zainstalowana na hoście.

Ostatnia aktualizacja została wykonana 21 grudnia 2026 r. po rozszerzonej weryfikacji kodu, interfejsu, paczek i rzeczywistego DualSense przez USB oraz Bluetooth. Dokument należy aktualizować po ukończeniu każdego etapu i po istotnej zmianie wyników.

## Najważniejszy stan

- Etapy izolacji sesji i uruchamiania gier mają lokalną implementację oraz testy automatyczne. DualSense przeszedł odczyt USB i Bluetooth, a przez Bluetooth także rzeczywisty kursor, przewijanie i kliknięcia. Próby na dwóch kontach, Xbox i rzeczywistych grach pozostają do wykonania.
- Pełne zestawy Debug i Release mają po 2088 zdanych testów, zero błędów i zero pominiętych. Kompilacja WinUI Release x64 zakończyła się bez błędów i ostrzeżeń. Interfejs przeszedł wcześniej 156 sprawdzeń w siedmiu językach oraz próbę zapisu recepty gry.
- Osobny prototyp wejścia do logowania kompiluje się w wersji zwykłej i z manifestem UIAccess. Uruchomiono tylko odczyt stanu bieżącego pulpitu.
- Logowanie przed pulpitem i istniejący PIN nie zostały potwierdzone. Próba Bluetooth dotyczy aktywnego pulpitu Windows. Nie zainstalowano składnika logowania ani nie zmieniono zaufania certyfikatów.
- Zmiany pozostają lokalne. Nie opublikowano nowego wydania i nie aktualizowano działającej instalacji.
- Automatyczny kursor launchera działa po uruchomieniu własnej recepty Console Mode. Droga Steam Big Picture → GOG/REDlauncher nie jest jeszcze zintegrowana. Wymaga ręcznego włączenia myszy w menu sesji. To luka funkcjonalna, a nie tylko brak próby sprzętowej.
- Najnowsza dodatkowa prośba użytkownika wymaga utrzymywania tego pliku po każdym ukończonym etapie.

## Repozytorium i wersje

Właściwe repozytorium znajduje się w `C:/Users/z/Desktop/consolemode-main/artifacts/fork-prep/consolemode`. Katalog `C:/Users/z/Desktop/consolemode-main` zawiera starszą kopię. Nie przenosić do niej bieżących zmian.

Aktywna gałąź to `feat/session-controller-launch`. Została utworzona z `bb83bcf`, zawierającego lokalną zmianę położenia wyszukiwarki ustawień. Zachować tę zmianę przy dalszej pracy.

Lokalne checkpointy obejmują 5b68305 dla sesji i uruchamiania gier oraz 8ba2c5e dla eksperymentu logowania. Po ich utworzeniu ponownie zbudowano aplikację i oba warianty prototypu.

Publiczne `v1.7.4` odpowiada commitowi `3fb7f60914eb9b24b1d409d5584813d07057ae06` i nie zawiera obecnej implementacji. Numer aplikacji w źródłach nadal wynosi 1.7.4. Obecne zatwierdzenie dotyczy implementacji i testów. Publikacja następnego wydania i podmiana instalacji nie zostały zlecone w tym planie.

Przed rozpoczęciem dalszej pracy sprawdzić `git status --short --branch` i `git log -3 --oneline`. Nie resetować gałęzi do opublikowanego wydania.

## Zlecenie i decyzje

Użytkownik zatwierdził realizację [planu logowania i grania samym padem](https://chatgpt.com/space/page_2525cd6e26c481918889caeecaa6ad67) etapami oraz przeprowadzenie testów. Status zakończenia planowania nie oznacza ukończenia wszystkich funkcji.

- Pad ma wystarczyć od uruchomienia Windows, włącznie z wyborem konta i uwierzytelnieniem.
- Wymagane są hasło oraz istniejący PIN Windows Hello. PIN nie wymaga kamery. Rozpoznawanie twarzy nie jest celem.
- Konto rodzica zachowuje wymagane uwierzytelnianie. Nie wybrano automatycznego logowania na konto do grania.
- Zakres obejmuje Xbox i PlayStation, USB oraz połączenia bezprzewodowe. Pierwsze urządzenia testowe to Xbox i DualSense. Bluetooth i adapter Xbox wymagają oddzielnych prób.
- Steam prowadzi bibliotekę, znajomych i funkcje gry. Console Mode odpowiada za ekran, dźwięk, FPS, powrót do gry i odtworzenie pulpitu.
- PS / Guide w sesji Steam pozostaje dla Steama. Console Mode używa osobnej kombinacji sesyjnej. Wcześniejszy wybór to Create + △, propozycja włączenia po aktualizacji i działanie domyślne tylko w sesji. Zachować własne przypisania i świadome wyłączenia.
- Gry mają startować automatycznie tam, gdzie dana konfiguracja jest sprawdzona. Dodatkowe okna obsługuje awaryjny kursor z pada.
- Metodę startu zapamiętujemy osobno dla gry. Należy zweryfikować chmurę Galaxy, mody i wybór DX11/DX12.
- Sesje Windows oraz Steam/GOG mogą być wdrażane niezależnie od logowania. Ograniczenia hasła lub PIN-u trzeba przedstawić użytkownikowi przed zmianą zakresu tej części.

## Prace ukończone wcześniej

Wydanie 1.7.4 zostało opublikowane przed tym planem. README i poradniki zaktualizowano w siedmiu językach, a wzmianki o RDR2 usunięto z README. Wyniki wcześniejszej optymalizacji opisuje `docs/PERFORMANCE.md`.

Lokalny commit `bb83bcf` przenosi wyszukiwanie na górę lewego panelu ustawień. Wybór kategorii odbywa się po Tag, więc zmiana kolejności nie przesuwa wyników wyszukiwania i fokusu. Przeszło wtedy 2043 testów i kompilacja WinUI Release x64.

## Etap 1 — lokalna implementacja i testy zakończone

### Zmiany

- `SessionIdentity.cs` zapewnia adresowanie użytkownik + sesja oraz filtrowanie procesów z natychmiastowym zwalnianiem odrzuconych obiektów.
- `ProcessCatalog.cs`, `Native/ProcessLifetime.cs`, `Native/ProcessTree.cs` i `GameResumeService.cs` ograniczają procesy oraz okna do właściwej sesji.
- `Native/WindowsSession.cs` sprawdza sesję konsoli i aktywny pulpit. `SessionSignals.cs` rejestruje WTS. Zablokowany lub odłączony stan nie jest kasowany przez niepowiązane powiadomienie. Awaryjne odświeżanie działa, jeżeli rejestracja WTS się nie powiedzie.
- `App.xaml.cs` wiąże instancję i sygnały z użytkownikiem i sesją. Skróty, automatyczny start i polecenia są wstrzymywane na nieaktywnym koncie.
- Adres pipe to `ConsoleMode.Control.<SID>.<SessionId>`. Polecenia sterujące zwracają standardową odpowiedź `ok:false` z `session_inactive`. Odczyt statusu pozostaje dostępny uprawnionemu klientowi.
- `SessionOperations.Suspend()` przerywa przygotowywanie. Przywracanie sprawdza dostępność aktywnej sesji przed kolejnymi krokami przez `RestoreSteps`. Nieudane kroki zachowują informację o niepełnej operacji.
- Dane portable trafiają do `ConsoleMode_Data/users/<SID>`. Prywatne uprawnienia obejmują właściciela, SYSTEM i administratorów. Gdy nie da się ustawić ochrony, używana jest osobna lokalna ścieżka w `%LOCALAPPDATA%/ConsoleModePortable`.
- Migracja portable kopiuje tylko wybrane pliki starszej wersji należące do bieżącego użytkownika Windows. Oryginały pozostają nienaruszone, a istniejący profil nie jest nadpisywany.
- `ControllerPointerOwner.cs` wybiera jeden pad, bez łączenia drążków i kliknięć innych źródeł. `ControllerPointerGesture` zachowuje pierwszy świadomy klik i anuluje oczekujący po rozłączeniu.
- `ControllerMouse.cs` używa oddzielnych próbek Sony i XInput. Reaguje na odmowę SendInput. `SonyHidReader.cs` udostępnia próbki per urządzenie.

### Wykryte i poprawione problemy

Pierwotnie Steam był wyszukiwany bez SessionId. Nazwy kanałów mogły kolidować między kontami. Portable współdzielił profil i dziennik. Mysz łączyła przyciski i drążki różnych padów. Przy rozłączeniu próbka domyślna mogła zakończyć kliknięcie w innym oknie. Dodatkowy test ujawnił też potrzebę prawidłowego uzbrojenia pierwszego kliknięcia po neutralnym stanie.

W czasie wdrożenia poprawiono anulowanie kroków przywracania po utracie aktywnej sesji oraz brak prywatnych ACL na przenośnych nośnikach. Logika ma testy, ale całe przełączanie kont i fizyczne odtworzenie ekranów wymagają prób ręcznych.

## Etap 2 — lokalna implementacja i testy zakończone

### Zmiany

- `LaunchRecipe.cs` przechowuje i sprawdza EXE, argumenty i folder roboczy. Błędy konfiguracji startu mają lokalizowany komunikat.
- `Native/LaunchShortcut.cs` odczytuje .lnk przez IShellLink i IPersistFile, bez wykonania ani Resolve.
- Import skrótu w zakładce System zapisuje nazwę gry, pełne polecenie i folder roboczy. Nieudany zapis wycofuje nowy wpis.
- Dodano przełącznik kursora w launcherach i edycję folderu roboczego dla własnej aplikacji.
- `GogLaunchMetadata.cs` wykorzystuje lokalne goggame-*.info i istniejące obrazy Cyberpunka oraz Wiedźmina do identyfikacji gry. Nie zmienia polecenia Galaxy, renderera ani parametrów modów.
- `CustomProcessWatch` potrafi śledzić obraz gry, gdy Galaxy nadal działa. Ten sam plik EXE z innego folderu nie zastępuje oczekiwanej gry.
- Importowane gry uruchamiane przez ten sam Galaxy mają odrębne identyfikatory historii. Zachowano dotychczasową tożsamość zwykłych wpisów, aby nie resetować ich historii.
- `LauncherPointerPolicy` i `Native/LauncherPointerTarget` ograniczają automatyczne wejście do właściwego launchera i jego folderu. Przed wysłaniem wejścia sprawdzany jest również pierwszy plan.
- Siedem nowych tekstów dodano do każdego z siedmiu katalogów. Aktualna liczba kluczy wynosi 675.
- Oba changelogi, ROADMAP, siedem README i siedem poradników opisują zmiany. Wyraźnie oznaczono zachowanie kompilacji ze źródeł względem opublikowanych plików.
- `docs/TESTING.md` ma portugalską checklistę kont, padów, Steam Input, GOG i odzyskiwania.

### Wykonane próby

Test odczytał rzeczywisty, syntetyczny skrót Windows. Jego cel był celowo nieuruchamialnym plikiem i nie został wykonany. Sprawdzono zachowanie argumentów i folderu.

Testy obejmują migrację i ochronę danych, awaryjne użycie LocalAppData, śledzenie gry przy otwartym Galaxy, inny plik gry o tej samej nazwie, rozdzielenie historii, ograniczenie kursora do launchera oraz anulowanie kliknięcia po utracie źródła.

Nadal nie wykonano prób prawdziwego Galaxy, Cyberpunka, Wiedźmina ani nakładki Steam. Rozpoznawanie GameOverlayUI nie wykrywa pewnie każdej nakładki renderowanej w grze. Nie deklarować uniwersalnego przechwytywania wejścia ani działania wszystkich konfiguracji gier.

## Etap 3 — eksperyment przygotowany, działanie logowania niepotwierdzone

Źródła i instrukcje są w `tools/ConsoleMode.SignInProbe`. Prototyp jest osobny od aplikacji i instalatora.

Rozważano V2 Credential Provider dla hasła. Drugą drogą do zbadania jest osobny moduł technologii asystującej, pozwalający obsługiwać systemowy wybór konta i klawiaturę ekranową bez zbierania hasła lub PIN-u przez Console Mode. Sam uiAccess nie zapewnia dostępu do Winlogon. Kierunek AT wymaga podpisu, poprawnej rejestracji, chronionej lokalizacji i odtwarzalnych testów.

### Co rzeczywiście wykonano

- Zbudowano zwykły projekt .NET 8 dla Windows i opublikowano samodzielny wariant x64 z manifestem uiAccess=true.
- Zwykła wersja ma bezpieczny tryb `--inspect`, który nie wysyła wejścia. Uruchomiono wyłącznie ten tryb.
- Wynik obejmował sesję 1, pulpit Default, aktywną konsolę i uiAccess=false.
- Wykryto zero slotów XInput i zero kolekcji Sony. Nie było podłączonego pada do sprawdzenia tej ścieżki.
- Tryb wysyłania wejścia wymaga jawnych flag `--lab --run`, ma ograniczony czas i kończy pracę po zmianie pulpitu lub sesji. Nie uruchomiono go na komputerze użytkownika.
- Program nie odczytuje pól, treści okien, haseł ani PIN-ów. Nie zawiera rejestracji AT, instalacji certyfikatów i zmiany zasad kont.
- Wariant uiAccess jest niepodpisany i nie stanowi gotowego składnika logowania.

### Konkretne warunki pozostające do spełnienia

Host ma Hyper-V, ale Get-VM zwróciło zero maszyn. Windows Sandbox jest wyłączony. Nie wskazano obrazu Windows do izolowanej instalacji testowej. Nie utworzono VM, nie rejestrowano danych osobowych w Evaluation Center i nie zmieniano funkcji hosta.

Przed próbą na pulpicie logowania potrzebne są odtwarzalne środowisko Windows, podpis zaufany wewnątrz tego środowiska, zasoby MUI i właściwa rejestracja osobnego modułu AT. Potrzebne są także rzeczywiste pady. Wynik Hyper-V Enhanced Session przez RDP nie potwierdzi lokalnego Bluetooth ani całej ścieżki Hello.

Następny etap musi sprawdzić zimny start, wybór między dwoma kontami, systemowe hasło i istniejący PIN, błędne dane, blokady kont, rozłączenie pada, restart i usunięcie modułu. Zachować działające systemowe metody logowania. Nie wyłączać Hello, UAC, BitLocker ani providerów w celu przejścia testu.

Przydatne źródła są następujące.

- [Credential Providers](https://learn.microsoft.com/en-us/windows/win32/secauthn/credential-providers-in-windows).
- [Rejestracja technologii asystujących](https://learn.microsoft.com/en-us/windows/win32/winauto/ease-of-access---assistive-technology-registration).
- [Bezpieczeństwo AT](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-securityoverview).
- [SendSAS](https://learn.microsoft.com/en-us/windows/win32/api/sas/nf-sas-sendsas).
- [Windows 11 Enterprise Evaluation](https://www.microsoft.com/en-us/evalcenter/evaluate-windows-11-enterprise).

## Wyniki i artefakty

- Pełne zestawy Debug i Release mają po 2088 zdanych testów. Wynik obejmuje poprawki stref martwych, sprzątania timera oraz późniejszego przeglądu migracji i folderów roboczych.
- Kompilacja WinUI Release x64 ma zero błędów i zero ostrzeżeń.
- Audyt opcji nie zgłosił problemów w swoim zakresie. Sprawdził siedem katalogów po 675 kluczy.
- Usunięto ostrzeżenia CA1416 dla importera skrótów przez oznaczenie platformy Windows.
- Przywrócono zakończenia niezmienionych wierszy w plikach mających wcześniej mieszane LF i CRLF. Unikać ponownego masowego normalizowania przy zapisie i dodawaniu do indeksu.
- Logi są w `artifacts/session-tests.log`, `session-build.log`, `session-audit.log` i `native-session-tests.log`.
- Wynik odczytu diagnostycznego jest w `artifacts/signin-probe-inspect.json`.
- Eksperymentalna paczka UIAccess jest w `artifacts/signin-probe-secure`. Nie została podpisana, zarejestrowana ani uruchomiona na bezpiecznym pulpicie.
- CI otrzymało krok kompilacji eksperymentu. Nie uruchamiano zdalnego CI dla tej gałęzi.
- Nie wykonano instalacji ani podmiany aplikacji na komputerze.
- Zweryfikowano 216 odsyłaczy względnych w 16 dokumentach. Nie znaleziono brakujących plików.
- Odczytano manifesty z obu plików EXE prototypu. Wariant zwykły ma uiAccess=false, a eksperymentalny uiAccess=true. Oba są niepodpisane.
- Nie utworzono PR, więc changelogi nie zawierają wymyślonego numeru PR.

## Jak odtworzyć sprawdzenia

Polecenia uruchamiać we właściwym repozytorium. SDK jest dostępne lokalnie.

```powershell
$env:DOTNET_ROOT = Join-Path $env:LOCALAPPDATA 'ConsoleModeBuildTools/dotnet-8.0.428'
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj -c Release --nologo
dotnet build src/ConsoleMode/ConsoleMode.csproj -c Release -r win-x64 --nologo -p:Platform=x64 -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true
dotnet build tools/ConsoleMode.SignInProbe/ConsoleMode.SignInProbe.csproj -c Release --nologo
dotnet tools/ConsoleMode.SignInProbe/bin/Release/net8.0-windows/ConsoleMode.SignInProbe.dll --inspect
python "$HOME/.codex/skills/consolemode-audit/scripts/check_options.py" --root .
git -c core.autocrlf=false diff --check
git status --short --branch
```

Skille consolemode-dev, consolemode-build i consolemode-audit zostały przeczytane. Nie ma potrzeby tworzyć następnego skilla do tej pracy.

## Pozostałe zadania

1. Uzupełnić checklistę fizycznych ekranów, dwóch kont, Xbox, dwóch padów, Steam i gier. Odczyt DualSense USB/Bluetooth oraz kursor Bluetooth przeszły próby opisane poniżej. Nie oznaczać reszty jako wykonanej na podstawie kompilacji.
2. Przygotować odtwarzalne środowisko oraz podpisane wdrożenie lab modułu AT. Potwierdzić hasło i istniejący PIN na natywnym ekranie Windows.
3. Jeżeli badanie logowania napotka ograniczenia, przedstawić wyniki użytkownikowi przed zmianą zatwierdzonego zakresu.
4. Nadal aktualizować HANDOFF.md po każdym ukończonym etapie. Nową publikację, numer wydania i instalację traktować zgodnie z osobnym zleceniem.

## Dodatkowa weryfikacja na zlecenie „Teraz wszystko przetestuj”

### Etap QA 1 — zakończony, testy i strefy martwe

- Wyjściowy commit `0b18cac` przeszedł 2075 testów Release. Dwanaście prób `Test-OptionalWindowsSettings.ps1` przeszło z atrapami zapisu systemowego. Audyt opcji nie zgłosił problemów, siedem katalogów ma po 675 kluczy.
- Odtworzono błąd wyboru źródła myszy. Niewielki ruch lewej gałki po skosie był już akceptowany przez kursor, lecz nie wybierał pada. Dryf prawej gałki pomiędzy 0,18 a 0,3 mógł niepotrzebnie wybierać źródło.
- Dopasowano wybór do radialnej strefy kursora oraz niezależnych osi przewijania. Cztery przypadki regresji obejmują lewą przekątną i dryf prawej gałki w osi X, Y i po skosie. Sprawdzono czerwony wynik przed poprawką.
- Po poprawce pełny zestaw Release ma 2079 zdanych testów, zero niepowodzeń i pominięć.
- Logi oraz TRX bieżącej weryfikacji są w `C:/Users/z/AppData/Local/Temp/ConsoleMode-Verify-846345ad`. Izolowana kopia Git znajduje się w podkatalogu `repo`. Nie nadpisano opublikowanych plików w głównym `dist`.
- Po podłączeniu przez użytkownika wykryto DualSense USB, raport 0x01 i deskryptor 64 bajty. Pierwszy odczyt dał 11231 poprawnych raportów bez błędu dekodowania. Nie było w nim naciśnięć ani wychyleń. Włączono dłuższy pomiar i poproszono o próbę przycisków oraz gałek.
- Diagnostyka pada jest tymczasowym programem w katalogu weryfikacji i tylko odczytuje HID. Nie wysyła wejścia. Nie uruchomiono eksperymentu `--lab --run`.

Pozostają rzeczywista próba interfejsu w izolowanej kompilacji, ponowna kompilacja i kontrola paczek po poprawce. Testy USB w toku nie potwierdzają Xbox, Bluetooth, Steam/GOG ani logowania.

### Etap QA 2 — zakończony, interfejs i odczyt fizycznego pada

- Izolowana kompilacja rzeczywistego WinUI przeszła 156 sprawdzeń. We wszystkich siedmiu językach wyszukiwarka jest nad kategoriami, osiem kategorii ma poprawny fokus i zgodność z panelem, a wyszukiwanie obejmuje nowe ustawienia gry bez indeksowania argumentów.
- Zweryfikowano dwukierunkowe powiązanie folderu roboczego po utracie fokusu, polecenie przełącznika kursora oraz zapis i ponowny odczyt syntetycznej recepty z dysku.
- Pierwsza próba automatu odczytywała TextBox przed utratą fokusu. Poprawiono automat zgodnie z domyślną semantyką powiązania. Nie stwierdzono z tego powodu błędu produktu.
- Użytkownik wykonał ruchy obiema gałkami i próby ✕, ○, □, △, L1 oraz R1. DualSense USB dał 29980 poprawnych raportów 0x01, deskryptor 64 bajty, bez błędów dekodowania. Bluetooth dał 75035 poprawnych raportów 0x31, deskryptor 78 bajtów, bez błędów dekodowania. Wszystkie cztery osie osiągnęły 0 i 255, wskazane przyciski zostały odczytane. Są też próbki neutralne. Nie zapisywano identyfikatorów urządzeń.
- Logi fizycznego odczytu są w `controller-usb-actions.log` i `controller-bluetooth-actions.log` w katalogu weryfikacji. Wynik dotyczy konkretnego DualSense użytkownika, nie wszystkich padów.
- Odtworzono dodatkowy błąd `SessionSignals.Dispose`. Nieudane podpięcie do okna pozostawiało timer awaryjny po Dispose. Timer jest teraz zwalniany niezależnie od wyniku podpięcia. Test potwierdzał błąd przed poprawką i przeszedł po niej.
- Dodano test natywnego okna ukrytego. Syntetyczne komunikaty WTS kierowane wyłącznie do tego okna są ograniczane do bieżącej sesji i przestają działać po Dispose. Nie blokowano faktycznego konta ani nie przełączano użytkownika.
- Po obu poprawkach pełne zestawy Release i Debug mają po 2081 zdanych testów, zero niepowodzeń i pominięć. Logi i TRX mają nazwy `release-final` i `debug-final`.

Trwa końcowa próba rzeczywistego kursora w osobnym oknie oraz przebudowa paczek z poprawionym sprzątaniem timera. Pierwsze trzy paczki testowe z commitu `daaeed6` przeszły kontrolę integralności ZIP i porównanie 466 plików instalatora z paczką przenośną. Docelowe sumy trzeba ustalić po ponownej kompilacji.

### Etap QA 3 — zakończony, rzeczywisty kursor i końcowe paczki

- Końcowy kod produktu jest w commitach `daaeed6` i `c289d56`. Pierwszy dopasowuje strefy martwe, drugi sprząta timer i dodaje natywne regresje WTS. Nie zmieniano wersji publicznej.
- Powtórzono 156 sprawdzeń WinUI oraz zapis i ponowny odczyt recepty na aktualnym kodzie. Tymczasowa aplikacja testowa pomija normalny start, protokół, mutex, tray i odzyskiwanie sesji. Używa wyłącznie profilu pod katalogiem Temp. Ostrzeżenia CS0649 w jej kompilacji dotyczą pól normalnego startu, pominiętego przez ten automat. Kompilacja niezmodyfikowanej aplikacji ma zero ostrzeżeń i błędów.
- Fizyczny test produkcyjnego `ControllerMouse` przez Bluetooth zakończył się trzema kliknięciami, 853 zdarzeniami ruchu i 271 zdarzeniami przewijania. Windows nie odrzucił żadnego wejścia. Produkcyjny czytnik Sony miał jedno poprawnie dekodowane źródło.
- Użytkownik potwierdził ruch wstecz od górnego brzegu oraz widoczne przewijanie prawą gałką. Pierwsze okno testowe samo blokowało powrót spoza swojego obszaru i nie wizualizowało przewijania. Poprawiono wyłącznie automat testowy, dodając ograniczenie kursora do okna na czas próby i widoczną przewijaną listę. Nie przypisywać tej usterki okna testowego kodowi produktu.
- Po zakończeniu okno testowe i jego proces zostały zamknięte. Natywny odczyt potwierdził przywrócenie granic kursora do całego pulpitu. Nie odnotowano nieobsłużonych wyjątków w izolowanej aplikacji.
- Zbudowano lokalne paczki x64 `1.7.4-test.1` z commitu `c289d56`. Zweryfikowano manifesty obu układów WinUI, architekturę AMD64, wersję plików, integralność ZIP i identyczność wszystkich 466 plików ZIP z publikacją oraz instalatorem. Instalator dodaje tylko znacznik instalacji.
- Sprawdzono siedem języków instalatora, instalację bez żądania uprawnień administratora oraz domyślnie odznaczone zadania opcjonalne. Instalatora nie uruchamiano. To kontrola zawartości paczki, nie próba instalacji ani aktualizacji istniejącej kopii.
- Wszystkie siedem osadzonych katalogów ma po 675 kluczy i jest identycznych ze źródłami. Osadzony `rtss-cli.exe` ma oczekiwany SHA-256. Audyt opcji zgłosił zero problemów. Sprawdzono 230 odsyłaczy względnych w 31 dokumentach bez brakujących plików. Żaden z siedmiu README nie zawiera wzmianki o RDR2.
- Ponownie opublikowano do lokalnego katalogu wariant prototypu logowania z manifestem `uiAccess=true`, `asInvoker`. Ma status `NotSigned`. Nie uruchomiono go w trybie wysyłania wejścia i nie włączano go na pulpicie logowania.

Kompaktowe dowody są w `artifacts/verification-session-controller`, w tym `ui-final.log`, `release-final.log`, `debug-final.log`, `build-final.log`, `package-verification-final.json`, `resources.log`, `docs-links.json` oraz logi prób USB i Bluetooth. Pełne TRX i pomocnicze automaty są w `C:/Users/z/AppData/Local/Temp/ConsoleMode-Verify-846345ad`. Paczki testowe są w podkatalogu `repo/dist` tego katalogu. Plik JSON zawiera pełne sumy SHA-256 wszystkich trzech paczek. Nie nadpisano głównego `dist` ani zainstalowanej aplikacji i nie publikowano na GitHubie.

### Zakres nadal niezweryfikowany sprzętowo

1. Rzeczywiste blokowanie, wylogowanie i przełączanie dwóch kont, zimny start, hasło i istniejący PIN na natywnym ekranie Windows. Prototyp wymaga izolowanego środowiska, podpisu i rejestracji AT. Nie ma gotowej VM ani podpisanego modułu do takiej próby.
2. Pad Xbox przewodowo i bezprzewodowo, adapter Xbox oraz jednoczesne dwa pady i rozłączanie w trakcie przeciągania. Dostępny fizyczny pad był DualSense.
3. Rzeczywista gra i nakładka Steam Input, Galaxy, Cyberpunk i Wiedźmin, w tym mody, synchronizacja chmury i wybór renderera. W rejestrze GOG tego komputera nie wykryto dwóch wskazanych gier. Nie wnioskować z tego o wszystkich możliwych instalacjach.
4. Fizyczne przełączanie topologii ekranów, HDR, VRR, dźwięku, wybudzanie PC padem, TV oraz ustawienia RTSS. Testy logiki i atrapy nie zastępują tych prób.
5. Faktyczna instalacja, aktualizacja oraz testy x86 i ARM64. W tej weryfikacji zbudowano i sprawdzono paczki x64.

## Przegląd po prośbie „Teraz przeanalizuj czy wszystko działa”

### Potwierdzone luki w całym zamówionym zachowaniu

1. Logowanie przed pulpitem hasłem lub istniejącym PIN-em nie jest gotową funkcją. `ConsoleMode.SignInProbe` jest osobnym eksperymentem, nie składnikiem uruchamianym przez aplikację ani instalator. Kompilacja i działanie pada na Default nie potwierdzają Winlogon.
2. `StartLauncher` włącza automatyczną mysz wyłącznie w trybie `customApp`. Sesja `bigPicture` nie korzysta automatycznie z recept GOG uruchamianych wewnątrz Steama. Ręczna mysz w menu pozostaje dostępna. Siedem poradników wyjaśnia teraz ten zakres. ROADMAP zawiera osobne otwarte zadanie integracji.
3. Odczyt metadanych z zainstalowanego EXE potwierdził `1.7.4+3fb7f60914eb9b24b1d409d5584813d07057ae06`. Zainstalowana kopia nie zawiera lokalnych zmian tej gałęzi.

### Odtworzone i lokalnie poprawione błędy

Zmiany kodu zapisano jako `d543532` dla migracji i folderu pomocnika oraz `af8d646` dla wspólnej recepty uruchomienia.

| Problem | Poprawka i dowód |
| --- | --- |
| Migracja portable pomijała HDR, VRR, tryb skupienia, próbę obrazu, znacznik ukrytego kursora i klucz parowania Android TV. Po awarii brakowało danych odzyskiwania. | Uzupełniono listę sześciu plików. Sześć przypadków regresji nie przechodziło przed poprawką i przechodzi po niej. Oryginały pozostają zachowane. Usunięty po odzyskaniu plik nie wraca przy następnym starcie. |
| `ToolsDir` był wyznaczany przed awaryjną zmianą `DataDir`, przez co RTSS nadal próbował używać starego, niedostępnego miejsca. | Ścieżka narzędzi jest ustalana po wyborze ostatecznego profilu. Izolowana aplikacja z wymuszoną odmową ochrony profilu i zablokowanym starym katalogiem odtworzyła brak pomocnika. Po poprawce pomocnik działa w nowym folderze. |
| Względny folder roboczy był normalizowany tylko przy wykonaniu polecenia, a nie przy rozpoznawaniu GOG i celu kursora. | Silnik, obserwator i uruchomienie współdzielą jedną zweryfikowaną `LaunchRecipe`. Przypadek folderu `.` odtworzył trzy niezgodności przed poprawką. Po niej folder, proces GOG i REDlauncher są zgodne. |

- Dodatkowy test Windows potwierdza, że kopiowany syntetyczny plik parowania nie odziedziczył szerokiego dostępu ze źródła i zachował prywatne uprawnienia folderu docelowego. Nie odczytywano rzeczywistych kluczy parowania.
- Znacznik `profile-migrated` nadal zapobiega ponownemu odtwarzaniu starych dzienników. Nie usuwać go automatycznie. Dla profilu wcześniej przeniesionego wadliwą, nieopublikowaną kompilacją należy indywidualnie sprawdzić zachowane oryginały, zamiast odtwarzać całą migrację i wskrzeszać zakończoną sesję. Zainstalowana publiczna wersja użytkownika nie korzystała z tego nowego migratora.
- Końcowe zestawy Release i Debug mają po 2088 zaliczonych testów. Audyt opcji ma zero problemów, nadal siedem katalogów po 675 kluczy. Kompilacja niezmodyfikowanej aplikacji WinUI x64 ma zero błędów i ostrzeżeń.
- Izolowany test integracyjny wykonał sześć sprawdzeń, wszystkie poprawne po zmianach. Faktyczne uruchomienie procesu zastąpiono atrapą. Nie uruchomiono gry ani Galaxy. Nie oznaczać z tego powodu integracji Steam/GOG jako odebranej.
- Dowody przeglądu są w `artifacts/review-session-controller/integration-before.log`, `integration-after.log` oraz `artifacts/review-release.log`, `review-debug.log`, `review-build.log`, `review-audit.log`, `review-migration-before.log` i `review-migration-after.log`. Automaty pomocnicze są w poprzednim katalogu Temp weryfikacji.
- Paczki `1.7.4-test.1` z etapu QA 3 nadal odpowiadają `c289d56`. Nie zawierają poprawek tego późniejszego przeglądu. Przed kolejnym wydaniem trzeba przebudować paczki z aktualnego kodu. Nie instalowano i nie publikowano nowych plików.

## Korekta dostępu do konta testowego

Po zgłoszeniu nieprawidłowego hasła ponownie ustawiono uzgodnione hasło wyłącznie dla CMPlayer w VM ConsoleMode-SignIn-c04ed440 przez PowerShell Direct. Konto jest włączone, nazwa wyświetlana Console Mode Lab Player. Konta CMAdmin ani kont hosta nie zmieniano. Plik player.credential.xml nadal jest nieaktualny. Nie oznacza to zaliczenia próby logowania padem.

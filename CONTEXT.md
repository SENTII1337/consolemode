# Console Mode — kontekst projektu

Stan na 25.12.2026 po wydaniu 1.7.5. Ten dokument służy do przejęcia pracy przez Claude, Codex lub Gemini. Zawiera decyzje i wyniki wcześniejszych etapów. Bieżące zlecenie podaje użytkownik. Rozmawiaj po polsku, krótko wyjaśniaj wyniki, ograniczenia i następny krok.

## Gdzie jesteśmy

- Projekt to [SENTII1337/consolemode](https://github.com/SENTII1337/consolemode), fork aplikacji Windows w C#, .NET 8 i WinUI 3 z CommunityToolkit.Mvvm. Przełącza komputer z biurka na telewizor, uruchamia wybrany launcher i przywraca układ ekranów, dźwięk oraz inne ustawienia po sesji.
- Obsługuje Windows 10 i 11, Steam Big Picture, Playnite, eksperymentalny tryb Xbox i własną aplikację. Dostępne są m.in. wybudzanie TV, sterowanie Samsung Tizen i Android TV / Google TV, ustawienia HDMI, HDR, VRR, dźwięku oraz limitów FPS przez RTSS. Dostępność trybów obrazu zależy od sprzętu i sterownika.
- [Stabilne 1.7.5](https://github.com/SENTII1337/consolemode/releases/tag/v1.7.5) jest już opublikowane. Tag `v1.7.5` i gałąź `main` przy wydaniu wskazywały `f58e3c5cec67b13de4d3d56c6efd5b49c7bac24f`. [PR #5](https://github.com/SENTII1337/consolemode/pull/5) zawiera zmiany #2, #3 i #4. Robocze #3 oraz #4 miały inne gałęzie bazowe i po wydaniu pozostawały otwarte. Sprawdź aktualne Git i GitHub przed kolejnymi pracami.
- **Nowa wersja w Rust i GPUI** (2.0.0-alpha.1) powstaje w `crates/` na gałęzi `claude/project-thread-lbsavn`, [PR #6](https://github.com/SENTII1337/consolemode/pull/6). Wszystkie ekrany są napisane, a prawdziwy program przeszedł całą sesję pod Wine, także z udawanym padem i trzema udawanymi ekranami. Nie próbowano go na prawdziwym Windows, z padem ani TV, więc PR czeka na próbę użytkownika. 25.12.2026 zakończono optymalizację według osobnego opisu użytkownika: wyniki są w `OPTIMIZATION_REPORT.md`, budowanie i odzyskiwanie w `crates/README.md`. Testy i pomiary tej wersji są dozwolone, wypychać wolno tylko gałąź PR #6. Wersja C# w `src/` pozostaje wersją wydawaną.
- Niewydane zmiany C# od 22.12.2026 są od 24.12.2026 w commicie `7215999` (gałąź `przeniesienie-rust`): naprawa sesji przerwanej blokadą Windows lub UAC, szybszy start instalatora i ZIP (ReadyToRun) oraz rzadszy odczyt pustych gniazd pada. Od 23.12.2026 jest tam także nowy wygląd całej aplikacji (motyw Kino) i przebudowa obu menu. Wyniki i ograniczenia opisują najnowsze wpisy w `HANDOFF.md`.
- 23.12.2026 odinstalowano z komputera użytkownika wersję 1.7.4 (ustawienia zostały). Do testów użytkownika jest instalator `dist/1.7.6-beta.2` z motywem Kino, zbudowany z niezacommitowanych zmian. `dist/1.7.6-beta.1` nie ma ostatnich poprawek. `dist/1.7.6-beta.0` ma jeszcze poprzedni wygląd. Oficjalne pliki 1.7.5 umieszczono lokalnie w `dist`. Raport jest w `dist/1.7.5/verification.json`. Instalator i przenośny EXE nie mają podpisu Authenticode. ZIP aktualizuje się ręcznie.
- W starszym układzie pulpitu folder nadrzędny jest archiwalną kopią. Właściwe repozytorium jest w nim pod `artifacts/fork-prep/consolemode`. W czystym klonie pracuj bezpośrednio w katalogu Git. Pliki w `artifacts` i `dist` są lokalne i mogą być nieobecne w klonie.

## Decyzje użytkownika

1. Zachowaj trzy karty **Start, Sesja, System**. Karta Biblioteka i widok gier zostały usunięte. Gry otwiera wybrany launcher. Dawne ustawienia strony startowej prowadzą na Start. Zachowaj istniejące profile, historię i starsze dane użytkownika. A / ✕ na launcherze na Starcie od razu uruchamia sesję. Menu w grze to boczny panel z kartami **Szybkie, Okna, Narzędzia** pod L1 / R1, a ControlFS i JoyChromium są w Narzędziach.
2. **System → Przy wchodzeniu w tryb konsoli** zawiera Profile gier i Historię gry. Wyszukiwanie ustawień jest nad kategoriami. Po zamknięciu dialogu zaznaczenie wraca do ustawienia, które go otworzyło.
3. **PS / Guide** przy włączonych gestach działa następująco. Jedno naciśnięcie na pulpicie wywołuje Steam Big Picture, w grze pozostaje przy nakładce Steam. Dwa naciśnięcia pokazują główne okno Console Mode. Przytrzymanie przez 5 sekund otwiera jego nakładkę. Steam obsługuje grę, Console Mode zarządza komputerem i sesją. Unikaj podwójnego sterowania.
4. **Create + △** lub **View/Select + Y** przytrzymane przez sekundę otwiera panel sesji. W nowym profilu domyślnie działa tylko w sesji. Przy pierwszym uruchomieniu po aktualizacji profil bez przypisania dostaje jednorazową propozycję. Szanuj własne kombinacje.
5. Docelowo obsługiwane są pady Xbox i PlayStation przewodowo i bezprzewodowo. Jeden pad prowadzi dany gest. Blokada i zmiana użytkownika wstrzymują sterowanie. Zachowaj izolację procesów, poleceń, danych przenośnych i odzyskiwania sesji.
6. Przy starcie gry z dodatkowym launcherem celem jest bezpośredni start, gdy jest obsługiwany, i awaryjna mysz z pada. Import skrótu zachowuje polecenie, argumenty i folder. Szanuj zapisy w chmurze i mody. Nie zakładaj, że każdą grę można uruchomić z pominięciem launchera. Nie klikaj automatycznie w obce okna.
7. README utrzymuj we wszystkich siedmiu językach, bez wzmianek o RDR2. Ta decyzja dotyczy dokumentacji. Zachowaj mechanizmy odzyskiwania ustawień gier.

## Co rzeczywiście potwierdzono

- Dla 1.7.5 przeszło po 2171 testów .NET w Debug i Release, 12 testów opcji instalatora na atrapach, 109 sprawdzeń WinUI w izolowanej kopii oraz 18 sprawdzeń aktualizatora. Układ i kolejność wyszukiwania sprawdzono w 7 językach i 3 rozmiarach okna. [CI](https://github.com/SENTII1337/consolemode/actions/runs/50885140264), [CodeQL](https://github.com/SENTII1337/consolemode/actions/runs/50885140112) i [publikacja](https://github.com/SENTII1337/consolemode/actions/runs/50885287570) zakończyły się powodzeniem. Wszystkie 466 plików aplikacji w instalatorze i ZIP mają identyczne sumy SHA-256.
- Użytkownik potwierdził odczyt DualSense przez USB i Bluetooth oraz poprawiony ruch kursora od krawędzi, kliknięcia i przewijanie w oknie testowym. Osobne próby gestów PS / Guide po zmianach oraz sprzętu Xbox pozostają otwarte.
- Użytkownik ma **Cyberpunk 2077 ze Steam**. Potwierdził działanie kursora w REDlauncherze i zwykłe sterowanie w grze. Dwa pomiary miały jednak `LauncherFrames=0`. Steam mógł zachować fokus lub dostarczyć mysz przez Steam Input. Źródło sterowania pozostaje nieustalone. Osobny przypadek GOG/Galaxy nie został potwierdzony.
- W izolowanej VM Windows 11 użytkownik potwierdził logowanie hasłem i odblokowanie istniejącym PIN-em przez mostek testowy LAB. Działają dopasowanie klawiatury, gałka, płynny ruch przy trzymaniu krzyżaka, A lub ✕, Menu lub Options i B lub ○. Hasło oraz PIN sprawdza sam Windows. Wynik przez mostek nie potwierdza natywnego połączenia USB lub Bluetooth od włączenia komputera.

## Najważniejsze otwarte tematy

**Próby ręczne są wstrzymane na życzenie użytkownika.** Jeśli użytkownik zleci dalszą pracę programistyczną, wartościowym pierwszym krokiem jest analiza rozpoznawania okna launchera na danych syntetycznych. Porównanie z istniejącymi testami wykonano 21.12.2026. Dopasowanie ścieżki, odczyt profilu Steam i spóźniony odczyt mają testy. Nie ma ich decyzja łącząca profil z oknem na pierwszym planie (`LauncherPointerTarget.Read` oraz `RefreshLauncherPointer` i `CanSend` w `MainViewModel.Pointer.cs`). Propozycja wydzielenia jej do czystej klasy z testami czeka na zgodę użytkownika.

- Steam Big Picture → REDlauncher → gra → powrót. Odróżnij aktywną sesję i profil gry od fokusu okna. Sprawdź utratę fokusu, Alt+Tab, zmianę profilu podczas odczytu i przejęcie sterowania przez Steam Input. Mysz automatyczna może działać tylko w rozpoznanym oknie właściwego launchera i musi ustąpić po zmianie fokusu. Nie rozszerzaj dopasowania na wszystkie procesy o takiej samej nazwie.
- Zweryfikuj oddzielnie skrót GOG/Galaxy dodany do Steam, Cyberpunka 2077 ze Steam (1091500) i Wiedźmina 3 ze Steam (292030). Pomiary na fizycznym komputerze wymagają osobnego wznowienia przez użytkownika.
- Po wznowieniu prób sprzętowych pozostają gesty PS / Guide, dwa pady, dwie sesje Windows, TV przy różnych skalach i przywracanie pulpitu. W osobnej VM pozostają natywne połączenie pada przed zalogowaniem, drugie konto, rozłączenie i odinstalowanie modułu.

## Gdzie szukać w kodzie

| Obszar | Pliki i testy |
| --- | --- |
| Sesja i odzyskiwanie | W `src/ConsoleMode/Services` sprawdź `ConsoleEngine`, `SessionOperations`, `SessionJournal`, `SessionRecovery`. Zachowaj dziennik przy niepełnym przywróceniu. |
| Steam i launchery | `Services/ConsoleEngine.LauncherPointer.cs`, `Native/SteamLauncherPointerReader.cs`, `Services/SteamLauncherProfiles.cs`, `Services/SteamShortcuts.cs`, `Services/LauncherPointerSession.cs`, `Native/LauncherPointerTarget.cs`, `Services/LauncherPointerPolicy.cs`, `ViewModels/MainViewModel.Pointer.cs`. Zacznij od testów SteamLauncherProfiles, SteamShortcuts, LauncherTracking i SessionIsolation. |
| Gesty i mysz | `App.xaml.cs`, `Services/GuideButtonGesture.cs`, `Services/ControllerHoldWatcher.cs`, `Services/ControllerMouse.cs` i `Services/ControllerPointerOwner.cs`. Testy GuideButtonGesture i ControllerMouse. |
| Ustawienia | `Views/ConsoleHomeView.xaml`, `ViewModels/MainViewModel.GameProfiles.cs`, `ViewModels/MainViewModel.History.cs`, `Views/ConsoleSearchDialog.cs`. Testy ConsoleNavigation, ConsoleSearch, PlayHistory i GameProfiles. |
| Wygląd i menu w grze | Motyw Kino: kolory i style w `App.xaml`, krajobrazy launcherów w `Assets/Home` (`LaunchArt.Scene`). `SessionMenuView.xaml`, `ViewModels/MainViewModel.QuickMenu.cs`, `Services/SessionMenuTour.cs`, `Services/QuickMenuOptions.cs`. Testy SessionMenuTour i sonda `consolemode-winui`. |
| Sprzęt i wydajność | `Services/Tv`, `Services/HdrSession.cs`, `Services/VrrSession.cs`, `Services/RtssLimitSession.cs` oraz `docs/PERFORMANCE.md`. Przyspieszono odczyty kontrolera i powtarzane wyszukiwanie skrótów Steam. |
| Logowanie | Osobny projekt `tools/ConsoleMode.ControllerAccess`, jego README oraz `src/ConsoleMode/Services/ControllerAccessPolicy.cs`. Testy ControllerAccess. Aplikacja i jej instalator nie instalują tego modułu. |

Skrócone ścieżki aplikacji zaczynają się w `src/ConsoleMode`. Testy są w `tests/ConsoleMode.Tests`. Lokalną diagnostykę zawiera `artifacts/resume/launcher-probe`. Samo odczytanie kodu nie wymaga uruchomienia próby.

## Praca z kilkoma asystentami

Lokalna gałąź `docs/claude-project-context` zawiera instrukcję `CLAUDE.md` oraz ten skrót. Codex, Gemini i Claude Code mogą pracować na tych samych ustaleniach. Paczka do uzupełnienia klonu to `ConsoleMode-Claude-Code.zip`. W czacie sam plik `ConsoleMode-Kontekst.txt` przekazuje stan prac. Nie daje dostępu do plików ani terminala.

W Claude Code otwórz właściwy katalog Git. W `.claude/skills` jest 10 skilli o nazwach zaczynających się od `consolemode-`. Do zmian używaj `dev`, do przeglądu ustawień `audit`, do prób interfejsu `winui`. Pozostałe to `perf`, `tv`, `rtss`, `build`, `release`, `cleanup` i `handoff`. Pełna lista poleceń jest w `CLAUDE.md`. Po zmianie etapu można poprosić o `/consolemode-handoff` i zastąpić poprzedni plik w wiedzy projektu. W zwykłym czacie przygotuj użytkownikowi wpis do dziennika, jeśli nie możesz go zapisać lokalnie.

## Zasady kontynuacji

- **Logowanie tylko w osobnej VM.** Bez instalacji modułu i certyfikatu na głównym PC. Nie zmieniaj zabezpieczeń ani kont hosta. Nie zbieraj haseł, PIN-ów, kluczy, tokenów i prywatnych danych diagnostycznych. Oddziel transport LAB od produkcji.
- Dotychczasowe zlecenie wydania 1.7.5 jest zakończone. Publikacja następnej wersji, instalacja na PC i wznowienie prób ręcznych to oddzielne decyzje użytkownika. Nie wysyłaj plików lub historii rozmów innym usługom bez jego zlecenia.
- Sprawdź stan Git i zachowaj cudze zmiany. Gdy pracuje kilka narzędzi, podziel zadania na rozłączne zakresy. Do równoległych edycji użyj osobnych drzew roboczych. Nie usuwaj całego `artifacts`, `dist` ani `ConsoleMode_Data`.
- Czystą logikę dołącz do projektu testowego i uruchom `dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj -c Release` przed każdym pushem. WinUI kompiluj na Windows. Gdy kompilację wykonuje tylko CI, zaznacz to w PR. Próby sprzętowe opisuj w `docs/TESTING.md` po portugalsku.
- Tłumacz teksty interfejsu do katalogów en-US, pt-BR, pl-PL, de-DE, es-ES, fr-FR i ru-RU. Zachowaj znaczniki formatowania. Logi AppLog są po portugalsku, a komunikaty commitów i tytuły PR po angielsku w formacie Conventional Commits. Prowadź oba główne dzienniki zmian i odpowiednie tłumaczenia dokumentacji.
- Po każdym ukończonym etapie dopisz na początku `HANDOFF.md` zmiany, wyniki, ograniczenia i dalsze kroki. Przy zmianie stanu projektu odśwież ten skrót oraz jego eksport. Do kontekstu czatu przenoś tylko sprawdzoną treść. Historia notatek i zrzuty środowiska mogą zawierać dane lokalne.

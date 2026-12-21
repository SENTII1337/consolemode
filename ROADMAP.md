# Console Mode — plan prac nad forkiem Samsung

## 21.12.2026 — stabilne 1.7.5

- [x] Przygotować [wydanie 1.7.5](https://github.com/SENTII1337/consolemode/releases/tag/v1.7.5) ze zmianami sesji, obsługi padów, wydajności i nawigacji z PR #2–#4. Zachować dane wcześniejszych profili.
- [x] Sprawdzić wybór wersji stabilnej zamiast bety z tą samą wersją liczbową oraz instalator, przenośny EXE i ZIP. Pozostałe próby sprzętowe opisuje [lista testów](docs/TESTING.md).

## 21.12.2026 — nawigacja i ustawienia gier

Zmiany z [PR #4](https://github.com/SENTII1337/consolemode/pull/4) do gałęzi refaktoryzacji.

- [x] Pozostawić Start, Sesję i System. Wycofać kartę Biblioteka, kafelki gier i wybór strony początkowej. Zachować zapisane dane i uruchamianie gier przez launchery.
- [x] Udostępnić historię oraz edycję i usuwanie profili w System → Przy wchodzeniu w tryb konsoli. Uwzględnić oba ustawienia w wyszukiwaniu.
- [x] Poprawić zastępowanie zaznaczenia i cofanie tekstu w klawiaturze ekranowej wyszukiwarki. Sprawdzić tłumaczenia i zachowanie w izolowanej kopii WinUI.
- [ ] Przy następnych próbach ręcznych sprawdzić fokus pada po zamknięciu okien oraz układ na TV przy różnych skalach. Lista w [docs/TESTING.md](docs/TESTING.md).

## Refaktoryzacja po 1.7.5-beta.1

- [x] Usunąć alokacje z wyboru pada i próbkowania logowania oraz powtarzane parsowanie niezmienionego VDF. Pomiary wybranych funkcji, regresje i ograniczenia są w [PERFORMANCE.md](docs/PERFORMANCE.md).
- [ ] Odebrać zmiany na sprzęcie przy kolejnym zleceniu prób ręcznych. Dotychczasowe próby zakończono na życzenie użytkownika.

## 21.12.2026 — pre-release 1.7.5-beta.1

- [x] Opublikować nowe poprawki jako pre-release: [wydanie](https://github.com/SENTII1337/consolemode/releases/tag/v1.7.5-beta.1), instalator x64, portable EXE/ZIP i SHA256SUMS.
- [x] Zweryfikować cztery pobrane załączniki, wersję, commit, zasoby i wybór kanału beta przez aktualizator. Stan końcowy i otwarte próby są w HANDOFF.md.

## Sesje Windows i uruchamianie gier padem

- [x] Dodać uzgodniony podział PS / Guide: raz Steam (jego nakładka w grze), dwa razy główne okno Console Mode, przytrzymanie 5 s nakładka Console Mode. Nie wznawiać zakończonych prób ręcznych bez nowego zlecenia.

- [x] Uzgodnić plan etapów logowania, sesji oraz współpracy ze Steam i GOG.
- [x] Dodać izolację procesów i poleceń sesji oraz wybór jednego pada sterującego kursorem.
- [x] Dodać import skrótów gier i identyfikację procesów GOG bez zmiany polecenia startu.
- [x] Przeprowadzić odbiór automatyczny i przegląd etapów sesji oraz launcherów. Po dodatkowych poprawkach migracji i folderów roboczych przeszło po 2088 testów Debug i Release oraz kompilacja WinUI Release x64 bez ostrzeżeń.
- [x] Sprawdzić odczyt DualSense przez USB i Bluetooth oraz rzeczywisty kursor, kliknięcia i przewijanie przez Bluetooth.
- [x] Zintegrować politykę automatycznego kursora GOG/REDlauncher ze Steam Big Picture: skróty GOG/Galaxy aktywnego konta oraz zainstalowane wersje Steam Cyberpunka 2077 i Wiedźmina 3, w tym wspólna instalacja REDlaunchera użytkownika.
- [ ] Odebrać rzeczywisty cykl Steam Big Picture → REDlauncher → gra i powrót oraz osobny cykl GOG/Galaxy.
- [ ] Przeprowadzić rzeczywiste próby dwóch kont Windows, padów Xbox, dwóch padów naraz oraz gier.
- [x] Sprawdzić podpisany moduł dostępności na pulpicie logowania w VM: użytkownik potwierdził hasło, blokadę/odblokowanie PIN-em, dopasowanie klawiatury i płynny krzyżak. Mostek LAB nie potwierdza natywnego USB/Bluetooth przed logowaniem.
- [ ] Zweryfikować natywne transporty pada przed logowaniem w osobnym środowisku testowym oraz drugie konto, rozłączanie i usunięcie modułu. Instalacja hosta pozostaje poza zgodą użytkownika.
- Szczegółowy stan prac i wyniki są w [HANDOFF.md](HANDOFF.md).

## Po wydaniu 1.7.4

- [x] Przenieść wyszukiwanie nad kategorie ustawień i zachować powrót do wybranej kategorii.

## 20.12.2026 — wydanie 1.7.4

- [x] Uwzględnić poprawki z audytu ustawień i dodać testy regresji dla menu i aktualizatora.
- [x] Sprawdzać dostępność trybów obrazu i wyjść audio bez budowania list. Zachować kontrolę tożsamości sprzętu przy wyborze.
- [x] Przenieść sprawdzanie RTSS poza wątek interfejsu. Odświeżać podpowiedzi i opis baterii po zmianie pada lub języka.
- [x] W czterech parach pomiarów po 40 otwarć mediana przygotowania ukrytego menu zmalała z 49,62 do 30,44 ms. [Opis metody i wyniki](docs/PERFORMANCE.md).
- [x] Ujednolicić siedem wersji README i poradników. Uwzględnić ZIP w opisie wydania, załącznikach oraz sumach SHA-256.
- [ ] Przeprowadzić [próby na sprzęcie](docs/TESTING.md#regressão-dos-ajustes-da-versão-174), w tym pełny cykl wybudzenia telewizora, gry i powrotu do pulpitu.

## 20.12.2026 — lokalny audyt ustawień po 1.7.3

Gałąź `fix/audit-options-1.7.3` powstała z `1c2e974`. Zmiany dotyczą
lokalnego kodu. Numer wydania pozostał bez zmian.

- [x] Sprawdzanie aktualizacji używa jednego wyniku do opisu i przycisku.
  Wycofanie zgody na bety w wydaniu stabilnym usuwa niepasujący wynik.
- [x] Po odmowie zapisu w Windows przełączniki autostartu i Game Bar
  pokazują poprzedni stan. Krótkie naciśnięcie dotyczy samego PS lub Guide.
  Zmiana języka odświeża wartości przełączników.
- [x] Edycja limitu FPS zapisuje liczbę po potwierdzeniu. Profil gry
  uwzględnia dostępność CLI. Wyłączenie limitu w grze zachowuje wcześniejszy
  limit globalny do odtworzenia.
- [x] Zmiana innej opcji zachowuje wybór niedostępnego Playnite.
  Ręczne usunięcie roli ekranu do grania pozostaje w mocy po odświeżeniu.
- [x] Samsung i Android TV mają osobne adresy wybudzania. Niepełny wynik
  wyszukiwania uzupełniamy zapisanymi danymi tylko po rozpoznaniu urządzenia.
  Ustawienia rozróżniają ręczny wybór HDMI i wynik wykrywania.
- [x] Natywne menu otwiera edytor skrótów i opcje interfejsu. Kontrolki
  zmiany ról ekranów i testowania TV są nieaktywne podczas sesji.

Weryfikacja obejmuje 2018 testów .NET 8 w konfiguracjach Debug i Release
(1938 przed zmianami), kompilację Windows x64 i 61 prób na tymczasowej
kopii WinUI z danymi syntetycznymi. W próbach zastąpiono zapis do rejestru,
odpowiedzi serwera i decyzje w edytorze FPS. Sprawdzono m.in. 30 powiązań
przełączników w siedmiu językach oraz ponowne wczytywanie konfiguracji.

- [ ] Próby na sprzęcie i z rzeczywistymi usługami Windows pozostają
  w [liście testów ręcznych](docs/TESTING.md#regressão-dos-ajustes-da-versão-174).

## 18.12.2026 — sesja na TV, menu pada i wybudzanie PC

Gałąź `fix/tv-session-dualsense-and-wake` powstała z `9ac2e40`. Wersja kodu
pozostaje 1.7.3. Testy wykonano na lokalnej kompilacji przed wydaniem.

- [x] Na karcie Start obok „Graj teraz” pozostał przycisk „…”. Kontrola
  wybranego ekranu przy starcie i osobny test TV pozostają dostępne.
- [x] Po potwierdzeniu trybu Windows i przed otwarciem launchera aplikacja
  przygotowuje istniejący XML RDR2. Kopia rozróżnia wartości pierwotne
  i zapisane przez aplikację. Odzyskiwanie czeka na zamknięcie gry i działa
  po restarcie także wtedy, gdy dziennik ekranów został już rozliczony.
- [x] Nowy profil ma skrót Create + △ lub View/Select + Y tylko w sesji.
  Starszy profil bez skrótu otrzymuje jednorazową propozycję. Skrót otwiera
  mały panel, a powrót sprawdza poprzednie okno i tożsamość procesu.
  Diagnostyka rozdziela stan HID i XInput.
- [x] Odczyt wybudzania rozróżnia błędy, brak dopasowania, brak wpisu
  dla obecnego radia i aktywne uprawnienie. Zmiana wymaga wyboru urządzenia
  i ponownego potwierdzenia stanu w Windows.
- [x] Windows x64, .NET 8. Po 1938 zaliczonych testów w Debug i Release
  wobec 1865 przed zmianami. Kompilacja WinUI Release x64 zakończyła się
  bez błędów ze 180 ostrzeżeniami MVVMTK0045. Ukryte okna testowe przeszły
  28 sprawdzeń układu i nawigacji przy symulowanych wymiarach i skalach.
- [x] Zweryfikowano 466 plików lokalnego pakietu ZIP x64. Odczyt na Windows
  dopasował 19 z 19 wpisów WMI, wskazał jedno powiązane radio Bluetooth
  i brak jego wpisu do konfiguracji wybudzania.
- [ ] Próby sprzętowe z checklisty w [docs/TESTING.md](docs/TESTING.md).
  Pozostają do sprawdzenia fizyczny pad przez USB i Bluetooth, Steam Input,
  zachowanie gry na TV w obu trybach pełnego ekranu, powrót monitorów,
  odczyt po UAC oraz rzeczywiste wybudzenie komputera.

## 16.12.2026 — audyt i plan sesji sterowanych padem

> Zapis historyczny. Od 21.12.2026 widok gier i import skrótów z Biblioteki są wycofane. Aktualny zakres opisano na początku tego pliku.

Punkt odniesienia to czysty lokalny fork SENTII1337/consolemode, commit
`84a2f3f`, gałąź robocza `feat/controller-library-and-safe-sessions`.
Kod ma wersję 1.7.3, a 1.7.2 to publiczne wydanie opisane w README. WinUI 3
i .NET 8 obsługują Windows 10 i 11 (minimum projektu 17763). Na Windows x64
przed zmianami przeszło 1667 testów. Kompilacja Release na SDK 9.0.321
zakończyła się bez błędów ze 167 ostrzeżeniami. Wersja zainstalowana i jej
ustawienia pozostają oddzielone od prób.

Już działają kolejka operacji i współdzielone odtwarzanie, atomowy dziennik
sprzed wybudzania HDMI, osobne kopie HDR, VRR, RTSS, RDR2 i powiadomień,
rozpoznawanie monitorów po zmianie numeracji oraz ponawianie z zasobnika.
Są też parowanie Tizen z DPAPI i odzyskiwanie po zmianie IP, Android TV,
menu sesji z regulacją obrazu i audio, przełączaniem okien i baterią, powrót
do gry, profile Steam i obserwowanych programów, kontrola konfliktów
skrótów, oszczędzanie zasobów, raport do schowka oraz siedem języków.
Poniższy plan dotyczy braków. Każdy etap obejmuje testy niezależnej logiki,
kompilację Windows i przegląd zmian.

| Etap | Miejsca zmian | Kryterium odbioru |
| --- | --- | --- |
| P0. Przerwanie i odzyskiwanie | SessionOperations, ConsoleEngine, MainViewModel, TvControlService, MainWindow | Stop przerywa start i potwierdzanie, nie uruchamia kolejnej aplikacji i współdzieli jeden powrót. Pozostaje dostępna ścieżka ratunkowa także po wznowieniu lub utracie ekranu. Nieudana próba nie kasuje kopii. |
| P0. Własność zmian i diagnostyka | AudioService, SessionJournal, AppLog, DiagnosticsReport | Zachować rozpoznawalne ręczne zmiany, nie nadpisywać brakujących danych. Etapy i błędy są widoczne w ograniczonym lokalnym dzienniku i raporcie po usunięciu sekretów. |
| P1. Biblioteka | SteamMetadata, LaunchService, ConsoleHomeView, MainViewModel, AppConfig | Skan na żądanie, bez duplikatów po przeniesieniu i z obsługą odinstalowania. Kafelki działają też bez grafiki. Wyszukiwanie, ulubione, sortowanie i uruchamianie zachowują oba dotychczasowe sposoby startu. |
| P1. Menu w grze | SessionMenuWindow, MainViewModel.SessionMenu, GameResumeService | Szybki dostęp do obsługiwanych ustawień i działających okien. Weryfikacja celu, powrót padem i Esc bez usypiania gry. |
| P1. TV | TvControlConfig, Services/Tv, MainViewModel.Tv | Ograniczone próby i czas oczekiwania, ręczne HDMI przypisane do TV. Brak podmiany urządzenia po DHCP. Czuwanie tylko za zgodą i przy potwierdzonym wsparciu. |
| P1. Profile | GameProfiles, ConsoleEngine.GameProfiles, MonitorService, menu sesji | Dziedziczenie i reset, bezpieczne argumenty, potwierdzanie z wycofaniem i rozróżnianie częstotliwości w granicach danych sterownika. Zachowanie zgodności RDR2. |
| P2. Sterowanie, historia i pomiary | ControllerInput, MainViewModel, docs/PERFORMANCE.md | Wiarygodność odczytów, usuwalna historia lokalna za zgodą. Pomiar powtarzalnego obciążenia i kosztów biblioteki bez skanowania w zasobniku. |
| Weryfikacja | Resources, README, docs/GUIDE, docs/TESTING.md, oba changelogi, build/Publish-ConsoleMode.ps1 | Siedem zgodnych katalogów i poradników, komplet testów i lokalne paczki. Osobna lista prób sprzętowych 1080p/240 Hz ↔ Q77D 4K/120 Hz, HDR, audio, wznowienie i pady. Bez publikowania i zmiany wersji. |

### Wynik wdrożenia i prób lokalnych

Wykonałem etapy P0–P2 na tej gałęzi. Kod aplikacji i paczek x64 pochodzi
z `1cc7f37`. Po nim zmieniła się dokumentacja. Wersja pozostała 1.7.3.
Nowe funkcje korzystają z obecnej konfiguracji, silnika i menu. Użytkownik
osobno włącza historię, plan zasilania oraz eksperymentalne czuwanie Samsunga.
Playnite obsługuje uruchamianie gry z identyfikatora w skrócie `.url`.
Potwierdzony czas gry wymaga wiarygodnego stanu Steam lub obserwowanego
procesu. W razie braku odczytu aplikacja zgłasza nieznany stan.

- Windows x64, SDK 8.0.428. Każdy z trzech przebiegów testów, x64 Debug,
  x64 Release i x86 Release, zakończył się wynikiem 1865/1865. Kompilacje
  WinUI Release x64, x86 i ARM64 mają po 0 ostrzeżeń i błędów. ARM64
  sprawdzono wyłącznie przez kompilację. Wszystkie 12 testów obsługi
  opcjonalnych ustawień instalatora użyło symulowanych zapisów.
- Porównałem pliki ZIP i wyodrębnione pliki Inno Setup z opublikowanym lokalnie
  katalogiem aplikacji. Sprawdziłem zawartość pojedynczego EXE, zasoby siedmiu
  języków i sumę narzędzia RTSS. Start każdej z trzech odmian w trybie drugiej
  instancji `--tray` zwrócił 0. Nie instalowałem kompilacji ani nie zamykałem
  pracującej aplikacji. Nie utworzyłem wydania.
- W ukrytych kopiach sprawdziłem układ dla 7 języków i 8 kombinacji wymiarów
  oraz skali. Na dwóch monitorach 1080p wykonałem wyłącznie walidację trybów.
  Dla obu Windows zaakceptował aktualne odświeżanie oraz osobno 59,94 i 60 Hz.
  [Pomiary i ich ograniczenia](docs/PERFORMANCE.md) obejmują uruchamianie,
  zasoby w tle, odczyt pada, ponowne otwieranie okien oraz okładki.
- [Lista prób ręcznych](docs/TESTING.md) pozostaje otwarta. Najważniejsze
  scenariusze to Q77D z obsługiwanym trybem 4K/120 Hz, HDR, audio HDMI,
  odłączenie i wznowienie, pełna obsługa padem, powrót do gry, uprawnienia
  i aktualizacja istniejącej instalacji. [Polski poradnik](docs/GUIDE.pl-PL.md)
  opisuje obsługę i odzyskiwanie pulpitu.

## Poprzednie etapy

Stan na 12.12.2026. Punktem wyjścia jest lokalny commit `635d0a1` z gałęzi
`feat/samsung-tizen-v1.7.1`. Zmiany powstają na `fix/session-recovery-and-efficiency`.
Kod forka jest nowszy niż część wpisów w `docs/PRD.md`. Przed kolejną zmianą
sprawdź też implementację, testy i sekcję Unreleased obu dzienników zmian.

## Architektura i stan wyjściowy

- `App` obsługuje pojedynczą instancję, zasobnik, skróty i polecenia lokalne.
  `MainViewModel` koordynuje operacje WinUI i zadania w tle. `ConsoleEngine`
  zapisuje stan, przygotowuje ekran i launcher, obserwuje sesję oraz przywraca pulpit.
- `MonitorService`, `AudioService` i katalog `Native` obsługują Windows.
  `session.json` wiąże kopie układu ekranów i audio z ikonami oraz kursorem.
  RTSS, wyciszenie i synchronizacja obrazu RDR2 mają dodatkowe pliki odzyskiwania.
- Działają już wykrywanie, parowanie i wybudzanie Samsung Tizen, wybór HDMI
  z EDID, tryby obrazu, menu z obsługą padów, siedem języków w tym polski,
  profile Steam i nakładka RTSS. Gry ze Steam są wykrywane również po uruchomieniu
  z innego launchera. Tryb Xbox wymaga ręcznego zakończenia sesji.
- Bazowe testy logiki na Windows x64, .NET SDK 8.0.428, przeszły w liczbie 944.
  Sprzęt i rzeczywista płynność gier wymagają odrębnych pomiarów.

## Priorytety

1. **Stabilność i odzyskiwanie**
   - [x] Cofnąć zmianę ekranów także wtedy, gdy okno potwierdzenia nie może się otworzyć.
     Nie wykonywać spóźnionych operacji po upływie limitu kolejkowania.
   - [x] Chronić zapis ustawień i kopii. Sprawdzić niepełne dane, stare formaty
     i ponowne próby po błędach zapisu lub odtwarzania.
   - [x] Przywracać HDR i VRR po awarii z uwzględnieniem tożsamości ekranu
     oraz pozostałych ustawień DirectX. Nie zmieniać obcego monitora.
   - [x] Ograniczyć czas oczekiwania na programy pomocnicze. Zachować kopię RTSS
     po przerwanym nakładaniu limitu lub nieudanej próbie przywrócenia.
   - [x] Sprawdzić powtórne żądania zatrzymania, ostatni cykl obserwacji gry
     i komunikaty po częściowym odzyskaniu pulpitu.
   - [x] Zachować żądania wysłane podczas uruchamiania. Chronić zewnętrzne
     zmiany pliku ustawień i umożliwić ponowny odczyt z poziomu menu.
   - [x] Zachować tożsamość znikającego TV i jego tryb obrazu. Rozdzielić
     zapamiętane listy trybów różnych monitorów po zmianie numeracji Windows.
   - [x] Ograniczyć przywracanie do ekranów objętych kopią. Sprawdzić stan
     przed odczekaniem i ponowić odczyt, jeśli sterownik wciąż stosuje zmiany.
   - [x] Po błędzie odczytu ustawień wstrzymać automatyczny start przed
     wybudzeniem TV. Wstrzymać edycje na czas odświeżania i przełączenia.
   - [x] Ponownie sprawdzić położenie ekranu przy otwieraniu aplikacji
     i menu sesji. Pozostawić dostęp do przywracania po odłączeniu TV.
2. **Bezpieczeństwo**
   - [x] Ograniczyć rozmiar i czas odczytu polecenia lokalnego API, wyłączyć
     odpytywanie konfiguracji i przetestować osobny kanał Windows.
   - [x] Sprawdzić rozmiary, adresy i sumy kontrolne pakietów przed
     instalacją. Odizolować pliki tymczasowe i ograniczyć czas oczekiwania.
   - [x] Rozdzielić tożsamość Samsung od nazwy wyświetlanej i adresu IP.
     Chronić migrację parowania i nie usuwać kluczy innych urządzeń.
   - [x] Sprawdzić zależności bezpośrednie i przechodnie obu projektów
     poleceniem `dotnet list <projekt> package --vulnerable --include-transitive`.
3. **Wydajność**
   - [x] Sprawdzać gotowość TV i zapisywać układ bez wyliczania wszystkich
     rozdzielczości. Pominąć przełączenie przy zgodnym trybie ekranu głównego.
   - [x] Ograniczyć częstotliwość pracy RTSS i wyeliminować alokacje przy
     sprawdzaniu właściciela wpisu. Wynik mikrotestu w `docs/PERFORMANCE.md`.
   - [x] Zwalniać obiekty procesów po każdym odczycie. Porównanie sprawdzania
     dwóch nazw przy trafieniu pierwszej zapisano w `docs/PERFORMANCE.md`.
   - [x] Ograniczyć wyliczanie procesów Playnite i urządzeń audio w trakcie sesji.
   - [x] Sprawdzić obciążenie ukrytego menu, odpytywanie kontrolerów i nakładkę.
     Zachować czasy reakcji skrótów i zabezpieczenia obrazu.
   - [x] Wczytywać ustawienia raz przy uruchomieniu, odczytywać opisy i ikony
     na potrzeby widocznego okna oraz ograniczyć rozmiar buforów skalowania.
   - [x] Dodać opcjonalne **Oszczędzanie zasobów**. Zwolnić grafiki
     nieaktywnego okna i ograniczyć odczyty sprzętowe oraz baterii w grze.
   - [ ] Porównać obciążenie całego procesu, czasy klatek i czas powrotu do menu
     na tej samej scenie z trybem włączonym i wyłączonym.
4. **Funkcje i interfejs**
   - [x] Przetestować ponowne wykrywanie TV i potwierdzanie stanu zasilania
     na symulowanych odpowiedziach urządzeń Samsung.
   - [x] Zweryfikować logikę doboru trybów 4K 120 Hz i zachowanie po zmianie numeracji.
   - [ ] Wykonać próby na zestawie 4K 120 Hz z HDR, VRR i rzeczywistym przełączaniem HDMI.
   - [x] Sprawdzić zapis i zmianę profili Steam przy zmianie gry, odłączeniu
     ekranu lub wyjścia audio i niejednoznacznym odczycie identyfikatora.
   - [x] Odrzucać nieaktualne pozycje menu i kart okien. Ograniczyć ponowne
     odczyty, poprawić obsługę wyciszenia i sprawdzać docelowe urządzenie.
   - [x] Ograniczyć odczyty metadanych Steam oraz śledzenie procesów własnych
     aplikacji. Udostępnić profile wskazanych procesów, w tym gier uruchomionych
     z Epic Games Launcher, bez osobnej usługi i skanowania biblioteki Epic.
   - [ ] Sprawdzić na rzeczywistych grach zwrot do menu, priorytet Steam,
     różne instalacje tego samego pliku i odtwarzanie ustawień po restarcie.
   - [x] Ograniczyć nawigację padem do aktywnego panelu i chronić okna pod nim.
   - [x] Przeliczać odstępy zakładek po zmianie skali i pozostawić miejsce
     na jednoczesne wyświetlenie ostrzeżenia i powiadomienia o aktualizacji.
   - [x] Uzupełnić polski poradnik i udostępnić menu sesji z zasobnika oraz
     przez odnośnik po zamknięciu aplikacji. Sprawdzić odnośniki lokalne.
   - [ ] Sprawdzić polskie teksty i skalowanie menu na TV.

## Weryfikacja i kontynuacja

Pierwszy etap obejmuje potwierdzenie obrazu, atomowe kopie, odzyskiwanie
HDR, VRR i RTSS, synchronizację żądań oraz weryfikację tożsamości i trybów
ekranów. Po tych zmianach na Windows x64 przeszło 1077 testów. Kompilacja
Release WinUI zakończyła się bez błędów i ostrzeżeń. Nie sprawdzono fizycznej
zmiany układu ani pracy kontrolerów. Po dwóch automatycznych próbach
pozostaje ręczne odzyskiwanie z zasobnika lub świadome zachowanie
poprzednich plików w folderze `recovery-…` w katalogu danych.

Drugi etap obejmuje lokalne API, aktualizacje, ponowne połączenie z Samsungiem,
identyfikację okien Steam i Playnite oraz dźwięk. Po tym etapie przeszło
1206 testów i kompilacja Release x64 bez ostrzeżeń. Pięć niezależnych odczytów
Core Audio na Windows dało spójną listę sześciu wyjść i ten sam domyślny sprzęt.
Weryfikacja obejmowała odczyt trzech ról. Przełączanie, odłączenie HDMI,
wybudzanie TV i odtwarzanie po awarii nadal wymagają prób sprzętowych.

Trzeci etap obejmuje dzienniki i diagnostykę, liczniki nakładki, obsługę
kontrolerów oraz menu w tle. Przeszło 1317 testów i kompilacja Release x64
bez ostrzeżeń. Mediana alokacji zarządzanych w pojedynczym odczycie sprzętu
po rozgrzaniu na tym komputerze spadła z 831 560 do 296 bajtów. W symulacji
pięciu minut menu potrzebowało 10 odświeżeń czasu zamiast 300. Metodykę
i ograniczenia opisuje `docs/PERFORMANCE.md`. Pomiary całego procesu, FPS
w grze, odczytów baterii i reakcji kontrolera pozostają do wykonania.

Czwarty etap obejmuje nawigację po panelach, kopię pulpitu sprzed wybudzenia
TV, ponowne rozpoznawanie urządzeń i potwierdzanie faktycznego trybu obrazu.
Przeszło 1360 testów i kompilacja Release x64 bez ostrzeżeń. Oddzielny program
sprawdził przez `CDS_TEST` bieżące tryby dwóch monitorów 1080p, 240 i 75 Hz.
Nie zmieniał ustawień. W testach symulowanych sterownik zwracający 119 Hz
po wybraniu 120 Hz jest akceptowany, a 60 Hz powoduje wycofanie zmian.

Piąty etap obejmuje głośność, wybór sprzętu w menu, kontrolę właściciela okna
i zapis profilu w trakcie gry. Przeszło 1389 testów i kompilacja Release x64
bez ostrzeżeń. Jeden pomiar alokacji podczas wcześniejszego pełnego przebiegu
dał wynik odstający. Po izolacji pomiarów i rozszerzeniu scenariusza przeszły
cztery pełne przebiegi Debug oraz jeden Release z 1374 testami każdy.
Na Windows odczytano bieżącą głośność i wyciszenie. Zmiany głośności, ekranu,
HDR, kart rzeczywistych okien i profili podczas gry wymagają testów ręcznych.

Szósty etap obejmuje metadane Steam, ograniczenie liczby odczytów procesów
i profile aplikacji z wpisanym polem **Obserwowany proces**. Przeszły 1423
testy Release i kompilacja Windows x64 bez ostrzeżeń. Test Windows śledził
uruchomienie i zakończenie własnego procesu pomocniczego. W symulacji
10 tys. sprawdzeń działającego procesu wymagało jednego wyszukania po nazwie.
Do profilu trafia skrót ścieżki pliku gry. Wspólny plik oznacza wspólny profil.
Automatycznie wykryte procesy potomne i niejednoznaczne instancje nie dostają
profilu. Nie uruchamiano gier ani zewnętrznych launcherów.

Siódmy etap obejmuje skalowanie interfejsu i kafelków, wczytywanie konfiguracji
i wykrywanie aplikacji. Przeszło 1460 testów Debug i kompilacja Windows x64
Release bez ostrzeżeń. Porównanie 1000 obrazów z poprzednim filtrem dało
identyczne piksele. Szczegóły pomiaru alokacji są w `docs/PERFORMANCE.md`.
Sprawdzono też 12 przypadków skryptu `build/Test-OptionalWindowsSettings.ps1`
z podstawionymi funkcjami systemowymi. Nie zmieniano ustawień zabezpieczeń.
Sprawdzić na sprzęcie zachowanie po przeniesieniu na TV i odłączeniu dysku
z programami, wygląd opisów po zmianie języka oraz działanie czytnika ekranu.

Ósmy etap obejmuje polski poradnik, sterowanie przy starcie, ochronę ustawień
i listy ekranów. Przeszło 1500 testów Debug, kompilacja Windows x64 Release
bez ostrzeżeń i weryfikacja 193 lokalnych odnośników w 14 plikach. Test
zdarzeń Windows korzystał z osobnej przestrzeni nazw. Plik ustawień ma limit
8 MiB. Zewnętrzną zmianę wczytuje się przez **System → Ekran do grania →
Odśwież ustawienia i urządzenia**. Zachowano wszystkie 117 i 69 trybów dwóch
podłączonych monitorów w odczycie porównawczym. Na sprzęcie sprawdzić osobno
wybudzanie TV, który znika z listy urządzeń Windows, oraz odbiór poleceń
w trakcie faktycznego uruchamiania WinUI.

Dziewiąty etap obejmuje przywracanie tylko właściwych ekranów, oczekiwanie
na rzeczywistą gotowość TV i opcjonalne **System → Dodatkowe opcje →
Oszczędzanie zasobów** (`98fc425`, `cc7feab`, `7089ac6`). Opcja jest
domyślnie wyłączona. W symulacji minuty liczba odczytów podzespołów zmalała
z 60 do 20. Nie zmieniono częstotliwości aktualizacji FPS przez RTSS ani
obsługi skrótów. Po tym etapie przeszły 1524 testy.

Dziesiąty etap obejmuje start po uszkodzeniu konfiguracji, wstrzymanie
edycji, ponowne ustalenie położenia TV i dostęp do menu po odłączeniu
ekranu (`da48cfd`, `9c89a7a`, `aba8785`, `f2c19b6`). Na Windows x64
przeszło po 1547 testów Debug i Release, bez pominiętych przypadków.
Kompilacje WinUI Release dla x64, x86 i ARM64 zakończyły się bez błędów
i ostrzeżeń. Nie uruchamiano aplikacji na tych architekturach. W pięciu
odczytach dwóch aktywnych ekranów pozycje i wymiary CCD oraz GDI były zgodne.
Nie przenoszono okien użytkownika. Przy braku odpowiedzi w ciągu 750 ms
menu otwiera się bez edycji rozdzielczości i HDR. Na sprzęcie sprawdzić
powrót sterowania po ponownym podłączeniu TV i otwarciu menu.

Sprawdzono 196 lokalnych odnośników w 14 plikach README i GUIDE.
W ponownym przebiegu przeszło 12 testów PowerShell z symulowanym zapisem
ustawień. W dniu 12.12.2026 polecenie NuGet nie zgłosiło znanych podatności
w pakietach obu projektów. Powtórzyć sprawdzenie po zmianie zależności.

Uruchom `dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj`.
Na Windows zbuduj też aplikację poleceniem z `.github/workflows/ci.yml`.
Zapisuj tu wyniki i otwarte ograniczenia. Checklistę sprzętową rozszerzaj
w `docs/TESTING.md`. Wpisy z oznaczeniem „PR pending” wymagają numerów
dopiero po otwarciu odpowiednich PR. Nie publikuj wydania w ramach tych prac.

## 13.12.2026 — opcjonalna instalacja RTSS

- [x] Gałąź feat/rtss-setup. System → Dodatkowe opcje pokazuje wykrytą wersję i stan RTSS. Obsłużono ścieżkę ręczną, weryfikację podpisu, WinGet i stronę Guru3D.
- [x] 1560 testów w Release. Próba lokalna wykryła podpisany RTSS 7.3.5.28314 i odrzuciła nieprawidłowy plik. Zbudowano lokalny instalator x64 1.7.2-samsung.10.
- [ ] Próby na czystym Windows bez RTSS, przejście przez UAC, nawigacja padem i pomiar w grze według docs/TESTING.md.

## 13.12.2026 — aktualizacje forka

- Lista wydań, strona wydania i instalatory Console Mode pochodzą z `SENTII1337/consolemode`. Klient listy wydań odrzuca przekierowania. Pobieranie plików nadal obsługuje CDN GitHuba.
- Testy forka 1561/1561, kompilacja Release win-x64 bez ostrzeżeń. Publiczne API zwróciło HTTP 200 i wydanie `v1.7.2-samsung.7`. Lokalna wersja `1.7.2-samsung.10` jest nowsza.
- Przy kolejnym wydaniu sprawdzić aktualizację z .10 do nowszej wersji na osobnej instalacji testowej.

## 13.12.2026 — wydanie 1.7.2-samsung.11

- Zaktualizowano odnośniki do pakietów x64 w siedmiu README i opis zmian od .7 w obu dziennikach.
- 1561 testów zakończonych powodzeniem. Zbudowano instalator i wersję portable z osobnymi manifestami WinUI. Obie paczki zgłaszają wersję 1.7.2-samsung.11.
- Do sprawdzenia na sprzęcie pozostaje pełna instalacja aktualizacji z .10 i powrót z sesji po odłączeniu TV.

## 13.12.2026 — numeração 1.7.2

- Por solicitação do proprietário, os próximos lançamentos passam a usar somente números. A versão 1.7.2 substitui a designação 1.7.2-samsung.11.
- A compatibilidade com instalações anteriores permanece no atualizador. O histórico Git e as versões já publicadas são preservados.
- Os dois workflows de envio ao WinGet passam a executar apenas no repositório original, pois ainda usam o identificador lippdev.ConsoleMode.
- Verificação local concluída com 1561 testes aprovados. O módulo real de versões reconhece 1.7.2 como superior a 1.7.2-samsung.7, .10 e .11. Os manifests WinUI das duas publicações x64 foram verificados.

## 14.12.2026 — stabilność sesji i praca w tle

Baza `7850f7f` (1.7.2), gałąź `improve/session-reliability-and-idle`. Priorytety na ten etap obejmują zapis i odzyskiwanie danych, zachowanie po utracie ekranu, pracę w zasobniku oraz reakcję na polecenia w trakcie sesji. Na starcie przeszło 1561 testów.

- [x] Odroczone przywracanie obrazu RDR2 zapisuje żądanie raz. Po zakończeniu gry ponownie sprawdza kopię. Timer nie kumuluje wywołań i rzadziej ponawia próbę po błędzie pliku. Test powtarzanych zapisów nie przeszedł na wcześniejszej wersji. Po zmianie 1563 testy przeszły, kompilacja WinUI x64 Release bez ostrzeżeń. Nie uruchamiano gry.

- [x] Ograniczono odczyty pojedynczych plików stanu do 64 KiB, układu monitorów do 1 MiB, dziennika sesji, listy trybów i plików wideo do 8 MiB. Zerwany lub za duży dziennik nadal można przenieść do archiwum. Przeszło 1567 testów i kompilacja WinUI Release x64.

- [x] Ścieżka urządzenia zabezpiecza ekrany bez klucza sterownika po zmianie numeru Windows. Odrzucane są niejednoznaczne sekcje kopii i nieprawidłowe pozycje. 1580 testów, WinUI x64 Release bez ostrzeżeń. Trzykrotnie sprawdzono odczyt na Windows z dwoma aktywnymi ekranami i trzecim nieaktywnym. Plan nie wskazał żadnych zmian. Istniejąca kopia trzech ekranów została odczytana. Nie zmieniano obrazu.

- [x] Nowe sesje przechowują układ i kontekst ekranów razem z dziennikiem. Odtwarzanie starszych sesji nadal czyta pierwotne pliki. 1582 testy i kompilacja x64 Release zakończone powodzeniem. Przejście od zasymulowanej awarii do planu odzyskiwania sprawdzono przy zastąpionym pliku układu i zmienionych numerach monitorów.

- [x] Odroczyć budowanie ekranu głównego i tła WinUI przy starcie w tle. Zachować intro i pierwsze otwarcie z zasobnika oraz z pada. Porównanie pomiarów w `docs/PERFORMANCE.md`.

- [x] Sprawdzać SHA-256 pomocnika RTSS podczas budowania paczek i tuż przed uruchomieniem. Naprawiać uszkodzony plik i ikonę atomowo z zachowaniem kopii zapasowej. Testy obejmują blokadę zapisu, zmianę po wykryciu i przerwany zapis.

- [x] Uruchamiać licznik FPS równolegle ze startem launchera, przerywać oczekiwanie po zmianie stylu lub wyjściu z sesji i zachować kolejność zapisu kopii oraz ustawiania limitu RTSS.

- [x] Odświeżać pozycję TV przy powrocie z launchera i otwieraniu menu z zasobnika. Przy utracie TV udostępnić powrót do pulpitu na ekranie głównym. Wycofywać spóźnione żądania po zmianie menu i przywracaniu.

- [x] Odfiltrować typowe głośniki padów przy automatycznym wyborze dźwięku TV, używać bieżącego identyfikatora wyjścia i pobierać głośność bez odczytu całej listy. W teście 500 odczytów liczba uchwytów procesu po każdej setce wynosiła 524.

- [x] Równolegle wykrywać ekrany oraz urządzenia audio i aplikacje po zakończeniu odzyskiwania. W 15 parach prób mediana inicjalizacji po utworzeniu okna spadła z 274 do 223 ms.

- [x] Poprawić bibliotekę funkcji GetModuleHandleW i obsługę błędu tworzenia czarnych okien. Weryfikować granice po zmianie trybu, porzucać opóźnione operacje startowe, zachować sprzątanie. Test rejestracji klasy Win32 najpierw odtworzył brak eksportu, a po poprawce przeszedł bez wyświetlania okien.

- [x] Poprawić style i ikony okien w wydaniu x86. Test Windows na ukrytym oknie odtworzył błąd GetWindowLongPtrW, po poprawce 1619 testów przeszło w procesach x86 oraz x64.

- [x] Wstrzymanie odczytów myszy z pada przy otwartym menu. Wątek czeka bez timera, odrzuca spóźnioną próbkę i zeruje gest po wznowieniu. 1624 testy x64, 5 powtórzeń zestawu 5 testów myszy i WinUI Release x64. Fizyczny pad pozostaje do sprawdzenia.

- [x] DualSense i DualShock 4 publikują wyłącznie zmienione stany przycisków i osi. Przy 10 000 jednakowych próbek po pierwszej inicjalizacji nie odnotowano dodatkowych zapisów przycisków ani osi i alokacji w samym porównaniu. 1631 testów x64 i kompilacja WinUI Release x64. Do sprawdzenia na padzie przez USB i Bluetooth.

- [x] Instalacja RTSS przez WinGet oddaje sterowanie ustawieniami po pięciu minutach. Ponowne sprawdzenie czeka na zakończenie pierwotnej próby, także przy spóźnionym błędzie. 1634 testy x64 oraz kompilacja WinUI Release. Symulowano proces instalacji bez uruchamiania WinGet. Weryfikacja ręczna w docs/TESTING.md.

### Weryfikacja lokalnej wersji 1.7.3

- [x] Kompilacja WinUI Release dla x64, x86 i ARM64 bez ostrzeżeń. Wszystkie 1645 testów przeszło w każdym z czterech przebiegów Debug i Release na x64 i x86. Na ARM64 wykonano tylko kompilację.
- [x] Poprawiono wybór aktualizacji na podstawie oznaczenia na GitHubie i w numerze wersji. Osiem przypadków nie przechodziło na starym algorytmie. Wszystkie 11 testów wyboru aktualizacji przechodzi, w tym przejście starszych instalacji na numerację liczbową i dobór instalatora forka.
- [x] Audyt NuGet aplikacji i testów z zależnościami pośrednimi nie zgłosił znanych podatności. Przeszło też 12 testów instalatora z symulowanymi operacjami systemowymi.
- [x] Oddzielne kopie testowe WinUI na x86 i x64 wykryły podpisany RTSS 7.3.5.28314 przy starcie i po ponownym sprawdzeniu. Zweryfikowano obsługę przycisków, intro bez dźwięku oraz odroczone tworzenie widoku. Zachowano działającą instalację i jej ustawienia.
- [x] Porównanie 11 par uruchomień x64 z 1.7.2. Mediana czasu do zakończenia inicjalizacji w tle spadła z 854 do 603 ms, a pamięć prywatna ze 120,52 do 96,05 MiB. Pierwsze otwarcie widoku zajmuje dodatkowo 231 ms. Pełne wyniki i ograniczenia podano w `docs/PERFORMANCE.md`.
- [ ] Na stanowisku testowym przejść listę `docs/TESTING.md`, w tym fizyczne przełączanie TV, odtwarzanie obrazu i audio, HDR/VRR, pady i rzeczywistą grę. Nie ma jeszcze pomiaru wpływu na FPS.
- [ ] Przed ewentualną publikacją uzupełnić numer PR i sekcje 1.7.3 w obu dziennikach zmian. Publiczne linki nadal wskazują ostatnie wydanie 1.7.2.

## 15.12.2026 — testy obciążeniowe i nakładka

- [x] Na x86 i x64 wykonano po 315 zmian języka, rozmiaru widoku i odświeżeń RTSS. Odnotowano stałą liczbę obiektów GDI. Pomiar alokacji podczas odczytu pada przeniesiono do grupy wyłączającej równoległość po jednym niepowodzeniu w zestawie testów. Nadal wymagane jest dokładnie zero bajtów. Sześć kolejnych prób po 127 testów przeszło.
- [x] Odczytano lokalny plik wideo RDR2. W pamięci zmieniono sekcję wideo na 3840 × 2160 przy 120 Hz i odtworzono ją z kopii. Suma kontrolna pliku na dysku nie zmieniła się. Gry ani trybu obrazu nie uruchamiano.

- [x] Blokada RTSS w symulowanym buforze. Mediana pięciu prób zwykłego zapisu spadła z 393,87 do 16,60 ms. Po dwóch kolejnych błędach zapisu liczniki sprzętowe są zwalniane. Przez symulowaną minutę wykonano dwa odczyty sprzętu i osiem prób odzyskania miejsca, sześć w trybie oszczędnym. WinUI x64 Release i 1653 testy przeszły. Test nie mierzył FPS w grze.

- [x] Przy chwilowej blokadzie RTSS przy wyjściu lub zmianie stylu aplikacja ponawia czyszczenie dwukrotnie. Każda próba dotyczy tylko właściwej sesji i stylu. Wszystkie 1659 testów przeszło osobno w Debug i Release na x86 oraz x64. Kompilacje WinUI Release na x64, x86 i ARM64 zakończyły się bez błędów i ostrzeżeń. ARM64 sprawdzono tylko przez kompilację.

- [x] Dodano wariant folderowy `-Target PortableZip` po trzech błędach przy starcie samorozpakowującego EXE w dwóch lokalnych kompilacjach. Windows wskazał `bdhkm64.dll` i kod `0xc0000005` przed rozpakowaniem. Przyczyna wciąż wymaga weryfikacji. Nie zmieniano ochrony systemu. Wstępny ZIP i program z instalatora zakończyły próbę drugiej instancji z kodem 0. Osobna kompilacja ZIP w PowerShell 7.6.9 przeszła bez Inno Setup, potwierdzono sumy 466 plików. Tryb folderowy otwiera stronę wydań forka zamiast podmieniać sam EXE. Wszystkie 1664 testy przeszły na x86 i x64 w Debug i Release. WinUI x86, x64 i ARM64 Release skompilowano bez ostrzeżeń i błędów.
- [ ] Sprawdzić pierwsze uruchomienie na czystym Windows. Porównać EXE, ZIP i instalator przy włączonych zabezpieczeniach. Zachować kopię ustawień przy ręcznej migracji między wersjami folderowymi.

- [x] Przy zablokowanym Windows odczyt CCD zwrócił powodzenie i zero ścieżek. Po odblokowaniu w czterech próbach WinUI x86 i x64 odczytano trzy ekrany oraz RTSS 7.3.5.28314. Ponowienie odbywa się przy aktywacji okna lub próbie startu z pustą listą. Dwa żądania współdzielą odczyt. W 10 próbach WinUI z symulacją ekranów i uruchamiania sprawdzono skrót, równoczesne żądania, ostrzeżenia, konfigurację z kopii i brak zapisanego TV. Usunięto nieaktualny komunikat po ponownym wykryciu ekranu. Nie uruchamiano gier ani nie przełączano wyświetlaczy.
- [x] Sprawdzono 1667 testów w każdej konfiguracji Debug i Release na x64 i x86 oraz kompilacje Release WinUI x64, x86 i ARM64 bez ostrzeżeń i błędów.
- [ ] Powtórzyć na fizycznym stanowisku blokowanie i odblokowanie komputera z aplikacją w zasobniku. W jednej diagnostycznej próbie podczas odblokowania sprawdzenie ukrytego okna nie przeszło. Cztery powtórki po odblokowaniu przeszły. Przed ewentualnym wydaniem uzgodnić obsługę ZIP w procesie podpisywania i publikacji. Skrypt tworzy go lokalnie.
- [x] Powtórne porównanie 1.7.2 i 1.7.3 w 11 parach po rozgrzewce. Mediana ukrytej inicjalizacji x64 wyniosła 1092 i 832 ms, pamięci prywatnej 123,87 i 98,85 MiB. Pierwsze utworzenie widoku Start w wersji 1.7.3 trwało 267 ms (mediana). Po otwarciu widoku zużycie pamięci było zbliżone. Szczegóły w `docs/PERFORMANCE.md`.

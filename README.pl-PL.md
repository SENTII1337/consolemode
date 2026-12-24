# Console Mode — Windows 10 i 11 · Samsung Tizen · Android TV · Google TV

Zamień komputer z Windows w **konsolę do grania na telewizorze**. Console Mode przygotowuje ekran do grania, wyłącza pozostałe ekrany, przełącza dźwięk i uruchamia wybrany launcher. Po zakończeniu sesji przywraca konfigurację pulpitu.

Ten fork projektu [lippdev/consolemode](https://github.com/lippdev/consolemode) dodaje wyszukiwanie telewizorów Samsung Tizen, wybudzanie z potwierdzeniem i automatyczny wybór wejścia HDMI komputera. Zachowuje autorstwo i licencję oryginalnego projektu.

[English](README.md) · [Português (Brasil)](README.pt-BR.md) · [Español](README.es-ES.md) · [Deutsch](README.de-DE.md) · [Français](README.fr-FR.md) · [Русский](README.ru-RU.md) · Polski

![Windows](https://img.shields.io/badge/Windows-10%2F11-blue)
[![Samsung Tizen](https://img.shields.io/badge/Samsung-Tizen-1428A0)](#konfiguracja-samsung-tizen)
![Licencja](https://img.shields.io/github/license/SENTII1337/consolemode)

> Gry uruchamiaj przez wybrany launcher. Zapisane profile i historię gry znajdziesz w **System → Przy wchodzeniu w tryb konsoli**.

## Pobieranie i instalacja

Pobierz [Console Mode 1.7.5](https://github.com/SENTII1337/consolemode/releases/tag/v1.7.5) dla Windows x64. Instalator i przenośny EXE obsługują aktualizację z poziomu aplikacji.

- **[Instalator EXE x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Setup-x64.exe)** — instaluje aplikację dla bieżącego użytkownika Windows. Ustawienia zapisuje w `%LOCALAPPDATA%\ConsoleMode`.
- **[Portable EXE x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.exe)** — pojedynczy plik EXE. Przy pierwszym uruchomieniu wypakowuje dołączone składniki, a ustawienia zapisuje w folderze `ConsoleMode_Data` obok pliku EXE.
- **[Przenośny ZIP x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.zip)** — Rozpakuj całe archiwum i uruchom `ConsoleMode.exe`. Tę wersję aktualizujesz ręcznie.
- **[Sumy kontrolne SHA-256](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/SHA256SUMS.txt)** — do sprawdzenia pobranych plików.

Wszystkie trzy pakiety zawierają wymagane składniki .NET i Windows App SDK. Aktualizator sprawdza [wydania tego forka](https://github.com/SENTII1337/consolemode/releases). Dostępny jest też [kod źródłowy](https://github.com/SENTII1337/consolemode/tree/main).

[Wydania oryginalnego projektu](https://github.com/lippdev/consolemode/releases) oraz polecenie `winget install lippdev.ConsoleMode` instalują aplikację oryginalną, bez zmian tego forka.

Wymagany jest **Windows 10 lub 11**. Jako launcher możesz wybrać [Steam Big Picture](https://store.steampowered.com/), [Playnite](https://playnite.link/), aplikację Xbox albo własny plik `.exe`. [RTSS](https://www.guru3d.com/files-details/rtss-rivatuner-statistics-server-download.html) jest opcjonalny i służy do ograniczania oraz wyświetlania FPS.

W **System → Dodatkowe opcje** możesz wykryć RTSS lub zainstalować go przez WinGet po potwierdzeniu.

## Co nowego w 1.7.5

- **Start, Sesja i System** to trzy główne karty. Wyszukiwarka jest nad kategoriami ustawień. Po usunięciu widoku Biblioteki zapisane profile i historia gry pozostają dostępne.
- **PS / Guide** otwiera Steam po jednym naciśnięciu i główne okno Console Mode po dwóch. Przytrzymaj przycisk przez pięć sekund, aby otworzyć nakładkę Console Mode. W grze pojedyncze naciśnięcie obsługuje Steam.
- **Obsługa pada** wykorzystuje ponownie bufory i dane skrótów Steam. Klawiatura ekranowa uwzględnia pozycję kursora i zaznaczenie tekstu.
- **Konta Windows** mają osobne profile w wersji przenośnej. Po zablokowaniu komputera lub zmianie konta aplikacja wstrzymuje skróty i sterowanie myszą z pada.

[Pełna lista zmian po angielsku](CHANGELOG.en-US.md#175)

## Co nowego w 1.7.4

- **Szybkie ustawienia** otwierają się szybciej. Listy trybów obrazu i wyjść audio powstają po wybraniu opcji. Podpowiedzi reagują na zmianę pada, a opis baterii na zmianę języka.
- **Własny limit FPS** zapisuje się po zatwierdzeniu poprawnej liczby. Opcja **Bez limitu** w profilu gry tymczasowo wyłącza ogranicznik RTSS. Po zamknięciu gry wraca poprzednia wartość.
- **Ustawienia ekranów i TV** zachowują przypisane role. Samsung i Android TV mają osobne adresy wybudzania. Odłączenie dysku z przenośnym Playnite nie zmienia wybranego launchera.
- **Aktualizator** pokazuje wersję dostępną w wybranym kanale. Przełączniki autostartu i Game Bar odzwierciedlają stan zapisany w Windows.

[Pełna lista zmian po angielsku](CHANGELOG.en-US.md#174)

## Co nowego w 1.7.3

- Przytrzymaj **Create + △** lub **View/Select + Y** przez sekundę, aby otworzyć mały panel nad grą. Jeśli dotąd nie przypisano skrótu menu, aplikacja zaproponuje go jeden raz.
- W menu sesji zapisz ustawienia obrazu, dźwięku i limit FPS dla uruchomionej gry. Profile i lokalną historię znajdziesz na karcie **System**.
- Diagnostyka pada rozróżnia natywne raporty DualSense i sygnały XInput. Ustawienia wybudzania wskazują, które urządzenia można skonfigurować w Windows.

## Co nowego w 1.7.2

- **RTSS** — w sekcji **System → Dodatkowe opcje** sprawdzisz, czy RTSS jest zainstalowany, i uruchomisz go. Jeśli go brakuje, możesz zatwierdzić instalację przez WinGet. Gdy pakiet jest niedostępny, aplikacja zaproponuje stronę Guru3D.
- **Tryb niskiego zużycia zasobów** zwalnia nieużywane obrazy ekranu głównego i rzadziej odczytuje dane sprzętu. Częstotliwość pomiaru FPS i obsługi skrótów pada pozostaje bez zmian.
- **Powrót do pulpitu** jest dostępny z menu sesji na pozostałym ekranie po odłączeniu telewizora.

## Pierwsze uruchomienie

1. Uruchom Console Mode. Konfigurator pomoże wybrać telewizor, ekran do grania, rozdzielczość i odświeżanie oraz launcher.
2. Wskaż ekran, na którym chcesz grać, i sposób obsługi pozostałych ekranów. Samo zapisanie konfiguracji nie zmienia jeszcze układu ekranów Windows.
3. Przetestuj połączenie z TV, a następnie wybierz launcher na karcie **Start**, aby rozpocząć sesję.
4. Przy nowej konfiguracji obrazu potwierdź na ekranie do grania, że widzisz obraz. Bez potwierdzenia aplikacja automatycznie przywróci poprzedni układ.

Konfigurator otworzysz ponownie w **System → Aplikacja → Pierwsza konfiguracja**. Język zmienisz w **System → Aplikacja → Język**. Aplikacja i instalator obsługują język polski; polski Windows lub wybór polskiego w instalatorze ustawia go automatycznie.

## Granie padem

- Przyciskami **LB / RB** lub **L1 / R1** przechodzisz między kartami **Start**, **Sesja** i **System**. Grę uruchom w wybranym launcherze. Na karcie **System** naciśnij **X / □** lub **Ctrl+F**, aby wyszukać ustawienie.
- Zapisane profile możesz edytować i usuwać w **System → Przy wchodzeniu w tryb konsoli → Profile gier**. Aby włączyć lub przejrzeć lokalną historię, otwórz **System → Przy wchodzeniu w tryb konsoli → Historia gry**.
- Przyciski **LB / RB**, **L1 / R1** lub **F2** przełączają trzy karty menu sesji: **Szybkie** (głośność, obraz, dźwięk, FPS, profil gry), **Okna** i **Narzędzia**. Na wierszu głośności **◀ ▶** zmieniają ją, a **A / ✕** wycisza. **Wróć do PC** jest na dole każdej karty.
- Podczas przygotowania sesji **B / ○** lub **Esc** anuluje start. Pulpit przywrócisz skrótem **Ctrl+Alt+Shift+R**, jeśli jest dostępny, albo opcją **Przywróć konfigurację** w zasobniku.

[Poradnik obsługi i odzyskiwania](docs/GUIDE.pl-PL.md) opisuje również lokalną historię gry, zmianę planu zasilania oraz eksperymentalne czuwanie Samsunga. Wszystkie trzy funkcje są domyślnie wyłączone.

## Konfiguracja Samsung Tizen

> Samsung i Android TV mają osobne adresy Wake-on-LAN. Jeśli korzystasz z Android TV, pozostaw opcję sterowania Samsungiem odznaczoną w kreatorze, aby zachować dotychczasową konfigurację.

1. Na czas pierwszej konfiguracji **włącz telewizor pilotem**. Połącz komputer z TV przewodem **HDMI**, a oba urządzenia podłącz do tej samej sieci lokalnej.
2. W ustawieniach sieci telewizora włącz **Włączanie za pomocą urządzenia mobilnego (Power On with Mobile)** oraz **IP Remote**. Zwykle znajdują się w ustawieniach zaawansowanych sieci; nazwy i położenie opcji zależą od modelu i oprogramowania TV.
3. W Console Mode wybierz Samsunga jako **ekran do grania**. Przejdź do **System → Telewizor** i wybierz **Samsung Tizen (sieć)**.
4. Wybierz **Znajdź telewizory Samsung**. Aplikacja uzupełni IP i MAC aktywnego połączenia, jeśli uda się je odczytać. Gdy znajdzie kilka telewizorów, wskaż swój. Zachowaj zapisane adresy do późniejszego wybudzania; w razie braku odczytu MAC możesz wpisać go ręcznie.
5. Wybierz **Testuj telewizor** i zaakceptuj pilotem prośbę o dostęp na ekranie TV. Dane parowania są zapisywane lokalnie i szyfrowane dla Twojego użytkownika Windows.

Przy rozpoczynaniu sesji aplikacja wysyła Wake-on-LAN, żąda włączenia TV, czeka na potwierdzenie i wybiera wykryte wejście HDMI komputera. Dopiero potem przygotowuje ekrany Windows i launcher.

**Obraz i dźwięk są przesyłane przez HDMI. Sieć lokalna służy do sterowania telewizorem.** Wykrywanie wejścia korzysta z danych EDID przy bezpośrednim połączeniu z HDMI 1–4. Amplituner, przejściówka lub brak danych ekranu mogą uniemożliwić wykrycie portu.

Jeśli router zmieni adres IP, aplikacja może ponownie odnaleźć zapisany telewizor na podstawie jego tożsamości lub MAC aktywnego połączenia i zachować parowanie. Nie zastępuje go automatycznie innym znalezionym TV.

Do **samego wybudzania** możesz pozostawić MAC i usunąć IP telewizora. Wtedy aplikacja wysyła pakiet Wake-on-LAN, ale nie potwierdza włączenia ani nie wybiera HDMI. W sekcji **System → Telewizor** ustawisz dla danego TV liczbę prób, czas oczekiwania na potwierdzenie i port HDMI. Eksperymentalne czuwanie wymaga potwierdzenia, że aplikacja w tej sesji wybudziła ten sam telewizor, wybrała jego wejście i przywróciła pulpit na innym ekranie.

Obsługa zależy od funkcji sieciowych danego modelu i jego oprogramowania. Protokół sprawdzano z Samsungiem Q77D; nie oznacza to zgodności z każdym telewizorem Tizen. Nieudane przygotowanie TV lub niedostępny ekran do grania zatrzymują rozpoczęcie sesji i powodują przywrócenie wykonanych zmian. Więcej opisuje [poradnik sterowania telewizorem](docs/GUIDE.pl-PL.md#sterowanie-telewizorem).

## Opcjonalny skrót Home i menu na telewizorze

1. Jeśli chcesz otwierać kartę Start na pełnym ekranie za pomocą pada, przypisz skrót Home w **System → Pad**.
2. Ustaw **Działanie przycisku Home → Otwórz menu Console Mode**. Włącz **Krótkie naciśnięcie przycisku PS / Xbox**, jeśli chcesz otwierać menu pojedynczym naciśnięciem zamiast przytrzymania.
3. Ten skrót otwiera ekran Start przed sesją na PC, a w sesji na telewizorze.
4. Na karcie **Start** wybierz **Menu Console Mode**. Aplikacja przygotuje TV i przeniesie na niego swoje menu.
5. Wybierz Steam Big Picture, Playnite, Xbox lub własną aplikację i użyj **Uruchom wybrany launcher**.

Podczas gry domyślnie możesz używać **PS / Xbox Guide** w Steamie. Jeśli przypiszesz ten przycisk do Console Mode, opcja **Guide button focuses Steam** może równocześnie otworzyć Steam. W razie konfliktu wybierz inny skrót w Console Mode.

W sesji uruchomionej przez **Menu Console Mode** zamknięcie Big Picture, Playnite lub obserwowanej aplikacji wraca do menu Console Mode na TV, zachowując sesję. Przy bezpośrednim uruchomieniu Big Picture lub Playnite ich zamknięcie przywraca pulpit PC.

Jeśli skrót Home otwiera menu, zamknięcie okna krzyżykiem **X** pozostawia aplikację w zasobniku. Możesz ponownie otworzyć ją tym skrótem. Opcja **Zakończ** w zasobniku zamyka aplikację całkowicie.

## Skróty pada i przełączanie okien

Na karcie **Start** naciśnij **A / ✕** na launcherze (lub kliknij go), aby uruchomić sesję ze sprawdzeniem wybranego ekranu. Ekrany i ustawienia sesji są na karcie **Sesja**. Test połączenia z telewizorem uruchamiasz osobno w **System → TV**.

W nowym profilu skrót menu działa tylko podczas sesji. Po aktualizacji, jeśli skrót nie był przypisany, aplikacja zaproponuje go jeden raz. Zachowa własne kombinacje i ostrzeże o konflikcie. Aktualne przypisania widać na karcie **Start**. Aby zmienić lub usunąć skrót, wybierz jego kartę albo otwórz **System → Pad**.

**Gesty przycisku PS / Guide.** Jedno naciśnięcie otwiera Steam Big Picture na pulpicie albo nakładkę Steam w grze. Dwa naciśnięcia pokazują główne okno Console Mode. Przytrzymaj przycisk przez pięć sekund, aby otworzyć nakładkę Console Mode. Kombinacje przycisków zachowują swoje działania. Jeśli chcesz zmienić działanie przycisku Home, najpierw wyłącz **Gesty przycisku PS / Guide** w **System → Pad**.

Po aktualizacji wyłącz **Menu sesji poza trybem konsoli**, jeśli chcesz używać skrótu wyłącznie w sesji. Jeśli PS lub Xbox Guide jest przypisany do Home, wybierz **Działanie przycisku Home → Rozpocznij sesję konsoli**, aby przycisk rozpoczynał sesję z pulpitu i pozostawał wolny dla Steama podczas gry.

| Działanie | Obsługa |
| --- | --- |
| Otwieranie Console Mode | Przy włączonych gestach naciśnij PS / Guide dwa razy, aby pokazać główne okno. Po wyłączeniu gestów możesz ustawić skrót Home do otwierania menu lub rozpoczynania sesji. |
| Menu sesji | Domyślnie **Create + △** albo **View/Select + Y** przez sekundę. |
| Widok zadań Windows | Domyślnie **Select + X**, czyli **Create + □** na PlayStation. Wybierz okno krzyżakiem lub drążkiem, zatwierdź **A / ✕**, a **B / ○** zamknij widok. |
| Powrót na PC | Własny skrót, np. **Start + Select**, czyli **Options + Create**, przytrzymany przez sekundę. |

Przytrzymaj **Create + △** na DualSense albo **View/Select + Y** na Xbox przez **1 sekundę**. W panelu wybierz głośność, zatwierdź i zmień wartość w lewo lub w prawo. **○ / B / Esc** cofa o jeden poziom, a na głównym poziomie zamyka panel i oddaje fokus poprzedniemu oknu gry, jeśli nadal istnieje. Ponowne przytrzymanie po zwolnieniu przycisków także zamyka panel. Sesja trwa dalej.

Przy powtarzających się ruchach możesz wyłączyć obsługę Widoku zadań padem PlayStation, jeśli inne narzędzie emuluje pad Xbox.

## Powrót do gry lub na PC

- **Wróć do gry** ukrywa menu i oddaje fokus grze, zachowując sesję na TV. Tak samo działa **B / ○ / Esc** na głównym ekranie karty Start, gdy można wrócić do gry. W otwartym podmenu przycisk Wstecz najpierw zamyka podmenu.
- **Wróć do PC** kończy sesję i przywraca ekrany, dźwięk oraz rozdzielczość pulpitu. Możesz też wybrać **Przywróć konfigurację** z menu ikony w zasobniku.
- W sesji z menu na TV powrót na PC przenosi również okno Console Mode do jego poprzedniego stanu na pulpicie.

Gra lub Steam mogą równocześnie odebrać przyciski. Gdy aplikacja wykryje nakładkę Steam na pierwszym planie, pominie otwarcie panelu. Widoczność w pełnym ekranie wyłącznym, wyłączność wejścia i pauza w grze nie są gwarantowane. W razie problemu wypróbuj tryb bez ramek albo zmień skrót.

## Obraz na TV

Console Mode pozwala wybrać rozdzielczość oraz odświeżanie dla ekranu do grania. Tryb **4K przy 120 Hz** wymaga zgodnej karty graficznej, portów, przewodu i telewizora. Zmiana trybu Windows nie zmienia automatycznie ustawień każdej gry.

## Powiadomienia i opcje instalatora

Opcja **Wycisz powiadomienia podczas grania** jest domyślnie włączona. Na obsługiwanych wersjach Windows tryb wyciszenia zaczyna działać po przygotowaniu i potwierdzeniu ekranu do grania. Po powrocie na PC aplikacja przywraca wcześniejszy stan, również po odzyskaniu przerwanej sesji. Zachowuje inny profil powiadomień wybrany ręcznie podczas gry. Alarmy Windows nadal mogą się pojawiać.

Instalator ma dwie **oddzielne i domyślnie niezaznaczone** opcje:

- Ukrycie pytań zapory o dostęp nowych aplikacji do sieci prywatnych i publicznych. Zapora i jej reguły pozostają aktywne; ukrycie pytań samo w sobie nie przyznaje aplikacjom dostępu do sieci.
- Wyłączenie UAC dla całego Windows. Obniża ochronę systemu i wymaga ręcznego restartu komputera.

Tylko wybrane opcje wymagają zatwierdzenia uprawnień administratora. Instalator nie zapamiętuje tych wyborów na kolejną instalację, a ciche aktualizacje je pomijają. Nie restartuje komputera automatycznie. Odinstalowanie Console Mode pozostawia te ustawienia Windows w wybranym stanie.

## Pozostałe możliwości

- Wyłączanie innych ekranów przez odłączenie w Windows, czarne zasłony lub DDC/CI.
- Rozdzielczość, odświeżanie, HDR, VRR, dźwięk i opcjonalny limit FPS na czas sesji.
- Profile dla gier Steam i wskazanych procesów oraz nakładka FPS przez RTSS. Dla gier z Epic dodaj Epic Games Launcher jako własną aplikację, a w polu **Obserwowany proces** wpisz nazwę pliku gry, np. `Gra.exe`. Uruchom tę pozycję i grę, a następnie zapisz jej ustawienia w menu sesji.
- **System → Dodatkowe opcje → Oszczędzanie zasobów** zwalnia grafiki nieaktywnego ekranu głównego i odświeża dane sprzętowe co 3 s. Licznik FPS, czas klatki i skróty pada działają jak zwykle.
- Obsługa myszy padem, przywracanie kursora i układu ikon pulpitu.
- Własne pliki `.exe` na liście launcherów.
- Eksplorator plików [ControlFS](https://github.com/nextestudios/ControlFS) i przeglądarka [JoyChromium](https://github.com/lippdev/joychromium) dostępne z menu sesji.
- **Wybudzaj PC za pomocą pada** sprawdza urządzenia udostępnione przez Windows po otwarciu ustawień pada. Wybierz jedno urządzenie i potwierdź zgodę administratora. Aplikacja ponownie odczyta jego stan. Uśpij PC i spróbuj wybudzić go padem. Sprawdź `powercfg /lastwake`. Pusty wynik nie rozstrzyga, co wybudziło komputer. Funkcja jest niezależna od Wake-on-LAN telewizora, hibernacji i włączania wyłączonego PC.
- [Przywracanie konfiguracji po przerwaniu sesji lub awarii aplikacji](docs/GUIDE.pl-PL.md#odzyskiwanie-pulpitu).
- Automatyzacja przez `consolemode://start`, `consolemode://stop`, `consolemode://menu` i [lokalne API sterowania](docs/GUIDE.pl-PL.md#sterowanie-lokalne).

## Uruchamianie i praca w tle

Po uruchomieniu w zasobniku Console Mode wczytuje ekran główny dopiero przy pierwszym otwarciu okna. Z menu sesji możesz korzystać bez wczytywania ekranu głównego.

Aplikacja ponownie wykorzystuje bufory odczytu pada. Przy odświeżaniu ekranów odczytuje listę trybów raz na monitor i zapisuje tylko zmienione listy. Grafiki ekranu głównego wczytuje po otwarciu okna. Możliwość wybudzania PC padem sprawdza po wejściu w **System → Pad** oraz po włączeniu tej funkcji. [Opis pomiarów wydajności](docs/PERFORMANCE.md) obejmuje częstotliwość odczytów, alokacje pamięci i tryb oszczędzania zasobów. Po rozgrzaniu buforów wybór pada nie tworzy obiektów przy każdym odczycie. Kolejne wyszukiwania korzystają z przetworzonych danych skrótów Steam, a niedostępny plik gry jest nadal sprawdzany.

Metodę pomiarów, wyniki i ograniczenia opisuje [raport wydajności po angielsku](docs/PERFORMANCE.md). Testy fizycznego TV, pada i przełączania HDMI są zebrane w [checkliście po portugalsku](docs/TESTING.md).

## Kompilacja ze źródeł

Aplikację zbudujesz na Windows. Potrzebujesz .NET 8 SDK, składników wskazanych w [instrukcji kompilacji](docs/GUIDE.pl-PL.md#kompilacja-ze-źródeł) oraz Inno Setup do utworzenia instalatora.

```powershell
.\build\Publish-ConsoleMode.ps1
```

Skrypt przygotowuje instalator, przenośny EXE i archiwum ZIP. Polecenie `.\build\Publish-ConsoleMode.ps1 -Target PortableZip` tworzy sam ZIP bez Inno Setup. Rozpakuj całe archiwum przed uruchomieniem `ConsoleMode.exe`. [Instrukcja kompilacji](docs/GUIDE.pl-PL.md#kompilacja-ze-źródeł) opisuje też aktualizację wersji folderowej.

Testy logiki działają również poza Windows.

```powershell
dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj
```

## Dokumentacja, pomoc i licencja

- [Poradnik po polsku](docs/GUIDE.pl-PL.md) opisuje pierwszą sesję, profile gier, odzyskiwanie pulpitu i sterowanie lokalne.
- [Pełny poradnik po angielsku](docs/GUIDE.md) zawiera także szczegóły sterowania TV przez ADB i przygotowania pakietów.
- [Zgłoszenia błędów tego forka](https://github.com/SENTII1337/consolemode/issues).
- [Historia zmian po angielsku](CHANGELOG.en-US.md) i [po portugalsku](CHANGELOG.md).
- [Instrukcja tłumaczenia aplikacji](docs/TRANSLATING.md).

[GNU Affero General Public License v3.0 only](LICENSE) · [Informacje o składnikach zewnętrznych](THIRD_PARTY_NOTICES.md) · [Zasady podpisywania kodu](docs/CODE_SIGNING.md)

## Pady i logowanie do Windows

W sesji Steam Big Picture Console Mode może włączyć mysz z pada dla obsługiwanych skrótów GOG i REDlaunchera w wersjach Steam Cyberpunka 2077 i Wiedźmina 3. Do sprawdzenia na sprzęcie pozostają gesty PS / Guide i przejmowanie fokusu przez launcher.

Opcjonalny moduł logowania do Windows jest dostępny osobno, poza tymi paczkami. Logowanie hasłem i odblokowanie PIN-em sprawdzono w maszynie wirtualnej. Połączenie z fizycznym padem przed logowaniem nadal wymaga testów. Szczegóły są w [poradniku](docs/GUIDE.pl-PL.md) i [opisie modułu](tools/ConsoleMode.ControllerAccess/README.md).

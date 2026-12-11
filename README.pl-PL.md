# Console Mode — fork z obsługą Samsung Tizen

Zamień komputer z Windows w **konsolę do grania na telewizorze**. Console Mode przygotowuje ekran do grania, wyłącza pozostałe ekrany, przełącza dźwięk i uruchamia wybrany launcher. Po zakończeniu sesji przywraca konfigurację pulpitu.

Ten fork projektu [lippdev/consolemode](https://github.com/lippdev/consolemode) dodaje wyszukiwanie telewizorów Samsung Tizen, wybudzanie z potwierdzeniem i automatyczny wybór wejścia HDMI komputera. Zachowuje autorstwo i licencję oryginalnego projektu.

[English](README.md) · [Português (Brasil)](README.pt-BR.md) · [Español](README.es-ES.md) · [Deutsch](README.de-DE.md) · [Français](README.fr-FR.md) · [Русский](README.ru-RU.md) · Polski

![Windows](https://img.shields.io/badge/Windows-10%2F11-blue)
[![Samsung Tizen](https://img.shields.io/badge/Samsung-Tizen-1428A0)](#konfiguracja-samsung-tizen)
![Licencja](https://img.shields.io/github/license/lippdev/consolemode)

## Pobieranie i instalacja

Wybierz pakiet tego forka z obsługą Samsung Tizen:

- **[Instalator EXE x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.2-samsung.7/ConsoleMode-Setup-x64.exe)** — instaluje aplikację dla bieżącego użytkownika Windows. Ustawienia zapisuje w `%LOCALAPPDATA%\ConsoleMode`.
- **[Portable EXE x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.2-samsung.7/ConsoleMode-Portable-x64.exe)** — pojedynczy plik EXE. Przy pierwszym uruchomieniu wypakowuje dołączone składniki, a ustawienia zapisuje w folderze `ConsoleMode_Data` obok pliku EXE.
- **[Sumy kontrolne SHA-256](https://github.com/SENTII1337/consolemode/releases/download/v1.7.2-samsung.7/SHA256SUMS.txt)** — do sprawdzenia pobranych plików.

Oba pakiety zawierają wymagane składniki .NET i Windows App SDK. Aktualizator sprawdza [wydania tego forka](https://github.com/SENTII1337/consolemode/releases). Dostępny jest też [kod źródłowy](https://github.com/SENTII1337/consolemode/tree/feat/samsung-tizen-v1.7.1).

[Wydania oryginalnego projektu](https://github.com/lippdev/consolemode/releases) oraz polecenie `winget install lippdev.ConsoleMode` instalują aplikację oryginalną, bez zmian tego forka.

Wymagany jest **Windows 10 lub 11**. Jako launcher możesz wybrać [Steam Big Picture](https://store.steampowered.com/), [Playnite](https://playnite.link/), aplikację Xbox albo własny plik `.exe`. [RTSS](https://www.guru3d.com/files-details/rtss-rivatuner-statistics-server-download.html) jest opcjonalny i służy do ograniczania oraz wyświetlania FPS.

## Pierwsze uruchomienie

1. Uruchom Console Mode. Konfigurator pomoże wybrać telewizor, ekran do grania, rozdzielczość i odświeżanie oraz launcher.
2. Wskaż ekran, na którym chcesz grać, i sposób obsługi pozostałych ekranów. Samo zapisanie konfiguracji nie zmienia jeszcze układu ekranów Windows.
3. Przetestuj połączenie z TV, a następnie wybierz **Graj teraz**, aby rozpocząć sesję.
4. Przy nowej konfiguracji obrazu potwierdź na ekranie do grania, że widzisz obraz. Bez potwierdzenia aplikacja automatycznie przywróci poprzedni układ.

Konfigurator otworzysz ponownie w **System → Aplikacja → Pierwsza konfiguracja**. Język zmienisz w **System → Aplikacja → Język**. Aplikacja i instalator obsługują język polski; polski Windows lub wybór polskiego w instalatorze ustawia go automatycznie.

## Konfiguracja Samsung Tizen

1. Na czas pierwszej konfiguracji **włącz telewizor pilotem**. Połącz komputer z TV przewodem **HDMI**, a oba urządzenia podłącz do tej samej sieci lokalnej.
2. W ustawieniach sieci telewizora włącz **Włączanie za pomocą urządzenia mobilnego (Power On with Mobile)** oraz **IP Remote**. Zwykle znajdują się w ustawieniach zaawansowanych sieci; nazwy i położenie opcji zależą od modelu i oprogramowania TV.
3. W Console Mode wybierz Samsunga jako **ekran do grania**. Przejdź do **System → Telewizor** i wybierz **Samsung Tizen (sieć)**.
4. Wybierz **Znajdź telewizory Samsung**. Aplikacja uzupełni IP i MAC aktywnego połączenia, jeśli uda się je odczytać. Gdy znajdzie kilka telewizorów, wskaż swój. Zachowaj zapisane adresy do późniejszego wybudzania; w razie braku odczytu MAC możesz wpisać go ręcznie.
5. Wybierz **Testuj telewizor** i zaakceptuj pilotem prośbę o dostęp na ekranie TV. Dane parowania są zapisywane lokalnie i szyfrowane dla Twojego użytkownika Windows.

Przy rozpoczynaniu sesji aplikacja wysyła Wake-on-LAN, żąda włączenia TV, czeka na potwierdzenie i wybiera wykryte wejście HDMI komputera. Dopiero potem przygotowuje ekrany Windows i launcher.

**Obraz i dźwięk są przesyłane przez HDMI. Sieć lokalna służy do sterowania telewizorem.** Wykrywanie wejścia korzysta z danych EDID przy bezpośrednim połączeniu z HDMI 1–4. Amplituner, przejściówka lub brak danych ekranu mogą uniemożliwić wykrycie portu.

Jeśli router zmieni adres IP, aplikacja może ponownie odnaleźć zapisany telewizor na podstawie jego tożsamości lub MAC aktywnego połączenia i zachować parowanie. Nie zastępuje go automatycznie innym znalezionym TV.

Do **samego wybudzania** możesz pozostawić MAC i usunąć IP telewizora. Wtedy aplikacja wysyła pakiet Wake-on-LAN, ale nie potwierdza włączenia ani nie wybiera HDMI. Automatyczne wyłączanie Samsunga po powrocie na PC nie jest zaimplementowane.

Obsługa zależy od funkcji sieciowych danego modelu i jego oprogramowania. Protokół sprawdzano z Samsungiem Q77D; nie oznacza to zgodności z każdym telewizorem Tizen. Nieudane przygotowanie TV lub niedostępny ekran do grania zatrzymują rozpoczęcie sesji i powodują przywrócenie wykonanych zmian. Więcej opisuje [poradnik sterowania TV po angielsku](docs/GUIDE.md#tv-control).

## Przycisk PS / Xbox i menu na telewizorze

1. W **System → Pad** przypisz przycisk PS / Xbox do otwierania Console Mode.
2. Ustaw **Działanie przycisku Home → Otwórz menu Console Mode**. Włącz **Krótkie naciśnięcie przycisku PS / Xbox**, jeśli chcesz otwierać menu pojedynczym naciśnięciem zamiast przytrzymania.
3. Naciśnięcie skrótu otworzy główne menu na pełnym ekranie: przed sesją na PC, a podczas sesji na telewizorze.
4. Na karcie **Start** wybierz kafelek **Menu Console Mode**, a następnie **Graj teraz**. Aplikacja przygotuje TV i przeniesie na niego swoje menu.
5. Wybierz Steam Big Picture, Playnite, Xbox lub własną aplikację i użyj **Uruchom wybrany launcher**.

Jeśli Steam przechwytuje PS / Xbox i otwiera Big Picture, wyłącz w jego ustawieniach kontrolera **Guide button focuses Steam** oraz **Enable Guide Button Chord Layout**. Steam Input dla samej gry może pozostać włączone.

W sesji uruchomionej przez **Menu Console Mode** zamknięcie Big Picture, Playnite lub obserwowanej aplikacji wraca do menu Console Mode na TV, zachowując sesję. Przy bezpośrednim uruchomieniu Big Picture lub Playnite ich zamknięcie przywraca pulpit PC.

Po przypisaniu skrótu Home i ustawieniu akcji otwierania menu zamknięcie głównego okna krzyżykiem **X** pozostawia aplikację w zasobniku. PS / Xbox może ją ponownie otworzyć. Opcja **Zakończ** w menu zasobnika zamyka aplikację całkowicie.

## Skróty pada i przełączanie okien

Skróty ustawisz w **System → Pad**. Na karcie **Start** widać aktualne kombinacje; wybranie karty skrótu otwiera jego edycję. Skróty otwierania aplikacji, menu sesji i powrotu na PC trzeba przypisać. Aplikacja odrzuca kombinacje, które ze sobą kolidują.

| Działanie | Obsługa |
| --- | --- |
| Otwieranie Console Mode | Przypisany skrót Home. Otwiera menu lub rozpoczyna sesję zgodnie z ustawieniem **Działanie przycisku Home**. |
| Menu sesji | Własny skrót, np. **Select + Y** na Xbox lub **Create + △** na PlayStation. Pozwala zarządzać oknami, głośnością, ekranem, dźwiękiem, FPS i HDR. |
| Widok zadań Windows | Domyślnie **Select + X**, czyli **Create + □** na PlayStation. Wybierz okno krzyżakiem lub drążkiem, zatwierdź **A / ✕**, a **B / ○** zamknij widok. |
| Powrót na PC | Własny skrót, np. **Start + Select**, czyli **Options + Create**, przytrzymany przez sekundę. |

Obsługę Widoku zadań padem PlayStation można wyłączyć, jeśli inne narzędzie emuluje pad Xbox i ruchy się powtarzają. **Menu Console Mode** jako launcher i **menu sesji** ze skrótu to osobne funkcje: pierwsze jest ekranem wyboru launchera, drugie daje dostęp do okien i ustawień podczas gry.

## Powrót do gry lub na PC

- **Wróć do gry** ukrywa menu i oddaje fokus grze, zachowując sesję na TV. Tak samo działa **B / ○ / Esc** na głównym ekranie karty Start, gdy można wrócić do gry. W otwartym podmenu przycisk Wstecz najpierw zamyka podmenu.
- **Wróć do PC** kończy sesję i przywraca ekrany, dźwięk oraz rozdzielczość pulpitu. Możesz też wybrać **Przywróć konfigurację** z menu ikony w zasobniku.
- W sesji z menu na TV powrót na PC przenosi również okno Console Mode do jego poprzedniego stanu na pulpicie.

Przycisk PS / Xbox nadal otwiera Console Mode. Do wznowienia gry użyj **Wróć do gry** lub przycisku Wstecz zgodnie z opisem powyżej.

## Obraz na TV i RDR2

Console Mode pozwala wybrać rozdzielczość oraz odświeżanie dla ekranu do grania. Tryb **4K przy 120 Hz** musi być obsługiwany przez cały tor połączenia: kartę graficzną, porty, przewód i telewizor. Zmiana trybu Windows nie zmienia automatycznie ustawień każdej gry.

Dla Red Dead Redemption 2 dostępna jest opcja **System → Ekran do grania → Dopasuj obraz RDR2 do ekranu do grania**. Domyślnie jest wyłączona. Przed rozpoczęciem synchronizowanej sesji zamknij RDR2. Aplikacja dopasuje rozmiar obrazu i odświeżanie gry do aktywnego trybu ekranu przed uruchomieniem launchera, zachowując ustawienia detali, DLSS i renderera.

Przy powrocie na PC poprzednie ustawienia obrazu RDR2 są przywracane. Jeśli gra nadal działa, przywracanie czeka na jej zamknięcie. Uszkodzony lub niedostępny plik ustawień zatrzymuje synchronizację z komunikatem błędu.

Obsługa pada w Console Mode nie zastępuje konfiguracji kontrolera w grze. Dla DualSense w RDR2 użyj Steam Input z układem **Gamepad**. Jeśli profil danej gry w Console Mode wymusza inną rozdzielczość lub odświeżanie, usuń to nadpisanie albo dopasuj je do TV.

## Powiadomienia i opcje instalatora

Opcja **Wycisz powiadomienia podczas grania** jest domyślnie włączona. Na obsługiwanych wersjach Windows tryb wyciszenia zaczyna działać po przygotowaniu i potwierdzeniu ekranu do grania. Po powrocie na PC aplikacja przywraca wcześniejszy stan, również po odzyskaniu przerwanej sesji. Zachowuje inny profil powiadomień wybrany ręcznie podczas gry. Alarmy Windows nadal mogą się pojawiać.

Instalator ma dwie **oddzielne i domyślnie niezaznaczone** opcje:

- Ukrycie pytań zapory o dostęp nowych aplikacji do sieci prywatnych i publicznych. Zapora i jej reguły pozostają aktywne; ukrycie pytań samo w sobie nie przyznaje aplikacjom dostępu do sieci.
- Wyłączenie UAC dla całego Windows. Obniża ochronę systemu i wymaga ręcznego restartu komputera.

Tylko wybrane opcje wymagają zatwierdzenia uprawnień administratora. Instalator nie zapamiętuje tych wyborów na kolejną instalację, a ciche aktualizacje je pomijają. Nie restartuje komputera automatycznie. Odinstalowanie Console Mode pozostawia te ustawienia Windows w wybranym stanie.

## Pozostałe możliwości

- Wyłączanie innych ekranów przez odłączenie w Windows, czarne zasłony lub DDC/CI.
- Rozdzielczość, odświeżanie, HDR, VRR, dźwięk i opcjonalny limit FPS na czas sesji.
- Profile dla gier Steam oraz nakładka FPS przez RTSS.
- Obsługa myszy padem, przywracanie kursora i układu ikon pulpitu.
- Własne pliki `.exe` jako kafelki launcherów.
- Eksplorator plików [ControlFS](https://github.com/nextestudios/ControlFS) i przeglądarka [JoyChromium](https://github.com/lippdev/joychromium) dostępne z menu sesji.
- Opcjonalne wybudzanie PC padem, zależne od możliwości sprzętu i ustawień Windows.
- Przywracanie konfiguracji po przerwaniu sesji lub awarii aplikacji.
- Automatyzacja przez `consolemode://start`, `consolemode://stop`, `consolemode://menu` i [lokalne API sterowania opisane po angielsku](docs/GUIDE.md#local-control-api).

## Uruchamianie i praca w tle

Odczyt pada ponownie wykorzystuje bufory. Odświeżanie ekranów współdzieli wyniki odczytu trybów i zapisuje opcjonalny cache tylko po zmianach. Grafika tła ładuje się po pierwszym pokazaniu głównego okna, a sprawdzanie możliwości wybudzania PC padem odbywa się po wejściu w **System → Pad** i po włączeniu tej funkcji. Interwały odczytu pada oraz mechanizmy przywracania ekranów pozostają zachowane.

Metodę pomiarów, wyniki i ograniczenia opisuje [raport wydajności po angielsku](docs/PERFORMANCE.md). Testy fizycznego TV, pada i przełączania HDMI są zebrane w [checkliście po portugalsku](docs/TESTING.md).

## Kompilacja ze źródeł

Aplikację zbudujesz na Windows. Potrzebujesz .NET 8 SDK, składników wskazanych w [instrukcji kompilacji po angielsku](docs/GUIDE.md#build-from-source-windows) oraz Inno Setup do utworzenia instalatora.

```powershell
.\build\Publish-ConsoleMode.ps1
```

Skrypt przygotowuje instalator i wersję portable. Testy logiki działają również poza Windows:

```powershell
dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj
```

## Dokumentacja, pomoc i licencja

- [Pełny poradnik po angielsku](docs/GUIDE.md): konfiguracja, odzyskiwanie sesji, API, HDR/VRR/FPS i rozwiązywanie problemów.
- [Zgłoszenia błędów tego forka](https://github.com/SENTII1337/consolemode/issues).
- [Historia zmian po angielsku](CHANGELOG.en-US.md) i [po portugalsku](CHANGELOG.md).
- [Instrukcja tłumaczenia aplikacji](docs/TRANSLATING.md).

[GNU Affero General Public License v3.0 only](LICENSE) · [Informacje o składnikach zewnętrznych](THIRD_PARTY_NOTICES.md) · [Zasady podpisywania kodu](docs/CODE_SIGNING.md)

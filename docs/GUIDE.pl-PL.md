# Poradnik Console Mode

[Pobieranie i instalacja](../README.pl-PL.md#pobieranie-i-instalacja) · [Samsung i HDMI](#samsung-tizen) · [Profile gier](#profile-gier) · [Odzyskiwanie pulpitu](#odzyskiwanie-pulpitu)

[English](GUIDE.md) · [Português (Brasil)](GUIDE.pt-BR.md) · [Español](GUIDE.es-ES.md) · [Deutsch](GUIDE.de-DE.md) · [Français](GUIDE.fr-FR.md) · [Русский](GUIDE.ru-RU.md) · Polski

## Pierwsza sesja

1. Włącz TV i wybierz na nim wejście komputera. Sprawdź w ustawieniach ekranu Windows, czy telewizor jest widoczny.
2. Otwórz Console Mode. Jeśli chcesz zmienić język, wybierz **System → Aplikacja → Język → Polski**. W tej samej sekcji możesz ponownie otworzyć **Pierwszą konfigurację**.
3. Na telewizorze ustaw **Graj tutaj**. Na drugim ekranie wybierz **Pozostaw włączony** lub **Wyłącz**. Na pierwszą próbę zostaw rozdzielczość i dźwięk **Bez zmian**.
4. Na karcie **Start** przycisk **Graj teraz** uruchamia sesję ze sprawdzeniem wybranego ekranu. Przycisk **…** otwiera ustawienia sesji. Test połączenia z telewizorem uruchamiasz osobno w **System → TV**.
5. Wybierz kafelek **Menu Console Mode** i naciśnij **Graj teraz**. Gdy pojawi się pytanie **Czy widzisz ten ekran?**, potwierdź je na ekranie do grania w ciągu 15 sekund. Przy braku obrazu poczekaj na automatyczny powrót pulpitu.
6. W menu na TV wybierz launcher i naciśnij **Uruchom wybrany launcher**. Po zamknięciu Big Picture, Playnite lub obserwowanej gry wrócisz do tego menu. Aby zakończyć całą sesję, wybierz **Wróć do PC**.

Jeśli za każdym razem korzystasz z tego samego launchera, możesz wybrać jego kafelek od razu na karcie **Start**. Przy takim uruchomieniu zamknięcie Big Picture lub Playnite przywraca pulpit. **Tryb Xbox (eksperymentalny)** wymaga ręcznego zakończenia sesji.

Jeśli podczas blokady komputera Windows nie wykrył ekranów, otwórz okno Console Mode lub ponów próbę uruchomienia sesji z zasobnika albo padem. Aplikacja sprawdzi pustą listę jeszcze raz i zachowa wybrany telewizor. Pełną listę nadal możesz odświeżyć w ustawieniach.

### Ustawienia pada, monitorów i telewizora

- Szybkie ustawienia sprawdzają dostępność trybów obrazu i wyjść audio. Otwórz wybraną opcję, aby zobaczyć aktualną listę. Po odłączeniu TV lub słuchawek sprawdź urządzenie przed zatwierdzeniem.
- W trakcie sesji menu sprawdza RTSS w tle. Licznik FPS działa bez `rtss-cli`. Do ustawienia limitu potrzebna jest zweryfikowana kopia tego narzędzia.
- Aby korzystać z krótkiego naciśnięcia, przypisz do Home sam przycisk **PS / Xbox Guide**. Inne kombinacje wymagają przytrzymania. Po zmianie skrótu nadal możesz wyłączyć krótkie naciśnięcie, aby przywrócić skrót Game Bar.
- Po usunięciu roli **Graj tutaj** wybierz ekran do grania przed startem. Odświeżenie listy zachowa role pozostałych ekranów. Jeśli brakuje dysku z przenośnym Playnite, podłącz go ponownie i odśwież ustawienia lub wybierz inny launcher.
- W pełnoekranowym menu Console Mode możesz edytować skróty i zmienić język. Przed zmianą ról ekranów lub testem TV wróć na pulpit.
- Samsung i Android TV mają osobne adresy Wake-on-LAN. Jeśli korzystasz z Android TV, pozostaw opcję sterowania Samsungiem odznaczoną w kreatorze, aby zachować dotychczasową konfigurację.

## Od biblioteki do uruchomionej gry

W **System → Aplikacja → Strona startowa** wybierz **Start**, **Biblioteka** lub **Tylko ulubione**. Konfiguracja i odzyskiwanie mają pierwszeństwo. Domyślny launcher, start do zasobnika i skróty pada działają jak wcześniej.

Aby przejść do gier z zasobnika, w ustawieniu **Działanie przycisku Home** wybierz **Otwórz menu Console Mode** i użyj skrótu Home. Osobny skrót **Menu sesji** otwiera nakładkę. W niej przyciski naramienne przełączają ustawienia szybkie i pełne.

1. Otwórz kartę **Biblioteka** przyciskiem naramiennym. Aplikacja czyta lokalne manifesty Steam, wyświetla sześć gier na stronie i przechowuje w pamięci do 12 okładek. Po przeniesieniu lub usunięciu gry odśwież listę. Brak okładki nie blokuje uruchomienia.
2. Wybierz **Dodaj grę (.exe, .url)**, aby dodać zaufany program lub skrót Steam albo [Playnite](https://api.playnite.link/docs/manual/advanced/cmdlineArguments.html). Import odczytuje identyfikator gry, pomija ikonę i odrzuca dodatkowe polecenia. Po przekazaniu żądania do Playnite stan gry pozostaje nieznany.
3. Naciśnij **X / □** lub **Ctrl+F**, aby wyszukać grę klawiaturą ekranową. Na karcie **System** wybór wyniku przeniesie fokus do ustawienia. Gwiazdka i **☰ / Options** zmieniają oznaczenie ulubionej gry. Możesz sortować według nazwy, ostatniej aktywności lub ulubionych.
4. Wybierz grę przyciskiem **A / ✕**. Przy pierwszym uruchomieniu może pojawić się prośba o potwierdzenie obrazu. W przypadku Steam zaczekaj na informację o działaniu gry. Brak potwierdzenia może oznaczać, że gra wciąż się uruchamia. Gdy launcher przestanie odpowiadać, skorzystaj z menu sesji lub zasobnika.

### Ustawienia gry i historia lokalna

Wybierz koło zębate na kafelku gry Steam lub programu. Opcja **Dziedzicz z sesji** pozostawia wybrane pole pod kontrolą ustawień sesji. **Resetuj** czyści formularz. Zapisz zmiany, aby zastosować je przy kolejnych uruchomieniach. Zależnie od sprzętu i gry ustawisz rozdzielczość, odświeżanie, HDR, wyjście dźwięku i limit RTSS. Gdy launcher uruchamia inny proces, mogą być dostępne tylko argumenty. Obowiązują przy uruchamianiu z biblioteki i zastępują standardowe argumenty programu. Są zapisywane jawnym tekstem, więc pomiń hasła i tokeny. [Gra Steam musi obsługiwać argumenty](https://partner.steamgames.com/doc/api/ISteamApps?language=english#GetLaunchCommandLine).

W **Biblioteka → Historia gry** włącz zapis i zatwierdź. Domyślnie jest wyłączony. Na komputerze zostaje do 100 zakończonych sesji. Czas obejmuje tylko okresy potwierdzonego działania gry. Średnie obciążenie CPU i GPU całego komputera pojawia się, gdy nakładka RTSS dostarczy pomiary. Wyłączenie zapisu zachowuje wcześniejsze wpisy. Możesz usunąć jeden wpis lub wyczyścić całość. Historia Steam pozostanie bez zmian.

### Szybkie ustawienia i odzyskiwanie

- Przyciski **LB / RB**, **L1 / R1** lub **F2** przełączają szybkie ustawienia i pełne menu sesji. W pełnym menu możesz przełączać okna, a pod ikoną koła zębatego na kafelku biblioteki zmienisz profil gry.
- W teście pada naciśnij przycisk, aby rozpoznać aktywne urządzenie. Sprawdź konflikty skrótów. Niektóre pady nie zgłaszają baterii ani rodzaju połączenia. Po ponownym podłączeniu puść przyciski przed użyciem skrótu.
- W **System → Dodatkowe opcje** znajdziesz **Plan zasilania sesji**. Ta eksperymentalna opcja jest domyślnie wyłączona i pozwala tymczasowo wybrać istniejący plan Windows. Późniejszy ręczny wybór planu lub limitu w RTSS ma pierwszeństwo przy przywracaniu.
- Podczas przygotowania sesji **B / ○** lub **Esc** anuluje start. Awaryjny powrót uruchamia **Ctrl+Alt+Shift+R**. Jeśli skrót jest zajęty, wybierz **Przywróć konfigurację** w zasobniku. Podłącz brakujące ekrany i w razie potrzeby ponów próbę. W **System → Skrót, pomoc i dane** wybierz **Zapisz diagnostykę w pliku tekstowym**. Raport zawiera do 50 ostatnich wierszy dziennika. Aplikacja maskuje rozpoznane sekrety i nazwy profili Windows w ścieżkach. Raport pozostaje na komputerze. Przejrzyj go przed udostępnieniem.

## Sterowanie telewizorem

### Samsung Tizen

Podłącz komputer bezpośrednio do wejścia HDMI telewizora. Przez HDMI płyną obraz i dźwięk. Połączenie sieciowe służy do wysyłania poleceń.

1. Włącz TV pilotem i podłącz go do tej samej sieci lokalnej co komputer. W ustawieniach sieci telewizora poszukaj opcji **Power On with Mobile** i **IP Remote**. Nazwy i dostępność zależą od modelu.
2. W **System → Telewizor** wybierz **Samsung Tizen (sieć)**, a następnie **Znajdź telewizory Samsung**. Jeśli na liście jest kilka urządzeń, wskaż swoje. W razie potrzeby wpisz prywatny adres IPv4 oraz MAC aktywnego połączenia. Wi-Fi i Ethernet mają różne adresy MAC.
3. Upewnij się, że wybrany ekran do grania to ten sam Samsung. Aplikacja ustala port HDMI 1–4 z danych ekranu (EDID). Gdy po drodze jest amplituner lub przejściówka, numer wejścia może być niedostępny.
4. Wybierz **Testuj telewizor** i pilotem zaakceptuj prośbę o dostęp. Test może włączyć TV i zmienić wejście. Dane parowania są szyfrowane dla bieżącego użytkownika Windows. Po zmianie konta lub komputera powtórz parowanie.

Przy starcie sesji aplikacja wysyła Wake-on-LAN, prosi telewizor o włączenie i czeka na potwierdzenie. Dopiero wtedy wybiera wykryty port i sprawdza odpowiedź TV. Jeśli po zmianie adresu IP kilka urządzeń pasuje do zapisu, ponownie wybierz telewizor w ustawieniach.

**Tylko wybudzanie** przydaje się, gdy TV nie obsługuje wyboru HDMI przez sieć. Zostaw MAC i wyczyść adres IP. W tym trybie udany test potwierdza wysłanie pakietu. Wybierz wejście pilotem. Przy samym wybudzaniu Samsung po powrocie na PC pozostaje włączony.

Dla rozpoznanego telewizora ustaw **Liczba prób wybudzenia** w zakresie 1–5 wysyłek Wake-on-LAN. **Czas na potwierdzenie każdego etapu** może być automatyczny lub wynosić 5–60 sekund osobno dla stanu zasilania i wejścia. Gdy brakuje danych EDID, opcja **Wejście komputera w tym TV** pozwala wybrać HDMI 1–4. Uruchom test TV i odczytaj ostatni zgłoszony etap. Samo wysłanie pakietu nie potwierdza obrazu.

**Czuwanie po potwierdzonym wybudzeniu** jest eksperymentalne i domyślnie wyłączone. Telewizor musi zgłosić stan wyłączenia, potwierdzić polecenie włączenia z tej sesji, a następnie zgłosić stan włączenia i potwierdzić HDMI. Po przywróceniu pulpitu na innym ekranie aplikacja ponownie sprawdza tożsamość TV, certyfikat i wejście. Test, samo Wake-on-LAN, wcześniej włączony TV, zmiana źródła lub odzyskiwanie po przerwaniu sesji pozostawią TV włączony. Sprawdź obsługę na swojej wersji oprogramowania Q77D.

### Google TV i Android TV

Aplikacja obsługuje również sterowanie przez ADB. Paruj urządzenie tylko we własnej, zaufanej sieci. Sprawdź na TV prośbę o dostęp i potwierdź, że pochodzi z Twojego komputera. Dostępność poleceń wejścia i czuwania zależy od urządzenia. [Szczegóły konfiguracji po angielsku](GUIDE.md#google-tv--android-tv).

## Obraz i dźwięk

Jeśli uśpiony TV znika z listy Windows, jego miejsce zajmuje **Zapisany ekran do grania**. Przy włączonym sterowaniu TV aplikacja czeka na powrót tego samego urządzenia po wybudzeniu. W pozostałych przypadkach podłącz TV i wybierz **Odśwież ustawienia i urządzenia** lub wskaż inny ekran. Tryb z dopiskiem **(zapisany)** nadal wymaga potwierdzenia przez Windows.

W ustawieniu **Sposób wyłączania pozostałych ekranów** wybierz **Odłącz w Windows**, by zmienić układ ekranów, albo **Zasłoń czarnym ekranem**, by go zachować. **Wyłącz panel (DDC/CI)** wymaga obsługi tej funkcji przez monitor.

Przy zasłanianiu ekranów na czarno aplikacja sprawdza ich położenie po zmianie rozdzielczości i HDR. Jeśli czarne okno mogłoby zasłonić ekran gry albo Windows nie może utworzyć okna, Console Mode przerywa start i próbuje przywrócić pulpit.

| Cel | Co sprawdzić |
| --- | --- |
| 4K przy 120 Hz | Wybierz 3840 × 2160 i 120 Hz tylko wtedy, gdy Windows i TV obsługują ten tryb. Przy dokładnych danych sterownika 59,94 i 60 Hz to osobne opcje. Starsze ustawienie 120 Hz z liczbą całkowitą może zaakceptować odczyt 119 Hz. Pozostanie przy 60 Hz oznacza nieudaną próbę. Potwierdź zmianę obrazu w ciągu 15 sekund. Po tym czasie aplikacja spróbuje ją cofnąć. Jeśli odzyskiwanie pozostaje w toku, podłącz pierwotny ekran. |
| HDR | Włącz **HDR na ekranie do grania**. Sprawdź, czy Windows udostępnia HDR dla tego konkretnego ekranu. Po sesji aplikacja próbuje przywrócić poprzedni stan. |
| VRR | Opcja **Zmienna częstotliwość odświeżania (VRR)** dotyczy ustawienia Windows. Sprawdź też możliwości TV i ustawienia sterownika karty, np. G-SYNC lub FreeSync. |
| Dźwięk na TV | W **Wyjście dźwięku** wybierz urządzenie HDMI lub **Wyjście pojawiające się po podłączeniu (TV)**. Wybrane ręcznie wyjście pozostaje na liście także po odłączeniu. |

Tryb automatyczny najpierw szuka nowego wyjścia audio. Po 10 sekundach może też wybrać już aktywne wyjście o nazwie ekranu do grania. Przed wybudzeniem TV aplikacja zapamiętuje osobno domyślne wyjścia systemu, multimediów i rozmów.

Przy automatycznym wyborze dźwięku TV aplikacja pomija wyjścia rozpoznane po nazwie jako głośniki pada. Jeśli chcesz słuchać przez kontroler, wybierz jego wyjście ręcznie.

Po potwierdzeniu trybu ekranu przez Windows, przed otwarciem launchera, Console Mode automatycznie dopasowuje rozdzielczość i odświeżanie w istniejącym pliku `system.xml` gry **Red Dead Redemption 2**. Działa to również przy późniejszym uruchomieniu RDR2 z biblioteki Big Picture. Jakość grafiki, API renderowania i tryb okna pozostają bez zmian. Jeśli gra działa, pliku brakuje lub nie można go bezpiecznie zmienić, sesja rusza bez tej operacji. Przyczyna trafia do dziennika.

Przed zapisem aplikacja robi kopię. Przy powrocie na PC lub odzyskiwaniu po awarii przywraca tylko te pola, które nadal zawierają nadane przez nią wartości. Jeśli gra jest otwarta, aplikacja czeka na jej zamknięcie, także po ponownym uruchomieniu Console Mode. Osobny profil gry może później zmienić tryb ekranu.

## Pad i menu sesji

W nowym profilu skrót menu działa tylko podczas sesji. Po aktualizacji, jeśli skrót nie był przypisany, aplikacja zaproponuje go jeden raz. Zachowa własne kombinacje i ostrzeże o konflikcie. Aktualne przypisania widać na karcie **Start**. Aby zmienić lub usunąć skrót, wybierz jego kartę albo otwórz **System → Pad**.

Po aktualizacji wyłącz **Menu sesji poza trybem konsoli**, jeśli chcesz używać skrótu wyłącznie w sesji. Jeśli PS lub Xbox Guide jest przypisany do Home, wybierz **Działanie przycisku Home → Rozpocznij sesję konsoli**, aby przycisk rozpoczynał sesję z pulpitu i pozostawał wolny dla Steama podczas gry.

Podczas gry domyślnie możesz używać **PS / Xbox Guide** w Steamie. Jeśli przypiszesz ten przycisk do Console Mode, opcja **Guide button focuses Steam** może równocześnie otworzyć Steam. W razie konfliktu wybierz inny skrót w Console Mode.

| Działanie | Obsługa |
| --- | --- |
| Wybór i zatwierdzenie | Krzyżak lub lewy drążek, następnie **A / ✕** |
| Cofnięcie | **B / ○** zamyka najpierw otwarty panel |
| Widok zadań Windows | Domyślnie **Select + X** albo **Create + □** |
| Menu sesji | Domyślnie **View/Select + Y** albo **Create + △** przez sekundę |
| Zakończenie sesji | Przypisz np. **Start + Select** albo **Options + Create** |

Przytrzymaj **Create + △** na DualSense albo **View/Select + Y** na Xbox przez **1 sekundę**. W panelu wybierz głośność, zatwierdź i zmień wartość w lewo lub w prawo. **○ / B / Esc** cofa o jeden poziom, a na głównym poziomie zamyka panel i oddaje fokus poprzedniemu oknu gry, jeśli nadal istnieje. Ponowne przytrzymanie po zwolnieniu przycisków także zamyka panel. Sesja trwa dalej.

W pełnym menu **Wróć do PC** kończy sesję i przywraca pulpit. Poza sesją włącz skrót menu osobno w **System → Pad** lub otwórz je z zasobnika. Zmiany obrazu i dźwięku wprowadzone poza sesją pozostają w Windows.

Jeśli TV odłączy się **w trakcie sesji**, otwórz menu na dostępnym ekranie i wybierz **Wróć do PC**. Aby zmienić rozdzielczość lub HDR, podłącz ekran do grania i otwórz menu ponownie. **Poza sesją** menu działa na aktywnym ekranie do grania lub na głównym ekranie Windows, gdy TV jest wyłączony.

Gra lub Steam mogą równocześnie odebrać przyciski. Gdy aplikacja wykryje nakładkę Steam na pierwszym planie, pominie otwarcie panelu. Widoczność w pełnym ekranie wyłącznym, wyłączność wejścia i pauza w grze nie są gwarantowane. W razie problemu wypróbuj tryb bez ramek albo zmień skrót.

W **System → Skrót, pomoc i dane → Testuj pad** przytrzymaj Create, a potem dołącz △ na tym samym padzie. Porównaj natywne HID i XInput. **0x0020** oznacza Create/Select, **0x8020** oba przyciski, a **0x8000** samo △/Y. Jeśli jedno źródło pomija Create, sprawdź inne przypisanie. W trakcie testu skróty globalne są wstrzymane. Aby rejestrować zmiany przy przypisywaniu skrótu i w grze, uruchom aplikację ze zmienną `CONSOLEMODE_CONTROLLER_TRACE=1`.

Przy podwójnych ruchach w Widoku zadań sprawdź, czy inne narzędzie nie emuluje pada Xbox. Możesz wtedy wyłączyć **Obsługuj Widok zadań padem PlayStation**.

**Wybudzaj PC za pomocą pada** sprawdza urządzenia udostępnione przez Windows po otwarciu ustawień pada. Wybierz jedno urządzenie i potwierdź zgodę administratora. Aplikacja ponownie odczyta jego stan. Uśpij PC i spróbuj wybudzić go padem. Sprawdź `powercfg /lastwake`. Pusty wynik nie rozstrzyga, co wybudziło komputer. Funkcja jest niezależna od Wake-on-LAN telewizora, hibernacji i włączania wyłączonego PC.

## Profile gier

**Steam** zgłasza aktywną grę również wtedy, gdy uruchomiono ją przez inny launcher. Przy przenośnej instalacji **Playnite** wskaż **Folder Playnite** zawierający `Playnite.FullscreenApp.exe`.

Dla gry spoza Steam możesz wskazać konkretny proces. Przykład z Epic Games Launcher wygląda następująco.

1. Na karcie **Start** wybierz **+ Dodaj aplikację** i wskaż plik wykonywalny launchera.
2. W ustawieniach tego kafelka wpisz nazwę procesu samej gry, np. `Gra.exe`, w polu **Obserwowany proces**. Sprawdź nazwę w Menedżerze zadań Windows.
3. Uruchom ten kafelek i grę. W menu sesji wybierz rozdzielczość, HDR, wyjście dźwięku i ewentualnie limit FPS.
4. Wybierz **Profil gry**. Sprawdź nazwę wykrytej gry i użyj **Zapisz bieżące ustawienia dla…**. Po ponownym uruchomieniu tej gry w sesji aplikacja zastosuje profil.
5. Aby usunąć profil, otwórz **System → Przy wchodzeniu w tryb konsoli → Profile gier** i wybierz go z listy.

Wykryta gra Steam ma pierwszeństwo. Do dopasowania innej gry potrzebny jest jednoznaczny proces z dostępną ścieżką. Aplikacja zapisuje skrót tej ścieżki. Gry korzystające z tego samego pliku współdzielą profil, a po przeniesieniu gry trzeba zapisać go ponownie. Biblioteka Epic nie jest importowana.

Po zamknięciu gry aplikacja przywraca ustawienia objęte profilem, których poprzedni stan mogła odczytać. Zamknięcie obserwowanej gry może zakończyć sesję lub przenieść Cię do menu na TV, nawet jeśli launcher nadal działa. Jeśli proces w ogóle się nie pojawi, wróć ręcznie do menu lub na PC.

## Licznik FPS i praca w tle

Po uruchomieniu w zasobniku Console Mode wczytuje ekran główny dopiero przy pierwszym otwarciu okna. Z menu sesji możesz korzystać bez wczytywania ekranu głównego.

W **System → Dodatkowe opcje** możesz wykryć RTSS lub zainstalować go przez WinGet po potwierdzeniu. Jeśli instalacja się nie powiedzie, możesz otworzyć Guru3D. Po ręcznej instalacji wybierz **Sprawdź ponownie** lub wskaż podpisany plik `RTSS.exe`. Brak `rtss-cli` wyłącza limit, ale licznik FPS nadal działa.

Przed rozpoczęciem sesji wybierz **Sesja → Limit FPS → Własny**, wpisz dodatnią liczbę całkowitą i wybierz **Zapisz**. Anulowanie zachowuje poprzednią wartość. W profilu gry **Dziedzicz z sesji** stosuje limit sesji. Opcja **Bez limitu** wyłącza ogranicznik RTSS na czas gry.

Po pięciu minutach oczekiwania na WinGet ustawienia znów będą dostępne. Zakończ lub anuluj instalację i wybierz **Sprawdź ponownie**. Dopóki WinGet działa, sprawdzenie nie uruchomi drugiej instalacji ani nie zaproponuje kolejnego pobrania.

Console Mode sprawdza `rtss-cli` przed uruchomieniem. Jeśli plik jest uszkodzony, uruchom aplikację ponownie, aby odtworzyła go z paczki. Poprzednia kopia zostaje w folderze `tools` z dopiskiem `.bak-` w nazwie.

Gdy dwie kolejne próby zapisu statystyk do nakładki RTSS się nie powiodą, Console Mode wstrzyma odczyty CPU i GPU. Aplikacja sprawdza dostępność miejsca w nakładce w odstępach do dziesięciu sekund. Po udanym zapisie odczyty wznowią się automatycznie.

Limit i licznik wymagają zainstalowanego, uruchomionego RTSS (RivaTuner Statistics Server). Limit jest globalny. Obejmuje również inne gry uruchomione w tym czasie.

- Wybierz **Tylko FPS**, jeśli zależy Ci wyłącznie na liczbie klatek. W tym wariancie Console Mode pomija odczyt parametrów podzespołów.
- W stylu **Własny** zaznacz potrzebne dane. Dostępność temperatury GPU, taktowania i pamięci zależy od sprzętu i sterownika.
- **Afterburner (bez zmian)** pozostawia wyświetlanie danych zewnętrznemu narzędziu. **Wyłączony (ukryj wszystko)** ukrywa licznik także podczas gry.
- Zamknij podgląd **Testuj pad** po sprawdzeniu przycisków. Gdy okno główne jest nieaktywne, aplikacja wstrzymuje odczyty diagnostyczne i wczytywanie ikon. Aby pominąć powitanie, wybierz **Styl powitania → Brak (otwórz od razu)**.

Włącz **System → Dodatkowe opcje → Oszczędzanie zasobów**, aby zwolnić okładki, własne tło i ikony kafelków po przejściu okna głównego w tło w trakcie sesji. Grafiki wczytają się ponownie po powrocie. Pierwszy odczyt podzespołów następuje po sekundzie, kolejne co 3 s. Aplikacja sprawdza baterię pada co minutę w grze i co 30 s w menu. Licznik FPS, czas klatki i skróty kontrolera zachowują zwykłą częstotliwość odświeżania. Opcja jest domyślnie wyłączona.

[Pomiary i ograniczenia testów wydajności](PERFORMANCE.md) dotyczą wybranych operacji. Rzeczywiste obciążenie i płynność zależą od gry i konfiguracji komputera. Po rozgrzaniu buforów wybór pada nie tworzy obiektów przy każdym odczycie. Kolejne wyszukiwania korzystają z przetworzonych danych skrótów Steam, a niedostępny plik gry jest nadal sprawdzany.

## Odzyskiwanie pulpitu

1. Jeśli po przerwaniu sesji pulpit nie wrócił, ponownie uruchom Console Mode. Aplikacja próbuje odtworzyć zapisany stan. Poczekaj, aż Windows wykryje ekrany i urządzenia audio.
2. Jeśli pojawi się ostrzeżenie, podłącz poprzedni ekran, słuchawki lub głośniki. W przypadku problemu z limitem FPS sprawdź, czy RTSS działa. Z menu ikony w zasobniku wybierz **Przywróć konfigurację**.
3. Po dwóch automatycznych próbach kopia pulpitu jest nadal dostępna do ręcznego przywracania. Przy problemie z HDR upewnij się, że Windows rozróżnia ekrany. W trybie duplikowania może pomóc przejście na rozszerzony pulpit.
4. Gdy sprzęt zmienił się na stałe, rozpocznij sesję z okna głównego. Wybierz **Użyj bieżącego układu** tylko wtedy, gdy chcesz odtąd wracać do obecnej konfiguracji. Stare pliki trafią do podfolderu `recovery-…`. Trzeba będzie ponownie potwierdzić ekran do grania.

**Folder danych** znajdziesz w sekcji **System → Aplikacja**. Wersja instalowana korzysta z `%LOCALAPPDATA%\ConsoleMode`, a przenośna z `ConsoleMode_Data` obok pliku EXE. Zachowaj pliki odzyskiwania do zakończenia przywracania.

Gdy `config.json` jest uszkodzony, aplikacja próbuje wczytać `config.json.bak`. Przy kolejnym zapisie zachowuje uszkodzony plik pod nazwą `config.json.invalid-…`. Jeżeli obie kopie są nieczytelne, sprawdź ustawienia domyślne przed zapisaniem zmian. Jeśli inny program blokuje plik, zwolnij blokadę i odśwież ustawienia.

Po odzyskaniu ustawień próba automatycznego rozpoczęcia sesji otworzy okno główne. Sprawdź ekran i program do uruchomienia. Rozpocznij sesję ręcznie lub wczytaj poprawiony plik.

Jeśli inny program zmienił lub usunął `config.json`, Console Mode przerwie kolejny zapis. Poza sesją wybierz **System → Ekran do grania → Odśwież ustawienia i urządzenia**, aby wczytać ustawienia z dysku oraz ponownie wykryć ekrany, wyjścia audio i launchery. Plik ustawień może mieć maksymalnie 8 MiB.

Przed zgłoszeniem problemu przejrzyj skopiowaną diagnostykę. Usuń prywatne nazwy, adresy i ścieżki, których nie chcesz udostępniać. Zachowaj pliki parowania na swoim komputerze.

## Sterowanie lokalne

Po pierwszej konfiguracji `consolemode://menu` może otworzyć menu poza sesją także przy zamkniętej aplikacji. Jeśli konfiguracja jest nieukończona lub aplikacja ma ostrzeżenie o odzyskiwaniu, najpierw zobaczysz główne okno. **Menu sesji** jest też dostępne w zasobniku. Gdy w czasie ładowania wpłyną polecenia rozpoczęcia i zakończenia sesji, pierwszeństwo ma zakończenie.

Przy powrocie do wbudowanego menu Console Mode aplikacja sprawdza aktualne położenie ekranu do grania. Jeśli telewizor jest niedostępny, na ekranie głównym Windows otworzy się menu sesji z opcją **Wróć do PC**. Aby zmienić rozdzielczość lub HDR telewizora, podłącz go i otwórz menu ponownie.

Odnośniki `consolemode://start`, `consolemode://stop` i `consolemode://menu` odpowiednio rozpoczynają sesję, kończą ją lub otwierają menu sesji. Nie zwracają wyniku operacji.

Gdy potrzebujesz odpowiedzi, działająca aplikacja udostępnia lokalny potok nazwany `\\.\pipe\ConsoleMode.Control.<SID>.<SessionId>` dla bieżącego użytkownika i LocalSystem. Wyślij jeden wiersz JSON w UTF-8 z polem `cmd`. Poniższe zapytanie odczytuje stan.

```json
{"cmd":"status"}
```

Dostępne polecenia to `status`, `start`, `stop` i `show`. Limit wynosi 4096 bajtów na wiersz i pięć sekund na przesłanie żądania. Aplikacja obsługuje do ośmiu jednoczesnych połączeń. Odpowiedź zawiera wynik `ok`, a przy błędzie także `error`. Jeśli otrzymasz `restorePending:true`, sprawdź stan przywracania w aplikacji przed kolejną sesją.

## Kompilacja ze źródeł

Zainstaluj .NET 8 SDK. Testy logiki działają również poza Windows.

```powershell
dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj
```

Aplikację WinUI 3 zbuduj na Windows. Poniższe polecenie sprawdza kompilację wersji x64.

```powershell
dotnet build src/ConsoleMode/ConsoleMode.csproj -c Release -r win-x64 --nologo -p:Platform=x64 -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true
```

Do przygotowania instalatora potrzebny jest także Inno Setup. [Instrukcja budowania pakietów](GUIDE.md#build-from-source-windows) jest dostępna po angielsku, a [lista testów sprzętowych](TESTING.md) po portugalsku.

Jeśli pojedynczy EXE się nie uruchamia, skorzystaj z `dist\ConsoleMode-Portable-x64.zip`. Polecenie `.\build\Publish-ConsoleMode.ps1 -Target PortableZip` tworzy sam ZIP bez Inno Setup. Rozpakuj całe archiwum i uruchom `ConsoleMode.exe` z folderu z numerem wersji. Aktualizator otwiera stronę wydań tego forka. Aby zaktualizować aplikację ręcznie, zakończ sesję, zamknij aplikację i rozpakuj nowy pakiet do osobnego folderu. Przed pierwszym uruchomieniem skopiuj tam `ConsoleMode_Data`. Zachowaj poprzedni folder do czasu sprawdzenia ustawień.

Wersja stabilna proponuje aktualizacje beta i RC tylko po włączeniu opcji **Otrzymuj wersje testowe (beta)**. Aktualizator sprawdza oznaczenie na GitHubie i dopisek w numerze wersji. Starsze instalacje z dopiskiem Samsung mogą przejść na nowszą wersję stabilną.

## Pady, launchery i sesje Windows w kompilacji ze źródeł

W zakładce System zaimportuj istniejący skrót gry (.lnk). Console Mode zapisuje plik EXE, argumenty i folder roboczy. Skrót Galaxy zachowuje oryginalne polecenie. Dla każdej gry sprawdź chmurę i mody. Argument pomijający launcher nie jest dopisywany automatycznie.

Każda importowana gra ma przełącznik myszy w launcherze. Sterowanie jest ograniczone do wybranego launchera, REDlaunchera w folderze gry lub jego standardowej instalacji CDPR dla użytkownika. Zatrzymuje się po przejściu do gry lub innego okna. Menu sesji nadal udostępnia ręczną mysz.

Podczas sesji konsolowej Steam Big Picture automatyczna mysz obsługuje również zainstalowane wersje Steam Cyberpunka 2077 i Wiedźmina 3 oraz wspierane skróty GOG/Galaxy dodane do Steama. Funkcję przełącza się w System → Pad. Odczytywane są wyłącznie aktywne konto Steam i uruchomiona gra. Wyłącz ją, jeśli Steam Input już steruje myszą.

Kursorem steruje jeden pad Xbox albo PlayStation. Po otwarciu menu lub ponownym połączeniu pada zwolnij przyciski i drążki. W sesji Steam przycisk PS / Guide pozostaje dla Steama. Console Mode korzysta z osobno skonfigurowanego skrótu sesji.

Potok lokalny kompilacji ze źródeł ma nazwę `ConsoleMode.Control.<SID>.<SessionId>`. Podaj SID właściwego użytkownika Windows i identyfikator sesji aplikacji. Usługi muszą wskazać tę sesję jawnie. Polecenia zmieniające stan zwracają `session_inactive`, gdy sesja jest zablokowana lub odłączona. Dane wersji portable ze źródeł trafiają do `ConsoleMode_Data/users/<SID>`. Oryginały pozostają zachowane, a migracja importuje tylko pliki należące do tego użytkownika Windows.

Osobny, opcjonalny [moduł logowania padem](../tools/ConsoleMode.ControllerAccess/README.md) przeszedł próbę logowania hasłem i odblokowania PIN-em w izolowanej VM Windows. Gałka i przytrzymany krzyżak poruszają kursorem, A / ✕ klika, Menu / Options otwiera klawiaturę Windows, B / ○ wraca. Główna aplikacja nie instaluje modułu. Natywne USB/Bluetooth przed logowaniem i inne zestawy sprzętu nadal wymagają [prób ręcznych](TESTING.md).

Jeżeli folder portable nie pozwala ustawić prywatnych uprawnień, kompilacja ze źródeł używa osobnego folderu danej kopii w `%LOCALAPPDATA%/ConsoleModePortable`. Aplikacja pokazuje rzeczywisty folder danych. Oryginały w folderze współdzielonym nie są usuwane.


**Gesty przycisku PS / Guide.** Naciśnij raz: Steam Big Picture na pulpicie lub nakładka Steam w grze. Naciśnij dwa razy: główne okno Console Mode. Przytrzymaj 5 sekund: nakładka Console Mode. Kombinacje przycisków zachowują swoje działania.

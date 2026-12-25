# Optymalizacja nowej wersji w Rust: raport

Stan na 25.12.2026, gałąź `claude/project-thread-lbsavn`, [PR #6](https://github.com/SENTII1337/consolemode/pull/6).
Porównanie: commit `31fab42` (przed) i `9e59f4d` (po).
[Wszystkie zmiany](https://github.com/SENTII1337/consolemode/compare/31fab42...9e59f4d).

## Najważniejsze

- Program w tle prawie się nie budzi: w zasobniku 0,1–0,2 raza na sekundę zamiast 4,7, w grze 0,5 zamiast 6,1–6,3.
- Po zamknięciu okna oddaje kartę graficzną i pamięć: zostaje ok. 14 MB zamiast 65 MB.
- Pulpit wraca także po zabiciu programu, zaniku prądu, błędzie wewnętrznym i zamknięciu Windows w środku sesji. Tak było w Wine i na udawanym komputerze.
- Program jest mniejszy o 14% (25,3 zamiast 29,6 MB).
- Doszły 293 testy, na początku nie było żadnego. Testy i przegląd kodu wykryły kilkanaście błędów, opisanych niżej i poprawionych.
- Wejście w tryb konsoli i powrót trwają tyle, co przedtem. Skróciło się czekanie, gdy ekran się spóźnia albo Windows odmawia.

**Nic z tego nie było jeszcze sprawdzone na prawdziwym komputerze z telewizorem i padem.** Pomiary pochodzą
z serwera z Windows 11 bez karty graficznej, pada i TV oraz z Wine, a sesje z odmowami, awariami
i odłączonym TV przechodziły w testach na udawanym komputerze.

## Cele z opisu

| Cel | Stan |
| --- | --- |
| CPU w tle poniżej 0,1% | spełniony na serwerze z Windows, bez pada |
| Pamięć w tle poniżej 20 MB | przydzielona 13 MB, prywatna 6,5 MB; zbiór roboczy razem z bibliotekami Windows ma 37 MB |
| Pamięć nie rośnie z czasem | nie rosła przez osiem sesji na Windows, w Wine ustaliła się w ciągu 60 |
| Karta graficzna bezczynna w tle | program ją zwalnia; użycia GPU nie zmierzono, bo serwer jej nie ma |
| Brak wpływu na gry | **nie zmierzono**, potrzebny jest prawdziwy PC |

## Pomiary

### Serwer GitHub z Windows 11

Maszyna wirtualna, kompilacja MSVC. Obie wersje mierzone na zmianę, po dwie rundy, w jednym przebiegu.
W komórkach są wyniki obu rund.

| | Przed | Po |
| --- | --- | --- |
| Budzenia na sekundę, zasobnik | 4,7 / 4,7 | 0,1 / 0,2 |
| Budzenia na sekundę, zasobnik po zamknięciu okna | 5,4 / 5,3 | 0,1 / 0,1 |
| Budzenia na sekundę, w grze | 6,1 / 6,3 | 0,5 / 0,5 |
| Budzenia na sekundę, otwarte okno | 7,9 / 8,4 | 3,5 / 3,9 |
| CPU jednego rdzenia, w grze | 0,00 / 0,05% | 0,00 / 0,00% |
| CPU jednego rdzenia, zasobnik | 0,00 / 0,05% | 0,00 / 0,00% |
| Pamięć przydzielona, zasobnik | 13,5 / 13,6 MB | 12,8 / 12,9 MB |
| Pamięć przydzielona, zasobnik po zamknięciu okna | 64,8 / 64,8 MB | 14,3 / 14,5 MB |
| Zbiór roboczy, zasobnik po zamknięciu okna | 100 / 102 MB | 47 / 47 MB |
| Pamięć przydzielona, najwięcej przy otwartym oknie | 114 / 113 MB | 103 / 98 MB |
| Start w zasobniku, mediana z 7 | 45,0 / 42,8 ms | 35,3 / 34,3 ms |
| Start z oknem, mediana z 7 | 121 / 107 ms | 109 / 107 ms |
| Okno z zasobnika, pierwszy raz | 20 / 18 ms | 32 / 27 ms |
| Okno z zasobnika, następne razy | 9,4 / 9,4 ms | 9,1 / 9,6 ms |
| Wejście w tryb konsoli, mediana z 8 | 34,1 / 35,2 ms | 36,4 / 35,8 ms |
| Powrót na pulpit, mediana z 8 | 6,7 / 6,4 ms | 7,1 / 7,1 ms |
| Plik programu | 29,6 MB | 25,3 MB |
| Czas budowania | 331 s | 376 s |

Po ośmiu sesjach pod rząd pamięć i liczba uchwytów nie rosną. CPU 0,05% to najmniejsza wartość, jaką da się tak
zmierzyć, czyli jedno tyknięcie zegara w 30 sekund. Wejście jest dłuższe o 1–2 ms,
a powrót o pół milisekundy. To prawdopodobnie koszt strażnika sesji.

„Budzenia” to przełączenia wątków. Strażnik sesji (druga mała kopia programu) dochodzi
tylko na czas sesji: 3,0 MB pamięci przydzielonej, z czego 1,7 MB prywatnej w użyciu.

### Wine na Linuksie, z udawanym padem Xbox

Po 60 sekund bezczynności. Liczby z Wine nie mówią, ile program zużyje na Windows, tylko czy zużywa mniej niż przedtem.

| Stan | Budzenia na sekundę | CPU jednego rdzenia | Pamięć prywatna |
| --- | --- | --- | --- |
| zasobnik | 10,0 → 0,2 | 0,03% → 0,02% | 126 → 78 MB |
| zasobnik, pad podłączony | 265 → 195 | 1,08% → 0,82% | 126 → 78 MB |
| okno | 68 → 65 | 0,50% → 0,52% | 278 → 267 MB |
| okno, pad podłączony | 540 → 307 | 2,10% → 1,52% | 277 → 266 MB |
| gra | 32 → 6 | 0,07% → 0,00% | 212 → 135 MB |
| gra, pad podłączony | 286 → 201 | 1,05% → 0,83% | 213 → 134 MB |

Udawany pad podaje stan bez przerwy, a Wine sprawdza go co kilka milisekund, stąd wysokie wartości z padem.
Ile z tego zostaje na Windows z prawdziwym padem, trzeba zmierzyć na PC.

| Zdarzenie | Przed | Po |
| --- | --- | --- |
| program zauważa grę uruchomioną przez Steam | 1,54 s (najgorzej 2 s) | 0,10–0,16 s |
| koniec launchera kończy sesję | 8,91 s | 8,66 s |
| panel po przytrzymaniu przycisku przez sekundę | 1,49 s | 1,45 s |
| pulpit po zabiciu programu w sesji | nie wracał | 0,50–0,55 s |
| 60 wejść i powrotów pod rząd | nie mierzono | bez błędu; pamięć ustala się po ok. 30, w ostatnich 30 przybyło 0,7 MB |

Koniec launchera ma stałe 8 sekund zwłoki, bo Steam potrafi zamknąć i otworzyć swoje okno na nowo.

Na udawanym komputerze jedna odmowa zmiany ekranu kosztuje 0,4–0,5 s zamiast 2,2–6,0 s.

### Ustawienia kompilacji

Kompilacja MinGW, ten sam kod. Czas budowania przy innych zadaniach w tle, więc orientacyjny.

| Optymalizacja | LTO | Rozmiar | Budowanie | Odczyt obrazu tła |
| --- | --- | --- | --- | --- |
| 3 (poprzednio) | thin | 26,1 MB | 343 s | 101 ms |
| 3 | fat | 24,6 MB | 508 s | 104 ms |
| 2 | thin | 25,3 MB | 302 s | nie mierzono |
| s | thin | 20,9 MB | 249 s | nie mierzono |
| s | fat | 18,8 MB | 329 s | 150 ms |
| 3 | brak, 16 części | 41,7 MB | 260 s | nie mierzono |
| **s, a rysowanie i obrazy 3 (wybrane)** | fat | 20,7 MB | 402 s | 122 ms |

Odczyt obrazu zmierzono osobnym małym programem: mediana z pięciu prób, dla wybranego wariantu z sześciu.

Start w zasobniku, start z oknem, wejście, powrót i praca na jedno naciśnięcie strzałki (ok. 4 ms) nie różniły
się między wariantami bardziej niż dwie rundy tego samego wariantu. Obrazy tła czyta osobny wątek, więc okno na nie nie czeka.
`panic = "abort"` odrzucono, bo wyłączyłby odzyskiwanie po błędzie. `target-cpu=native` i PGO nie są
używane: pierwsze zepsułoby program na innych komputerach, a drugie niewiele by dało, skoro program prawie nie używa procesora.

## Co zmieniono

| Obszar | Zmiana |
| --- | --- |
| Praca w tle | Zdarzenia Windows zamiast odpytywania: okno na pierwszym planie, klucz Steam, koniec procesu, zmiana ekranów i dźwięku. Zostaje rzadkie sprawdzenie co 8 s w sesji, gdyby zdarzenie przepadło. |
| Pady | Jeden wątek. W grze czyta 60 razy na sekundę tylko podczas trzymania przycisku skrótu, inaczej 10 lub 25. Bez pada śpi. Zegar komputera nie jest już ustawiany na 1 ms. |
| Grafika | Urządzenie Direct3D powstaje z pierwszym oknem i znika 5 s po ostatnim. Zastąpione obrazy są zwalniane (każdy launcher zostawiał 15 MB). |
| Przełączanie | Czekanie na zdarzenie lub gotowy stan zamiast stałych przerw 200–400 ms. |
| Odzyskiwanie | Strażnik obok sesji, wpis `ConsoleModeRecovery` w autostarcie na czas sesji, nowy silnik po błędzie wewnętrznym, uporządkowane zamknięcie przy końcu Windows, najwyżej dwie automatyczne próby. |
| Skrót awaryjny | Działa także, gdy okno programu jest zajęte lub zawieszone. |
| Kod `unsafe` | Każdy blok ma opisany powód, pilnuje tego kontrola w CI. |

Zmienione pliki: `crates/cm-core` (reguły i testy), `crates/cm-platform` (Windows), `crates/cm-app`, `crates/cm-ui`,
nowy `crates/cm-measure` (pomiary), `vendor/gpui_platform_windows` (dwie poprawki opisane w jego
`CHANGES-CONSOLE-MODE.md`), `Cargo.toml`, `rustfmt.toml`, `.github/workflows`, `docs/TESTING.md`, `crates/README.md`.
Pierwszy commit ujednolica formatowanie, dlatego lista plików jest długa. Pełną daje odnośnik na górze.

## Poprawione błędy

- Pulpit nie wracał po zabiciu programu, błędzie silnika i zamknięciu Windows w sesji.
- Po jednej odmowie wyłączenia HDR program nigdy więcej go nie używał. Kolory rozszerzone z Windows 11 były brane za HDR.
- Ekran lub wyjście dźwięku, których brakowało przy powrocie, nie były przywracane, gdy wróciły.
- Pad odłączony podczas przeciągania zostawiał wciśnięty lewy przycisk myszy. Pierwsze kliknięcie w trybie myszy przepadało, a zużyty pad na stole blokował pozostałe.
- Nagrywanie skrótu dodawało przyciski, których nikt nie trzymał razem.
- Dziennik i raport słabiej niż 1.7 ukrywały klucze, tokeny i nazwy plików.
- Okno gry mogło zostać pomylone z innym, któremu Windows dał ten sam numer.
- Ikony pulpitu nie wracały na miejsca, gdy program zamknięto zaraz po sesji.
- Odpowiedź telewizora Samsung z powtórzonym polem i adres MAC z plusem były przyjmowane.
- Uszkodzonej historii gry nie dało się wyczyścić, a wpis mógł zginąć przy kasowaniu innego.
- Program uruchomiony w chwili zamykania poprzedniego nie otwierał się.
- Brak karty graficznej przez chwilę, na przykład przy zmianie sterownika, zamrażał okna.

## Zależności

- Usunięto nieużywaną `serde` z `cm-platform`. Nic innego nie okazało się zbędne: z 282 pakietów, które wchodzą do programu, większość przychodzi z GPUI.
- `cargo audit`: zero znanych luk. Dwa pakiety bez opiekuna, `paste` i `ttf-parser`, przychodzą z GPUI.
- Wersje są zapisane w `Cargo.lock`, a GPUI przypięte dokładnie.

## Stan kontroli

| Kontrola | Wynik |
| --- | --- |
| `cargo fmt`, `cargo clippy -D warnings` | bez uwag, na Windows w CI i lokalnie |
| `cargo test --workspace` | 293 testy przechodzą, na Windows w CI i na Linuksie dla `cm-core` |
| `cargo build --release` | przechodzi na Windows (MSVC) i dla MinGW |
| Kontrole wersji C# | bez zmian, przechodzą |

Nie zbudowano instalatora ani nie podpisano programu. Niczego nie opublikowano i nie scalono.

## Czego nie wiadomo

Te rzeczy wymagają prawdziwego Windows ze sprzętem. Lista kroków jest w [docs/TESTING.md](docs/TESTING.md), sekcja „Versão em Rust”.

- Zużycie CPU i budzenia z prawdziwym padem, zwłaszcza po Bluetooth.
- Wpływ na liczbę klatek i płynność gier oraz zgodność z zabezpieczeniami przed oszustami. Sam program niczego do gier nie wstrzykuje. RTSS, jeśli go włączysz, jest osobnym programem i rysuje w grze po swojemu.
- Przełączanie prawdziwych ekranów, HDR, VRR, dźwięk HDMI i Bluetooth, telewizory Samsung i Android TV.
- Big Picture, Playnite, tryb Xbox i sklepy, RTSS, ControlFS i JoyChromium.
- Uśpienie, hibernacja, zanik prądu i przełączanie kont.

Znane ograniczenia, zostawione celowo:

- Sesja zapisuje pliki odzyskiwania z wymuszeniem na dysk do siedmiu razy. Bez tego zanik prądu mógłby zostawić zły układ ekranów.
- Pierwsze otwarcie okna z zasobnika trwa ok. 30 ms zamiast 20 ms, bo karta graficzna jest brana na nowo.
- Zbiór roboczy w zasobniku to 37 MB. Większość to biblioteki Windows, wspólne z innymi programami.
- Wersja C# zostaje, dopóki nowa nie przejdzie prób na sprzęcie.

## Co dalej

1. Zbudować program na PC według [crates/README.md](crates/README.md) i przejść listę z `docs/TESTING.md`, zaczynając od wejścia, powrotu i zabicia programu w sesji.
2. Zmierzyć zużycie z prawdziwym padem: `cm-measure` albo Menedżer zadań przez 10 minut w grze.
3. Dopiero potem decydować o scaleniu PR #6 i instalatorze nowej wersji.

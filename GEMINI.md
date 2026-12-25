# Instrukcja dla Gemini — Console Mode

Zacznij od [wspólnego kontekstu](CONTEXT.md) i najnowszego wpisu w [HANDOFF.md](HANDOFF.md). Dotyczy to również przekazania zadania przez Codex lub Claude. Przed edycją sprawdź stan Git i bieżące zlecenie. Przy równoległej pracy użyj odrębnego drzewa roboczego i uzgodnionego zakresu plików. Po ukończonym etapie dopisz własny wpis do dziennika. Odśwież skrót, gdy zmienił się stan projektu.

Stabilne [wydanie 1.7.5](https://github.com/SENTII1337/consolemode/releases/tag/v1.7.5) ze zmianami z PR #2–#4 zostało opublikowane po scaleniu [PR #5](https://github.com/SENTII1337/consolemode/pull/5). Nie ponawiaj publikacji. Część dalszych sekcji opisuje wcześniejsze etapy logowania i obsługi launcherów.

Zachowaj trzy karty Start, Sesja i System. Zapisane profile i historia są w System → Przy wchodzeniu w tryb konsoli. Użytkownik usunął z zakresu Bibliotekę i widok gier. Wyszukiwanie ustawień jest nad kategoriami. Informacje o pomiarach są w [docs/PERFORMANCE.md](docs/PERFORMANCE.md), a otwarte próby sprzętowe w [docs/TESTING.md](docs/TESTING.md). Użytkownik zakończył testy ręczne. Wznów je dopiero na jego prośbę.

## Zacznij tutaj

1. Przeczytaj [AGENTS.md](AGENTS.md).
2. Przeczytaj najnowszy wpis w [HANDOFF.md](HANDOFF.md). Zawiera ostatnie decyzje, wyniki, znane błędy i dokładną procedurę wznowienia.
3. Sprawdź stan Git i zachowaj istniejące zmiany.

W tej konfiguracji właściwe repozytorium znajduje się w katalogu

    %USERPROFILE%\Desktop\consolemode-main\artifacts\fork-prep\consolemode

Podstawą porównań jest stabilny tag v1.7.5 i commit f58e3c5. Sprawdź bieżącą gałąź przed kontynuacją.

Zewnętrzny folder %USERPROFILE%\Desktop\consolemode-main zawiera starszą kopię aplikacji. Pracuj w powyższym repozytorium.

## Masz dostępne lokalne skille

Skille znajdują się w folderze `.codex/skills` w katalogu domowym użytkownika. Poniższe ścieżki są względne wobec tego folderu. Są instrukcjami w plikach SKILL.md, które możesz czytać bez integracji z Codex. Przeczytaj pełną instrukcję odpowiedniego skilla przed jego zastosowaniem. Informuj użytkownika, z którego korzystasz. Jeśli lokalne skille Codex są niedostępne, odpowiedniki znajdują się w folderze `.claude/skills` w repozytorium z paczką kontekstu. Dostępność narzędzi sprawdź oddzielnie.

| Skill | Kiedy używać | Plik |
| --- | --- | --- |
| consolemode-handoff | Przekazanie między asystentami i lokalny eksport skrótu | `consolemode-handoff/SKILL.md` |
| consolemode-dev | Implementacja, błędy sesji, regresje i lokalizacja | `consolemode-dev/SKILL.md` |
| consolemode-audit | Powiązania ustawień, zapis konfiguracji, dostępność opcji i tłumaczenia | `consolemode-audit/SKILL.md` |
| consolemode-build | Budowanie i sprawdzanie instalatora, przenośnego EXE i ZIP | `consolemode-build/SKILL.md` |
| consolemode-release | Wydania GitHub, kontrola tagu, kanału i pobranych paczek | `consolemode-release/SKILL.md` |
| consolemode-winui | Izolowane testy ustawień, układu, profili, historii i fokusu | `consolemode-winui/SKILL.md` |
| consolemode-perf | Pomiary CPU, RAM, uchwytów i pracy w tle | `consolemode-perf/SKILL.md` |
| consolemode-tv | Samsung, Android TV, HDMI, HDR, VRR i przywracanie ekranów | `consolemode-tv/SKILL.md` |
| consolemode-rtss | Pomocnik RTSS, nakładka FPS i przywracanie limitów | `consolemode-rtss/SKILL.md` |
| consolemode-cleanup | Sprzątanie artefaktów i duplikatów | `consolemode-cleanup/SKILL.md` |

Na początek użyj consolemode-dev oraz consolemode-audit. Użyj consolemode-build przed przygotowaniem paczek. Stosuj pozostałe skille wtedy, gdy dotyczy ich wykonywana praca.

## Wcześniejszy cel techniczny

Logowanie padem przez natywny ekran Windows oraz automatyczne sterowanie launcherami GOG ze Steam Big Picture. Poniższe zadania są do rozważenia po wznowieniu prac przez użytkownika.

Hasło i istniejący PIN sprawdza Windows. Moduł Console Mode pozwala obsłużyć wybór konta i systemową klawiaturę ekranową. Nie zbiera danych logowania.

## Wcześniejsze wyniki prób logowania i launcherów

- Jeden nacisk PS / Guide obsługuje Steam i jego nakładkę w grze. Podwójne naciśnięcie pokazuje główne okno Console Mode, a przytrzymanie przez 5 s otwiera nakładkę Console Mode. `GuideButtonGestures` domyślnie true, z przełącznikiem w System → Pad; szczegóły i ograniczenia są na początku HANDOFF.md. Testy po tym etapie: **2153 Debug i 2153 Release**, WinUI bez ostrzeżeń/błędów, 679 kluczy w siedmiu katalogach. Nie wznawiano zakończonych prób ręcznych i nie podmieniano hostowego EXE.

- Pełne zestawy Debug i Release mają po 2134 zaliczone testy. WinUI x64 buduje się bez ostrzeżeń i błędów; końcowe wyniki po aktualizacji tłumaczeń sprawdź w HANDOFF.md.
- Użytkownik potwierdził logowanie hasłem w VM oraz działanie pada po blokadzie i odblokowanie testowym PIN-em. Klawiatura mieści się na ekranie. Są to próby przez mostek LAB, bez dowodu natywnego USB/Bluetooth przed logowaniem.
- Na prośbę użytkownika krzyżak porusza kursorem płynnie przez cały czas przytrzymania, bez opóźnienia powtarzania. Użytkownik potwierdził właściwą prędkość. Najnowszy podpisany LAB w VM: 8C51BD6A9BF8F3FB7397. VM zapisano, a mostek zatrzymano.
- Oba warianty modułu się kompilują. W normalnej kompilacji potwierdzono brak LabCursor, AddLabInput, RunLabProof i odwołań Windows Forms. Oba manifesty mają uiAccess=true, asInvoker.
- Cyberpunk użytkownika jest wersją Steam, a nie skrótem GOG. Dodano SteamLauncherProfiles dla gier 1091500/292030 i dokładnego wspólnego REDlaunchera użytkownika. Cztery regresje polityki REDlaunchera nie przechodziły przed poprawką; nowe przypadki przeszły. Czytnik rozpoznał rzeczywistą instalację i aktywny profil gry.
- Użytkownik potwierdził sterowanie launcherem i grą, lecz oba odczyty miały LauncherFrames=0. Nie przypisuj działania Console Mode bez potwierdzenia, ponieważ mysz może zapewniać Steam Input. Użytkownik **zakończył na teraz próby ręczne**. Wszystkie automaty zatrzymano, VM jest Saved. Szczegóły dalszej diagnozy są na początku HANDOFF.md.

## Możliwe działania po wznowieniu prac

1. Przeczytaj najnowszy etap HANDOFF.md i końcowy wynik próby Steam. Próby ręczne zostały zakończone przez użytkownika; nie wymagaj kolejnych bez nowego zlecenia. Nie powtarzaj już zaliczonych prób logowania bez powodu.
2. Sprawdź wynik diagnostyki w artifacts/resume-launcher-diagnostic.log i rozstrzygnij, czy automatyczna mysz faktycznie włącza się w REDlauncherze. Izolowany LauncherProbe używa rzeczywistego DLL produkcji, nie uruchamia silnika sesji i nie zmienia konfiguracji hosta. Jego źródła są w artifacts/resume/launcher-probe; ma limit sześciu minut oraz plik stop w katalogu EXE.
3. Dokończ rzeczywisty cykl Steam Big Picture → REDlauncher → gra i powrót; osobny GOG/Galaxy pozostaje do testu. Zachowuj polecenia chmury i modów. Naprawiaj odtworzone błędy z regresjami.
4. Pozostałe próby modułu logowania to drugie konto, rozłączanie, usunięcie i natywne transporty przed logowaniem w osobnej autoryzowanej instalacji testowej. Hasło/PIN w VM były już odebrane; host nadal poza zgodą.
5. Po zmianach uruchom wymagane testy, odpowiednie kompilacje i audyt. Korzystaj z ostatnich wyników, jeśli kod się nie zmienił.
6. Przy zmianach widocznych dla użytkownika aktualizuj README i poradniki we wszystkich językach oraz oba główne dzienniki zmian. Sprawdź odsyłacze.
7. Po każdym ukończonym etapie aktualizuj HANDOFF.md i zapisuj tematyczne commity po angielsku w formacie Conventional Commits.

## Obowiązujące ograniczenia

- **Użytkownik zgodził się na testy logowania WYŁĄCZNIE W VM. Nie instaluj modułu ani zaufanego certyfikatu na hoście.**
- Nie zmieniaj rzeczywistych kont, haseł, PIN-ów ani zabezpieczeń hosta. Nie proś o rzeczywiste hasło lub PIN użytkownika.
- Nie ujawniaj poświadczeń, nie eksportuj kluczy prywatnych i nie dodawaj ich do Git. Używaj tylko fikcyjnych kont testowych opisanych w HANDOFF.md.
- Nie wyłączaj UAC, Hello, BitLocker, weryfikacji podpisów ani systemowych metod logowania.
- Symbol CONTROLLER_ACCESS_LAB, testowy transport i znacznik kursora nie mogą trafić do wersji produkcyjnej.
- Rozróżniaj test mostka Hyper-V od natywnej obsługi USB/Bluetooth przed logowaniem. Nie przedstawiaj jednego jako dowodu drugiego.
- Nie publikuj wydania, nie wysyłaj tagów i nie podmieniaj zainstalowanej aplikacji bez nowego zlecenia.
- Przed zakończeniem zatrzymaj relay i zapisz lub wyłącz VM. Raportuj tylko faktycznie potwierdzone wyniki oraz konkretne pozostałe zadania.

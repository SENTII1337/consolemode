# Instrukcja dla Gemini — Console Mode

Kontynuuj implementację i testy od zapisanego checkpointu. Nie rozpoczynaj planowania od nowa i nie traktuj kompilacji jako dowodu działania sprzętu.

Aktualny etap z 21.12.2026 obejmuje roboczy [PR #4](https://github.com/SENTII1337/consolemode/pull/4) na gałęzi `feat/simplify-navigation-and-game-settings` i bazuje na `55300ed`. Użytkownik usunął z zakresu kartę Biblioteka i widok gier. Zachowaj Start, Sesję i System oraz historię i profile w System → Przy wchodzeniu w tryb konsoli. Nie przywracaj dawnego widoku na podstawie historycznych planów. Sprawdź najnowszy wpis w [HANDOFF.md](HANDOFF.md) i checklistę w [docs/TESTING.md](docs/TESTING.md).

Poprzednim etapem była refaktoryzacja na `perf/controller-polling-refactor`, baza `a01f910`, kod w `35c3ea1`, roboczy [PR #3](https://github.com/SENTII1337/consolemode/pull/3) do gałęzi beta. Usunięto alokacje w wyborze pada i projekcji logowania, dodano cache odczytu VDF z zachowaniem ponawiania dostępności EXE. Testy: **2164 Debug i 2164 Release**, WinUI i trzy kompilacje narzędzi bez ostrzeżeń/błędów. Pomiary funkcji i pełny stan są na początku HANDOFF.md oraz w docs/PERFORMANCE.md. Nowa refaktoryzacja nie została opublikowana jako wydanie i nie aktualizuje hostowej instalacji.

Aktualizacja: **pre-release 1.7.5-beta.1 został opublikowany i zweryfikowany**: https://github.com/SENTII1337/consolemode/releases/tag/v1.7.5-beta.1 . Tag wskazuje `3ae9b64a556221b2f7775cbc5801560b0fd632c0`; komplet czterech załączników i SHA-256 sprawdzono po pobraniu. Gałąź wydania to `release/1.7.5-beta.1`; stan i dowody są na początku HANDOFF.md. Nie publikuj tego tagu ponownie, nie instaluj modułu logowania na hoście i nie wznawiaj zakończonych prób ręcznych bez nowego zlecenia.

## Zacznij tutaj

1. Przeczytaj [AGENTS.md](AGENTS.md).
2. Przeczytaj początkową sekcję CHECKPOINT w [HANDOFF.md](HANDOFF.md). Zawiera ostatnie decyzje, wyniki, znane błędy i dokładną procedurę wznowienia.
3. Sprawdź stan Git i zachowaj istniejące zmiany.

Właściwe repozytorium jest w:

    C:\Users\z\Desktop\consolemode-main\artifacts\fork-prep\consolemode

Gałąź wydania to release/1.7.5-beta.1; wcześniejsza gałąź funkcjonalna to feat/session-controller-launch. Starszy checkpoint implementacji to 2ced269, a obsługa krzyżaka została dodana w 7b8ea18. Aktualny punkt wznowienia jest na początku HANDOFF.md; sprawdź nowsze commity i niezapisane zmiany.

Zewnętrzny folder C:\Users\z\Desktop\consolemode-main zawiera starszą kopię aplikacji. Pracuj w powyższym repozytorium.

## Masz dostępne lokalne skille

Skille znajdują się w C:\Users\z\.codex\skills. Są instrukcjami w plikach SKILL.md, które możesz czytać bez integracji z Codex. Przeczytaj pełną instrukcję odpowiedniego skilla przed jego zastosowaniem. Informuj użytkownika, z którego korzystasz. Narzędzia specyficzne dla Codex nie stają się przez to automatycznie dostępne w Gemini.

| Skill | Kiedy używać | Plik |
| --- | --- | --- |
| consolemode-dev | Implementacja, błędy sesji, regresje i lokalizacja | [SKILL.md](C:/Users/z/.codex/skills/consolemode-dev/SKILL.md) |
| consolemode-audit | Powiązania ustawień, zapis konfiguracji, dostępność opcji i tłumaczenia | [SKILL.md](C:/Users/z/.codex/skills/consolemode-audit/SKILL.md) |
| consolemode-build | Budowanie i sprawdzanie instalatora, przenośnego EXE i ZIP | [SKILL.md](C:/Users/z/.codex/skills/consolemode-build/SKILL.md) |
| consolemode-perf | Pomiary CPU, RAM, uchwytów i pracy w tle | [SKILL.md](C:/Users/z/.codex/skills/consolemode-perf/SKILL.md) |
| consolemode-tv | Samsung, Android TV, HDMI, HDR, VRR i przywracanie ekranów | [SKILL.md](C:/Users/z/.codex/skills/consolemode-tv/SKILL.md) |
| consolemode-rtss | Pomocnik RTSS, nakładka FPS i przywracanie limitów | [SKILL.md](C:/Users/z/.codex/skills/consolemode-rtss/SKILL.md) |
| consolemode-cleanup | Sprzątanie artefaktów i duplikatów | [SKILL.md](C:/Users/z/.codex/skills/consolemode-cleanup/SKILL.md) |

Na początek użyj consolemode-dev oraz consolemode-audit. Użyj consolemode-build przed przygotowaniem paczek. Stosuj pozostałe skille wtedy, gdy dotyczy ich wykonywana praca.

## Cel

Dokończ logowanie padem przez natywny ekran Windows oraz automatyczne sterowanie launcherami GOG uruchamianymi ze Steam Big Picture.

Hasło i istniejący PIN sprawdza Windows. Moduł Console Mode pozwala obsłużyć wybór konta i systemową klawiaturę ekranową. Nie zbiera danych logowania.

## Stan przy przekazaniu

- Najnowsze zlecenie gestów PS / Guide jest zaimplementowane: jeden tap dla Steam (jego nakładka w grze), dwuklik pokazuje główne okno Console Mode, przytrzymanie 5 s otwiera jego nakładkę. `GuideButtonGestures` domyślnie true, z przełącznikiem w System → Pad; szczegóły i ograniczenia są na początku HANDOFF.md. Testy po tym etapie: **2153 Debug i 2153 Release**, WinUI bez ostrzeżeń/błędów, 679 kluczy w siedmiu katalogach. Nie wznawiano zakończonych prób ręcznych i nie podmieniano hostowego EXE.

- Pełne zestawy Debug i Release mają po 2134 zaliczone testy. WinUI x64 buduje się bez ostrzeżeń i błędów; końcowe wyniki po aktualizacji tłumaczeń sprawdź w HANDOFF.md.
- Użytkownik potwierdził logowanie hasłem w VM oraz działanie pada po blokadzie i odblokowanie testowym PIN-em. Klawiatura mieści się na ekranie. Są to próby przez mostek LAB, bez dowodu natywnego USB/Bluetooth przed logowaniem.
- Na prośbę użytkownika krzyżak porusza kursorem płynnie przez cały czas przytrzymania, bez opóźnienia powtarzania. Użytkownik potwierdził właściwą prędkość. Najnowszy podpisany LAB w VM: 8C51BD6A9BF8F3FB7397. VM zapisano, a mostek zatrzymano.
- Oba warianty modułu się kompilują. W normalnej kompilacji potwierdzono brak LabCursor, AddLabInput, RunLabProof i odwołań Windows Forms. Oba manifesty mają uiAccess=true, asInvoker.
- Cyberpunk użytkownika jest wersją Steam, a nie skrótem GOG. Dodano SteamLauncherProfiles dla gier 1091500/292030 i dokładnego wspólnego REDlaunchera użytkownika. Cztery regresje polityki REDlaunchera nie przechodziły przed poprawką; nowe przypadki przeszły. Czytnik rozpoznał rzeczywistą instalację i aktywny profil gry.
- Użytkownik potwierdził sterowanie launcherem i grą, lecz oba odczyty miały LauncherFrames=0. Nie przypisuj działania Console Mode bez potwierdzenia, ponieważ mysz może zapewniać Steam Input. Użytkownik **zakończył na teraz próby ręczne**. Wszystkie automaty zatrzymano, VM jest Saved. Szczegóły dalszej diagnozy są na początku HANDOFF.md.

## Następne działania

1. Przeczytaj najnowszy etap HANDOFF.md i końcowy wynik próby Steam. Próby ręczne zostały zakończone przez użytkownika; nie wymagaj kolejnych bez nowego zlecenia. Nie powtarzaj już zaliczonych prób logowania bez powodu.
2. Sprawdź wynik diagnostyki w artifacts/resume-launcher-diagnostic.log i rozstrzygnij, czy automatyczna mysz faktycznie włącza się w REDlauncherze. Izolowany LauncherProbe używa rzeczywistego DLL produkcji, nie uruchamia silnika sesji i nie zmienia konfiguracji hosta. Jego źródła są w artifacts/resume/launcher-probe; ma limit sześciu minut oraz plik stop w katalogu EXE.
3. Dokończ rzeczywisty cykl Steam Big Picture → REDlauncher → gra i powrót; osobny GOG/Galaxy pozostaje do testu. Zachowuj polecenia chmury i modów. Naprawiaj odtworzone błędy z regresjami.
4. Pozostałe próby modułu logowania to drugie konto, rozłączanie, usunięcie i natywne transporty przed logowaniem w osobnej autoryzowanej instalacji testowej. Hasło/PIN w VM były już odebrane; host nadal poza zgodą.
5. Po zmianach uruchom wymagane testy, odpowiednie kompilacje i audyt. Korzystaj z ostatnich wyników, jeśli kod się nie zmienił.
6. Siedem README, poradników i tekstów pomocy oraz oba changelogi i ROADMAP są aktualizowane w tym etapie. Sprawdź zgodność z ostatecznym wynikiem i odsyłacze.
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

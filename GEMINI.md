# Instrukcja dla Gemini — Console Mode

Kontynuuj implementację i testy od zapisanego checkpointu. Nie rozpoczynaj planowania od nowa i nie traktuj kompilacji jako dowodu działania sprzętu.

## Zacznij tutaj

1. Przeczytaj [AGENTS.md](AGENTS.md).
2. Przeczytaj początkową sekcję CHECKPOINT w [HANDOFF.md](HANDOFF.md). Zawiera ostatnie decyzje, wyniki, znane błędy i dokładną procedurę wznowienia.
3. Sprawdź stan Git i zachowaj istniejące zmiany.

Właściwe repozytorium jest w:

    C:\Users\z\Desktop\consolemode-main\artifacts\fork-prep\consolemode

Gałąź to feat/session-controller-launch. Checkpoint implementacji to 2ced269. Późniejsze commity mogą zawierać aktualizacje instrukcji.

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

- Pełny zestaw Release ma 2116 zaliczonych testów. Najnowszy Debug pozostaje do uruchomienia.
- Moduł w VM uruchamiał się po restarcie jako SYSTEM na Winlogon. Próba systemowa potwierdziła ruch kursora i otwarcie OSK.
- Użytkownik potwierdził kliknięcie, Options i ruch gałką przy klawiaturze.
- Klawiatura wychodziła poza ekran. Poprawka FitKeyboard jest w kodzie, ale nie została jeszcze wdrożona do VM.
- Nie potwierdzono jeszcze wejścia na pulpit hasłem ani odblokowania PIN-em.
- Integracja Steam/GOG jest zaimplementowana, lecz pełny scenariusz z grą nie został odebrany.

## Następne działania

1. Wznów zapisaną VM ConsoleMode-SignIn-c04ed440. Szczegóły dostępu i ścieżki są w HANDOFF.md.
2. Przebuduj wariant LAB modułu, podpisz EXE i DLL istniejącym wydawcą testowym wewnątrz VM oraz wdróż poprawkę dopasowania klawiatury.
3. Uruchom testowy mostek pada. Zweryfikuj aktualny PID okna VMConnect. Sprawdź z użytkownikiem wybór konta, hasło, testowy PIN oraz blokadę/odblokowanie.
4. Dokończ odbiór GOG/REDlauncher ze Steam Big Picture, przechodzenie do gry i powrót. Odtworzone błędy naprawiaj z odpowiednimi regresjami.
5. Uruchom pełne testy Debug/Release, kompilacje obu wariantów modułu, WinUI oraz audyt opcji. Zweryfikuj, że normalna kompilacja nie zawiera kodu LAB.
6. Zaktualizuj oba changelogi, ROADMAP i odpowiednie sekcje dokumentacji wszystkich siedmiu języków zgodnie z faktycznym wynikiem.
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

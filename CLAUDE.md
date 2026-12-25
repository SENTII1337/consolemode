# Console Mode — instrukcja dla Claude Code

@AGENTS.md
@CONTEXT.md

## Początek rozmowy

Odpowiadaj po polsku. Zanim zaproponujesz pracę, sprawdź stan bieżącego katalogu i historię.

```powershell
git rev-parse --show-toplevel
git remote
git status --short --branch
git log -3 --oneline --decorate
Get-Content -LiteralPath HANDOFF.md -Encoding utf8 -TotalCount 12
```

Właściwy katalog zawiera `ConsoleMode.sln`, `src/ConsoleMode` i `tests/ConsoleMode.Tests`. Repozytorium to `SENTII1337/consolemode`. Starsza kopia na pulpicie także ma plik rozwiązania. Pracuj w katalogu Git. Jeśli sklonowano tylko kod wydania, lokalne raporty, najnowsze notatki i skille mogą pochodzić z osobnej paczki.

W czystym klonie tagu `v1.7.5` dziennik opisuje przygotowania do publikacji. Późniejsze potwierdzenie publikacji znajdziesz w `CONTEXT.md`. Nie wyciągaj z wcześniejszego wpisu wniosku, że należy ponownie wysłać tag.

## Współpraca z Codex i Gemini

- `CONTEXT.md` jest krótkim opisem decyzji i zweryfikowanego stanu. `HANDOFF.md` to dziennik od najnowszych wpisów. Czytaj dalsze sekcje tematycznie. Wpisy historyczne mogą opisywać już zakończone działania. Porównaj ich daty i rewizje z Git.
- Gdy użytkownik prosi tylko o przejęcie kontekstu, podaj stan, jedną propozycję dalszej pracy i jej ograniczenia. Zaczekaj na zlecenie zmian. Stare pytania i zgody dotyczą zakończonych etapów.
- Przed edycją sprawdź lokalne zmiany i ustal zakres bieżącego zadania. Przy równoległej pracy użyj odrębnej gałęzi i drzewa roboczego dla drugiego wykonawcy. Nie cofaj cudzych zmian. Przed aktualizacją dziennika odczytaj jego początek ponownie i dopisz własny wpis.
- Po zakończonym etapie zapisz w `HANDOFF.md` datę, autora, gałąź lub rewizję, zmiany, wyniki, ograniczenia i następny krok. Przy zmianie stanu projektu zaktualizuj także `CONTEXT.md`. Zachowaj oddzielnie wcześniejsze lokalne notatki przy tworzeniu commita.
- W tym forku jest siedem języków, w tym polski. Wersja lokalna, kod w gałęzi i opublikowane paczki mogą się różnić. Przed uruchomieniem programu uwzględnij, że druga instancja może przekazać polecenie już działającej aplikacji.

## Narzędzia projektu

Korzystaj z odpowiedniego `.claude/skills/<nazwa>/SKILL.md`. Przed wykonaniem skryptu sprawdź jego parametry i katalog docelowy. W środowisku bez obsługi skilli przeczytaj właściwy plik jako instrukcję.

| Polecenie | Zastosowanie |
| --- | --- |
| `/consolemode-handoff` | Przekazanie pracy, odświeżenie kontekstu i lokalnego eksportu |
| `/consolemode-dev` | Naprawy, logika sesji i regresje |
| `/consolemode-audit` | Powiązania ustawień, zapis i lokalizacja |
| `/consolemode-winui` | Izolowane testy układu, dialogów i fokusu |
| `/consolemode-perf` | Porównanie wydajności i pracy w tle |
| `/consolemode-tv` | Telewizory, HDMI, wybudzanie i odzyskiwanie obrazu |
| `/consolemode-rtss` | RTSS, nakładka i limity FPS |
| `/consolemode-build` | Budowanie lokalnych paczek x64 |
| `/consolemode-release` | Kontrola wydania, aktualizatora i załączników GitHub |
| `/consolemode-cleanup` | Ochrona danych i porządki w wynikach kompilacji |

W samym czacie bez dostępu do plików użyj dostarczonego tekstu jako stanu na podaną datę. Powiedz, których danych nie możesz sprawdzić. Nie deklaruj odczytów, edycji ani testów bez dostępu do projektu.

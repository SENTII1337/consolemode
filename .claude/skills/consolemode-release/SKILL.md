---
name: consolemode-release
description: Przygotowanie publikacji Console Mode w SENTII1337/consolemode i niezależna weryfikacja wydania GitHub, tagu, kanału aktualizacji oraz pobranych paczek x64. Do samej kompilacji służy consolemode-build.
---

# Wydania Console Mode

Przy samej kontroli wydania przejdź od razu do weryfikacji. Zlecenie budowy, weryfikacji lub PR nie oznacza zlecenia publikacji. Publikacja nie obejmuje instalacji na PC ani osobnego modułu logowania.

## Przygotowanie publikacji

- W katalogu z `ConsoleMode.sln` sprawdź `git remote get-url origin`, bieżące zmiany, gałęzie i `git ls-remote --tags origin`. Potwierdź wersję i zakres na podstawie zlecenia. Stabilny tag to `vX.Y.Z`, wersja testowa zawiera przyrostek, np. `-beta.1`. Zestaw wydanie z `ReleaseAsset.AppRepository` i regułami `UpdateChannel`.
- Zgraj `Version`, `InformationalVersion`, numeryczne wersje pliku i zestawu, oba dzienniki zmian (sekcje `## [X.Y.Z]`, numery rzeczywistych PR) i odnośniki w siedmiu README. Zachowaj historię bety. Wygeneruj lokalne paczki według `consolemode-build` w oddzielnym katalogu. Zabezpiecz stare `dist`.
- Uruchom `dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj -c Release` przed każdym pushem. Sprawdź CI i zgodność drzewa docelowego ze sprawdzonym kodem. Na żądanie wydania użyj tylko jednej ścieżki z `.github/workflows/release.yml` – push tagu na sprawdzony commit lub ręczny workflow na main z opcją publish. Jeśli tag już istnieje, sprawdź jego commit, wydanie i trwający workflow przed podjęciem dalszych działań. Nie przestawiaj tagu ani nie zastępuj załączników przy ponowieniu.

## Weryfikacja

Uruchom `.claude/skills/consolemode-release/scripts/verify_release.py` z Pythonem 3.11+ na Windows. Podstaw wersję bez litery v, pełny SHA commita i ścieżki. Skrypt nie publikuje, nie instaluje i nie uruchamia pobranych plików.

    python .claude/skills/consolemode-release/scripts/verify_release.py --version X.Y.Z --dist KATALOG --innounp ŚCIEŻKA_DO_INNOUNP.EXE
    python .claude/skills/consolemode-release/scripts/verify_release.py --version X.Y.Z --dist NOWY_KATALOG --github --commit SHA --latest --download --innounp ŚCIEŻKA_DO_INNOUNP.EXE

Pierwsze wywołanie sprawdza istniejące paczki. Skrypt wymaga `SHA256SUMS.txt`. Dla lokalnego builda zapisz sumy trzech plików tak jak w kroku checksums workflow. Dla plików publicznych zawsze użyj sum pobranych z GitHuba. `--github` porównuje lokalne pliki z metadanymi wydania. `--download` wymaga nowego pustego folderu. `--latest` dotyczy bieżącej wersji stabilnej. Dla bety sprawdź, że latest nadal wskazuje wydanie stabilne. Jeśli masz zaufany lokalny innounp, podaj jego ścieżkę, aby porównać zawartość instalatora i ZIP.

Po publikacji stabilnej sprawdź wybór wydania przez `UpdateService.SelectRelease` w PowerShell 7.4+. Uruchom skrypt z katalogu repozytorium i podaj zaufaną bibliotekę powstałą w lokalnym przebiegu testów. Podstaw wersje bez prefiksu v.

    & .claude/skills/consolemode-release/scripts/Test-ReleaseFeed.ps1 -AssemblyPath ŚCIEŻKA/ConsoleMode.Tests.dll -Version X.Y.Z -From @('POPRZEDNIA_STABILNA','POPRZEDNIA_BETA') -NotesRoot .

Domyślnie skrypt pobiera publiczną listę wydań, a `-FeedPath` pozwala sprawdzić próbkę JSON offline. Test dotyczy chwili wydania, gdy nowsza beta nie jest jeszcze dostępna. Sprawdza oba ustawienia kanału i brak ponownej oferty tej samej wersji. Instalator i przenośny EXE muszą dostać odpowiedni załącznik i skrót. Wersja ZIP korzysta ze strony wydania. Opcja `-NotesRoot` porównuje siedem wersji komunikatu z pierwszym punktem odpowiednich dzienników zmian. Utrzymuj te punkty w granicy 140 znaków. Zachowaj rozróżnienie między testami automatycznymi a otwartymi próbami na sprzęcie.

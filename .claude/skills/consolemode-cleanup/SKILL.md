---
name: consolemode-cleanup
description: Bezpieczne sprzątanie plików roboczych, duplikatów i wyników kompilacji Console Mode na Windows. Nie dotyczy odinstalowania aplikacji.
---

# Console Mode — Porządki

Pracuj w katalogu z ConsoleMode.sln i właściwym repozytorium Git. W układzie z kopią na pulpicie sprawdź też artifacts/fork-prep/consolemode. Potwierdź gałąź i stan zmian.

Zmierz rozmiar i liczbę plików. Zlokalizuj repozytoria, działające kopie aplikacji, zmiany Git i pliki użytkownika. W tym projekcie artifacts może zawierać właściwe repozytorium i materiały trailerów. W bin może leżeć ConsoleMode_Data wraz z konfiguracją, kopiami pulpitu i danymi parowania. Wyklucz takie ścieżki wraz z ich zawartością. Zachowaj dist, archiwa Git, źródła, multimedia i ich lokalne zależności.

Utwórz listę rozpoznanych wyników bin, obj i publish. Pomijaj punkty ponownej analizy, pliki śledzone, zmienione podczas pracy oraz nierozpoznane. Duplikaty potwierdź przez SHA-256 zachowanej kopii. Nie stosuj globalnego git clean ani usuwania całego artifacts.

W jednym procesie PowerShell zweryfikuj pełne ścieżki i granice katalogów przed przeniesieniem. Użyj odwracalnego przeniesienia ze strukturą względną. Gdy Kosz Windows jest niedostępny lub ma za mało miejsca, zachowaj odłożone pliki i wskaż ich położenie. Nie opróżniaj Kosza. Porównaj stan Git, sumy chronionych plików i rozmiar projektu. Osobno opisz zmniejszenie katalogu i faktycznie zwolnione miejsce.

Przed użyciem Kosza sprawdź jego działanie na nowym, bezwartościowym pliku próbnym. Potwierdź obecność tej próby w Koszu, a nie tylko zniknięcie ze ścieżki wejściowej. W tym środowisku FileSystem.DeleteDirectory z SendToRecycleBin zakończyło się bez błędu, ale usunęło pliki trwale. Sama dostępność Shell.Application.NameSpace(10), wolna pojemność i brak wyjątku nie dowodzą odwracalności. Bez potwierdzonej próby pozostaw właściwe pliki w kwarantannie; nie wywołuj na nich żadnego API usuwania.

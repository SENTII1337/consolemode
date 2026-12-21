# Anleitung für Console Mode

Details, die nicht ins [README](../README.de-DE.md) passen.

[English](GUIDE.md) · [Português (Brasil)](GUIDE.pt-BR.md) · [Español](GUIDE.es-ES.md) · Deutsch · [Français](GUIDE.fr-FR.md) · [Русский](GUIDE.ru-RU.md) · [Polski](GUIDE.pl-PL.md)

## Startseite und Controller-Tastenkombinationen

Auf der **Startseite** beginnt **Jetzt spielen** mit den üblichen Bildschirmprüfungen. **…** öffnet die Sitzungseinstellungen. Den Verbindungstest unter **System → Fernseher** startest du bei Bedarf selbst. Wähle eine Karte aus, um die angezeigte Tastenkombination zu bearbeiten.

In neuen Profilen gilt die Kombination nur während der Sitzung. Nach einem Update wird sie bei unbelegtem Menü einmal angeboten. Eigene Belegungen bleiben erhalten. Unter **System → Controller** kannst du sie ändern oder entfernen. Konflikte werden angezeigt. **Select + X / Create + □** öffnet standardmäßig die Aufgabenansicht.

Deaktiviere nach dem Update **Sitzungsmenü außerhalb des Konsolenmodus**, wenn du das Kürzel nur in Sitzungen verwenden möchtest. Ist PS oder Xbox Guide als Home-Taste belegt, wähle **Aktion der Home-Taste → Konsolensitzung starten**. So startest du die Sitzung vom Desktop aus und die Taste bleibt beim Spielen für Steam frei.

Falls Windows bei gesperrtem PC keine Bildschirme erkannt hat, hole Console Mode in den Vordergrund oder starte die Sitzung erneut über den Infobereich oder den Controller. Die App prüft die leere Liste erneut und behält die Auswahl des Fernsehers bei. In den Einstellungen kannst du die gesamte Liste aktualisieren.

### Controller, Bildschirme und Fernseher einrichten

- Die Schnelleinstellungen prüfen, ob Anzeigemodi und Audioausgänge verfügbar sind. Die aktuelle Liste erscheint beim Öffnen der jeweiligen Option. Prüfe nach dem Trennen eines Fernsehers oder Headsets vor dem Bestätigen, welches Gerät ausgewählt ist.
- Während der Sitzung prüft das Menü RTSS im Hintergrund. Der FPS-Zähler funktioniert ohne `rtss-cli`. Für ein FPS-Limit ist eine geprüfte Kopie dieses Hilfsprogramms erforderlich.
- Für einen kurzen Tastendruck weise Home nur die **PS- oder Xbox-Guide-Taste** zu. Andere Kombinationen musst du gedrückt halten. Auch nach einer Änderung kannst du den kurzen Tastendruck ausschalten und die Taste für die Game Bar wieder freigeben.
- Wenn du **Hier spielen** entfernst, wähle vor dem Start einen Spielbildschirm aus. Beim Aktualisieren bleiben die Rollen der anderen Bildschirme erhalten. Fehlt das Laufwerk mit der portablen Playnite-Version, schließe es wieder an und aktualisiere die Einstellungen oder wähle einen anderen Launcher.
- Im Vollbildmenü von Console Mode kannst du Tastenkombinationen und Sprache ändern. Kehre zum Desktop zurück, bevor du den Bildschirmen neue Rollen zuweist oder den Fernseher testest.
- Samsung und Android TV speichern getrennte Wake-on-LAN-Adressen. Wenn du bereits Android TV nutzt, lass die Samsung-Steuerung im Assistenten deaktiviert, um die Einrichtung beizubehalten.

## Von der Bibliothek ins Spiel

Wähle unter **System → App → Startseite** zwischen **Startseite**, **Bibliothek** und **Nur Favoriten**. Einrichtung und Wiederherstellung haben Vorrang. Direktstart, Start im Infobereich und Tastenkombinationen funktionieren wie bisher.

Um deine Spiele aus dem Infobereich aufzurufen, wähle unter **Aktion der Home-Taste** den Eintrag **Menü von Console Mode öffnen** und nutze die Home-Tastenkombination. Die Tastenkombination für das **Sitzungsmenü** öffnet die Einblendung. Dort wechselst du mit den Schultertasten zwischen Schnelleinstellungen und vollständigem Menü.

1. Öffne die **Bibliothek** mit einer Schultertaste. Die App liest die lokalen Steam-Manifeste, zeigt sechs Spiele pro Seite und hält bis zu 12 Cover im Speicher. Aktualisiere die Liste nach einem Umzug oder einer Deinstallation. Spiele lassen sich auch ohne Cover starten.
2. Mit **Spiel hinzufügen (.exe, .url)** fügst du eine vertrauenswürdige EXE oder eine Verknüpfung von Steam oder [Playnite](https://api.playnite.link/docs/manual/advanced/cmdlineArguments.html) hinzu. Der Import liest die Spiel-ID, ignoriert das Symbol und verwirft zusätzliche Befehle. Nach der Übergabe an Playnite bleibt der Spielstatus unbekannt.
3. **X / □** oder **Strg+F** öffnet die Suche mit Bildschirmtastatur. Unter **System** springt der Fokus zum gewählten Treffer. Markiere Favoriten mit dem Stern oder **☰ / Options** und sortiere nach Name, letzter Aktivität oder Favoriten.
4. Wähle ein Spiel mit **A / ✕** und bestätige bei Bedarf das Bild. Steam braucht manchmal Zeit, um den Start zu bestätigen. Reagiert der Launcher nicht mehr, kehre über das Sitzungsmenü oder den Infobereich zurück.

### Profile und lokaler Spielverlauf

Über das Zahnrad eines Steam-Spiels oder lokalen Programms stellst du je nach Verfügbarkeit Auflösung, Bildwiederholrate, HDR, Audioausgang und RTSS-Limit ein. **Sitzungswert übernehmen** übernimmt den Sitzungswert für dieses Feld. **Zurücksetzen** leert den Entwurf. Speichere ihn für künftige Starts. Öffnet der Launcher einen anderen Prozess, sind eventuell nur Argumente verfügbar. Diese ersetzen beim Start über die Bibliothek die üblichen Programmargumente. Sie stehen im Klartext in den Einstellungen. Gib dort keine Kennwörter oder Schlüssel ein. [Das Steam-Spiel muss die Argumente unterstützen](https://partner.steamgames.com/doc/api/ISteamApps?language=english#GetLaunchCommandLine).

Die Aufzeichnung ist zunächst aus. Aktiviere sie unter **Bibliothek → Spielverlauf** und speichere die Auswahl. Bis zu 100 abgeschlossene Sitzungen bleiben lokal gespeichert. Die App zählt nur bestätigte Spielzeit und zeigt die mittlere CPU- und GPU-Auslastung des Systems, wenn das RTSS-Overlay Messwerte liefert. Beim Abschalten bleiben vorhandene Daten erhalten. Du kannst einzelne oder alle Einträge löschen. Der Steam-Verlauf bleibt erhalten.

### Schnelleinstellungen und Wiederherstellung

- **LB / RB**, **L1 / R1** oder **F2** wechseln zwischen Schnelleinstellungen und vollständigem Sitzungsmenü. Die Fenster findest du im vollständigen Menü. Über das Zahnrad der Bibliothekskachel bearbeitest du das Spielprofil.
- Drücke im Controllertest eine Taste, um das aktive Gerät zu erkennen. Prüfe Konflikte der Tastenkombinationen. Akkustand und Verbindungsart sind teils unbekannt. Lass nach dem erneuten Verbinden die Tasten los, bevor du eine Kombination verwendest.
- Unter **System → Optionale Extras** wählst du mit **Energiesparplan für die Sitzung** vorübergehend einen vorhandenen Windows-Plan. Diese experimentelle Funktion ist standardmäßig aus. Spätere manuelle Änderungen am Plan oder am RTSS-Limit bleiben erhalten.
- **B / ○** oder **Esc** bricht die Vorbereitung ab. Nutze im Notfall **Strg+Alt+Umschalt+R**. Ist die Kombination belegt, wähle **Konfiguration wiederherstellen** im Infobereich. Verbinde fehlende Bildschirme wieder und versuche es erneut. Wähle unter **System → Tastenkombination, Hilfe und Daten** den Eintrag **Diagnose als Textdatei speichern**. Der lokale Bericht enthält bis zu 50 Protokollzeilen. Erkannte Zugangsdaten und Windows-Profilnamen in Pfaden werden ausgeblendet. Prüfe ihn vor der Weitergabe.

## Erst das Menü öffnen, dann auf dem Fernseher spielen

1. Für die Startseite im Vollbild kannst du unter **System → Controller** eine eigene Kombination zuweisen und **Menü von Console Mode öffnen** als Aktion der Home-Taste wählen.
2. Standardmäßig bleibt PS / Xbox Guide während des Spiels für Steam frei. Wenn du die Taste zuweist, kann **Guide button focuses Steam** gleichzeitig Steam öffnen. Wähle bei Konflikten eine andere Kombination.
3. Wähle auf Home **Menü von Console Mode** als Launcher und drücke **Jetzt spielen**. Die App bereitet den Fernseher vor und verschiebt ihr eigenes Menü im Vollbild dorthin, ohne einen externen Launcher zu öffnen.
4. Wähle Steam Big Picture, Playnite, Xbox oder eine eigene App und drücke **Ausgewählten Launcher öffnen**. Nach dem Schließen von Big Picture, Playnite oder der beobachteten App erscheint wieder das Console-Mode-Menü auf dem Fernseher; die Sitzung bleibt aktiv.

**Zurück zum PC** stellt den Desktop und den vorherigen Fensterzustand von Console Mode wieder her. Ein direkt vor **Jetzt spielen** gewählter Steam-, Playnite- oder anderer Launcher startet weiterhin wie bisher direkt; der Menüweg ist optional.

Wenn die Home-Aktion das Menü anzeigen soll und die Tastenkombination eingerichtet ist, bleibt Console Mode beim Schließen des Hauptfensters mit **X** im Infobereich. PS / Xbox kann das Fenster dann erneut öffnen. **Beenden** im Infobereich schließt die App vollständig.

## RDR2 auf dem Fernseher und zurück zum Spiel

Nach Bestätigung des Bildschirms durch Windows passt Console Mode vor dem Launcher-Start Auflösung und Bildwiederholrate in einer vorhandenen, gültigen `system.xml` von RDR2 automatisch an. Das gilt auch beim späteren Spielstart aus Big Picture. Grafikqualität, Renderer und Fenstermodus bleiben erhalten. Bei fehlender oder unlesbarer Datei oder laufendem Spiel startet die Sitzung ohne Anpassung.

Halte **Create + △** oder **View/Select + Y** **1 Sekunde** lang, um das kleine Menü zu öffnen. Lass los und wiederhole die Kombination zum Schließen. **○ / B / Esc** geht eine Ebene zurück und auf der obersten Ebene zum vorherigen Spielfenster, sofern es noch besteht. Die Sitzung läuft weiter.

Die ursprünglichen Werte werden vor dem Schreiben gesichert. Bei Rückkehr oder Wiederherstellung werden nur Felder zurückgesetzt, die noch den übernommenen Wert enthalten. Läuft das Spiel, wartet die Wiederherstellung auch nach einem Neustart auf dessen Ende. Ein Spielprofil kann den Modus später ändern.

Auch das Spiel oder Steam kann die Eingaben empfangen. Bei erkanntem Steam-Overlay im Vordergrund bleibt das Menü geschlossen. Exklusive Eingabe, Pause und Sichtbarkeit im exklusiven Vollbild sind nicht garantiert. Probiere den randlosen Modus oder eine andere Kombination.

Das separate englischsprachige [Toggle-UAC.bat](../build/Toggle-UAC.bat) bleibt ein manuelles Werkzeug mit **Disable UAC**, **Enable UAC** und **Exit**. Es benötigt Administratorrechte und ändert `EnableLUA` für ganz Windows; das Ausschalten verringert den Schutz und erfordert einen manuellen Windows-Neustart. Die optionalen Installereinstellungen verwenden einen eigenen Helfer nur nach ausdrücklicher Auswahl.

## Windows-Benachrichtigungen und optionale Installereinstellungen

**Benachrichtigungen beim Spielen stummschalten** ist in den Systemeinstellungen standardmäßig aktiviert. Auf unterstützten Windows-Versionen beginnt der Ruhemodus erst, nachdem der Spielbildschirm bereit und sein Bild bestätigt ist. Beim Zurückkehren zum PC wird der vorherige Zustand wiederhergestellt; die Wiederherstellung berücksichtigt auch unterbrochene Sitzungen. Ein während der Sitzung manuell gewähltes anderes Benachrichtigungsprofil bleibt erhalten. Windows-Alarme können weiterhin erscheinen.

Der Installer bietet zwei getrennte, nicht vorausgewählte Optionen: Firewall-Zugriffsfragen in privaten/öffentlichen Netzwerken ausblenden und UAC in ganz Windows deaktivieren. Nur ausdrücklich gewählte Optionen benötigen gemeinsam eine Administratorbestätigung. Bei erneuter Installation werden sie nicht übernommen; stille Updates überspringen sie immer. Das Ausblenden der Fragen erhält Firewall und Regeln und gewährt keinen Netzwerkzugriff. UAC auszuschalten verringert den Schutz und erfordert einen manuellen Neustart. Der Installer erzwingt keinen Neustart; eine Deinstallation von Console Mode lässt diese Windows-Einstellungen bestehen.

## Modi und Wiederherstellung

Die Tabelle beschreibt direkte Launcher-Starts. Bei **Menü von Console Mode** kehrt das Schließen eines Launchers zum nativen TV-Menü zurück; **Zurück zum PC** stellt den Desktop wieder her.

| Modus | Beim Beenden |
|------|---------|
| **Steam Big Picture** | Automatische Wiederherstellung (die App bleibt im Infobereich) |
| **Playnite (Vollbild)** | Automatische Wiederherstellung (die App bleibt im Infobereich) |
| **Xbox-Modus** | Manuell: Verwende *Jetzt wiederherstellen*, das Menü im Infobereich oder öffne das Fenster erneut |
| **Eigene App** | Automatische Wiederherstellung, wenn die App (oder der gewählte überwachte Prozess) geschlossen wird |

Wenn mehrere Prozesse infrage kommen, gib den Dateinamen der ausführbaren Spieldatei als zu überwachenden Prozess an. Console Mode verschiebt nur ein eindeutig zugeordnetes Fenster und begrenzt die automatische Suche nach dem gestarteten Programm. Du kannst jederzeit über das Sitzungsmenü oder den Infobereich zurückkehren.

Nach einer Unterbrechung versucht Console Mode beim nächsten Öffnen, auch bei der Windows-Anmeldung, Bildschirme, Ton, RTSS-Einstellungen, Symbole und Mauszeiger wiederherzustellen. Sind die Desktop-Bildschirme nicht bestätigt, schaltet die App den Fernseher weder in den Standby noch auf einen anderen Eingang. Nach zwei automatischen Versuchen bleibt die Sicherung erhalten. Schließe die Geräte wieder an und wähle im Infobereich **Konfiguration wiederherstellen**.

Bei einem dauerhaften Gerätewechsel starte eine Sitzung im Hauptfenster und wähle **Aktuellen Desktop verwenden**. Die App archiviert die bisherigen Dateien im Unterordner `recovery-…` des Datenordners und bittet um Bestätigung des neuen Spielbildschirms. Ein automatischer Start trifft diese Wahl nicht.

Du kannst auch jederzeit über den Infobereich wiederherstellen (*Konfiguration wiederherstellen* / *Fenster anzeigen*). Bei schwarzen Bildschirmen blendest du die Abdeckungen mit **ESC** aus.

Bei der schwarzen Abdeckung prüft die App die Bildschirmanordnung nach der Änderung von Auflösung und HDR erneut. Wenn ein schwarzes Fenster den Spielbildschirm verdecken könnte oder Windows es nicht erstellen kann, bricht Console Mode den Start ab und versucht, den Desktop wiederherzustellen.

Im vollständigen Menü stellt **Zurück zum PC** den Desktop wieder her. **Console Mode beenden** schließt zusätzlich die App. **Y / △** oder **F1** öffnet die Einführung.

Wenn der Fernseher **während einer Sitzung** getrennt wird, öffne das Menü auf dem verbleibenden Bildschirm und kehre zum PC zurück. Schließe für Auflösung und HDR den Spielbildschirm wieder an und öffne das Menü erneut.

Außerhalb einer Sitzung kannst du die Tastenkombination unter **System → Controller** aktivieren oder das Menü über den Infobereich oder `consolemode://menu` öffnen. Die Vorschau erscheint auf dem aktiven Spielbildschirm oder dem Hauptbildschirm. Bild- und Tonänderungen bleiben erhalten. FPS-Optionen erfordern eine Sitzung.

Bei der Rückkehr zum integrierten Menü von Console Mode prüft die App die aktuelle Position des Spielbildschirms. Ist der Fernseher nicht verfügbar, öffnet sich das Sitzungsmenü auf dem Hauptbildschirm, damit du zum Desktop zurückkehren kannst. Schließe den Fernseher wieder an und öffne das Menü erneut, um Auflösung und HDR zu ändern.

Die **Tastenkombination für „Aktive Anwendungen“** macht mit dem Controller, was Win + Tab macht: Sie öffnet die Windows-Ansicht mit allen offenen Fenstern, in einer Sitzung oder außerhalb. Solange sie offen ist, wählen Steuerkreuz oder linker Stick ein Fenster (Halten wiederholt), **A** öffnet es und **B** schließt die Ansicht; die Tastenkombination schließt sie ebenfalls. Sie ist von Anfang an auf **Select + X** gesetzt; ändere oder deaktiviere sie unter **System → Controller → Controller-Tastenkombination für „Aktive Anwendungen“** (auch die Xbox-Taste allein geht, gehalten, wenn sie nicht die Kombination zum Öffnen von Console Mode ist). Die ersten drei Male zeigt ein Hinweis die Tasten, bevor die Ansicht aufgeht, denn über ihr erscheint nichts. Mit einem Xbox-Controller bewegt Windows die Auswahl selbst; mit einem PlayStation-Controller, den Windows dort nicht versteht, übernimmt das Console Mode (schalte **„Aktive Anwendungen“ mit einem PlayStation-Controller bedienen** aus, wenn du DS4Windows oder Steam Input nutzt und sich Eingaben wiederholen).

## Die Oberfläche

Console Mode hat eine einzige Oberfläche, gestaltet wie die einer Konsole: Sie füllt den Bildschirm und funktioniert mit einem Xbox- oder PlayStation-Controller, der Maus oder der Tastatur (klicke auf eine Registerkarte oder nutze Bild auf / Bild ab; Eingabe und Esc wirken wie A und B). Beim ersten Öffnen führt dich eine Tour durch die Registerkarten, die Launcher, die Spielen-Schaltfläche, die Bildschirme, die Schnelleinstellungen und die Controller-Tastenkombinationen; jeder Schritt geht von selbst weiter, sobald Zeit zum Lesen war (der Balken unter der Karte zeigt, wie lange noch), **A** geht sofort weiter, **B** überspringt sie. Um sie erneut zu sehen: **System → App → Tutorial**. Während die App lädt, zeigt sie ein Intro mit dem Logo und einem Startsound; jede Taste überspringt es, ab und zu kommt als Überraschung eines im Stil der Xbox 360 oder der PS4 mit dem Sound der Konsole; unter **System → App** wählst du einen Stil (damit enden die Überraschungen), siehst es sofort an und schaltest das Intro oder nur seinen Sound aus.

Unter **System → Controller** wählst du das Tastenlayout: **Automatisch**, **Xbox** oder **PlayStation**. Vorschau und Tastenbeschriftungen richten sich nach dieser Wahl, die beim Schließen der App gespeichert wird. Das ändert nur die angezeigten Symbole; die Eingaben des Controllers behalten ihre bisherige Belegung.

Die Registerkarte **System** enthält alle Einstellungen, darunter Controller-Tastenkombinationen, Playnite, Fernsehersteuerung, benutzerdefinierte FPS, das Layout des FPS-Zählers, die Argumente der eigenen App, den Diagnosebericht und den Datenordner. Die Werte bleiben auch nach einem Neustart der App erhalten.

Öffne die Aktion, deren Tastenkombination du einrichten willst, wähle **Festlegen** oder **Ändern**, halte die gewünschte Kombination auf einem Controller gedrückt und lass die Tasten los. **Entfernen** deaktiviert diese Tastenkombination. Während der Aufnahme navigieren die Controller-Tasten nicht durch die Oberfläche; mit **Abbrechen** oder **Esc** beendest du die Aufnahme. Außerhalb der Aufnahme verlässt du den Editor mit **B**. Die Felder für Adresse und benutzerdefinierte FPS nehmen Tastatureingaben an.

Bei der Rückkehr aus Big Picture schließt **Steam beim Zurückkehren zum PC in den Infobereich minimieren** das Client-Fenster, während Steam weiterläuft. Ist die Option aus, bleibt der Desktop-Client geöffnet. Steam-Fenster werden nicht angetastet, wenn ein Spiel läuft oder sich sein Zustand nicht prüfen lässt.

Ein Wechsel des Hauptbildschirms kann Windows dazu bringen, die Desktopsymbole neu anzuordnen. **Desktopsymbole wieder an ihren Platz setzen** (standardmäßig an) speichert vor der Sitzung, wo sie liegen, und setzt sie nach der Wiederherstellung wieder dorthin. Ist auf dem Desktop **Symbole automatisch anordnen** aktiv, passiert nichts, weil Windows sie dann selbst anordnet. **Desktopsymbole während der Sitzung ausblenden** (standardmäßig aus) blendet sie aus, solange die Sitzung läuft, für einen aufgeräumten Konsolen-Look, und zeigt sie bei der Rückkehr zum PC wieder an; bereits ausgeblendete Symbole bleiben ausgeblendet, und nach einer unterbrochenen Sitzung erscheinen sie beim nächsten Start wieder.

**Mauszeiger aus dem Weg räumen** (standardmäßig an): Sobald der Launcher auf dem Fernseher erscheint, wandert der Zeiger in die untere rechte Ecke des Spielbildschirms, und einige Sekunden später noch einmal, weil Steam ihn beim Öffnen von Big Picture wieder zentriert. Beim Zurückkehren zum PC kommt er an seine alte Stelle zurück. Den Zeiger ganz auszublenden bleibt eine Option im Sitzungsmenü.

**PC mit dem Controller aufwecken** prüft beim Öffnen der Controller-Einstellungen die von Windows angebotenen Geräte. Wähle ein Gerät und bestätige die Windows-Abfrage. Die App liest den Status erneut. Teste den Energiesparmodus und prüfe `powercfg /lastwake`. Eine leere Ausgabe ist nicht aussagekräftig. TV-Wake-on-LAN, Ruhezustand und Einschalten des PCs sind davon unabhängig.

**Profile pro Spiel** geben jedem Steam-Spiel eine eigene Auflösung, HDR, ein FPS-Limit und eine Audioausgabe. Öffne bei laufendem Spiel das Sitzungsmenü und wähle **Spielprofil → Aktuelle Einstellungen für … speichern**: Gespeichert wird, was der Spielbildschirm in diesem Moment nutzt. Wenn das Spiel das nächste Mal während einer Sitzung startet, wendet Console Mode das Profil an, und beim Schließen kehrt der Bildschirm in den vorherigen Zustand zurück. Das Spiel wird über Steam erkannt, egal ob es aus Big Picture, Playnite oder der Xbox-App gestartet wurde. Die gespeicherten Profile stehen unter System → Beim Starten des Konsolenmodus → **Profile pro Spiel** und lassen sich dort löschen.

Füge ein Spiel außerhalb von Steam über seine `.exe` oder seinen Launcher als **Eigene App** hinzu. Trage etwa beim Epic Games Launcher unter **Zu überwachender Prozess** den Dateinamen des Spiels ein, z. B. `Spiel.exe`. Öffne die Kachel, starte das Spiel und speichere das Profil im Sitzungsmenü. Der Prozess muss eindeutig und für Windows zugänglich sein. Das Profil gehört zum vollständigen Pfad der Spieldatei. Spiele mit derselben Datei teilen ein Profil. Speichere es nach einem Ordnerwechsel erneut. Ein erkanntes Steam-Spiel hat Vorrang. Beim Beenden des Spiels kehrst du zum nativen Menü oder zum PC zurück, auch wenn der Launcher offen bleibt.

Ein Profil stellt nur die darin festgelegten Einstellungen wieder her, deren ursprüngliche Werte verfügbar waren. Bei einem reinen FPS-Profil bleibt etwa eine manuell geänderte Audioausgabe nach Spielende erhalten. Hat das Spiel in dieser Sitzung das erste RTSS-Limit gesetzt, werden beim Beenden die vorherigen globalen Einstellungen des Begrenzers wiederhergestellt.

## Lokale Steuerungs-API

Nach der Ersteinrichtung öffnet `consolemode://menu` die Vorschau auf dem Desktop auch bei geschlossener App. Einrichtung und Wiederherstellungshinweise haben Vorrang. Das Sitzungsmenü ist auch im Infobereich verfügbar. Treffen beim Laden Start und Stopp ein, hat Stopp Vorrang.

`consolemode://`-Links werden abgeschickt, ohne auf eine Antwort zu warten. Werkzeuge, die eine Antwort brauchen, etwa ein Fernsteuerungs-Agent, der als Windows-Dienst läuft, oder ein Stream-Deck-Plugin, das anzeigt, ob der Konsolenmodus aktiv ist, können die Named Pipe `\\.\pipe\ConsoleMode.Control.<SID>.<SessionId>` nutzen, solange die App läuft: Eine JSON-Zeile senden, eine zurückbekommen.

```
→ {"cmd":"status"}          // or "start", "stop", "show"
← {"ok":true,"active":true,"restoring":false,"mode":"xboxMode","version":"1.5.0"}
```

Sende binnen fünf Sekunden eine UTF-8-Zeile mit höchstens 4096 Byte und einem einzigen Feld `cmd`. Die Pipe nimmt bis zu acht lokale Clients gleichzeitig an, nur vom angemeldeten Benutzer und von LocalSystem. `status` liest nur den Zustand aus. `start`, `stop` und `show` führen die üblichen App-Aktionen aus. Bei einem Fehler enthält die Antwort `ok:false` und `error`. Bei `restorePending:true` prüfe die App vor der nächsten Sitzung.

## Ersteinrichtung und Polnisch

Beim ersten interaktiven Öffnen führt ein Assistent durch drei Schritte: Fernseher, Spielbildschirm und Videomodus sowie Launcher mit TV-Test. Der Windows-Desktop wird erst beim Sitzungsstart geändert. Unter **System → App → Ersteinrichtung** kannst du den Assistenten erneut öffnen.

App und Installer bieten **Polski**. Polnisches Windows oder diese Sprachauswahl im Installer wählt es automatisch aus; manuell geht es unter **System → App → Sprache**. Insgesamt stehen sieben Sprachen bereit.

## Fernsehersteuerung

Unter System → **Fernseher** kann die App einen unterstützten Fernseher aufwecken und den HDMI-Eingang des PCs wählen. **Nicht steuern** sendet nichts. Vor dem Aufwecken zu Sitzungsbeginn speichert Console Mode die Bildschirmanordnung und die Standard-Audioausgänge, um Änderungen von Windows beim HDMI-Anschluss rückgängig machen zu können. Schlägt die Vorbereitung eines Samsung-Fernsehers fehl, bricht der Start ab und die Wiederherstellung beginnt. Standardmäßig bleibt der Samsung-Fernseher eingeschaltet. Fehler bei der Android-TV-Steuerung blockieren den Start nicht. Android TV kann nach der Wiederherstellung des Desktops auch einen Befehl ausführen und in den Standby wechseln.

Die meisten PC-Grafikkarten senden kein HDMI-CEC, deshalb verwenden diese Integrationen das lokale Netzwerk. Bild und Ton werden weiterhin über das HDMI-Kabel des PCs übertragen.

### Samsung Tizen (Netzwerk)

Die Integration richtet sich an Samsung-Tizen-Fernseher mit lokaler IP-Remote-Schnittstelle. Suche, Kopplung, Einschalten und HDMI-Befehle wurden an einem **Q77D** geprüft; nicht jedes Tizen-Modell oder jede Firmware wird garantiert unterstützt.

1. Schalte den Fernseher ein und verbinde ihn mit demselben lokalen Netzwerk wie den PC. Aktiviere **Mit Mobilgerät einschalten** und **IP Remote** unter **Einstellungen → Alle Einstellungen → Verbindung → Netzwerk → Experteneinstellungen** (Bezeichnungen können abweichen).
2. Wähle **Samsung Tizen (Netzwerk)** und **Samsung-Fernseher suchen**. Ein einzelner Fernseher wird automatisch ausgewählt; bei mehreren wählst du deinen aus. Die App speichert die IP und die MAC-Adresse der aktiven Netzwerkverbindung. Ethernet und WLAN haben unterschiedliche MAC-Adressen. Du kannst die Adressen auch manuell eingeben. Im Standby antwortet der Fernseher eventuell nicht; ohne Treffer bleiben gespeicherte Daten erhalten. Start oder Test ohne MAC-Adresse lösen ebenfalls die Suche aus.
3. Wähle den angeschlossenen Samsung als **Spielbildschirm**. Bei direkter Verbindung mit **HDMI 1–4** liest die App den Anschluss aus den EDID-Anzeigedaten. Receiver, Adapter, fehlende Daten oder ein anderer ausgewählter Bildschirm können die Erkennung verhindern; die App rät keinen Eingang.
4. Starte den **TV-Test** und erlaube den Zugriff am Fernseher. Die Kopplung wird lokal für den angemeldeten Windows-Benutzer auf diesem PC verschlüsselt gespeichert. Nach dem Kopieren auf einen anderen Benutzer oder PC kann eine erneute Kopplung nötig sein.

Beim nächsten Start sendet die App Wake-on-LAN, fordert über die gespeicherte Kopplung ausdrücklich **Einschalten** an, wartet auf den bestätigten Betriebszustand und wählt und prüft dann den erkannten HDMI-Eingang. Ein gespeicherter HDMI-Wert allein bestätigt das Aufwachen nicht. Der Launcher startet erst, wenn Windows außerdem einen aktiven Videomodus, eine Desktopfläche und den Spielbildschirm als Hauptbildschirm bestätigt. Bei Fehlern wird der Start abgebrochen oder der Schreibtisch wiederhergestellt, falls Bildschirme bereits geändert wurden.

Verschwindet der Fernseher im Standby aus Windows, bleiben der gespeicherte Bildschirm und der gewählte Modus ausgewählt. Bei aktiver Fernsehersteuerung wartet die App beim Einschalten auf dasselbe Gerät. Andernfalls schließe es wieder an und aktualisiere Einstellungen und Geräte oder wähle einen anderen Bildschirm. Windows muss auch einen gespeicherten Modus bestätigen.

Wähle 3840 × 2160 bei 120 Hz nur, wenn Windows und der Fernseher den Modus unterstützen. Mit genauen Treiberdaten sind 59,94 und 60 Hz getrennte Optionen. Bei älteren ganzzahligen Einstellungen für 120 Hz kann ein Messwert von 119 Hz ausreichen. Bleibt die Anzeige bei 60 Hz, scheitert der Test. Bestätige das Bild innerhalb von 15 Sekunden. Sonst versucht die App, die Änderung rückgängig zu machen. Schließe bei ausstehender Wiederherstellung den ursprünglichen Bildschirm wieder an.

Für **nur Aufwecken** lässt du die Samsung-Adresse leer und behältst die MAC-Adresse: Es wird nur Wake-on-LAN gesendet; der Test bestätigt das Senden, nicht die Antwort des Fernsehers. Dieser Modus wählt kein HDMI und schaltet den Fernseher nicht in den Standby. Der Fernseher muss am Strom bleiben. Modelle ohne die nötigen IP-Remote-Befehle können diesen Modus verwenden, wenn sie Wake-on-LAN unterstützen.

Wenn DHCP die TV-Adresse ändert, kann die App erneut suchen und denselben Fernseher anhand seiner gespeicherten Gerätekennung oder aktiven MAC-Adresse finden. Die Kopplung bleibt bei IP-Änderungen erhalten; ein anderer Fernseher wird nicht stillschweigend gewählt. Diese Wiederherstellung muss je Netzwerk und TV-Modell geprüft werden. Gib die private IPv4-Adresse des Fernsehers mit vier durch Punkte getrennten Zahlen ein. Bei mehreren Treffern wähle den Fernseher vor dem nächsten Versuch erneut in den Einstellungen aus.

Wähle für jeden erkannten Fernseher unter **Aufweckversuche per Netzwerk** eine bis fünf Wake-on-LAN-Runden. Unter **Zeitlimit je Schritt für TV und HDMI** wählst du die automatische Wartezeit oder 5–60 Sekunden je Prüfung von Betriebszustand und Eingang. Fehlen EDID-Daten, wähle unter **PC-Eingang an diesem Fernseher** HDMI 1–4. Teste den Fernseher und prüfe den letzten gemeldeten Schritt. Ein gesendetes Paket allein bestätigt kein Bild.

**Standby nach bestätigtem Aufwecken** ist experimentell und standardmäßig aus. Der Fernseher muss den ausgeschalteten Zustand melden, den Einschaltbefehl dieser Sitzung bestätigen, den eingeschalteten Zustand melden und HDMI bestätigen. Nach der Wiederherstellung des Desktops auf einem anderen Bildschirm prüft die App erneut Identität, Zertifikat und Eingang. Bei einem Test, reinem Wake-on-LAN, einem bereits eingeschalteten Gerät, einer anderen Quelle oder der Wiederherstellung nach einer Unterbrechung bleibt der Fernseher an. Prüfe die Unterstützung mit der Firmware deines Q77D.

### Google TV / Android TV

TCL, Sony, Hisense, Philips und andere Fernseher mit Google TV oder Android TV, über ADB (das Android-Debugging-Protokoll). Auf dem PC musst du nichts installieren.

1. Auf dem Fernseher: **Einstellungen → System → Info** (About), drücke 7-mal auf **Android TV OS-Build**, um die Entwickleroptionen freizuschalten.
2. **Einstellungen → System → Entwickleroptionen**: Schalte **USB-Debugging** ein (bei manchen Fernsehern **Netzwerk-Debugging** / **ADB über Netzwerk**).
3. Wähle in Console Mode *Google TV / Android TV (Netzwerk)*, gib die IP-Adresse des Fernsehers ein (Einstellungen → Netzwerk auf dem Fernseher; reserviere sie im Router) und den HDMI-Eingang, den der PC nutzt.
4. Drücke **Jetzt testen**. Der Fernseher fragt „USB-Debugging zulassen?“ (Allow debugging from this computer?): Setze das Häkchen bei **Von diesem Computer immer zulassen** (Always allow) und drücke **Zulassen** (Allow).

Der ADB-Schlüssel des PCs wird verschlüsselt für deinen Windows-Benutzer gespeichert (DPAPI), daher fragt der Fernseher nur einmal. Wird der Datenordner zu einem anderen Windows-Benutzer oder PC kopiert, lässt sich der Schlüssel dort nicht lesen: Die App erstellt einen neuen und der Fernseher fragt erneut „USB-Debugging zulassen?“.

Zum Aufwecken sendet die App die Android-Aufwecktaste und danach die Taste **HDMI 1-4**. Wenn dein Fernseher diese Taste ignoriert, trage unter **Eingangsbefehl** einen beliebigen Android-Shell-Befehl ein, der den Eingang des PCs öffnet. Wenn der Fernseher im Standby aus dem Netzwerk verschwindet, trage seine **MAC-Adresse** ein, damit die App zuerst Wake-on-LAN sendet (die Option „Über Netzwerk einschalten“ / „Über WLAN einschalten“ (Wake on network / Wake on Wi-Fi) des Fernsehers muss an sein).

Wenn der Schreibtisch zurückkommt, geht zuerst der **Befehl bei der Rückkehr zum PC** (optional) an den Fernseher, zum Beispiel `input keyevent 3` für seinen Startbildschirm oder der Befehl eines anderen Eingangs; danach der Standby, falls eingeschaltet.

„Kabelloses Debugging“ (Wireless debugging) mit Kopplungscode (Android-11-Smartphones und neuer) ist ein anderes, per TLS geschütztes Protokoll und wird nicht unterstützt: Verwende USB- oder Netzwerk-Debugging.

## Optionale Extras

Aktiviere **System → Optionale Extras → Ressourcensparmodus**, um die Cover der Startseite, das eigene Hintergrundbild und die Kachelsymbole freizugeben, wenn das Hauptfenster während einer Sitzung den Fokus verliert. Bei der Rückkehr werden die Bilder neu geladen. Nach der ersten Sekunde werden Hardwaredaten im Overlay alle 3 s aktualisiert. Der Akkustand wird beim Spielen jede Minute und bei geöffnetem Menü alle 30 s geprüft. FPS, Framezeit und Controller-Kürzel behalten ihren gewohnten Takt. Die Option ist standardmäßig aus.

### HDR

Vor einer HDR-Änderung in der Sitzung speichert Console Mode den Ausgangszustand und den Gerätepfad in `hdr_backup.json`. Fehlt der Bildschirm nach einem Absturz, schließe ihn wieder an und wähle **Konfiguration wiederherstellen** im Infobereich. Verwende bei duplizierten Bildschirmen mit derselben Quelle den erweiterten Modus, damit das Gerät eindeutig zugeordnet werden kann.

Aktiviert HDR auf dem Gaming-Bildschirm, solange der Konsolenmodus aktiv ist. Beim Beenden wird es wieder ausgeschaltet (oder auf den vorherigen Zustand zurückgesetzt).

### VRR

Wenn Console Mode Windows-VRR aktiviert, speichert die App den vorherigen Zustand zuerst in `vrr_backup.json`. Beim Beenden oder Neustart stellt sie ihn wieder her und behält andere DirectX-Änderungen bei. Bereits aktives VRR bleibt unverändert.

Console Mode kann die Windows-Einstellung zur VRR-Optimierung umschalten. Für beste Ergebnisse aktivierst du VRR / G-SYNC / FreeSync zusätzlich in der **Systemsteuerung deiner Grafikkarte** (NVIDIA oder AMD).

### FPS-Begrenzung (RTSS)

Unter **System → Optionale Extras** kannst du RTSS erkennen lassen oder die Installation über WinGet bestätigen. Schlägt die Installation fehl, kannst du Guru3D öffnen. Wähle nach der manuellen Installation **Erneut prüfen** oder die signierte `RTSS.exe`. Ohne `rtss-cli` funktioniert der FPS-Zähler, aber das FPS-Limit ist deaktiviert.

Wähle vor dem Start **Sitzung → FPS-Begrenzung → Benutzerdefiniert**, gib eine positive ganze Zahl ein und wähle **Speichern**. Bei Abbruch bleibt der bisherige Wert erhalten. Im Spielprofil übernimmt **Sitzungswert übernehmen** die FPS-Grenze der Sitzung. **Keine Begrenzung** schaltet den RTSS-Begrenzer für die Dauer des Spiels aus.

Nach fünf Minuten Wartezeit auf WinGet sind die Einstellungen wieder verfügbar. Schließe die Installation ab oder brich sie ab und wähle **Erneut prüfen**. Solange WinGet läuft, startet die Prüfung keine zweite Installation und bietet keinen weiteren Download an.

Console Mode prüft `rtss-cli` vor der Ausführung. Starte die App neu, damit sie eine beschädigte Kopie aus dem mitgelieferten Paket wiederherstellt. Die vorherige Kopie bleibt mit `.bak-` im Namen im Ordner `tools` erhalten.

Wenn zwei Schreibversuche für die RTSS-Anzeige in Folge fehlschlagen, pausiert Console Mode die CPU- und GPU-Messungen. Die App prüft in Abständen von bis zu zehn Sekunden, ob wieder Platz in der Anzeige ist. Nach einem erfolgreichen Schreibversuch laufen die Messungen automatisch weiter.

Wenn das Limit nicht wiederhergestellt wurde, prüfe RTSS und wähle **Konfiguration wiederherstellen** im Infobereich. Console Mode behält `backup_rtss_fps.json`, bis das Limit und der Ein/Aus-Status bestätigt sind. Beim nächsten Start versucht die App es erneut.

Begrenzt die Bildrate global, solange der Konsolenmodus läuft (praktisch bei einem 60-Hz-Fernseher). Dafür muss RTSS installiert sein und laufen. Beim Beenden wird die vorherige Begrenzung wiederhergestellt.

## Einschränkungen

- Mehrbildschirm-Anordnungen sind sehr unterschiedlich; bei manchen Setups braucht die Wiederherstellung einen zweiten Versuch über den Infobereich
- Der Xbox-Modus erkennt nicht, wann das Vollbild endet: Stelle manuell wieder her
- Die FPS-Begrenzung gilt global (Einschränkung von RTSS), nicht pro Bildschirm
- Der WinUI-3-Build lässt sich derzeit nur unter Windows kompilieren (`net8.0-windows`)

## Fehlerbehebung

### Einstellungen konnten nicht gelesen werden

Ist `config.json` beschädigt, versucht die App, die vorherige Kopie aus `config.json.bak` zu laden. Prüfe und bestätige den Spielbildschirm erneut. Beim nächsten Speichern bleibt die beschädigte Datei als `config.json.invalid-…` erhalten. Sind beide Kopien unbrauchbar, prüfe die Standardwerte vor dem Speichern. Bei einer Dateisperre schließe den anderen Editor und lade die Einstellungen neu. Bei wiederhergestellten Einstellungen öffnet der automatische Start das Hauptfenster zur Prüfung. Prüfe Bildschirm und Launcher. Starte dann manuell oder lade die korrigierte Datei erneut.

Wenn ein anderes Programm die Datei `config.json` ändert oder entfernt, bricht Console Mode den nächsten Speichervorgang ab. Wähle außerhalb einer Sitzung **System → Gaming-Bildschirm → Einstellungen und Geräte aktualisieren**, um die Datei neu einzulesen und Bildschirme, Audioausgänge und Launcher zu prüfen. Die Datei darf höchstens 8 MiB groß sein.

### Die Desktop-Anordnung wurde nicht wiederhergestellt

Öffne das Menü im Infobereich und wähle **Konfiguration wiederherstellen**. Sieht die Anordnung immer noch falsch aus, wähle **Konfiguration wiederherstellen** noch einmal, nachdem Windows die Bildschirmänderung fertig angewendet hat. Du kannst das Fenster auch über den Infobereich wieder öffnen und manuell wiederherstellen.

### Der Ton blieb auf dem vorherigen Ausgang

Prüfe, ob der gewünschte Ausgang in Windows verfügbar ist. Console Mode merkt sich den HDMI-Ausgang bei ausgeschaltetem Fernseher und versucht es während der Sitzung erneut. Die Automatik bevorzugt neu aktivierte Ausgänge. Nach zehn Sekunden kann sie auch einen bereits aktiven Ausgang mit dem Namen des Spielbildschirms verwenden.

Vor dem Aufwecken des Fernsehers speichert Console Mode die Windows-Standardausgänge für Konsole, Multimedia und Anrufe getrennt. Falls ein vorheriges Gerät getrennt wurde, schließe es wieder an und stelle die Konfiguration über das Infobereichssymbol erneut her.

Die automatische Auswahl des TV-Tons überspringt Ausgänge, deren Name auf einen Controller-Lautsprecher hinweist. Um den Ton über einen Controller auszugeben, wähle seinen Audioausgang von Hand aus.

### Der Controller wird erkannt, tut aber nichts (DualSense / DualShock)

Drücke in **Controller testen** Create und dann △ auf demselben Controller. Vergleiche natives HID und XInput. **0x0020** steht für Create/Select und **0x8020** für beide Tasten. Zeigt eine Quelle nur **0x8000**, versuche eine andere Kombination. Starte die App mit `CONSOLEMODE_CONTROLLER_TRACE=1`, um Änderungen beim Zuweisen und Spielen zu protokollieren. Globale Tastenkombinationen pausieren im Test.

### HDR oder VRR hat sich nicht geändert

Prüfe, ob der Gaming-Bildschirm die Funktion unterstützt und ob HDR in Windows aktiviert ist. Für VRR aktivierst du gegebenenfalls zusätzlich G-SYNC oder FreeSync in der Systemsteuerung der Grafikkarte.

## Aus dem Quellcode bauen (Windows)

Siehe den Abschnitt in der englischen Anleitung: [GUIDE.md#build-from-source-windows](GUIDE.md#build-from-source-windows).

Unter Windows erzeugt `build/Publish-ConsoleMode.ps1 -Target All` die Dateien `dist/ConsoleMode-Portable-x64.exe` und `dist/ConsoleMode-Setup-x64.exe` mit allen nötigen Komponenten. Benutzer müssen keine .NET- oder Windows-App-SDK-Laufzeit separat installieren. Die portable EXE entpackt Komponenten beim ersten Start lokal und speichert Einstellungen neben der EXE; der Installer verwendet `%LOCALAPPDATA%\ConsoleMode`. Zum Bauen sind das .NET SDK und Inno Setup nötig; `-DotnetPath` und `-InnoSetupCompiler` können auf lokale Werkzeuge zeigen. Das erzeugt lokale Dateien, kein veröffentlichtes Release. Der Updater prüft den Fork [SENTII1337/consolemode](https://github.com/SENTII1337/consolemode/releases).

Der lokale Build erstellt auch `dist/ConsoleMode-Portable-x64.zip`. Mit `-Target PortableZip` lässt sich allein das ZIP ohne Inno Setup erstellen. Entpacke das gesamte Archiv und starte `ConsoleMode.exe` im Versionsordner. Für Updates öffnet die App die Releases dieses Forks. Beende die Sitzung und die App, entpacke die neue Version in einen eigenen Ordner und kopiere `ConsoleMode_Data` vor dem ersten Start dorthin. Behalte den alten Ordner, bis du deine Einstellungen geprüft hast.

Stabile Versionen bieten Betas und Release Candidates nur an, wenn du Testversionen aktiviert hast. Der Updater prüft die Kennzeichnung auf GitHub und den Versionszusatz. Ältere Installationen mit dem Zusatz Samsung können auf eine neuere stabile Version wechseln.

*Diese Seite ist eine Übersetzung der englischen Anleitung. Wenn etwas abweicht, gilt die englische Version als aktuell.*

## Start und Hintergrundaufgaben

Beim Start im Infobereich lädt Console Mode die Startseite erst, wenn du das Hauptfenster zum ersten Mal öffnest. Das Sitzungsmenü lässt sich unabhängig davon nutzen.

Die Controller-Abfrage verwendet ihre Puffer erneut. Bei der Bildschirmaktualisierung wird die Modusabfrage gemeinsam genutzt und der optionale Cache nur bei Änderungen geschrieben. Hintergrundbilder werden beim ersten Anzeigen des Hauptfensters geladen; die Aufweckfunktion wird beim Öffnen von System → Controller und nach dem Aktivieren geprüft. Abfrageintervalle und Bildschirmwiederherstellung bleiben erhalten. Die Controller-Auswahl verwendet vorbereitete Puffer ohne Zuweisungen bei jeder Abfrage. Wiederholte Suchen nutzen unveränderte Steam-Daten erneut und prüfen fehlende Spieldateien weiterhin.

## Controller, Launcher und Windows-Sitzungen im Quellcode-Build

Importiere unter System eine vorhandene Spielverknüpfung (.lnk). EXE, Argumente und Arbeitsordner werden gespeichert. Eine Galaxy-Verknüpfung behält ihren ursprünglichen Befehl. Prüfe Cloud-Spielstände und Mods je Spiel. Es werden keine Argumente zum Überspringen des Launchers automatisch ergänzt.

Der Schalter für die Controller-Maus gilt nur für den gewählten Launcher, REDlauncher im Spielordner oder die standardmäßige CDPR-Installation des Benutzers. Sobald das Spiel oder ein anderes Fenster den Fokus erhält, pausiert die Eingabe. Die manuelle Maus bleibt im Sitzungsmenü verfügbar.

In einer Konsolensitzung mit Steam Big Picture unterstützt die automatische Maus auch installierte Steam-Ausgaben von Cyberpunk 2077 und The Witcher 3 sowie unterstützte GOG/Galaxy-Verknüpfungen in Steam. Die Option befindet sich unter System → Controller. Nur das aktive Steam-Konto und das laufende Spiel werden gelesen. Deaktiviere sie, wenn Steam Input bereits die Maus steuert.

Ein einzelner Xbox- oder PlayStation-Controller steuert den Zeiger. Lasse nach dem Öffnen des Menüs oder erneutem Verbinden alle Tasten und Sticks los. PS / Guide bleibt in Steam-Sitzungen bei Steam. Console Mode verwendet einen eigenen konfigurierbaren Sitzungskurzbefehl.

Die lokale Pipe im Quellcode-Build heißt `ConsoleMode.Control.<SID>.<SessionId>`. Verwende die Windows-SID des gewünschten Benutzers und die Sitzungs-ID der App. Dienste müssen die Sitzung ausdrücklich angeben. Ändernde Befehle liefern bei gesperrter oder getrennter Sitzung `session_inactive`. Portable Quelldatei-Builds speichern Daten in `ConsoleMode_Data/users/<SID>`. Originaldateien bleiben erhalten. Die Migration importiert nur Dateien des aktuellen Windows-Benutzers.

Die separate optionale [Controller-Anmeldekomponente](../tools/ConsoleMode.ControllerAccess/README.md) hat Passwortanmeldung und PIN-Entsperrung in einer isolierten Windows-VM bestanden. Stick und gehaltenes Steuerkreuz bewegen den Zeiger, A / ✕ klickt, Menu / Options öffnet die Windows-Tastatur und B / ○ geht zurück. Die Haupt-App installiert sie nicht. Natives USB/Bluetooth vor der Anmeldung und andere Geräte benötigen weitere [manuelle Tests](TESTING.md).

Kann der portable Ordner keinen privaten Zugriff erzwingen, verwendet der Quellcode-Build einen Ordner je Kopie unter `%LOCALAPPDATA%/ConsoleModePortable`. Die App zeigt den tatsächlichen Datenordner. Gemeinsame Originaldateien werden nicht gelöscht.


**Gesten der PS-/Guide-Taste.** Einmal drücken: Steam Big Picture auf dem Desktop oder das Steam-Overlay im Spiel. Zweimal drücken: Hauptfenster von Console Mode. 5 Sekunden halten: Console-Mode-Overlay. Tastenkombinationen behalten ihre Aktionen.

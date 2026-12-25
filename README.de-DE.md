# Console Mode — Fork für Samsung Tizen

Dieser Fork von [Console Mode von lippdev](https://github.com/lippdev/consolemode) ergänzt die Suche nach Samsung-Tizen-Fernsehern, bestätigtes Einschalten und die automatische Wahl des HDMI-Eingangs des PCs. Urheberschaft und Lizenz des Originalprojekts bleiben erhalten.

Mach deinen Windows-PC mit einem Klick zur **Spielkonsole**: Der Fernseher wird zum Hauptbildschirm, die anderen Bildschirme gehen aus, der Ton wechselt und deine Spieleoberfläche startet. Beende das Spiel und dein Schreibtisch-Setup kommt von selbst zurück.

[English](README.md) · [Português (Brasil)](README.pt-BR.md) · [Español](README.es-ES.md) · Deutsch · [Français](README.fr-FR.md) · [Русский](README.ru-RU.md) · [Polski](README.pl-PL.md)

![Windows](https://img.shields.io/badge/Windows-10%2F11-blue)
[![Samsung Tizen](https://img.shields.io/badge/Samsung-Tizen-1428A0)](docs/GUIDE.de-DE.md#samsung-tizen-netzwerk)
![License](https://img.shields.io/github/license/SENTII1337/consolemode)

https://github.com/user-attachments/assets/9f244c06-76e5-4ccb-ab66-e637eae900ec

> Starte Spiele über deinen bevorzugten Launcher. Deine Profile und den Spielverlauf findest du unter **System → Beim Starten des Konsolenmodus**.

## Startseite und Controller-Tastenkombinationen

Drücke auf der **Startseite** **A / ✕** auf einem Launcher (oder klicke ihn an), um mit den üblichen Bildschirmprüfungen zu beginnen. Bildschirme und Einstellungen der Sitzung findest du im Tab **Sitzung**. Den Verbindungstest unter **System → Fernseher** startest du bei Bedarf selbst. Die Tastenkombinationen findest du unter **System → Controller**.

## Download

Lade diesen Fork mit Samsung-Tizen-Integration herunter:

- **[Installer-EXE x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Setup-x64.exe)** — speichert Einstellungen unter `%LOCALAPPDATA%\ConsoleMode`.
- **[Portable EXE x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.exe)** — entpackt ihre Komponenten beim ersten Start lokal und speichert Einstellungen in `ConsoleMode_Data` neben der EXE.
- **[Portables ZIP-Archiv x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.zip)** — Entpacke das gesamte Archiv und starte `ConsoleMode.exe`. Aktualisiere dieses Paket manuell.
- [SHA-256-Prüfsummen](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/SHA256SUMS.txt)

Alle drei Pakete enthalten die .NET- und Windows-App-SDK-Laufzeit. Der Updater prüft die [Releases dieses Forks](https://github.com/SENTII1337/consolemode/releases). Der [Quellcode](https://github.com/SENTII1337/consolemode/tree/main) und die [Build-Anleitung für Windows](docs/GUIDE.md#build-from-source-windows) (auf Englisch) sind ebenfalls verfügbar.

Die [Original-Releases von lippdev](https://github.com/lippdev/consolemode/releases/latest) und `winget install lippdev.ConsoleMode` installieren das Originalprojekt ohne diese Fork-Änderungen.

Windows 10 oder 11, dazu [Steam](https://store.steampowered.com/) (Big Picture), [Playnite](https://playnite.link/) oder die Xbox-App. [RTSS](https://www.guru3d.com/files-details/rtss-rivatuner-statistics-server-download.html) ist optional, für die FPS-Begrenzung und die FPS-Anzeige.

Unter **System → Optionale Extras** kannst du RTSS erkennen lassen oder die Installation über WinGet bestätigen.

## Ersteinrichtung und Polnisch

Beim ersten interaktiven Öffnen führt ein Assistent durch drei Schritte: Fernseher, Spielbildschirm und Videomodus sowie Launcher mit TV-Test. Der Windows-Desktop wird erst beim Sitzungsstart geändert. Unter **System → App → Ersteinrichtung** kannst du den Assistenten erneut öffnen.

App und Installer bieten **Polski**. Polnisches Windows oder diese Sprachauswahl im Installer wählt es automatisch aus; manuell geht es unter **System → App → Sprache**. Insgesamt stehen sieben Sprachen bereit.

## Mit dem Controller spielen

- Wechsle mit **LB / RB** oder **L1 / R1** zwischen **Startseite**, **Sitzung** und **System**. Starte dein Spiel im gewählten Launcher. Drücke unter **System** **X / □** oder **Strg+F**, um Einstellungen zu suchen.
- Unter **System → Beim Starten des Konsolenmodus → Profile pro Spiel** kannst du gespeicherte Profile bearbeiten oder löschen. Unter **System → Beim Starten des Konsolenmodus → Spielverlauf** kannst du den lokalen Verlauf aktivieren oder ansehen.
- **LB / RB**, **L1 / R1** oder **F2** wechseln durch die drei Tabs des Sitzungsmenüs: **Schnell** (Lautstärke, Bild, Ton, FPS, Spielprofil), **Fenster** und **Werkzeuge**. Bei der Lautstärke ändern **◀ ▶** den Wert, **A / ✕** schaltet stumm. **Zurück zum PC** steht in jedem Tab unten.
- Die Schnelleinstellungen prüfen, ob Anzeigemodi und Audioausgänge verfügbar sind. Die aktuelle Liste erscheint beim Öffnen der jeweiligen Option. Prüfe nach dem Trennen eines Fernsehers oder Headsets vor dem Bestätigen, welches Gerät ausgewählt ist.
- Bei einem Wechsel zwischen Xbox und PlayStation passen sich die Tastenhinweise an. Die Beschreibung des Akkustands folgt der gewählten Sprache.
- Bestätige ein eigenes FPS-Limit mit **Speichern**. **Keine Begrenzung** im Spielprofil setzt das RTSS-Limit bis zum Spielende aus.
- Brich die Vorbereitung mit **B / ○** oder **Esc** ab. Mit **Strg+Alt+Umschalt+R** (falls verfügbar) oder **Konfiguration wiederherstellen** im Infobereich stellst du den Desktop wieder her.

Die [Anleitung zur Bedienung und Wiederherstellung](docs/GUIDE.de-DE.md) erklärt den lokalen Spielverlauf, den Wechsel des Energiesparplans und den experimentellen Samsung-Standby. Alle drei Optionen sind standardmäßig aus.

## Samsung Tizen

> Samsung und Android TV speichern getrennte Wake-on-LAN-Adressen. Wenn du bereits Android TV nutzt, lass die Samsung-Steuerung im Assistenten deaktiviert, um die Einrichtung beizubehalten.

1. Schalte den Fernseher für die erste Einrichtung ein und verbinde PC und Fernseher mit demselben lokalen Netzwerk. Aktiviere am Fernseher **Mit Mobilgerät einschalten (Power On with Mobile)** und **IP Remote** unter Einstellungen → Alle Einstellungen → Verbindung → Netzwerk → Experteneinstellungen (Bezeichnungen können abweichen).
2. Wähle den angeschlossenen Samsung als **Spielbildschirm** und unter **System → Fernseher** die Option **Samsung Tizen (Netzwerk)**.
3. Starte **Samsung-Fernseher suchen**: IP und MAC-Adresse der aktiven Verbindung werden ausgefüllt. Bei mehreren Treffern wählst du deinen Fernseher aus; die Adressen lassen sich auch manuell eingeben.
4. Starte den **TV-Test** und erlaube den Zugriff am Fernseher. Die Kopplung wird für diesen Windows-Benutzer auf diesem PC verschlüsselt gespeichert, sodass die Erlaubnis normalerweise einmal genügt.

Bei der nächsten Sitzung sendet die App Wake-on-LAN, fordert das Einschalten über IP Remote an, wartet auf die Bestätigung und wählt den erkannten HDMI-Eingang. **Bild und Ton laufen über das HDMI-Kabel; das lokale Netzwerk steuert nur den Fernseher.** Der Anschluss wird bei direkter Verbindung mit HDMI 1–4 aus den EDID-Anzeigedaten gelesen; Receiver, Adapter oder fehlende Daten können die Erkennung verhindern.

Die Unterstützung hängt von den lokalen Funktionen des Modells und seiner Firmware ab. Das Protokoll wurde an einem **Samsung Q77D** geprüft; Suche, Einschalten und HDMI-Wahl sind nicht für jedes Tizen-Modell garantiert. Bei einem Fehler bleiben die Desktop-Bildschirme verfügbar oder werden nach bereits begonnenen Änderungen wiederhergestellt. Unter **System → Fernseher** legst du Weckversuche, Wartezeit und HDMI-Eingang pro Gerät fest. Der experimentelle Standby setzt voraus, dass die Sitzung genau diesen Fernseher geweckt, den Eingang bestätigt und den Desktop auf einem anderen Bildschirm wiederhergestellt hat. [Einrichtung und Grenzen](docs/GUIDE.de-DE.md#fernsehersteuerung).

## So funktioniert es

1. Wähle den Spielbildschirm und lege fest, was mit den übrigen Bildschirmen geschehen soll. Windows übernimmt die Einstellungen beim Sitzungsstart.
2. Wähle auf der **Startseite** einen Launcher oder nutze die Desktop-Verknüpfung mit einem Klick. Beim ersten Mal auf einem neuen Bildschirm fragt der Fernseher „Kannst du diesen Bildschirm sehen?“ und setzt alles von selbst zurück, wenn niemand antwortet.
3. **Zurück zum PC** stellt Bildschirme, Ton und Auflösung wieder her. Ein direkt gestartetes Big Picture oder Playnite stellt sie beim Schließen ebenfalls wieder her; eine Sitzung mit Console-Mode-Menü kehrt stattdessen zum TV-Menü zurück.

Lieber vom Sofa aus? Wenn die App im Infobereich läuft, halte deine Controller-Tastenkombination gedrückt und es geht von dort los.

In neuen Profilen gilt die Kombination nur während der Sitzung. Nach einem Update wird sie bei unbelegtem Menü einmal angeboten. Eigene Belegungen bleiben erhalten. Unter **System → Controller** kannst du sie ändern oder entfernen. Konflikte werden angezeigt. **Select + X / Create + □** öffnet standardmäßig die Aufgabenansicht.

**Gesten der PS-/Guide-Taste.** Ein Druck öffnet Steam Big Picture auf dem Desktop oder das Steam-Overlay im Spiel. Zweimaliges Drücken zeigt das Hauptfenster von Console Mode. Halte die Taste fünf Sekunden lang gedrückt, um das Console-Mode-Overlay zu öffnen. Tastenkombinationen behalten ihre Aktionen. Um der Home-Taste eine andere Aktion zuzuweisen, deaktiviere zuerst **Gesten der PS-/Guide-Taste** unter **System → Controller**.

Deaktiviere nach dem Update **Sitzungsmenü außerhalb des Konsolenmodus**, wenn du das Kürzel nur in Sitzungen verwenden möchtest. Ist PS oder Xbox Guide als Home-Taste belegt, wähle **Aktion der Home-Taste → Konsolensitzung starten**. So startest du die Sitzung vom Desktop aus und die Taste bleibt beim Spielen für Steam frei.

| Controller-Tastenkombination | Funktion | Vorschlag |
|---|---|---|
| Deine Kombination zum **Öffnen** halten | Konsolenmodus aus dem Infobereich starten | **Home** (Xbox / PS) bei deaktivierten Gesten |
| Deine Kombination für das **Menü** halten | Schnellmenü, Lautstärke und Rückkehr zum Spiel | **Select + Y** (Create + △) |
| Deine Kombination für **Zurück zum PC** halten | Zurück zum PC | **Start + Select** (Options + Create) |

Wenn DHCP die TV-Adresse ändert, kann die App erneut suchen und denselben Fernseher anhand seiner gespeicherten Gerätekennung oder aktiven MAC-Adresse finden. Die Kopplung bleibt bei IP-Änderungen erhalten; ein anderer Fernseher wird nicht stillschweigend gewählt. Diese Wiederherstellung muss je Netzwerk und TV-Modell geprüft werden.

## Erst das Menü öffnen, dann auf dem Fernseher spielen

1. Für die Startseite im Vollbild kannst du unter **System → Controller** eine eigene Kombination zuweisen und **Menü von Console Mode öffnen** als Aktion der Home-Taste wählen.
2. Standardmäßig bleibt PS / Xbox Guide während des Spiels für Steam frei. Wenn du die Taste zuweist, kann **Guide button focuses Steam** gleichzeitig Steam öffnen. Wähle bei Konflikten eine andere Kombination.
3. Wähle auf der Startseite **Menü von Console Mode**. Die App bereitet den Fernseher vor und verschiebt ihr eigenes Menü im Vollbild dorthin, ohne einen externen Launcher zu öffnen.
4. Wähle Steam Big Picture, Playnite, Xbox oder eine eigene App und drücke **Ausgewählten Launcher öffnen**. Nach dem Schließen von Big Picture, Playnite oder der beobachteten App erscheint wieder das Console-Mode-Menü auf dem Fernseher; die Sitzung bleibt aktiv.

**Zurück zum PC** stellt den Desktop und den vorherigen Fensterzustand von Console Mode wieder her. Ein direkt gewählter Steam-, Playnite- oder anderer Launcher startet weiterhin wie bisher direkt; der Menüweg ist optional.

Wenn die Home-Aktion das Menü anzeigen soll und die Tastenkombination eingerichtet ist, bleibt Console Mode beim Schließen des Hauptfensters mit **X** im Infobereich. PS / Xbox kann das Fenster dann erneut öffnen. **Beenden** im Infobereich schließt die App vollständig.

## Windows-Benachrichtigungen und optionale Installereinstellungen

**Benachrichtigungen beim Spielen stummschalten** ist in den Systemeinstellungen standardmäßig aktiviert. Auf unterstützten Windows-Versionen beginnt der Ruhemodus erst, nachdem der Spielbildschirm bereit und sein Bild bestätigt ist. Beim Zurückkehren zum PC wird der vorherige Zustand wiederhergestellt; die Wiederherstellung berücksichtigt auch unterbrochene Sitzungen. Ein während der Sitzung manuell gewähltes anderes Benachrichtigungsprofil bleibt erhalten. Windows-Alarme können weiterhin erscheinen.

Der Installer bietet zwei getrennte, nicht vorausgewählte Optionen: Firewall-Zugriffsfragen in privaten/öffentlichen Netzwerken ausblenden und UAC in ganz Windows deaktivieren. Nur ausdrücklich gewählte Optionen benötigen gemeinsam eine Administratorbestätigung. Bei erneuter Installation werden sie nicht übernommen; stille Updates überspringen sie immer. Das Ausblenden der Fragen erhält Firewall und Regeln und gewährt keinen Netzwerkzugriff. UAC auszuschalten verringert den Schutz und erfordert einen manuellen Neustart. Der Installer erzwingt keinen Neustart; eine Deinstallation von Console Mode lässt diese Windows-Einstellungen bestehen.

## Zurück zum Spiel

Halte **Create + △** oder **View/Select + Y** **1 Sekunde** lang, um das kleine Menü zu öffnen. Lass los und wiederhole die Kombination zum Schließen. **○ / B / Esc** geht eine Ebene zurück und auf der obersten Ebene zum vorherigen Spielfenster, sofern es noch besteht. Die Sitzung läuft weiter.

Auch das Spiel oder Steam kann die Eingaben empfangen. Bei erkanntem Steam-Overlay im Vordergrund bleibt das Menü geschlossen. Exklusive Eingabe, Pause und Sichtbarkeit im exklusiven Vollbild sind nicht garantiert. Probiere den randlosen Modus oder eine andere Kombination.

## Zurück zum PC

Drücke in Console Mode **Zurück zum PC (Back to the PC)** oder wähle **Setup wiederherstellen (Restore setup)** im Menü des Symbols neben der Windows-Uhr. Beim Beenden einer direkt gestarteten Steam-Big-Picture- oder Playnite-Sitzung stellt die App Bildschirme, Ton und Auflösung ebenfalls wieder her.

Die Controller-Tastenkombination für die Rückkehr funktioniert erst nach der Einrichtung unter **System → Controller**. Du kannst zum Beispiel **Start + Select** zuweisen und eine Sekunde halten; diese Kombination ist nicht standardmäßig aktiv.

## Funktionen

- Andere Bildschirme ausblenden durch **Trennen**, **schwarze Bildschirme** oder **DDC/CI**, alles mit den Windows-eigenen APIs: Es werden keine Bildschirm- oder Audio-Tools von Drittanbietern mitgeliefert
- **Auflösung und Bildwiederholrate** pro Bildschirm, **HDR**, **VRR** und eine **FPS-Begrenzung** (RTSS) während du spielst
- **FPS-Anzeige** über dem Spiel (RTSS) als Kachel in drei Größen: Nur FPS, Kompakt (CPU-, GPU- und RAM-Auslastung), Detailliert (Taktraten, GPU-Temperatur und Speicher) oder dein eigenes Layout
- **System → Optionale Extras → Ressourcensparmodus** gibt die Bilder der inaktiven Startseite frei und aktualisiert Hardwaredaten alle 3 s. FPS, Framezeit und Controller-Kürzel behalten ihren gewohnten Takt.
- **Spielprofile** für Steam und manuell gewählte Spielprozesse, auch bei einem Start über den Epic Games Launcher. Speichere Auflösung, HDR, FPS-Limit und Audio im Sitzungsmenü.
- Der Ton geht an den Fernseher (oder einen beliebigen Ausgang) und kommt danach zurück
- [Fernsehersteuerung über das Netzwerk](docs/GUIDE.de-DE.md#fernsehersteuerung): Samsung Tizen mit Fernseher-Suche, Einschaltbestätigung und automatischer HDMI-Wahl; Google TV / Android TV mit optionalen Befehlen und Standby bei der Rückkehr zum PC
- Startet **Steam Big Picture**, **Playnite im Vollbild** oder den **Xbox-Modus** und minimiert Steam in den Infobereich, wenn du zum PC zurückkehrst
- **Sitzungsmenü** über dem Spiel: geöffnete Fenster wechseln oder schließen, Lautstärke, Auflösung, Audio, FPS und HDR ändern, den Mauszeiger ausblenden oder mit dem Controller steuern und deine Dateien mit [ControlFS](https://github.com/nextestudios/ControlFS) und das Web mit [JoyChromium](https://github.com/lippdev/joychromium) durchsuchen
- Eine Oberfläche im Stil einer Konsole, gemacht für den Fernseher, die auch mit Maus und Tastatur funktioniert (Vollbild, Xbox- und PlayStation-Controller, Registerkarten mit LB/RB, ein eigenes Hintergrundbild oder deine Steam-Cover als Hintergrund), mit einer geführten Tour beim ersten Öffnen
- Automatisierung mit den Links `consolemode://start` / `stop` / `menu` (Stream Deck, Skripte) und einer [lokalen Steuerungs-API](docs/GUIDE.de-DE.md#lokale-steuerungs-api)
- Englisch, Portugiesisch, Spanisch, Deutsch, Französisch, Russisch und Polnisch

Was in jeder Version neu ist, steht im [CHANGELOG.en-US.md](CHANGELOG.en-US.md) (auf Englisch).

## Mehr

- [Anleitung](docs/GUIDE.de-DE.md): Modi und Wiederherstellung, Steuerungs-API, HDR/VRR/FPS, Fehlerbehebung
- **Feedback:** die Schaltfläche „Feedback senden“ neben den Einstellungen in der App oder [dieses Formular](https://github.com/lippdev/consolemode/issues/new?template=feedback.yml). Ein ⭐ hilft anderen Sofa-Spielern, das Projekt zu finden.
- Die Releases sind noch nicht code-signiert, daher warnen Windows SmartScreen oder ein Virenscanner eventuell beim Download; der Quellcode liegt komplett hier.
- **Beim Übersetzen helfen:** siehe [docs/TRANSLATING.md](docs/TRANSLATING.md).
- Die deutsche Oberfläche wurde von [u/Skinner99](https://www.reddit.com/user/Skinner99/) auf Reddit übersetzt.

[Nur GNU Affero General Public License v3.0](LICENSE) · [Hinweise zu Drittanbietern](THIRD_PARTY_NOTICES.md) · [Richtlinie zur Codesignierung](docs/CODE_SIGNING.md)

*Diese Seite ist eine Übersetzung des englischen README. Wenn etwas abweicht, gilt die englische Version als aktuell.*

## Start und Hintergrundaufgaben

Beim Start im Infobereich lädt Console Mode die Startseite erst, wenn du das Hauptfenster zum ersten Mal öffnest. Das Sitzungsmenü lässt sich unabhängig davon nutzen.

Die Controller-Abfrage verwendet ihre Puffer erneut. Bei der Bildschirmaktualisierung wird die Modusabfrage gemeinsam genutzt und der optionale Cache nur bei Änderungen geschrieben. Hintergrundbilder werden beim ersten Anzeigen des Hauptfensters geladen; die Aufweckfunktion wird beim Öffnen von System → Controller und nach dem Aktivieren geprüft. Abfrageintervalle und Bildschirmwiederherstellung bleiben erhalten. Die Controller-Auswahl verwendet vorbereitete Puffer ohne Zuweisungen bei jeder Abfrage. Wiederholte Suchen nutzen unveränderte Steam-Daten erneut und prüfen fehlende Spieldateien weiterhin.

## Controller und Windows-Anmeldung

In einer Steam-Big-Picture-Sitzung kann Console Mode die Controller-Maus für unterstützte GOG-Verknüpfungen und den REDlauncher der Steam-Versionen von Cyberpunk 2077 und The Witcher 3 aktivieren. Tests der PS-/Guide-Gesten mit physischen Controllern und des Fensterfokus beim Start stehen noch aus.

Die optionale Windows-Anmeldekomponente ist separat erhältlich. Die Anmeldung mit Kennwort und das Entsperren per PIN wurden in einer virtuellen Maschine geprüft. Die Verbindung mit physischen Controllern vor der Anmeldung muss noch getestet werden. Siehe [Anleitung](docs/GUIDE.de-DE.md) und [Komponentenhinweise](tools/ConsoleMode.ControllerAccess/README.md).

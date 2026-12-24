# Console Mode — Windows 10 & 11 · Samsung Tizen · Android TV · Google TV

Turn your Windows PC into a **game console** with one click: focus the TV, turn off the other screens, switch the audio and launch your game UI. Quit the game and your desk comes back on its own.

This fork of [lippdev/consolemode](https://github.com/lippdev/consolemode), based on upstream **1.7.1**, adds Samsung Tizen discovery, confirmed wake-up and automatic selection of the PC's HDMI input.

English · [Português (Brasil)](README.pt-BR.md) · [Español](README.es-ES.md) · [Deutsch](README.de-DE.md) · [Français](README.fr-FR.md) · [Русский](README.ru-RU.md) · [Polski](README.pl-PL.md)

![Windows](https://img.shields.io/badge/Windows-10%2F11-blue)
[![Samsung Tizen](https://img.shields.io/badge/Samsung-Tizen-blue)](docs/GUIDE.md#tv-control)
![License](https://img.shields.io/github/license/SENTII1337/consolemode)

https://github.com/user-attachments/assets/9f244c06-76e5-4ccb-ab66-e637eae900ec

> Use your usual launcher to open games. Your profiles and play history are now in **System → When entering console mode**.

## Home and controller shortcuts

On **Home**, press **A / ✕** on a launcher (or click it) to start with the usual display checks. Screens and settings for the session are on the **Session** tab. Test the TV connection separately under **System → TV**. Opening the app does not run that test. Controller shortcuts are under **System → Controller**.

## Get this fork

**Fork release: [1.7.5](https://github.com/SENTII1337/consolemode/releases/tag/v1.7.5).** Download the x64 package you prefer:

- **[Installer EXE](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Setup-x64.exe)** — installs for the current Windows user; settings stay in `%LOCALAPPDATA%\ConsoleMode`.
- **[Portable EXE](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.exe)** — one EXE; bundled components extract locally on first start, and settings stay in `ConsoleMode_Data` beside the EXE.
- **[Portable ZIP x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.zip)** — Extract the entire folder and run `ConsoleMode.exe`. Update this package manually.
- [SHA-256 checksums](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/SHA256SUMS.txt)

All three packages include the .NET and Windows App SDK runtime components. The built-in updater checks [this fork's releases](https://github.com/SENTII1337/consolemode/releases). The [source branch](https://github.com/SENTII1337/consolemode/tree/main) is also available.

The [original project's releases](https://github.com/lippdev/consolemode/releases/tag/v1.7.1) and `winget install lippdev.ConsoleMode` install the upstream application without these fork changes.

To build the packages yourself, use Windows, the .NET 8 SDK and Inno Setup:

```powershell
.\build\Publish-ConsoleMode.ps1
```

For a portable folder, run `.\build\Publish-ConsoleMode.ps1 -Target PortableZip`. This target only needs the .NET 8 SDK on Windows. Extract the entire ZIP before starting `ConsoleMode.exe`. The [build guide](docs/GUIDE.md#build-from-source-windows) explains how to update the folder and use local compiler paths.

Windows 10 or 11, plus [Steam](https://store.steampowered.com/) (Big Picture), [Playnite](https://playnite.link/) or the Xbox app. [RTSS](https://www.guru3d.com/files-details/rtss-rivatuner-statistics-server-download.html) is optional, for the FPS limit and the FPS counter.

Under **System → Optional extras**, detect RTSS or confirm its installation with WinGet.

## First-run setup and Polish

On the first interactive launch, a three-step wizard helps you choose the TV, game display and display mode, then the launcher and a TV test. Nothing is applied to the Windows display layout until you start a session. You can reopen it from **System → App → First-run setup**.

**Polski** is available throughout the app and installer. Polish Windows or a Polish installer choice selects it automatically; you can also choose it under **System → App → Language**. The language picker includes all seven supported languages.

## Playing with a controller

- Switch between **Home**, **Session** and **System** with **LB / RB** or **L1 / R1**. Launch a game from your chosen launcher. In **System**, press **X / □** or **Ctrl+F** to search settings.
- Edit or delete saved profiles under **System → When entering console mode → Per-game profiles**. To enable or review local play history, open **System → When entering console mode → Play history**.
- **LB / RB**, **L1 / R1** or **F2** move through the session menu's three tabs: **Quick** (volume, screen, sound, FPS, game profile), **Windows** and **Tools**. On the volume, **◀ ▶** change it and **A / ✕** mutes. **Back to the PC** stays at the bottom of every tab.
- Cancel preparation with **B / ○** or **Esc**. To restore the desktop, press **Ctrl+Alt+Shift+R** if available or choose **Restore setup** in the tray.

[Controller guide and recovery](docs/GUIDE.md) covers optional local play history, power plans and experimental Samsung standby. All three are off by default.

## Samsung Tizen setup

> Samsung and Android TV keep separate Wake-on-LAN addresses. If you have already set up Android TV, leave Samsung control unchecked in the wizard to keep using Android TV.

1. Turn the TV on, connect the PC by **HDMI**, and put both devices on the same local network. On the TV, enable **Power On with Mobile** and **IP Remote** in **Settings → All Settings → Connection → Network → Expert Settings** (names may vary).
2. Select the Samsung as your **game display**. In **System → TV**, choose **Samsung Tizen (network)**.
3. Press **Find Samsung TVs**. The app fills in the IP and active MAC address; choose your TV if several are found. Keep the saved addresses for later starts from standby.
4. Press **Test TV** and accept the authorization prompt with the TV remote. Pairing is saved locally, encrypted for your Windows user.
5. Start a session. The app sends Wake-on-LAN, explicitly requests power-on, waits for confirmation, then detects and selects the PC's HDMI input before preparing the Windows displays and launcher.

The local network carries TV control commands; **picture and audio travel over HDMI**. Automatic input detection uses EDID for a direct connection to **HDMI 1–4**. Receivers, adapters or missing display data can prevent detection. Q77D protocol checks confirmed power-on and HDMI selection; compatibility with every Tizen model or firmware is not guaranteed. Failed TV preparation or an unavailable game display stops startup and restores any display changes.

For **wake only**, keep the MAC and leave the Samsung TV address blank. This mode sends a wake signal without confirming the TV's response or selecting HDMI. Under **System → TV**, set wake attempts, confirmation time and an HDMI override per TV. Experimental standby requires proof that this session woke the same TV, selected its input and restored the desktop on another screen. See the [complete TV guide](docs/GUIDE.md#tv-control).

If DHCP changes the TV address, the app can search again and recover the same TV by its saved device identity or active MAC. It keeps the pairing across IP changes and does not silently substitute another TV. This recovery still needs checking on each network and TV model.

## Open the menu first, then play on the TV

1. For optional full-screen Home access, assign a separate shortcut in **System → Controller** and choose **Open Console Mode menu** as the Home button action.
2. By default, PS / Xbox Guide remains available to Steam during play. If you assign it, **Guide button focuses Steam** can bring up Steam too. Choose another combination if both respond.
3. On Home, select **Console Mode menu**. Console Mode prepares the TV and moves its own menu to the TV in full screen; it does not start an external launcher yet.
4. Choose Steam Big Picture, Playnite, Xbox or a custom app and press **Open selected launcher** when ready. Closing Steam Big Picture, Playnite or the watched custom app returns to the Console Mode menu on the TV, keeping the TV session active.

**Back to the PC** restores the desktop setup and returns the Console Mode window from the TV to its previous desktop state. Selecting Steam, Playnite or another launcher directly keeps the original direct-start behavior; this menu-first flow is optional.

With the Home action set to show the menu and its shortcut configured, closing the main window with **X** keeps Console Mode in the tray, so PS / Xbox can reopen it. **Exit** in the tray menu closes the app completely.

## Windows notifications and optional installer settings

**Silence notifications while gaming** is enabled by default in System settings. On supported Windows versions, quiet mode starts only after the game display is ready and its confirmation succeeds. Returning to the PC restores the previous state; recovery also handles interrupted sessions. A different notification profile selected manually during the session is preserved. Windows alarms can still appear.

The installer offers two separate, unchecked choices: hide new-app firewall access prompts on private/public networks, and disable UAC for all of Windows. Only explicitly selected choices request administrator approval, together once. These choices are not remembered for a reinstall and silent updates always skip them. Hiding prompts keeps the firewall and its rules; it does not grant network access. Disabling UAC reduces system protection and requires a manual restart. The installer never forces a restart; uninstalling Console Mode leaves these Windows settings as chosen.

## Returning to the game

Hold **Create + △** or **View/Select + Y** for **1 second** to open the small panel. Release and repeat to close it. **○ / B / Esc** goes back one level, then returns focus to the previous game window if it still exists. The session stays active.

A game or Steam can also see these buttons. Console Mode skips a detected foreground Steam overlay. It cannot guarantee exclusive input, a pause or visibility over exclusive fullscreen. Try borderless mode or change the shortcut.

## Return to the PC

Choose **Back to the PC** in Console Mode, or right-click its tray icon and choose **Restore setup**. Leaving a directly started Steam Big Picture or Playnite fullscreen session also restores the desktop. For a controller shortcut, configure **System → Controller → Controller shortcut to go back to the PC** first (for example **Start + Select**, held for one second); it is not enabled by default.

## How it works

1. Choose your game display and what should happen to the other screens. Windows applies these choices when the session starts.
2. Select a launcher on **Home**, or use the one-click desktop shortcut. The first time on a new screen, the TV asks "Can you see this screen?" and reverts on its own if nobody answers.
3. Use **Back to the PC** to restore screens, audio and resolution. Closing a directly started Big Picture or Playnite also restores them; in Console Mode menu sessions, it returns to the TV menu instead.

Prefer the couch? With the app in the tray, hold your controller shortcut and it starts from there.

New profiles use the panel shortcut only during a session. After an update, an unassigned menu gets a one-time offer. Existing assignments are kept. Set or remove shortcuts in **System → Controller**. Conflicts are shown. **Select + X / Create + □** opens Task View by default.

**PS / Guide button gestures.** Press once for Steam Big Picture on the desktop or Steam’s own overlay in a game. Press twice to show Console Mode. Hold for 5 seconds for the Console Mode overlay. Button combinations keep their configured actions. To assign the button a different Home action, first turn off **PS / Guide button gestures** in **System → Controller**.

After upgrading, turn off **Session menu outside console mode** to limit the shortcut to sessions. If PS or Xbox Guide is assigned to Home, choose **Home button action → Start console session** to start a session from the desktop and leave the button free for Steam during play.

| Controller shortcut | Does | Suggested |
|---|---|---|
| Hold your **open** shortcut | Enter console mode from the tray | **Home** (Xbox / PS) with gestures turned off |
| Hold your **menu** shortcut | Quick panel, volume and return to the game | **Select + Y** (Create + △) |
| Hold your **back to the PC** shortcut | Back to the PC | **Start + Select** (Options + Create) |

## Features

- Hide the other screens by **disconnecting** them, **black overlays** or **DDC/CI**, all with Windows' own APIs: no third-party display or audio tool is bundled
- Per-screen **resolution and refresh rate**, **HDR**, **VRR** and an **FPS limit** (RTSS) while you play
- **FPS counter** over the game (RTSS) on a card in three sizes: FPS only, compact (CPU, GPU and RAM usage), detailed (clocks, GPU temperature and memory) or your own layout
- **System → Optional extras → Low resource mode** releases Home images in the background and refreshes hardware data every 3 s. FPS, frame time and controller shortcuts keep their normal timing.
- Audio goes to the TV (or any output) and comes back afterwards
- [Network TV control](docs/GUIDE.md#tv-control): Samsung Tizen with TV discovery, power confirmation and automatic HDMI selection; Google TV / Android TV with optional commands and standby when returning to the PC
- Launches **Steam Big Picture**, **Playnite fullscreen** or **Xbox** mode, and sends Steam to the tray when you go back to the PC
- **Session menu** over the game: switch or close the open windows, change volume, resolution, audio, FPS and HDR, hide the mouse pointer or drive it with the controller, and browse your files with [ControlFS](https://github.com/nextestudios/ControlFS) and the web with [JoyChromium](https://github.com/lippdev/joychromium)
- A console-style interface made for the TV that also works with the mouse and the keyboard (full screen, Xbox and PlayStation pads, LB/RB tabs, its own wallpaper or your Steam covers as the background), with a guided tour the first time you open it
- **Your own apps** as launchers: any `.exe` (RetroArch, another launcher…) joins the launchers on Home
- **Per-game profiles** for Steam games and explicitly watched custom apps, including games opened through Epic Games Launcher. Save resolution, HDR, FPS limit and audio in the session menu. Controller battery levels are also shown.
- Puts the **desktop icons** and the **mouse pointer** back where they were, can let the controller **wake the PC**, and restores the desk on the next start if a session was cut short
- Automation with `consolemode://start` / `stop` / `menu` links (Stream Deck, scripts) and a [local control API](docs/GUIDE.md#local-control-api)
- English, Portuguese, Spanish, German, French, Russian and Polish

## What's new in 1.7.5

- **Home, Session and System** replace the previous four tabs. Search is above the settings categories. Removing the Library view keeps your game profiles and play history intact.
- **PS / Guide** opens Steam with one press and the main Console Mode window with two. Hold for five seconds to open the Console Mode overlay. A single press in a game stays with Steam.
- **Controller input** reuses buffers and Steam shortcut data. The on-screen keyboard now respects the cursor position and selection.
- **Windows sessions** keep portable profiles separate. Controller shortcuts and mouse input pause when you lock Windows or switch accounts.

[Full release notes](CHANGELOG.en-US.md#175)

## What's new in 1.7.4

- **Quick settings** open faster. Console Mode loads the list of display modes or audio outputs when you select a row. Button hints follow the controller layout, and battery descriptions follow your language.
- **Game profiles** keep custom FPS limits. Choose **No limit** to suspend the RTSS cap for that game. The previous limit returns when the game closes.
- **Display and TV settings** preserve screen roles after a refresh. Samsung and Android TV store separate wake addresses. Portable Playnite stays selected even when its drive is disconnected.
- **Updates** show the version available on your selected channel. Startup and Game Bar switches reflect the state Windows accepted.

[Full release notes](CHANGELOG.en-US.md#174)

## What's new in 1.7.3

- Hold **Create + △** or **View/Select + Y** for one second to open a compact panel over the game. Existing profiles without a shortcut get a one-time offer.
- Save display, audio and FPS settings for the running game from the session menu. Manage profiles and local history in **System**.
- Controller diagnostics distinguish native DualSense input from XInput. Wake settings show which devices Windows can configure.

See the [full changelog](CHANGELOG.en-US.md#173).

## What's new in 1.7.2

- **RTSS setup** — Open **System → Optional extras** to detect or start RivaTuner Statistics Server. If it is missing, confirm installation with WinGet or use the Guru3D link when the package is unavailable.
- **Lower background usage** — Low resource mode releases inactive Home images and polls hardware less often. FPS sampling and controller shortcuts keep their normal timing.
- **Display recovery** — Launchers follow the selected display when Windows renumbers it. If the TV disconnects, open the session menu on a remaining display to restore the desktop.
- **Updates** — Console Mode checks [SENTII1337/consolemode](https://github.com/SENTII1337/consolemode/releases) and rejects redirects of the release feed.

See the [full changelog](CHANGELOG.en-US.md).

## What's new in 1.7.1

- **Google TV and Android TV control is back:** turn on the TV and switch to the PC input when a session starts, then optionally run a command before standby when you return.
- **Hide desktop icons during a session:** the app restores their previous visibility when you return to the PC.
- **Controller improvements:** Windows battery readings for Bluetooth controllers when available, support for HID centre buttons, and more details in **Test controller**.
- **Session fixes:** launcher selection survives tab changes, controller connect-to-start works again from the tray, and TV modes at 59 and 59.94 Hz are handled correctly.

## What's new in 1.7.0

- **One interface, made like a console's:** your launchers in a row with their official logos, the Inter font, the Aurora background, an opening with sound and a guided tour the first time. It works with the controller, the mouse and the keyboard; the Desktop interface lives on in Legacy
- **Your apps on Home:** add any `.exe` with **+**, as many as you like, and take one off from its own tile
- **Per-game profiles:** each Steam game remembers its resolution, HDR, FPS limit and audio, saved from the session menu
- **Session menu anywhere:** the menu shortcut opens it without starting a session, to use the PC from the couch, and a new shortcut opens Windows' Task View
- **JoyChromium in the session menu:** the TV browser you drive with the controller opens over the game and installs from there if it is missing
- **The desk comes back whole:** desktop icons and the mouse pointer return to their places, and if the app or the PC goes down mid-session, the next start restores everything
- **Wake the PC with the controller**, the controller's battery on screen and the same look at any Windows scale, from 1080p to 4K
- **Console Mode Legacy** debuted with 1.7.0 for those who prefer the old interface

## What's new in 1.6

- **Console interface, redesigned:** Home, Session and System tabs on LB/RB, screen tiles, your Steam covers as the background and interface sounds
- **Session menu like Steam's overlay:** full screen over the game, with the open windows in the middle (an Alt + Tab for the controller)
- **File explorer built in:** ControlFS opens from the session menu, and installs from there if it is missing
- **FPS counter** over the game through RTSS, with Compact, Detailed and Custom styles
- **Your shortcuts, your buttons:** pick the controller buttons that open Console Mode, the session menu and the way back to the PC
- **All the project's own code:** displays and audio through Windows' APIs, without the NirSoft tools
- Steam goes to the tray when you go back to the PC, the desk layout comes back exactly as it was (portrait monitors too), and slow Playnite starts no longer end the session


## More

- [Guide](docs/GUIDE.md): modes and restore, control API, HDR/VRR/FPS, troubleshooting, building from source
- **Feedback:** System → Shortcut, help, and data → Send feedback in the app, or [this form](https://github.com/lippdev/consolemode/issues/new?template=feedback.yml). A ⭐ helps other couch gamers find the project.
- **Translations:** fix a line or add your language with the [translation guide](docs/TRANSLATING.md); no Windows needed.
- The releases are not code-signed yet, so Windows SmartScreen or an antivirus may warn about the download; the source is all here.

[GNU Affero General Public License v3.0 only](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md) · [Code signing policy](docs/CODE_SIGNING.md)

## Startup and background work

When Console Mode starts in the system tray, it loads the Home interface the first time you open the main window. You can use the session menu without loading Home.

Controller input reuses its buffers. Display refreshes enumerate supported modes once per monitor and only save changed lists. Home artwork loads when the window opens. Controller wake support is checked when you open **System → Controller** and after you enable it. [Performance checks](docs/PERFORMANCE.md) cover sampling, allocations and the optional low resource mode. Controller selection uses warmed buffers without per-poll allocations. Repeated lookups reuse unchanged Steam shortcut data while still retrying unavailable game executables.

## Controllers and Windows sign-in

In a Steam Big Picture session, Console Mode can turn on the controller mouse for supported GOG shortcuts and REDlauncher in the Steam editions of Cyberpunk 2077 and The Witcher 3. Testing of physical PS / Guide gestures and launcher focus is still in progress.

The optional Windows sign-in component is separate from the downloads above. Password and PIN checks passed in a VM. Physical controller connections before sign-in still need testing. See the [guide](docs/GUIDE.md) and [component notes](tools/ConsoleMode.ControllerAccess/README.md).

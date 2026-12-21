# Console Mode guide

Details that don't fit in the [README](../README.md).

English · [Português (Brasil)](GUIDE.pt-BR.md) · [Español](GUIDE.es-ES.md) · [Deutsch](GUIDE.de-DE.md) · [Français](GUIDE.fr-FR.md) · [Русский](GUIDE.ru-RU.md) · [Polski](GUIDE.pl-PL.md)

## Home and controller shortcuts

On **Home**, select **Play now** to start with the usual display checks. The **…** button opens session settings. Test the TV connection separately under **System → TV**. Opening the app does not run that test. Select a shortcut card to edit the assignment shown.

New profiles use the panel shortcut only during a session. After an update, an unassigned menu gets a one-time offer. Existing assignments are kept. Set or remove shortcuts in **System → Controller**. Conflicts are shown. **Select + X / Create + □** opens Task View by default.

After upgrading, turn off **Session menu outside console mode** to limit the shortcut to sessions. If PS or Xbox Guide is assigned to Home, choose **Home button action → Start console session** to start a session from the desktop and leave the button free for Steam during play.

If Windows reported no displays while the PC was locked, bring Console Mode to the foreground or try starting a session again from the tray or a controller. The app rechecks an empty list on demand and keeps your saved TV selection. You can still refresh the full list in settings.

### Controller, display and TV settings

- The quick menu checks for available display modes and audio outputs. Open a row to see the current list. If you have disconnected the TV or headset, check the selected device before confirming.
- The menu checks RTSS in the background during a session. The FPS counter works without `rtss-cli`. Setting a limit requires a verified copy of that tool.
- To use a short press, assign just **PS / Xbox Guide** to Home. Other shortcuts require a hold. You can still turn short press off after changing the shortcut to restore the Game Bar button.
- If you remove **Play here**, select another game display before starting. Refreshing the list preserves the other display roles. If a portable Playnite drive is missing, reconnect it and refresh or select another launcher.
- In the full-screen Console Mode menu you can edit shortcuts and change the language. Return to the desktop before changing display roles or testing the TV.
- Samsung and Android TV keep separate Wake-on-LAN addresses. If you have already set up Android TV, leave Samsung control unchecked in the wizard to keep using Android TV.

## From the library to a running game

Under **System → App → Opening page**, choose **Home**, **Library** or **Only favorites**. Setup and recovery take priority. Your direct launcher, tray startup and controller shortcuts keep their existing actions.

To browse from the tray, set **Home button action** to **Open Console Mode menu** and use your Home shortcut. The separate **Session menu** shortcut opens the overlay. There, the shoulder buttons switch between quick and full settings.

1. Open **Library** with a shoulder button. The app reads local Steam manifests and displays six games at a time. It keeps up to 12 decoded covers in memory. Refresh after moving or removing a game. Missing artwork doesn't prevent launch.
2. Use **Add game (.exe, .url)** for a trusted executable or a Steam or [Playnite shortcut](https://api.playnite.link/docs/manual/advanced/cmdlineArguments.html). The importer reads the game ID from the shortcut. It ignores icons and rejects custom commands. Playnite handles the request and its game status remains unknown.
3. Press **X / □** or **Ctrl+F** to search with the on-screen keyboard. In **System**, choosing a search result moves focus to the setting. Use the star or **☰ / Options** on a game to mark a favorite. Sort by name, recent activity or favorites.
4. Choose a tile with **A / ✕**. The first launch can ask you to confirm the picture. For Steam, wait for the running state. An unconfirmed launch may still be starting. Use the tray or session menu to return if the launcher stops responding.

### Game settings and local history

Use the gear on a Steam game or local program. Choose **Use session default** for each field you want to leave to the session. **Reset** clears the draft. Save to apply it to future launches. Depending on the target, you can select resolution, refresh rate, HDR, an audio output and an RTSS limit. A launcher that starts a different executable may offer only arguments. Launch arguments apply when starting that title from the library. They replace the program's usual arguments and are stored as plain text. Keep passwords and tokens out of them. [Steam games must support launch arguments](https://partner.steamgames.com/doc/api/ISteamApps?language=english#GetLaunchCommandLine).

Under **Library → Play history**, enable recording and save. Recording starts off. It keeps up to 100 finished sessions on this PC and counts only confirmed intervals. System CPU and GPU averages appear when available from the RTSS overlay. Disabling recording keeps earlier entries. Delete one entry or clear all to remove them. Steam's own history is separate.

### Quick settings and recovery

- **LB / RB**, **L1 / R1** or **F2** switch between quick settings and the full session menu. Use the full menu for windows and the gear on a library tile to edit a game profile.
- In the controller test, press a button to identify the active device and review shortcut conflicts. Some devices report neither battery nor connection type. After reconnecting, release the buttons before using a shortcut.
- Under **System → Optional extras**, **Session power plan** temporarily selects an existing Windows plan. This experimental option is off by default. A later manual choice of plan or RTSS limit takes priority during recovery.
- Cancel preparation with **B / ○** or **Esc**. For an emergency return use **Ctrl+Alt+Shift+R**. If Windows has reserved the shortcut, choose **Restore setup** from the tray. Reconnect missing displays and retry there. Under **System → Shortcut, help, and data** choose **Save diagnostics as a text file** to save a report with up to 50 log lines. Known credentials and Windows profile names in paths are masked. Review the report before sharing. It stays local.

## Open the menu first, then play on the TV

1. For optional full-screen Home access, assign a separate shortcut in **System → Controller** and choose **Open Console Mode menu** as the Home button action.
2. By default, PS / Xbox Guide remains available to Steam during play. If you assign it, **Guide button focuses Steam** can bring up Steam too. Choose another combination if both respond.
3. On Home, choose **Console Mode menu** as the launcher and press **Play now**. Console Mode prepares the TV and moves its own menu to the TV in full screen; it does not start an external launcher yet.
4. Choose Steam Big Picture, Playnite, Xbox or a custom app and press **Open selected launcher** when ready. Closing Steam Big Picture, Playnite or the watched custom app returns to the Console Mode menu on the TV, keeping the TV session active.

**Back to the PC** restores the desktop setup and returns the Console Mode window from the TV to its previous desktop state. Selecting Steam, Playnite or another launcher directly before **Play now** keeps the original direct-start behavior; this menu-first flow is optional.

With the Home action set to show the menu and its shortcut configured, closing the main window with **X** keeps Console Mode in the tray, so PS / Xbox can reopen it. **Exit** in the tray menu closes the app completely.

## RDR2 on the TV and returning to the game

After Windows confirms the game display, Console Mode automatically updates the size and refresh rate in an existing, valid RDR2 `system.xml` before the launcher opens. This includes games started later from Big Picture. Graphics quality, renderer and window mode stay unchanged. A missing or unreadable file or a running game skips the update without stopping the session.

Hold **Create + △** or **View/Select + Y** for **1 second** to open the small panel. Release and repeat to close it. **○ / B / Esc** goes back one level, then returns focus to the previous game window if it still exists. The session stays active.

The original values are backed up before writing. On return or recovery, only fields still set to the applied values are restored. An open game delays recovery until it exits, even across a restart. A later per-game mode override may differ from the initial mode.

A game or Steam can also see these buttons. Console Mode skips a detected foreground Steam overlay. It cannot guarantee exclusive input, a pause or visibility over exclusive fullscreen. Try borderless mode or change the shortcut.

The separate English-language [Toggle-UAC.bat](../build/Toggle-UAC.bat) remains a manual utility with **Disable UAC**, **Enable UAC** and **Exit**. It needs administrator permission and changes `EnableLUA` for all of Windows; disabling it reduces protection and requires a manual Windows restart. The optional installer choices use their own helper only after explicit selection.

## Windows notifications and optional installer settings

**Silence notifications while gaming** is enabled by default in System settings. On supported Windows versions, quiet mode starts only after the game display is ready and its confirmation succeeds. Returning to the PC restores the previous state; recovery also handles interrupted sessions. A different notification profile selected manually during the session is preserved. Windows alarms can still appear.

The installer offers two separate, unchecked choices: hide new-app firewall access prompts on private/public networks, and disable UAC for all of Windows. Only explicitly selected choices request administrator approval, together once. These choices are not remembered for a reinstall and silent updates always skip them. Hiding prompts keeps the firewall and its rules; it does not grant network access. Disabling UAC reduces system protection and requires a manual restart. The installer never forces a restart; uninstalling Console Mode leaves these Windows settings as chosen.

## Modes and restore

The table below describes direct launcher starts. With **Console Mode menu**, closing a launcher returns to the native TV menu; use **Back to the PC** to restore the desktop.

| Mode | On exit |
|------|---------|
| **Steam Big Picture** | Automatic restore (app stays in the tray) |
| **Playnite fullscreen** | Automatic restore (app stays in the tray) |
| **Xbox mode** | Manual — use *Restore now*, the tray menu, or reopen the window |
| **Custom app** | Automatic restore when the app (or the process you chose to watch) closes |

After an interruption, Console Mode tries to restore the displays, audio, RTSS settings, icons and pointer the next time it opens, including at Windows sign-in. If it cannot confirm the desktop displays, it skips the TV standby and input commands. After two automatic attempts the backup stays available. Reconnect your devices and choose **Restore setup** in the tray to retry.

If the hardware has changed permanently, start a session in the main window and choose **Use current desktop**. The app preserves the previous files in a `recovery-…` subfolder of the data folder and asks you to confirm the new game display. Automatic starts cannot make this choice.

**Custom app** opens any `.exe` you pick (RetroArch, another launcher…) from its own folder, with optional arguments, and moves its window to the game screen. The session ends a few seconds after that process closes. You can add as many as you like: each one is a tile on Home with its program's icon (**+ Add app** at the end of the row), and System changes or removes the selected one. If the exe only starts another program and exits (a launcher stub), Console Mode follows that program by itself; **Process to watch** is only needed when it guesses wrong (type the real program's process name there). If the watched process never shows up, the session stays until you end it (hold Start + Select, the session menu or the tray).

When several processes look like the game, enter its executable name in **Process to watch**. Console Mode only moves an identified window and limits automatic searches for a launcher’s child. You can always return manually from the session menu or tray.

**Browser (JoyChromium)** is pinned in the session menu, right under the ControlFS file explorer: [JoyChromium](https://github.com/lippdev/joychromium), the team's TV browser driven with a controller, opens full screen over the game on the session screen. If it isn't installed, the first press downloads its newest release (checked against GitHub's SHA-256) and installs it, and the next press opens it. Going back to the PC while it's still open takes it out of full screen and leaves it as a window, tabs and all.

You can also restore anytime from the tray (*Restore setup* / *Show window*). With black overlays, **ESC** dismisses the curtains.

The black screen option checks the monitor layout again after switching resolution and HDR. If a black window could cover the game display or Windows cannot create it, Console Mode cancels the start and attempts to restore the desktop.

In the full menu, **Back to the PC** restores the desktop. **Exit Console Mode** also closes the app. **Y / △** or **F1** starts the tour.

If the TV disconnects **during a session**, open the menu on the remaining display and choose **Back to the PC**. Resolution and HDR stay unavailable until you reconnect the game display and reopen the menu.

Outside a session, enable the menu shortcut separately in **System → Controller**, or use the tray or `consolemode://menu`. The preview uses the active game display or the primary screen. Display and audio changes persist. FPS controls require a session.

When returning to the built-in Console Mode menu, the app checks where the game display is now. If the TV is unavailable, the session menu opens on the primary display so you can return to the desktop. Reconnect the TV and reopen the menu to use its resolution and HDR controls.

The **Task View shortcut** does from the controller what Win + Tab does: it opens Windows' Task View with all your open windows, in a session or not. While it is open, the D-pad or the left stick picks a window (holding repeats), **A** opens it and **B** closes the view; the shortcut again closes it too. It comes on as **Select + X**; change it or turn it off in **System → Controller → Controller shortcut for Task View** (the Xbox button alone works too, held, if it isn't the open-Console-Mode shortcut). The first three times, a notice shows the buttons before the view opens, since nothing shows on top of it. With an Xbox controller, Windows itself moves the selection; with a PlayStation controller, which Windows doesn't understand there, Console Mode does (turn off **Move around Task View with a PlayStation controller** if you use DS4Windows or Steam Input and moves repeat).

## The interface

Console Mode has one interface, made like a console's: it fills the screen and works with an Xbox or PlayStation controller, the mouse or the keyboard (click a tab or use Page Up / Page Down; Enter and Esc work as A and B). The first time you open it, a guided tour walks through the tabs, the launchers, the play button, the screens, the quick settings and the controller shortcuts; each stop moves on by itself once there has been time to read it (the bar under the card shows how long is left), **A** goes on at once, **B** skips it. To see it again: **System → App → Tutorial**. While the app loads it shows an opening with its logo and an entrance sound; any button skips it, now and then it is, as a surprise, one inspired by the Xbox 360 or the PS4, with that console's sound; **System → App** picks a style (which ends the surprises), plays it right away, and turns it off, or just its sound.

**Home** puts your launchers in a row at the top (Steam Big Picture, Playnite, Xbox mode): **A** on one picks what opens, and **Play now** below starts it. The **+** tile at the end adds an app of your own; on one of those, **☰** (OPTIONS on PlayStation) or a right click opens its menu, with **Remove from Home**. The line under the name says where you will play and what changes (audio, resolution, FPS, HDR, VRR); the round button next to Play now opens **Session**, with the screens and quick settings.

The **System** tab lists its categories on the left (Gaming display, When entering console mode, Controller, TV, Optional extras, App, Shortcut, help, and data, More apps from the developer). Moving over a category shows its options on the right; **A** or right goes into them, and **B** or left goes back to the categories.

In **System → Controller**, choose the button layout: **Automatic**, **Xbox** or **PlayStation**. The preview and shortcut labels follow the choice, which is saved when you close the app. This changes the displayed symbols; the controller's inputs keep their existing mapping.

The **System** tab holds every setting, including controller shortcuts, Playnite, TV control, custom FPS, the FPS counter's layout, the custom app's arguments, the diagnostics report and the data folder. The values stay saved after restarting the app.

Open the shortcut action you want to configure, choose **Set** or **Change**, hold the desired combination on one controller and release the buttons. **Remove** disables that shortcut. During capture, controller buttons do not navigate the interface; use **Cancel** or **Esc** to stop capture. Outside capture, **B** leaves the editor. Address and custom FPS fields accept keyboard input.

When returning from Big Picture, **Send Steam to the tray when going back to the PC** closes the client window while keeping Steam running. With the option off, the desktop client is left open. Steam windows are left alone when a game is running or its state cannot be checked.

Changing the main display can make Windows reshuffle the desktop icons. **Put desktop icons back in place** (on by default) saves where they are before the session and puts them back after the desk is restored. It does nothing when the desktop's **Auto arrange icons** is on, since Windows lays them out itself then. **Hide desktop icons during the session** (off by default) hides them while the session runs, for a clean console look, and shows them again when you go back to the PC; icons that were already hidden stay hidden, and an interrupted session shows them again on the next start.

**Move the mouse pointer out of the way** (on by default): when the launcher shows up on the TV, the pointer goes to the bottom-right corner of the game screen, and again a few seconds later because Steam recenters it while Big Picture opens. Going back to the PC puts it back where it was. Hiding the pointer altogether is still a choice in the session menu.

**Wake the PC with the controller** checks the devices Windows exposes when you open controller settings. Select one device and approve the Windows prompt. The app reads the setting again. Test from sleep and check `powercfg /lastwake`. An empty result is inconclusive. This is separate from TV Wake-on-LAN, hibernation and power-on.

**Per-game profiles** give each Steam game its own resolution, HDR, FPS limit and audio output. With the game running, open the session menu and pick **Game profile → Save the current settings for…**: whatever the game screen uses at that moment is saved. Next time that game starts during a session, Console Mode applies it, and when the game closes the screen goes back to how it was. The game is detected from Steam, whether it was opened from Big Picture, Playnite or the Xbox app. The saved profiles are listed in System → When entering console mode → **Per-game profiles**, where you can delete them.

For a game outside Steam, add its `.exe` or launcher as a **Custom app**. For example, add Epic Games Launcher and set **Process to watch** to the game's executable name, such as `Game.exe`. Launch that tile, start the game and save its profile from the session menu. The process must be unambiguous and accessible to Windows. The profile follows the executable's full path, so games sharing an executable share a profile and moving a game requires saving it again. A detected Steam game takes precedence. Closing the watched game returns you to the native menu or PC even if the launcher stays open.

A profile only restores settings it covers and for which the original value was available. For example, an FPS-only profile leaves a manual change of audio output in place when you quit the game. If the game was the first to set an RTSS limit in this session, closing it restores the prior global limiter settings.

## Local control API

Once setup is complete, `consolemode://menu` can open the desktop preview directly even when the app is closed. Setup or a recovery warning takes priority. The tray also has a session menu command. If both start and stop arrive while loading, stop wins.

`consolemode://` links fire and forget. Tools that need an answer — a remote-control agent running as a Windows service, a Stream Deck plugin showing whether console mode is on — can use the named pipe `\\.\pipe\ConsoleMode.Control.<SID>.<SessionId>` while the app is running: send one JSON line, get one back.

```
→ {"cmd":"status"}          // or "start", "stop", "show"
← {"ok":true,"active":true,"restoring":false,"mode":"xboxMode","version":"1.5.0"}
```

Send one UTF-8 line of at most 4096 bytes with a single `cmd` field within five seconds. The pipe accepts up to eight local clients at a time, limited to the signed-in user and LocalSystem. `status` only reads state. `start`, `stop` and `show` use the app’s normal actions. A failed operation returns `ok:false` and an `error`. If `restorePending:true` appears, check the app before starting another session.

## First-run setup and Polish

On the first interactive launch, a three-step wizard helps you choose the TV, game display and display mode, then the launcher and a TV test. Nothing is applied to the Windows display layout until you start a session. You can reopen it from **System → App → First-run setup**.

**Polski** is available throughout the app and installer. Polish Windows or a Polish installer choice selects it automatically; you can also choose it under **System → App → Language**. The language picker includes all seven supported languages.

## TV control

System → **TV** can wake a supported TV and select the PC's HDMI input. **Don't control it** sends nothing. Before a session wakes the TV, Console Mode saves the desktop layout and audio defaults so it can undo changes Windows makes when HDMI connects. A Samsung setup failure cancels the start and triggers recovery. By default, Samsung stays on. Android TV control is optional and a failure does not block the start. Android TV can also run a command and optionally enter standby once the desktop is restored.

Most PC graphics cards cannot send HDMI-CEC, so these integrations use the local network. The image and audio still travel through the PC's HDMI cable.

### Samsung Tizen (network)

The integration targets Samsung Tizen TVs exposing the local IP Remote interface. Discovery, pairing, power-on and HDMI commands have been checked with a **Q77D**; support for every Tizen model or firmware is not guaranteed.

1. Turn the TV on and connect it to the same local network as the PC. On the TV, enable **Power On with Mobile** and **IP Remote** under **Settings → All Settings → Connection → Network → Expert Settings** (names may vary).
2. Select **Samsung Tizen (network)** and press **Find Samsung TVs**. A single TV is selected automatically; with several, choose yours from the list. The app saves the IP and the MAC of the active network connection. Ethernet and Wi-Fi have different MACs. You can also enter the addresses manually. A sleeping TV may not answer discovery; saved settings are kept if none is found. Starting or testing with a missing MAC also starts discovery.
3. Select the connected Samsung as the **game display**. The app reads the HDMI port from the display's EDID data for a direct connection to **HDMI 1–4**. Receivers, adapters, missing data or another selected display can prevent detection; the app does not guess an input.
4. Press **Test TV** and accept the authorization prompt on the TV. Pairing is saved locally, encrypted for the signed-in Windows user on this PC. Copying the data to another user or PC may require pairing again.

On later starts, the app sends Wake-on-LAN, uses the saved pairing to request **power on**, waits for the TV to report that it is on, then selects and confirms the detected HDMI input. A remembered HDMI value is not treated as proof that the TV woke up. The launcher starts only after Windows also confirms an active video mode, desktop area and primary status for the game display. A failure stops the start or restores the desk if display changes have already begun.

If a sleeping TV disappears from Windows, its saved display and requested mode stay selected. With TV control enabled the app waits for that device to return when it wakes. Otherwise reconnect it and refresh settings and devices, or choose another display. A mode marked as saved still has to pass the Windows check.

Choose 3840 × 2160 at 120 Hz only when Windows and the TV offer it. With precise driver data, 59.94 and 60 Hz are distinct. Older whole-number settings may accept a 119 Hz reading for 120 Hz. Staying at 60 Hz fails the 120 Hz check. Confirm a changed picture within 15 seconds or the app attempts to undo the change. Reconnect the original display if recovery is pending.

For **wake only**, leave the Samsung TV address empty and keep its MAC filled in: only Wake-on-LAN is sent, and the test confirms sending rather than the TV's response. This does not select HDMI or put the TV in standby. The TV must remain connected to power. Models without the required IP Remote commands can use this mode if they support Wake-on-LAN.

If DHCP changes the TV address, the app can search again and recover the same TV by its saved device identity or active MAC. It keeps the pairing across IP changes and does not silently substitute another TV. This recovery still needs checking on each network and TV model. Enter the TV’s private IPv4 address in dotted decimal form. If more than one device matches, select your TV again in settings before retrying.

For each identified TV, **Wake-on-LAN attempts** sets 1–5 Wake-on-LAN rounds. **Power and HDMI timeout per step** offers automatic timing or 5–60 seconds for each power and input check. **PC input on this TV** lets you select HDMI 1–4 if EDID is missing. Test the TV and read the last reported step. Sending a packet alone cannot confirm the picture.

**Standby after a verified wake** is experimental and off by default. It requires the TV to report off, acknowledge this session's power-on command, then report on and confirm HDMI. On return, the app checks the same identity, certificate and input after the desktop is restored on another screen. A test, a wake packet alone, a TV already on, a changed source or a recovery after interruption leaves it on. Check support on your Q77D and firmware before relying on this option.

### Google TV / Android TV

TCL, Sony, Hisense, Philips and other TVs running Google TV or Android TV, through ADB (the Android debugging protocol). Nothing to install on the PC.

1. On the TV: **Settings → System → About**, press **Android TV OS build** 7 times to unlock Developer options.
2. **Settings → System → Developer options**: turn on **USB debugging** (on some TVs, **Network debugging** / **ADB over network**).
3. In Console Mode, pick *Google TV / Android TV*, enter the TV's IP (Settings → Network on the TV; reserve it in your router) and the HDMI input the PC uses.
4. Press **Test now**. The TV asks "Allow debugging from this computer?": tick **Always allow** and press **Allow**.

The PC's ADB key is stored encrypted for your Windows user (DPAPI), so the TV only asks once. If the data folder is copied to another Windows user or PC, the key can't be read there: the app creates a new one and the TV asks "Allow debugging?" again.

Waking uses the Android wake-up key, then the **HDMI 1-4** key. If your TV ignores that key, set **Input command** to any Android shell command that opens the PC's input. If the TV drops off the network in standby, fill in its **MAC address** so the app sends Wake-on-LAN first (the TV's "Wake on network" / "Wake on Wi-Fi" option must be on).

When the desk comes back, **Command when going back to the PC** (optional) is sent to the TV first, for example `input keyevent 3` for its Home screen or the command of another input; then standby, if **Put the TV in standby on restore** is on.

"Wireless debugging" with a pairing code (Android 11+ phones) is a different, TLS-wrapped protocol and isn't supported: use USB / network debugging.

## Optional extras

Enable **System → Optional extras → Low resource mode** to release Home covers, a custom background and tile logos when the main window loses focus during a session. They reload on return. After the first second, hardware data in the overlay refreshes every 3 s. Controller batteries are checked once a minute while playing and every 30 s with a menu in front. FPS, frame time and controller shortcuts keep their usual timing. This setting is off by default.

### HDR

Before a session changes HDR, Console Mode saves the original setting and the display’s device path in `hdr_backup.json`. If the display is missing after a crash, reconnect it and choose **Restore setup** in the tray. Cloned displays sharing one source must be in extended mode for an unambiguous restore.

Enable HDR on the focus monitor while console mode is active. It is turned back off (or restored) when you exit.

### VRR

If Console Mode enables Windows VRR, it records the previous state in `vrr_backup.json` before the change. It restores that preference on exit or restart and preserves unrelated DirectX changes. It leaves an already enabled option alone.

Console Mode can toggle the Windows VRR optimize setting. For best results, also enable VRR / G-SYNC / FreeSync in your **GPU control panel** (NVIDIA or AMD).

### FPS limit (RTSS)

Under **System → Optional extras**, detect RTSS or confirm its installation with WinGet. If installation fails, you can open Guru3D. After manual installation, choose **Check again** or locate the signed `RTSS.exe`. Without `rtss-cli`, the FPS counter remains available but the limit is disabled.

Before starting, choose **Session → FPS limit → Custom**, enter a positive whole number and select **Save**. Cancel keeps the previous value. In a game profile, **Use session default** inherits the session limit. **No limit** temporarily turns off the RTSS limiter for that game.

If WinGet takes more than five minutes, settings become available again. Finish or cancel the installer, then choose **Check again**. While WinGet is still running, this check cannot start a second installation or offer a second download.

Console Mode checks `rtss-cli` before running it. Restart the app to repair a damaged copy from the bundled file. The previous copy stays in the `tools` folder with a `.bak-` suffix.

If RTSS cannot display hardware statistics twice in a row, Console Mode pauses CPU and GPU sampling. It checks for an available overlay slot at intervals of up to ten seconds. Sampling resumes automatically once a write succeeds.

If restoring the limit fails, check RTSS and choose **Restore setup** in the tray. Console Mode keeps `backup_rtss_fps.json` until it verifies the limit and the limiter’s on/off state. It also retries when you next open the app.

Cap the global frame rate while console mode runs (helpful on a 60 Hz TV). Requires RTSS installed and running. The previous limit is restored when you exit.

## Limitations

- Multi-monitor layouts vary; on some setups restore may need a second try from the tray
- Xbox mode does not detect when fullscreen ends — restore manually
- The FPS limit is global (RTSS limitation), not per display
- The WinUI 3 build currently requires Windows to compile (`net8.0-windows`)

## Troubleshooting

### Settings could not be read

If `config.json` is damaged, the app tries the previous settings in `config.json.bak`. Check the game screen and confirm it again before playing. The next save keeps the damaged file as `config.json.invalid-…`. If both copies are unusable, check the defaults before saving. For a locked file, close the other editor and reload the settings. An automatic start with recovered settings opens the main window for review. Check the display and launcher, then start manually or reload a repaired file.

If another program edits or removes `config.json`, Console Mode stops the next save and leaves the file alone. Outside a session, choose **System → Gaming display → Refresh settings and devices** to load the settings on disk and check for connected displays, audio outputs and launchers. The settings file is limited to 8 MiB.

### Desktop layout did not restore

Open the tray menu and choose **Restore setup**. If the layout still looks wrong, choose **Restore setup** again after Windows finishes applying the monitor change. You can also reopen the window from the tray and restore manually.

### Audio stayed on the previous output

Check that the desired output is available in Windows. Console Mode keeps a saved HDMI output selected while the TV is offline and retries during the session. Automatic switching looks for newly active outputs first. After ten seconds it can also use an already active output with the game screen’s name.

Before waking the TV, Console Mode saves the Windows defaults for console audio, multimedia and calls separately. If a previous device was unplugged, reconnect it and retry **Restore setup** from the tray.

Automatic TV audio selection skips outputs identified by name as controller speakers. To play through a controller, choose its audio output explicitly.

### The controller shows up but does nothing (DualSense / DualShock)

In **Test controller**, press Create and then △ on one pad. Compare native HID with XInput. **0x0020** means Create/Select and **0x8020** means both buttons together. If a source shows only **0x8000**, try a different combination. To trace changes during capture and play, start the app with `CONSOLEMODE_CONTROLLER_TRACE=1`. Global shortcuts pause during the test.

### HDR or VRR did not change

Confirm that the focus monitor supports the feature and that HDR is enabled in Windows. For VRR, also enable G-SYNC or FreeSync in the GPU control panel when applicable.

## Build from source (Windows)

Build on Windows with the **.NET 8 SDK** and an **Inno Setup compiler**. The build restores the Windows App SDK packages; users of the finished EXEs do not need to install .NET or a Windows App SDK runtime separately. [Visual Studio](https://visualstudio.microsoft.com/) is optional for editing and debugging `ConsoleMode.sln`.

```powershell
# Downloads rtss-cli and builds the installer, portable EXE and portable ZIP
.\build\Publish-ConsoleMode.ps1 -Target All
```

All three packages in `dist` include their runtime components. The installer `ConsoleMode-Setup-x64.exe` stores settings in `%LOCALAPPDATA%\ConsoleMode`. The portable EXE `ConsoleMode-Portable-x64.exe` extracts bundled components locally on first start. Both portable formats keep settings in `ConsoleMode_Data` beside the executable.

If the single EXE fails to start, try `ConsoleMode-Portable-x64.zip`. Build just the ZIP with `.\build\Publish-ConsoleMode.ps1 -Target PortableZip` without Inno Setup. Extract the entire archive and run `ConsoleMode.exe` from its versioned folder. The updater opens this fork’s release page for manual updates. End the session and exit the app, extract the new package into a new folder and copy `ConsoleMode_Data` there before starting it. Keep the old folder until you have checked your settings.

By default, the script finds `dotnet` and an installed [Inno Setup](https://jrsoftware.org/isinfo.php) compiler (`winget install JRSoftware.InnoSetup`). To use local tools without a global installation, pass **`-DotnetPath`** and **`-InnoSetupCompiler`**:

```powershell
.\build\Publish-ConsoleMode.ps1 -Target All `
  -DotnetPath 'C:\tools\dotnet\dotnet.exe' `
  -InnoSetupCompiler 'C:\tools\Inno Setup\ISCC.exe'
```

These commands build local files. The updater checks [published releases of this fork](https://github.com/SENTII1337/consolemode/releases).

Stable builds offer beta and release candidate updates only if you enable test versions. The updater checks both the GitHub prerelease flag and the version label. A newer stable version is available to older builds with the Samsung suffix.

This fork uses numeric release versions. When a release is requested, merge its PR into `main`, then use Actions → **Release** → **Run workflow** on `main`. With **publish** off, the workflow uploads build artifacts only. With **publish** on, it creates the tag and publishes the release. Pushing a `v*` tag also triggers publication. Use **draft** with **publish** to review the files before publication. Drafts stay out of the updater. This fork does not submit releases to the upstream WinGet package. The optional **legacy** branch input builds separate `ConsoleModeLegacy-*.exe` packages that the updater ignores.

The previous PowerShell + WPF implementation (1.2 and earlier) lives on the [`legacy`](https://github.com/lippdev/consolemode/tree/legacy) branch and is not used by the WinUI app.

## Startup and background work

When Console Mode starts in the system tray, it loads the Home interface the first time you open the main window. You can use the session menu without loading Home.

Controller input reuses its buffers. Display refreshes share mode enumeration and write the optional cache only when it changes. Background artwork loads when the main window is first shown; controller wake capability is checked when opening System → Controller, and after enabling it. These changes keep the existing input intervals and display recovery behavior. Controller selection uses warmed buffers without per-poll allocations. Repeated lookups reuse unchanged Steam shortcut data while still retrying unavailable game executables.

## Controllers, launchers and Windows sessions in source builds

On the System tab, import an existing game shortcut (.lnk). Console Mode saves its EXE, arguments and working folder. A Galaxy shortcut keeps its original command. Check cloud saves and mods for each game. No launcher-skip argument is added automatically.

Each imported game has a launcher-mouse switch. Input is limited to the selected launcher, REDlauncher in the game folder, or CDPR's standard per-user REDlauncher installation. It pauses when the game or another window takes focus. Manual mouse control remains available in the session menu.

During a Steam Big Picture console session, the automatic launcher mouse also supports the installed Steam editions of Cyberpunk 2077 and The Witcher 3, and supported GOG/Galaxy shortcuts added to Steam. System → Controller has a switch for this feature. Only the active Steam account and running game are read. Turn it off if Steam Input already controls the mouse.

Xbox and PlayStation input uses one mouse owner. Release the controls after opening a menu or reconnecting a pad. PS / Guide remains with Steam in Steam sessions. Console Mode uses its separately configured session shortcut.

The local control pipe in source builds is `ConsoleMode.Control.<SID>.<SessionId>`. Use the intended user's Windows SID and the application's session ID. Services must target that session explicitly. Mutating commands return `session_inactive` while the session is locked or disconnected. Portable source builds store data in `ConsoleMode_Data/users/<SID>`. Original files are preserved, and migration imports only files owned by that Windows user.

The separate optional [controller sign-in component](../tools/ConsoleMode.ControllerAccess/README.md) has passed password sign-in and PIN unlock tests in an isolated Windows VM. The left stick and a held D-pad move the pointer, A / ✕ clicks, Menu / Options opens the Windows keyboard, and B / ○ goes back. The main app does not install it. Native USB/Bluetooth before sign-in and other hardware still require the [manual checklist](TESTING.md).

If the portable folder cannot enforce private access, source builds use a per-copy folder under `%LOCALAPPDATA%/ConsoleModePortable`. The app shows the actual data folder. Original shared files are not deleted.


**PS / Guide button gestures.** Press once for Steam Big Picture on the desktop or Steam’s own overlay in a game. Press twice to show Console Mode. Hold for 5 seconds for the Console Mode overlay. Button combinations keep their configured actions.

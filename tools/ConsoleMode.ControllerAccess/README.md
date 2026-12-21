# Optional controller access for Windows sign-in

This separate Windows x64 component lets a controller operate native account tiles and the Windows on-screen keyboard. Windows checks the password or an existing Hello PIN. The component does not read credential fields, collect credentials or implement a Credential Provider.

The main Console Mode application and installer do not install this component. Its current deployment is an isolated Windows VM test.

## Controls

- Left stick: move the pointer, with proportional speed.
- Hold D-pad: move continuously at a fixed speed; diagonals keep the same speed. Release to stop.
- A / ✕: a complete left click. Consecutive clicks remain separate clicks.
- Menu / Options: open or focus the native Windows keyboard. Its bounds are fitted to the screen.
- B / ○: Escape.

Release all controls after connection. One controller owns input; disconnecting cancels ownership. The component is passive on the normal desktop. Input requires SYSTEM on the active local console's Winlogon desktop, with native LogonUI, LockApp or OSK in the foreground. It does not control UAC prompts.

## Build and installation

Use the .NET 8 SDK and Windows SDK resource compiler on Windows:

```powershell
.\tools\ConsoleMode.ControllerAccess\Build.ps1 -OutputDirectory .\artifacts\controller-access
```

Installation requires an administrator and Authenticode signatures trusted by the target Windows installation on both the EXE and managed DLL. `Install.ps1 -SourceDirectory <signed-output>` verifies signatures and file hashes, copies the versioned payload into protected Program Files, and registers the Windows assistive technology. It preserves other accessibility registrations. `Install.ps1 -Action Remove` unregisters this component; restart Windows to unload it before removing its program files.

Use a VM for development deployment. Build output alone does not grant UIAccess. Do not install test certificate trust or the component on a person's main PC as part of a build or test run.

The `-Lab` build contains a diagnostic pointer and a bounded test-input transport. The normal build excludes those types, methods and Windows Forms references. Neither build records passwords, PINs, account names, device paths or raw button sequences. Health files contain aggregate state under the protected installed version's `state` folder.

## Evidence and remaining checks

In the isolated Windows 11 VM, the signed LAB component started through Windows accessibility registration after a cold boot. The user completed password sign-in, lock followed by PIN unlock, and confirmed smooth held D-pad movement and a keyboard that fits the screen.

Hyper-V does not pass the tested Sony HID device directly to this VM. These trials used a host reader that forwards controller state only while the selected VMConnect window is active. They establish guest input and native authentication behavior; they do not establish native USB/Bluetooth or Xbox adapter availability before Windows sign-in. Those transports, another account, reconnects and removal remain on the [manual checklist](../../docs/TESTING.md). Use VMConnect's basic console session for this test; enhanced sessions use RDP.

See [HANDOFF.md](../../HANDOFF.md) for the latest checkpoint. The older [SignInProbe](../ConsoleMode.SignInProbe/README.md) remains an experiment; it is not the installed accessibility component.

[Windows AT registration](https://learn.microsoft.com/en-us/windows/win32/winauto/ease-of-access---assistive-technology-registration) documents desktop transitions. [Windows accessibility security](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-securityoverview) describes signing and protected installation requirements.

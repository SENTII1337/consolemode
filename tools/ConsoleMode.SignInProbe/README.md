# Controller input experiment for Windows sign-in

This document records the earlier probe. Current signed VM tests and the optional registered component are described in [ControllerAccess](../ConsoleMode.ControllerAccess/README.md). Historical limitations below describe this probe, rather than the latest project status.

This is a lab tool for testing an alternative pointing device. It is separate from the Console Mode application and installer. It does not implement a Credential Provider, collect credentials, read window text, change account policies or register itself with Windows.

The purpose of the experiment is to determine whether a properly registered and trusted assistive input component can let a user operate Windows account selection and the system on-screen keyboard with a controller. The native Windows interface remains responsible for passwords and an existing Hello PIN.

## Current evidence

Both normal and UIAccess manifests compile. The normal executable was run only with `--inspect` on the existing user desktop. That mode reads desktop availability, the UIAccess flag and counts of controller interfaces. It sends no input and does not enumerate accounts or log device paths.

The local inspection reported the Default desktop, an active console session, UIAccess disabled, zero XInput slots and zero Sony controller collections. This does not prove cold-start, secure-desktop, PIN, USB or wireless operation.

No assistive technology was registered. No certificate trust or production sign-in configuration was changed. No complete secure-desktop test environment or physical controller was available for that proof.

## Builds

Use the repository's .NET 8 SDK on Windows.

```powershell
dotnet build tools/ConsoleMode.SignInProbe/ConsoleMode.SignInProbe.csproj -c Release
dotnet tools/ConsoleMode.SignInProbe/bin/Release/net8.0-windows/ConsoleMode.SignInProbe.dll --inspect
dotnet publish tools/ConsoleMode.SignInProbe/ConsoleMode.SignInProbe.csproj -c Release -r win-x64 --self-contained true -p:SecureDesktopProbe=true -p:IntermediateOutputPath=obj/secure/ -p:OutputPath=bin/secure/ -o artifacts/signin-probe-secure
```

The secure build has `uiAccess=true` and is a GUI executable. It is unsigned until a separate signing step. A manifest alone does not grant access to Winlogon. Do not treat successful compilation as a sign-in test.

## Lab input mode

Sending input requires both `--lab` and `--run`. The duration defaults to 120 seconds and can be set with `--seconds 30`, with a maximum of 600 seconds. A desktop or console-session change ends the run. The tool refuses a non-Default desktop without a UIAccess token.

The left stick moves the system pointer and A / Cross presses the left mouse button. Each press and release remains a separate pointer action, so repeated selections on the system keyboard do not become double-tap right clicks. Release all controls before taking ownership. Sony HID and XInput samples are kept separate. The tool does not type a PIN or password on the user's behalf.

The input worker is for isolated experiments. Its Sony reader and XInput transport must be verified independently on actual controllers. Neither a running Steam Input instance nor a remote session is evidence of pre-logon support.

## Remaining secure-desktop proof

A test deployment needs the proper assistive-technology registration, localized native resource strings, an Authenticode signature trusted by the test Windows installation and installation in a protected directory. None of these are activated by this project or its build.

Keep system sign-in methods available and snapshot the test installation before deployment. Verify account selection from a cold start, native password and PIN entry through the system keyboard, invalid credentials, account lockouts, controller removal, desktop transitions and removal of the experimental component.

Use Windows' documented assistive-technology launch path. Do not turn the entire Console Mode launcher into an accessibility application, replace system accessibility binaries or weaken UAC, Hello, BitLocker or secure-desktop policy.

[Microsoft AT registration](https://learn.microsoft.com/en-us/windows/win32/winauto/ease-of-access---assistive-technology-registration) describes secure-desktop launch. [Microsoft AT security](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-securityoverview) describes signing, trusted installation and UIAccess limits. These documents establish a path to investigate. They do not prove this experiment works on current LogonUI.

The current machine has Hyper-V services but no existing virtual machine. The Windows Sandbox feature is disabled. Official Windows Evaluation media requires registration, and ordinary installation media needs the appropriate VM licensing. This work has not supplied personal registration data, installed a guest OS or altered host features.

Keep results and blockers in the repository [handoff](../../HANDOFF.md). Physical gamepad and secure sign-in results remain pending.

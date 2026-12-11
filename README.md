# Cursors

Custom mouse cursors for Windows, drawn in code. Pick a style, tweak shape, colour, border, weight and size, and apply it to all 17 cursor states.

## Install

Download `Cursors.exe` from the [latest release](https://github.com/josepferreer/cursors/releases/latest) and run it. The setup wizard installs it for the current user (no admin rights) and adds it to the Start menu. Installed copies update themselves when a new release is published.

The app is not code-signed, so Windows SmartScreen may warn on first run: choose *More info → Run anyway*.

## Uninstall

From *Settings → Apps → Installed apps*, or the *Desinstalar* link in the app. You can keep the applied cursors or restore the Windows defaults.

## Build

Requires only Windows (uses the .NET Framework 4 C# compiler that ships with it):

```powershell
./build.ps1
```

Output: `dist/Cursors.exe`. Every push to `main` builds and publishes a new release through GitHub Actions.

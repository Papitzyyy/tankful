<p align="center"><img src="logo/b-tank.svg" width="96" alt="Tankful logo"></p>

<h1 align="center">Tankful</h1>

<p align="center">See your AI limits before they hit you.<br>
A tiny Windows widget that shows your Claude, Codex and Antigravity usage limits, and when they reset.</p>

<p align="center"><a href="https://tankful.tech">Website</a> · <a href="https://github.com/Papitzyyy/tankful/releases/latest">Download</a></p>

---

## Install

**Installer:** download `Tankful-Setup.exe` from the [latest release](https://github.com/Papitzyyy/tankful/releases/latest) and run it. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**. The app isn't code-signed yet.

**Command line (PowerShell):**

```powershell
irm https://tankful.tech/install.ps1 | iex
```

The script ([`site/install.ps1`](site/install.ps1)) downloads the latest release and installs Tankful silently.

### Requirements

- Windows 10 or 11, x64
- Any of the apps you want to track, installed and signed in on the same PC: Claude Code, Codex or Antigravity. Each works on its own.
- The apps you want to track, installed and signed in on the same PC: Claude Code, Codex and Antigravity. Claude readings also need the Antigravity IDE installed (see [Live readings](#live-readings)).

## Using it

Tankful sits at the top of your screen as a small strip with one ring per app.

- **Hover** to open it. Move away and it tucks back in. Click the **pin** to keep it open.
- **Hover an app's icon** to switch to it.
- **Display style:** click the sliders button or press **D** to cycle through Smooth line, Segmented, Minimal and Slim lines. Your choice is remembered.
- **Remaining / Used** flips the percentages. Click a countdown to see the exact reset time.
- **Compare** (or **C**) shows the 5-hour and weekly limits for every app, plus which one resets next.
- **R** refreshes, **T** switches light and dark, **Esc** closes the panel.
- Drag it to move it. Scroll or drag the right edge to resize. Right-click for screen, size, glass tint, theme, motion, weekly rings and quit.

## Live readings

Only percentages, reset times and freshness reach the widget. Nothing is sent to us or anywhere else.

- **Claude** opens Claude Code's own `/usage` screen in a hidden Windows console (ConPTY) inside an empty folder Tankful owns (`%LOCALAPPDATA%\Tankful\claude`). On first run it answers Claude Code's folder-trust question for that empty folder only; for any other folder (set with `PAPIMETER_CLAUDE_CWD` or `claude-workspace.txt`) it never confirms trust. Set `TANKFUL_DEBUG=1` to save what the console showed to `%TEMP%\tankful-claude.txt`.
- **No login in Tankful.** Each reading belongs to whichever account is signed in to that app right now, so switching accounts there switches Tankful too. Codex also shows your plan.
- **Codex** asks the local Codex app server for account limits, topped up with recent quota events from local session files.
- **Antigravity** uses the `agy` CLI usage report. Each window shows the lowest remaining percentage across model groups.

Codex is checked every 90 seconds, Antigravity every 2 minutes and Claude every 3 minutes. Readings older than 5 minutes are flagged, and older than 15 minutes show a dash. Apps that are not installed are hidden (right-click → Show apps to hide more); an installed app with no reading says to sign in once. After a Codex account switch, older local session numbers are ignored.

## Building from source

Use Windows PowerShell 5.1 with .NET Framework 4.8 (built into Windows). Close any running development copy first; the installed copy is separate.

```powershell
.\Build.ps1             # widget, sample-data demo and installer in .\out
.\Test.ps1              # widget checks
```

`out\PapimeterAI-Demo.exe` runs with sample data and never starts the live readers. The source still uses the original project name, PapimeterAI, for file names, so existing installs keep their settings.

## Website

The landing page with the interactive playground is in [`site/`](site). It's hosted on Azure Static Web Apps at [tankful.tech](https://tankful.tech).

## License

[MIT](LICENSE)

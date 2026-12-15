# Tankful installer
# Usage (PowerShell):  irm https://tankful.tech/install.ps1 | iex
$ErrorActionPreference = 'Stop'
$url = 'https://github.com/Papitzyyy/tankful/releases/latest/download/Tankful-Setup.exe'

Write-Host ''
Write-Host '  Tankful' -ForegroundColor Red -NoNewline
Write-Host '  see your AI limits before they hit you'
Write-Host ''

if ($env:OS -ne 'Windows_NT') { throw 'Tankful runs on Windows 10 and 11 only.' }

# Tankful reads limits with the runtime built into apps you already have
# (Antigravity IDE, VS Code, Cursor or Codex), or Node.js if it's installed.
$runtimes = @(
    "$env:LOCALAPPDATA\Programs\Antigravity IDE\Antigravity IDE.exe",
    "$env:ProgramFiles\nodejs\node.exe",
    "$env:LOCALAPPDATA\Programs\Microsoft VS Code\Code.exe",
    "$env:ProgramFiles\Microsoft VS Code\Code.exe",
    "$env:LOCALAPPDATA\Programs\cursor\Cursor.exe",
    "$env:LOCALAPPDATA\Programs\OpenAI\Codex\Codex.exe"
)
if (-not ($runtimes | Where-Object { Test-Path $_ })) {
    Write-Host '  Heads up: Tankful reads your limits through Antigravity IDE, VS Code, Cursor or Codex.' -ForegroundColor Yellow
    Write-Host '  None of them is installed yet, so the widget will stay empty until one is.' -ForegroundColor Yellow
}

$file = Join-Path $env:TEMP 'Tankful-Setup.exe'
Write-Host '  Downloading...'
$ProgressPreference = 'SilentlyContinue'
Invoke-WebRequest -Uri $url -OutFile $file -UseBasicParsing

Write-Host '  Installing...'
# Wait for setup only. Start-Process -Wait would also wait for the widget it launches.
$p = Start-Process -FilePath $file -ArgumentList '/quiet' -PassThru
$p.WaitForExit()
Remove-Item $file -ErrorAction SilentlyContinue
if ($p.ExitCode -ne 0) { throw 'Setup failed. Download the installer from https://github.com/Papitzyyy/tankful/releases and run it to see the error.' }

Write-Host ''
Write-Host '  Done. Tankful is running at the top of your screen.' -ForegroundColor Green
Write-Host '  Find it later in the Start menu as Tankful.'
Write-Host ''

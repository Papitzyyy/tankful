# Tankful installer
# Usage (PowerShell):  irm https://tankful.tech/install.ps1 | iex
$ErrorActionPreference = 'Stop'
$url = 'https://github.com/Papitzyyy/tankful/releases/latest/download/Tankful-Setup.exe'

Write-Host ''
Write-Host '  Tankful' -ForegroundColor Red -NoNewline
Write-Host '  see your AI limits before they hit you'
Write-Host ''

if ($env:OS -ne 'Windows_NT') { throw 'Tankful runs on Windows 10 and 11 only.' }

# Tankful reads limits straight from the AI apps you're signed in to. Nothing else is needed.
$apps = @(
    "$env:USERPROFILE\.local\bin\claude.exe",
    "$env:LOCALAPPDATA\Programs\OpenAI\Codex\bin\codex.exe",
    "$env:USERPROFILE\.codex\sessions",
    "$env:LOCALAPPDATA\agy\bin\agy.exe"
)
if (-not ($apps | Where-Object { Test-Path $_ })) {
    Write-Host '  Heads up: no Claude Code, Codex or Antigravity found yet.' -ForegroundColor Yellow
    Write-Host '  Install and sign in to one of them and Tankful picks it up by itself.' -ForegroundColor Yellow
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

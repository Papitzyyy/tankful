# Tankful installer
# Usage (PowerShell):  irm https://tankful.tech/install.ps1 | iex
$ErrorActionPreference = 'Stop'
$url = 'https://github.com/Papitzyyy/tankful/releases/latest/download/Tankful-Setup.exe'

Write-Host ''
Write-Host '  Tankful' -ForegroundColor Red -NoNewline
Write-Host '  see your AI limits before they hit you'
Write-Host ''

if ($env:OS -ne 'Windows_NT') { throw 'Tankful runs on Windows 10 and 11 only.' }

$node = Join-Path $env:ProgramFiles 'nodejs\node.exe'
if (-not (Test-Path $node)) {
    Write-Host '  Tankful needs Node.js, which is not installed.' -ForegroundColor Yellow
    if (Get-Command winget -ErrorAction SilentlyContinue) {
        $answer = Read-Host '  Install Node.js now with winget? (y/n)'
        if ($answer -match '^[Yy]') {
            winget install --id OpenJS.NodeJS --exact --silent --accept-package-agreements --accept-source-agreements
            if (-not (Test-Path $node)) { throw 'Node.js did not install. Get it from https://nodejs.org and run this again.' }
        } else { throw 'Install Node.js from https://nodejs.org, then run this again.' }
    } else { throw 'Install Node.js from https://nodejs.org, then run this again.' }
}

$file = Join-Path $env:TEMP 'Tankful-Setup.exe'
Write-Host '  Downloading...'
$ProgressPreference = 'SilentlyContinue'
Invoke-WebRequest -Uri $url -OutFile $file -UseBasicParsing

Write-Host '  Installing...'
$p = Start-Process -FilePath $file -ArgumentList '/quiet' -Wait -PassThru
Remove-Item $file -ErrorAction SilentlyContinue
if ($p.ExitCode -ne 0) { throw 'Setup failed. Download the installer from https://github.com/Papitzyyy/tankful/releases and run it to see the error.' }

Write-Host ''
Write-Host '  Done. Tankful is running at the top of your screen.' -ForegroundColor Green
Write-Host '  Find it later in the Start menu as Tankful.'
Write-Host ''

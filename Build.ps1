$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
New-Item -ItemType Directory -Force -Path out | Out-Null
& $fx\csc.exe /nologo /target:winexe /platform:x64 /out:out\PapimeterAI.exe /win32icon:PapimeterAI.ico /lib:$fx\WPF /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Web.Extensions.dll /resource:claude.png /resource:antigravity.png /resource:PapiCodex.png PapimeterAI.cs Readers.cs
if($LASTEXITCODE){throw 'Widget build failed'}
& $fx\csc.exe /nologo /target:winexe /platform:x64 /define:SHOWCASE /out:out\PapimeterAI-Demo.exe /win32icon:PapimeterAI.ico /lib:$fx\WPF /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Web.Extensions.dll /resource:claude.png /resource:antigravity.png /resource:PapiCodex.png PapimeterAI.cs Readers.cs
if($LASTEXITCODE){throw 'Demo build failed'}
& $fx\csc.exe /nologo /target:winexe /platform:x64 /out:out\Tankful-Setup-2.9.4.exe /win32icon:PapimeterAI.ico /r:System.Windows.Forms.dll,Microsoft.CSharp.dll /resource:out\PapimeterAI.exe,PapimeterAI.exe /resource:PapimeterAI.ico,PapimeterAI.ico /resource:PapimeterAI.png,PapimeterAI.png /resource:PapimeterAI.cs,PapimeterAI.cs /resource:Readers.cs,Readers.cs Setup.cs
if($LASTEXITCODE){throw 'Installer build failed'}
Get-ChildItem out -Filter '*.exe' | Select-Object Name,Length
} finally {Pop-Location}

$ErrorActionPreference='Stop'
$test=Join-Path $PSScriptRoot 'out'
$frames=Join-Path $test 'frames'
function EmbedImage($path){return 'data:image/png;base64,'+[Convert]::ToBase64String([IO.File]::ReadAllBytes($path))}
$data=@{}
foreach($f in (Get-ChildItem -LiteralPath $frames -Filter '*.png')){$data[$f.BaseName]=EmbedImage $f.FullName}
if($data.Count -ne 168){throw 'Run RenderTour.ps1 first'}
$html=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Tour.html'))
$logo=EmbedImage (Join-Path $PSScriptRoot 'PapimeterAI.png')
$out=Join-Path $test 'PapimeterAI-Preview.html'
[IO.File]::WriteAllText($out,$html.Replace('__LOGO__',$logo).Replace('__SCREENS__',($data | ConvertTo-Json -Compress)))
(Get-Item -LiteralPath $out).Length

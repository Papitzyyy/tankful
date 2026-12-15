$ErrorActionPreference='Stop'
$test=Join-Path $PSScriptRoot 'out'
$frames=Join-Path $test 'frames'
New-Item -ItemType Directory -Force -Path $frames | Out-Null
Add-Type -AssemblyName PresentationFramework,System.Windows.Forms
$t=[Reflection.Assembly]::LoadFrom((Join-Path $test 'PapimeterAI-Demo.exe')).GetType('PapimeterAI')
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$w=[Activator]::CreateInstance($t)
function SetWidgetField($key,$val){$t.GetField($key,$flags).SetValue($w,$val)}
function ReadWidgetField($key){$t.GetField($key,$flags).GetValue($w)}
function SaveWidgetPreview($name){
$w.Content.Child.InvalidateVisual()
$w.Content.Measure([Windows.Size]::new($w.Width,$w.Height))
$w.Content.Arrange([Windows.Rect]::new(0,0,$w.Width,$w.Height))
$w.Content.UpdateLayout()
$bmp=New-Object Windows.Media.Imaging.RenderTargetBitmap([int]$w.Width,[int]$w.Height,96,96,[Windows.Media.PixelFormats]::Pbgra32)
$bmp.Render($w.Content)
$enc=New-Object Windows.Media.Imaging.PngBitmapEncoder
$enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
$f=[IO.File]::Create((Join-Path $frames ($name+'.png')))
$enc.Save($f)
$f.Dispose()
}
function RunWidgetAction([string]$key,[object[]]$values){$t.GetMethod($key,$flags).Invoke($w,$values)}


$w.Width=624;$w.Height=423.8
SetWidgetField 'scale' ([double]1.3)
SetWidgetField 'custom' ([double]1.3)
SetWidgetField 'docked' $false
SetWidgetField 'pinned' $true
foreach($scene in 0,1){
SetWidgetField 'scenario' ([int]$scene)
RunWidgetAction 'Sample' $null
foreach($skin in 0,1){
RunWidgetAction 'ApplyTheme' @([int]$skin,$false)
foreach($unit in 0,1){
SetWidgetField 'showUsed' ([bool]$unit)
SetWidgetField 'expand' ([double]0)
SetWidgetField 'docked' $false
SaveWidgetPreview ("$scene$skin$unit"+'mini')
SetWidgetField 'docked' $false
SetWidgetField 'expand' ([double]1)
foreach($detail in 0,1){
SetWidgetField 'exactTime' ([bool]$detail)
foreach($ind in 0,1,2,3){
SetWidgetField 'compare' ([bool]($ind -eq 3))
SetWidgetField 'current' ([int]($ind%3))
SetWidgetField 'hot' ([int]($ind%3))
SetWidgetField 'slide' ([double]($ind%3))
SetWidgetField 'meterStyle' ([int]0)
SaveWidgetPreview ("$scene$skin$unit$detail$ind")
if($ind -ne 3){
 foreach($style in 1,2){
 SetWidgetField 'meterStyle' ([int]$style)
 SaveWidgetPreview ("$scene$skin$unit$detail$ind"+'s'+$style)
 }
}
}
}
}
}
}
$w.Close()
$files=Get-ChildItem -LiteralPath $frames -Filter '*.png'
$files | Measure-Object -Property Length -Sum

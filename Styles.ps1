$ErrorActionPreference='Stop'
$test=Join-Path $PSScriptRoot 'out'
Add-Type -AssemblyName PresentationFramework,System.Windows.Forms
$t=[Reflection.Assembly]::LoadFrom((Join-Path $test 'PapimeterAI-Demo.exe')).GetType('PapimeterAI')
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$w=[Activator]::CreateInstance($t)
function SetWidgetField($key,$val){$t.GetField($key,$flags).SetValue($w,$val)}
function ReadWidgetField($key){$t.GetField($key,$flags).GetValue($w)}
function RunWidgetAction([string]$key,[object[]]$values){$t.GetMethod($key,$flags).Invoke($w,$values)}

$w.Width=480;$w.Height=326
SetWidgetField 'scale' ([double]1)
SetWidgetField 'size' ([int]2)
SetWidgetField 'docked' $false
SetWidgetField 'expand' ([double]1)
SetWidgetField 'size' ([int]3)
SetWidgetField 'custom' ([double]0.8025765)
SetWidgetField 'scale' ([double]1)
SetWidgetField 'docked' $false
SetWidgetField 'glass' ([int]0)

RunWidgetAction 'Sample' $null
SetWidgetField 'pinned' $false
$surface=New-Object Windows.Media.DrawingVisual
[Windows.Media.RenderOptions]::SetBitmapScalingMode($surface,[Windows.Media.BitmapScalingMode]::HighQuality)
$g=$surface.RenderOpen()
function AddRibbon($shape,$start,$end,$angle) {
 $a=[Windows.Media.ColorConverter]::ConvertFromString($start)
 $b=[Windows.Media.ColorConverter]::ConvertFromString($end)
 $brush=[Windows.Media.LinearGradientBrush]::new($a,$b,[double]$angle)
 $g.DrawGeometry($brush,$null,[Windows.Media.Geometry]::Parse($shape))
}
$g.PushTransform([Windows.Media.ScaleTransform]::new((1480/1060),1))
AddRibbon 'M0 0 H1060 V470 H0 Z' '#B2BEFF' '#FFE8D4' 28
AddRibbon 'M0 0 H396 C585 27 607 241 1060 46 V470 H0 Z' '#6355C7' '#FFA984' 9
AddRibbon 'M0 72 C298 50 412 318 756 182 C882 132 970 127 1060 136 V470 H0 Z' '#322A85' '#EDB4D6' 40
AddRibbon 'M0 156 C318 74 415 432 780 222 Q923 151 1060 172 V470 H0 Z' '#172758' '#9FA7F7' 15
AddRibbon 'M0 293 C360 94 307 534 857 301 Q964 251 1060 249 V470 H0 Z' '#141A3A' '#6870DD' 20
AddRibbon 'M0 385 C168 330 465 590 965 354 Q1020 336 1060 336 V470 H0 Z' '#091029' '#483FAB' 12
$g.Pop()
$names=@('Smooth line','Segmented','Minimal')
SetWidgetField 'compare' $false
SetWidgetField 'current' ([int]1)
SetWidgetField 'hot' ([int]1)
SetWidgetField 'slide' ([double]1)
foreach($n in 0,1,2){
 $x=20+480*$n
 RunWidgetAction 'ApplyTheme' @([int](1-($n%2)),$false)
 SetWidgetField 'meterStyle' $n
 $g.PushTransform([Windows.Media.TranslateTransform]::new($x,0))
 foreach($state in 0,1){
  SetWidgetField 'expand' ([double]$state)
  $y=if($state -eq 0){25}else{85}
  $g.PushTransform([Windows.Media.TranslateTransform]::new(0,$y))
  RunWidgetAction 'Paint' @($g)
  $g.Pop()
 }
 $null=RunWidgetAction 'Label' @($g,$names[$n],[double]240,[double]435,[double]19,'#FFFFFF',[int]500,[int]1)
 $g.Pop()
}
$g.Close()
foreach($dpi in 96,144){
 $factor=$dpi/96
 $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new([int](1480*$factor),[int](470*$factor),$dpi,$dpi,[Windows.Media.PixelFormats]::Pbgra32)
 $bmp.Render($surface)
 $enc=New-Object Windows.Media.Imaging.PngBitmapEncoder
 $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
 $f=[IO.File]::Create((Join-Path $test ('Styles-'+$dpi+'.png')))
 try{$enc.Save($f)}finally{$f.Dispose()}
}
$w.Close()

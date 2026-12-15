$ErrorActionPreference='Stop'
$test=Join-Path $PSScriptRoot 'out'
Add-Type -AssemblyName PresentationFramework,System.Windows.Forms
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('PapimeterTests-'+[guid]::NewGuid())
New-Item -ItemType Directory -Path $scratch | Out-Null
Copy-Item -LiteralPath (Join-Path $test 'PapimeterAI.exe') -Destination $scratch
$test=$scratch
$t=[Reflection.Assembly]::LoadFrom((Join-Path $test 'PapimeterAI.exe')).GetType('PapimeterAI')
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$w=[Activator]::CreateInstance($t)
function SetWidgetField($key,$val){$t.GetField($key,$flags).SetValue($w,$val)}
function ReadWidgetField($key){$t.GetField($key,$flags).GetValue($w)}
$now=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
SetWidgetField 'seen' ([long[]]($now,$now,$now,$now,$now,$now))
SetWidgetField 'reset' ([long[]](($now+12800),($now+440012),($now+16500),($now+545000),($now+16400),($now+600000)))
SetWidgetField 'quota' ([int[]](67,88,54,93,100,100))

function RunWidgetAction([string]$key,[object[]]$values){$t.GetMethod($key,$flags).Invoke($w,$values)}

function WaitForDrawing([int]$duration){$timer=[Diagnostics.Stopwatch]::StartNew();while($timer.ElapsedMilliseconds -lt $duration){$w.Dispatcher.Invoke([action]{},[Windows.Threading.DispatcherPriority]::Background);Start-Sleep -Milliseconds 10}}
# Use an invisible instance with all network workers disabled.
SetWidgetField 'busy' ([bool[]]($true,$true,$true))
SetWidgetField 'still' $false
$w.Opacity=0
$w.Show()
try{
RunWidgetAction 'CenterAtTop' $null
RunWidgetAction 'ResizeTo' @([double]0.8025765)
foreach($display in [Windows.Forms.Screen]::AllScreens){
 RunWidgetAction 'MoveTo' @($display)
 $at=RunWidgetAction 'CurrentScreen' $null
 if($at.DeviceName -ne $display.DeviceName){throw 'Monitor selection failed'}
 Write-Output ('Centered on '+$at.DeviceName+' at '+$w.Left+', '+$w.Top)
}
if((ReadWidgetField 'docked') -or (ReadWidgetField 'scale') -ne 1){throw 'Floating scale failed'}
$attach=$w.Content.Child.ContextMenu.Items | Where-Object {$_.Header -eq 'Attach as notch at top'}
foreach($state in $true,$false){
 $attach.IsChecked=$state
 $attach.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent))
 if((ReadWidgetField 'docked') -ne $state){throw 'Notch preference failed'}
}
foreach($i in 0,1,2){
 $point=[Windows.Point]::new((240+96*($i-1)),25)
 if((RunWidgetAction 'Hit' @($point)) -ne $i){throw 'Floating hit test failed'}
}
RunWidgetAction 'ShowStripSize' $null
if(!$t.GetProperty('ShowSize',$flags).GetValue($w,$null)){throw 'Resize feedback missing'}
WaitForDrawing 1250
if($t.GetProperty('ShowSize',$flags).GetValue($w,$null)){throw 'Resize feedback stuck'}
$frames=New-Object 'Collections.Generic.List[double]'
$timerFrames=[Diagnostics.Stopwatch]::StartNew()
$onFrame=[EventHandler]{ $frames.Add($timerFrames.Elapsed.TotalMilliseconds) }
[Windows.Media.CompositionTarget]::add_Rendering($onFrame)
RunWidgetAction 'Hover' @([int]1)
$seenMotion=$false
foreach($delay in 45,40,80,90,300){
 WaitForDrawing $delay
 $progress=ReadWidgetField 'expand'
 if($progress -gt 0 -and $progress -lt 1){$seenMotion=$true}
 Write-Output ('Transition '+$progress)
}
WaitForDrawing 700
if(!$seenMotion -or (ReadWidgetField 'running') -or (ReadWidgetField 'expand') -ne 1){throw 'Spring did not settle'}
if([math]::Abs($w.Content.Child.RenderTransform.Matrix.M11-0.8) -gt 0.01){throw 'Wrong medium scale'}
foreach($phase in 'Hover','Maximize','Restore'){
 if($phase -ne 'Hover'){
 $frames.Clear()
 RunWidgetAction 'Activate' @(10)
 WaitForDrawing 130
 $z=ReadWidgetField 'zoom'
 if($z -le 0 -or $z -ge 1){throw 'No full transition'}
 WaitForDrawing 700
 }
 if($frames.Count -gt 3){Write-Output ($phase+' rendering callbacks per second '+[Math]::Round(1000*($frames.Count-1)/($frames[-1]-$frames[0])))}
}
[Windows.Media.CompositionTarget]::remove_Rendering($onFrame)
if(ReadWidgetField 'full'){throw 'Restore failed'}
RunWidgetAction 'Hover' @([int]2)
WaitForDrawing 800
RunWidgetAction 'Hover' @([int]1)
WaitForDrawing 100
if((ReadWidgetField 'pulse') -le 0){throw 'No motion'}
RunWidgetAction 'Activate' @(8)
if(!(ReadWidgetField 'compare')){throw 'Compare failed'}
if((RunWidgetAction 'NextReset' $null) -ne 0){throw 'Wrong next reset'}
$stamps=$t.GetField('seen',$flags).GetValue($w)
$stamps[0]=$now-500
SetWidgetField 'seen' ([long[]]$stamps)
if((RunWidgetAction 'NextReset' $null) -ne 4){throw 'Stale next reset'}
$stamps[0]=$now-1000
SetWidgetField 'seen' ([long[]]$stamps)
if((RunWidgetAction 'Value' @(0)) -ne -1){throw 'Expired reading still visible'}
$stamps[0]=$now
SetWidgetField 'seen' ([long[]]$stamps)
RunWidgetAction 'Activate' @(6)
if((RunWidgetAction 'Value' @(0)) -ne 33){throw 'Used failed'}
RunWidgetAction 'Activate' @(5)
RunWidgetAction 'Activate' @(15)
if((ReadWidgetField 'compare') -or (ReadWidgetField 'current') -ne 1){throw 'Row click failed'}
RunWidgetAction 'Activate' @(12)
if(!(ReadWidgetField 'exactTime')){throw 'Reset time failed'}
RunWidgetAction 'Activate' @(12)
if((RunWidgetAction 'Hit' @([Windows.Point]::new(251,76))) -ne 19){throw 'Style switch not clickable'}
$original=ReadWidgetField 'light'
RunWidgetAction 'Activate' @(17)
WaitForDrawing 135
$q=ReadWidgetField 'spread'
if($q -le 0 -or $q -ge 1){throw 'No spreading transition'}
RunWidgetAction 'Activate' @(17)
WaitForDrawing 700
if((ReadWidgetField 'light') -ne $original -or (ReadWidgetField 'spread') -ne 0){throw 'Reverse failed'}
RunWidgetAction 'Activate' @(17)
WaitForDrawing 900
if((ReadWidgetField 'spread') -ne 1){throw 'Spread did not complete'}
Write-Output 'Theme spread and reverse passed'
foreach($button in 3,4,7,9,10,17,19){
 SetWidgetField 'over' $button
 RunWidgetAction 'UpdateHint' $null
 $tip=ReadWidgetField 'tip'
 if(!$tip.IsOpen -or !$tip.Content){throw 'Tooltip missing'}
 Write-Output $tip.Content
}
SetWidgetField 'over' ([int]-1)
RunWidgetAction 'UpdateHint' $null
if($tip.IsOpen){throw 'Tooltip stuck'}
foreach($n in 1,2,3,0,1,2){
 RunWidgetAction 'Activate' @(19)
 WaitForDrawing 360
 if((ReadWidgetField 'meterStyle') -ne $n -or !(ReadWidgetField 'meterMenu').Items[$n].IsChecked){throw 'Style cycle failed'}
 $cut=if($n -eq 2){58}elseif($n -eq 3){89}else{0}
 if($t.GetProperty('Cut',$flags).GetValue($w,$null) -ne $cut){throw 'Panel height transition failed'}
 if((RunWidgetAction 'Hit' @([Windows.Point]::new(87,(280-$cut)))) -ne 8){throw 'Compare target wrong'}
}
if((RunWidgetAction 'Hit' @([Windows.Point]::new(200,163))) -ne 13){throw 'Weekly row target wrong'}
RunWidgetAction 'Activate' @(8)
WaitForDrawing 400
if($t.GetProperty('Cut',$flags).GetValue($w,$null) -ne 0){throw 'Compare shrunk'}
RunWidgetAction 'Activate' @(8)
WaitForDrawing 400
if($t.GetProperty('Cut',$flags).GetValue($w,$null) -ne 58){throw 'Minimal did not return'}
RunWidgetAction 'Activate' @(3)
if(!(ReadWidgetField 'pinned')){throw 'Pin failed'}
RunWidgetAction 'Dismiss' $null
WaitForDrawing 1250
if((ReadWidgetField 'expand') -ne 0){throw 'Collapse failed'}
SetWidgetField 'centered' $false
$r=RunWidgetAction 'Area' @((RunWidgetAction 'CurrentScreen' $null))
$w.Top=$r.Bottom-60
RunWidgetAction 'Fit' $null
if(!(ReadWidgetField 'above')){throw 'Expansion direction failed'}
SetWidgetField 'still' $true
RunWidgetAction 'Hover' @(0)
if((ReadWidgetField 'pulse') -ne 0 -or (ReadWidgetField 'expand') -ne 1){throw 'Static mode failed'}
if((RunWidgetAction 'Hit' @([Windows.Point]::new(87,244))) -ne 8){throw 'Above panel target failed'}
foreach($n in 0,1,2,3){
 $option=(ReadWidgetField 'meterMenu').Items[$n]
 $option.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent))
 if((ReadWidgetField 'meterStyle') -ne $n -or !$option.IsChecked){throw 'Style menu failed'}
}
RunWidgetAction 'CenterAtTop' $null
foreach($menu in 'appearance','tintMenu','sizes'){
 $choices=(ReadWidgetField $menu).Items
 foreach($i in 0,1,2,1){
 $choices[$i].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent))
 if(!$choices[$i].IsChecked){throw 'Selection not applied'}
 }
}
}finally{$w.Close()}
$w=[Activator]::CreateInstance($t)
if((ReadWidgetField 'meterStyle') -ne 3 -or !(ReadWidgetField 'meterMenu').Items[3].IsChecked){throw 'Style did not persist'}
if((ReadWidgetField 'theme') -ne 1 -or (ReadWidgetField 'glass') -ne 1){throw 'Preferences did not save'}
$w.Close()
Write-Output 'UI, quota state and persistence checks passed.'

param([Parameter(Mandatory=$true)][string]$Cli,[switch]$MeasureArm)
$ErrorActionPreference='Stop'
$Cli=(Resolve-Path $Cli).Path
$repo=Split-Path $PSScriptRoot -Parent
$dir=(New-Item -ItemType Directory -Force "$PSScriptRoot/build/themes").FullName
$doc=@'
<Project name="StateTheme">
  <Display width="320" height="240"/>
  <Theme>
    <Color name="primary" value="#0000FF"/>
    <Color name="surface" value="$primary"/>
    <Style target="Screen" bg="#000000"/>
    <Style target="Button" bg="$surface" color="#FFFFFF" radius="6">
      <State name="Pressed" bg="#00FFFF"/>
      <State name="Disabled" bg="#424142"/>
    </Style>
  </Theme>
  <Styles>
    <Style id="baseBtn" radius="4" borderWidth="1" borderColor="#FFFFFF"><State name="Focused" bg="#00FF00"/></Style>
    <Style id="accent" basedOn="baseBtn" radius="9"><State name="Warning" bg="#FFFF00"/><State name="Error" bg="#FF0000"/></Style>
  </Styles>
  <Variables>
    <Variable name="allow" type="bool" value="false"/>
    <Variable name="level" type="uint8" value="20"/>
    <Variable name="flag" type="bool" value="false"/>
    <Variable name="count" type="int32" value="0"/>
  </Variables>
  <Screens startup="mainPage">
    <Screen id="mainPage">
      <Button id="action" style="accent" x="10" y="10" width="100" height="50" text="A" focusOrder="1" enabled="{allow}" warning="{level &gt; 50}" error="{level &gt; 90}">
        <Event type="clicked"><Increment variable="count" value="1"/></Event>
      </Button>
      <Button id="other" x="130" y="10" width="100" height="50" focusOrder="2" bg="#FF00FF">
        <Event type="clicked"><Increment variable="count" value="10"/></Event>
      </Button>
      <Slider id="control" x="20" y="80" width="180" height="28" mode="TwoWay" bind="level" focusOrder="3" focusedKnobColor="#0000FF" editingKnobColor="#FFFF00"/>
      <Switch id="toggle" x="10" y="130" width="80" height="36" bind="flag" mode="TwoWay" checkedColor="#FF0000"/>
      <Checkbox id="check" x="120" y="135" width="140" height="34" text="Flag" checkedBg="$primary" bind="flag" mode="TwoWay"/>
      <Label id="status" x="0" y="190" width="100" height="40" text="L" checked="{flag}" checkedBg="#FF0000"/>
      <Rect id="indicator" x="140" y="190" width="70" height="30" checked="{flag}" checkedBg="#FF0000"/>
      <Progress id="bar" x="220" y="190" width="90" height="16" bind="level" warning="{level &gt; 50}" warningColor="#FFFF00"/>
    </Screen>
  </Screens>
</Project>
'@
$doc | Set-Content -Encoding utf8 "$dir/theme.xml"
& $Cli expand "$dir/theme.xml" --output "$dir/expanded.xml"
if($LASTEXITCODE){throw 'Theme expansion failed'}
[xml]$expanded=Get-Content "$dir/expanded.xml" -Raw
$buttons=$expanded.Project.Screens.Screen.Button
if($buttons[0].bg -ne '#0000FF' -or $buttons[0].radius -ne '9' -or $buttons[0].focusedBg -ne '#00FF00' -or $buttons[1].bg -ne '#FF00FF' -or $buttons[0].State){throw 'Theme precedence'}
$sim=& $Cli simulate "$dir/theme.xml" --click action | ConvertFrom-Json
if($LASTEXITCODE -or $sim.Values.count -ne 0){throw 'Disabled action was executed'}
& $Cli generate "$dir/theme.xml" --output "$dir/generated"
if($LASTEXITCODE){throw 'Theme generation failed'}
& "$repo/native/build.ps1" -Generated "$dir/generated" -BuildDir "$dir/native" | Out-Null
Add-Type -AssemblyName System.Drawing
Push-Location $dir
try{
    $commands=@('click 40 30','get count','key 4','key 5','key 6','get count','set allow 1','frame normal.bmp','down 40 30','frame pressed.bmp','up 40 30','get count','set level 65','frame warning.bmp','set level 99','frame error.bmp','set allow 0','frame disabled.bmp','set flag 1','frame checked.bmp','set level 20','set allow 1','key 3','tick 30','frame focused.bmp','set allow 0','key 4','key 5','key 6','get count','key 4','tick 30','frame slider.bmp','key 5','key 6','tick 30','frame editing.bmp','quit')
    $result=$commands | & "$dir/native/sgl_preview.exe"
    if($LASTEXITCODE -or $result -contains 'ERR' -or (($result -match '^OK [0-9]+$') -join ',') -ne 'OK 0,OK 10,OK 11,OK 21'){throw "Disabled/input replay $result"}
    function Test-Pixel($state,$hex,$x=30,$y=25){
        $img=[Drawing.Bitmap]::FromFile("$dir/$state.bmp")
        try{
            $actual=$img.GetPixel($x,$y).Name.Substring(2)
            if($actual -ne $hex){throw "$state pixel $actual, expected $hex"}
        }finally{$img.Dispose()}
    }
    Test-Pixel normal 0000ff
    Test-Pixel pressed 00ffff
    Test-Pixel warning ffff00
    Test-Pixel error ff0000
    Test-Pixel disabled 414041
    Test-Pixel checked ff0000 150 200
    Test-Pixel focused 00ff00
    Test-Pixel slider 0000ff 64 94
    Test-Pixel editing ffff00 64 94
}finally{Pop-Location}
foreach($bad in @($doc.Replace('value="#0000FF"','value="$surface"'),$doc.Replace('basedOn="baseBtn"','basedOn="accent"'),$doc.Replace('name="Warning"','name="BadState"'),$doc.Replace('target="Button"','target="BadKind"'),$doc.Replace('enabled="{allow}"','enabled="{missing}"'))){
    $bad | Set-Content -Encoding utf8 "$dir/bad.xml"
    & $Cli check "$dir/bad.xml" 2>$null | Out-Null
    if($LASTEXITCODE -eq 0){throw 'Invalid theme was accepted'}
}
Write-Output 'PASS theme palette, inheritance, override, validation, EC11 skip, enabled, focus, editing, press, checked, warning and error.'
if($MeasureArm){
    foreach($w in $expanded.SelectNodes('//Screens//*')){
        foreach($a in @($w.Attributes)){
            if($a.Name -cmatch '^(enabled|checked|warning|error)$|^(disabled|checked|warning|error|pressed|focused|editing)(Bg|Color|BorderColor|KnobColor)$'){
                $w.RemoveAttribute($a.Name)
            }
        }
    }
    $expanded.Save("$dir/plain.xml")
    & $Cli generate "$dir/plain.xml" --output "$dir/plain"
    if($LASTEXITCODE -or (Select-String 'ui_refresh_theme' "$dir/plain/ui.c")){throw 'Unexpected state code in plain project'}
    $reports=@{}
    foreach($k in 'plain','generated'){
        & "$repo/tools/test-arm.ps1" -Generated "$dir/$k" -BuildDir "$dir/arm-$k" | Select-Object -Last 1
        $reports[$k]=(& python -B "$repo/tools/firmware.py" map "$dir/arm-$k/ui.map") -join "`n" | ConvertFrom-Json
        if($LASTEXITCODE){throw 'Map measurement failed'}
    }
    Write-Output "State delta (Cortex-M3 -Os): Flash $($reports.generated.flashBytes-$reports.plain.flashBytes) B, RAM $($reports.generated.ramBytes-$reports.plain.ramBytes) B"
}

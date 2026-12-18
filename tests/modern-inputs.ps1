param([Parameter(Mandatory=$true)][string]$Cli,[switch]$MeasureArm)
$ErrorActionPreference='Stop'
$Cli=(Resolve-Path $Cli).Path
$repo=Split-Path $PSScriptRoot -Parent
$dir=(New-Item -ItemType Directory -Force "$PSScriptRoot/build/modern-inputs").FullName
$doc=@"
<Project name="Inputs">
  <Display width="320" height="240"/>
  <Variables>
    <Variable name="power" type="bool" value="false"/>
    <Variable name="level" type="uint8" value="50"/>
    <Variable name="count" type="int32" value="0"/>
    <Variable name="allow" type="bool" value="true"/>
  </Variables>
  <Screens startup="mainPage">
    <Screen id="mainPage" bg="#101828">
      <Button id="action" variant="modern" x="16" y="16" width="126" height="54" bg="#2563EB" text="Apply" focusOrder="1"
              enabled="{allow}" pressedBg="#FF0000" disabledBg="#555555">
        <Event type="clicked"><Increment variable="count" value="1"/></Event>
      </Button>
      <Button id="decor" variant="modern" x="158" y="16" width="146" height="54" bg="#2563EB" text="Gradient"
              gradientColor="#8B5CF6" shadowSize="4" shadowColor="#6030AD" radius="14"/>
      <Switch id="powerSwitch" variant="modern" x="18" y="94" width="88" height="40" bind="power" mode="TwoWay"
              color="#00FF00" bg="#334155" focusOrder="2"/>
      <Switch id="mirror" variant="modern" x="138" y="94" width="88" height="40" bind="power" color="#00FF00" bg="#334155"/>
      <Slider id="levelSlider" variant="modern" x="16" y="166" width="210" height="32" color="#00FF00" bg="#334155"
              bind="level" mode="TwoWay" focusOrder="3" editingKnobColor="#FFFF00"/>
      <Slider id="levelVertical" variant="modern" x="266" y="88" width="32" height="132" color="#00FF00" bg="#334155"
              bind="level" direction="vertical"/>
    </Screen>
  </Screens>
</Project>
"@
foreach($mode in 'modern','classic','default'){
    $xml=if($mode -eq 'default'){$doc.Replace(' variant="modern"','')}else{$doc.Replace('variant="modern"',('variant="'+$mode+'"'))}
    $xml|Set-Content -Encoding utf8 "$dir/$mode.xml"
    & $Cli generate "$dir/$mode.xml" --output "$dir/$mode"
    if($LASTEXITCODE){throw "Generation failed $mode"}
}
if((Get-FileHash "$dir/classic/ui.c").Hash -ne (Get-FileHash "$dir/default/ui.c").Hash -or
    (Select-String 'ui_modern_' "$dir/default/ui.c")){throw 'Classic regression'}
if((Select-String 'static void ui_modern_slider_' "$dir/modern/ui.c").Count -ne 1){throw 'Slider painter not shared'}
Add-Type -AssemblyName System.Drawing
function Assert-Color($file,$x,$y,$hex){
    $bmp=[Drawing.Bitmap]::FromFile("$dir/$file.bmp")
    try{
        $actual=$bmp.GetPixel($x,$y).Name.Substring(2)
        if($actual -ne $hex){throw "$file at ($x,$y) = $actual, expected $hex"}
    }finally{$bmp.Dispose()}
}
Push-Location $dir
try{
    foreach($mode in 'classic','modern'){
        & "$repo/native/build.ps1" -Generated "$dir/$mode" -BuildDir "$dir/native-$mode" | Out-Null
        $cmds=@('stats',"frame $mode.bmp",'down 46 40',"frame $mode-pressed.bmp",'up 46 40','get count',
            'set allow 0','click 46 40','get count','click 52 108','tick 350','get power',"frame $mode-on.bmp",
            'click 173 181','get level','set level 50','key 4','key 4','key 5','key 6','tick 30',"frame $mode-edit.bmp",
            'key 4','tick 30','get level','stats','quit')
        $result=$cmds | & "$dir/native-$mode/sgl_preview.exe"
        if($LASTEXITCODE -or $result -contains 'ERR' -or (($result -match '^OK [0-9]+$') -join ',') -ne 'OK 1,OK 1,OK 1,OK 75,OK 51'){throw "Replay $mode $result"}
        Write-Output "$mode stats $($result -match '^OK [0-9]+ [0-9]+ [0-9]+$')"
    }
    Assert-Color modern 121 181 ffffff
    Assert-Color modern 109 181 00ff00
    Assert-Color modern 281 154 ffffff
    Assert-Color modern 281 166 00ff00
    Assert-Color modern-on 85 113 00ff00
    Assert-Color modern-on 205 113 00ff00
    Assert-Color modern-edit 121 181 ffff00
    $normal=[Drawing.Bitmap]::FromFile("$dir/modern.bmp")
    $pressed=[Drawing.Bitmap]::FromFile("$dir/modern-pressed.bmp")
    try{
        if($normal.GetPixel(36,23).B -le $normal.GetPixel(36,60).B -or $pressed.GetPixel(36,23).R -lt 220){throw 'Gradient / state mismatch'}
    }finally{$normal.Dispose();$pressed.Dispose()}
}finally{Pop-Location}
if($MeasureArm){
    $reports=@{}
    foreach($mode in 'classic','modern'){
        & "$repo/tools/test-arm.ps1" -Generated "$dir/$mode" -BuildDir "$dir/arm-$mode" | Select-Object -Last 1
        $reports[$mode]=(& python -B "$repo/tools/firmware.py" map "$dir/arm-$mode/ui.map") -join "`n" | ConvertFrom-Json
        if($LASTEXITCODE){throw 'MAP measurement failed'}
    }
    Write-Output "Input delta (Cortex-M3 -Os): Flash $($reports.modern.flashBytes-$reports.classic.flashBytes) B, RAM $($reports.modern.ramBytes-$reports.classic.ramBytes) B"
}
Write-Output 'PASS classic compatibility, modern input rendering, touch and encoder replay.'

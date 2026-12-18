param([string]$Dotnet='dotnet')
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
$run=Join-Path $PSScriptRoot 'build/modern-data'
$engine=Join-Path $repo 'third_party/sgl/source'
$cli=Join-Path $repo 'src/Cli'
New-Item -ItemType Directory $run -Force | Out-Null
$template=@"
<Project name="Data instruments">
 <Display width="640" height="320" heap="65536" colorDepth="16"/>
 <Variables>
  <Variable name="speed" type="uint16" value="72" min="0" max="100"/>
  <Variable name="target" type="uint16" value="42" min="0" max="100"/>
 </Variables>
 <Screens startup="instruments" cachePages="1">
  <Screen id="instruments" bg="#0F1D30">
   <Gauge id="rpm" x="6" y="15" width="280" height="280" bind="speed" warningValue="82" font="consolas14" variant="STYLE"/>
   <Battery id="pack" x="315" y="38" width="215" height="64" bind="speed" font="consolas14" variant="STYLE"/>
   <Chart id="trace" x="298" y="120" width="324" height="170" grid="true" axisLabels="true" bind="speed" points="13" history="16,27,24,53,72,62,43,42,58,51,67,88" fill="true" font="consolas14" variant="STYLE"/>
  </Screen>
  <Screen id="second" bg="#0F1D30">
   <Chart id="channels" x="22" y="35" width="485" height="250" axisLabels="true" grid="true" gridDashed="true" bind="speed" series="target" points="24" variant="STYLE"/>
   <Battery id="vertical" x="520" y="44" width="90" height="232" bind="target" vertical="true" charging="true" cells="8" variant="STYLE"/>
  </Screen>
 </Screens>
</Project>
"@
& $Dotnet build $cli -v:q
if($LASTEXITCODE){throw 'CLI build failed'}
$built=@{}
foreach($style in 'modern','classic'){
    $dir=Join-Path $run $style
    $xml=Join-Path $run "$style.xml"
    $template.Replace('STYLE',$style)|Set-Content $xml -Encoding utf8
    & $Dotnet run --project $cli --no-build -- generate $xml --output $dir
    if($LASTEXITCODE){throw "Failed to export $style"}
    $code=Get-Content "$dir/ui.c" -Raw
    if(($code.Contains('ui_data_curve(')) -ne ($style -eq 'modern')){throw 'Incorrect style selection'}
    if($style -eq 'modern'){
        if($code -match 'sgl_(linechart|gauge|battery)_'){throw 'Modern data must not call incompatible native widget functions'}
        & "$repo/native/build.ps1" -Generated $dir -BuildDir "$run/host" | Out-Null
    }
    $flags=@('-std=c99','-Os','-ffunction-sections','-fdata-sections','-Werror=implicit-function-declaration',"-I$engine","-I$engine/include","-I$dir","-I$run/host")
    & gcc.exe @flags -c "$dir/ui.c" -o "$dir/ui.o"
    if($LASTEXITCODE){throw 'Firmware compile failed'}
    & gcc.exe @flags -DSGL_STUDIO_PREVIEW=1 "$repo/native/preview.c" "$dir/ui.c" "$run/host/libengine.a" '-Wl,--gc-sections' -s -o "$dir/demo.exe"
    if($LASTEXITCODE){throw "Failed to link $style"}
    $built[$style]=(Get-Item "$dir/demo.exe").Length
    & size.exe "$dir/ui.o" "$dir/demo.exe"
    Push-Location $dir
    try {
        $cmds=@('frame start.bmp','set speed 94','frame alarm.bmp','screen second')
        for($i=0;$i -lt 24;$i++){$cmds+=@("set target $((7*$i)%100)","set speed $(100-(3*$i)%100)")}
        $cmds+=@('frame second.bmp','screen instruments','set speed 0','frame empty.bmp')
        for($i=0;$i -lt 8;$i++){$cmds+=@('screen second','tick 50','screen instruments','tick 50')}
        $cmds+=@('set speed 100','frame full.bmp','get speed','quit')
        $reply=@($cmds| & ./demo.exe)
        if($LASTEXITCODE -or $reply -contains 'ERR' -or $reply -notcontains 'OK 100' -or $reply.Count -ne ($cmds.Count+1)){
            throw "Rendering failed with $LASTEXITCODE. $reply"
        }
        $hashes=foreach($id in 'start','alarm','empty','second','full'){(Get-FileHash "$id.bmp").Hash}
        if(@($hashes|Sort-Object -Unique).Count -ne 5){throw "Missing updates for $style"}
    }finally{Pop-Location}
}
if((Get-FileHash "$run/modern/start.bmp").Hash -eq (Get-FileHash "$run/classic/start.bmp").Hash){throw 'Both variants look identical'}
Write-Host "PASS modern data, multi-series updates and page eviction. Linked Windows bytes modern $($built.modern), classic $($built.classic)."

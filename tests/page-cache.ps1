param([Parameter(Mandatory=$true)][string]$Cli,[switch]$Gallery)
$ErrorActionPreference='Stop'
$Cli=(Resolve-Path $Cli).Path
$repo=Split-Path $PSScriptRoot -Parent
$dir=(New-Item -ItemType Directory -Force "$PSScriptRoot/build/pages").FullName
function Build-Project([string]$mode,[string]$xml){
    $xml|Set-Content -Encoding utf8 "$dir/$mode.xml"
    & $Cli generate "$dir/$mode.xml" --output "$dir/$mode"|Out-Null
    if($LASTEXITCODE){throw "Generation failed $mode"}
    & "$repo/native/build.ps1" -Generated "$dir/$mode" -BuildDir "$dir/host-$mode"|Out-Null
    if($LASTEXITCODE){throw "Native build failed $mode"}
}
function Invoke-Preview([string]$mode,[string[]]$commands){
    $out=@($commands+'quit'|& "$dir/host-$mode/sgl_preview.exe")
    if($LASTEXITCODE -or $out -contains 'ERR' -or $out.Count -lt $commands.Count){throw "Preview failed $mode $($out|Select-Object -Last 10)"}
    $out
}
$flow=Get-Content "$repo/samples/StudioFlow/project.xml" -Raw
$zero=$flow.Replace('<Screens ','<Screens cachePages="0" ')
foreach($bad in @($zero.Replace('cachePages="0"','cachePages="33"'),$zero.Replace('<Screen id','<Screen resident="no" id'),$zero.Replace('<Slider ','<Slider variant="wrong" '))){
    $bad|Set-Content -Encoding utf8 "$dir/bad.xml"
    & $Cli check "$dir/bad.xml" 2>&1|Out-Null
    if(!$LASTEXITCODE){throw 'Incorrect XML accepted'}
}
Build-Project flow $zero
$r=Invoke-Preview flow @('pages','get visits','click 345 226','pages','key 4','key 5','key 6','key 4','get limit','get delta','key 7','key 7','get visits','pages','click 345 226','click 345 226','click 345 226','get visits','pages')
if((($r -match '^OK [0-9]+$') -join ',') -ne 'OK 1,OK 81,OK 1,OK 2,OK 3' -or ($r -match '^OK 1 0$').Count -ne 4){throw "Keys or release failed $r"}
Build-Project volt ((Get-Content "$repo/samples/Volt/project.xml" -Raw).Replace('<Screens ','<Screens cachePages="0" '))
$round=@('screen cells','stats','screen settings','stats','set power 900','screen home','stats')
$r=Invoke-Preview volt ($round*50)
$stats=@($r -match '^OK \d+ \d+ \d+$'|ForEach-Object {($_ -split ' ')[1]})
if($stats.Count -ne 150 -or ($stats -join ',') -ne (($stats[0..2]*50) -join ',')){throw "Heap drift $stats"}
"PASS 150 page changes, stable heap $($stats[0..2])"
Build-Project lru ($flow.Replace('<Screens ','<Screens cachePages="1" '))
$r=Invoke-Preview lru @('pages','screen setup','pages','screen home','pages','screen review','pages','screen setup','pages')
if((($r -match '^OK \d+ 0$') -join ',') -ne 'OK 1 0,OK 2 0,OK 2 0,OK 2 0,OK 2 0'){throw "LRU count $r"}
if($Gallery){
    Copy-Item "$repo/samples/WidgetGallery/mark.png" $dir -Force
    $g=(Get-Content "$repo/samples/WidgetGallery/project.xml" -Raw).Replace('<Screens ','<Screens cachePages="0" ')
    Build-Project gallery $g
    $cmd=@(([xml]$g).Project.Screens.Screen|ForEach-Object {"screen "+$_.id;'tick 100';'stats'})
    $r=Invoke-Preview gallery ($cmd*6)
    $stats=@($r -match '^OK \d+ \d+ \d+$'|ForEach-Object {($_ -split ' ')[1]})
    "Gallery page transitions $($stats.Count)"
    if($stats.Count -ne 90){throw "Gallery traversal incomplete"}
    # The SGL allocator can consume a tiny trailing block on different alignments.
    for($i=0;$i -lt 15;$i++){
        $range=0..5|ForEach-Object {[int]$stats[$_*15+$i]}|Measure-Object -Minimum -Maximum
        if($range.Maximum-$range.Minimum -gt 16){throw "Gallery heap drift on page $i"}
    }
}
'PASS page cache'

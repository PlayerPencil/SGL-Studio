param([Parameter(Mandatory=$true)][string]$Cli,[switch]$Arm)
$ErrorActionPreference='Stop'
$Cli=(Resolve-Path $Cli).Path
$repo=Split-Path $PSScriptRoot -Parent
$dir=(New-Item -ItemType Directory -Force "$PSScriptRoot/build/flow").FullName
$p="$repo/samples/StudioFlow/project.xml"
$s=& $Cli simulate $p --tick 1000 --click settings --tick 3000 --input adjust=95 --click review |ConvertFrom-Json
if($LASTEXITCODE -or $s.Screen -ne 'review' -or ($s.PageStack -join '/') -ne 'home/setup' -or $s.Values.delta -ne 15 -or $s.Values.records[0] -ne 95 -or $s.Values.seconds -ne 1 -or $s.Values.records[1] -ne 937){throw 'active page tasks, history or valueChanged failed'}
$s=& $Cli simulate $p --click settings --click review --click save |ConvertFrom-Json
if($LASTEXITCODE -or $s.Screen -ne 'home' -or $s.PageStack.Count -ne 0 -or $s.Values.visits -ne 2 -or $s.Values.status -ne '参数已保存'){throw 'Home and string copy'}
$s=& $Cli simulate $p --click supply --click settings | ConvertFrom-Json
if($s.Screen -ne 'home' -or $s.Values.power -ne 0){throw 'disabled control'}
$s=& $Cli simulate $p --nav setup --nav review --nav setup --nav review --nav setup --nav review |ConvertFrom-Json
if($s.PageStack.Count -ne 4 -or ($s.PageStack -join '/') -ne 'review/setup/review/setup'){throw 'history cap'}
$raw=Get-Content $p -Raw
foreach($bad in @($raw.Replace('history="4"','history="0"'),$raw.Replace('schedule="active"','schedule="never"'),$raw.Replace('<OnEnter>','<OnEnter><Back/>'),$raw.Replace('ramKiB="32"','ramKiB="0"'),$raw.Replace('index="0"','index="2"'),$raw.Replace('shadowSize="3"','shadowSize="9"'))){
    $bad|Set-Content -Encoding utf8 "$dir/bad.xml"
    & $Cli check "$dir/bad.xml" 2>&1|Out-Null
    if(!$LASTEXITCODE){throw 'invalid XML accepted'}
}
& $Cli generate $p --output "$dir/gen"
if($LASTEXITCODE){throw 'generation failed'}
$b=Get-Content -Raw "$dir/gen/budget.json"|ConvertFrom-Json
if($b.flashBytes -ne 131072 -or $b.ramBytes -ne 32768 -or $b.bufferBytes -ne 5760 -or $b.heapBytes -ne 16384 -or !$b.assetBytes){throw 'budget'}
& "$repo/native/build.ps1" -Generated "$dir/gen" -BuildDir "$dir/host" |Out-Null
$commands=@('get visits','click 345 226','get seconds','tick 1500','get seconds','key 4','key 5','key 6','key 4','get limit','get delta','key 7','key 7','get visits','click 345 226','click 345 226','click 345 226','get visits','stats','tick 100','stats','quit')
$r=$commands|& "$dir/host/sgl_preview.exe"
if($LASTEXITCODE -or $r -contains 'ERR' -or (($r -match '^OK [0-9]+$') -join ',') -ne 'OK 1,OK 0,OK 0,OK 81,OK 1,OK 2,OK 3'){throw "native routing $r"}
$stats=($r -match '^OK \d+ \d+ \d+$')[-1].Split(' ')
if([int]$stats[3] -ge 480*272){throw 'idle full screen redraw'}
'Program Size: Code=1024 RO-data=240 RW-data=24 ZI-data=512'|Set-Content "$dir/keil.txt"
$m=& $Cli map "$dir/keil.txt"|ConvertFrom-Json
if($LASTEXITCODE -or $m.flashBytes -ne 1288 -or $m.ramBytes -ne 536){throw 'Keil'}
@('Total ROM Size (Code + RO Data + RW Data) 12480 (12.19kB)','Total RW Size (RW Data + ZI Data) 2650 (2.59kB)')|Set-Content "$dir/keil.map"
$m=& $Cli map "$dir/keil.map"|ConvertFrom-Json
if($LASTEXITCODE -or $m.flashBytes -ne 12480 -or $m.ramBytes -ne 2650){throw 'Keil MAP'}
if($Arm){
    & "$repo/tools/test-arm.ps1" -Generated "$dir/gen" -BuildDir "$dir/arm"|Select-Object -Last 1
    $m=& $Cli map "$dir/arm/ui.map"|ConvertFrom-Json
    $metrics=((& arm-none-eabi-size "$dir/arm/ui.elf")[-1].Trim() -split '\s+')
    if($m.flashBytes -ne ([long]$metrics[0]+[long]$metrics[1]) -or $m.ramBytes -ne ([long]$metrics[1]+[long]$metrics[2])){throw 'GNU MAP'}
    if($m.flashBytes -gt $b.flashBytes -or $m.ramBytes+$b.bufferBytes -gt $b.ramBytes){throw 'budget exceeded'}
}
Write-Output "PASS native + simulated navigation, active tasks, lifecycle, valueChanged, arrays, string copy, budget and MAP. Windows SGL heap $($stats[1]) B, 100 ms flush $($stats[3]) pixels."

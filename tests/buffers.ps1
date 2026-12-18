# Requires the same dependencies as tests/flow-memory.ps1.
param([Parameter(Mandatory=$true)][string]$Cli,[Parameter(Mandatory=$true)][string]$BaselineCli)
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
$d=(New-Item -ItemType Directory -Force "$PSScriptRoot/build/slim").FullName
$xml=(Get-Content "$repo/samples/Volt/project.xml" -Raw -Encoding utf8).Replace('<Screens startup=', '<Screens cachePages="0" startup=').Replace('colorDepth="16"', 'colorDepth="16" heap="8192"')
$rows=foreach($key in 'old','new','nine','eight'){
    $lines=switch($key){'nine'{9} 'eight'{8} default{10}}
    $compiler=if($key -eq 'old'){$BaselineCli}else{$Cli}
    $xml.Replace('heap="8192"',('heap="8192" bufferLines="'+$lines+'"'))|Set-Content -Encoding utf8 "$d/$key.xml"
    & $compiler generate "$d/$key.xml" --output "$d/$key"|Out-Null
    if($LASTEXITCODE){throw "generate $key"}
    # Use the same native LCD adapter and actual target chunk sizes for both versions.
    if($key -eq 'old' -and !(Select-String -Path "$d/$key/ui.h" -SimpleMatch 'UI_PREVIEW_LINES')){
        Add-Content "$d/$key/ui.h" ("`n#define UI_PREVIEW_LINES "+$lines)
    }
    & "$repo/native/build.ps1" -Generated "$d/$key" -BuildDir "$d/$key-host" |Out-Null
    & "$repo/tools/test-arm.ps1" -Generated "$d/$key" -BuildDir "$d/$key-arm" |Select-Object -Last 1|Out-Host
    $budget=Get-Content "$d/$key/integration/budget.json" -Raw|ConvertFrom-Json
    $map=(& py -B "$repo/tools/firmware.py" map "$d/$key-arm/ui.map") -join "`n"|ConvertFrom-Json
    if($LASTEXITCODE){throw 'Invalid link map'}
    $arm=(& py -B "$repo/tools/measure-arm.py" "$d/$key" "$d/$key-arm" cells settings home settings cells home) -join "`n"|ConvertFrom-Json
    if($LASTEXITCODE -or $arm.samples.Count -ne 7 -or $arm.samples[0].settledBytes -ne $arm.samples[-1].settledBytes){throw "ARM replay $key"}
    if($arm.samples[0].flushCount -ne [math]::Ceiling(480/$lines)){throw 'Unexpected LCD chunking'}
    if($key -ne 'old' -and ($budget.boundTextBytes -ne 97 -or $budget.chartBytes -ne 120)){throw "Unexpected allocation $key"}
    [pscustomobject][ordered]@{
        profile=$key;lines=$lines;flash=$map.flashBytes;staticRam=$map.ramBytes
        chart=$budget.chartBytes;text=$budget.boundTextBytes;display=$budget.frameBufferBytes
        totalRam=$map.ramBytes+$budget.frameBufferBytes;homeHeap=$arm.samples[0].settledBytes
        peakHeap=($arm.samples|Measure-Object sampledPeakBytes -Maximum).Maximum
    }
}
$rows|Format-Table
if($rows[1].flash -gt $rows[0].flash -or $rows[1].totalRam -ge $rows[0].totalRam){throw 'Size regression'}
$rows|Export-Csv "$d/ram.csv" -Encoding utf8 -NoTypeInformation
& py "$PSScriptRoot/refresh.py"
if($LASTEXITCODE){throw 'Refresh regression'}
& py -B "$PSScriptRoot/arm-refresh.py"
if($LASTEXITCODE){throw 'ARM instruction regression'}

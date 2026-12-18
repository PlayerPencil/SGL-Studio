# Requires test-arm.ps1 prerequisites plus py -m pip install "unicorn>=2.1,<3" pyelftools
param(
    [Parameter(Mandatory=$true)][string]$Cli,
    [string]$BuildDir="$PSScriptRoot/build/flow-memory",
    [string]$Csv
)
$ErrorActionPreference='Stop'
$Cli=(Resolve-Path $Cli).Path
$dir=(New-Item -ItemType Directory -Force $BuildDir).FullName
$repo=Split-Path $PSScriptRoot -Parent
if(!$Csv){$Csv="$dir/flow-memory.csv"}
$rows=foreach($mode in 'all','cache0','cache1','cache0-home','cache0-8k'){
    [xml]$xml=Get-Content "$repo/samples/StudioFlow/project.xml" -Raw -Encoding utf8
    $screens=$xml.Project.Screens
    $screens.RemoveAttribute('cachePages')
    foreach($screen in $screens.Screen){$screen.RemoveAttribute('resident')}
    $heap=if($mode -eq 'cache0-8k'){8192}else{16384}
    $xml.Project.Display.SetAttribute('heap',"$heap")
    if($mode -ne 'all'){$screens.SetAttribute('cachePages',$(if($mode -eq 'cache1'){'1'}else{'0'}))}
    if($mode -eq 'cache0-home'){$screens.Screen[0].SetAttribute('resident','true')}
    $xml.Save("$dir/$mode.xml")
    & $Cli generate "$dir/$mode.xml" --output "$dir/$mode" | Out-Host
    if($LASTEXITCODE){throw "Generation failed ($mode)"}
    & "$repo/tools/test-arm.ps1" -Generated "$dir/$mode" -BuildDir "$dir/build-$mode"|Select-Object -Last 1|Out-Host
    $map=(& py -B "$repo/tools/firmware.py" map "$dir/build-$mode/ui.map") -join "`n"|ConvertFrom-Json
    if($LASTEXITCODE){throw "MAP analysis failed ($mode)"}
    $budget=Get-Content "$dir/$mode/integration/budget.json" -Raw|ConvertFrom-Json
    $run=(& py -B "$repo/tools/measure-arm.py" "$dir/$mode" "$dir/build-$mode" home setup review home) -join "`n"|ConvertFrom-Json
    if($LASTEXITCODE -or $run.heapBytes -ne $heap -or $run.samples.Count -ne 5 -or !$run.samples[0].flushCount){throw "ARM probe failed ($mode)"}
    $counts=($run.samples|ForEach-Object {$_.loadedPages}) -join ','
    if(($mode -like 'cache0*' -and $mode -ne 'cache0-home' -and $counts -ne '1,1,1,1,1') -or
       ($mode -eq 'cache0-home' -and $counts -ne '1,1,2,2,1') -or ($mode -eq 'cache1' -and $counts -ne '1,1,2,2,2')){
        throw "Incorrect retained page count ($mode) $counts"
    }
    $s=$run.samples
    if($mode -like 'cache0*' -and $s[0].settledBytes -ne $s[4].settledBytes){throw "Heap not recovered ($mode)"}
    [pscustomobject][ordered]@{
        profile=$mode;flashBytes=$map.flashBytes;staticRamIncludingHeapBytes=$map.ramBytes
        displayBufferBytes=$budget.frameBufferBytes;ramWithDisplayExcludingStackBytes=$map.ramBytes+$budget.frameBufferBytes
        heapPoolBytes=$heap;engineBytes=$run.engineBytes;startupBytes=$s[0].settledBytes
        setupImmediateBytes=$s[2].immediateBytes;setupSettledBytes=$s[2].settledBytes
        reviewImmediateBytes=$s[3].immediateBytes;reviewSettledBytes=$s[3].settledBytes
        homeReturnImmediateBytes=$s[4].immediateBytes;homeReturnSettledBytes=$s[4].settledBytes
        sampledPeakBytes=($s|Measure-Object sampledPeakBytes -Maximum).Maximum;settleMs=$run.settleMs
    }
}
$rows|Export-Csv -NoTypeInformation -Encoding utf8 $Csv
Write-Output "PASS five StudioFlow memory profiles ($Csv)"

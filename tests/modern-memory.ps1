# Run with the same dependencies as tests/flow-memory.ps1.
param([Parameter(Mandatory=$true)][string]$Cli,[string]$Csv)
$ErrorActionPreference='Stop'
$c=(Resolve-Path $Cli).Path
$w=(New-Item -ItemType Directory -Force "$PSScriptRoot/build/compare").FullName
$repo=Split-Path $PSScriptRoot -Parent
if(!$Csv){$Csv="$w/modern-memory.csv"}
$rows=foreach($case in "classic","modern","volt","lazy","pinned","lru","small"){
 $d="$w/check-$case"
 $b="$w/checkarm-$case"
 $file="$w/$case.xml"
 $pages=@('cells','settings','home','settings','cells','home')
 if($case -in 'classic','modern'){
    $xml=(Get-Content $repo/samples/ModernKit/project.xml -Raw)
    if($case -eq 'classic'){$xml=$xml.Replace(' variant="modern"','')}
    $pages=@('home')
 }else{
    $xml=Get-Content $repo/samples/Volt/project.xml -Raw
    if($case -ne 'volt'){$xml=$xml.Replace('<Screens startup=',$(if($case -eq 'lru'){'<Screens cachePages="1" startup='}else{'<Screens cachePages="0" startup='}))}
    if($case -eq 'pinned'){$xml=$xml.Replace('<Screen id="home"','<Screen resident="true" id="home"')}
    if($case -eq 'small'){$xml=$xml.Replace('colorDepth="16"','colorDepth="16" heap="8192"')}
 }
 $xml|Set-Content -Encoding utf8 $file
 & $c generate $file --output $d|Out-Null
 if($LASTEXITCODE){throw $case}
 $size= & "$repo/tools/test-arm.ps1" -Generated $d -BuildDir $b |Select-Object -Last 1
 Write-Host "$case $size"
 $result=(& py -B "$repo/tools/measure-arm.py" $d $b @pages) -join "`n"|ConvertFrom-Json
 if($LASTEXITCODE){throw $case}
 $map=(& py -B "$repo/tools/firmware.py" map "$b/ui.map") -join "`n"|ConvertFrom-Json
 if($LASTEXITCODE){throw $case}
 $s=$result.samples
 if($case -in 'lazy','small' -and ($s[0].settledBytes -ne $s[-1].settledBytes -or $s[1].settledBytes -ne $s[-2].settledBytes)){throw "Heap drift $case"}
 $buffer=(Get-Content "$d/integration/budget.json" -Raw|ConvertFrom-Json).frameBufferBytes
 [pscustomobject][ordered]@{
    profile=$case;flashBytes=$map.flashBytes;staticRamIncludingHeapBytes=$map.ramBytes;displayBufferBytes=$buffer
    heapPoolBytes=$result.heapBytes;startupBytes=$s[0].settledBytes
    sampledPeakBytes=($s|Measure-Object sampledPeakBytes -Maximum).Maximum
    pages=($s.page -join '/');settledBytes=($s.settledBytes -join '/');immediateBytes=($s.immediateBytes -join '/')
 }
}
$rows|Export-Csv -Encoding utf8 -NoTypeInformation $Csv
"PASS seven ModernKit and Volt profiles ($Csv)"

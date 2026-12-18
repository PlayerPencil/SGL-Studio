param([Parameter(Mandatory=$true)][string]$Cli)
$ErrorActionPreference="Stop"
$Cli=(Resolve-Path $Cli).Path
$base=Split-Path $PSScriptRoot -Parent
$folder=Join-Path $PSScriptRoot "build/字体 测试"
New-Item -ItemType Directory -Force $folder | Out-Null
function Invoke-FontCheck {
    & $Cli @args
    if($LASTEXITCODE){throw "Failed $args"}
}
foreach($mode in "auto","none","mixed"){
    [xml]$doc=Get-Content "$base/samples/Volt/project.xml" -Raw -Encoding utf8
    foreach($font in $doc.Project.Fonts.Font){
        if($mode -eq "mixed"){
            if($font.id -eq "big"){$font.bpp="1";$font.compression="none"}
            if($font.id -eq "cn"){$font.bpp="2";$font.compression="rle";$font.SetAttribute("charset","测")}
        }else{$font.compression=$mode}
    }
    $xml="$folder/$mode.xml"
    $doc.Save($xml)
    Invoke-FontCheck generate $xml --output "$folder/$mode"
    $fonts=Get-Content "$folder/$mode/fonts.json" -Raw | ConvertFrom-Json
    if($fonts.Count -ne 8 -or ($fonts|Where-Object id -eq "big").glyphs -ne 11){throw "Subset failed"}
    if($mode -eq "mixed"){
        if(($fonts|Where-Object id -eq "cn").glyphs -ne 28 -or ($fonts|Where-Object id -eq "big").bpp -ne 1){throw "Mixed depth failed"}
        Invoke-FontCheck render $xml --set soc=42 --output "$folder/mixed.png"
        $doc.Project.Fonts.Font[0].bpp="1";$doc.Project.Fonts.Font[0].compression="rle"
        $doc.Save("$folder/invalid.xml")
        & $Cli check "$folder/invalid.xml" *> $null
        if($LASTEXITCODE -ne 1){throw "Invalid 1bpp RLE was accepted"}
    }else{
        foreach($page in "home","cells","settings"){
            $png="$folder/$page-$mode.png"
            Invoke-FontCheck render $xml --screen $page --set soc=42 --output $png
            if($mode -eq "none" -and (Get-FileHash $png).Hash -ne (Get-FileHash "$folder/$page-auto.png").Hash){throw "RLE mismatch: $page"}
        }
    }
}
Write-Output "PASS Volt subset, 3 pages RLE equivalence, mixed bpp, charset and validation"

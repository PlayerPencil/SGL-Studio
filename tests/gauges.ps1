# Run after integration.ps1 or independently with pwsh.
param([string]$Dotnet = "dotnet")
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$run = Join-Path $PSScriptRoot 'build/gauges'
New-Item -ItemType Directory -Force $run | Out-Null
@"
<Project name="Gauges">
  <Display width="640" height="240"/>
  <Variables>
    <Variable name="soc" type="uint8" min="0" max="100" value="85"/>
    <Variable name="power" type="uint16" value="3100" min="0" max="5000"/>
  </Variables>
  <Screens startup="home"><Screen id="home" bg="#101828">
    <Arc id="ring" bind="soc" startAngle="135" sweep="270" thickness="12" x="20" y="20" width="200" height="200" color="#14B8A6" bg="#334155"/>
    <Chart id="plot" x="230" y="50" width="400" height="110" min="0" max="5000" points="60" bind="power" history="300,900,450,1400,1900,2100,1800,1600,3000,3000,2900,2000,4500,2400,2000,2100,900,1200,1800,2300,2300,2000,1000,1700,3100,3300,2600,1000,3200,3500"/>
  </Screen></Screens>
</Project>
"@ | Set-Content "$run/gauges.xml" -Encoding utf8
& $Dotnet run --project "$repo/src/Cli" -- generate "$run/gauges.xml" --output "$run/generated"
if ($LASTEXITCODE) { throw 'Failed to generate widgets' }
$build = Join-Path $PSScriptRoot 'build/native'
& "$repo/native/build.ps1" -Generated "$run/generated" -BuildDir $build | Out-Null
$commands = @("frame $run/start.bmp","set soc 0","frame $run/empty.bmp","set soc 100","frame $run/full.bmp","set power 200","frame $run/updated.bmp","quit")
$output = $commands | & "$build/sgl_preview.exe"
if ($LASTEXITCODE -or $output[0] -ne 'READY' -or $output -contains 'ERR') { throw 'Native preview failed' }
Add-Type -AssemblyName System.Drawing
function Read-Pixel([string]$file, [int]$x, [int]$y) {
    $bitmap = [System.Drawing.Bitmap]::FromFile("$run/$file.bmp")
    try { return $bitmap.GetPixel($x,$y).ToArgb() } finally { $bitmap.Dispose() }
}
$bg = Read-Pixel start 1 1
$active = Read-Pixel full 119 26
$track = Read-Pixel empty 119 26
if ($active -eq $track -or $track -eq $bg -or (Read-Pixel full 119 212) -ne $bg) { throw 'Wrong arc track or bottom gap' }
if ((Read-Pixel start 119 26) -ne $active -or (Read-Pixel start 208 149) -ne $track) { throw 'Unexpected 85 percent arc geometry' }
if ((Get-FileHash "$run/full.bmp").Hash -eq (Get-FileHash "$run/updated.bmp").Hash) { throw 'Chart failed to advance' }
Write-Host "PASS native Arc and scrolling Chart. Frames in $run"

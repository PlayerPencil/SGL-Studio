# Run against a freshly exported samples/BatteryMonitor project.
param(
    [Parameter(Mandatory=$true)][string]$Generated,
    [string]$BuildDir = (Join-Path $PSScriptRoot 'build')
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1') -Generated $Generated -BuildDir $BuildDir
Push-Location -LiteralPath $BuildDir
try {
    $steps = @(
        'get soc=85', 'frame start.bmp', 'set soc 12', 'click 680 300', 'get soc=17',
        'down 220 295', 'move 390 295', 'up 390 295', 'get soc=51', 'frame changed.bmp',
        'get running=1', 'click 190 405', 'get running=0', 'click 640 405',
        'click 220 320', 'get soc=85', 'frame settings.bmp', 'click 500 320',
        'click 680 300', 'get soc=90', 'quit'
    )
    $actual = @($steps | ForEach-Object { ($_ -split '=')[0] } | & .\sgl_preview.exe)
    if ($LASTEXITCODE -ne 0 -or $actual.Count -ne ($steps.Count + 1) -or $actual[0] -ne 'READY') {
        throw "Unexpected preview response: $actual"
    }
    for ($i = 0; $i -lt $steps.Count; $i++) {
        $expected = 'OK'
        if ($steps[$i].Contains('=')) { $expected += ' ' + ($steps[$i] -split '=')[1] }
        if ($actual[$i+1] -ne $expected) { throw "Failed $($steps[$i]), received $($actual[$i+1])" }
    }
    $frames = 'start.bmp','changed.bmp','settings.bmp'
    foreach ($frame in $frames) {
        if ((Get-Item $frame).Length -ne (54 + 800 * 480 * 4)) { throw "Invalid frame $frame" }
    }
    if (@(Get-FileHash -LiteralPath $frames | Select-Object -ExpandProperty Hash -Unique).Count -ne 3) {
        throw 'Expected three distinct frames'
    }
    Write-Output 'PASS BatteryMonitor: native click, drag, switch, navigation, variable update and three frames.'
}
finally { Pop-Location }

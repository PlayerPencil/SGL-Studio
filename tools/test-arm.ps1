param(
    [Parameter(Mandatory=$true)][string]$Generated,
    [string]$BuildDir = (Join-Path $PSScriptRoot 'build')
)
$ErrorActionPreference = 'Stop'
function Invoke-Checked([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command failed ($LASTEXITCODE)" }
}
$tool = Join-Path $PSScriptRoot 'firmware.py'
$header = Get-Content -Raw (Join-Path $Generated 'ui.h')
$entryPoints = @()
if($header.Contains('#define UI_HAS_KEYS')){$entryPoints+='-Wl,-u,ui_input'}
if($header.Contains('#define UI_HAS_TICK')){$entryPoints+='-Wl,-u,ui_tick'}
Invoke-Checked 'python' @('-B', $tool, 'export', $Generated)
Invoke-Checked 'cmake' @('-S', (Join-Path $Generated 'integration'), '-B', $BuildDir, '-G', 'Ninja',
    '-DCMAKE_SYSTEM_NAME=Generic', '-DCMAKE_TRY_COMPILE_TARGET_TYPE=STATIC_LIBRARY',
    '-DCMAKE_C_COMPILER=arm-none-eabi-gcc', '-DCMAKE_C_FLAGS=-mcpu=cortex-m3 -mthumb -Os -ffunction-sections -fdata-sections')
Invoke-Checked 'cmake' @('--build', $BuildDir, '--parallel', '6')
Push-Location -LiteralPath $BuildDir
try {
    Invoke-Checked 'arm-none-eabi-gcc' ($entryPoints + @('-mcpu=cortex-m3', '-mthumb', '-nostartfiles', '--specs=nosys.specs',
        '-Wl,--gc-sections,-Map=ui.map', '-T', (Join-Path $PSScriptRoot 'link-test.ld'),
        'libsgl_studio_ui.a', '-lm', '-o', 'ui.elf'))
    $size = Invoke-Checked 'arm-none-eabi-size' @('ui.elf')
    $fields = $size[-1].Trim() -split '\s+'
    $report = (Invoke-Checked 'python' @('-B', $tool, 'map', 'ui.map')) -join "`n" | ConvertFrom-Json
    if ($report.flashBytes -ne ([long]$fields[0] + [long]$fields[1]) -or
        $report.ramBytes -ne ([long]$fields[1] + [long]$fields[2])) { throw 'GNU size and MAP disagree' }
    Write-Output "PASS link-only Cortex-M3: Flash $($report.flashBytes) B, RAM $($report.ramBytes) B"
}
finally { Pop-Location }

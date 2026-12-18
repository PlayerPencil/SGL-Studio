# Run with pwsh -File tests/integration.ps1 [-Dotnet <path to dotnet.exe>].
param([string]$Dotnet = "dotnet")
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $false
$repo = Split-Path $PSScriptRoot -Parent
$run = Join-Path $PSScriptRoot ("build/" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $run | Out-Null
$cli = Join-Path $repo "src/Cli/bin/Debug/net10.0-windows/sglc.dll"
$sample = Join-Path $repo "samples/BatteryMonitor/project.xml"
$counter = Join-Path $repo "samples/Counter/project.xml"
$base = Get-Content $counter -Raw -Encoding utf8

function Invoke-SglCli {
    $result = & $Dotnet $cli @args
    if ($LASTEXITCODE) { throw "CLI failed: $args" }
    return $result
}
function Assert-Result($ok, [string]$context) {
    if (!$ok) { throw "Failed: $context" }
    Write-Host "PASS $context"
}
function Test-Rejection([string]$xml, [string]$context) {
    $path = Join-Path $run 'invalid.xml'
    Set-Content $path $xml -Encoding utf8
    & $Dotnet $cli check $path *> $null
    Assert-Result ($LASTEXITCODE -eq 1) $context
}

& $Dotnet build "$repo/src/Cli" --nologo
if ($LASTEXITCODE) { throw "Build failed" }
Invoke-SglCli check $sample
Test-Rejection ($base.Replace('bind="count"', 'bind="unknown"')) 'Unknown binding'
Test-Rejection ($base.Replace('bind="count"', 'bind="count" mode="TwoWay"')) 'Read-only label'
Test-Rejection ($base.Replace('format="%d"', 'format="%d%n"')) 'Malformed format'
Test-Rejection ($base.Replace('id="plus"', 'id="counter"')) 'Duplicate id'
Test-Rejection ($base.Replace('value="0"', 'value="100"')) 'Initial value outside limits'
Test-Rejection ($base.Replace('variable="count"', 'variable="unknown"')) 'Unknown event variable'
Test-Rejection ($base.Replace('<Increment variable="count" value="1"/>','<Navigate target="none"/>')) 'Unknown screen'
Test-Rejection ('<!DOCTYPE Project [<!ENTITY demo "abc">]>'+$base) 'XML DTD'

$state = Invoke-SglCli simulate $sample --input socSlider=42 --click plus --click outputSwitch | ConvertFrom-Json
Assert-Result ($state.Values.soc -eq 47 -and $state.Values.running -eq 0 -and $state.bindings.socText -eq "47%" -and $state.bindings.socBar -eq '47') 'Slider and switch writeback, label and progress subscription'
$state = Invoke-SglCli simulate $sample --set soc=120 --click details | ConvertFrom-Json
Assert-Result ($state.Screen -eq 'settings' -and $state.Values.soc -eq 100 -and $state.bindings.level.EndsWith('100%')) 'Saturation and navigation'
$state = Invoke-SglCli simulate "$repo/samples/Components/project.xml" --set v2=3402 | ConvertFrom-Json
Assert-Result (($state.bindings | ConvertTo-Json) -match '3402') 'External components'
$mem = Invoke-SglCli analyze $sample | ConvertFrom-Json
Assert-Result ($mem.fullFrameBytes -eq 768000 -and $mem.tenLineBytes -eq 16000) 'RGB565 buffer sizes'

$custom = Join-Path $run 'custom.xml'
$generated = Join-Path $run 'custom'
$xml = $base.Replace('</Event>', '<Call function="on_step"/></Event>').Replace('</Screen>','<Arc id="gauge" width="40" height="40" bind="count"/><Line id="line" width="20" height="6"/><Slider id="read" x="10" y="190" height="24" width="200" bind="count" mode="OneWay"/></Screen>')
Set-Content $custom $xml -Encoding utf8
$state = Invoke-SglCli simulate $custom --input read=72 | ConvertFrom-Json
Assert-Result ($state.Values.count -eq 0) 'OneWay slider cannot update model'
Invoke-SglCli generate $custom --output $generated
$hooks = Join-Path $generated 'user/ui_events.c'
$headers = Get-ChildItem $generated -Recurse -File -Include '*.c','*.h'
foreach ($file in $headers) {
    $head = Get-Content $file.FullName -Encoding utf8 -TotalCount 10 | Out-String
    Assert-Result ($head.Contains('由 SGL Studio 自动生成') -and $head.Contains('@author    SGL Studio') -and !$head.Contains('@copyright')) "Generator credit: $($file.Name)"
}
Add-Content $hooks '/* User marker */'
$hash = (Get-FileHash $hooks).Hash
Invoke-SglCli generate $custom --output $generated
Assert-Result ((Get-FileHash $hooks).Hash -eq $hash) 'User callback file retained byte-for-byte'
$sgl = Join-Path $repo 'third_party/sgl/source'
& gcc.exe -std=c99 -Werror=implicit-function-declaration "-I$sgl" "-I$sgl/include" -fsyntax-only "$generated/ui.c" $hooks
Assert-Result ($LASTEXITCODE -eq 0) 'Firmware C99 syntax with user hooks'

$battery = Join-Path $run 'battery'
Invoke-SglCli generate $sample --output $battery
$build = Join-Path $PSScriptRoot 'build/native'
& "$repo/native/build.ps1" -Generated $battery -BuildDir $build | Out-Null
$commands = @("get soc","frame $run/home.bmp","click 200 405","get running","set running 1","tick 900","frame $run/restored.bmp","click 380 295","get soc","click 640 404","frame $run/settings.bmp","click 220 330","get soc","click 500 330","click 690 295","get soc","set soc -10","get soc","set power -9000","get power","quit")
$replies = $commands | & "$build/sgl_preview.exe"
Assert-Result ($LASTEXITCODE -eq 0 -and $replies[0] -eq 'READY' -and $replies -notcontains 'ERR') 'Native preview process'
$values = ($replies | Where-Object { $_ -match '^OK -?[0-9]+$' }) -join ','
Assert-Result ($values -eq 'OK 85,OK 0,OK 49,OK 85,OK 90,OK 0,OK -5000') "Native touch, navigation, readback and bounds ($values)"
Assert-Result ((Get-FileHash "$run/home.bmp").Hash -ne (Get-FileHash "$run/settings.bmp").Hash) 'Rendered screens differ'
Assert-Result ((Get-FileHash "$run/home.bmp").Hash -eq (Get-FileHash "$run/restored.bmp").Hash) 'Model override during switch animation'
Write-Host "Artifacts: $run"

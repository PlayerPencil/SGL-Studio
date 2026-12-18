param(
    [Parameter(Mandatory=$true)][string]$Generated,
    [string]$BuildDir = (Join-Path $PSScriptRoot 'build')
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $Generated).Path
if (!(Test-Path -LiteralPath (Join-Path $source 'ui.c'))) { throw 'ui.c missing, export project first' }
$generator = if (Get-Command ninja.exe -ErrorAction SilentlyContinue) { 'Ninja' } else { 'MinGW Makefiles' }
& cmake.exe -S $PSScriptRoot -B $BuildDir -G $generator "-DGENERATED:PATH=$source" -DCMAKE_C_COMPILER=gcc -DCMAKE_BUILD_TYPE=Release
if ($LASTEXITCODE -ne 0) { throw 'SGL preview configuration failed' }
& cmake.exe --build $BuildDir --parallel 6
if ($LASTEXITCODE -ne 0) { throw 'SGL preview build failed' }

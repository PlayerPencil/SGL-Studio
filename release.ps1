param(
    [string]$Dotnet='dotnet',
    [string]$Destination=(Join-Path $PSScriptRoot 'dist/release'),
    [string]$Version='0.1.3'
)
$ErrorActionPreference='Stop'
if($Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$'){throw 'Use major.minor.patch'}
$Destination=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
$root=Join-Path $Destination "SGL-Studio-v$Version-win-x64"
if(Test-Path -LiteralPath $root){throw "Use a fresh destination to protect existing projects: $root"}
$app=Join-Path $root 'app'
$dotExe=(Get-Command $Dotnet -ErrorAction Stop).Source
$headers=Get-ChildItem (Join-Path (Split-Path $dotExe) 'packs/Microsoft.NETCore.App.Host.win-x64') -Filter hostfxr.h -Recurse|Where-Object {$_.FullName -match '\\10\.'}|Sort-Object FullName -Descending|Select-Object -First 1
if(!$headers){throw 'Install .NET 10 Windows x64 SDK including hostfxr.h'}
Get-Command g++,windres -ErrorAction Stop|Out-Null
& "$PSScriptRoot/publish.ps1" -Dotnet $dotExe -Destination $app -Version $Version
& "$PSScriptRoot/native/package.ps1" -App $app
$build=Join-Path $PSScriptRoot "src/Launcher/obj/$Version"
New-Item -ItemType Directory -Force -Path $build|Out-Null
Push-Location "$PSScriptRoot/src/Launcher"
try{
    Set-Content "$build/version.h" -Encoding ascii -Value ("#define VER_NUM "+$Version.Replace('.',',')+",0"),("#define VER_STR " + [char]34+$Version+[char]34)
    # MinGW may misdecode non-ASCII destination names. Link locally and let .NET copy the result.
    $relativeBuild="obj/$Version"
    & windres -I $relativeBuild -i studio.rc -o "$relativeBuild/resources.o" -O coff
    if($LASTEXITCODE){throw 'resource compilation failed'}
    & g++ -std=c++17 -Os -s -municode -mwindows -static -I $headers.DirectoryName main.cpp "$relativeBuild/resources.o" -o "$relativeBuild/SglStudio.exe"
    if($LASTEXITCODE){throw 'launcher build failed'}
    Copy-Item -LiteralPath "$build/SglStudio.exe" -Destination "$root/SglStudio.exe"
}finally{Pop-Location}
# The launcher hosts the managed application directly. Keep the framework and tools private.
Remove-Item -LiteralPath "$app/SglStudio.exe"
$examples=[ordered]@{Helio='澜光微网';Volt='储能仪表';StudioFlow='主题与页面调度';PowerLab='储能测试台';ModernKit='六控件对比';WidgetGallery='控件图鉴';BatteryMonitor='电池监控';Components='组件复用';BatteryCard='电池组件设计';Counter='计数器'}
foreach($id in $examples.Keys){
    $folder=Join-Path "$root/示例" $examples[$id]
    New-Item -ItemType Directory -Path $folder -Force|Out-Null
    foreach($item in Get-ChildItem -LiteralPath "$app/samples/$id" -File){
        $leaf=if($item.Name -eq 'project.xml'){$examples[$id]+'.sglproj'}else{$item.Name}
        Copy-Item -LiteralPath $item.FullName -Destination (Join-Path $folder $leaf)
    }
}
$zip="$root.zip"
if(Test-Path -LiteralPath $zip){throw "Archive already exists: $zip"}
[IO.Compression.ZipFile]::CreateFromDirectory($root,$zip,[IO.Compression.CompressionLevel]::Optimal,$false,[Text.Encoding]::UTF8)
$hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256","$hash  $(Split-Path $zip -Leaf)"+[Environment]::NewLine,[Text.Encoding]::ASCII)
Write-Host "Release: $zip"

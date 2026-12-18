param([string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$project = Join-Path $repo 'samples/WidgetGallery/project.xml'
$run = Join-Path $PSScriptRoot 'build/extra-widgets'
$generated = Join-Path $run 'generated'
$native = Join-Path $run 'host'
[xml]$doc = Get-Content $project -Raw -Encoding utf8
$kinds = @($doc.SelectNodes('//Screens/Screen//*[@width]') | ForEach-Object LocalName | Sort-Object -Unique)
if ($kinds.Count -ne 69) { throw "Expected 69 widget types, got $($kinds.Count)" }
& $Dotnet run --project "$repo/src/Cli" -- generate $project --output $generated
if ($LASTEXITCODE) { throw 'Gallery generation failed' }
Copy-Item -LiteralPath "$repo/samples/WidgetGallery/mark.png" -Destination $run -Force
$invalid = Join-Path $run 'invalid.xml'
foreach ($case in @(
    @{kind='Table'; key='columns'; invalid='9'},
    @{kind='NumberKeyboard'; key='target'; invalid='missingTextEditor'},
    @{kind='TabView'; key='items'; invalid='1|2|3|4|5|6|7|8|9'}
)) {
    $bad = $doc.Clone()
    $bad.SelectSingleNode("//$($case.kind)").SetAttribute($case.key, $case.invalid)
    $bad.Save($invalid)
    $errors = & $Dotnet run --no-build --project "$repo/src/Cli" -- check $invalid 2>&1
    if (!$LASTEXITCODE -or "$errors" -notmatch $case.kind) { throw "Unexpected validation result for $($case.kind) $errors" }
}
& "$repo/native/build.ps1" -Generated $generated -BuildDir $native
$commands = @(
    'get enabled', 'click 718 438', 'click 65 105', 'get enabled',
    'click 710 108', 'get power', 'click 710 208', 'get level',
    'screen inputPad', 'click 620 240', 'get entry'
)
$pages = @($doc.Project.Screens.Screen | ForEach-Object id)
foreach ($page in $pages) {
    $commands += @("screen $page", 'tick 500', "frame $page.bmp")
}
$commands += 'quit'
Push-Location $run
try {
    foreach ($page in $pages) {
        if (Test-Path -LiteralPath "$page.bmp") { Remove-Item -LiteralPath "$page.bmp" }
    }
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $reply = @($commands | & "$native/sgl_preview.exe")
    $timer.Stop()
    if ($LASTEXITCODE -or $reply[0] -ne 'READY' -or $reply.Count -ne ($commands.Count + 1) -or $reply -contains 'ERR') {
        throw "Preview failed with exit code $LASTEXITCODE. Replies $reply"
    }
    $values = ($reply | Where-Object { $_ -match '^OK -?\d+$' }) -join ','
    if ($values -ne 'OK 1,OK 0,OK 77,OK 2,OK 8') { throw "Unexpected native binding results $values" }
    $hashes = foreach ($page in $pages) {
        $f = Get-Item -LiteralPath "$page.bmp"
        if ($f.Length -ne (54 + 800*480*4)) { throw "Invalid native frame $page" }
        (Get-FileHash $f.FullName).Hash
    }
    if (@($hashes | Sort-Object -Unique).Count -ne $pages.Count) { throw 'Duplicate native frame' }
    Write-Host "PASS $($kinds.Count) widget types, $($pages.Count) native pages, navigation and four binding writes, $($timer.ElapsedMilliseconds) ms"
} finally { Pop-Location }

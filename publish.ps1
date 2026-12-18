param([string]$Dotnet='dotnet',[string]$Version='0.1.0',[string]$Destination=(Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference='Stop'
$Destination=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
Push-Location $PSScriptRoot
try {
    foreach($name in 'Cli','Mcp','App'){
        & $Dotnet publish "src/$name" -c Release -r win-x64 --self-contained true -o $Destination --nologo -p:DebugType=None "-p:Version=$Version" -p:IncludeSourceRevisionInInformationalVersion=false
        if($LASTEXITCODE){throw "$name publish failed"}
    }
    foreach($skill in 'sgl-studio','sgl-studio-beautify'){
        $skillPath=Join-Path $Destination "skills/$skill"
        New-Item -ItemType Directory -Path $skillPath -Force | Out-Null
        foreach($part in 'SKILL.md','agents','assets','references','scripts'){
            $source="skills/$skill/$part"
            if(Test-Path -LiteralPath $source){
                Copy-Item -LiteralPath $source -Destination $skillPath -Recurse -Force
            }
        }
    }
    foreach($dir in 'native','third_party/sgl','tools','schemas','sdk','docs'){
        New-Item -ItemType Directory -Path (Join-Path $Destination $dir) -Force | Out-Null
    }
    foreach($path in 'native/CMakeLists.txt','native/preview.c','native/build.ps1','third_party/sgl/LICENSE','tools/README.md','tools/firmware.py','tools/sources.cmake','schemas/sgl.xsd','sdk/sgl_studio.py','README.md','FEATURES.md','native/README.md','docs/SGL-69.html','docs/SGL-69.csv','docs/StudioFlow.md','docs/widget-cost.csv','docs/Modern.md','docs/Buffers.md','docs/volt-buffers.csv','docs/volt-refresh.json','docs/volt-instructions.json','docs/flow-memory.csv','docs/modern-memory.csv','docs/Kit-Before.png','docs/Kit-After.png','docs/Studio.png'){
        Copy-Item -LiteralPath $path -Destination (Join-Path $Destination $path) -Force
    }
    foreach($path in 'source','cmake'){
        Copy-Item -LiteralPath "third_party/sgl/$path" -Destination (Join-Path $Destination 'third_party/sgl') -Recurse -Force
    }
    Write-Host "Ready: $Destination/SglStudio.exe"
} finally {Pop-Location}


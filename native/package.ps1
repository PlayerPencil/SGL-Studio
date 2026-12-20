param([Parameter(Mandatory)][string]$App)
$ErrorActionPreference='Stop'
$App=(Resolve-Path $App).Path
$downloads=New-Item -ItemType Directory -Force "$PSScriptRoot/obj/downloads"
$stage=New-Item -ItemType Directory "$PSScriptRoot/obj/$([guid]::NewGuid().ToString('N'))"
$native="$App/native"
$revision='3d75aa81765c1231b00a54249e3febb3619f0fb0'
$archive="$downloads/tinycc-$revision.tar.gz"
if(!(Test-Path $archive)){Invoke-WebRequest "https://codeload.github.com/TinyCC/tinycc/tar.gz/$revision" -OutFile $archive}
if((Get-FileHash $archive).Hash -ne '06ACD940A72FAE3A1E36BECDDA72B150E0796FE8C1F80396F0807168376FF5E2'){throw 'TinyCC checksum mismatch'}
Push-Location $stage.FullName
try{
    Copy-Item $archive $native
    & tar.exe -xf $archive
    if($LASTEXITCODE){throw 'TinyCC extraction failed'}
    Copy-Item "tinycc-$revision/COPYING" "$native/TinyCC-LGPL.txt"
    Push-Location "tinycc-$revision/win32"
    try {
        & ./build-tcc.bat -t x86_64
        if($LASTEXITCODE -or !(Test-Path lib/libtcc1.a)){throw 'TinyCC build failed'}
        & ./build-tcc.bat -x i386
        if($LASTEXITCODE -or !(Test-Path lib/i386-win32-libtcc1.a)){throw '32-bit profiler compiler failed'}
    }finally{Pop-Location}
    Copy-Item "tinycc-$revision/win32" tcc -Recurse
    Copy-Item tcc/doc/tcc-win32.txt,tcc/tcc.exe,tcc/libtcc.dll,tcc/i386-win32-tcc.exe $native
    foreach($variant in 'official','studio'){
    $kitName=if($variant -eq 'studio'){'studio-kit'}else{'preview-kit'}
    $prefix=if($variant -eq 'studio'){'studio-'}else{''}
    $engineDir=if($variant -eq 'studio'){'engine'}else{'third_party/sgl'}
    $variantDir=New-Item -ItemType Directory "$stage/$variant"
    Push-Location $variantDir.FullName
    try {
    Copy-Item "$stage/tcc" tcc -Recurse
    Copy-Item "$App/$engineDir" sgl -Recurse
    Copy-Item "$native/preview.c" .
    foreach($f in Get-ChildItem sgl -File -Recurse -Include *.c,*.h){
        $buf=[IO.File]::ReadAllBytes($f.FullName)
        if($buf.Length -ge 3 -and $buf[0] -eq 239 -and $buf[1] -eq 187 -and $buf[2] -eq 191){
            [IO.File]::WriteAllBytes($f.FullName,$buf[3..($buf.Length-1)])
        }
    }
    # Upstream defines two lwmem_get_size signatures when stats are enabled.
    # Rename only the stats wrapper in the disposable preview copy.
    foreach($ext in 'c','h'){
        $path=(Resolve-Path "sgl/source/mm/lwmem/lwmem.$ext").Path
        [IO.File]::WriteAllText($path,([IO.File]::ReadAllText($path) -replace 'size_t\s+lwmem_get_size\(lwmem_stats_t','void lwmem_get_size(lwmem_stats_t').Replace('lwmem_get_size(lwmem_stats_t* stats)','studio_lwmem_stats(lwmem_stats_t* stats)'))
    }
    New-Item -ItemType Directory kit,kit/tcc|Out-Null
    Copy-Item tcc/include,tcc/lib kit/tcc -Recurse
    Copy-Item preview.c kit
    foreach($depth in 8,16,24,32){
        [IO.File]::WriteAllText("$variantDir/sources.txt",'')
        & cmake "-DSGL_ROOT=$variantDir/sgl" "-DSGL_PANEL_PIXEL_DEPTH=$depth" -P "$PSScriptRoot/CMakeLists.txt"
        if($LASTEXITCODE){throw "SGL configuration failed: $depth"}
        $files=Get-Content sources.txt
        & ./tcc/tcc.exe -w -r -DSGL_STUDIO_SIMD=0 -I. -Isgl/source -Isgl/source/include -D__MINGW32__ -DCONFIG_SGL_FOCUSED_WIDTH=2 '-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)' @files -o engine.o
        if($LASTEXITCODE){throw "SGL engine failed: $depth"}
        New-Item -ItemType Directory "kit/$depth"|Out-Null
        Copy-Item sgl_config.h,engine.o "kit/$depth"
        & ./tcc/i386-win32-tcc.exe -w -r -DSGL_STUDIO_SIMD=0 -I. -Isgl/source -Isgl/source/include -D__MINGW32__ -DLWMEM_CFG_ENABLE_STATS=1 -DCONFIG_SGL_FOCUSED_WIDTH=2 '-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)' @files -o "$native/${prefix}profile-$depth.o"
        if($LASTEXITCODE){throw "32-bit SGL profiler failed: $depth"}
    }
    foreach($file in Get-ChildItem sgl/source -Filter *.h -Recurse){
        $dest=Join-Path "$variantDir/kit" ([IO.Path]::GetRelativePath($variantDir.FullName,$file.FullName))
        New-Item -ItemType Directory -Force (Split-Path $dest)|Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $dest
    }
    [IO.Compression.ZipFile]::CreateFromDirectory("$variantDir/kit","$native/$kitName.zip")
    }finally{Pop-Location}
    }
}finally{
    Pop-Location
    if($stage.Parent.FullName -eq (Resolve-Path "$PSScriptRoot/obj").Path -and $stage.Name -match '^[a-f0-9]{32}$'){Remove-Item -LiteralPath $stage.FullName -Recurse -Force}
}

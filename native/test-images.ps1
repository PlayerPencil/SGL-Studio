param(
    [string]$Cli = (Join-Path $PSScriptRoot '../src/Cli/bin/Debug/net10.0-windows/sglc.exe'),
    [string]$BuildDir = (Join-Path $PSScriptRoot 'build/pictures')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$dir = (New-Item -ItemType Directory -Force -Path $BuildDir).FullName
$bitmap = [Drawing.Bitmap]::new(64,32)
for ($y=0;$y -lt 32;$y++){
    for ($x=0;$x -lt 64;$x++){
        $color = if ($x -lt 16) { [Drawing.Color]::Red } elseif ($x -lt 32){[Drawing.Color]::Transparent} else {[Drawing.Color]::FromArgb(255,$x*4,$y*8,90)}
        $bitmap.SetPixel($x,$y,$color)
    }
}
$bitmap.Save("$dir/sample.png",[Drawing.Imaging.ImageFormat]::Png)
$bitmap.Dispose()
$defs = @(
    'format="RGB565"', 'format="RGB565" compression="rle" storage="external"',
    'format="RGB565" compression="qoi"', 'format="auto"', 'format="ARGB8888" compression="rle"',
    'format="ARGB4444"', 'format="ARGB2222"', 'format="RGB888"', 'format="RGB332"'
)
$assets = ''; $widgets = ''
for ($i=0;$i -lt $defs.Count;$i++) {
    $assets += '<Image id="pic'+$i+'" src="sample.png" '+$defs[$i]+'/>'
    $widgets += '<Image id="view'+$i+'" src="pic'+$i+'" x="'+($i%3*64)+'" y="'+([math]::Floor($i/3)*32)+'" width="64" height="32"/>'
}
$project = '<Project name="pictures"><Display width="256" height="192" colorDepth="16" bufferLines="8" buffers="2" cache="512" heap="32768" filesystem="ramfs"/><Variables><Variable name="sel" type="uint8" value="1"/></Variables><Images>'+$assets+'</Images><Screens startup="mainPage"><Screen id="mainPage" bg="#0000FF">'+$widgets+'<Image id="multi" images="pic0,pic1" imageIndex="{sel}" x="0" y="110" width="32" height="16"/><Rect id="panel" pixmap="pic0" x="40" y="110" width="32" height="16"/><Gif id="movie" src="pic0" x="80" y="110" width="32" height="16"/><Sprite id="sprite" src="pic0" x="120" y="110" width="32" height="16"/><UnzipImage id="unzip" src="pic0" x="160" y="110" width="32" height="16"/><ImageExt id="extended" src="pic0" x="0" y="140" width="32" height="16"/></Screen></Screens></Project>'
[IO.File]::WriteAllText("$dir/project.xml",$project)
& $Cli generate "$dir/project.xml" --output "$dir/generated"
if ($LASTEXITCODE) { throw 'Export failed' }
& (Join-Path $PSScriptRoot 'build.ps1') -Generated "$dir/generated" -BuildDir "$dir/native"
Push-Location -LiteralPath $dir
try {
    $out = @('frame screen.bmp','quit' | & ./native/sgl_preview.exe)
    if (($out -join ',') -ne 'READY,OK,OK') { throw "Bad protocol result $out" }
    $screen = [Drawing.Bitmap]::FromFile("$dir/screen.bmp")
    try {
        for ($y=0;$y -lt 32;$y++){
            for ($x=0;$x -lt 64;$x++){
                $expected=$screen.GetPixel($x,$y)
                foreach($dx in 64,128){
                    if($expected.ToArgb() -ne $screen.GetPixel(($x+$dx),$y).ToArgb()){ throw "RGB565 pixel mismatch $x $y $dx" }
                }
            }
        }
        foreach($i in 3,4,5,6){
            $pixel=$screen.GetPixel(($i%3*64+25),([math]::Floor($i/3)*32+12))
            if($pixel.B -lt 245 -or $pixel.R -gt 10){throw "Alpha mismatch $i $pixel"}
        }
        if($screen.GetPixel(8,8).R -lt 245){throw 'Red missing'}
    } finally {$screen.Dispose()}
    Write-Output 'PASS: RGB565 raw, RLE and QOI match, alpha and image variants rendered.'
} finally { Pop-Location }

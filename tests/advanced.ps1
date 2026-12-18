param([string]$Dotnet='dotnet')
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
$run=Join-Path $PSScriptRoot 'build/advanced'
$gen=Join-Path $run ('ui-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
$hostdir=Join-Path $run 'host'
$project=Join-Path $run 'project.xml'
$cli=Join-Path $repo 'src/Cli'
$sgl=Join-Path $repo 'third_party/sgl/source'
[xml]$doc=Get-Content "$repo/samples/WidgetGallery/project.xml" -Raw -Encoding utf8
New-Item $run -ItemType Directory -Force | Out-Null
Copy-Item "$repo/samples/WidgetGallery/mark.png" $run -Force
function Set-WidgetAttributes([string]$Kind,[hashtable]$Attrs) {
    $node=$doc.SelectSingleNode("//Screens/Screen//$Kind")
    if (!$node) { throw "Missing gallery widget $Kind" }
    foreach($name in $Attrs.Keys){ $node.SetAttribute($name,[string]$Attrs[$name]) }
}
Set-WidgetAttributes Gauge @{
    startAngle=135;sweep=270;scaleAngle=27;scaleStep=10;warningValue=80;arcWidth=4;pointerWidth=3;
    scaleWidth=2;scaleLength=10;hubRadius=6;textInterval=1;scaleColor='#B5C5D5';pointerColor='#FFCE5A';
    hubColor='#FFFFFF';textColor='#B0F6EF'
}
Set-WidgetAttributes Battery @{
    vertical=0;cells=6;lowColor='#EF4553';mediumColor='#FCC644';highColor='#14C6A1';
    chargingColor='#F3D273';borderColor='#D6E5F0';textColor='#FFFFFF'
}
Set-WidgetAttributes Chart @{
    grid='true';gridColor='#628296';gridAlpha=128;gridDashed='true';axisLabels='true';axisColor='#E2E8F0';
    axisTicks=1;pointShape='square';pointSize=3;plotMode='both';xStep=4;yStep=25;openAnim=0;fillAlpha=75;borderColor='#365469'
}
Set-WidgetAttributes Table @{
    columnWidths='98,140';columnAlign='left,right';header='true';zebra=1;cellPadding=8;
    lineColor='#5B7289';lineWidth=1;selectedRow=2;selectedColor='#137973';selectedTextColor='#FFFFFF';
    headerColor='#254968';borderColor='#6FA4BB';borderWidth=1
}
foreach($kind in 'Keyboard','NumberKeyboard'){
    Set-WidgetAttributes $kind @{
        buttonColor='#244663';buttonRadius=4;buttonBorderColor='#5980AC';buttonBorderWidth=1;
        borderWidth=1;borderColor='#49728C';color='#ACF2E8';onKey='app_key'
    }
}
Set-WidgetAttributes NumberKeyboard @{buttonMargin=3}
Set-WidgetAttributes Gif @{repeatCount=1;finishDelay=60;onStart='app_started';onReady='app_ready';onComplete='app_done'}
Set-WidgetAttributes GifDec @{repeatCount=2;bg='#17263B';onStart='app_started';onReady='app_ready';onComplete='app_done'}
Set-WidgetAttributes Avi @{fps=24;path='/missing.avi';onLoad='app_load'}
Set-WidgetAttributes FileDialog @{onConfirm='app_path';iconWidth=28}
foreach($kind in 'Explorer','FileBrowser'){
    Set-WidgetAttributes $kind @{onSelect='app_path';iconWidth=28;radius=6;selectedColor='#214555';pathColor='#2B465A';borderWidth=1;borderColor='#9AB5CD'}
}
$icon=$doc.SelectSingleNode('//Screens/Screen//Icon')
$ix=0
foreach($glyph in 'diamond','home','check','back','play','pause'){
    $extra=$icon.Clone()
    $extra.SetAttribute('id','symbol'+$ix)
    $extra.SetAttribute('x',[string](50+30*$ix));$extra.SetAttribute('y','400')
    $extra.SetAttribute('width','16');$extra.SetAttribute('height','16')
    $extra.SetAttribute('glyph',$glyph)
    [void]$icon.ParentNode.AppendChild($extra)
    $ix++
}
$doc.Save($project)
& $Dotnet run --project $cli -- generate $project --output $gen
if($LASTEXITCODE){throw 'CLI generation failed'}
$code=Get-Content "$gen/ui.c" -Raw
if([regex]::Matches($code,'static const sgl_icon_pixmap_t ui_icon_').Count -ne 6){throw 'Unexpected number of distinct glyphs'}
$hooks="$gen/user/ui_events.c"
$body=Get-Content $hooks -Raw -Encoding utf8
$body=$body.Replace('#include "../ui.h"', "#include `"../ui.h`"`n#include <stdio.h>")
$body=$body.Replace('(void)code;', 'printf("KEY %u\n",(unsigned)code);').Replace('(void)status;', 'printf("LOAD %d\n",status);')
$body=$body -replace '(void app_(started|ready|done)\(void\)\s*\{)', '$1 puts("GIF $2");'
Set-Content $hooks $body -Encoding utf8
$hash=(Get-FileHash $hooks).Hash
& $Dotnet run --no-build --project $cli -- generate $project --output $gen
if($LASTEXITCODE -or (Get-FileHash $hooks).Hash -ne $hash){throw 'User hooks were overwritten'}
& "$repo/native/build.ps1" -Generated $gen -BuildDir $hostdir | Out-Null
$flags=@('-std=c99','-Werror=implicit-function-declaration',"-I$sgl","-I$sgl/include","-I$gen","-I$hostdir")
& gcc.exe @flags -fsyntax-only "$gen/ui.c" "$gen/assets.c" $hooks
if($LASTEXITCODE){throw 'Embedded C build failed'}
& gcc.exe @flags -O2 -DSGL_STUDIO_PREVIEW=1 -DSGL_STUDIO_ENABLE_HOOKS=1 "$repo/native/preview.c" "$gen/ui.c" "$gen/assets.c" $hooks "$hostdir/libengine.a" -o "$run/hooks.exe"
if($LASTEXITCODE){throw 'Hook integration build failed'}
Push-Location $run
try {
    $commands=@('frame gauge.bmp','set power 15','frame low.bmp','screen inputPad','click 620 240','get entry','frame keypad.bmp',
        'screen reports','tick 500','frame chart.bmp','screen documents','frame table.bmp','screen pictures','tick 1000',
        'screen shapes','frame icons.bmp','screen drives','screen fileChoice','screen media','quit')
    $reply=@($commands | & ./hooks.exe)
    if($LASTEXITCODE -or $reply -contains 'ERR' -or $reply -notcontains 'KEY 56' -or $reply -notcontains 'OK 8' -or
       !($reply -match '^LOAD -?[1-9]\d*$') -or $reply -notcontains 'GIF started' -or $reply -notcontains 'GIF ready' -or $reply -notcontains 'GIF done'){
        throw "Unexpected SGL hook response $reply"
    }
    Add-Type -AssemblyName System.Drawing
    $table=[Drawing.Bitmap]::new("$run/table.bmp")
    try {
        $selected=$table.GetPixel(585,169)
        if($selected.G -lt 100 -or $selected.R -gt 40){throw "Missing table selection $selected"}
    } finally { $table.Dispose() }
    if((Get-FileHash gauge.bmp).Hash -eq (Get-FileHash low.bmp).Hash){throw 'Gauge did not update'}
} finally { Pop-Location }
foreach($case in @(
    @{kind='Gauge';attribute='scaleAngle';value='0'},
    @{kind='Battery';attribute='cells';value='33'},
    @{kind='Chart';attribute='gridColor';value='#AA00'},
    @{kind='Table';attribute='columnAlign';value='center'},
    @{kind='NumberKeyboard';attribute='onKey';value='if'},
    @{kind='FileDialog';attribute='onConfirm';value='app_key'}
)){
    $bad=$doc.Clone()
    $bad.SelectSingleNode("//Screens/Screen//$($case.kind)").SetAttribute($case.attribute,$case.value)
    $bad.Save("$run/bad.xml")
    $errors=& $Dotnet run --no-build --project $cli -- generate "$run/bad.xml" --output "$run/bad" 2>&1
    if(!$LASTEXITCODE){throw "Expected rejection for $($case.attribute)"}
}
Write-Host 'PASS advanced styles, keyboard input, GIF lifecycle, AVI missing-file callback, file selector linkage and callback preservation'

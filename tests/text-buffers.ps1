param([Parameter(Mandatory=$true)][string]$Cli)
$ErrorActionPreference='Stop'
$d=(New-Item -ItemType Directory -Force "$PSScriptRoot/build/text-buffers").FullName
@"
<Project name="Text">
 <Display width="320" height="240" bufferLines="9"/>
 <Variables>
  <Variable name="temp" type="int32" value="-1" min="-99" max="99"/>
  <Variable name="wide" type="int32" value="-2147483648"/>
  <Variable name="msg" type="string" value="ABC" capacity="8"/>
 </Variables>
 <Screens startup="home">
  <Screen id="home">
   <Label id="a" x="0" y="0" width="200" height="30" format="温度 %d%%" decimals="2" bind="temp"/>
   <Label id="b" x="0" y="40" width="200" height="30" format="%d" bind="wide"/>
   <Label id="c" x="0" y="80" width="200" height="30" bind="msg"/>
   <Label id="d" x="0" y="120" width="200" height="30" format="%% %d" expr="{wide}"/>
   <Chart id="lo" x="0" y="160" width="90" height="50" points="7" max="255" bind="wide"/>
   <Chart id="hi" x="100" y="160" width="90" height="50" points="7" max="256" bind="wide"/>
   <Chart id="std" x="200" y="160" width="90" height="50" points="7" grid="true" bind="wide"/>
  </Screen>
 </Screens>
</Project>
"@|Set-Content -Encoding utf8 "$d/project.xml"
& $Cli generate "$d/project.xml" --output "$d/out"|Out-Null
if($LASTEXITCODE){throw 'XML generation'}
$src=Get-Content "$d/out/ui.c" -Raw
foreach($token in 'text_obj_1_a[14]','text_obj_2_b[12]','text_obj_4_d[14]','uint8_t samples_obj_5_lo[7]','uint16_t samples_obj_6_hi[7]','int32_t samples_obj_7_std[7]'){
    if(!$src.Contains($token)){throw "Missing $token"}
}
if($src.Contains('text_obj_3_c')){throw 'String model duplicated'}
# Validate the actual formatted bytes before the first display frame.
$test=@"
    ui_show_home();
    if(strcmp(text_obj_1_a,"温度 -0.01%") || strcmp(text_obj_2_b,"-2147483648") || strcmp(text_obj_4_d,"% -2147483648")) abort();
    ui_set_temp(-99);
    ui_set_wide(2147483647);
    if(strcmp(text_obj_1_a,"温度 -0.99%") || strcmp(text_obj_2_b,"2147483647")) abort();
    if(samples_obj_5_lo[1]!=255 || samples_obj_6_hi[1]!=256 || samples_obj_7_std[6]!=100) abort();
"@
if(!$src.Contains('    ui_show_home();')){throw 'No startup hook'}
$src.Replace('    ui_show_home();',$test).Replace('#include <string.h>',"#include <stdlib.h>`n#include <string.h>")|Set-Content -Encoding utf8 "$d/out/ui.c"
& "$PSScriptRoot/../native/build.ps1" -Generated "$d/out" -BuildDir "$d/host"|Out-Null
$result='quit'|& "$d/host/sgl_preview.exe"
if($LASTEXITCODE -or $result -notcontains 'READY'){throw 'Formatted data mismatch'}
'PASS UTF-8, sign, decimal, escaped percent, integer limits, expression, native chart ranges'

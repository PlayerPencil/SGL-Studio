param([Parameter(Mandatory=$true)][string]$Cli)
$ErrorActionPreference='Stop'
$Cli=(Resolve-Path $Cli).Path
$repo=Split-Path $PSScriptRoot -Parent
$lab=Join-Path $repo 'samples/PowerLab/project.xml'
$dir=(New-Item -ItemType Directory -Force "$PSScriptRoot/build/features").FullName
$s=& $Cli simulate $lab --click start --tick 1000 --input cell=1 --input step=390 | ConvertFrom-Json
if($LASTEXITCODE -or $s.bindings.t -ne '33.4' -or $s.bindings.marginValue -ne '5.6' -or $s.bindings.voltage -ne '3257' -or $s.Values.status -ne '采样中'){throw 'PowerLab input'}
$s=& $Cli simulate $lab --click start --tick 1000 --event reset=longClicked --tick 1000 --set cells=20,40,60 --set index=2 | ConvertFrom-Json
if($LASTEXITCODE -or $s.Values.temp -ne 324 -or $s.bindings.voltage -ne '60'){throw 'PowerLab reset'}
& $Cli generate $lab --output "$dir/lab"
if($LASTEXITCODE){throw 'PowerLab generate'}
& "$repo/native/build.ps1" -Generated "$dir/lab" -BuildDir "$dir/native" | Out-Null
$r=@('get temp','click 120 430','tick 1000','get temp','click 320 431','tick 1500','get temp','down 640 430','tick 1800','up 640 430','get temp','quit') | & "$dir/native/sgl_preview.exe"
if($LASTEXITCODE -or (($r -match '^OK [0-9]+$') -join ',') -ne 'OK 324,OK 334,OK 334,OK 324'){throw "Touch replay $r"}
$keys=@('key 4','key 5','key 6','key 4','get limit','key 5','key 6','key 4','key 5','key 6','get enabled','key 4','key 5','key 6','key 4','get index','key 7','key 4','key 5','key 6','tick 1000','get temp','key 4','key 4','key 5','tick 800','key 6','get temp','quit')
$r=$keys | & "$dir/native/sgl_preview.exe"
if($LASTEXITCODE -or (($r -match '^OK [0-9]+$') -join ',') -ne 'OK 460,OK 0,OK 1,OK 334,OK 324'){throw "Key replay $r"}
Write-Output 'PASS focus, threshold, checkbox, dropdown, back, press and long release'
$navigation=@'
<Project name="Keys"><Display width="480" height="272"/>
<Variables><Variable name="v" type="uint8" value="50"/><Variable name="on" type="bool" value="false"/><Variable name="pos" type="uint8" value="0"/></Variables>
<Screens startup="first"><Screen id="first">
<Rect id="hidden" visible="false"><Button id="skip" focusOrder="1"><Event type="clicked"><Set variable="v" value="99"/></Event></Button></Rect>
<Slider id="slide" focusOrder="2" bind="v" mode="TwoWay" width="150" height="20"/>
<Switch id="flip" focusOrder="3" bind="on" mode="TwoWay" y="50"/>
<Roller id="roll" focusOrder="4" bind="pos" mode="TwoWay" y="100" height="110" items="one|two|three" selectedColor="#214568" alpha="240" borderColor="#333333" borderWidth="1"/>
<Button id="go" focusOrder="5" x="200"><Event type="clicked"><Navigate target="second"/></Event></Button>
</Screen><Screen id="second"><Button id="apply" focusOrder="1"><Event type="clicked"><Increment variable="v" value="10"/></Event></Button></Screen>
</Screens></Project>
'@
$navigation | Set-Content -Encoding utf8 "$dir/keys.xml"
& $Cli generate "$dir/keys.xml" --output "$dir/keygen"
if($LASTEXITCODE){throw 'Input generation'}
& "$repo/native/build.ps1" -Generated "$dir/keygen" -BuildDir "$dir/keyhost" | Out-Null
$keys=@('key 4','key 5','key 6','key 4','key 7','get v','key 4','key 5','key 6','get on','key 4','key 5','key 6','key 4','key 7','get pos','key 4','key 5','key 6','key 4','key 5','key 6','get v','quit')
$r=$keys | & "$dir/keyhost/sgl_preview.exe"
if($LASTEXITCODE -or (($r -match '^OK [0-9]+$') -join ',') -ne 'OK 51,OK 1,OK 1,OK 61'){throw "Key navigation $r"}
foreach($order in '0','1','16384'){
    $navigation.Replace('focusOrder="2"',('focusOrder="'+$order+'"')) | Set-Content -Encoding utf8 "$dir/bad-order.xml"
    & $Cli check "$dir/bad-order.xml" 2>&1 | Out-Null
    if(!$LASTEXITCODE){throw "Accepted invalid order $order"}
}
Write-Output 'PASS hidden item, slider, switch, roller, page change and invalid focus orders'
$xml=@'
<Project name="Expressions"><Display width="480" height="272"/>
<Variables><Variable name="a" type="int32" value="-12"/><Variable name="b" type="uint8" value="0"/></Variables>
<Screens startup="home"><Screen id="home" alpha="230">
<Rect id="panel" width="110" height="82" mainAlpha="220" borderColor="#FFFFFF" borderAlpha="200" borderWidth="2" bg="{a &lt; 0 ? '#546778' : '#284D65'}"/>
<Button id="plus" alpha="90" borderWidth="4" align="left" relativeTo="panel" anchor="center" text="Go"><Event type="pressed"><Increment variable="a" value="1"/></Event><Event type="released"><Hide target="panel"/></Event></Button>
<Label id="formula" x="{a+30}" y="100" expr="{(a*3 + 2)/2 + a/b}" decimals="2" align="right" offsetX="-2" color="{b ? '#FAFBFC' : '#0088AA'}"/>
<Line id="dash" x="20" y="200" x2="200" y2="230" thickness="2" dashed="true" dash="3" gap="5"/>
<Slider id="volume" x="190" width="25" height="120" direction="vertical" thickness="6" knobColor="#DD22FF"/>
<Progress id="load" y="175" fillGap="2" fillRadius="4" fillAlpha="128" trackAlpha="220"/>
<Arc id="arc" x="210" width="100" height="100" bg="{a ? '#334455' : '#112233'}" arcMode="ringSmooth" visible="{a != 0}" value="40"/>
<Chart id="curve" x="320" width="140" height="100" grid="true" axisLabels="true" plotMode="both" fill="false"/>
</Screen></Screens></Project>
'@
$path="$dir/test.xml"
$xml | Set-Content -Encoding utf8 $path
$s=& $Cli simulate $path --event plus=pressed | ConvertFrom-Json
if($LASTEXITCODE -or $s.bindings.formula -ne '-0.15'){throw "Formula $s"}
& $Cli render $path --output "$dir/frame.png"
if($LASTEXITCODE){throw 'Expression render'}
foreach($bad in 'unknownProp="1"','alpha="260"','align="wrong"','visible="{other}"','visible="{a / }"','visible="{a;}"'){
    $xml.Replace('alpha="90"',$bad) | Set-Content -Encoding utf8 $path
    & $Cli check $path 2>&1 | Out-Null
    if(!$LASTEXITCODE){throw "Accepted $bad"}
}
$xml | Set-Content -Encoding utf8 $path
Write-Output 'PASS PowerLab simulation, native touch, expressions, attributes and rejection tests'

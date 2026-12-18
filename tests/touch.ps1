param([Parameter(Mandatory=$true)][string]$Cli)
$ErrorActionPreference='Stop'
$Cli=(Resolve-Path $Cli).Path
$repo=Split-Path $PSScriptRoot -Parent
$dir=(New-Item -ItemType Directory -Force "$PSScriptRoot/build/touch").FullName
$xml=@'
<Project name="touch">
 <Display width="320" height="240" touchTolerance="10" touchTrigger="press" touchReleaseMs="80"/>
 <Variables><Variable name="count" type="int32" value="0" min="0" max="99"/></Variables>
 <Screens startup="home">
  <Screen id="home">
   <Button id="go" x="20" y="20" width="130" height="60" text="next"><Event type="clicked"><Navigate target="next"/></Event></Button>
   <Button id="add" x="80" y="130" width="160" height="60" text="+1"><Event type="clicked"><Increment variable="count" value="1"/></Event></Button>
  </Screen>
  <Screen id="next"><OnEnter><Increment variable="count" value="1"/></OnEnter></Screen>
 </Screens>
</Project>
'@
foreach($bad in @('touchTolerance="1"','touchTolerance="65"','touchReleaseMs="-1"','touchReleaseMs="201"','touchTrigger="bad"')){
    $key=$bad.Split('=')[0]
    ($xml -replace ($key+'="[^"]+"'),$bad)|Set-Content -Encoding utf8 "$dir/bad.xml"
    & $Cli check "$dir/bad.xml" 2>&1|Out-Null
    if(!$LASTEXITCODE){throw "Accepted $bad"}
}
& $Cli generate "$repo/samples/Counter/project.xml" --output "$dir/old"|Out-Null
if($LASTEXITCODE -or (Select-String -Path "$dir/old/ui.h" -Pattern 'UI_HAS_TOUCH')){throw 'Legacy project changed'}
foreach($mode in 'press','click'){
    $xml.Replace('touchTrigger="press"',('touchTrigger="'+$mode+'"'))|Set-Content -Encoding utf8 "$dir/$mode.xml"
    & $Cli generate "$dir/$mode.xml" --output "$dir/$mode"|Out-Null
    if($LASTEXITCODE){throw "Generate $mode"}
    $profile=Get-Content "$dir/$mode/hardware.json" -Raw|ConvertFrom-Json
    if($profile.touchTolerance -ne 10 -or $profile.touchReleaseMs -ne 80 -or $profile.touchTrigger -ne $mode){throw 'Profile mismatch'}
    & "$repo/native/build.ps1" -Generated "$dir/$mode" -BuildDir "$dir/host-$mode"|Out-Null
    $commands=@('down 100 150','move 106 158','up 106 158','get count','down 100 150','up 100 150','tick 100','get count',
        'down 100 150','move 111 150','up 111 150','tick 100','get count','down 50 50','get count','move 55 53','up 55 53','tick 100','get count','quit')
    $result=@($commands|& "$dir/host-$mode/sgl_preview.exe")
    $actual=($result -match '^OK [0-9]+$') -join ','
    $expected=if($mode -eq 'press'){'OK 0,OK 1,OK 1,OK 2,OK 2'}else{'OK 0,OK 1,OK 1,OK 1,OK 2'}
    if($LASTEXITCODE -or $result -contains 'ERR' -or $actual -ne $expected){throw "$mode $actual vs $expected"}
}
Write-Output 'PASS legacy, range, profile, tolerance, release bounce, navigation timing and regular actions'

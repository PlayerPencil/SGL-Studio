param([Parameter(Mandatory=$true)][string]$App)
$ErrorActionPreference='Stop'
$folder=New-Item -ItemType Directory -Force (Join-Path $PSScriptRoot 'build/web')
$path=Join-Path $folder.FullName ("smoke-"+[guid]::NewGuid()+".txt")
$process=Start-Process -WindowStyle Hidden -PassThru -FilePath (Resolve-Path $App).Path -ArgumentList '--smoke',('"' + $path + '"')
if(!$process.WaitForExit(100000)){throw 'WebView2 timed out'}
if(Test-Path "$path.error"){throw (Get-Content "$path.error" -Raw)}
if($process.ExitCode -or !(Test-Path $path) -or (Get-Content $path -Raw) -ne 'PASS'){throw 'WebView2 smoke failed'}
Write-Output 'PASS WebView2 workspace, catalog, XML recovery, navigation, bindings, code preview, native frame and window close'

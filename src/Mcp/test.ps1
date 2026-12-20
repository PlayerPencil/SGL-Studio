param([string]$Dotnet="dotnet")
$ErrorActionPreference="Stop"
$dotnetExe=(Get-Command $Dotnet -ErrorAction Stop).Source
& $dotnetExe build "$PSScriptRoot/Mcp.csproj" -v:q
if($LASTEXITCODE){throw 'MCP build failed'}

# Use a private transport name. Never connect to an editor or a physical device,
# even if an ordinary SGL Studio session is active during this test.
$privatePipe="SglStudio.Mcp.Test.$([Guid]::NewGuid().ToString('N'))"
$tmp=Join-Path $PSScriptRoot 'obj/pipe-test'
New-Item -ItemType Directory -Path $tmp -Force | Out-Null
(Get-Content "$PSScriptRoot/Mcp.csproj" -Raw).Replace('Include="../../','Include="../../../../') | Set-Content "$tmp/Mcp.csproj"
Copy-Item "$PSScriptRoot/Knowledge.cs","$PSScriptRoot/widgets.json","$PSScriptRoot/Catalog.cs","$PSScriptRoot/Program.cs" -Destination $tmp -Force
(Get-Content "$PSScriptRoot/StudioPipe.cs" -Raw -Encoding utf8).Replace('SglStudio.Mcp.v1',$privatePipe) | Set-Content "$tmp/StudioPipe.cs" -Encoding utf8
& $dotnetExe build "$tmp/Mcp.csproj" -v:q
if($LASTEXITCODE){throw 'Test bridge build failed'}
$utf8=[Text.UTF8Encoding]::new($false)
$info=[Diagnostics.ProcessStartInfo]::new($dotnetExe)
$info.ArgumentList.Add((Join-Path $tmp 'bin/Debug/net10.0-windows/SglMCP.dll'))
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.RedirectStandardInput=$true
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$info.StandardInputEncoding=$utf8
$info.StandardOutputEncoding=$utf8
$client=[Diagnostics.Process]::Start($info)
$client.StandardInput.AutoFlush=$true
function Send-McpRequest([string]$Method, [hashtable]$Data=@{}) {
    $script:sequence++
    $raw=@{jsonrpc='2.0';id=$script:sequence;method=$Method;params=$Data} | ConvertTo-Json -Compress -Depth 20
    $client.StandardInput.WriteLine($raw)
}
function Read-McpResponse {
    $text=$client.StandardOutput.ReadLineAsync().WaitAsync([TimeSpan]::FromSeconds(10)).GetAwaiter().GetResult()
    if(!$text){throw "MCP terminated. $($client.StandardError.ReadToEnd())"}
    $result=$text|ConvertFrom-Json -Depth 40
    if($result.id -ne $script:sequence){throw "Wrong RPC id $text"}
    return $result
}
function New-McpMock {
    return [IO.Pipes.NamedPipeServerStream]::new($privatePipe,[IO.Pipes.PipeDirection]::InOut,1,
        [IO.Pipes.PipeTransmissionMode]::Byte,[IO.Pipes.PipeOptions]::Asynchronous -bor [IO.Pipes.PipeOptions]::CurrentUserOnly)
}
function Answer-McpMock($Mock,[string]$Tool,[string]$Reply){
    try{
        $null=$Mock.WaitForConnectionAsync().WaitAsync([TimeSpan]::FromSeconds(6)).GetAwaiter().GetResult()
        $r=[IO.StreamReader]::new($Mock,$utf8,$false,4096,$true)
        $msg=$r.ReadLineAsync().WaitAsync([TimeSpan]::FromSeconds(6)).GetAwaiter().GetResult()|ConvertFrom-Json
        if($msg.tool -ne $Tool){throw "Expected $Tool, got $($msg.tool)"}
        $bytes=$utf8.GetBytes($Reply+"`n")
        $Mock.Write($bytes,0,$bytes.Length)
        $Mock.Flush()
        $Mock.WaitForPipeDrain()
        return $msg.arguments
    } finally { $Mock.Dispose() }
}
$script:sequence=0
try{
    $client.StandardInput.WriteLine('{')
    $err=$client.StandardOutput.ReadLineAsync().WaitAsync([TimeSpan]::FromSeconds(10)).Result|ConvertFrom-Json
    if($err.error.code -ne -32700){throw 'Parse error expected'}
    Send-McpRequest initialize @{protocolVersion='2025-06-18';capabilities=@{}}
    if((Read-McpResponse).result.protocolVersion -ne '2025-06-18'){throw 'Protocol negotiation failed'}
    $client.StandardInput.WriteLine('{"jsonrpc":"2.0","method":"notifications/initialized"}')
    Send-McpRequest 'tools/list'
    $defs=(Read-McpResponse).result.tools
    if($defs.Count -ne 32){throw "Expected 32 tools, got $($defs.Count)"}
    $write=@('screen_create','widget_add','widget_update','xml_apply','project_undo','project_redo','project_save','code_generate','board_build','board_flash')
    foreach($def in $defs){
        $schema=$def.inputSchema
        if($def.name -in "studio_overview","skill_list","skill_read","widget_catalog","example_list","example_read","design_guide"){continue}
        if(!$schema.properties.version -or $schema.additionalProperties -ne $false -or
            ($schema.required -contains 'version') -ne ($write -contains $def.name)){throw "Incorrect schema for $($def.name)"}
    }
    Send-McpRequest 'tools/call' @{name='_connect'}
    if((Read-McpResponse).error.code -ne -32602){throw 'Handshake unexpectedly exposed'}
    Send-McpRequest 'missing'
    if((Read-McpResponse).error.code -ne -32601){throw 'Method not found expected'}
    Send-McpRequest 'server/discover'
    if((Read-McpResponse).result.resultType -ne 'complete'){throw 'Discovery failed'}
    foreach($bad in @(
        @{name='project_save';arguments=@{}},
        @{name='project_save';arguments=@{version=12}},
        @{name='project_open';arguments=@{file='wrong'}},
        @{name='simulation_input';arguments=@{id='rpm';value=1.5}},
        @{name='widget_update';arguments=@{version='a';screen='main';id='rpm';attributes=@{bad=@{}}}}
    )){
        Send-McpRequest 'tools/call' $bad
        if(!(Read-McpResponse).result.isError){throw 'Invalid tool arguments accepted'}
    }
    $mock=New-McpMock
    Send-McpRequest 'tools/call' @{name='project_inspect'}
    $null=Answer-McpMock $mock '_connect' '{"ok":false,"error":"unsupported"}'
    $null=Answer-McpMock (New-McpMock) 'project_inspect' '{"ok":true,"value":{"name":"中文工程","version":"v-12"}}'
    $result=(Read-McpResponse).result
    if($result.isError -or $result.structuredContent.name -ne '中文工程'){throw 'Structured result failed'}
    $mock=New-McpMock
    Send-McpRequest 'tools/call' @{name='widget_update';arguments=@{screen='main';id='label';attributes=@{text="温度`n27℃";visible=$true};version='v-12'}}
    $sent=Answer-McpMock $mock 'widget_update' '{"ok":false,"error":"版本不符"}'
    if($sent.attributes.text -ne "温度`n27℃" -or $sent.version -ne 'v-12'){throw 'Request encoding failed'}
    $result=(Read-McpResponse).result
    if(!$result.isError -or $result.content[0].text -ne '版本不符'){throw 'Business error failed'}
    $mock=New-McpMock
    Send-McpRequest 'tools/call' @{name='preview_render';arguments=@{screen='main'}}
    $png='iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII='
    $null=Answer-McpMock $mock 'preview_render' (@{ok=$true;value=@{screen='main'};png=$png}|ConvertTo-Json -Compress)
    $result=(Read-McpResponse).result
    if($result.content[0].mimeType -ne 'image/png' -or $result.content[0].data -ne $png -or $result.content[1].type -ne 'text'){throw 'Image output failed'}
    $mock=New-McpMock
    Send-McpRequest 'tools/call' @{name='project_open'}
    $long='<Project>'+('汉字'*15000)+'</Project>'
    $null=Answer-McpMock $mock 'project_open' (@{ok=$true;value=$long}|ConvertTo-Json -Compress)
    if((Read-McpResponse).result.content[0].text -ne $long){throw 'Large XML frame failed'}
    Send-McpRequest 'tools/call' @{name='project_inspect'}
    if(!(Read-McpResponse).result.isError){throw 'Expected offline tool error'}
    Send-McpRequest 'ping'
    if(!(Read-McpResponse).result){throw 'Ping after disconnection failed'}
    $client.StandardInput.Close()
    if(!$client.WaitForExit(5000) -or $client.ExitCode){throw 'Process shutdown failed'}
    Write-Host 'PASS 32 schemas, protocol negotiation, offline use, private handshake, UTF-8, PNG, long XML and errors.'
}finally{
    if($mock){$mock.Dispose()}
    if(!$client.HasExited){$client.Kill($true)}
    $client.Dispose()
}

using System.IO.Pipes;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace SglStudio.Desktop;

internal sealed partial class Window
{
    string Flag=>Testing?args.Last()+".disabled":Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SglStudio","mcp.disabled");
    readonly Queue<string> events=new();
    NamedPipeServerStream? listener;
    CancellationTokenSource? lifetime;
    bool initialized;
    string? error;
    long lastCall=-100000;

    object Status()
    {
        string command=Path.Combine(AppContext.BaseDirectory,"SglMCP.exe");
        var config=JsonSerializer.Serialize(new {mcpServers=new Dictionary<string,object>{
            ["sgl-studio"]=new{command,args=Array.Empty<string>()}
        }},new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
        return new {enabled=listener!=null,connected=listener!=null&&Environment.TickCount64-lastCall<60000,command,config,error,log=events.ToArray()};
    }
    void StopMcp()
    {
        lifetime?.Cancel();listener?.Dispose();listener=null;
        lifetime?.Dispose();lifetime=null;lastCall=-100000;
    }
    object Automation(JsonElement q)
    {
        bool toggle=q.TryGetProperty("enabled",out var setting);
        if(!initialized||toggle){
            initialized=true;
            bool enable=toggle?setting.GetBoolean():(!Testing||args.Contains("--mcp-test"))&&!File.Exists(Flag);
            try{
                error=null;
                if(!enable)StopMcp();
                else if(listener==null){
                    listener=new NamedPipeServerStream(Testing?SglMCP.Catalog.PipeName("SglStudio.Mcp.v1"):"SglStudio.Mcp.v1",PipeDirection.InOut,1,PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly|PipeOptions.FirstPipeInstance);
                    lifetime=new();
                    _=Serve(listener,lifetime.Token);
                }
                if(toggle&&(!Testing||args.Contains("--mcp-test"))){
                    Directory.CreateDirectory(Path.GetDirectoryName(Flag)!);
                    if(enable)File.Delete(Flag);else File.WriteAllText(Flag,"0");
                }
            }catch(Exception e){StopMcp();error="无法设置 MCP，请检查是否已有其他窗口开启。"+e.Message;}
        }
        return Status();
    }
    async Task Notify()
    {
        if(IsDisposed||finished)return;
        try{await browser.CoreWebView2.ExecuteScriptAsync("window.mcpStatus?.("+JsonSerializer.Serialize(Status())+")");}
        catch(Exception) when(finished||IsDisposed){}
    }
    async Task Expire(long stamp,CancellationToken token)
    {
        try{await Task.Delay(60010,token);if(lastCall==stamp)await Notify();}
        catch(OperationCanceledException){}
    }
    static async Task<JsonElement> ReadCall(Stream pipe,CancellationToken token)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(10000);
        byte[] buffer=new byte[16384];
        using var data=new MemoryStream();
        while(data.Length<64*1024*1024){
            int count=await pipe.ReadAsync(buffer,timeout.Token);
            if(count==0)throw new EndOfStreamException();
            int end=Array.IndexOf(buffer,(byte)10,0,count);
            data.Write(buffer,0,end<0?count:end);
            if(end>=0)return JsonSerializer.Deserialize<JsonElement>(data.GetBuffer().AsSpan(0,(int)data.Length));
        }
        throw new InvalidDataException("消息超过限制");
    }
    // Continue on the WinForms context. WebView and the MCP endpoint share one project gate.
    async Task Serve(NamedPipeServerStream pipe,CancellationToken token)
    {
        try{
            while(!token.IsCancellationRequested){
                await pipe.WaitForConnectionAsync(token);
                try{
                    object response;
                    string tool="请求";
                    try{
                        var call=await ReadCall(pipe,token);
                        var name=call.GetProperty("tool").GetString()!;
                        if(name!="_connect"&&(!SglMCP.Catalog.Contains(name)||SglMCP.Catalog.IsLocal(name)))throw new ArgumentException("未知工具");
                        tool=name;
                        var a=call.GetProperty("arguments");
                        if(tool!="_connect"&&SglMCP.Catalog.Validate(tool,a) is string problem)throw new ArgumentException(problem);
                        await gate.WaitAsync(token);
                        try{
                            token.ThrowIfCancellationRequested();
                            if(finished||waitingForClose)throw new InvalidOperationException("窗口正在关闭");
                            response=tool=="_connect"?new {ok=true,value=true}:await Dispatch(tool,a,token);
                        }finally{gate.Release();}
                        Log(tool=="_connect"?"客户端已连接":tool+"   完成");
                    }catch(Exception ex) when(!token.IsCancellationRequested){
                        response=new {ok=false,error=ex.Message};Log(tool+"   失败");
                    }
                    lastCall=Environment.TickCount64;
                    _=Expire(lastCall,token);
                    await Notify();
                    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
                    timeout.CancelAfter(15000);
                    await JsonSerializer.SerializeAsync(pipe,response,cancellationToken:timeout.Token);
                    await pipe.WriteAsync("\n"u8.ToArray(),timeout.Token);
                    // Let the peer consume the line before Disconnect discards unread bytes.
                    _=await pipe.ReadAsync(new byte[1],timeout.Token);
                }catch(Exception e) when(e is IOException or OperationCanceledException){}
                finally{if(!token.IsCancellationRequested)pipe.Disconnect();}
            }
        }catch(Exception ex){
            if(!token.IsCancellationRequested){StopMcp();error=ex.Message;await Notify();}
        }
    }
    void Log(string message)
    {
        events.Enqueue($"{DateTime.Now:HH:mm:ss}   {message}");
        while(events.Count>30)events.Dequeue();
    }
    async Task<object> Dispatch(string tool,JsonElement a,CancellationToken token)
    {
        var view=browser.CoreWebView2;
        bool sync=tool is "screen_select" or "screen_create" or "widget_add" or "widget_update" or "xml_apply"
            or "project_undo" or "project_redo" or "project_save" or "variable_set" or "simulation_click" or "simulation_input" or "simulation_reset";
        string check=sync?"(document.body.inert=true,window.mcpContext())":"window.mcpContext()";
        try{
            var context=await view.ExecuteScriptAsync("window.mcpCanEdit()?"+check+":null");
            if(context=="null")throw new InvalidOperationException("请先提交编辑、结束拖动或退出手动仿真，再重试。");
            var (value,info,png)=await project.Mcp(tool,a,JsonSerializer.Deserialize<JsonElement>(context),token);
            if(tool is "performance_capture" or "performance_board"){
                await view.ExecuteScriptAsync("window.showPerformance?.("+JsonSerializer.Serialize(project.Performance)+")");
            }
            if(sync){
                var script="window.mcpApply("+JsonSerializer.Serialize(project.McpState())+","+JsonSerializer.Serialize(info)+")";
                if(await view.ExecuteScriptAsync(script)!="true")throw new InvalidOperationException("工程已更改，画布同步失败，请重新检查工程。");
            }
            return new {ok=true,value,png};
        }finally{if(sync&&!finished)await view.ExecuteScriptAsync("document.body.inert=false");}
    }
    async Task McpCheck(string path)
    {
        var view=browser.CoreWebView2;
        await view.ExecuteScriptAsync("document.querySelector('#mcpState').click()");
        await Task.Delay(250);
        if(listener==null)throw new Exception(error??"首次启动应默认开启 MCP");
        await view.ExecuteScriptAsync("document.querySelector('#toggleSDK').click()");
        for(int i=0;i<60&&(listener!=null||!File.Exists(Flag));i++)await Task.Delay(50);
        initialized=false;
        Automation(JsonSerializer.SerializeToElement(new{}));
        if(listener!=null||!File.Exists(Flag))throw new Exception("未记住关闭选项");
        await Task.Delay(150);
        await view.ExecuteScriptAsync("document.querySelector('#toggleSDK').click()");
        for(int i=0;i<60&&listener==null;i++)await Task.Delay(50);
        if(listener==null||File.Exists(Flag))throw new Exception(error??"开关测试失败");
        File.WriteAllText(path,"ready");
        while(!finished&&!File.Exists(path+".done"))await Task.Delay(100);
        if(finished)return;
        await Task.Delay(250);
        using(var stream=File.Create(path+".png"))await view.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
        await view.ExecuteScriptAsync("document.querySelector('#toggleSDK').click()");
        for(int i=0;i<60&&listener!=null;i++)await Task.Delay(50);
        if(listener!=null)throw new Exception("关闭 MCP 失败");
        finished=true;Close();
    }
}

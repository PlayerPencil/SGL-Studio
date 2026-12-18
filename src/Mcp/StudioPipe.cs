using System.Buffers;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace SglMCP;

/// <summary>Bounded line framing shared by anonymous stdio and the local named pipe.</summary>
internal sealed class Frames(Stream source)
{
    private const int Limit=64*1024*1024;
    private readonly byte[] buffer=new byte[8192];
    private int offset,count;

    // Consume the remainder of an oversized frame before reporting the error, so
    // the next valid message stays aligned even if both arrive in one read.
    public async Task<ReadOnlyMemory<byte>?> ReadAsync(CancellationToken cancel=default)
    {
        var writer=new ArrayBufferWriter<byte>();
        bool tooLarge=false;
        while(true)
        {
            if(offset==count)
            {
                offset=0;
                count=await source.ReadAsync(buffer.AsMemory(),cancel);
                if(count==0)
                {
                    if(!tooLarge && writer.WrittenCount==0)return null;
                    break;
                }
            }
            int newline=Array.IndexOf(buffer,(byte)'\n',offset,count-offset);
            int end=newline<0?count:newline;
            if(writer.WrittenCount+end-offset>Limit)tooLarge=true;
            if(!tooLarge)writer.Write(buffer.AsSpan(offset,end-offset));
            offset=end;
            if(newline>=0){offset++;break;}
        }
        if(tooLarge)throw new InvalidDataException("单条消息超过 64 MiB。");
        var data=writer.WrittenMemory;
        if(data.Span.StartsWith(Encoding.UTF8.Preamble))data=data[Encoding.UTF8.Preamble.Length..];
        return data;
    }

    public static async Task WriteAsync(Stream target,object value,CancellationToken cancel=default)
    {
        await JsonSerializer.SerializeAsync(target,value,Program.Json,cancel);
        await target.WriteAsync("\n"u8.ToArray(),cancel);
        await target.FlushAsync(cancel);
    }
}

internal sealed class StudioPipe
{
    private static readonly string Name=Catalog.PipeName("SglStudio.Mcp.v1");
    private bool connected;

    private static async Task<JsonDocument> SendAsync(string tool, JsonElement arguments, CancellationToken cancel)
    {
        using var pipe=new NamedPipeClientStream(".",Name,PipeDirection.InOut,
            PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(2000,cancel);
        await Frames.WriteAsync(pipe,new{tool,arguments},cancel);
        var answer=await new Frames(pipe).ReadAsync(cancel);
        if(answer==null)throw new IOException("桌面端在返回结果前断开了连接。");
        return JsonDocument.Parse(answer.Value);
    }

    internal static Dictionary<string,object> Failure(string text) =>
        new(){["isError"]=true,["content"]=new[]{new{type="text",text}}};

    internal async Task<Dictionary<string,object>> CallAsync(string name,JsonElement args)
    {
        try
        {
            if(!connected)
            {
                using var handshake=new CancellationTokenSource(TimeSpan.FromSeconds(3));
                try
                {
                    using var ignored=await SendAsync("_connect",Program.Empty,handshake.Token);
                }
                catch(TimeoutException){throw;}
                catch(Exception ex) when(ex is IOException or OperationCanceledException or JsonException or InvalidDataException)
                {
                    // Older desktop builds may not reply to the optional greeting.
                }
                connected=true;
            }
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(name is "board_build" or "board_flash"?750:240));
            using var response=await SendAsync(name,args,timeout.Token);
            var reply=response.RootElement;
            if(reply.ValueKind!=JsonValueKind.Object || !reply.TryGetProperty("ok",out var ok))
                return Failure("SGL Studio 返回的消息缺少 ok 字段。");
            if(ok.ValueKind!=JsonValueKind.True)
                return Failure(reply.TryGetProperty("error",out var error) && error.ValueKind==JsonValueKind.String ?
                    error.GetString()! : "SGL Studio 未能完成该操作。");
            if(!reply.TryGetProperty("value",out var value))return Failure("SGL Studio 返回的消息缺少 value 字段。");
            var content=new List<object>();
            if(reply.TryGetProperty("png",out var png) && png.ValueKind==JsonValueKind.String && png.GetString() is { Length: > 0 } data)
                content.Add(new{type="image",mimeType="image/png",data});
            string text=value.ValueKind==JsonValueKind.String ? value.GetString()! : JsonSerializer.Serialize(value,Program.Json);
            content.Add(new{type="text",text});
            var result=new Dictionary<string,object>{["content"]=content,["isError"]=false};
            if(value.ValueKind==JsonValueKind.Object)result["structuredContent"]=value.Clone();
            return result;
        }
        catch(TimeoutException){connected=false;return Failure("无法连接 SGL Studio。请在当前 Windows 用户下启动桌面应用并启用 MCP。");}
        catch(UnauthorizedAccessException){connected=false;return Failure("无法访问 SGL Studio 命名管道，请核对 Windows 用户和桌面端权限。");}
        catch(OperationCanceledException){connected=false;return Failure("等待 SGL Studio 超时，操作结果未知。请先检查桌面端状态。");}
        catch(IOException ex){connected=false;return Failure("SGL Studio 通信中断，请检查桌面端状态。"+ex.Message);}
        catch(InvalidDataException ex){return Failure(ex.Message);}
        catch(JsonException){return Failure("SGL Studio 返回的内容不是有效 JSON。");}
    }
}

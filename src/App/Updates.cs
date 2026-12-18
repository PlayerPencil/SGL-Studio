using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace SglStudio.Desktop;

internal sealed partial class Window
{
    const string Repository="PlayerPencil/SGL-Studio";
    static readonly HttpClient Github=new(){Timeout=TimeSpan.FromMinutes(10),MaxResponseContentBufferSize=2*1024*1024};
    static readonly string Install=Path.GetDirectoryName(Environment.ProcessPath!)!;
    bool checking;
    string? pending;

    // Retry transient connection failures only. A bad release or digest must fail closed.
    static async Task<HttpResponseMessage> Fetch(string url,HttpCompletionOption mode,CancellationToken token)
    {
        for(int attempt=0;;attempt++){
            using var req=new HttpRequestMessage(HttpMethod.Get,url);
            req.Headers.UserAgent.ParseAdd("SglStudio/"+typeof(Window).Assembly.GetName().Version!.ToString(3));
            try{return await Github.SendAsync(req,mode,token);}
            catch(HttpRequestException) when(attempt<2 && !token.IsCancellationRequested){
                await Task.Delay(500*(attempt+1),token);
            }
        }
    }

    async Task CheckUpdate(bool manual)
    {
        if(checking||pending!=null){
            if(manual)MessageBox.Show(this,pending!=null?"更新已就绪，关闭工作台后安装。":"正在检查或下载更新。","SGL Studio");
            return;
        }
        checking=true;
        var title=Text;
        try{
            var current=typeof(Window).Assembly.GetName().Version!.ToString(3);
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(18));
            using var response=await Fetch("https://api.github.com/repos/"+Repository+"/releases/latest",HttpCompletionOption.ResponseContentRead,timeout.Token);
            response.EnsureSuccessStatusCode();
            using var json=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(timeout.Token));
            var release=json.RootElement;
            var tag=release.GetProperty("tag_name").GetString()!;
            if(release.GetProperty("draft").GetBoolean()||release.GetProperty("prerelease").GetBoolean()||
                !Version.TryParse(tag.TrimStart('v'),out var version)||tag!="v"+version.ToString(3))
                throw new InvalidDataException("版本格式不正确。");
            if(IsDisposed||finished)return;
            if(version<=Version.Parse(current)){
                if(manual)MessageBox.Show(this,$"当前已是最新版本 v{current}。","SGL Studio");
                return;
            }
            var file=$"SGL-Studio-{tag}-win-x64.zip";
            var asset=release.GetProperty("assets").EnumerateArray().Single(x=>x.GetProperty("name").GetString()==file);
            var url=$"https://github.com/{Repository}/releases/download/{tag}/{file}";
            long size=asset.GetProperty("size").GetInt64();
            var digest=asset.GetProperty("digest").GetString()!;
            if(asset.GetProperty("browser_download_url").GetString()!=url||size is <=0 or >536870912||
               !digest.StartsWith("sha256:")||digest.Length!=71)throw new InvalidDataException("发布包信息校验失败。");
            if(!File.Exists(Path.Combine(Install,"app","SglStudio.dll")))throw new IOException("开发版请从 GitHub Releases 下载完整发行包。");
            if(MessageBox.Show(this,$"发现 SGL Studio {tag}（当前 v{current}）。\n下载 {size/1048576.0:F1} MiB 并在关闭后更新？\n旧程序会备份，工程和示例目录将保留。","软件更新",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            manual=true;
            Text="SGL Studio · 正在下载并校验 "+tag;
            var stage=await Task.Run(()=>PrepareUpdate(url,size,digest,version));
            if(IsDisposed||finished){Directory.Delete(stage,true);return;}
            pending=stage;
            Close();
        }catch(Exception ex){
            if(manual&&!IsDisposed)MessageBox.Show(this,"更新未完成，请稍后重试。\n"+ex.Message,"SGL Studio");
        }finally{checking=false;if(!IsDisposed&&Text.StartsWith("SGL Studio · 正在下载"))Text=title;}
    }

    static async Task<string> PrepareUpdate(string url,long size,string digest,Version version)
    {
        var stage=Path.Combine(Install,".sgl-ready-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try{
            File.SetAttributes(stage,FileAttributes.Hidden);
            var zip=Path.Combine(stage,"package.zip");
            using(var limit=new CancellationTokenSource(TimeSpan.FromMinutes(30))){
                using var reply=await Fetch(url,HttpCompletionOption.ResponseHeadersRead,limit.Token);
                reply.EnsureSuccessStatusCode();
                if(reply.RequestMessage?.RequestUri?.Scheme!="https")throw new IOException("下载地址不安全。");
                await using var stream=await reply.Content.ReadAsStreamAsync(limit.Token);
                await using var output=File.Create(zip);
                var buffer=new byte[81920];
                int read;
                while((read=await stream.ReadAsync(buffer,limit.Token))>0){
                    if(output.Position+read>size)throw new InvalidDataException("文件过大。");
                    await output.WriteAsync(buffer.AsMemory(0,read),limit.Token);
                }
                output.Position=0;
                if(output.Length!=size||!digest.Equals("sha256:"+Convert.ToHexString(SHA256.HashData(output)),StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("SHA-256 校验失败。");
            }
            using(var archive=ZipFile.OpenRead(zip)){
                if(archive.Entries.Sum(e=>e.Length)>2147483648L)throw new InvalidDataException("解压大小超限。");
                archive.ExtractToDirectory(stage);
            }
            File.Delete(zip);
            var dll=Path.Combine(stage,"app","SglStudio.dll");
            if(System.Reflection.AssemblyName.GetAssemblyName(dll).Version?.ToString(3)!=version.ToString(3)||
                !File.Exists(Path.Combine(stage,"SglStudio.exe"))||!File.Exists(Path.Combine(stage,"app","hostfxr.dll")))
                throw new InvalidDataException("程序版本或文件不匹配。");
            File.Copy(Environment.ProcessPath!,Path.Combine(stage,"Apply.exe"));
            return stage;
        }catch{Directory.Delete(stage,true);throw;}
    }

    void ApplyUpdate()
    {
        if(pending==null)return;
        try{Process.Start(new ProcessStartInfo(Path.Combine(pending,"Apply.exe"),Environment.ProcessId.ToString()){WorkingDirectory=Install});}
        catch(Exception e){MessageBox.Show("无法启动更新，原程序未修改。\n"+e.Message,"SGL Studio");}
    }
}

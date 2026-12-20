using System.Xml.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SglStudio.Desktop;

internal sealed partial class Workspace
{
    private async Task<object> ProbeComponent(XDocument candidate,int ms)
    {
        CheckSources(candidate);
        var temp=Directory.CreateTempSubdirectory("sgl-component-");
        try{
            await Task.Run(()=>Studio.Export(candidate,folder,temp.FullName,false));
            var budget=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(temp.FullName,"budget.json")));
            using var player=await NativePreview.StartAsync(temp.FullName);
            if(ms>0)player.Command($"tick {Math.Clamp(ms,0,60000)}");
            return new {budget,stats=player.Command("stats"),src="data:image/bmp;base64,"+Convert.ToBase64String(player.Frame())};
        }finally{try{temp.Delete(true);}catch(IOException){}}
    }

    // Only package actual project assets. Never treat a document-provided path as an export request.
    private static bool ValidAsset(string key,string? ext)=>key.StartsWith("Font/",StringComparison.Ordinal)
        ? ext is ".ttf" or ".otf" or ".ttc"
        : ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp";

    private object ComponentAssets(JsonElement request)
    {
        long total=0;
        var result=new Dictionary<string,string>();
        foreach(var key in request.GetProperty("keys").EnumerateArray()){
            var id=key.GetString()??"";
            var resource=raw.Root!.Elements().Where(x=>x.Name.LocalName is "Images" or "Fonts")
                .Elements().Single(x=>x.Name.LocalName+"/"+(string?)x.Attribute("id")==id);
            string src=(string)resource.Attribute("src")!;
            if(src.StartsWith("system:",StringComparison.Ordinal))continue;
            var path=Path.GetFullPath(src,folder);
            if(!ValidAsset(id,Path.GetExtension(path).ToLowerInvariant()))throw new IOException("不支持的资源文件类型");
            if((total+=new FileInfo(path).Length)>16*1024*1024)throw new IOException("组件资源超过 16 MiB");
            result[id]=Convert.ToBase64String(File.ReadAllBytes(path));
        }
        return new{files=result};
    }

    private object ImportComponentFiles(JsonElement request)
    {
        if(file==null)throw new IOException("请先保存工程再导入含文件的组件包");
        var files=new Dictionary<string,byte[]>();
        int total=0;
        foreach(var item in request.GetProperty("files").EnumerateObject()){
            if(!Regex.IsMatch(item.Name,@"\A(?:Image|Font)/[A-Za-z][A-Za-z0-9_]{0,62}\z"))throw new IOException("无效资源标识");
            var data=item.Value.GetBytesFromBase64();
            if(data.Length>16*1024*1024-total)throw new IOException("组件资源超过 16 MiB");
            total+=data.Length;
            files.Add(item.Name,data);
        }
        var paths=new Dictionary<string,string>();
        foreach(var (key,data) in files){
            var extension=request.GetProperty("extensions").GetProperty(key).GetString()?.ToLowerInvariant();
            if(!ValidAsset(key,extension))throw new IOException("不支持的资源文件类型");
            paths[key]="part_"+Guid.NewGuid().ToString("N")+extension;
        }
        var created=new List<string>();
        try{
            foreach(var (key,data) in files){
                string full=Path.Combine(folder,paths[key]);
                using var stream=new FileStream(full,FileMode.CreateNew,FileAccess.Write);
                created.Add(full);
                stream.Write(data);
            }
        }catch{
            foreach(var full in created)File.Delete(full);
            throw;
        }
        return new{paths};
    }
}

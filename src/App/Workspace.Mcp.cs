using System.Text.Json;
using System.Xml.Linq;
using System.Security.Cryptography;

namespace SglStudio.Desktop;

internal sealed partial class Workspace
{
    string version="",disk="";
    void Revision()=>version=Guid.NewGuid().ToString("N");
    string Fingerprint()=>file==null?"":Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
    void MarkDisk(){Revision();disk=Fingerprint();}
    internal object McpState(){Caption();return State();}

    // Only reference files that the user has already imported in this workspace.
    static IEnumerable<(XName kind,string src)> Sources(XDocument doc)=>
        doc.Root!.Elements().Elements().Where(e=>e.Attribute("src")!=null)
            .Select(e=>(e.Name,(string)e.Attribute("src")!));
    void CheckSources(XDocument doc)
    {
        foreach(var (kind,src) in Sources(doc).Except(Sources(raw)))
            if(kind!="Font"||!src.StartsWith("system:",StringComparison.Ordinal))
                throw new ArgumentException("请先在桌面导入新的外部资源。");
    }
    static XElement Page(XDocument doc,string id)=>doc.Root!.Element("Screens")!.Elements("Screen")
        .SingleOrDefault(p=>(string?)p.Attribute("id")==id)??throw new ArgumentException("找不到内联页面 "+id);
    static XElement Widget(XElement page,string id)=>page.Descendants().SingleOrDefault(w=>(string?)w.Attribute("id")==id)
        ??throw new ArgumentException("页面内找不到控件 "+id);

    internal async Task<(object value,object? info,string? png)> Mcp(string tool,JsonElement args,JsonElement context,CancellationToken token)
    {
        if(!Loaded||draft!=null||native!=null)throw new InvalidOperationException("请先加载工程、应用 XML 或关闭原生仿真。");
        string Get(string k,string fallback="")=>args.TryGetProperty(k,out var v)?v.ToString():fallback;
        if(Get("version",version)!=version)throw new InvalidOperationException("工程版本已变化，请重新执行 project_inspect。");
        string screen=context.GetProperty("screen").GetString()??sim.Screen;
        string target=Get("screen",screen),id=Get("id");
        string? widget=null;
        bool playback=false;
        (object,object?,string?) Result(object value,string? png=null)=>(value,null,png);
        void SavedFile(){
            if(file==null)throw new InvalidOperationException("请先在桌面另存为工程。");
            if(Fingerprint()!=disk)throw new IOException("磁盘上的工程已更改，请先重新打开。");
        }
        switch(tool){
            case "performance_capture":
                return Result(new{version,report=KeepPerformance(await CapturePerformance(target))});
            case "performance_board":
                return Result(new{version,report=KeepPerformance(await BoardSerial.Capture(Get("port")))});
            case "performance_report":
                return Result(new{version,available=Performance!=null,report=Performance});
            case "project_inspect":
                var screens=model.Root!.Element("Screens")!.Elements().Select(p=>new{
                    id=(string?)p.Attribute("id"),title=(string?)p.Attribute("title"),
                    widgets=p.Descendants().Where(e=>e.Attribute("id")!=null).Select(e=>new{id=(string?)e.Attribute("id"),type=e.Name.LocalName})
                });
                return Result(new{version,screen,widget=context.GetProperty("widget"),name=(string?)raw.Root!.Attribute("name"),path=file,
                    dirty=Dirty,canUndo=undo.Count>0,canRedo=redo.Count>0,screens,values=sim.AllValues});
            case "component_catalog":
                return Result(new{version,components=raw.Root!.Element("Components")?.Elements("Component").Select(c=>new{
                    name=(string?)c.Attribute("name"),category=(string?)c.Attribute("category"),revision=(string?)c.Attribute("revision"),
                    source=(string?)c.Attribute("src"),xml=c.ToString(),instances=raw.Root.Element("Screens")!.Descendants()
                        .Where(w=>w.Name.LocalName==(string?)c.Attribute("name")).Select(w=>new{id=(string?)w.Attribute("id"),page=(string?)w.Ancestors("Screen").FirstOrDefault()?.Attribute("id")})
                }).ToArray(),guide="skill_read references/component-design.md"});
            case "component_expand":
                var sample=Parse(Get("xml",raw.ToString()));CheckSources(sample);
                var expandedPart=Studio.Expand(sample,folder);
                var element=Widget(Page(expandedPart,Get("screen")),Get("id"));
                return Result(new{version,xml=element.ToString(),objects=element.DescendantsAndSelf().Count(n=>n.Attribute("id")!=null)});
            case "project_open":return Result(new{version,xml=raw.ToString()});
            case "project_validate":
                var candidate=Parse(Get("xml",raw.ToString()));CheckSources(candidate);
                Studio.Expand(candidate,folder);return Result(new{version,valid=true});
            case "screen_create":case "widget_add":case "widget_update":case "xml_apply":
                var doc=tool=="xml_apply"?Parse(Get("xml")):new XDocument(raw);
                if(tool=="screen_create"){
                    target=id;
                    doc.Root!.Element("Screens")!.Add(new XElement("Screen",new XAttribute("id",id),
                        new XAttribute("title",Get("title",id)),new XAttribute("bg",Get("bg","#101828"))));
                }else if(tool=="widget_add"){
                    var node=Parse(Get("xml")).Root!;
                    widget=(string?)node.Attribute("id")??throw new ArgumentException("控件需要 id");
                    Page(doc,target).Add(node);
                }else if(tool=="widget_update"){
                    var node=Widget(Page(doc,target),id);
                    foreach(var item in args.GetProperty("attributes").EnumerateObject())
                        node.SetAttributeValue(item.Name,item.Value.ValueKind==JsonValueKind.String?item.Value.GetString():item.Value.GetRawText());
                    widget=(string?)node.Attribute("id");
                }
                CheckSources(doc);Apply(doc.ToString());break;
            case "project_undo":case "project_redo":
                var (from,to)=tool=="project_undo"?(undo,redo):(redo,undo);
                if(from.Count==0)throw new InvalidOperationException("没有可用的历史记录");
                Apply(from.Peek(),to);from.Pop();break;
            case "project_save":SavedFile();Save(false);Reset();break;
            case "screen_select":Page(model,target);Reset(target);break;
            case "simulation_reset":Reset();target=sim.Screen;break;
            case "simulation_click":case "simulation_input":case "variable_set":
                if(tool!="variable_set")Widget(Page(model,screen),id);
                else if(!sim.AllValues.ContainsKey(Get("name")))throw new ArgumentException("变量不存在");
                calls.Clear();
                if(sim.Screen!=screen)sim.Screen=screen;
                if(tool=="simulation_click")sim.Click(id);
                else if(tool=="simulation_input")sim.Input(id,args.GetProperty("value").GetInt32());
                else sim.SetRaw(Get("name"),args.GetProperty("value").ValueKind switch{JsonValueKind.True=>"1",JsonValueKind.False=>"0",_=>Get("value")});
                playback=true;target=sim.Screen;break;
            case "code_generate":case "memory_analyze":
                bool export=tool=="code_generate";
                if(export)SavedFile();
                var dir=await Generate(export);
                bool onlyEngine=export && FirmwareBundle.Folder(raw)=="generated-engine";
                  var budget=onlyEngine?(JsonElement?)null:JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(dir,"budget.json")));
                return Result(new{version,budget,path=export?dir:null,files=Directory.GetFiles(dir).Select(Path.GetFileName).ToArray()});
            case "build_verify":case "preview_render":
                Page(model,target);
                using(var preview=await NativePreview.StartAsync(await Generate(false,tool=="preview_render"))){
                    if(tool=="build_verify")return Result(new{version,compiled=true,target="native"});
                    preview.Command("screen "+target);
                    foreach(var (key,v) in sim.Values)preview.Command($"set {key} {v}");
                    using var bmp=new MemoryStream(preview.Frame());
                    using var image=new Bitmap(bmp);
                    using var png=new MemoryStream();image.Save(png,System.Drawing.Imaging.ImageFormat.Png);
                    return Result(new{version,screen=target,width=image.Width,height=image.Height},Convert.ToBase64String(png.ToArray()));
                }
            case "board_status":case "board_build":case "board_flash":
                SavedFile();
                if(tool!="board_status"&&Dirty)throw new InvalidOperationException("请先保存工程再进行板级构建。");
                long requested=Environment.TickCount64;
                if(tool=="board_flash"&&MessageBox.Show(owner,
                    $"MCP 请求覆盖 EA4313-S3 800 × 480 的固件。\n{file}\n串口 {Get("port")}\n确认烧录？",
                    "SGL Studio · 实机烧录",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
                    throw new OperationCanceledException("用户取消烧录");
                if(tool=="board_flash"&&Environment.TickCount64-requested>90000)throw new TimeoutException("确认已超过 90 秒，请重新发起烧录。");
                if(tool!="board_status" && (string?)raw.Root?.Element("Display")?.Attribute("engine")=="studio")
                    throw new InvalidOperationException("旧板级工程固定使用官方内核，不能混用增强版本。请用 code_generate 导出独立源码包。");
                var output=tool=="board_status"?null:await Generate(false);
                var device=await McpDevice.Run(tool,file!,args,token,output);
                var result=JsonSerializer.SerializeToNode(device)!.AsObject();result["version"]=version;
                return Result(result);
            default:throw new ArgumentException("未知工具");
        }
        if(!model.Root!.Element("Screens")!.Elements().Any(p=>(string?)p.Attribute("id")==target))target=sim.Screen;
        var info=new{tool,screen=target,widget,simulation=playback};
        return (new{version,screen=target,widget,dirty=Dirty,canUndo=undo.Count>0,canRedo=redo.Count>0,values=sim.AllValues,calls=playback?calls.ToArray():[]},info,null);
    }
}

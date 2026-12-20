using SglStudio;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using System.Windows.Media.Imaging;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding=new UTF8Encoding(false);
        Console.InputEncoding=new UTF8Encoding(false);
        try
        {
            if(args.Length<2){Console.WriteLine("sglc map file.map | check|expand|generate|simulate|render|analyze|profile|mcp project.xml [--output path] [--screen id] [--set name=value] [--click id] [--input id=value] [--event id=longPressed] [--tick ms] [--nav back|home|page]");return args.Length==0?0:1;}
            string path=Path.GetFullPath(args[1]),dir=Path.GetDirectoryName(path)!;
            if(args[0]=="map"){Console.WriteLine(JsonSerializer.Serialize(MemoryBudget.ReadMap(path)));return 0;}
            var raw=Studio.Load(path);
            var doc=Studio.Expand(raw,dir);
            var sim=new Simulation(doc);
            string? output=null;
            for(int i=2;i<args.Length;i+=2)
            {
                if(i+1==args.Length)throw new ArgumentException("参数缺少值");
                var val=args[i+1];var pair=val.Split('=',2);
                switch(args[i]){
                    case "--nav":
                        if(val=="back")sim.Back();else if(val=="home")sim.Home();else sim.Push(val);
                        break;
                    case "--output":output=Path.GetFullPath(val);break;
                    case "--screen":if(!doc.Descendants("Screen").Any(e=>(string?)e.Attribute("id")==val))throw new ArgumentException("页面不存在");sim.Screen=val;break;
                    case "--set":sim.SetRaw(pair[0],pair[1]);break;
                    case "--event":sim.Dispatch(pair[0],pair[1]);break;
                    case "--tick":sim.Tick(long.Parse(val));break;
                    case "--click":sim.Click(val);break;
                    case "--input":sim.Input(pair[0],long.Parse(pair[1]));break;
                    default:throw new ArgumentException("未知参数 "+args[i]);
                }
            }
            switch(args[0])
            {
                case "check":Console.WriteLine($"校验通过，{doc.Descendants("Screen").Count()} 页，{sim.AllValues.Count} 个变量");break;
                case "expand":if(output==null)Console.WriteLine(doc);else doc.Save(output);break;
                case "generate":output??=Path.Combine(dir,FirmwareBundle.Folder(raw));Studio.Export(raw,dir,output);Console.WriteLine(output);break;
                case "simulate":Console.WriteLine(JsonSerializer.Serialize(State(doc,sim)));break;
                case "profile":
                    var tmpProfile=Directory.CreateTempSubdirectory("sgl-profile-");
                    try{
                        Studio.Export(raw,dir,tmpProfile.FullName,false);
                        Console.WriteLine(JsonSerializer.Serialize(MemoryAdvisor.MeasureAsync(doc,tmpProfile.FullName).GetAwaiter().GetResult()));
                    }finally{tmpProfile.Delete(true);}
                    break;
                case "analyze":Console.WriteLine(JsonSerializer.Serialize(Analyze(doc)));break;
                case "render":
                    output??=Path.GetFullPath("preview.png");
                    using(var host=Build(sim.PreviewSource(raw),dir)){
                        host.Command("screen "+sim.Screen);
                        foreach(var p in sim.Values)host.Command($"set {p.Key} {p.Value}");
                        using var file=File.Create(output);file.Write(Png(host.Frame()));
                    }
                    Console.WriteLine(output);break;
                case "mcp":Server(raw,dir,doc,sim);break;
                default:throw new ArgumentException("未知命令");
            }
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
    }
    static byte[] Png(byte[] bmp)
    {
        using var stream=new MemoryStream(bmp);
        using var output=new MemoryStream();
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad));encoder.Save(output);
        return output.ToArray();
    }
    static NativePreview Build(XDocument raw,string dir)
    {
        var tmp=Directory.CreateTempSubdirectory("sglc-");
        try{Studio.Export(raw,dir,tmp.FullName,false);return NativePreview.StartAsync(tmp.FullName).GetAwaiter().GetResult();}
        finally{tmp.Delete(true);}
    }
    static object State(XDocument doc,Simulation sim)=>new {sim.Screen,sim.PageStack,Values=sim.AllValues,sim.Running,bindings=doc.Descendants("Screen").Where(s=>(string?)s.Attribute("id")==sim.Screen).Descendants().Where(e=>e.Attribute("bind")!=null||e.Attribute("expr")!=null).ToDictionary(e=>(string)e.Attribute("id")!,e=>e.Name=="Label"?sim.Text(e):sim.Value(e).ToString())};
    static object Analyze(XDocument doc)
    {
        var d=doc.Root!.Element("Display")!;
        int bpp=(int)d.Attribute("colorDepth")!/8;int w=(int)d.Attribute("width")!,h=(int)d.Attribute("height")!;
        var widgets=doc.Descendants("Screen").Descendants().Where(e=>e.Attribute("id")!=null);
        return new {width=w,height=h,fullFrameBytes=w*h*bpp,tenLineBytes=w*bpp*Math.Min(h,10),bufferBytes=w*bpp*((int?)d.Attribute("bufferLines")??Math.Min(h,10))*((int?)d.Attribute("buffers")??1),widgets=widgets.GroupBy(e=>e.Name.LocalName).ToDictionary(g=>g.Key,g=>g.Count()),textBufferBytes=widgets.Where(e=>e.Name=="Label"&&(e.Attribute("bind")!=null||e.Attribute("expr")!=null)).Sum(e=>Encoding.UTF8.GetByteCount((string?)e.Attribute("format")??"%d")+16),variableBytes=doc.Descendants("Variable").Sum(v=>(string?)v.Attribute("type") switch{"int32"=>4,"uint16"=>2,"array"=>4*v.Attribute("value")!.Value.Split(',').Length,"string"=>(int)v.Attribute("capacity")!,_=>1})};
    }
    static void Server(XDocument raw,string dir,XDocument doc,Simulation sim)
    {
        var tools=new Dictionary<string,string>{
            ["project_open"]="读取当前工程 XML",["project_validate"]="校验当前 XML 并返回绑定状态",["memory_analyze"]="统计缓冲区字节与控件数",
            ["screen_create"]="用 id 创建空白页",["widget_add"]="向内联页面 screen 添加单个控件 xml",["widget_update"]="修改内联页面 screen 的控件 id 的属性 key 为 text",
            ["variable_set"]="设置变量 name 和 value",["simulation_click"]="点击控件 id",["simulation_input"]="回写控件 id 和 value",
            ["xml_apply"]="校验并替换内存工程 xml，不写入源文件",["code_generate"]="生成到工程 generated 目录",["preview_render"]="编译并返回当前页面 PNG",["build_verify"]="使用原生仿真工具链和 SGL 验证生成代码"};
        object Schema(string name)
        {
            string[] required=name switch{"variable_set"=>["name","value"],"simulation_input"=>["id","value"],"simulation_click" or "screen_create"=>["id"],"xml_apply"=>["xml"],"widget_add"=>["screen","xml"],"widget_update"=>["screen","id","key","text"],_=>[]};
            return new{type="object",properties=required.ToDictionary(k=>k,k=>k=="value"&&name=="variable_set"?(object)new{anyOf=new object[]{new{type="integer"},new{type="string"},new{type="array",items=new{type="integer"}}}}:new{type=k=="value"?"integer":"string"}),required,additionalProperties=false};
        }
        void Send(object x)=>Console.WriteLine(JsonSerializer.Serialize(x));
        while(Console.ReadLine() is string line)
        {
            object? id=null;
            try
            {
                using var json=JsonDocument.Parse(line);var q=json.RootElement;
                if(!q.TryGetProperty("id",out var rid))continue;
                id=rid.Clone();object result;
                switch(q.GetProperty("method").GetString())
                {
                    case "initialize":result=new{protocolVersion="2025-06-18",capabilities=new{tools=new{}},serverInfo=new{name="sglc",version="0.1.0"}};break;
                    case "ping":result=new{};break;
                    case "tools/list":result=new{tools=tools.Select(t=>new{name=t.Key,description=t.Value,inputSchema=Schema(t.Key)})};break;
                    case "tools/call":
                        var p=q.GetProperty("params");p.TryGetProperty("arguments",out var a);
                        string Arg(string key)=>a.GetProperty(key).GetString()!;
                        var tool=p.GetProperty("name").GetString();
                        object? value=null;byte[]? png=null;
                        switch(tool){
                            case "project_open":value=raw.ToString();break;
                            case "project_validate":Studio.Expand(raw,dir);break;
                            case "memory_analyze":value=Analyze(doc);break;
                            case "variable_set":sim.SetRaw(Arg("name"),a.GetProperty("value").ToString());break;
                            case "simulation_click":sim.Click(Arg("id"));break;
                            case "simulation_input":sim.Input(Arg("id"),a.GetProperty("value").GetInt64());break;
                            case "xml_apply":case "screen_create":case "widget_add":case "widget_update":
                                var candidate=tool=="xml_apply"?XDocument.Parse(Arg("xml")):new XDocument(raw);
                                var screens=candidate.Root!.Element("Screens")!;
                                if(tool=="screen_create")screens.Add(new XElement("Screen",new XAttribute("id",Arg("id"))));
                                if(tool is "widget_add" or "widget_update")
                                {
                                    var page=screens.Elements("Screen").Single(e=>(string?)e.Attribute("id")==Arg("screen"));
                                    if(tool=="widget_add")page.Add(XElement.Parse(Arg("xml")));
                                    else page.Descendants().Single(e=>(string?)e.Attribute("id")==Arg("id")).SetAttributeValue(Arg("key"),Arg("text"));
                                }
                                var valid=Studio.Expand(candidate,dir);raw=candidate;doc=valid;sim=new(doc);break;
                            case "code_generate":Studio.Export(raw,dir,Path.Combine(dir,FirmwareBundle.Folder(raw)));value=FirmwareBundle.Folder(raw);break;
                            case "build_verify":case "preview_render":
                                using(var host=Build(sim.PreviewSource(raw),dir)){
                                    host.Command("screen "+sim.Screen);
                                    foreach(var pair in sim.Values)host.Command($"set {pair.Key} {pair.Value}");
                                    if(tool=="preview_render")png=Png(host.Frame());
                                }break;
                            default:throw new ArgumentException("未知工具");
                        }
                        object content=png==null?new{type="text",text=value as string??JsonSerializer.Serialize(value??State(doc,sim))}:new{type="image",mimeType="image/png",data=Convert.ToBase64String(png)};
                        result=new{content=new[]{content}};break;
                    default:Send(new{jsonrpc="2.0",id,error=new{code=-32601,message="Method not found"}});continue;
                }
                Send(new{jsonrpc="2.0",id,result});
            }catch(Exception ex){Send(new{jsonrpc="2.0",id,error=new{code=-32602,message=ex.Message}});}
        }
    }
}

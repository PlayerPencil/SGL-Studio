using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using System.Text.RegularExpressions;
namespace SglStudio;

public static partial class Studio
{
    static readonly Lazy<XmlSchemaSet> Schema=new(()=>
    {
        using var input=typeof(Studio).Assembly.GetManifestResourceStream("sgl.xsd")!;
        using var reader=XmlReader.Create(input,new XmlReaderSettings{XmlResolver=null});
        var set=new XmlSchemaSet{XmlResolver=null};
        set.Add(null,reader);
        set.Compile();
        return set;
    });
    public static XDocument Load(string path)
    {
        using var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16000000});
        return XDocument.Load(reader,LoadOptions.SetLineInfo);
    }
    static Exception Error(XElement e,string message)=>new InvalidDataException($"<{e.Name} {(string?)e.Attribute("id")??(string?)e.Attribute("name")}> {message}");
    static string Required(XElement e,string key)=> (string?)e.Attribute(key) is {Length:>0} s?s:throw Error(e,"缺少 "+key);
    static string Id(XElement e,string key="id")
    {
        var id=Required(e,key);
        if(!Regex.IsMatch(id,@"^[a-zA-Z][a-zA-Z0-9_]{0,62}\z")||Regex.IsMatch(id,"^(auto|break|case|char|const|continue|default|do|double|else|enum|extern|float|for|goto|if|inline|int|long|register|restrict|return|short|signed|sizeof|static|struct|switch|typedef|union|unsigned|void|volatile|while|true|false|NULL)$")) throw Error(e,"非法 C 标识符 "+id);
        return id;
    }
    internal static string CallbackId(XElement e,string key)=>Id(e,key);
    internal static bool IsActionBlock(XElement e)=>e.Name.LocalName is "Event" or "OnEnter" or "OnLeave";
    static long Num(XElement e,string key,long fallback,long min,long max)
    {
        if(e.Attribute(key)==null)e.SetAttributeValue(key,fallback);
        var raw=Required(e,key);
        if(!long.TryParse(raw,out long n)||n<min||n>max)throw Error(e,$"{key} 范围为 {min} 至 {max}");
        e.SetAttributeValue(key,n);return n;
    }
    static Dictionary<string,XElement> Index(IEnumerable<XElement> elements,string key="id")
    {
        var result=new Dictionary<string,XElement>();
        foreach(var e in elements)if(!result.TryAdd(Id(e,key),e))throw Error(e,"重复的 "+key);
        return result;
    }
    public static XDocument Expand(XDocument raw,string baseDir)
    {
        if(raw.DocumentType!=null)throw new InvalidDataException("不支持 DTD");
        raw.Validate(Schema.Value,null);
        var doc=new XDocument(raw);
        var root=doc.Element("Project")??throw new InvalidDataException("根节点应为 Project");
        foreach(var group in root.Elements().GroupBy(e=>e.Name.LocalName))
        {
            if(group.Count()!=1)throw Error(group.First(),"工程分区重复");
            if(group.Key=="Theme")continue;
            string? childName=group.Key switch
            {
                "Timers"=>"Timer","Animations"=>"Animation","Display"=>null,"Variables"=>"Variable","Screens"=>"Screen","Images"=>"Image",
                "Fonts"=>"Font","Styles"=>"Style","Components"=>"Component",
                _=>throw Error(group.First(),"未知工程分区")
            };
            foreach(var node in group.Single().Elements())
                if(node.Name!=childName)throw Error(node,"此处应为 "+childName);
        }
        foreach(var e in root.Elements().SelectMany(g=>g.Elements()).Where(e=>e.Name.LocalName is "Screen" or "Component" or "Style").ToList())
        {
            if(e.Attribute("src")==null)continue;
            var file=Load(Path.GetFullPath(Required(e,"src"),baseDir)).Root!;
            if(file.Name!=e.Name)throw Error(e,"外部文件根节点不匹配");
            e.ReplaceWith(file);
        }
        var display=root.Element("Display")??throw Error(root,"缺少 Display");
        Num(display,"width",480,1,4096);Num(display,"height",272,1,4096);Num(display,"colorDepth",16,8,32);StudioHardware.Validate(doc);
        var screens=root.Element("Screens")??throw Error(root,"缺少 Screens");
        var pages=Index(screens.Elements("Screen"));
        if(pages.Count==0)throw Error(screens,"至少需要一个页面");
        if(screens.Attribute("startup")==null)screens.SetAttributeValue("startup",pages.Keys.First());
        if(!pages.ContainsKey(Required(screens,"startup")))throw Error(screens,"启动页面不存在");
        var vars=Index(root.Element("Variables")?.Elements("Variable")??[],"name");
        foreach(var v in vars.Values)
        {
            if((string?)v.Attribute("type")=="string"){
                var size=Num(v,"capacity",128,2,4096);
                if(System.Text.Encoding.UTF8.GetByteCount((string?)v.Attribute("value")??"")>=size)throw Error(v,"字符串初值超出容量");
                continue;
            }
            if((string?)v.Attribute("type")=="array"){
                var elements=Required(v,"value").Split(',');
                if(elements.Length>1024||elements.Any(x=>!int.TryParse(x,out _)))throw Error(v,"数组需要 1 到 1024 个逗号分隔的整数");
                continue;
            }
            (long lo,long hi)=Required(v,"type") switch {"uint8"=>(0,255),"uint16"=>(0,65535),"int32"=>(int.MinValue,int.MaxValue),"bool"=>(0,1),_=>throw Error(v,"变量类型错误")};
            lo=Num(v,"min",lo,lo,hi);hi=Num(v,"max",hi,lo,hi);
            if((string?)v.Attribute("type")=="bool"&&(lo!=0||hi!=1))throw Error(v,"布尔范围应为 0 到 1");
            var val=Required(v,"value");
            if((string?)v.Attribute("type")=="bool" && val is "true" or "false")continue;
            Num(v,"value",0,lo,hi);
        }
        var fonts=Index(root.Element("Fonts")?.Elements("Font")??[]);
        var images=Index(root.Element("Images")?.Elements("Image")??[]);
        foreach(var item in fonts.Values.Concat(images.Values))
        {
            if(item.Name=="Font"){
                Num(item,"size",20,8,96);
                if(Num(item,"bpp",4,1,4)==3)throw Error(item,"bpp 仅支持 1、2、4");
                var compression=(string?)item.Attribute("compression")??"auto";
                if(compression is not ("auto" or "none" or "rle"))throw Error(item,"compression 仅支持 auto、none、rle");
                if((int)item.Attribute("bpp")! ==1&&compression=="rle")throw Error(item,"1bpp 不支持 RLE，请选择 none 或 auto");
            }
            var path=Required(item,"src");
            if(!File.Exists(Path.GetFullPath(path,baseDir))&&!(item.Name=="Font"&&path.StartsWith("system:")))throw Error(item,"找不到资源 "+path);
        }
        if(fonts.Keys.Intersect(images.Keys).Any())throw Error(root,"字体和图片标识重复");
        var theme=new ThemeResolver(root);
        _=Index(root.Element("Styles")?.Elements("Style")??[]);
        var components=Index(root.Element("Components")?.Elements("Component")??[],"name");
        int budget=10000;
        void Resolve(XElement e,int depth)
        {
            if(depth>32||--budget<0)throw Error(e,"嵌套过深或组件递归");
            if(components.TryGetValue(e.Name.LocalName,out var c))
            {
                var view=new XElement(c.Element("View")?.Elements().Single()??throw Error(c,"需要一个 View 根控件"));
                var instance=Id(e);
                ResolveParameters(c,e,view,vars);
                foreach(var child in view.Descendants().Attributes("id"))child.Value=instance+"_"+child.Value;
                foreach(var a in e.Attributes().Where(a=>a.Name.LocalName is "id" or "x" or "y" or "width" or "height"))view.SetAttributeValue(a.Name,a.Value);
                e.ReplaceWith(view);Resolve(view,depth+1);return;
            }
            theme.Apply(e);
            if(e.Name=="NumericDisplay")ExpandNumericDisplay(e,vars);
            foreach(var child in e.Elements().Where(x=>!IsActionBlock(x)).ToList())Resolve(child,depth+1);
        }
        foreach(var screen in pages.Values)
        {
            Resolve(screen,0);
            if(screen.Element("Event")!=null)throw Error(screen,"请将 Event 放入具体控件");
            foreach(var group in screen.Elements().Where(IsActionBlock).GroupBy(a=>a.Name)){
                if(group.Count()>1)throw Error(screen,"页面生命周期重复 "+group.Key);
                CheckActions(group.First(),screen,root,pages,vars);
            }
            var widgets=Index(screen.Descendants().Where(w=>!w.AncestorsAndSelf().Any(IsActionBlock)));
            foreach(var w in widgets.Values)
            {
                var kind=w.Name.LocalName;
                if(w.Parent!=screen&&!Container(w.Parent!))throw Error(w,"父控件不是容器");
                if(w.Elements().Any(x=>x.Name.LocalName is "OnEnter" or "OnLeave"))throw Error(w,"页面动作只能放在 Screen 下");
                Fields(w,vars,images);
                foreach(string coord in new[]{"x","y"})if(!Dynamic(w,coord))Num(w,coord,0,-32768,32767);
                Num(w,"width",100,1,4096);Num(w,"height",40,1,4096);
                int width=(int)w.Attribute("width")!,height=(int)w.Attribute("height")!;
                if(kind=="Slider"&&(width<2||height<6))throw Error(w,"滑块最小尺寸为 2×6");
                if(kind=="Switch"&&width<height)throw Error(w,"开关宽度不能小于高度");
                if(kind=="Switch"&&w.Attribute("value") is XAttribute state&&state.Value is not ("true" or "false" or "1" or "0"))throw Error(w,"开关值应为 true/false 或 1/0");
                if(w.Attribute("radius")!=null)Num(w,"radius",0,0,255);
                if(kind=="Image"&&w.Attribute("images")==null&&!images.ContainsKey(Required(w,"src")))throw Error(w,"图片不存在");
                if((string?)w.Attribute("font") is string font&&!fonts.ContainsKey(font)&&font is not ("consolas14" or "consolas23" or "consolas24" or "consolas32" or "song23"))throw Error(w,"字体不存在 "+font);
                if(kind=="Chart")
                {
                    Num(w,"points",60,2,1024);
                    if(w.Attribute("history") is XAttribute values)
                        foreach(string number in values.Value.Split(','))
                            if(!int.TryParse(number,out _))throw Error(w,"history 必须是以逗号分隔的整数");
                }
                if(kind=="Arc")
                {
                    if(Math.Min(width,height)<6)throw Error(w,"圆弧尺寸过小");
                    if(w.Attribute("startAngle")!=null)Num(w,"startAngle",0,0,359);
                    if(w.Attribute("sweep")!=null)Num(w,"sweep",360,1,360);
                    if(w.Attribute("thickness")!=null)Num(w,"thickness",1,1,(Math.Min(width,height)-1)/2);
                }
                if(kind is "Progress" or "Slider" or "Arc" or "Chart")
                {
                    var min=Num(w,"min",0,0,65534);var max=Num(w,"max",100,min+1,65535);
                    if(w.Attribute("bind")==null)Num(w,"value",min,min,max);
                }
                if(w.Attribute("bind") is XAttribute b)
                {
                    if(!vars.TryGetValue(b.Value,out var v))throw Error(w,"找不到变量 "+b.Value);
                    if(kind is not ("Label" or "Progress" or "Arc" or "Chart" or "Slider" or "Switch")&&!ExtraWidgets.Numeric.Contains(kind)&&!ExtraWidgets.Boolean.Contains(kind))throw Error(w,"不支持绑定");
                    if((string?)v.Attribute("type")=="array")throw Error(w,"请使用 expr 访问数组元素");
                    if(kind!="Label"&&((string?)v.Attribute("type")=="string"||((kind=="Switch"||ExtraWidgets.Boolean.Contains(kind))!=((string?)v.Attribute("type")=="bool"))))throw Error(w,"绑定变量类型不匹配");
                    if(kind=="Label" && (string?)v.Attribute("type")!="string")
                    {
                        string f=(string?)w.Attribute("format")??"%d";
                        if(!Regex.IsMatch(f,@"\A(?:[^%]|%%)*%[du](?:[^%]|%%)*\z")||f.Length>128)throw Error(w,"format 需要一个 %d 或 %u，百分号写 %%");
                    }
                }
                if((string?)w.Attribute("mode") is string mode&&(w.Attribute("bind")==null||mode!="OneWay"&&(mode!="TwoWay"||kind is not ("Switch" or "Slider")&&!ExtraWidgets.Writable.Contains(kind))))throw Error(w,"无效绑定模式");
                foreach(var ev in w.Elements("Event")){
                    if((string?)ev.Attribute("type")=="valueChanged"){
                        if((string?)w.Attribute("mode")!="TwoWay")throw Error(w,"valueChanged 需要双向绑定");
                    }else if(!Events.ContainsKey(Required(ev,"type")))throw Error(w,"未知事件 "+ev.Attribute("type")!.Value);
                    CheckActions(ev,screen,root,pages,vars);
                }
            }
            Fields(screen,vars,images);
            var duplicate=widgets.Values.Where(w=>w.Attribute("focusOrder")!=null).GroupBy(w=>(int)w.Attribute("focusOrder")!).FirstOrDefault(g=>g.Count()>1);
            if(duplicate!=null)throw Error(duplicate.Last(),"同一页的按键顺序不能重复");
            foreach(var w in widgets.Values.Where(x=>x.Attribute("relativeTo")!=null)){
                if(!widgets.TryGetValue(Required(w,"relativeTo"),out var anchor)||anchor==w||anchor.Parent!=w.Parent)
                    throw Error(w,"相对定位需要同容器的其他控件");
            }
        }
        CheckTasks(root,pages,vars);
        Allow(root,"name");
        Allow(display,"width height colorDepth rotation swap heap bufferLines buffers transfer dmaMinPixels dmaTimeoutMs cache filesystem flashKiB ramKiB engine exportMode strategy mcu externalRamKiB externalFlashKiB reserveFlashKiB reserveRamKiB displayBus touchTolerance touchTrigger touchReleaseMs");
        Allow(screens,"startup history schedule cachePages");
        if(screens.Attribute("cachePages")!=null)Num(screens,"cachePages",0,0,32);
        Choice(screens,"schedule","all","active");
        if(screens.Attribute("history")!=null)Num(screens,"history",4,1,32);
        foreach(var font in fonts.Values)Allow(font,"id src size weight charset bpp compression storage");
        foreach(var image in images.Values)Allow(image,"id src format compression storage");
        foreach(var container in screens.Descendants().Where(x=>x.Attribute("layout")!=null))Layout(container);
        foreach(var page in pages.Values){
            var pending=page.Descendants().Where(x=>x.Attribute("relativeTo")!=null).ToHashSet();
            while(pending.Count>0){
                bool progress=false;
                foreach(var w in pending.ToArray()){
                    var anchor=w.Parent!.Elements().First(x=>(string?)x.Attribute("id")==Required(w,"relativeTo"));
                    if(pending.Contains(anchor))continue;
                    if(new[]{w,anchor}.Any(e=>Dynamic(e,"x")||Dynamic(e,"y"))||w.Parent.Attribute("layout")!=null)
                        throw Error(w,"相对定位不能与动态坐标、自动布局合用");
                    int dx=(int)anchor.Attribute("width")!-(int)w.Attribute("width")!;
                    int dy=(int)anchor.Attribute("height")!-(int)w.Attribute("height")!;
                    var mode=(string?)w.Attribute("anchor");
                    int x=(int)w.Attribute("x")!+(int)anchor.Attribute("x")!+(mode=="left"?0:mode=="right"?dx:dx/2);
                    int y=(int)w.Attribute("y")!+(int)anchor.Attribute("y")!+(mode=="top"?0:mode=="bottom"?dy:dy/2);
                    if(x is <-32768 or >32767 || y is <-32768 or >32767)throw Error(w,"相对定位超范围");
                    w.SetAttributeValue("x",x);w.SetAttributeValue("y",y);w.Attribute("relativeTo")!.Remove();w.Attribute("anchor")?.Remove();
                    pending.Remove(w);progress=true;
                }
                if(!progress)throw Error(page,"相对定位循环引用");
            }
        }
        root.Element("Theme")?.Remove();root.Element("Styles")?.Remove();root.Element("Components")?.Remove();
        foreach(var attr in screens.Descendants().Attributes().Where(a=>a.Name.LocalName is "bg" or "color"))
            if(!attr.Value.StartsWith("{")&&!Regex.IsMatch(attr.Value,@"^#[0-9A-Fa-f]{6}\z"))throw Error(attr.Parent!,"颜色格式应为 #RRGGBB");
        return doc;
    }
    static void Layout(XElement container)
    {
        if(container.Name!="Screen"&&!Container(container))throw Error(container,"仅容器支持布局");
        var items=container.Elements().Where(e=>!IsActionBlock(e)).ToArray();
        int columns=Required(container,"layout") switch
        {
            "row"=>Math.Max(items.Length,1),"column"=>1,"grid"=>(int)Num(container,"columns",2,1,256),
            _=>throw Error(container,"布局需为 row、column 或 grid")
        };
        int gap=(int)Num(container,"gap",0,0,4096),pad=(int)Num(container,"padding",0,0,4096);
        int[] widths=new int[columns];
        for(int i=0;i<items.Length;i++)widths[i%columns]=Math.Max(widths[i%columns],(int)items[i].Attribute("width")!);
        int y=pad;
        foreach(var row in items.Chunk(columns))
        {
            int x=pad;
            for(int i=0;i<row.Length;i++)
            {
                if(x>32767||y>32767)throw Error(row[i],"自动布局坐标超限");
                row[i].SetAttributeValue("x",x);row[i].SetAttributeValue("y",y);x+=widths[i]+gap;
            }
            y+=row.Max(e=>(int)e.Attribute("height")!)+gap;
        }
    }
    public static void Export(XDocument raw,string baseDir,string outputDir,bool package=true)
    {
        var doc=Expand(raw,baseDir);
        Directory.CreateDirectory(outputDir);
        if(package && (string?)doc.Root!.Element("Display")?.Attribute("exportMode")=="engine"){
            FirmwareBundle.Write(doc,outputDir);
            return;
        }
        Assets.Write(doc,baseDir,outputDir);
        Generator.Generate(doc,outputDir);
        Handoff.Write(doc,outputDir);
        MemoryBudget.Write(doc,outputDir);
        if(package)FirmwareBundle.Write(doc,outputDir);
    }
}

using System.Text.Json;
using System.Xml.Linq;
using System.Xml;

namespace SglStudio.Desktop;

internal sealed partial class Workspace(Form owner) : IDisposable
{
    const string Empty = """
        <Project name="新建工程">
          <Display width="480" height="272" colorDepth="16"/>
          <Variables><Variable name="count" type="int32" value="0" min="0" max="100"/></Variables>
          <Screens startup="home">
            <Screen id="home" bg="#101828">
              <Label id="counter" x="160" y="60" width="160" height="44" bind="count" format="%d"/>
              <Button id="add" x="160" y="130" width="160" height="48" text="+1" radius="8">
                <Event type="clicked"><Increment variable="count" value="1"/></Event>
              </Button>
            </Screen>
          </Screens>
        </Project>
        """;
    string? file, draft;
    string folder = Environment.CurrentDirectory, saved = "";
    readonly string scratch = Path.Combine(Path.GetTempPath(),"SglStudio",Guid.NewGuid().ToString("N"));
    XDocument raw=null!, model=null!, runtimeModel=null!;
    Simulation sim=null!;
    readonly Stack<string> undo=new(), redo=new();
    readonly List<string> calls=[];
    NativePreview? native;
    long nativeTime,frameNumber;
    public byte[]? CurrentFrame {get;private set;}
    string? previousTick;
    public bool Loaded => raw!=null;
    bool Dirty => draft!=null || raw.ToString()!=saved;

    void Reset(string? screen=null)
    {
        runtimeModel=new XDocument(model);sim=new Simulation(runtimeModel);
        sim.Called+=fn=>calls.Add(fn);
        if(model.Descendants("Screen").Any(x=>(string?)x.Attribute("id")==screen))sim.Screen=screen!;
    }
    void Load(string? path)
    {
        var next=path==null?XDocument.Parse(Empty):Studio.Load(path);TrimOutsideRoot(next);
        var dir=path==null?Environment.CurrentDirectory:Path.GetDirectoryName(path)!;
        var expanded=Studio.Expand(new XDocument(next),dir);
        raw=next;model=expanded;file=path;folder=dir;saved=raw.ToString();
        undo.Clear();redo.Clear();draft=null;Reset();MarkDisk();
    }
    // DOMParser drops whitespace outside the root. Ignore that difference in dirty checks.
    static void TrimOutsideRoot(XDocument doc)=>doc.Nodes().OfType<XText>().Where(n=>string.IsNullOrWhiteSpace(n.Value)).Remove();
    static XDocument Parse(string xml)
    {
        using var reader=XmlReader.Create(new StringReader(xml),new XmlReaderSettings{
            DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16000000});
        var doc=XDocument.Load(reader,LoadOptions.SetLineInfo);TrimOutsideRoot(doc);return doc;
    }
    void Apply(string xml,Stack<string>? history=null)
    {
        var next=Parse(xml);
        var expanded=Studio.Expand(new XDocument(next),folder);
        draft=null;
        if(raw.ToString()!=next.ToString()){
            Revision();
            (history??undo).Push(raw.ToString());
            if(history==null)redo.Clear();
        }
        raw=next;model=expanded;Reset(sim.Screen);
    }
    void Caption()=>owner.Text=$"{(Dirty?"* ":"")}{raw.Root!.Attribute("name")?.Value}   ·   SGL Studio";
    object State()
    {
        var images=new Dictionary<string,string>();
        foreach(var item in model.Root!.Element("Images")?.Elements("Image")??[]){
            string source=Path.GetFullPath((string)item.Attribute("src")!,folder);
            string type=Path.GetExtension(source).ToLowerInvariant() switch{".png"=>"png",".gif"=>"gif",".bmp"=>"bmp",".jpg" or ".jpeg"=>"jpeg",_=>""};
            if(type!="" && File.Exists(source))images[(string)item.Attribute("id")!]=
                $"data:image/{type};base64,"+Convert.ToBase64String(File.ReadAllBytes(source));
        }
        previousTick=null;
        var fontFiles=new Dictionary<string,string>();
        foreach(var f in model.Root!.Element("Fonts")?.Elements("Font")??[]){
            string src=(string?)f.Attribute("src")??"";
            if(src.StartsWith("system:")||fontFiles.ContainsKey(src)||
                Path.GetExtension(src).ToLowerInvariant() is not (".ttf" or ".otf"))continue;
            var path=Path.GetFullPath(src,folder);
            if(File.Exists(path))fontFiles[src]=Convert.ToBase64String(File.ReadAllBytes(path));
        }
        return new {version,fontFiles,xml=raw.ToString(),expanded=sim.Snapshot(),running=sim.Running,path=file??"",images,values=sim.AllValues,
            screen=sim.Screen,pageStack=sim.PageStack,history=History(),dirty=Dirty,canUndo=undo.Count>0,canRedo=redo.Count>0};
    }
    object History()=>sim.Values.Keys.ToDictionary(k=>k,k=>sim.History(k));

    public bool Confirm()
    {
        if(!Loaded||!Dirty)return true;
        var answer=MessageBox.Show(owner,"是否保存当前工程的修改？","SGL Studio",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
        if(answer!=DialogResult.Yes)return answer==DialogResult.No;
        try{if(draft!=null)Apply(draft);return Save(false);}
        catch(Exception ex){MessageBox.Show(owner,ex.Message,"保存失败");return false;}
    }

    bool Save(bool choose)
    {
        string? target=file;
        if(choose||target==null){
            using var dlg=new SaveFileDialog{FileName=file==null?"project":Path.GetFileNameWithoutExtension(file),DefaultExt="sglproj",AddExtension=true,Filter="SGL Studio 工程 (*.sglproj)|*.sglproj|XML 工程 (*.xml)|*.xml"};
            if(dlg.ShowDialog(owner)!=DialogResult.OK)return false;
            target=dlg.FileName;
        }
        var dir=Path.GetDirectoryName(target)!;
        var next=new XDocument(raw);
        bool moving=!string.Equals(folder,dir,StringComparison.OrdinalIgnoreCase);
        if(moving){
            foreach(var attr in next.Root!.Elements().Where(g=>g.Name.LocalName is "Screens" or "Fonts" or "Images" or "Components" or "Styles").Elements().Attributes("src")){
                if(!attr.Value.StartsWith("system:")&&!Path.IsPathRooted(attr.Value))
                    attr.Value=Path.GetRelativePath(dir,Path.GetFullPath(attr.Value,folder));
            }
        }
        var expanded=Studio.Expand(new XDocument(next),dir);
        string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{next.Save(temp);File.Move(temp,target,true);}finally{if(File.Exists(temp))File.Delete(temp);}
        if(moving){undo.Clear();redo.Clear();}
        raw=next;model=expanded;file=target;folder=dir;saved=raw.ToString();draft=null;MarkDisk();
        return true;
    }

    string? stamp;
    async Task<string> Generate(bool export,bool live=false)
    {
        var source=live?sim.PreviewSource(raw):raw;
        string dest=export?Path.Combine(folder,FirmwareBundle.Folder(raw)):Path.Combine(scratch,"generated");
        var inputs=raw.Descendants().Attributes("src").Concat(model.Root!.Elements()
            .Where(g=>g.Name.LocalName is "Images" or "Fonts").Elements().Attributes("src"))
            .Where(a=>!a.Value.StartsWith("system:")).Select(a=>Path.GetFullPath(a.Value,folder)).Distinct();
        string key=folder+source+string.Join("\n",inputs.Select(f=>f+File.GetLastWriteTimeUtc(f).Ticks));
        if(export || stamp!=key || !File.Exists(Path.Combine(dest,"ui.c"))){
            await Task.Run(()=>Studio.Export(new XDocument(source),folder,dest,export));
            if(!export)stamp=key;
        }
        return dest;
    }
    async Task<object> Code(bool export)
    {
        var dest=await Generate(export);
        bool onlyEngine=export && FirmwareBundle.Folder(raw)=="generated-engine";
        var files=new Dictionary<string,string>();
        long bytes=0;
        foreach(var name in new[]{"ui.c","ui.h","assets.c","assets.h","fonts.json","assets.json","images.json","hardware.json","budget.json","bindings.csv","INTEGRATION.md","manifest.json","CMakeLists.txt","config/sgl_config.h","PORTING.md","port/sgl_port.h"}){
            var path=Path.Combine(dest,name);
            if(!File.Exists(path))continue;
            files[name]=File.ReadAllText(path);
            if(name.EndsWith(".c")||name.EndsWith(".h"))bytes+=new FileInfo(path).Length;
        }
        return new {files,budget=onlyEngine?(JsonElement?)null:JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(dest,"budget.json"))),images=JsonSerializer.Deserialize<JsonElement>(files.GetValueOrDefault("images.json","[]")),fonts=JsonSerializer.Deserialize<JsonElement>(files.GetValueOrDefault("fonts.json","[]")),bytes,path=export?dest:"",projectPath=file,project=export?State():null};
    }

    public async Task<object> Handle(JsonElement q)
    {
        string Get(string k)=>q.TryGetProperty(k,out var v)?v.ToString():"";
        string action=Get("action"),xml=Get("xml"),name=Get("name"),kind=Get("kind"),page=Get("page");
        long Value()=>long.Parse(Get("value"));
        object cancelled=new {cancelled=true};
        try{
            if(action is "save" or "saveAs" or "code" or "export" or "native" && xml!="" && xml!=raw.ToString())Apply(xml);
            switch(action){
                case "init":
                    if(!Loaded){
                        var arg=Environment.GetCommandLineArgs().Skip(1).FirstOrDefault();
                        var path=arg!=null&&!arg.StartsWith("--")?Path.GetFullPath(arg):Path.Combine(AppContext.BaseDirectory,"samples","Volt","project.xml");
                        try{Load(path);}catch(Exception ex){Load(null);MessageBox.Show(owner,ex.Message,"打开工程失败");}
                    }
                    break;
                case "draft":draft=xml==raw.ToString()||Get("clear")=="True"?null:xml;return new {};
                case "componentValidate":{
                    var next=Parse(xml);
                    CheckSources(next);
                    Studio.Expand(next,folder);
                    var template=next.Root!.Element("Components")?.Elements("Component").FirstOrDefault(n=>(string?)n.Attribute("name")==name);
                    if(template!=null && template.Elements("Param").All(p=>p.Attribute("default")!=null)
                        && !next.Root.Element("Screens")!.Descendants().Any(n=>n.Name.LocalName==name)
                        && next.Root.Element("Screens")!.Elements("Screen").FirstOrDefault(n=>n.Attribute("src")==null) is {} testPage
                        && (template.Elements("Param").Any() || !template.ToString().Contains("${"))){
                        testPage.Add(new XElement(name,new XAttribute("id","check"+Guid.NewGuid().ToString("N"))));
                        Studio.Expand(next,folder);
                    }
                    return new {valid=true};
                }
                case "componentProbe":return await ProbeComponent(Parse(xml),int.TryParse(Get("ms"),out var msPart)?msPart:0);
                case "componentAssets":return ComponentAssets(q);
                case "componentFiles":return ImportComponentFiles(q);
                case "apply":Apply(xml);break;
                case "undo":case "redo":
                    var (from,to)=action=="undo"?(undo,redo):(redo,undo);
                    if(from.Count>0){Apply(from.Peek(),to);from.Pop();}break;
                case "save":case "saveAs":if(!Save(action=="saveAs"))return cancelled;break;
                case "welcomeInfo":
                    return new{startup=Environment.GetCommandLineArgs().Length==1,
                        testing=Environment.GetCommandLineArgs().Skip(1).Any(a=>a.StartsWith("--")),
                        welcomeTest=Environment.GetCommandLineArgs().Contains("--welcome-test"),
                        folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"SGL Studio")};
                case "newFolder":
                    using(var picker=new FolderBrowserDialog{Description="选择工程父目录",UseDescriptionForTitle=true})
                        return picker.ShowDialog(owner)==DialogResult.OK?new{folder=picker.SelectedPath}:cancelled;
                case "createProject":
                    if(!Confirm())return cancelled;
                    CreateProject(q);break;
                case "openRecent":
                    var recent=Path.GetFullPath(Get("path"));
                    if(Path.GetExtension(recent).ToLowerInvariant() is not (".xml" or ".sglproj")||!File.Exists(recent))
                        throw new FileNotFoundException("找不到此工程，请重新打开。");
                    if(!Confirm())return cancelled;
                    Load(recent);break;
                case "new":if(!Confirm())return cancelled;Load(null);break;
                case "sample":
                    string sample=Get("sample");
                    if(sample is not ("Helio" or "ModernKit" or "StudioFlow" or "PowerLab" or "WidgetGallery" or "BatteryMonitor" or "Counter" or "BatteryCard" or "Components" or "Volt"))
                        throw new ArgumentException("未找到内置示例");
                    if(!Confirm())return cancelled;
                    Load(Path.Combine(AppContext.BaseDirectory,"samples",sample,"project.xml"));break;
                case "open":
                    if(!Confirm())return cancelled;
                    using(var dlg=new OpenFileDialog{Filter="SGL Studio 工程 (*.sglproj, *.xml)|*.sglproj;*.xml|SGL Studio 工程 (*.sglproj)|*.sglproj|XML 工程 (*.xml)|*.xml"}){
                        if(dlg.ShowDialog(owner)!=DialogResult.OK)return cancelled;
                        Load(dlg.FileName);
                    }break;
                case "import":
                    using(var dlg=new OpenFileDialog{Filter=kind=="Font"?"字体|*.ttf;*.otf":"图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif"}){
                        if(dlg.ShowDialog(owner)!=DialogResult.OK)return new {};
                        return new {src=Path.GetRelativePath(folder,dlg.FileName)};
                    }
                case "fileAssociation":return ProjectFiles.Change(q.TryGetProperty("enable",out var enable)?enable.GetBoolean():null);
                case "skillsFolder":
                    var skills=Path.Combine(AppContext.BaseDirectory,"skills");
                    if(!Directory.Exists(skills))throw new DirectoryNotFoundException("本目录没有随包技能，请使用完整发行版。");
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(skills){UseShellExecute=true});
                    return new {};
                case "folder":
                    var dir=Path.Combine(folder,FirmwareBundle.Folder(raw));
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Directory.Exists(dir)?dir:folder){UseShellExecute=true});
                    return new {};
                case "export":if(file==null&&!Save(false))return cancelled;return await Code(true);
                case "code":return await Code(false);
                case "performanceBoard":
                    return KeepPerformance(await BoardSerial.Capture(q.GetProperty("port").GetString()??""));
                case "performance":
                    if(draft!=null)throw new InvalidOperationException("请先应用 XML。");
                    return KeepPerformance(await CapturePerformance(page));
                case "performanceImport":
                    var serial=Get("content");
                    return KeepPerformance(await Task.Run(()=>ImportPerformance(serial)));
                case "performanceSave":
                    var data=SnapshotJson();
                    using(var dialog=new SaveFileDialog{FileName="SGL-profile.json",Filter="原生性能快照|*.json",DefaultExt="json"}){
                        if(dialog.ShowDialog(owner)!=DialogResult.OK)return cancelled;
                        File.WriteAllText(dialog.FileName,data);
                        return new{saved=true};
                    }
                case "performanceClear":performanceData=null;return new{};
                case "memoryProfile":return await MemoryAdvisor.MeasureAsync(model,await Generate(false));
                case "map":
                    using(var chooser=new OpenFileDialog{Filter="链接映射文件|*.map;*.txt|所有文件|*.*"}){
                        if(chooser.ShowDialog(owner)!=DialogResult.OK)return cancelled;
                        return await Task.Run(()=>MemoryBudget.ReadMap(chooser.FileName));
                    }
                case "sim":
                    calls.Clear();
                    if(page!="" && model.Descendants("Screen").Any(x=>(string?)x.Attribute("id")==page))sim.Screen=page;
                    switch(kind){
                        case "reset":Reset();break;
                        case "set":sim.SetRaw(name,Get("value"));break;
                        case "tick":sim.Tick(Value());break;
                        case "event":sim.Dispatch(name,Get("event"));break;
                        case "click":sim.Click(name);break;
                        case "input":sim.Input(name,Value());break;
                        case "screen":break;
                        case "back":sim.Back();break;
                        case "home":sim.Home();break;
                        default:throw new ArgumentException("未知仿真动作");
                    }
                    if(kind=="tick" && page==sim.Screen && Get("partial")=="True"){
                        var current=sim.ScreenSnapshot();
                        var patch=current==previousTick?null:current;
                        previousTick=current;
                        return new {screen=sim.Screen,pageStack=sim.PageStack,values=sim.AllValues,history=History(),patch,running=sim.Running,calls=calls.ToArray()};
                    }
                    previousTick=null;
                    return new {screen=sim.Screen,pageStack=sim.PageStack,values=sim.AllValues,history=History(),expanded=sim.Snapshot(),running=sim.Running,calls=calls.ToArray()};
                case "native":
                    native?.Dispose();native=await NativePreview.StartAsync(await Generate(false,Get("live")=="True"),syncOnStart:true);
                    CurrentFrame=null;
                    native.Command("screen "+(page==""?sim.Screen:page));
                    if(Get("live")=="True")foreach(var (k,v) in sim.Values)native.Command($"set {k} {v}");
                    var display=model.Root!.Element("Display")!;
                    native.Command("sync-end");
                    nativeTime=Environment.TickCount64;
                    return new {width=(int)display.Attribute("width")!,height=(int)display.Attribute("height")!,keys=model.Descendants().Any(o=>o.Attribute("focusOrder")!=null)};
                case "stop":CurrentFrame=null;native?.Dispose();native=null;return new {};
                case "frame":
                    var runtime=native??throw new InvalidOperationException("未启动原生仿真");
                    return await Task.Run(()=>{
                        // The preview process advances 40 ms after each pointer command.
                        long now=Environment.TickCount64;
                        long elapsed=Math.Clamp(now-nativeTime,0,60000);
                        if(elapsed>0)runtime.Command($"tick {elapsed}");
                        nativeTime=Math.Max(nativeTime,now);
                        if(kind=="key"){
                            int code=int.Parse(Get("code"));
                            if(code is <1 or >7)throw new ArgumentException("无效按键");
                            runtime.Command($"key {code}");
                        }
                        if(kind is "down" or "move" or "up"){
                            runtime.Command($"{kind} {int.Parse(Get("x"))} {int.Parse(Get("y"))}");
                            nativeTime+=40;
                        }
                        bool changed=runtime.Command("changed")!="OK 0";
                        if(Get("stream")!="True")return (object)new {src="data:image/bmp;base64,"+Convert.ToBase64String(runtime.Frame())};
                        if(!changed && CurrentFrame!=null)return new {unchanged=true};
                        CurrentFrame=runtime.Frame();
                        return new {src="https://frames.invalid/frame.bmp?v="+(++frameNumber)};
                    });
                default:throw new ArgumentException("未知工作台指令 "+action);
            }
            return State();
        }finally{if(Loaded)Caption();}
    }
    public void Dispose()
    {
        native?.Dispose();
        try{if(Directory.Exists(scratch))Directory.Delete(scratch,true);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
}

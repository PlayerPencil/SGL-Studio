using System.Text.Json;

namespace SglMCP;

// Every key comes from a compile-time resource. Never resolve client paths on disk.
internal static class Knowledge
{
    const string Prefix="sgl-studio://library/";
    const string Main="sgl-studio", Beauty="sgl-studio-beautify";
    static readonly System.Reflection.Assembly Assembly=typeof(Knowledge).Assembly;
    internal static readonly string Version=Assembly.GetName().Version!.ToString(3);
    static readonly string[] Files=Assembly.GetManifestResourceNames().Where(n=>n.StartsWith("guide/"))
        .Select(n=>n[6..]).Order(StringComparer.Ordinal).ToArray();
    static readonly JsonElement Palette=JsonSerializer.Deserialize<JsonElement>(Assembly.GetManifestResourceStream("palette")!);
    static readonly Dictionary<string,string> Examples=new(){
        ["Helio"]="澜光微网",["Volt"]="储能仪表",["StudioFlow"]="主题与页面调度",["PowerLab"]="储能测试台",
        ["ModernKit"]="六控件对比",["WidgetGallery"]="控件图鉴",["BatteryMonitor"]="电池监控",
        ["Components"]="组件复用",["BatteryCard"]="电池组件设计",["Counter"]="计数器",["TaskLab"]="离页暂停",["TaskLabAll"]="后台继续",["Atelier"]="深海青实验室"
    };
    internal const string Guide="首次连接请先调用 studio_overview 和 skill_read({}) 阅读 sgl-studio。美化前用 skill_read({\"skill\":\"sgl-studio-beautify\"}) 和 design_guide。用 skill_list 查章节，用 widget_catalog 查属性、事件和绑定，example_list 和 example_read 查示例。支持 Resources 时可直接读 "+Prefix+"skills/sgl-studio/SKILL.md 和 "+Prefix+"skills/sgl-studio-beautify/SKILL.md。页面调度见 references/features.md，任务见 references/tasks.md，组件制作见 references/component-design.md。";
    static string Mime(string path)=>Path.GetExtension(path) switch{
        ".png"=>"image/png",".xml"=>"application/xml",".md"=>"text/markdown",".yaml"=>"application/yaml",_=>"text/plain"
    };
    static string[] Children(string dir)=>Files.Where(f=>f.StartsWith(dir+"/",StringComparison.Ordinal)).Select(f=>f[(dir.Length+1)..]).ToArray();
    static string Read(string path){
        if(!Files.Contains(path,StringComparer.Ordinal))throw new ArgumentException("找不到该内置文件，请核对 skill_list 或 example_list 的路径。");
        using var stream=Assembly.GetManifestResourceStream("guide/"+path)!;
        if(Mime(path)=="image/png"){
            using var bytes=new MemoryStream();stream.CopyTo(bytes);return Convert.ToBase64String(bytes.ToArray());
        }
        using var reader=new StreamReader(stream);return reader.ReadToEnd();
    }
    static string Folder(string id)=>id switch{
        "TaskLab" or "TaskLabAll"=>$"skills/{Main}/assets/{id}",
        "Atelier"=>$"skills/{Beauty}/assets/{id}",
        _=>"samples/"+id
    };
    internal static object Resources()=>Files.Select(f=>new{uri=Prefix+f,name=f,mimeType=Mime(f)});
    internal static object? Resource(string uri){
        var f=Files.FirstOrDefault(f=>Prefix+f==uri);
        if(f==null)return null;
        var mimeType=Mime(f);
        return mimeType=="image/png"?(object)new{uri,mimeType,blob=Read(f)}:new{uri,mimeType,text=Read(f)};
    }
    internal static object Prompts()=>new[]{
        new{name="studio_start",description="读操作技能，检查工程，规划页面与数据绑定。"},
        new{name="studio_beautify",description="读控件美化技能，在保留交互和资源预算的前提下优化界面。"}
    };
    internal static object? Prompt(string name){
        if(name is not ("studio_start" or "studio_beautify"))return null;
        var skill=name=="studio_start"?Main:Beauty;
        return new{role="user",content=new{type="text",text="请根据以下内置手册先检查工程并提出方案。未得到用户要求前不修改、保存或烧录。\n"+Read($"skills/{skill}/SKILL.md")}};
    }
    static string Section(string path,string tag){
        var parts=Read(path).Replace("\r\n","\n").Split("\n## ");
        var part=parts.Skip(1).FirstOrDefault(x=>x.StartsWith(tag+" ·",StringComparison.Ordinal));
        return part!=null?"## "+part.Trim():throw new ArgumentException("此控件暂无配方，请查询 skill_list。");
    }
    static object Widget(string? query,bool design){
        var widgets=Palette.GetProperty("widgets").EnumerateObject();
        if(query==null){
            if(design)return new{workflow=Read($"skills/{Beauty}/references/workflow.md"),next="design_guide({widget: 'Gauge'})"};
            return new{widgets=widgets.Select(w=>new{tag=w.Name,title=w.Value.GetProperty("title"),group=w.Value.GetProperty("group")}),variants=Palette.GetProperty("variants")};
        }
        foreach(var w in widgets){
            if(!w.Name.Equals(query,StringComparison.OrdinalIgnoreCase)&&w.Value.GetProperty("title").GetString()!=query)continue;
            if(design)return new{tag=w.Name,recipe=Section($"skills/{Beauty}/references/recipes.md",w.Name),example="Atelier"};
            bool twoWay=w.Value.GetProperty("twoWay").GetBoolean();
            return new{tag=w.Name,metadata=w.Value,geometry="id x y width height",
                events=Palette.GetProperty("events").EnumerateObject().Where(e=>twoWay||e.Name!="valueChanged").ToDictionary(e=>e.Name,e=>e.Value),
                note="事件为 XML 可声明项，实际触发取决于输入设备和控件。valueChanged 需要 TwoWay 和实际值变化。bind 为直接绑定类型，空表示无直接绑定。修改前按 references/xml.md 校验。",
                reference=Section($"skills/{Main}/references/widgets.md",w.Name)};
        }
        throw new ArgumentException("未知控件，请用 widget_catalog({}) 列出有效名称。");
    }
    static object Skills()=>new[]{Main,Beauty}.Select(skill=>new{skill,description=skill==Main?"工作台、XML、调度、任务、复用与设备集成":"控件配方、布局与原生效果对比",
        uri=Prefix+"skills/"+skill+"/SKILL.md",files=Children("skills/"+skill)});
    internal static Dictionary<string,object> Call(string name,JsonElement args){
        string? Arg(string key)=>args.TryGetProperty(key,out var v)?v.GetString():null;
        try{
            if(name is "skill_read" or "example_read"){
                string dir,leaf;
                if(name=="skill_read"){
                    var skill=Arg("skill")??Main;
                    if(skill is not (Main or Beauty))throw new ArgumentException("未知技能，请调用 skill_list。");
                    dir="skills/"+skill;leaf=Arg("path")??"SKILL.md";
                }else{
                    var id=Examples.FirstOrDefault(x=>x.Key.Equals(Arg("example"),StringComparison.OrdinalIgnoreCase)||x.Value==Arg("example")).Key;
                    if(id==null)throw new ArgumentException("未知工程，请调用 example_list。");
                    dir=Folder(id);leaf=Arg("path")??"project.xml";
                }
                var path=dir+"/"+leaf;
                var data=Read(path);
                object block=Mime(path)=="image/png"?(object)new{type="image",mimeType="image/png",data}:new{type="text",text=data};
                return new(){["content"]=new[]{block}};
            }
            object value=name switch{
                "studio_overview"=>new{version=Version,guide=Program.Guide,skills=Skills(),workflow="project_inspect → project_open → project_validate → 按用户要求编辑 → 再校验 → preview_render 和 memory_analyze → 按需保存或生成。用 performance_capture 主动采集原生性能，performance_board 从指定 COM 端口读实板，performance_report 读取已有快照。资料查询离线可用。"},
                "skill_list"=>new{skills=Skills()},
                "example_list"=>new{examples=Examples.Select(x=>new{id=x.Key,title=x.Value,files=Children(Folder(x.Key))})},
                "widget_catalog" or "design_guide"=>Widget(Arg("widget"),name=="design_guide"),
                _=>throw new ArgumentException("未知资料工具")
            };
            return new(){["content"]=new[]{new{type="text",text=JsonSerializer.Serialize(value,Program.Json)}},["structuredContent"]=value};
        }catch(ArgumentException e){return StudioPipe.Failure(e.Message);}
    }
}

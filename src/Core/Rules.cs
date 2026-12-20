using System.Xml.Linq;
using System.Text.RegularExpressions;
namespace SglStudio;

public static partial class Studio
{
    internal static readonly Dictionary<string,string> Events=new(){
        ["clicked"]="CLICKED",["pressed"]="PRESSED",["released"]="RELEASED",["longPressed"]="LONG_PRESSED",
        ["longClicked"]="LONG_CLICKED",["motion"]="MOTION",["moveLeft"]="MOVE_LEFT",["moveRight"]="MOVE_RIGHT",
        ["moveUp"]="MOVE_UP",["moveDown"]="MOVE_DOWN",["focused"]="FOCUSED",["unfocused"]="UNFOCUSED",
        ["keyUp"]="KEY_UP",["keyDown"]="KEY_DOWN",["keyLeft"]="KEY_LEFT",["keyRight"]="KEY_RIGHT",
        ["keyEsc"]="KEY_ESC",["keyCancel"]="KEY_CANCEL",["drawInit"]="DRAW_INIT",["drawMain"]="DRAW_MAIN",["destroyed"]="DESTROYED"
    };
    static readonly Dictionary<string,string> BaseFields=new(){
        ["Screen"]="id title bg alpha pixmap layout columns gap padding",
        ["Rect"]="bg radius alpha mainAlpha borderAlpha borderWidth borderColor pixmap",
        ["Button"]="text font color bg align radius alpha borderWidth borderColor pixmap",
        ["Label"]="text font color bg align radius alpha offsetX scrollSpeed bind mode format decimals expr",
        ["Line"]="color alpha thickness dashed dash gap x2 y2",
        ["Switch"]="value bind mode color bg radius alpha borderWidth borderColor knobColor knobMargin pixmap",
        ["Progress"]="value bind mode color bg radius min max fillGap fillRadius fillWidth fillAlpha trackAlpha borderWidth borderColor pixmap",
        ["Slider"]="value bind mode color bg radius min max borderWidth knobColor direction thickness",
        ["Arc"]="value bind mode color bg min max alpha startAngle sweep thickness arcMode",
        ["Chart"]="value bind mode color bg min max points history series seriesColors grid axisLabels lineWidth plotMode fill font gridColor gridAlpha gridDashed axisColor axisTicks xStep yStep pointShape pointSize fillAlpha borderColor openAnim feed",
        ["Image"]="src alpha images imageIndex"
    };
    internal static bool Container(XElement w)=>w.Name=="Rect"||ExtraWidgets.Containers.Contains(w.Name.LocalName);
    internal static bool Dynamic(XElement w,string key)=>((string?)w.Attribute(key))?.StartsWith('{')==true;
    internal static readonly HashSet<string> AlphaWidgets=["Label","Button","Switch","Image","Checkbox","Dropdown","Roller","Rect","Line","NumberKeyboard","Keyboard","Calendar","Box","ScrollView","TabView","ViewList","Table","Menu","MessageBox","Toast","Led","Scope","BarChart","Spinner","DigitalClock","Circle","Ring","Polygon","Curve","Icon","QRCode","Barcode","FileBrowser"];
    internal static readonly string[] DynamicKeys=["alpha","visible","color","bg","x","y","imageIndex","expr"];
    static void Allow(XElement e,string fields)
    {
        var names=fields.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        foreach(var attr in e.Attributes())if(!names.Contains(attr.Name.ToString()))throw Error(e,"未支持属性 "+attr.Name);
    }
    static void Choice(XElement e,string key,params string[] options)
    {
        if(e.Attribute(key) is XAttribute a&&!options.Contains(a.Value))throw Error(e,key+" 应为 "+string.Join("/",options));
    }
    static void Fields(XElement w,Dictionary<string,XElement> vars,Dictionary<string,XElement> images)
    {
        string kind=w.Name.LocalName;
        bool extra=ExtraWidgets.Fields.TryGetValue(kind,out string? fields);
        if(!extra&&!BaseFields.TryGetValue(kind,out fields))throw Error(w,"不支持的控件");
        if(kind!="Screen")fields+=" id x y width height visible clickable movable relativeTo anchor";
        if(kind is "Button" or "Rect"){
            fields+=" gradientColor shadowColor shadowSize";
            if(w.Attribute("shadowSize")!=null)Num(w,"shadowSize",0,0,8);
            if(w.Attribute("pixmap")!=null&&(w.Attribute("gradientColor")!=null||(int?)w.Attribute("shadowSize")>0))
                throw Error(w,"渐变和阴影不能与背景贴图同时使用");
        }
        if(kind is "Button" or "Switch" or "Checkbox" or "Stepper" or "Slider" or "Roller" or "Dropdown" or "ViewList"){
            fields+=" focusOrder";
            if(w.Attribute("focusOrder")!=null){
                Num(w,"focusOrder",0,1,16383);
                if(w.Attribute("bind")!=null&&(string?)w.Attribute("mode")!="TwoWay")throw Error(w,"按键调值需要双向绑定");
                if((string?)w.Attribute("clickable") is "false" or "0")throw Error(w,"不可点击控件不能设置按键顺序");
            }
        }
        if(kind is "Button" or "Switch" or "Slider" or "Gauge" or "Chart" or "Battery"){
            fields+=" variant"; Choice(w,"variant","classic","modern");
        }
        if(kind=="Screen"){
            fields+=" resident peakBytes";Choice(w,"resident","true","false","1","0");
            if(w.Attribute("peakBytes")!=null)Num(w,"peakBytes",0,0,int.MaxValue);
        }
        if(Container(w))fields+=" layout gap columns padding";
        if(extra&&(ExtraWidgets.Numeric.Contains(kind)||ExtraWidgets.Boolean.Contains(kind)))fields+=" bind mode";
        if(AlphaWidgets.Contains(kind))fields+=" alpha";
        fields += ThemeResolver.Validate(w,vars.Values);
        Allow(w,fields!);
        if(extra)ExtraWidgets.Validate(w);
        foreach(var a in w.Attributes()){
            var k=a.Name.LocalName;
            if(a.Value.StartsWith('{')&&DynamicKeys.Contains(k)){
                if(kind=="Screen" || (k=="alpha" && !AlphaWidgets.Contains(kind)) || (extra && k is "color" or "bg") || (k=="color" && kind=="Chart"))
                    throw Error(w,"此控件暂不支持动态 "+k);
                try{_ = new Formula(a.Value,vars.Values,k is "color" or "bg");}catch(Exception ex){throw Error(w,k+" "+ex.Message);}
                continue;
            }
            if(k is "alpha" or "borderAlpha" or "mainAlpha" or "trackAlpha" or "fillAlpha" or "fillGap" or "fillRadius" or "fillWidth" or "borderWidth" or "knobMargin")Num(w,k,0,0,255);
            if(k is "gradientColor" or "shadowColor" or "borderColor" or "knobColor" or "buttonColor" or "signColor" or "checkColor" or "selectedColor" && !Regex.IsMatch(a.Value,@"^#[0-9a-fA-F]{6}\z"))throw Error(w,"颜色格式应为 #RRGGBB");
            if(k is "visible" or "clickable" or "movable" or "dashed" or "grid" or "axisLabels" or "fill")Choice(w,k,"true","false","0","1");
            if(k=="pixmap"&&!images.ContainsKey(a.Value))throw Error(w,"找不到背景图 "+a.Value);
            if(k=="imageIndex")Num(w,k,0,0,65535);
            if(k=="expr")throw Error(w,"expr 需用 { } 包围");
            if(k is "x2" or "y2")Num(w,k,0,-32768,32767);
            if(k is "lineWidth" or "dash" ||k=="thickness"&&kind is "Line" or "Slider")Num(w,k,1,1,255);
            if(k=="offsetX")Num(w,k,0,-128,127);
            if(k=="scrollSpeed")Num(w,k,0,0,60000);
            if(k=="decimals")Num(w,k,0,0,6);
        }
        if(w.Attribute("relativeTo")!=null)Choice(w,"anchor","left","right","top","bottom","center");
        Choice(w,"align","left","center","right");
        Choice(w,"direction","horizontal","vertical");
        Choice(w,"arcMode","normal","smooth","ring","ringSmooth");
        Choice(w,"plotMode","line","points","both");
        if(kind=="Line"&&w.Attribute("gap")!=null)Num(w,"gap",2,1,255);
        if(kind=="Label"&&w.Attribute("expr")!=null){
            if(w.Attribute("bind")!=null)throw Error(w,"expr 和 bind 只能选择一个");
            string f=(string?)w.Attribute("format")??"%d";
            if(!Regex.IsMatch(f,@"\A(?:[^%]|%%)*%[du](?:[^%]|%%)*\z")||f.Length>128)throw Error(w,"format 需要一个 %d 或 %u");
        }
        if(kind=="Image"){
            if(w.Attribute("images") is XAttribute names){
                var ids=names.Value.Split(',');
                if(ids.Length>256||ids.Any(x=>!images.ContainsKey(x)))throw Error(w,"图片列表存在未知资源或超过 256 张");
                w.SetAttributeValue("src",ids[0]);
            }else if(w.Attribute("imageIndex")!=null)throw Error(w,"imageIndex 需要 images");
        }
        if(kind=="Chart"){
            if(w.Attribute("feed")!=null){
                var feed=Id(w,"feed");
                if((string?)w.Attribute("variant")!="modern"||w.Attribute("series")!=null)
                    throw Error(w,"feed 仅支持增强单曲线图表");
                if(w.Ancestors("Screens").Single().Descendants("Chart").Count(c=>(string?)c.Attribute("feed")==feed)>1)
                    throw Error(w,"重复的采样入口 "+feed);
            }
            foreach(var k in new[]{"gridColor","axisColor"})if(w.Attribute(k) is XAttribute c&&!Regex.IsMatch(c.Value,@"^#[a-fA-F0-9]{6}\z"))throw Error(w,"颜色格式应为 #RRGGBB");
            foreach(var k in new[]{"axisTicks","gridDashed","openAnim"})Choice(w,k,"0","1","true","false");
            foreach(var k in new[]{"xStep","yStep"})if(w.Attribute(k)!=null)Num(w,k,1,1,32767);
            if(w.Attribute("gridAlpha")!=null)Num(w,"gridAlpha",255,0,255);
            if(w.Attribute("pointSize")!=null)Num(w,"pointSize",2,1,16);
            Choice(w,"pointShape","circle","square");
            if(w.Attribute("series") is XAttribute series){
                var keys=series.Value.Split(',');
                if(keys.Length>7||keys.Any(x=>!vars.TryGetValue(x,out var v)||(string?)v.Attribute("type") is "string" or "array" or "bool"))
                    throw Error(w,"附加曲线最多 7 条，需绑定数值变量");
            }
            if(w.Attribute("seriesColors") is XAttribute colors&&colors.Value.Split(',').Any(x=>!Regex.IsMatch(x,@"^#[a-fA-F0-9]{6}\z")))throw Error(w,"曲线颜色用逗号分隔");
        }
    }
    internal static IEnumerable<XElement> Tasks(XElement root)=>root.Element("Timers")?.Elements().Concat(root.Element("Animations")?.Elements()??[])??root.Element("Animations")?.Elements()??[];
    static XElement Target(XElement a,XElement screen)
    {
        string id=Required(a,"target");
        return screen.Descendants().FirstOrDefault(x=>(string?)x.Attribute("id")==id&&!x.Ancestors("Event").Any())??throw Error(a,"找不到目标控件 "+id);
    }
    static void CheckTasks(XElement root,Dictionary<string,XElement> pages,Dictionary<string,XElement> vars)
    {
        var tasks=Index(Tasks(root));
        foreach(var t in tasks.Values){
            bool anim=t.Name=="Animation";
            Allow(t,anim?"id screen target property from to duration delay path autoplay repeat scope":"id screen interval repeat autoplay scope screens catchUp");
            var scope=(string?)t.Attribute("scope")??"";
            if(anim)Choice(t,"scope","page","once");else Choice(t,"scope","page","once","global","shared");
            if(scope=="once"){
                Choice(t,"repeat","false","0");
                t.SetAttributeValue("repeat","false");
            }
            if(scope=="shared"){
                var allowed=Required(t,"screens").Split(',').Select(id=>id.Trim()).ToArray();
                if(allowed.Any(id=>!pages.ContainsKey(id))||allowed.Distinct().Count()!=allowed.Length)
                    throw Error(t,"共享任务 screens 必须是以逗号分隔的不重复页面标识");
                t.SetAttributeValue("screens",string.Join(',',allowed));
            }else if(t.Attribute("screens")!=null)throw Error(t,"仅共享任务可设置 screens");
            if(scope is "global" or "shared" && t.Elements().Any(a=>a.Name.LocalName is "Show" or "Hide"))
                throw Error(t,"全局与共享任务不能引用页面控件，请改用变量绑定");
            if(t.Attribute("catchUp")!=null){
                if((string?)t.Attribute("repeat") is "false" or "0")throw Error(t,"仅周期任务可设置 catchUp");
                if(Num(t,"catchUp",1,1,8)>1 && t.Elements().Any(a=>a.Name.LocalName is "Navigate" or "Push" or "Home" or "Back" or "Start" or "Stop"))
                    throw Error(t,"补算任务不能切页或启停任务");
            }
            Choice(t,"repeat","0","1","true","false");Choice(t,"autoplay","0","1","true","false");
            string page=(string?)t.Attribute("screen")??Required(root.Element("Screens")!,"startup");
            if(!pages.TryGetValue(page,out var screen))throw Error(t,"任务页面不存在");
            t.SetAttributeValue("screen",page);
            if(anim){
                var target=Target(t,screen);
                var property=Required(t,"property");Choice(t,"property","x","y","width","height","alpha");
                if(property=="alpha"&&target.Name.LocalName!="Arc"&&!AlphaWidgets.Contains(target.Name.LocalName))throw Error(t,"此控件不支持透明度动画");
                Choice(t,"path","linear","easeIn","easeOut","easeInOut");
                foreach(string key in new[]{"from","to"}){
                    Required(t,key);
                    Num(t,key,0,property is "x" or "y"?-32768:property=="alpha"?0:1,property=="alpha"?255:property is "width" or "height"?4096:32767);
                }
                Num(t,"duration",500,1,86400000);Num(t,"delay",0,0,86400000);
            }else Num(t,"interval",1000,1,86400000);
            CheckActions(t,screen,root,pages,vars);
        }
    }
    static void CheckActions(XElement ev,XElement screen,XElement root,Dictionary<string,XElement> pages,Dictionary<string,XElement> vars)
    {
        if(ev.Name=="Event")Allow(ev,"type");
        bool lifecycle=ev.Name.LocalName is "OnEnter" or "OnLeave";
        if(lifecycle)Allow(ev,"");
        bool changed=(string?)ev.Attribute("type")=="valueChanged";
        if(changed&&vars.Keys.Any(k=>k is "eventValue" or "eventPrevious"))throw Error(ev,"valueChanged 保留 eventValue 和 eventPrevious 作为参数");
        void Expr(XElement a,string key){
            try{_=new Formula(Required(a,key),vars.Values,parameters:changed);}catch(Exception ex){throw Error(a,key+" "+ex.Message);}
        }
        foreach(var a in ev.Elements()){
            if(a.HasElements)throw Error(a,"动作不能嵌套");
            if(lifecycle&&a.Name.LocalName is "Navigate" or "Push" or "Back" or "Home")throw Error(a,"进出页动作不可再次跳转");
            switch(a.Name.LocalName){
                case "Start":case "Stop":
                    Allow(a,"target");if(!Tasks(root).Any(t=>(string?)t.Attribute("id")==Required(a,"target")))throw Error(a,"目标任务不存在");break;
                case "Show":case "Hide":Allow(a,"target");Target(a,screen);break;
                case "Back":case "Home":Allow(a,"");break;
                case "Push":case "Navigate":Allow(a,"target");if(!pages.ContainsKey(Required(a,"target")))throw Error(a,"目标页面不存在");break;
                case "Call":
                    Allow(a,"function");string fn=Id(a,"function");
                    if(fn=="main"||fn.StartsWith("ui_")||fn.StartsWith("sgl_"))throw Error(a,"业务回调不能使用 main、ui_ 或 sgl_");break;
                case "Set":case "Increment":case "Toggle":
                    Allow(a,a.Name=="Toggle"?"variable":a.Name=="Set"?"variable value index from":"variable value");
                    if(!vars.TryGetValue(Required(a,"variable"),out var v))throw Error(a,"变量不存在");
                    var type=(string?)v.Attribute("type");
                    if(a.Attribute("from")!=null){
                        if(type!="string"||a.Attribute("index")!=null||a.Attribute("value")!=null||!vars.TryGetValue(Required(a,"from"),out var src)||(string?)src.Attribute("type")!="string")
                            throw Error(a,"from 仅支持两个字符串变量之间的复制");
                        break;
                    }
                    if(type=="array"){
                        if(a.Name!="Set")throw Error(a,"数组请使用 Set index");
                        foreach(string k in new[]{"index","value"}){Required(a,k);if(Dynamic(a,k))Expr(a,k);else Num(a,k,0,k=="index"?0:int.MinValue,k=="index"?Required(v,"value").Split(',').Length-1:int.MaxValue);}
                        break;
                    }
                    if(a.Attribute("index")!=null)throw Error(a,"index 仅用于数组");
                    if(type=="string"){
                        if(a.Name!="Set"||a.Attribute("value")==null||System.Text.Encoding.UTF8.GetByteCount(a.Attribute("value")!.Value)>=(int)v.Attribute("capacity")!)throw Error(a,"字符串仅支持容量范围内的 Set");
                        break;
                    }
                    bool flag=type=="bool";
                    if(a.Name=="Toggle"){if(!flag)throw Error(a,"Toggle 需要 bool");break;}
                    if(flag&&a.Name=="Increment")throw Error(a,"布尔变量不能递增");
                    if(Dynamic(a,"value")){Expr(a,"value");break;}
                    if(!(flag&&Required(a,"value") is "true" or "false")){Required(a,"value");Num(a,"value",0,flag?0:int.MinValue,flag?1:int.MaxValue);}
                    break;
                default:throw Error(a,"未知动作");
            }
        }
    }
}

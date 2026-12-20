using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Globalization;
namespace SglStudio;

public sealed class Simulation
{
    readonly XDocument document;
    readonly Dictionary<string,XElement> variables;
    readonly Dictionary<string,List<long>> history=new();
    readonly Dictionary<string,int> capacities=new();
    readonly Dictionary<string,string> strings=new();
    readonly Dictionary<string,int[]> arrays=new();
    readonly Dictionary<string,long> timers=new();
    readonly Dictionary<string,XElement> tasks;
    readonly Dictionary<(XElement,string),long> overrides=new();
    readonly Dictionary<XAttribute,Formula> formulas=new();
    readonly List<string> pageStack=[];
    public IReadOnlyList<string> PageStack=>pageStack;
    XElement Screens=>document.Root!.Element("Screens")!;
    readonly List<string> cache=[];
    bool Pinned(string id)=>Flag(Screens.Elements("Screen").First(s=>A(s,"id")==id),"resident",Screens.Attribute("cachePages")==null);
    string current="";
    public string Screen {get=>current;set=>Navigate(value);}
    void Navigate(string next)
    {
        if(next==current)return;
        var page=Screens.Elements("Screen").FirstOrDefault(s=>A(s,"id")==next)??throw new ArgumentException("页面不存在 "+next);
        if(current!=""&&Screens.Elements("Screen").First(s=>A(s,"id")==current).Element("OnLeave") is XElement leave)Actions(leave,current);
        foreach(var (id,t) in tasks)
            if(A(t,"scope")=="once"&&A(t,"screen")==current)timers.Remove(id);
        cache.Remove(next);
        if(current!=""&&!Pinned(current)){
            cache.Add(current);
            if(cache.Count>N(Screens,"cachePages")){
                string old=cache[0];cache.RemoveAt(0);
                foreach(var k in overrides.Keys.Where(k=>k.Item1.Ancestors("Screen").Any(p=>A(p,"id")==old)).ToArray())overrides.Remove(k);
            }
        }
        current=next;
        if(page.Element("OnEnter") is XElement enter)Actions(enter,current);
    }
    public void Push(string target)
    {
        if(current==target)return;
        if(!Screens.Elements().Any(s=>A(s,"id")==target))throw new ArgumentException("页面不存在 "+target);
        if(pageStack.Count>=N(Screens,"history",4))pageStack.RemoveAt(0);
        pageStack.Add(current);Navigate(target);
    }
    public void Home(){pageStack.Clear();Navigate(A(Screens,"startup"));}
    public void Back(){
        if(pageStack.Count==0){Home();return;}
        string next=pageStack[^1];pageStack.RemoveAt(pageStack.Count-1);Navigate(next);
    }
    public Dictionary<string,long> Values {get;} = new();
    public Dictionary<string,object> AllValues=>variables.Keys.ToDictionary(k=>k,k=>strings.TryGetValue(k,out var s)?(object)s:arrays.TryGetValue(k,out var a)?a:Values[k]);
    public uint MissedPeriods {get;private set;}
    bool Eligible(XElement t,string page)=>A(t,"scope") switch{
        "page" or "once"=>page==Screen,
        "shared"=>A(t,"screens").Split(',').Contains(Screen),
        "global"=>true,
        _=>page==Screen||A(Screens,"schedule")!="active"&&(Pinned(page)||cache.Contains(page))
    };
    public bool Running=>timers.Count>0;
    public IReadOnlyList<long> History(string name)=>history.TryGetValue(name,out var list)?list:Array.Empty<long>();
    public event Action<string>? Called;
    static string A(XElement e,string key,string fallback="")=>(string?)e.Attribute(key)??fallback;
    static long N(XElement e,string key,long fallback=0)=>e.Attribute(key)==null?fallback:Number(A(e,key));
    static bool Flag(XElement e,string key,bool fallback)=>A(e,key,fallback?"true":"false") is "true" or "1";
    public Simulation(XDocument normalized)
    {
        document=normalized;

        variables=normalized.Descendants("Variable").ToDictionary(v=>A(v,"name"));
        foreach(var (key,v) in variables){
            switch(A(v,"type")){
                case "string":strings[key]=A(v,"value");break;
                case "array":arrays[key]=A(v,"value").Split(',').Select(int.Parse).ToArray();break;
                default:Values.Add(key,N(v,"value"));break;
            }
        }
        foreach(var pair in Values){
            var charts=normalized.Descendants().Where(c=>c.Name.LocalName is "Chart" or "Scope" && (A(c,"bind")==pair.Key||A(c,"series").Split(',').Contains(pair.Key)));
            capacities[pair.Key]=charts.Select(c=>(int?)c.Attribute("points")??60).DefaultIfEmpty(1).Max();
            var series=charts.Where(c=>A(c,"bind")==pair.Key).Attributes("history").FirstOrDefault()?.Value.Split(',').Select(long.Parse)??Enumerable.Empty<long>();
            history[pair.Key]=series.Append(pair.Value).TakeLast(capacities[pair.Key]).ToList();
        }
        tasks=Studio.Tasks(normalized.Root!).ToDictionary(t=>A(t,"id"));
        foreach(var (id,t) in tasks)if(Flag(t,"autoplay",true))timers.Add(id,0);
        foreach(var a in normalized.Root!.Element("Screens")!.Descendants().Attributes().Where(a=>Studio.DynamicKeys.Contains(a.Name.LocalName)&&a.Value.StartsWith('{')))
            formulas[a]=new Formula(a.Value,variables.Values,a.Name.LocalName is "bg" or "color");
        Home();
    }
    internal static long Number(string? s) => s switch {"true"=>1,"false" or null=>0,_=>long.Parse(s,CultureInfo.InvariantCulture)};
    public void SetRaw(string name,string value)
    {
        if(strings.ContainsKey(name)){
            if(System.Text.Encoding.UTF8.GetByteCount(value)>=(int)variables[name].Attribute("capacity")!)throw new ArgumentException("字符串超过容量");
            strings[name]=value;
        }else if(arrays.TryGetValue(name,out var a)){
            var list=value.Trim().Trim('[',']').Split(',').Select(int.Parse).ToArray();
            if(list.Length!=a.Length)throw new ArgumentException("数组长度不能改变");
            arrays[name]=list;
        }else Set(name,Number(value));
    }
    public void Set(string name,long value)
    {
        if(!Values.ContainsKey(name))throw new ArgumentException("未知数值变量 "+name);
        var v=variables[name];
        var next=Math.Clamp(value,(long)v.Attribute("min")!,(long)v.Attribute("max")!);
        if(Values[name]==next)return;
        Values[name]=next;
        var keys=new HashSet<string>{name};
        foreach(var chart in document.Descendants("Chart").Where(x=>x.Attribute("series")!=null)){
            var series=A(chart,"series").Split(',').Prepend(A(chart,"bind"));
            if(series.Contains(name))keys.UnionWith(series.Where(Values.ContainsKey));
        }
        foreach(var key in keys){
            var list=history[key];list.Add(Values[key]);
            if(list.Count>capacities[key])list.RemoveAt(0);
        }
    }
    XElement Find(string id,string? screen=null)=>document.Descendants("Screen").Single(s=>A(s,"id")== (screen??Screen))
        .Descendants().SingleOrDefault(e=>A(e,"id")==id)??throw new ArgumentException("当前页面无控件 "+id);
    public long Value(XElement widget)
    {
        if(widget.Attribute("expr") is XAttribute attr)return formulas[attr].Evaluate(Values,arrays);
        var value=widget.Attribute("bind") is XAttribute key ? Values[key.Value] : N(widget,"value");
        return widget.Name.LocalName is "Slider" or "Progress" or "Arc" or "Chart" ? Math.Clamp(value,N(widget,"min"),N(widget,"max",100)):value;
    }
    public string Text(XElement widget)
    {
        if(strings.TryGetValue(A(widget,"bind"),out var str))return str;
        if(widget.Attribute("bind")==null&&widget.Attribute("expr")==null)return A(widget,"text");
        var value=Value(widget);int decimals=(int)N(widget,"decimals");
        decimal scale=1;for(int i=0;i<decimals;i++)scale*=10;
        string text=(value/scale).ToString("F"+decimals,CultureInfo.InvariantCulture);
        return Regex.Replace(A(widget,"format","%d"),"%[du%]",m=>m.Value=="%%"?"%":text);
    }
    // Materialize non-numeric input only in a private copy used by native previews.
    public XDocument PreviewSource(XDocument raw)
    {
        var copy=new XDocument(raw);
        foreach(var v in copy.Root!.Element("Variables")?.Elements("Variable")??[]){
            var name=A(v,"name");
            if(strings.TryGetValue(name,out var text))v.SetAttributeValue("value",text);
            if(arrays.TryGetValue(name,out var list))v.SetAttributeValue("value",string.Join(",",list));
        }
        return copy;
    }
    public string Snapshot()
    {
        var clone=new XDocument(document);
        ResolveSnapshot(document.Descendants(),clone.Descendants());
        return clone.ToString();
    }

    public string ScreenSnapshot()
    {
        var page=Screens.Elements("Screen").First(p=>A(p,"id")==Screen);
        var clone=new XElement(page);
        ResolveSnapshot(page.DescendantsAndSelf(),clone.DescendantsAndSelf());
        return clone.ToString(SaveOptions.DisableFormatting);
    }

    void ResolveSnapshot(IEnumerable<XElement> input,IEnumerable<XElement> output)
    {
        foreach(var (w,outNode) in input.Zip(output)){
            foreach(var a in w.Attributes()){
                if(!formulas.TryGetValue(a,out var formula))continue;
                string k=a.Name.LocalName;
                if(k=="expr"){outNode.SetAttributeValue("text",Text(w));continue;}
                var value=formula.Evaluate(Values,arrays);
                if(k=="alpha")value=Math.Clamp(value,0,255);
                outNode.SetAttributeValue(k,k is "color" or "bg"?"#"+value.ToString("X6"):k=="visible"?(value!=0?"true":"false"):value.ToString());
            }
            if(w.Name=="Image"&&w.Attribute("images")!=null){
                var ids=A(w,"images").Split(',');var i=N(outNode,"imageIndex");
                outNode.SetAttributeValue("src",ids[i<0||i>=ids.Length?0:i]);
            }
            ThemeResolver.Snapshot(w,outNode,variables.Values,Values,arrays);
            if(overrides.Count>0)foreach(var key in new[]{"x","y","width","height","alpha","visible"})
                if(overrides.TryGetValue((w,key),out var v))outNode.SetAttributeValue(key,key=="visible"?(v!=0?"true":"false"):v.ToString());
        }
    }
    public void Input(string id,long value)
    {
        var w=Find(id);
        if(!ThemeResolver.Enabled(w,variables.Values,Values,arrays))return;
        if(w.Name.LocalName is "Switch" or "Checkbox")value=value==0?0:1;
        else if(w.Name.LocalName is "Slider" or "Stepper")value=Math.Clamp(value,N(w,"min"),N(w,"max",100));
        else if(w.Name.LocalName is "Dropdown" or "Roller" or "TabView" or "ViewList")value=Math.Clamp(value,0,ExtraWidgets.ListLength(w)-1);
        else if(!ExtraWidgets.Writable.Contains(w.Name.LocalName))throw new ArgumentException("控件不支持回写");
        if(w.Attribute("bind")==null)w.SetAttributeValue("value",value);
        else if(A(w,"mode")=="TwoWay"){
            var key=A(w,"bind");var before=Values[key];Set(key,value);var after=Values[key];
            if(before!=after){
                string source=Screen;
                foreach(var ev in w.Elements("Event").Where(e=>A(e,"type")=="valueChanged"))Actions(ev,source,before,after);
            }
        }
    }
    public void Click(string id)
    {
        var display=document.Root!.Element("Display")!;
        var press=(string?)display.Attribute("touchTrigger")=="press" &&
            Find(id).Elements("Event").Any(StudioHardware.IsRoutingEvent);
        Dispatch(id,press?"pressed":"clicked");
    }
    public void Dispatch(string id,string type)
    {
        if(!Studio.Events.ContainsKey(type))throw new ArgumentException("未知事件 "+type);
        var w=Find(id);
        if(!Flag(w,"clickable",true)||!ThemeResolver.Enabled(w,variables.Values,Values,arrays))return;
        string screen=Screen;
        if(type=="clicked"&&w.Name.LocalName is "Switch" or "Checkbox")Input(id,1-Value(w));
        foreach(var ev in w.Elements("Event").Where(e=>StudioHardware.EventType(document.Root!.Element("Display")!,e)==type))Actions(ev,screen);
    }
    void Actions(XElement source,string page,long before=0,long after=0)
    {
        foreach(var action in source.Elements()){
            var name=A(action,"variable");var target=A(action,"target");
            long Arg(string k){
                if(!Studio.Dynamic(action,k))return N(action,k);
                bool changed=A(source,"type")=="valueChanged";
                var values=changed?new Dictionary<string,long>(Values){["eventPrevious"]=before,["eventValue"]=after}:Values;
                return new Formula(A(action,k),variables.Values,parameters:changed).Evaluate(values,arrays);
            }
            switch(action.Name.LocalName){
                case "Increment":Set(name,Values[name]+Arg("value"));break;
                case "Set":
                    if(arrays.TryGetValue(name,out var data)){
                        long i=Arg("index");if(i>=0&&i<data.Length)data[i]=(int)Arg("value");
                    }else if(strings.ContainsKey(name)){
                        var text=action.Attribute("from")==null?A(action,"value"):strings[A(action,"from")];
                        if(System.Text.Encoding.UTF8.GetByteCount(text)<N(variables[name],"capacity"))strings[name]=text;
                    }else Set(name,Arg("value"));
                    break;
                case "Push":Push(target);break;
                case "Back":Back();break;
                case "Home":Home();break;
                case "Toggle":Set(name,1-Values[name]);break;
                case "Navigate":Screen=target;break;
                case "Call":Called?.Invoke(A(action,"function"));break;
                case "Start":timers[target]=0;break;
                case "Stop":timers.Remove(target);break;
                case "Show":case "Hide":overrides[(Find(target,page),"visible")]=action.Name=="Show"?1:0;break;
            }
        }
    }
    public void Tick(long ms)
    {
        if(ms<=0||ms>uint.MaxValue)throw new ArgumentOutOfRangeException(nameof(ms));
        foreach(var (id,t) in tasks){
            if(!timers.TryGetValue(id,out var time))continue;
            bool anim=t.Name=="Animation";string page=A(t,"screen");
            if(!Eligible(t,page))continue;
            long delay=N(t,"delay"),duration=N(t,anim?"duration":"interval"),elapsed=time+ms,period=duration+delay;
            if(anim&&elapsed>=delay){
                long p=Math.Min(10000,(elapsed-delay)*10000/duration);
                p=A(t,"path") switch{"easeIn"=>p*p/10000,"easeOut"=>10000-(10000-p)*(10000-p)/10000,"easeInOut"=>p*p*(30000-2*p)/100000000,_=>p};
                overrides[(Find(A(t,"target"),page),A(t,"property"))]=N(t,"from")+(N(t,"to")-N(t,"from"))*p/10000;
            }
            if(elapsed<period){timers[id]=elapsed;continue;}
            bool repeat=Flag(t,"repeat",!anim);
            long due=repeat?elapsed/period:1, runs=Math.Min(due,N(t,"catchUp",1));
            MissedPeriods=(uint)Math.Min(uint.MaxValue,MissedPeriods+due-runs);
            if(repeat)timers[id]=elapsed%period;else timers.Remove(id);
            do {Actions(t,page);} while(--runs>0&&timers.ContainsKey(id)&&Eligible(t,page));
        }
    }
}

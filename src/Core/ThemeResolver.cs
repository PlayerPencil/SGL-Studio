using System.Text.RegularExpressions;
using System.Xml.Linq;
namespace SglStudio;

public static partial class Studio
{
    internal static bool KnownThemeTarget(string kind)=>BaseFields.ContainsKey(kind)||ExtraWidgets.Fields.ContainsKey(kind);
}

/// <summary>Expand palette, kind defaults and named styles before normal widget validation.</summary>
internal sealed class ThemeResolver
{
    internal static readonly string[] States=["Checked","Focused","Editing","Pressed","Warning","Error","Disabled"];
    internal static readonly string[] Conditions=["enabled","checked","warning","error"];
    internal static readonly Dictionary<string,string[]> Channels=new(){
        ["Button"]=["bg","color","borderColor"],["Rect"]=["bg","borderColor"],
        ["Switch"]=["bg","color","borderColor","knobColor"],["Slider"]=["bg","color","knobColor"],
        ["Progress"]=["bg","color","borderColor"],["Label"]=["bg","color"],["Checkbox"]=["bg","color"]
    };
    static readonly string[] AllChannels=["bg","color","borderColor","knobColor"];
    readonly Dictionary<string,string> palette=new();
    readonly Dictionary<string,XElement> defaults=new(),styles=new();
    readonly Dictionary<XElement,Dictionary<string,string>> cache=new();
    static string Get(XElement e,string k)=>(string?)e.Attribute(k)??"";
    static InvalidDataException Error(XElement w,string message)=>new($"{w.Name} {Get(w,"id")} {message}");
    internal static string Field(string state,string channel)=>char.ToLowerInvariant(state[0])+state[1..]+char.ToUpperInvariant(channel[0])+channel[1..];
    static bool IsColor(string k)=>k is "bg" or "color" or "seriesColors" || k.EndsWith("Color",StringComparison.Ordinal)||k.EndsWith("Bg",StringComparison.Ordinal);
    static string Name(XElement e,string k){
        var name=Get(e,k);
        if(!Regex.IsMatch(name,@"\A[A-Za-z_][A-Za-z0-9_]*\z"))throw Error(e,"无效的 "+k);
        return name;
    }
    string Color(string token){
        var seen=new HashSet<string>();
        while(token.StartsWith('$')){
            var key=token[1..];
            if(!seen.Add(key))throw new InvalidDataException("主题颜色循环引用 "+key);
            if(!palette.TryGetValue(key,out token!))throw new InvalidDataException("未知主题颜色 "+key);
        }
        if(!Regex.IsMatch(token,@"\A#[a-fA-F0-9]{6}\z"))throw new InvalidDataException("主题颜色应为 #RRGGBB");
        return token;
    }
    string Expand(string key,string value){
        if(!IsColor(key)||!value.Contains('$'))return value;
        return Regex.Replace(value,@"\$[A-Za-z_][A-Za-z0-9_]*",m=>Color(m.Value));
    }
    internal ThemeResolver(XElement root){
        var theme=root.Element("Theme");
        if(theme!=null){
            if(theme.HasAttributes)throw Error(theme,"Theme 不接受额外属性");
            foreach(var child in theme.Elements()){
                if(child.Name=="Color"){
                    string key=Name(child,"name");
                    if(child.HasElements||child.Attributes().Any(a=>a.Name!="name"&&a.Name!="value")||!palette.TryAdd(key,Get(child,"value")))
                        throw Error(child,"重复或无效的颜色 "+key);
                }else if(child.Name=="Style"){
                    var target=Name(child,"target");
                    if(!Studio.KnownThemeTarget(target))throw Error(child,"未知主题目标 "+target);
                    if(!defaults.TryAdd(target,child))throw Error(child,"目标样式重复 "+target);
                }else throw Error(child,"Theme 仅支持 Color、Style");
            }
        }
        foreach(var key in palette.Keys)_=Color("$"+key);
        foreach(var style in root.Element("Styles")?.Elements("Style")??[]){
            string key=Name(style,"id");
            if(!styles.TryAdd(key,style))throw Error(style,"样式重复 "+key);
        }
        foreach(var style in defaults.Values.Concat(styles.Values))Resolve(style,[]);
    }
    void Flatten(XElement e){
        var seen=new HashSet<string>();
        foreach(var state in e.Elements("State").ToList()){
            var name=Get(state,"name");
            if(!States.Contains(name)||!seen.Add(name))throw Error(e,"重复或未知的状态 "+name);
            if(state.HasElements||state.Attributes().Count()<2)throw Error(e,"状态需要颜色属性 "+name);
            foreach(var a in state.Attributes().Where(a=>a.Name!="name")){
                var channel=a.Name.LocalName;
                if(!AllChannels.Contains(channel))throw Error(e,"未知状态属性 "+a.Name);
                var key=Field(name,channel);
                if(e.Attribute(key)!=null)throw Error(e,"重复状态属性 "+key);
                e.SetAttributeValue(key,Expand(key,a.Value));
            }
            state.Remove();
        }
    }
    Dictionary<string,string> Resolve(XElement style,HashSet<XElement> chain){
        if(cache.TryGetValue(style,out var ready))return ready;
        if(chain.Count>32||!chain.Add(style))throw Error(style,"样式循环引用或超过 32 层");
        var values=new Dictionary<string,string>();
        if(style.Attribute("basedOn") is XAttribute parent){
            if(!styles.TryGetValue(parent.Value,out var ancestor))throw Error(style,"找不到父样式 "+parent.Value);
            foreach(var pair in Resolve(ancestor,chain))values[pair.Key]=pair.Value;
        }
        Flatten(style);
        if(style.HasElements)throw Error(style,"样式仅允许 State 子节点");
        foreach(var a in style.Attributes()){
            var k=a.Name.LocalName;
            if(k is "id" or "basedOn" || k=="target"&&style.Parent?.Name=="Theme")continue;
            if(k=="style")throw Error(style,"继承样式请使用 basedOn");
            values[k]=Expand(k,a.Value);
        }
        chain.Remove(style);
        return cache[style]=values;
    }
    internal void Apply(XElement e){
        Flatten(e);
        void Merge(XElement style){
            foreach(var (name,value) in cache[style])
                if(e.Attribute(name)==null)e.SetAttributeValue(name,value);
        }
        if(e.Attribute("style") is XAttribute a){
            if(!styles.TryGetValue(a.Value,out var style))throw Error(e,"未知样式 "+a.Value);
            Merge(style);a.Remove();
        }
        if(defaults.TryGetValue(e.Name.LocalName,out var theme))Merge(theme);
        foreach(var attribute in e.Attributes().ToList())attribute.Value=Expand(attribute.Name.LocalName,attribute.Value);
    }
    internal static string Validate(XElement w,IEnumerable<XElement> vars){
        if(!Channels.TryGetValue(w.Name.LocalName,out var channels))return "";
        var allowed=new List<string>(Conditions);
        foreach(var key in Conditions){
            if(w.Attribute(key) is not XAttribute attr)continue;
            if(attr.Value.StartsWith('{'))_=new Formula(attr.Value,vars);
            else if(attr.Value is not ("true" or "false" or "0" or "1"))throw Error(w,key+" 应为布尔值或表达式");
        }
        foreach(string state in States)foreach(string channel in channels){
            var key=Field(state,channel);
            if(w.Attribute(key) is not XAttribute a)continue;
            if(!Regex.IsMatch(a.Value,@"\A#[a-fA-F0-9]{6}\z"))throw Error(w,key+" 应为 #RRGGBB 或主题颜色");
            allowed.Add(key);
        }
        return " "+string.Join(' ',allowed);
    }
    static bool Test(XElement w,string key,bool fallback,IEnumerable<XElement> vars,IReadOnlyDictionary<string,long> values,IReadOnlyDictionary<string,int[]> arrays){
        if(w.Attribute(key) is not XAttribute a)return fallback;
        return a.Value.StartsWith('{')?new Formula(a.Value,vars).Evaluate(values,arrays)!=0:a.Value is "true" or "1";
    }
    internal static bool Enabled(XElement w,IEnumerable<XElement> vars,IReadOnlyDictionary<string,long> values,IReadOnlyDictionary<string,int[]> arrays)
        =>Test(w,"enabled",true,vars,values,arrays);
    internal static void Snapshot(XElement w,XElement output,IEnumerable<XElement> vars,IReadOnlyDictionary<string,long> values,IReadOnlyDictionary<string,int[]> arrays){
        if(!Channels.TryGetValue(w.Name.LocalName,out var channels))return;
        bool Read(string key,bool fallback=false){
            bool value=Test(w,key,fallback,vars,values,arrays);
            if(w.Attribute(key)!=null)output.SetAttributeValue(key,value?"true":"false");
            return value;
        }
        bool selected=(w.Name.LocalName is "Checkbox" or "Switch")&&
            (values.TryGetValue(Get(w,"bind"),out var bound)?bound!=0:Get(w,"value") is "true" or "1");
        void ApplyState(string state){
            foreach(var channel in channels)if(w.Attribute(Field(state,channel)) is XAttribute color)output.SetAttributeValue(channel,color.Value);
        }
        if(Read("checked",selected))ApplyState("Checked");
        if(Read("warning"))ApplyState("Warning");
        if(Read("error"))ApplyState("Error");
        if(!Read("enabled",true))ApplyState("Disabled");
    }
}

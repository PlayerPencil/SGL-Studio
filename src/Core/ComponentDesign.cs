using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SglStudio;

public static partial class Studio
{
    // Component contracts exist only during expansion. No descriptor table is linked to the MCU.
    static void ResolveParameters(XElement definition,XElement instance,XElement view,Dictionary<string,XElement> variables)
    {
        var specs=Index(definition.Elements("Param"),"name");
        var values=new Dictionary<string,string>();
        string Read(string key)
        {
            if(values.TryGetValue(key,out var cached))return cached;
            specs.TryGetValue(key,out var spec);
            string? value=(string?)instance.Attribute(key)??(string?)spec?.Attribute("default")??(string?)definition.Attribute("default_"+key);
            if(string.IsNullOrEmpty(value))throw Error(instance,"组件参数缺失 "+key);
            bool valid=((string?)spec?.Attribute("type")??"string") switch{
                "string"=>true,
                "int"=>int.TryParse(value,System.Globalization.NumberStyles.AllowLeadingSign,System.Globalization.CultureInfo.InvariantCulture,out var n)
                    &&n>=Num(spec!,"min",int.MinValue,int.MinValue,int.MaxValue)&&n<=Num(spec!,"max",int.MaxValue,int.MinValue,int.MaxValue),
                "bool"=>value is "true" or "false" or "0" or "1",
                "color"=>Regex.IsMatch(value,@"\A(#[0-9a-fA-F]{6}|\$[a-zA-Z_]\w*)\z"),
                "binding"=>variables.ContainsKey(value),
                "enum"=>Required(spec!,"options").Split('|').Contains(value),
                "event"=>Regex.IsMatch(value,@"\A[A-Za-z]\w{0,62}\z"),
                _=>false
            };
            if(!valid)throw Error(instance,"组件参数类型、范围或选项错误 "+key+" = "+value);
            return values[key]=value;
        }
        foreach(var key in specs.Keys){
            if(key is "id" or "x" or "y" or "width" or "height")throw Error(definition,"组件参数与布局属性冲突 "+key);
            Read(key);
        }
        foreach(var attr in view.DescendantsAndSelf().Attributes().ToArray())
            attr.Value=Regex.Replace(attr.Value,@"\$\{(\w+)\}",m=>Read(m.Groups[1].Value));
    }
}

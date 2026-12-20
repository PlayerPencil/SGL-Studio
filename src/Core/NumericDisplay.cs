using System.Xml.Linq;

namespace SglStudio;

public static partial class Studio
{
    // Expand before normal field, ID and expression checks so simulation, font collection,
    // routing and the generated UI use the same clipping/rounding and dependency rules.
    static void ExpandNumericDisplay(XElement e,Dictionary<string,XElement> vars)
    {
        const string common="id x y width height visible relativeTo anchor";
        const string glyph="font color";
        string id=Id(e);
        if(e.HasElements)throw Error(e,"NumericDisplay 不包含子节点");
        XElement Scalar(string key)
        {
            if(!vars.TryGetValue(key,out var v)||(string?)v.Attribute("type") is "array" or "string")
                throw Error(e,"NumericDisplay 需要数值变量 "+key);
            return v;
        }
        if(e.Attribute("digits")==null&&e.Attribute("roll")==null){
            Allow(e,common+" "+glyph+" bind decimals unit align");
            Scalar(Required(e,"bind"));
            string unit=((string?)e.Attribute("unit")??"").Replace("%","%%");
            e.SetAttributeValue("unit",null);
            e.SetAttributeValue("format","%d"+unit);
            e.Name="Label";
            return;
        }

        Allow(e,common+" "+glyph+" bind digits roll images gap");
        var wheels=((string?)e.Attribute("roll"))?.Split(',',StringSplitOptions.TrimEntries);
        var pictures=((string?)e.Attribute("images"))?.Split(',',StringSplitOptions.TrimEntries);
        int count=(int)Num(e,"digits",wheels?.Length??2,1,9);
        int gap=(int)Num(e,"gap",0,0,255);
        int width=(int)Num(e,"width",100,1,4096);
        int height=(int)Num(e,"height",40,1,4096);
        int available=width-gap*(count-1);
        if(available<count)throw Error(e,"数字区域太窄，请增大宽度或减小间距");
        if(pictures!=null&&(pictures.Length!=10||e.Attribute("font")!=null||e.Attribute("color")!=null))
            throw Error(e,"图片数字需要按 0 到 9 排列的 10 个资源，不能同时设置 font 或 color");
        string? bind=(string?)e.Attribute("bind");
        if(wheels!=null){
            if(bind!=null||wheels.Length!=count)throw Error(e,"roll 需为每一位提供一个变量且不与 bind 同用");
            foreach(var key in wheels)_=Scalar(key);
        }else _=Scalar(Required(e,"bind"));

        var style=e.Attributes().Where(a=>a.Name.LocalName is "font" or "color").Select(a=>new XAttribute(a)).ToArray();
        e.Attributes().Where(a=>!common.Split(' ').Contains(a.Name.LocalName)).Remove();
        e.Name="Rect";
        e.SetAttributeValue("mainAlpha",0);
        // Each fixed-width digit has its own value cache. Roll positions are millidigits.
        int divisor=1;
        for(int i=1;i<count;i++)divisor*=10;
        for(int i=0;i<count;i++,divisor/=10){
            int x=i*available/count+i*gap;
            int cell=(i+1)*available/count+i*gap-x;
            string prefix=id+"_d"+i;
            string source=wheels==null?$"({bind}<0?0:{bind})/{divisor}":$"(({wheels[i]}%10000+10000)%10000)";
            // Preserve the direct variable path for bounded encoder/animation positions.
            if(wheels!=null&&vars[wheels[i]] is var input&&
               (long?)input.Attribute("min") is >=0&&(long?)input.Attribute("max") is <=9999)
                source=wheels[i];
            XElement parent=e;
            if(wheels!=null){
                parent=new XElement("Rect",new XAttribute("id",prefix),new XAttribute("x",x),
                    new XAttribute("width",cell),new XAttribute("height",height),new XAttribute("mainAlpha",0));
                e.Add(parent);
            }
            for(int part=0;part<(wheels==null?1:2);part++){
                string y=wheels==null?"0":$"{{{part*height}-({source}%1000*{height}+500)/1000}}";
                string digit=wheels==null?$"{{({source})%10}}":$"{{({source}/1000+{part})%10}}";
                var child=new XElement(pictures==null?"Label":"Image",new XAttribute("id",prefix+"_"+part),
                    new XAttribute("x",wheels==null?x:0),new XAttribute("y",y),
                    new XAttribute("width",cell),new XAttribute("height",height));
                if(pictures==null){
                    child.Add(style,new XAttribute("align","center"),new XAttribute("expr",digit));
                }else{
                    child.Add(new XAttribute("images",string.Join(",",pictures)),new XAttribute("imageIndex",digit));
                }
                parent.Add(child);
            }
        }
    }
}

using System.Xml.Linq;
using System.Text.Json;
namespace SglStudio;

/// <summary>Configuration of the customer's target, separate from the Windows preview profile.</summary>
public static class StudioHardware
{
    // Only a single pure routing event is eligible. Leave mixed business actions intact.
    internal static bool IsRoutingEvent(XElement ev) =>
        (string?)ev.Attribute("type") is "pressed" or "clicked" && ev.Parent?.Name=="Button" &&
        ev.Parent.Elements("Event").Count()==1 && ev.Elements().Count()==1 &&
        ev.Elements().First().Name.LocalName is "Navigate" or "Push" or "Home" or "Back";

    internal static string EventType(XElement display,XElement ev)
    {
        var type=(string)ev.Attribute("type")!;
        if(!IsRoutingEvent(ev))return type;
        return (string?)display.Attribute("touchTrigger") switch {
            "press"=>"pressed","click"=>"clicked",_=>type
        };
    }

    public static void Validate(XDocument doc)
    {
        var d=doc.Root!.Element("Display")!;
        static string Check(XElement item,string key,string fallback,params string[] choices){
            string v=(string?)item.Attribute(key)??fallback;
            if(!choices.Contains(v))throw new InvalidDataException($"{item.Name} {key} 仅支持 {string.Join("、",choices)}");
            return v;
        }
        void Range(string key,int min,int max){
            if(d.Attribute(key) is XAttribute a&&(!int.TryParse(a.Value,out int n)||n<min||n>max))
                throw new InvalidDataException($"Display {key} 范围为 {min} 至 {max}");
        }
        string depth=Check(d,"colorDepth","16","8","16","24","32");
        if(depth!="16" && doc.Descendants().Any(w=>w.Name.LocalName is "GifDec" or "UnzipImage"))
            throw new InvalidDataException("GifDec 和 UnzipImage 需要 16 位显示");
        if(depth is "8" or "32" && doc.Descendants("Avi").Any())
            throw new InvalidDataException("Avi 需要 16 或 24 位显示");
        Check(d,"rotation","0","0","90","180","270");
        if(Check(d,"swap","false","true","false","0","1") is "1" or "true" && depth!="16")
            throw new InvalidDataException("字节交换仅适用于 16 位显示");
        Range("touchTolerance",2,64);
        Range("touchReleaseMs",0,200);
        Check(d,"touchTrigger","event","event","press","click");
        Range("flashKiB",1,1048576);Range("ramKiB",1,1048576);
        Range("heap",1024,536870912);Range("bufferLines",1,(int?)d.Attribute("height")??4096);
        Range("buffers",1,2);Range("cache",16,65535);
        Check(d,"filesystem","none","none","ramfs","fatfs","littlefs","kvfs");
        foreach(var font in doc.Root.Element("Fonts")?.Elements("Font")??[])
            Check(font,"storage","internal","internal","external");
        foreach(var img in doc.Root.Element("Images")?.Elements("Image")??[]){
            var format=Check(img,"format","auto","auto","RGB332","RGB565","RGB888","ARGB2222","ARGB4444","ARGB8888","ARGB8565");
            var compression=Check(img,"compression","none","none","auto","rle","qoi");
            Check(img,"storage","internal","internal","external");
            if(compression=="qoi"&&format is not ("auto" or "RGB565"))
                throw new InvalidDataException("QOI 仅适用于 RGB565");
            if(compression=="rle"&&format=="ARGB8565")throw new InvalidDataException("ARGB8565 不支持 RLE");
        }
    }

    internal static void Write(XDocument doc,string dir)
    {
        Validate(doc);
        var d=doc.Root!.Element("Display")!;
        var profile=new{
            colorDepth=(int?)d.Attribute("colorDepth")??16,rotation=(int?)d.Attribute("rotation")??0,
            swap=(string?)d.Attribute("swap") is "true" or "1",heap=(int?)d.Attribute("heap")??16384,
            bufferLines=(int?)d.Attribute("bufferLines")??Math.Min(10,(int)d.Attribute("height")!),
            buffers=(int?)d.Attribute("buffers")??1,cache=(int?)d.Attribute("cache")??1024,
            touchTolerance=(int?)d.Attribute("touchTolerance")??2,
            touchReleaseMs=(int?)d.Attribute("touchReleaseMs")??0,
            touchTrigger=(string?)d.Attribute("touchTrigger")??"event",
            filesystem=(string?)d.Attribute("filesystem")??"none"
        };
        File.WriteAllText(Path.Combine(dir,"hardware.json"),JsonSerializer.Serialize(profile,new JsonSerializerOptions{WriteIndented=true}));
    }
}

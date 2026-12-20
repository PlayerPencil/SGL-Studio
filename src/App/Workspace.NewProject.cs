using System.Text.Json;
using System.Xml.Linq;

namespace SglStudio.Desktop;

internal sealed partial class Workspace
{
    // Create a new directory and never overwrite a project, even on a double click.
    void CreateProject(JsonElement request)
    {
        string title=request.GetProperty("name").GetString()?.Trim()??"";
        string parent=request.GetProperty("folder").GetString()?.Trim()??"";
        if(!Path.IsPathFullyQualified(parent))throw new InvalidDataException("请指定完整的工程父目录。");
        if(title.Length is <1 or >100 || title.EndsWith('.') || title.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
            System.Text.RegularExpressions.Regex.IsMatch(title,@"^(CON|AUX|PRN|NUL|COM\d|LPT\d)(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            throw new InvalidDataException("请填写有效的工程名，不能包含目录分隔符或 Windows 保留名称。");
        var dir=Path.Combine(Path.GetFullPath(parent),title);
        if(Directory.Exists(dir)||File.Exists(dir))throw new IOException("同名目录已经存在，请修改工程名或保存位置。");
        var display=new XElement("Display");
        foreach(var pair in request.GetProperty("display").EnumerateObject())
            display.SetAttributeValue(pair.Name,pair.Value.ToString());
        var template=request.GetProperty("template").GetString();
        var doc=XDocument.Parse(Empty);
        doc.Root!.SetAttributeValue("name",title);
        doc.Root.Element("Display")!.ReplaceWith(display);
        var screen=doc.Descendants("Screen").Single();
        if(template=="counter"){
            int w=(int)display.Attribute("width")!,h=(int)display.Attribute("height")!;
            if(w<96||h<64)throw new InvalidDataException("计数器模板至少需要 96 × 64。");
            foreach(var widget in screen.Elements()){
                var height=Math.Min(48,h/3);
                widget.SetAttributeValue("width",Math.Min(160,w-16));
                widget.SetAttributeValue("height",height);
                widget.SetAttributeValue("x",(w-Math.Min(160,w-16))/2);
                widget.SetAttributeValue("y",h/2+(widget.Name=="Button"?2:-height-2));
            }
        }else{
            doc.Root.Element("Variables")!.Remove();
            screen.RemoveNodes();
            if(template=="light")screen.SetAttributeValue("bg","#F4F7FC");
            else if(template!="dark")throw new InvalidDataException("未知工程模板。");
        }
        Studio.Expand(new XDocument(doc),dir);
        var path=Path.Combine(dir,"project.xml");
        Directory.CreateDirectory(dir);
        using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write))doc.Save(stream);
        Load(path);
    }
}

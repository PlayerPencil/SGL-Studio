using System.Xml.Linq;
using System.Globalization;
using System.Text;
namespace SglStudio;

internal static class ExtraWidgets
{
    internal static readonly Dictionary<string, string> Fields = new()
    {
        ["Checkbox"] = "text font color bg value radius checkColor alpha",
        ["Dropdown"] = "items font color bg radius rows value selectedColor borderColor borderWidth alpha",
        ["Roller"] = "items font color bg radius rows value selectedColor borderColor borderWidth alpha",
        ["Stepper"] = "font color bg radius value min max step decimals buttonColor signColor borderColor borderWidth",
        ["NumberKeyboard"] = "font color bg radius target buttonColor buttonRadius buttonBorderColor buttonBorderWidth borderColor borderWidth onKey buttonMargin",
        ["Keyboard"] = "font color bg radius target buttonColor buttonRadius buttonBorderColor buttonBorderWidth borderColor borderWidth onKey",
        ["TextEdit"] = "text font color bg radius",
        ["Calendar"] = "font color bg year month day",
        ["Box"] = "bg radius",
        ["ScrollView"] = "bg radius contentHeight",
        ["TabView"] = "items font color bg value",
        ["ViewList"] = "items itemCount rowHeight selectedColor value font color bg radius",
        ["TextList"] = "items font color bg radius",
        ["Table"] = "items font color bg columns rowHeight header zebra cellPadding headerColor lineColor lineWidth selectedColor selectedTextColor selectedRow borderColor borderWidth columnWidths columnAlign",
        ["Menu"] = "items font color bg title",
        ["Window"] = "title font color bg radius",
        ["WinSlate"] = "title font color bg",
        ["Launcher"] = "items color bg",
        ["CoverFlow"] = "items radius",
        ["StatusBar"] = "text font color bg",
        ["MessageBox"] = "title text font color bg radius",
        ["Toast"] = "text font color bg duration",
        ["Spinner"] = "color thickness period",
        ["Gauge"] = "font bg color value min max pointerColor scaleColor hubColor textColor arcWidth pointerWidth scaleWidth scaleLength hubRadius startAngle sweep scaleAngle scaleStep textInterval warningValue",
        ["Bar"] = "bg color radius value min max",
        ["Led"] = "bg color value",
        ["Battery"] = "bg color value min max font charging borderColor lowColor mediumColor highColor chargingColor textColor vertical cells",
        ["Charge"] = "bg color value min max font",
        ["Scope"] = "bg color value min max history",
        ["Spectrum"] = "color values",
        ["BarChart"] = "values bg color",
        ["PieChart"] = "values color",
        ["AnalogClock"] = "font color bg hour minute second",
        ["DigitalClock"] = "font color bg hour minute second radius",
        ["Circle"] = "color",
        ["Ring"] = "color thickness",
        ["Polygon"] = "color vertices",
        ["Curve"] = "color thickness",
        ["Canvas"] = "bg color painter",
        ["RectExt"] = "bg radiusTL radiusTR radiusBL radiusBR",
        ["Ball"] = "color bg",
        ["LabelExt"] = "text font color bg rotation",
        ["SlimLabel"] = "text font color",
        ["ArcLabel"] = "text font color angle",
        ["Span"] = "text font color bg",
        ["TextLine"] = "text font color bg",
        ["TextBox"] = "text font color bg radius",
        ["Icon"] = "color glyph",
        ["ImageExt"] = "src rotation scale",
        ["UnzipImage"] = "src",
        ["Sprite"] = "src",
        ["Gif"] = "src interval onStart onReady onComplete repeatCount finishDelay",
        ["GifDec"] = "path interval onStart onReady onComplete repeatCount bg",
        ["Avi"] = "path loop onLoad fps",
        ["QRCode"] = "text color bg",
        ["Barcode"] = "text color bg font",
        ["FileBrowser"] = "device font color bg selectedColor borderColor borderWidth pathColor radius onSelect iconWidth",
        ["Explorer"] = "device font color bg selectedColor borderColor borderWidth pathColor radius onSelect iconWidth",
        ["FileDialog"] = "device font color bg directory iconWidth onConfirm",
    };
    internal static readonly string[] Boolean = ["Checkbox", "Led"];
    internal static readonly string[] Numeric = ["Stepper", "Gauge", "Bar", "Battery", "Charge", "Scope", "ViewList", "TabView", "Dropdown", "Roller", "NumberKeyboard"];
    internal static readonly string[] Writable = ["Checkbox", "Stepper", "ViewList", "TabView", "Dropdown", "Roller", "NumberKeyboard"];
    internal static readonly string[] Containers = ["Box", "ScrollView", "Window", "WinSlate"];

    internal static string[] Items(XElement w) => ((string?)w.Attribute("items") ?? "Alpha|Beta|Gamma").Split('|');
    internal static int ListLength(XElement w) => (int?)w.Attribute("itemCount") ?? Items(w).Length;
    static string? HookType(string key) => key switch
    {
        "onStart" or "onReady" or "onComplete" or "function" => "void",
        "onSelect" or "onConfirm" => "path",
        "onLoad" => "status",
        "onKey" => "code",
        _ => null
    };

    internal static void Validate(XElement w)
    {
        var kind = w.Name.LocalName;
        InvalidDataException Error(string msg) => new($"<{kind} {(string?)w.Attribute("id")}> {msg}");
        int Range(string key, int d, int min, int max)
        {
            if (w.Attribute(key) == null) return d;
            if (!int.TryParse((string?)w.Attribute(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n < min || n > max)
                throw Error($"{key} 范围为 {min} 至 {max}");
            w.SetAttributeValue(key, n); return n;
        }
        foreach (var key in new[] { "charging", "loop", "directory", "vertical", "zebra", "header" })
            if (w.Attribute(key) != null && (string?)w.Attribute(key) is not ("true" or "false" or "0" or "1")) throw Error($"{key} 必须为布尔值");
        int maxItems=kind=="ViewList"?65535:100;
        if(kind=="ViewList"){
            if(w.Attribute("itemCount")!=null&&w.Attribute("items")!=null)throw Error("编号列表 itemCount 与自定义 items 请二选一");
            Range("itemCount",0,1,maxItems);
            Range("value",0,0,ListLength(w)-1);
        }
        if (w.Attribute("items") != null && (Items(w).Length > maxItems || Items(w).Any(i => string.IsNullOrEmpty(i) || Encoding.UTF8.GetByteCount(i) > 128 || i.Contains('\n')))) throw Error($"列表用 | 分隔，最多 {maxItems} 项，每项 1 到 128 字节");
        if (kind == "Icon" && w.Attribute("glyph") is XAttribute glyph && glyph.Value is not ("diamond" or "check" or "play" or "pause" or "back" or "home"))
            throw Error("glyph 必须为 diamond、check、play、pause、back 或 home");
        if (kind == "TabView" && Items(w).Length > 8) throw Error("TabView 最多支持 8 个选项卡");
        if (kind == "ViewList" && Items(w).Any(i => Encoding.UTF8.GetByteCount(i) > 63)) throw Error("ViewList 每项 UTF-8 文本不能超过 63 字节");
        if (kind == "Barcode" && w.Attribute("text") is XAttribute payload &&
            (payload.Value.Length > 48 || payload.Value.Any(c => c is < ' ' or > '~')))
            throw Error("Barcode 仅支持最多 48 个可打印 ASCII 字符");
        if (w.Attribute("values") is XAttribute values)
        {
            var parts = values.Value.Split(',');
            if (parts.Length > 32 || parts.Any(v => !int.TryParse(v, out int n) || n < 0 || n > 32767)) throw Error("values 需要 1 到 32 个 0~32767 的整数");
        }
        if (w.Attribute("history") is XAttribute history && (history.Value.Split(',').Length > 1024 || history.Value.Split(',').Any(v => !short.TryParse(v, out _)))) throw Error("history 需要不超过 1024 个有符号 16 位整数");
        if (w.Attribute("vertices") is XAttribute vertices)
        {
            var points = vertices.Value.Split(';');
            if (points.Length is < 3 or > 16 || points.Any(p => p.Split(',').Length != 2 || p.Split(',').Any(n => !short.TryParse(n, out _)))) throw Error("vertices 需要 3 到 16 个 x,y 坐标，以分号分隔");
        }
        if(kind=="Canvas" && w.Attribute("painter")!=null) Studio.CallbackId(w,"painter");
        int min = Range("min", 0, -32768, 32766);
        int max = Range("max", 100, min + 1, 32767);
        if (max <= min || kind == "Gauge" && max - min > 32767) throw Error("数值范围无效或超出仪表的有符号 16 位范围");
        foreach (var attr in w.Attributes())
        {
            string key = attr.Name.LocalName;
            if (key.EndsWith("Color", StringComparison.Ordinal) &&
                !System.Text.RegularExpressions.Regex.IsMatch(attr.Value, @"^#[0-9A-Fa-f]{6}\z")) throw Error(key + " 需要 #RRGGBB");
            if (!key.StartsWith("on", StringComparison.Ordinal) || HookType(key) == null) continue;
            var fn = Studio.CallbackId(w, key);
            if (fn == "main" || fn.StartsWith("ui_") || fn.StartsWith("sgl_") || fn.StartsWith("obj_") || fn.StartsWith("screen_"))
                throw Error("业务回调不能使用 main、ui_、sgl_、obj_ 或 screen_");
            if (w.Document?.Descendants().Attributes().Any(a => a.Value == fn && HookType(a.Name.LocalName) is string type && type != HookType(key)) == true)
                throw Error($"回调 {fn} 被用于不兼容的参数列表，请为 {key} 更换函数名");
        }
        Range("buttonRadius", 0, 0, 255); Range("buttonBorderWidth", 0, 0, 32); Range("buttonMargin", 0, 0, 32);
        if (kind == "NumberKeyboard")
        {
            int margin = (int?)w.Attribute("buttonMargin") ?? 5;
            if ((int?)w.Attribute("width") < 5 * margin + 4 || (int?)w.Attribute("height") < 6 * margin + 5)
                throw Error("数字键盘尺寸不足，需能容纳 4 列 5 行按键及 buttonMargin 间隔");
        }
        Range("iconWidth", 0, 1, 1024); Range("fps", 0, 1, 255);
        Range("repeatCount", 0, 0, 65535); Range("finishDelay", 0, 0, 65535);
        Range("cells", 10, 1, 32); Range("cellPadding", 0, 0, 255); Range("lineWidth", 0, 0, 32);
        if (kind == "Gauge")
        {
            foreach (string key in new[] { "arcWidth", "pointerWidth", "scaleWidth", "scaleLength", "hubRadius" }) Range(key, 1, 1, 255);
            Range("startAngle", 210, 0, 359); int sweep = Range("sweep", 300, 1, 360);
            Range("scaleAngle", Math.Max(1, (sweep + 10) / 20), 1, Math.Min(180, sweep)); Range("scaleStep", 1, 1, 32767); Range("textInterval", 3, 1, 255);
            Range("warningValue", max, min, max);
        }
        if (kind == "Table")
        {
            int cols = Range("columns", 2, 1, 8);
            var selected = Range("selectedRow", -1, -1, (Items(w).Length + cols - 1) / cols - 1);
            if (selected == 0 && (string?)w.Attribute("header") is "1" or "true") throw Error("第 0 行已作为表头，不能设为选中行");
            if (w.Attribute("columnWidths") is XAttribute widths)
            {
                var widthsList = widths.Value.Split(',', StringSplitOptions.TrimEntries);
                if (widthsList.Length != cols || widthsList.Any(v => !int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < 1 || n > 4096))
                    throw Error("columnWidths 需要为每列提供 1~4096 的宽度，逗号分隔");
                widths.Value = string.Join(",", widthsList.Select(v => int.Parse(v, CultureInfo.InvariantCulture)));
            }
            if (w.Attribute("columnAlign") is XAttribute align)
            {
                var alignment = align.Value.Split(',', StringSplitOptions.TrimEntries);
                if (alignment.Length != cols || alignment.Any(v => v is not ("left" or "center" or "right"))) throw Error("columnAlign 需要为每列提供 left、center 或 right，逗号分隔");
                align.Value = string.Join(",", alignment);
            }
        }
        Range("step", 1, 1, 32767); Range("decimals", 0, 0, 4);
        Range("rows", 3, 1, 16); Range("columns", 2, 1, 8); Range("rowHeight", 32, 4, 255);
        Range("hour", 12, 0, 23); Range("minute", 0, 0, 59); Range("second", 0, 0, 59);
        var year = Range("year", 2026, 1900, 2099); var month = Range("month", 1, 1, 12); Range("day", 1, 1, DateTime.DaysInMonth(year, month));
        foreach (var key in new[] { "radiusTL", "radiusTR", "radiusBL", "radiusBR", "radius" }) Range(key, 0, 0, 255);
        Range("period", 1000, 1, 65535); Range("duration", 2000, 1, 65535); Range("interval", 100, 1, 65535); Range("contentHeight", 512, 1, 32767);
        Range("angle", 0, 0, 360); Range("rotation", 0, 0, 360); Range("scale", 100, 1, 800); Range("thickness", 3, 1, 255);
        if (w.Attribute("value") != null)
        {
            if (Boolean.Contains(kind) && (string?)w.Attribute("value") is "true" or "false") { }
            else Range("value", 0, Boolean.Contains(kind) ? 0 : int.MinValue, Boolean.Contains(kind) ? 1 : int.MaxValue);
        }
        if (w.Attribute("target") is XAttribute target && !w.Ancestors("Screen").First().Descendants("TextEdit").Any(t => (string?)t.Attribute("id") == target.Value)) throw Error("target 必须引用同页 TextEdit");
        if (w.Attribute("src") is XAttribute src && w.Document?.Root?.Element("Images")?.Elements("Image").Any(i => (string?)i.Attribute("id") == src.Value) != true) throw Error("未定义图片 " + src.Value);
        int depth = (int?)w.Document?.Root?.Element("Display")?.Attribute("colorDepth") ?? 16;
        if (kind == "Avi" && depth is not (16 or 24)) throw Error("AVI 只支持 16 或 24 位色深");
        if (kind == "GifDec" && depth != 16) throw Error("GifDec 只支持 16 位色深");
    }
}

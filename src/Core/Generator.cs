using System.IO;
using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace SglStudio;

/// <summary>Emits C99 from the expanded, validated project. All runtime state belongs to the UI thread.</summary>
public static partial class Generator
{
    public static void Generate(XDocument doc, string outputDir)
    {
        var emitter = new Emitter(doc.Root ?? throw new InvalidDataException("缺少 Project 节点"));
        emitter.Emit();
        emitter.Save(outputDir);
    }

    private static string A(XElement w, string k, string fallback = "") => (string?)w.Attribute(k) ?? fallback;
    private static long Number(XElement w, string k, long fallback = 0) => Studio.Dynamic(w,k)?fallback:A(w, k) switch
    {
        "" => fallback,
        "true" => 1,
        "false" => 0,
        var s => long.Parse(s, CultureInfo.InvariantCulture)
    };
    private static string Id(XElement w) => A(w, "id");
    private static string Kind(XElement w) => w.Name.LocalName;
    private static string Literal(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"")
        .Replace("?", "\\?").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"";
    private static string Rgb(XElement w, string key, string fallback)
    {
        var b = Convert.FromHexString((Studio.Dynamic(w,key)?fallback:A(w, key, fallback))[1..]);
        return $"sgl_rgb({b[0]}, {b[1]}, {b[2]})";
    }

    private static string Header(string name, string title) => $"""
        /**
          * @file      {name}
          * @brief     {title}
          * @note      由 SGL Studio 自动生成
          * @author    SGL Studio
          * @date      {DateTime.Today:yyyy-MM-dd}
          * @version   V1.0 - 初版创建
          */

        """;

    private static string Doc(string brief, string details, string result = "无", params string[] args) =>
        $"\n/**\n  * @brief {brief}\n  * @details {details}\n" +
        string.Concat(args.Select(a => $"  * @param {a}\n")) +
        $"  * @return {result}\n  * @note 访问界面状态时仅限 GUI 线程调用，不可在中断中调用。\n  */";

    private sealed partial class Emitter(XElement root)
    {
        readonly StringBuilder h = new(Header("ui.h", "界面初始化、页面导航与变量读写接口"));
        readonly StringBuilder c = new(Header("ui.c", "自动生成的 SGL 界面和绑定逻辑，重新导出时替换"));
        readonly StringBuilder hooks = new(Header("ui_events.c", "业务回调初始模板，可由用户修改"));
        readonly XElement display = root.Element("Display")!;
        readonly XElement screens = root.Element("Screens")!;
        readonly XElement[] vars = root.Element("Variables")?.Elements("Variable").ToArray() ?? [];
        readonly Dictionary<XElement, string> names = new();
        readonly List<XElement> widgets = [];
        readonly HashSet<string> functions = new(StringComparer.Ordinal);
        void C(string s) => c.AppendLine(s);
        void H(string s) => h.AppendLine(s);
        void Init(string s) => C("    " + (building?s.Replace("return;","return false;"):s));
        void Begin(string doc, string signature, bool export = true)
        {
            if (export) H($"{doc}\n{signature};");
            C($"{doc}\n{signature}\n{{");
        }
        void End() => C("}");
        static string Var(XElement v) => A(v, "name");
        static string Bind(XElement w) => A(w, "bind");
        static bool TwoWay(XElement w) => A(w, "mode") == "TwoWay" && Bind(w) != "";
        static bool HasEvent(XElement w) => Kind(w)=="ViewList" && w.Attribute("focusOrder")!=null || ThemeEventNeeded(w) || w.Attribute("onSelect")!=null || w.Attribute("onKey")!=null || w.Attribute("target")!=null || TwoWay(w) || w.Elements("Event").Any();

        public void Emit()
        {
            H("#ifndef SGL_STUDIO_UI_H\n#define SGL_STUDIO_UI_H\n#include <stdint.h>\n#include <stdbool.h>");
            H($"#define UI_WIDTH {Number(display, "width")}\n#define UI_HEIGHT {Number(display, "height")}");
            H("#ifdef __cplusplus\nextern \"C\" {\n#endif");
            H($"#define UI_PREVIEW_LINES {Number(display,"bufferLines",Math.Min(10,Number(display,"height")))}");
            C("#include \"ui.h\"\n#include \"sgl.h\"\n#ifdef SGL_STUDIO_PREVIEW\n#include <string.h>\n#endif");
            if (root.Element("Images")?.HasElements == true || root.Element("Fonts")?.HasElements == true)
                C("#define SGLS_GENERATED_UI 1\n#include \"assets.h\"");
            hooks.AppendLine("#include \"../ui.h\"");
            C("static bool ui_ready;");
            EmitTouch();
            foreach (var page in screens.Elements("Screen"))
            {
                names[page] = "screen_" + Id(page);
                C($"static sgl_obj_t *{names[page]};");
                foreach (var widget in page.Descendants().Where(w => w.Parent == page || Studio.Container(w.Parent!)).Where(w => !Studio.IsActionBlock(w)))
                {
                    widgets.Add(widget);
                    var n = names[widget] = $"obj_{widgets.Count}_{Id(widget)}";
                    C($"static sgl_obj_t *{n};");
                    if(Kind(widget)=="Arc")C($"static sgl_obj_t *track_{n};");
                    if(ExtraWidgets.Fields.ContainsKey(Kind(widget))) ExtraDeclarations(widget);
                    if (Kind(widget) == "Chart")
                    {
                        var count = checked((int)Number(widget, "points", 60));
                        if (count < 2 || count > 1024) throw new InvalidDataException("Chart 采样点数应在 2 到 1024 之间");
                        for(int j=1;j<=Series(widget).Length;j++)C($"static {SampleType(widget)} samples_{n}_{j}[{count}];");
                        var history = A(widget, "history").Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => int.Parse(s, CultureInfo.InvariantCulture)).TakeLast(count - 1).ToArray();
                        var initial = Bind(widget) == "" ? Number(widget, "value") : Number(vars.Single(v => Var(v) == Bind(widget)), "value");
                        if(CanvasChart(widget))C($"static {(count<=256?"uint8_t":"uint16_t")} head_{n};");
                        var preset=Lazy&&Bind(widget)==""&&Series(widget).Length==0&&widget.Attribute("expr")==null;
                        var samples = Enumerable.Repeat(history.Length > 0 ? history[0] : initial, count - history.Length-(preset?1:0))
                            .Concat(history.Select(i => (long)i)).Concat(preset?[initial]:Array.Empty<long>()).Select(i => Math.Clamp(i, Number(widget, "min"), Number(widget, "max", 100)));
                        C($"static {SampleType(widget)} samples_{n}[{count}] = {{");
                        foreach (var chunk in samples.Chunk(16)) C($"    {string.Join(", ", chunk)},");
                        C("};");
                    }
                    if (Kind(widget) == "Label" && (Bind(widget) != "" || widget.Attribute("expr")!=null)){
                        int capacity=TextCapacity(widget);
                        if(capacity>0)C($"static char text_{n}[{capacity}];");
                    }
                }
            }
            EmitProfileNames();
            if (A(display,"transfer")=="async565") {
                H("#define UI_TRANSFER_ASYNC565 1");
                H($"#define UI_DMA_MIN_PIXELS {Number(display,"dmaMinPixels",256)}u");
                H($"#define UI_DMA_TIMEOUT_MS {Number(display,"dmaTimeoutMs",20)}u");
            }
            foreach (var call in widgets.SelectMany(w=>w.Elements("Event")).Concat(Studio.Tasks(root)).Concat(screens.Elements().Elements().Where(Studio.IsActionBlock)).SelectMany(e=>e.Elements("Call")))
            {
                var fn = A(call, "function");
                if (!functions.Add(fn)) continue;
                var comment = Doc($"执行 {fn} 业务动作", "由 XML Call 触发，请在用户源文件内实现具体业务。");
                H($"{comment}\nvoid {fn}(void);");
                hooks.AppendLine($"{comment}\nvoid {fn}(void)\n{{\n    /* TODO: 实现业务动作 */\n}}");
            }
            if(widgets.Any(w=>Series(w).Length!=0))C("static bool ui_sample_live;");
            foreach(var plot in widgets.Where(SimplePlot))EmitSimplePlot(plot);
            EmitFastInteger();
            EmitModernData();
            foreach(var w in widgets.Where(w=>Series(w).Length!=0))SampleGroup(w);
            foreach(var w in widgets.Where(w=>Kind(w)=="Chart"&&w.Attribute("feed")!=null))EmitFeed(w);
            EmitEffects();
            EmitModernInputs();
            EmitExtraHooks();
            PrepareThemes();
            PrepareBatch();
            PrepareBindings();
            var focusCount=screens.Elements("Screen").Max(p=>KeyItems(p).Length);
            if(focusCount>0)EmitInput(focusCount);
            foreach (var v in vars) Variable(v);
            EmitBatch();
            EmitThemes();
            if(Lazy)C("static void ui_collect(void);");
            EmitTasks();
            if(Routed)EmitRouter(focusCount);
            else
            foreach (var page in screens.Elements("Screen"))
            {
                Begin(Doc($"显示页面 {Id(page)}", "复用已创建的页面及其控件，保留当前绑定值。"), $"void ui_show_{Id(page)}(void)");
                Init("if (!ui_ready) return;");
                Init($"sgl_screen_load({names[page]});");
                if(focusCount>0)LoadKeys(page);
                RefreshTheme();
                End();
            }
            foreach (var w in widgets.Where(HasEvent)) Event(w);
            if(Lazy)PageBuilders();
            Begin(Doc("初始化界面", "在 SGL 显示设备就绪后调用一次。创建常驻页面及首页。内存不足时中止，需重启。"), "void ui_init(void)");
            Init("if (ui_ready) return;");
            if(focusCount>0){
                Init($"ui_group = sgl_key_group_create({focusCount});");
                Init("if (!ui_group) return;");
            }
            if(Lazy&&focusCount==0&&widgets.Any(w=>Kind(w)=="CoverFlow")){
                Init("ui_idle_group=sgl_key_group_create(1);");
                Init("if (!ui_idle_group) return;");
            }
            int pi=0;
            foreach(var page in screens.Elements("Screen")){
                if(!Lazy)CreatePage(page);
                else if(Resident(page)||Id(page)==A(screens,"startup"))Init($"if (!ui_ensure({pi})) return;");
                pi++;
            }
            foreach(var w in widgets.Where(w=>Series(w).Length!=0))Init($"sample_{names[w]}();");
            Init("ui_ready = true;");
            if(dynamicWidgets.Length>0)Init("ui_refresh_dynamic(0);");
            foreach(var v in vars){
                if(Direct(Var(v)))Init($"refresh_{Var(v)}();");
                if(widgets.Any(w=>Streaming(w)&&(Bind(w)==Var(v)||Series(w).Contains(Var(v)))))Init($"stream_{Var(v)}();");
            }
            if(widgets.Any(w=>Series(w).Length!=0))Init("ui_sample_live = true;");
            Init($"ui_show_{A(screens, "startup", Id(screens.Elements().First()))}();");
            End();
            Begin(Doc("检查初始化结果", "初始化完成后查询，失败时请检查 SGL 内存池。", "全部控件创建成功时为 true"), "bool ui_is_ready(void)");
            Init("return ui_ready;");
            End();
            Preview();
            H("#ifdef __cplusplus\n}\n#endif\n#endif");
        }

        void Variable(XElement v)
        {
            var name = Var(v);
            if(A(v,"type") is "array" or "string"){ComplexVariable(v);return;}
            var (type, lo, hi) = A(v, "type") switch
            {
                "bool" => ("bool", 0, 1),
                "uint8" => ("uint8_t", 0, 255),
                "uint16" => ("uint16_t", 0, 65535),
                _ => ("int32_t", int.MinValue, int.MaxValue)
            };
            long min = Number(v, "min", lo), max = Number(v, "max", hi);
            C($"static {type} data_{name} = {Number(v, "value")};");
            var bound = widgets.Where(w => Bind(w) == name||Series(w).Contains(name)).ToList();
            foreach(bool streaming in new[]{false,true})
            {
                var list=bound.Where(w=>Streaming(w)==streaming).ToList();
                if(list.Count==0)continue;
                Begin(Doc($"刷新绑定到 {name} 的控件", "按编译时收集的订阅列表同步更新，包含后台页面。"), $"static void {(streaming?"stream":"refresh")}_{name}(void)", false);
                foreach (var w in list){
                    if(Series(w).Length!=0)Init($"if (ui_sample_live) sample_{names[w]}();");
                    else {
                        bool guard=Lazy&&Kind(w)!="Chart";
                        if(guard)Init($"if ({names[w]}) {{");
                        Update(w,$"data_{name}");
                        if(guard)Init("}");
                    }
                }
                End();
            }
            Begin(Doc($"获取 {name}", "直接读取当前模型值。", $"{name} 当前值，范围 {min} 到 {max}"), $"{type} ui_get_{name}(void)");
            Init($"return data_{name};");
            End();
            Begin(Doc($"设置 {name}", "先限制输入范围，仅在数值实际变化时刷新绑定控件。", "无", $"[in] value 待写入值，限制到 {min} 至 {max}"), $"void ui_set_{name}(int64_t value)");
            Init($"if (value < {min}LL) value = {min}LL;");
            Init($"if (value > {max}LL) value = {max}LL;");
            Init($"if (data_{name} == value) return;");
            Init($"data_{name} = ({type})value;");
            if(bound.Any(Streaming))Init($"if (ui_ready) stream_{name}();");
            Changed(name,bound.Any(w=>!Streaming(w)));
            End();
        }

        void Update(XElement w, string value)
        {
            if(IsModernData(w)&&Kind(w)!="Chart"){UpdateModernData(w,value);return;}
            var n = names[w];
            switch (Kind(w))
            {
                case "Label":
                    if(FastInteger(w)){
                        Init($"ui_label_uint({n}, {value}, text_{n}+sizeof(text_{n})-1);");
                        break;
                    }
                    if(Number(w,"decimals")>0){FixedLabel(w,value);break;}
                    // SGL's built-in formatter has %d but no %u. Both denote decimal in Studio.
                    var format = System.Text.RegularExpressions.Regex.Replace(A(w, "format", "%d"), "%[%du]", m => m.Value == "%%" ? "%%" : "%d");
                    Init($"sgl_label_set_text_fmt({n}, {Literal(format)}, (int){value});");
                    break;
                case "Switch":
                    // A fresh model value must supersede any in-flight press animation.
                    Init($"if (sgl_switch_get_status({n}) != (bool){value}) {{");
                    Init($"    sgl_anim_delete_by_obj({n});");
                    Init($"    sgl_switch_set_status({n}, (bool){value});");
                    Init("}");
                    break;
                case "Chart":
                    var count = Number(w, "points", 60);
                    Init("{");
                    Init($"    int64_t point = {value};");
                    Init($"    if (point < {Number(w, "min")}LL) point = {Number(w, "min")}LL;");
                    Init($"    if (point > {Number(w, "max", 100)}LL) point = {Number(w, "max", 100)}LL;");
                    if(CanvasChart(w)){
                        Init($"    samples_{n}[head_{n}]=({SampleType(w)})point;");
                        Init($"    head_{n}=head_{n}=={count-1}?0:head_{n}+1;");
                    }else{
                        Init($"    for (unsigned i = 1; i < {count}; ++i) samples_{n}[i-1] = samples_{n}[i];");
                        Init($"    samples_{n}[{count - 1}] = (int32_t)point;");
                    }
                    Init((Lazy?$"if ({n}) ":"")+(CanvasChart(w)?$"sgl_obj_set_dirty({n});":$"sgl_linechart_update({n});"));
                    Init("}");
                    break;
                case "Progress":
                case "Slider":
                case "Arc":
                    var min = Number(w, "min");
                    var span = Number(w, "max", 100) - min;
                    var scale = Kind(w) == "Arc" ? Number(w, "sweep", 360) : 100;
                    Init("{");
                    Init($"    int64_t offset = (int64_t){value} - ({min}LL);");
                    Init($"    if (offset < 0) offset = 0;");
                    Init($"    if (offset > {span}LL) offset = {span}LL;");
                    Init($"    int level = (int)((offset * {scale} + {span / 2}LL) / {span}LL);");
                    if (Kind(w) == "Arc")
                    {
                        var start = (Number(w, "startAngle", 270) + 90) % 360;
                        Init($"    sgl_arc_set_start_angle({n}, level == 360 ? 0 : {start});");
                        Init($"    sgl_arc_set_end_angle({n}, level == 360 ? 360 : ({start} + level) % 360);");
                        Init($"    sgl_arc_set_alpha({n}, level == 0 ? 0 : {Number(w,"alpha",255)});");
                        Init($"    sgl_obj_set_dirty({n});");
                    }
                    else Init($"    sgl_{Kind(w).ToLowerInvariant()}_set_value({n}, (uint8_t)level);");
                    Init("}");
                    break;
                default:ExtraUpdate(w,value);break;
            }
        }

        void Create(XElement w)
        {
            var n = names[w];
            var kind = Kind(w);
            if(IsModernData(w)||SimplePlot(w)){CreateModernData(w);FinishObject(w);return;}
            if(ExtraWidgets.Fields.ContainsKey(kind)){ExtraCreate(w);FinishObject(w);return;}
            var api = kind switch { "Image" => "img", "Chart" => "linechart", _ => kind.ToLowerInvariant() };
            var x = Number(w, "x");
            var y = Number(w, "y");
            var width = Number(w, "width");
            var height = Number(w, "height");
            var radius = Number(w, "radius");
            var text = Rgb(w, "color", "#FFFFFF");
            var active = Rgb(w, "color", "#14B8A6");
            var track = Rgb(w, "bg", "#334155");
            void Set(string prop, string value) => Init($"sgl_{api}_set_{prop}({n}, {value});");

            C("");
            var outer = Math.Max(1, (Math.Min(width, height) - 1) / 2);
            var inner = Math.Max(0, outer - Number(w, "thickness", Math.Max(2, outer / 6)));
            if (kind == "Arc")
            {
                var start = (Number(w, "startAngle", 270) + 90) % 360;
                var sweep = Number(w, "sweep", 360);
                Init("{");
                Init($"    sgl_obj_t *track = sgl_arc_create({names[w.Parent!]});");
                Init("    if (!track) return;");
                Init($"    track_{n}=track;");
                Init($"    sgl_obj_set_pos(track, {x}, {y});");
                Init($"    sgl_obj_set_size(track, {width}, {height});");
                Init($"    sgl_arc_set_radius(track, {inner}, {outer});");
                Init($"    sgl_arc_set_color(track, {track});");
                Init("    sgl_arc_set_mode(track, SGL_ARC_MODE_NORMAL_SMOOTH);");
                Init($"    sgl_arc_set_start_angle(track, {(sweep == 360 ? 0 : start)});");
                Init($"    sgl_arc_set_end_angle(track, {(sweep == 360 ? 360 : (start + sweep) % 360)});");
                Init("    sgl_obj_set_unclickable(track);");
                Init("    sgl_obj_set_unmovable(track);");
                Init("}");
            }
            Init($"{n} = sgl_{api}_create({names[w.Parent!]});");
            Init($"if (!{n}) return;");
            if (kind == "Line")
            {
                Set("width", Number(w,"thickness",1).ToString());
                Set("pos", $"{x}, {y}, {Number(w,"x2",x + width - 1)}, {Number(w,"y2",y + height - 1)}");
                Set("color", text);
            }
            else
            {
                Init($"sgl_obj_set_pos({n}, {x}, {y});");
                Init($"sgl_obj_set_size({n}, {width}, {height});");
            }
            switch (kind)
            {
                case "Rect":
                    Set("color", Rgb(w, "bg", "#1E293B"));
                    Set("border_width", "0");
                    break;
                case "Label":
                case "Button":
                    Set("font", "&" + A(w, "font", "consolas24"));
                    Set("text_color", text);
                    Set("text_align", A(w,"align") switch{"left"=>"SGL_ALIGN_LEFT_MID","right"=>"SGL_ALIGN_RIGHT_MID",_=>"SGL_ALIGN_CENTER"});
                    if (kind == "Button")
                    {
                        Set("color", Rgb(w, "bg", "#2563EB"));
                        Set("border_width", "0");
                    }
                    else if (w.Attribute("bg") != null) Set("bg_color", track);
                    if (Bind(w) == "" && w.Attribute("expr")==null) Set("text", Literal(A(w, "text")));
                    else if(!FastInteger(w)&&TextCapacity(w)>0)Set("text_buffer", $"text_{n}, sizeof(text_{n})");
                    break;
                case "Switch":
                    Set("bg_color", track);
                    Set("color", active);
                    Set("border_width", "0");
                    Set("knob_color", "sgl_rgb(255, 255, 255)");
                    Set("knob_margin", Math.Min(height / 6, 4).ToString(CultureInfo.InvariantCulture));
                    Set("radius", Number(w, "radius", height / 2).ToString(CultureInfo.InvariantCulture));
                    break;
                case "Slider":
                case "Progress":
                    Set("track_color", track);
                    Set("fill_color", active);
                    Set("border_width", "0");
                    if (kind == "Progress") Set("fill_gap", "1");
                    else Set("knob_color", "sgl_rgb(255, 255, 255)");
                    break;
                case "Arc":
                    Set("color", active);
                    Set("mode", A(w,"arcMode") switch{"normal"=>"SGL_ARC_MODE_NORMAL","ring"=>"SGL_ARC_MODE_RING","ringSmooth"=>"SGL_ARC_MODE_RING_SMOOTH",_=>"SGL_ARC_MODE_NORMAL_SMOOTH"});
                    Set("radius", $"{inner}, {outer}");
                    break;
                case "Chart":
                    var count = Number(w, "points", 60);
                    Set("bg_color", track);
                    Init($"sgl_obj_set_border_width({n}, 0);");
                    Set("series_count", (1+Series(w).Length).ToString());
                    Init($"if (!((sgl_linechart_t *){n})->series) return;");
                    Set("series_y_array", $"0, samples_{n}, {count}");
                    Set("axis_range", $"SGL_LINECHART_AXIS_X, 0, {count - 1}");
                    Set("axis_range", $"SGL_LINECHART_AXIS_Y, {Number(w, "min")}, {Number(w, "max", 100)}");
                    foreach (var axis in new[] { "SGL_LINECHART_AXIS_X", "SGL_LINECHART_AXIS_Y" })
                    {
                        Init($"sgl_linechart_enable_axis_labels({n}, {axis}, {Flag(w,"axisLabels")});");
                        Init($"sgl_linechart_enable_axis_grid({n}, {axis}, {Flag(w,"grid")});");
                    }
                    Set("plot_area_rel", $"0, 0, {width}, {height}");
                    SetupSeries(w,active);
                    break;
                case "Image": Set("pixmap", "&" + A(w, "src")); break;
            }
            if (kind is "Rect" or "Button" or "Label" or "Progress" or "Slider")
                Set("radius", radius.ToString(CultureInfo.InvariantCulture));
            if (!(Lazy&&kind=="Chart") && Bind(w) == "" && Series(w).Length==0 && kind is "Progress" or "Arc" or "Slider" or "Switch" or "Chart")
                Update(w, Number(w, "value").ToString(CultureInfo.InvariantCulture));
            if (kind == "Arc" || (Bind(w) != "" && !TwoWay(w) && kind is "Slider" or "Switch"))
            {
                Init($"sgl_obj_set_unclickable({n});");
                Init($"sgl_obj_set_unmovable({n});");
            }
            if(Decorated(w)){
                Init($"ui_original_{api} = {n}->construct_fn;");
                Init($"{n}->construct_fn = paint_{n};");
            }
            Appearance(w,api);
            if(ModernInput(w))AttachModernInput(w);
            FinishObject(w);
        }

        void FinishObject(XElement w)
        {
            var n=names[w];
            if(Flag(w,"visible",true)=="false"&&!Studio.Dynamic(w,"visible")){
                Init($"sgl_obj_set_hidden({n});");
                if(Kind(w)=="Arc")Init($"sgl_obj_set_hidden(track_{n});");
            }
            if(w.Attribute("movable")!=null)Init($"sgl_obj_set_{(Flag(w,"movable")=="true"?"":"un")}movable({n});");
            if (HasEvent(w))
            {
                Init($"sgl_obj_set_clickable({n});");
                Init($"sgl_obj_set_event_cb({n}, event_{n}, NULL);");
            }
            if(w.Attribute("clickable")!=null)Init($"sgl_obj_set_{(Flag(w,"clickable")=="true"?"":"un")}clickable({n});");
        }

        void Event(XElement w)
        {
            var n = names[w];
            var bind = Bind(w);
            Begin(Doc($"处理控件 {Id(w)} 的事件", "SGL 完成控件状态更新后，先回写双向绑定，再按声明顺序处理动作。", "无", "[in] e SGL 分发的有效事件指针"), $"static void event_{n}(sgl_event_t *e)", false);
            Init("sgl_event_type_t type = sgl_event_get_type(e);");
            Init("(void)type;");
            if(themed.Contains(w)&&w.Attribute("enabled")!=null)Init($"if ((input_flags_{n} & 16u) != 0u) return;");
            var changed=w.Elements("Event").Where(e=>A(e,"type")=="valueChanged").ToArray();
            // Keep callbacks in order with immediate model visibility. Page changes and direct
            // visual actions retain their own boundaries to avoid overwriting imperative changes.
            bool grouped=changed.Length>0 && Kind(w) is "Switch" or "Slider" &&
                w.Elements("Event").Elements().All(a=>Kind(a) is "Call" or "Set" or "Increment" or "Toggle" or "Start" or "Stop");
            if(grouped)Init("ui_begin_update();");
            ThemeEvent(w);
            if(changed.Length>0)Init($"int64_t eventPrevious = ui_get_{bind}();");
            if(ExtraWidgets.Fields.ContainsKey(Kind(w))&&(Kind(w)=="ViewList"||TwoWay(w)||w.Attribute("target")!=null||w.Attribute("onSelect")!=null||w.Attribute("onKey")!=null)) ExtraInput(w);
            else if (TwoWay(w))
            {
                if (Kind(w) == "Switch")
                    Init($"if (type == SGL_EVENT_PRESSED) ui_set_{bind}(sgl_switch_get_status({n}));");
                else
                {
                    var min = Number(w, "min");
                    var span = Number(w, "max", 100) - min;
                    Init("if (type == SGL_EVENT_PRESSED || type == SGL_EVENT_MOVE_LEFT || type == SGL_EVENT_MOVE_RIGHT ||");
                    Init("    type == SGL_EVENT_MOVE_UP || type == SGL_EVENT_MOVE_DOWN || type == SGL_EVENT_KEY_UP ||");
                    Init("    type == SGL_EVENT_KEY_DOWN || type == SGL_EVENT_KEY_LEFT || type == SGL_EVENT_KEY_RIGHT) {");
                    Init($"    ui_set_{bind}({min}LL + (sgl_slider_get_value({n}) * {span}LL + 50) / 100);");
                    // Correct an unmapped thumb only if no pending binding will do it.
                    if(grouped){
                        C("#if UI_BATCH_BINDINGS");
                        Init($"if (!UI_PENDING({DynamicId(bind)}))");
                        C("#endif");
                    }
                    Update(w, $"data_{bind}");
                    Init("}");
                }
            }
            else if (bind != "" && Kind(w) is "Slider" or "Switch" or "Arc")
                Update(w, $"data_{bind}");
            if(changed.Length>0){
                Init($"int64_t eventValue = ui_get_{bind}();");
                Init("if (eventValue != eventPrevious) {");
                foreach(var ev in changed)Actions(ev,w.Ancestors("Screen").First());
                Init("}");
            }
            foreach(var ev in w.Elements("Event").Except(changed)){
                Init($"if (type == SGL_EVENT_{Studio.Events[StudioHardware.EventType(display,ev)]}) {{");
                Actions(ev,w.Ancestors("Screen").First());
                Init("}");
            }
            if(grouped)Init("ui_end_update();");
            End();
        }

        void Actions(XElement source,XElement screen)
        {
            var actions=source.Elements().ToArray();
            bool Data(int index)=>index<actions.Length && Kind(actions[index]) is "Set" or "Increment" or "Toggle";
            bool batching=false;
            for(int i=0;i<actions.Length;i++)
            {
                var a=actions[i];
                if(!batching&&Data(i)&&Data(i+1)){Init("ui_begin_update();");batching=true;}
                var v = A(a, "variable");
                string Arg(string key)=>Studio.Dynamic(a,key)?new Formula(A(a,key),vars,parameters:A(source,"type")=="valueChanged").Emit():Number(a,key)+"LL";
                switch (Kind(a))
                {
                    case "Show":case "Hide":
                        var target=FindTarget(screen,A(a,"target"));
                        Init($"sgl_obj_set_{(Kind(a)=="Show"?"visible":"hidden")}({names[target]});");
                        if(Kind(target)=="Arc")Init($"sgl_obj_set_{(Kind(a)=="Show"?"visible":"hidden")}(track_{names[target]});");break;
                    case "Start":case "Stop":
                        var key=A(a,"target");Init($"task_{key}_active = {(Kind(a)=="Start"?"true":"false")}; task_{key}_time = 0;");break;
                    case "Back": Init("ui_back();");break;
                    case "Home": Init("ui_home();");break;
                    case "Push": Init($"ui_push_{A(a,"target")}();");break;
                    case "Set" when a.Attribute("index")!=null: Init($"ui_set_{v}({Arg("index")}, (int32_t)({Arg("value")}));");break;
                    case "Set" when a.Attribute("from")!=null: Init($"ui_set_{v}(ui_get_{A(a,"from")}());");break;
                    case "Set" when vars.Any(x=>Var(x)==v&&A(x,"type")=="string"):
                        Init($"ui_set_{v}({Literal(A(a,"value"))});");break;
                    case "Set": Init($"ui_set_{v}({Arg("value")});"); break;
                    case "Increment": Init($"ui_set_{v}((int64_t)ui_get_{v}() + ({Arg("value")}));"); break;
                    case "Toggle": Init($"ui_set_{v}(!ui_get_{v}());"); break;
                    case "Navigate": Init($"ui_show_{A(a, "target")}();"); break;
                    case "Call":
                        C("#ifndef SGL_STUDIO_PREVIEW");
                        Init($"{A(a, "function")}();");
                        C("#endif");
                        break;
                }
                if(batching&&!Data(i+1)){Init("ui_end_update();");batching=false;}
            }
        }

        void Preview()
        {
            C("#ifdef SGL_STUDIO_PREVIEW");
            H("#ifdef SGL_STUDIO_PREVIEW");
            const string result = "匹配成功返回 1，否则返回 0";
            const string input = "[in] name 非空的变量名称字符串";
            Begin(Doc("按名称写入变量", "供桌面仿真进程修改数据。", result, input, "[in] value 32 位整数，按变量范围限制"), "int ui_preview_set(const char *name, int32_t value)");
            Init("if (!name) return 0;");
            Init("(void)value;");
            foreach (var v in vars.Where(x=>A(x,"type") is not ("string" or "array"))) Init($"if (!strcmp(name, \"{Var(v)}\")) {{ ui_set_{Var(v)}(value); return 1; }}");
            Init("return 0;");
            End();
            Begin(Doc("按名称读取变量", "供桌面仿真进程读取数据。", result, input, "[out] value 非空的 32 位输出指针"), "int ui_preview_get(const char *name, int32_t *value)");
            Init("if (!name || !value) return 0;");
            foreach (var v in vars.Where(x=>A(x,"type") is not ("string" or "array"))) Init($"if (!strcmp(name, \"{Var(v)}\")) {{ *value = ui_get_{Var(v)}(); return 1; }}");
            Init("return 0;");
            End();
            Begin(Doc("按名称切换页面", "供桌面仿真进程选择页面。", result, "[in] id 非空页面标识字符串"), "int ui_preview_screen(const char *id)");
            Init("if (!id || !ui_ready) return 0;");
            foreach (var p in screens.Elements("Screen")) Init($"if (!strcmp(id, \"{Id(p)}\")) {{ ui_show_{Id(p)}(); return {(Lazy?"!ui_page_load_failed()":"1")}; }}");
            Init("return 0;");
            End();
            C("#endif");
            H("#endif");
        }

        public void Save(string dir)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "ui.c"), c.ToString());
            File.WriteAllText(Path.Combine(dir, "ui.h"), h.ToString());
            if (functions.Count == 0) return;
            var path = Path.Combine(Directory.CreateDirectory(Path.Combine(dir, "user")).FullName, "ui_events.c");
            if (File.Exists(path)){File.WriteAllText(Path.Combine(dir,"ui_events.template.txt"),hooks.ToString());return;}
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            using var writer = new StreamWriter(stream);
            writer.Write(hooks);
        }
    }
}


using System.Text;
using System.Xml.Linq;
using System.Globalization;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        static string ExtraApi(XElement w) => Kind(w) switch
        {
            "NumberKeyboard" => "numberkbd",
            "MessageBox" => "msgbox",
            "Window" => "win",
            "ImageExt" => "img_ext",
            "UnzipImage" => "unzip_img",
            "RectExt" => "rect_ext",
            "ArcLabel" => "arc_label",
            "LabelExt" => "label_ext",
            "Ball" => "2dball",
            _ => Kind(w).ToLowerInvariant()
        };
        void ExtraDeclarations(XElement w)
        {
            if (Kind(w) == "Icon") DeclareIcon(w);
            var n = names[w];
            switch (Kind(w))
            {
                case "ViewList" when w.Attribute("itemCount")==null:
                    var items = ExtraWidgets.Items(w);
                    Begin(Doc("读取列表项", "按原始 XML 中的项目序号填入缓存。", "无", "[in] list 列表对象", "[in] index 从零开始的行号", "[out] item 当前行缓存"),
                        $"static void row_{n}(sgl_obj_t *list, int32_t index, sgl_viewlist_item_t *item)", false);
                    Init("static const char *const rows[] = {");
                    foreach(var line in items.Chunk(12))Init("    "+string.Join(", ",line.Select(Literal))+",");
                    Init("};");
                    Init("(void)list;");
                    Init($"if (index >= 0 && index < {items.Length}) sgl_snprintf(item->text, sizeof(item->text), \"%s\", rows[index]);");
                    End();
                    break;
                case "Canvas":
                    Begin(Doc("绘制画布", "使用当前裁剪区绘制背景和中心色块。", "无", "[in,out] surf 当前帧缓冲区", "[in] area 允许绘制的区域", "[in] obj 画布对象"),
                        $"static void paint_{n}(sgl_surf_t *surf, sgl_area_t *area, sgl_obj_t *obj)", false);
                    if(w.Attribute("painter") is XAttribute painter){
                        C("#if defined(SGL_STUDIO_CUSTOM_DRAW) && SGL_STUDIO_CUSTOM_DRAW");
                        Init($"extern void studio_paint_{painter.Value}(sgl_surf_t *, sgl_area_t *, sgl_obj_t *);");
                        Init($"studio_paint_{painter.Value}(surf, area, obj);");
                        C("#else");
                    }
                    Init($"sgl_draw_fill_rect(surf, area, &obj->coords, 0, {Rgb(w, "bg", "#17283E")}, 255);");
                    Init($"sgl_draw_fill_circle(surf, area, (obj->coords.x1+obj->coords.x2)/2, (obj->coords.y1+obj->coords.y2)/2, {Math.Min(Number(w, "width"), Number(w, "height")) / 4}, {Rgb(w, "color", "#14B8A6")}, 255);");
                    if(w.Attribute("painter")!=null)C("#endif");
                    End();
                    break;
            }
        }

        void ExtraInput(XElement w)
        {
            var n = names[w]; var key = Bind(w); var api = ExtraApi(w);
            if (Kind(w)=="ViewList")
            {
                if (w.Attribute("focusOrder")!=null)
                {
                    Init($"int32_t next = sgl_viewlist_get_selected({n});");
                    Init("if (type == SGL_EVENT_KEY_LEFT || type == SGL_EVENT_KEY_UP) {");
                    Init($"    if (next > 0) sgl_viewlist_set_selected({n}, next-1);");
                    Init("} else if (type == SGL_EVENT_KEY_RIGHT || type == SGL_EVENT_KEY_DOWN) {");
                    Init($"    if (next+1 < {ExtraWidgets.ListLength(w)}) sgl_viewlist_set_selected({n}, next+1);");
                    Init("}");
                }
                if(TwoWay(w)){
                    Init("if (type == SGL_EVENT_CLICKED || type == SGL_EVENT_KEY_LEFT || type == SGL_EVENT_KEY_RIGHT ||");
                    Init("    type == SGL_EVENT_KEY_UP || type == SGL_EVENT_KEY_DOWN) {");
                    Init($"    int32_t index = sgl_viewlist_get_selected({n});");
                    Init($"    if (index >= 0) ui_set_{key}(index);");
                    Init("}");
                }
                return;
            }
            if (w.Attribute("onSelect") != null) { SelectionInput(w); return; }
            if (Kind(w) is "Keyboard" or "NumberKeyboard")
            {
                Init("if (type == SGL_EVENT_PRESSED) {");
                Init($"    uint8_t code = sgl_{api}_get_opcode({n});");
                if (w.Attribute("onKey") != null)
                {
                    C(AppOnly); Init($"    {A(w, "onKey")}(code);"); C("#endif");
                    Init("    (void)code;");
                }
                if (w.Attribute("target") != null)
                {
                    var target = names[w.Ancestors("Screen").First().Descendants("TextEdit").Single(x => Id(x) == A(w, "target"))];
                    Init($"    if (code == 8) sgl_textedit_backspace({target});");
                    Init($"    else if (code >= 32 && code < 127) sgl_textedit_insert_char({target}, (char)code);");
                }
                if (TwoWay(w))
                {
                    Init($"    int64_t old = ui_get_{key}();");
                    Init($"    if (code >= '0' && code <= '9') ui_set_{key}(old*10 + (old < 0 ? -1 : 1)*(code-'0'));");
                    Init($"    if (code == 8) ui_set_{key}(old/10);");
                    Init($"    if (code == '-') ui_set_{key}(-old);");
                }
                Init("}");
                return;
            }
            var getter = Kind(w) switch
            {
                "Checkbox" => "status",
                "Stepper" => "value",
                "TabView" => "active",
                "Dropdown" or "Roller" => "selected_index",
                _ => throw new InvalidDataException("不支持双向绑定 " + Kind(w))
            };
            Init("if (type == SGL_EVENT_PRESSED || type == SGL_EVENT_RELEASED || type == SGL_EVENT_CLICKED ||");
            Init("    type == SGL_EVENT_KEY_LEFT || type == SGL_EVENT_KEY_RIGHT || type == SGL_EVENT_KEY_UP || type == SGL_EVENT_KEY_DOWN) {");
            Init($"    ui_set_{key}(sgl_{api}_get_{getter}({n}));");
            Init("}");
        }

        void ExtraUpdate(XElement w, string value)
        {
            var n = names[w]; var api = ExtraApi(w); var kind = Kind(w);
            if (kind == "NumberKeyboard") return;
            var min = Number(w, "min"); var max = Number(w, "max", 100);
            if (kind is "TabView" or "Dropdown" or "Roller" or "ViewList") { min = 0; max = ExtraWidgets.ListLength(w) - 1; }
            Init("{");
            Init($"    int64_t current = {value};");
            if (kind is "Checkbox" or "Led") Init($"    sgl_{api}_set_status({n}, current != 0);");
            else
            {
                Init($"    if (current < {min}LL) current = {min}LL;");
                Init($"    if (current > {max}LL) current = {max}LL;");
                switch (kind)
                {
                    case "ViewList": Init($"    if (sgl_viewlist_get_selected({n}) != current) sgl_viewlist_set_selected({n}, (int32_t)current);"); break;
                    case "TabView": Init($"    sgl_tabview_set_active({n}, (uint8_t)current);"); break;
                    case "Stepper": Init($"    sgl_stepper_set_value({n}, (int32_t)current);"); break;
                    case "Gauge": Init($"    sgl_gauge_set_value({n}, (int16_t)(current - ({min}LL)));"); break;
                    case "Scope": Init($"    sgl_scope_append_data({n}, 0, (int16_t)current);"); break;
                    case "Dropdown":
                    case "Roller":
                        // The pinned SGL revision exposes getters but has no index setter.
                        Init($"    sgl_{api}_t *picker = (sgl_{api}_t *){n};");
                        Init("    picker->item_selected = (int16_t)current;");
                        Init("    picker->text_offset = (uint16_t)sgl_separated_option_get_offset(picker->opt_text, (int)current);");
                        if (kind == "Roller") Init("    picker->sc.offset = (int32_t)current * (sgl_font_get_height(picker->font) + 6);");
                        Init($"    sgl_obj_set_dirty({n});");
                        break;
                    case "Battery":
                    case "Charge":
                    case "Bar":
                        Init($"    sgl_{api}_set_{(kind == "Bar" ? "value" : "level")}({n}, (uint8_t)((current - ({min}LL)) * 100 / {max - min}LL));");
                        break;
                }
            }
            Init("}");
        }

        void ExtraCreate(XElement w)
        {
            var n = names[w]; var parent = names[w.Parent!]; var kind = Kind(w); var api = ExtraApi(w);
            var width = Number(w, "width"); var height = Number(w, "height"); var x = Number(w, "x"); var y = Number(w, "y");
            var min = Number(w, "min"); var max = Number(w, "max", 100);
            var items = ExtraWidgets.Items(w);
            var src = A(w, "src");
            var values = A(w, "values", "20,60,35,80,55").Split(',').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            var font = "&" + A(w, "font", "consolas24"); var bg = Rgb(w, "bg", "#1E293B"); var color = Rgb(w, "color", "#14B8A6");
            var text = Literal(A(w, "text", kind)); var title = Literal(A(w, "title", kind));
            var radius = Number(w, "radius", 4);
            var r = Math.Max(1, (Math.Min(width, height) - 1) / 2);
            var thickness = Number(w, "thickness", Math.Max(1, r / 6));
            void Fn(string suffix, object arg) => Init($"sgl_{api}_{suffix}({n}, {arg});");
            void Set(string prop, object arg) => Fn("set_" + prop, arg);
            void TextTheme(bool prefix = false) { Set(prefix ? "text_font" : "font", font); Set("text_color", color); Set("bg_color", bg); }
            string create = $"sgl_{api}_create({parent})";
            Init("{");
            switch (kind)
            {
                case "FileDialog": create = $"sgl_filedialog_open_{(Number(w, "directory") == 1 ? "dir" : "file")}({parent}, {Literal(A(w, "device", ""))})"; break;
                case "Menu":
                    Init($"static const sgl_menu_item_t choices[] = {{ {string.Join(",", items.Select(i => "{ .text = " + Literal(i) + " }"))} }};");
                    Init($"static const sgl_menu_def_t menu = {{ .title = {title}, .items = choices, .item_num = {items.Length} }};");
                    create = $"sgl_menu_create({parent}, &menu)"; break;
                case "CoverFlow":
                    Init("static const uint16_t card_data[32*32] = { 0 };");
                    Init("static const sgl_pixmap_t fallback = { .width=32, .height=32, .format=SGL_PIXMAP_FMT_RGB565, .bitmap.array=(const uint8_t *)card_data };");
                    string Card(string i) => root.Descendants("Screen").Descendants().Any(o => Kind(o) is ("Image" or "ImageExt") && A(o, "src") == i) ? "&" + i : "&fallback";
                    Init($"static const sgl_coverflow_card_t cards[] = {{ {string.Join(", ", items.Select(i => "{ .pixmap=" + Card(i) + ", .text=" + Literal(i) + " }"))} }};");
                    Init("(void)fallback;");
                    create = $"sgl_coverflow_create({parent}, cards, {items.Length})"; break;
                case "Launcher":
                    if(Lazy)Init($"sgl_obj_t *previous_{n}=sgl_screen_act();");
                    Init($"sgl_screen_load({w.Ancestors("Screen").Select(s => names[s]).First()});");
                    Init("static const sgl_launcher_attr_t config = { .icon_size=24, .grid_col=3, .grid_row=2 };");
                    create = "sgl_launcher_create(&config, &consolas14, NULL, 0, NULL)"; break;
            }
            Init($"{n} = {create};");
            if(Lazy&&kind=="Launcher")Init($"sgl_screen_load(previous_{n});");
            Init($"if (!{n}) return;");
            Init($"sgl_obj_set_pos({n}, {x}, {y});");
            Init($"sgl_obj_set_size({n}, {width}, {height});");
            switch (kind)
            {
                case "Checkbox": Set("font", font); Set("text", text); Set("text_color", color); Set("box_color", bg); Set("radius", radius); break;
                case "Dropdown":
                case "Roller":
                    TextTheme(true); Set("option_static", Literal(string.Join("\n", items)));
                    if (kind == "Dropdown") Set("visible_rows", Number(w, "rows", 3));
                    else if (w.Attribute("rows") != null) Init($"sgl_obj_set_height({n}, (sgl_font_get_height({font})+6)*{Number(w, "rows")});");
                    Set("radius", radius); break;
                case "Stepper":
                    TextTheme(); Set("range", $"{min}, {max}"); Set("step", Number(w, "step", 1)); Set("decimals", Number(w, "decimals")); Set("radius", radius); break;
                case "NumberKeyboard":
                case "Keyboard":
                    Set("text_font", font); Set("text_color", color); Set("color", bg); Set("radius", radius); break;
                case "TextEdit":
                    Init($"static char buffer[{Math.Max(128, Encoding.UTF8.GetByteCount(A(w, "text")) + 64)}];");
                    Set("text_buffer", "buffer, sizeof(buffer)"); TextTheme(true); Set("text", text); Set("radius", radius); break;
                case "Calendar": TextTheme(); Set("date", $"{Number(w, "year", 2026)}, {Number(w, "month", 1)}, {Number(w, "day", 1)}"); break;
                case "Box":
                case "ScrollView":
                    Set("bg_color", bg); Set("radius", radius);
                    if (kind == "ScrollView") Set("content_height", Number(w, "contentHeight", height * 2)); break;
                case "TabView":
                    TextTheme(); foreach (var item in items) Fn("add_tab", Literal(item)); break;
                case "ViewList":
                    TextTheme(); Set("radius", radius);
                    if(w.Attribute("rowHeight")!=null)Set("item_height", Number(w,"rowHeight"));
                    if(w.Attribute("selectedColor")!=null)Set("selected_color",Rgb(w,"selectedColor","#26556B"));
                    if(w.Attribute("itemCount")==null)Set("item_get_cb", "row_" + n);
                    Set("item_num", ExtraWidgets.ListLength(w));
                    if(w.Attribute("focusOrder")!=null)Init($"sgl_obj_set_editable({n});");
                    break;
                case "TextList":
                    TextTheme(true); Set("radius", radius); foreach (var item in items) Fn("add_item", Literal(item)); break;
                case "Table":
                    int cols = (int)Number(w, "columns", 2), rows = (items.Length + cols - 1) / cols;
                    Init($"static const char *const cells[] = {{ {string.Join(", ", items.Concat(Enumerable.Repeat("", cols * rows - items.Length)).Select(Literal))} }};");
                    TextTheme(); Set("row_num", rows); Set("col_num", cols); Set("row_height", Number(w, "rowHeight", 32)); Set("cells", "cells"); break;
                case "Menu": TextTheme(); Set("card_style", $"{bg}, {color}, 2"); break;
                case "Window":
                case "WinSlate":
                    Set("title_text", title); Set("title_font", font); Set("title_text_color", color); Set(kind == "Window" ? "color" : "body_color", bg);
                    if (kind == "Window") Set("radius", radius); break;
                case "Launcher":
                    // The bundled launcher destroys the active screen on application launch.
                    // Attach ordinary child buttons instead so generated page handles stay valid.
                    Set("label_color", color); Set("navigbar_color", bg);
                    for (int i = 0; i < items.Length; i++)
                    {
                        int colsCount = Math.Min(3, items.Length);
                        long dx = width / colsCount, dy = height / ((items.Length + colsCount - 1) / colsCount);
                        Init("{");
                        Init($"sgl_obj_t *tile = sgl_button_create({n});");
                        Init("if (!tile) return;");
                        Init($"sgl_obj_set_pos(tile, {i % colsCount * dx}, {i / colsCount * dy});");
                        Init($"sgl_obj_set_size(tile, {Math.Max(1, dx - 3)}, {Math.Max(1, dy - 3)});");
                        Init($"sgl_button_set_color(tile, {bg}); sgl_button_set_text_color(tile, {color});");
                        Init($"sgl_button_set_font(tile, &consolas14); sgl_button_set_text(tile, {Literal(items[i])});");
                        Init("sgl_obj_set_unclickable(tile);");
                        Init("}");
                    }
                    break;
                case "CoverFlow": Set("radius", radius); break;
                case "StatusBar":
                    Set("font", font); Set("bg_color", bg); Fn("add_left_slot", $"0, {text}"); Set("left_slot_color", $"0, {color}"); break;
                case "MessageBox":
                    Set("font", font); Set("title_text", title); Set("msg_text", text); Set("msg_text_color", color); Set("color", bg); Set("radius", radius); break;
                case "Toast":
                    TextTheme(); Set("text", text); Set("duration", Number(w, "duration", 2000)); Init($"sgl_toast_show({n});"); break;
                case "Spinner":
                    Set("color", color); Set("radius", $"{Math.Max(0, r - thickness)}, {r}"); Set("period", Number(w, "period", 1000)); Init($"sgl_spinner_start({n});"); break;
                case "Gauge":
                    TextTheme(); Set("arc_color", color); Set("scale_start_value", min); break;
                case "Bar": Set("track_color", bg); Set("fill_color", color); Set("radius", radius); break;
                case "Led": Set("radius", r); Set("off_color", bg); Set("on_color", color); break;
                case "Battery":
                    Set("bg_color", bg);
                    // A nonzero fill overrides all three native level colors.
                    if (w.Attribute("lowColor") == null && w.Attribute("mediumColor") == null && w.Attribute("highColor") == null)
                        Set("fill_color", color);
                    Set("font", font); Set("charging", Number(w, "charging")); break;
                case "Charge": Set("body_color", bg); Set("fill_color", color); Set("font", font); break;
                case "Scope":
                    Init($"static int16_t waveform[{width}];");
                    Set("bg_color", bg); Set("waveform_buffers", "waveform, 1"); Set("vrange", $"{min}, {max}"); Set("waveform_color", $"0, {color}");
                    if (w.Attribute("history") != null) foreach (var sample in A(w, "history").Split(',').TakeLast((int)width)) Fn("append_data", $"0, {short.Parse(sample, CultureInfo.InvariantCulture)}"); break;
                case "Spectrum":
                    Set("bar_color", color); Set("bar_number", values.Length); Set("peak_fall", 0);
                    for (int i = 0; i < values.Length; i++) Set("bar_value", $"{i}, {Math.Min(100, values[i])}"); break;
                case "BarChart":
                    Init($"static const int32_t bars[] = {{ {string.Join(", ", values)} }};");
                    Set("series_count", 1); Set("bg_color", bg); Set("series_y_array", $"0, bars, {values.Length}"); Set("series_color", $"0, {color}, 255"); break;
                case "PieChart":
                    Set("slice_count", values.Length);
                    for (int i = 0; i < values.Length; i++) Set("slice", $"{i}, {values[i]}, {(i == 0 ? color : $"sgl_rgb({70 + i * 91 % 160}, {110 + i * 57 % 130}, {220 - i * 41 % 110})")}, \"{i + 1}\""); break;
                case "AnalogClock":
                case "DigitalClock":
                    Set("font", font); Set("text_color", color); Set(kind == "AnalogClock" ? "bg_color" : "card_color", bg);
                    if (kind == "DigitalClock") Set("radius", radius);
                    Set("time", $"{Number(w, "hour", 12)}, {Number(w, "minute")}, {Number(w, "second")}"); break;
                case "Circle": case "Ball": Set("radius", r); Set("color", color); if (kind == "Ball") Set("bg_color", bg); break;
                case "Ring": Set("radius", $"{Math.Max(0, r - thickness)}, {r}"); Set("color", color); break;
                case "Polygon":
                    var points = A(w, "vertices", $"0,{height - 1};{width / 2},0;{width - 1},{height - 1}").Split(';').Select(s => s.Split(',')).ToArray();
                    for (int i = 0; i < 2; i++) Init($"static const int16_t p{i}[] = {{ {string.Join(", ", points.Select(p => short.Parse(p[i], CultureInfo.InvariantCulture)))} }};");
                    Set("vertex_coords", $"p0, p1, {points.Length}"); Set("fill_color", color); break;
                case "Curve": Set("color", color); Set("thickness", Number(w, "thickness", 2)); Set("quad", "0, 255, 128, 0, 255, 255"); break;
                case "Canvas": Set("painter_cb", "paint_" + n); break;
                case "RectExt": Set("color", bg); Set("radius", $"{Number(w, "radiusTL")}, {Number(w, "radiusTR")}, {Number(w, "radiusBL")}, {Number(w, "radiusBR")}"); break;
                case "LabelExt": TextTheme(); Set("text", text); Set("text_rotation", Number(w, "rotation")); break;
                case "ArcLabel": Set("orig_pos", $"{x}, {y}"); Set("orig_size", $"{width}, {height}"); Set("text_color", color); Set("font", font); Set("text", text); Set("angle", Number(w, "angle")); break;
                case "SlimLabel":
                    Init("static slimlabel_style_t style;");
                    Init($"style.font={font}; style.color={color}; style.alpha=255;");
                    Init($"((sgl_slimlabel_t *){n})->style=&style;");
                    Init($"((sgl_slimlabel_t *){n})->text=(char *){text};"); break;
                case "Span": Set("bg_color", bg); Fn("add_span", $"{text}, {font}, {color}"); break;
                case "TextLine": case "TextBox": TextTheme(true); Set("text", text); if (kind == "TextBox") Set("radius", radius); break;
                case "Icon": Set("icon", "&" + IconId(w)); break;
                case "ImageExt":
                case "Sprite":
                case "Gif":
                case "UnzipImage":
                    ExtraImage(w, api, n, src); break;
                case "GifDec":
                    AdvancedStyle(w); Set("frame_interval", Number(w, "interval", 100)); if (A(w, "path") != "") { Set("file", Literal(A(w, "path"))); Init($"sgl_gifdec_start({n});"); }
                    break;
                case "Avi":
                    Set("loop", Number(w, "loop", 1)); AviSource(w);
                    break;
                case "QRCode": Set("bg_color", bg); Set("cell_color", color); Set("text", text); break;
                case "Barcode": Set("font", font); Set("bg_color", bg); Set("bar_color", color); Set("text", text); break;
                case "FileBrowser":
                case "Explorer":
                case "FileDialog":
                    TextTheme(true); Set("root_text", Literal(A(w, "device", "Storage"))); break;
                default: throw new InvalidDataException("未知扩展控件 " + kind);
            }
            if (kind is not ("Gif" or "GifDec")) AdvancedStyle(w);
            if (w.Attribute("alpha") != null && !Studio.Dynamic(w,"alpha")) Set("alpha", Number(w, "alpha"));
            if (kind is "Stepper" or "Checkbox" or "Roller" or "Dropdown")
            {
                foreach (var (attr, prop) in new[] { ("buttonColor", "btn_color"), ("signColor", "sign_color"), ("checkColor", "check_color"), ("selectedColor", "selected_color"), ("borderColor", "border_color") })
                    if (w.Attribute(attr) != null) Set(prop, Rgb(w, attr, "#FFFFFF"));
                if (w.Attribute("borderWidth") != null)
                {
                    if (kind == "Stepper") Init($"sgl_obj_set_border_width({n}, {Number(w, "borderWidth")});");
                    else Set("border_width", Number(w, "borderWidth"));
                }
            }
            if (Bind(w) == "" && (kind!="ViewList"||w.Attribute("value")!=null||w.Attribute("focusOrder")!=null) && (ExtraWidgets.Numeric.Contains(kind) || ExtraWidgets.Boolean.Contains(kind))) ExtraUpdate(w, Number(w, "value").ToString(CultureInfo.InvariantCulture));
            if (Bind(w) != "" && !TwoWay(w) && ExtraWidgets.Writable.Contains(kind))
            {
                Init($"sgl_obj_set_unclickable({n});");
                Init($"sgl_obj_set_unmovable({n});");
            }
            Init("}");
        }

        void ExtraImage(XElement w, string api, string n, string src)
        {
            if (Kind(w) == "UnzipImage")
            {
                if (src == "")
                {
                    Init("static const uint8_t compressed[] = { 32, 128, 32, 128, 0, 255 };");
                    Init("static const sgl_unzip_img_pixmap_t sample = { .width=16, .height=16, .map=compressed };");
                }
                Init($"sgl_unzip_img_set_img({n}, &{(src == "" ? "sample" : src + "_unzip")});");
                return;
            }
            if (src == "")
            {
                Init("static const uint16_t pixels[] = { 65535, 65535, 32767, 32767 };");
                Init("static const sgl_pixmap_t sample = { .width=2, .height=2, .format=SGL_PIXMAP_FMT_RGB565, .bitmap.array=(const uint8_t *)pixels };");
                src = "sample";
            }
            if (Kind(w) == "Gif")
            {
                if (A(w, "src") == "") Init($"sgl_gif_set_frames({n}, sample.width, sample.height, 1, &sample);");
                else Init($"sgl_gif_set_frames({n}, {src}_frames[0].width, {src}_frames[0].height, {src}_frame_count, {src}_frames);");
                Init($"sgl_gif_set_frame_interval({n}, {Number(w, "interval", 100)});");
                AdvancedStyle(w); Init($"sgl_gif_start({n});");
                return;
            }
            Init($"sgl_{api}_set_pixmap({n}, &{src});");
            if (Kind(w) == "Sprite") Init($"sgl_obj_set_size({n}, {src}.width, {src}.height);");
            else
            {
                Init($"sgl_img_ext_set_rotation({n}, {Number(w, "rotation")});");
                if (Number(w, "scale", 100) != 100) Init($"sgl_img_ext_set_scale({n}, {Number(w, "scale")}/100.0f, {Number(w, "scale")}/100.0f);");
            }
        }
    }
}

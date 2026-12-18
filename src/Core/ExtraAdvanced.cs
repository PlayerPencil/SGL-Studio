using System.Xml.Linq;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        // A preview normally runs without user code. A test or trusted simulator can
        // opt into linking the same application callbacks as the embedded target.
        const string AppOnly = "#if !defined(SGL_STUDIO_PREVIEW) || defined(SGL_STUDIO_ENABLE_HOOKS)";

        void EmitExtraHooks()
        {
            var types = new Dictionary<string, string>(StringComparer.Ordinal);
            var adapters = new HashSet<string>(StringComparer.Ordinal);
            foreach (var w in widgets.Where(w => ExtraWidgets.Fields.ContainsKey(Kind(w))))
                foreach (var attr in w.Attributes().Where(a => a.Name.LocalName.StartsWith("on", StringComparison.Ordinal)))
                {
                    var fn = attr.Value;
                    var key = attr.Name.LocalName;
                    var (signature, parameter, arg) = key switch
                    {
                        "onStart" or "onReady" or "onComplete" => ("void", "", ""),
                        "onSelect" or "onConfirm" => ("const char *path", "[in] path 已选路径，仅在本次回调期间有效", "path"),
                        "onLoad" => ("int status", "[in] status 视频加载状态，0 表示成功，其他值为 SGL 错误码", "status"),
                        "onKey" => ("uint8_t code", "[in] code 键盘输出的原生按键码，范围 0 至 255", "code"),
                        _ => throw new InvalidDataException($"未知回调 {key}")
                    };
                    if (functions.Add(fn))
                    {
                        types.Add(fn, signature);
                        string comment = Doc($"处理 {fn} 回调", $"由 XML {key} 触发。在 SGL 线程中同步执行，请勿阻塞或递归刷新界面。", "无", parameter == "" ? [] : [parameter]);
                        H($"{comment}\nvoid {fn}({signature});");
                        var ignore = arg == "" ? "" : $"    (void){arg};\n";
                        hooks.AppendLine($"{comment}\nvoid {fn}({signature})\n{{\n{ignore}    /* TODO: 实现业务动作 */\n}}");
                    }
                    else if (types.GetValueOrDefault(fn, "void") != signature)
                        throw new InvalidDataException($"回调 {fn} 被用于不兼容的参数列表，请为 {key} 更换函数名");
                    if (key is not ("onStart" or "onReady" or "onComplete" or "onConfirm") || !adapters.Add(fn)) continue;
                    C(AppOnly);
                    if (key == "onConfirm")
                    {
                        Begin(Doc("转发文件选择结果", "在用户确认文件或目录时调用，路径由 SGL 管理。", "无",
                            "[in] dialog 文件对话框", "[in] path 所选路径，可能为空", "[in] data 保留上下文"),
                            $"static void ui_adapter_{fn}(sgl_obj_t *dialog, const char *path, void *data)", false);
                        Init("(void)dialog; (void)data;");
                        Init($"if (path) {fn}(path);");
                    }
                    else
                    {
                        Begin(Doc("转发媒体播放事件", "由 SGL 播放器在绘制过程中触发，业务代码不应重入绘制。", "无", "[in] obj 播放器实例"),
                            $"static void ui_adapter_{fn}(sgl_obj_t *obj)", false);
                        Init("(void)obj;");
                        Init($"{fn}();");
                    }
                    End();
                    C("#endif");
                }
        }

        void SelectionInput(XElement w)
        {
            var api = ExtraApi(w);
            var prefix = api.ToUpperInvariant();
            C(AppOnly);
            Init("if (type == SGL_EVENT_CLICKED) {");
            Init($"    char path[SGL_{prefix}_PATH_MAX_LEN + SGL_{prefix}_NAME_MAX_LEN + 1];");
            Init($"    if (sgl_{api}_get_selected_path({names[w]}, path, sizeof(path)) == SGL_FS_OK) {A(w, "onSelect")}(path);");
            Init("}");
            C("#endif");
        }

        void AdvancedStyle(XElement w)
        {
            var api = ExtraApi(w); var n = names[w]; var kind = Kind(w);
            void Set(string property, object val) => Init($"sgl_{api}_set_{property}({n}, {val});");
            void Color(string attr, string prop)
            {
                if (w.Attribute(attr) != null) Set(prop, Rgb(w, attr, "#FFFFFF"));
            }
            void Num(string attr, string prop)
            {
                if (w.Attribute(attr) != null) Set(prop, Number(w, attr));
            }
            void Border() { Color("borderColor", "border_color"); Num("borderWidth", "border_width"); }
            switch (kind)
            {
                case "Gauge":
                    Color("pointerColor", "pointer_color"); Color("scaleColor", "scale_color");
                    Color("hubColor", "hub_color"); Color("textColor", "text_color");
                    Num("arcWidth", "arc_width"); Num("pointerWidth", "pointer_width"); Num("scaleWidth", "scale_width");
                    Num("scaleLength", "scale_length"); Num("hubRadius", "hub_radiue");
                    Num("textInterval", "text_interval"); Num("warningValue", "scale_warning_value");
                    var start = Number(w, "startAngle", 210); var sweep = Number(w, "sweep", 300);
                    var angle = Number(w, "scaleAngle", Math.Max(1, (sweep + 10) / 20));
                    if (w.Attribute("startAngle") != null || w.Attribute("sweep") != null) Set("angle_range", $"{start}, {start + sweep}");
                    if (w.Attribute("scaleAngle") != null || w.Attribute("sweep") != null) Set("scale_angle", angle);
                    var span = Number(w, "max", 100) - Number(w, "min");
                    Set("scale_step_value", Number(w, "scaleStep", Math.Max(1, (span * angle + sweep / 2) / sweep)));
                    break;
                case "Battery":
                    Color("borderColor", "border_color"); Color("textColor", "text_color");
                    Color("lowColor", "low_color"); Color("mediumColor", "medium_color"); Color("highColor", "high_color");
                    Color("chargingColor", "charging_color"); Num("vertical", "vertical"); Num("cells", "cells");
                    break;
                case "Table":
                    Border(); Num("header", "header"); Num("zebra", "zebra"); Num("cellPadding", "cell_padding");
                    Color("headerColor", "header_color"); Color("lineColor", "line_color"); Num("lineWidth", "line_width");
                    Color("selectedColor", "selected_color"); Color("selectedTextColor", "selected_text_color"); if (w.Attribute("selectedRow") != null)
                    {
                        var row = Number(w, "selectedRow");
                        Set("selected_row", row);
                        // SGL calculates scroll from the clip area, which is invalid until the first draw.
                        // Before that draw use the known XML height, including the optional header.
                        var visibleHeight = Math.Max(1, Number(w, "height") - 2 * Number(w, "borderWidth", 1));
                        var offset = Math.Max(0, (row + 1) * Number(w, "rowHeight", 32) - visibleHeight);
                        Init($"((sgl_table_t *){n})->sc.offset = {offset};");
                    }
                    if (w.Attribute("columnWidths") != null)
                        foreach (var (i, width) in A(w, "columnWidths").Split(',').Index()) Set("column_width", $"{i}, {int.Parse(width, System.Globalization.CultureInfo.InvariantCulture)}");
                    if (w.Attribute("columnAlign") != null)
                        foreach (var (i, align) in A(w, "columnAlign").Split(',').Index()) Set("column_align", $"{i}, SGL_TABLE_ALIGN_{align.ToUpperInvariant()}");
                    break;
                case "NumberKeyboard":
                case "Keyboard":
                    Border(); Color("buttonColor", "btn_color"); Num("buttonRadius", "btn_radius");
                    Color("buttonBorderColor", "btn_border_color"); Num("buttonBorderWidth", "btn_border_width");
                    if (kind == "NumberKeyboard") Num("buttonMargin", "btn_margin");
                    break;
                case "Gif":
                case "GifDec":
                    Num("repeatCount", kind == "Gif" ? "repeat_count" : "loop_count");
                    if (kind == "Gif") Num("finishDelay", "finish_delay"); else Color("bg", "bg_color");
                    foreach (var (key, property) in new[] { ("onStart", "start_cb"), ("onReady", "ready_cb"), ("onComplete", "complete_cb") })
                        if (w.Attribute(key) != null) { C(AppOnly); Set(property, "ui_adapter_" + A(w, key)); C("#endif"); }
                    break;
                case "FileDialog":
                case "FileBrowser":
                case "Explorer":
                    Num("iconWidth", "icon_width");
                    if (kind == "FileDialog")
                    {
                        if (w.Attribute("onConfirm") != null) { C(AppOnly); Set("confirm_cb", $"ui_adapter_{A(w, "onConfirm")}, NULL"); C("#endif"); }
                    }
                    else
                    {
                        Border(); Num("radius", "radius"); Color("selectedColor", "selected_color"); Color("pathColor", "path_color");
                    }
                    break;
            }
        }

        void AviSource(XElement w)
        {
            var n = names[w];
            if (A(w, "path") == "") return;
            Init($"int load_result = sgl_avi_load_file({n}, {Literal(A(w, "path"))});");
            if (w.Attribute("onLoad") != null)
            {
                C(AppOnly); Init($"{A(w, "onLoad")}(load_result);"); C("#endif");
            }
            Init("if (load_result == SGL_AVI_OK) {");
            if (w.Attribute("fps") != null) Init($"    sgl_avi_set_fps({n}, {Number(w, "fps")});");
            Init($"    sgl_avi_play({n});");
            Init("}");
        }
    }
}

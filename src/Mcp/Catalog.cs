using System.Text.Json;

namespace SglMCP;

// The same descriptors drive tools/list and local validation. Unknown commands
// (including the transport handshake) must never be forwarded from stdin.
internal static class Catalog
{
    internal static string PipeName(string fallback) =>
        Guid.TryParseExact(Environment.GetEnvironmentVariable("SGL_STUDIO_TEST_PIPE"),"N",out var id)
        ? "SglStudio.Mcp.Test."+id.ToString("N") : fallback;

    private enum Kind { String, Integer, Scalar, Attributes }
    private sealed record Field(string Name, string Description, Kind Type = Kind.String, bool Optional = false);
    private sealed record Tool(string Name, string Description, Field[] Fields, bool Write = false,
        bool Session = false, bool Board = false, bool Local = false)
    {
        internal IEnumerable<Field> Inputs => Local ? Fields : Fields.Append(new Field("version",
            "project_inspect 返回的当前工程版本令牌，按原文传递。", Optional: !Write));
    }

    private static readonly Field Id = new("id", "控件标识，区分大小写。");
    private static readonly Field Screen = new("screen", "页面标识，区分大小写。");
    private static readonly Field Xml = new("xml", "完整的 SGL Studio Project XML。");
    private static readonly Field Port = new("port", "目标串口名称，例如 COM11。");
    private static readonly string[] Scalars = ["string", "integer", "boolean"];
    private static readonly Tool[] Tools =
    [
        new("component_catalog","读取当前工程组件、参数、分类、版本及内联实例位置。",[]),
        new("component_expand","校验工程并返回指定实例展开后的控件树，不修改工程。",[Screen,Id,new("xml","可选完整候选工程 XML",Optional:true)]),
        new("studio_overview","首次连接先读。返回版本、内置 Skill 入口、设计到交付流程和限制。",[], Local:true),
        new("skill_list","列出两套内置 Skill、参考文档、脚本和示例路径。无需桌面或文件权限。",[], Local:true),
        new("skill_read","读取内置 Skill 全文。默认读取操作手册，按 skill_list 的相对路径可读取章节、示例或对比图。",
            [new("skill","sgl-studio 或 sgl-studio-beautify",Optional:true),new("path","例如 references/tasks.md，默认 SKILL.md",Optional:true)], Local:true),
        new("widget_catalog","列出控件或查询指定控件的属性、绑定、事件和 XML 示例。",[new("widget","英文标签或中文名，例如 Switch",Optional:true)],Local:true),
        new("example_list","列出内置工程及其文件，包含澜光、任务调度、复用与美化案例。",[],Local:true),
        new("example_read","只读获取示例 XML 或配套资源，不切换活动工程。",[new("example","example_list 中的工程 ID 或中文名称"),new("path","默认 project.xml，可指定该工程下的配套文件",Optional:true)],Local:true),
        new("design_guide","美化前读取设计流程，指定控件可查外观配方与可合并属性。",[new("widget","英文标签或中文名，例如 Gauge",Optional:true)],Local:true),
        new("performance_capture","主动采集当前工程原生页面性能，按 25 次 40ms 虚拟步进。",[new("screen","页面标识，默认当前页",Optional:true)]),
        new("performance_board","只读采集指定串口 8 秒，115200 8N1。仅解析数值，不返回原始串口文本。",[new("port","已连接的 COM 端口，例如 COM12")],Board:true),
        new("performance_report", "读取性能面板当前工程最近一次原生采集或实板日志报告。仅返回已有快照，不执行采集或读文件。", []),
        new("project_inspect", "获取活动工程的版本令牌、页面及控件概况。修改前先调用本工具。", []),
        new("project_open", "读取桌面当前工程的完整 XML。", []),
        new("project_validate", "校验给定 XML，省略 xml 时校验当前工程。不会应用更改。", [Xml with { Optional = true }]),
        new("screen_create", "在当前工程新增页面。", [new("id","新页面的唯一标识。"), new("title","页面标题。",Optional:true), new("bg","背景颜色，例如 #0F1D30。",Optional:true)], Write:true),
        new("widget_add", "向指定页面添加单个 XML 控件。", [Screen,new("xml","一个控件的 XML 元素，不含 Project 或 Screen 外层。")], Write:true),
        new("widget_update", "按页面和控件标识修改属性。", [Screen,Id,new("attributes","属性名与新值组成的对象。",Kind.Attributes)], Write:true),
        new("xml_apply", "用指定 XML 更新当前工程，建议先调用 project_validate。", [Xml], Write:true),
        new("project_undo", "撤销当前工程的上一次编辑。", [], Write:true),
        new("project_redo", "重做上一次撤销的编辑。", [], Write:true),
        new("project_save", "保存当前工程到磁盘。", [], Write:true),
        new("screen_select", "在编辑器中选中指定页面。", [Screen], Session:true),
        new("variable_set", "在仿真中设置变量值。", [new("name","工程变量名。"),new("value","新值，按变量类型传递。",Kind.Scalar)], Session:true),
        new("simulation_click", "在仿真中点击指定控件。", [Id], Session:true),
        new("simulation_input", "向仿真控件输入整数并触发绑定。", [Id,new("value","有符号 32 位整数。",Kind.Integer)], Session:true),
        new("simulation_reset", "将仿真状态还原到工程初始值。", [], Session:true),
        new("preview_render", "渲染指定页面并返回 PNG，省略 screen 时使用当前页。", [Screen with { Optional = true }]),
        new("memory_analyze", "估算当前工程的 Flash、RAM 和显示缓冲占用。", []),
        new("code_generate", "按 Display.exportMode 导出完整源码包、仅引擎与通用接口或仅 UI，返回实际目录。无硬件驱动。", [], Write:true),
        new("build_verify", "验证当前工程能否通过原生构建。", []),
        new("board_status", "查询开发板及串口状态，可指定串口。", [Port with { Optional = true }], Board:true),
        new("board_build", "生成当前工程的目标板构建产物。", [], Write:true),
        new("board_flash", "将固件烧录到指定串口连接的实体开发板，会覆盖板上固件。仅在用户明确授权后调用。", [Port], Write:true, Board:true)
    ];

    private static readonly Dictionary<string,Tool> Index = Tools.ToDictionary(t=>t.Name,StringComparer.Ordinal);
    public static bool IsLocal(string name) => Index[name].Local;
    public static bool Contains(string name) => Index.ContainsKey(name);

    private static object Schema(Field field) => field.Type switch
    {
        Kind.Integer => new { type="integer", minimum=int.MinValue, maximum=int.MaxValue, description=field.Description },
        Kind.Scalar => new { type=Scalars, description=field.Description },
        Kind.Attributes => new { type="object", minProperties=1, additionalProperties=new {type=Scalars}, description=field.Description },
        _ => new { type="string", minLength=1, description=field.Description }
    };

    internal static readonly object[] Definitions = Tools.Select(t=>(object)new
    {
        name=t.Name, description=t.Description,
        inputSchema=new
        {
            type="object", additionalProperties=false,
            properties=t.Inputs.ToDictionary(f=>f.Name,Schema),
            required=t.Inputs.Where(f=>!f.Optional).Select(f=>f.Name).ToArray()
        },
        annotations=new { readOnlyHint=!t.Write && !t.Session, destructiveHint=t.Write, openWorldHint=t.Board }
    }).ToArray();

    private static bool Scalar(JsonElement value) => value.ValueKind is JsonValueKind.String or JsonValueKind.True or JsonValueKind.False ||
        value.ValueKind==JsonValueKind.Number && value.TryGetInt64(out _);

    internal static string? Validate(string name, JsonElement args)
    {
        var fields=Index[name].Inputs.ToDictionary(f=>f.Name);
        if(args.ValueKind!=JsonValueKind.Object)return "arguments 必须是对象。";
        foreach(var item in args.EnumerateObject())
        {
            if(!fields.Remove(item.Name,out var field))return $"未知或重复的参数 {item.Name}。";
            var value=item.Value;
            bool valid=field.Type switch
            {
                Kind.Integer => value.ValueKind==JsonValueKind.Number && value.TryGetInt32(out _),
                Kind.Scalar => Scalar(value),
                Kind.Attributes => value.ValueKind==JsonValueKind.Object && value.EnumerateObject().Any() &&
                    value.EnumerateObject().All(p=>!string.IsNullOrWhiteSpace(p.Name) && Scalar(p.Value)),
                _ => value.ValueKind==JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            };
            if(!valid)return $"参数 {field.Name} 无效。{field.Description}";
        }
        var missing=fields.Values.FirstOrDefault(f=>!f.Optional);
        return missing==null?null:$"缺少参数 {missing.Name}。{missing.Description}";
    }
}

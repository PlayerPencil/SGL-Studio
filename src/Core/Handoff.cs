using System.Text;
using System.Xml.Linq;
namespace SglStudio;

internal static class Handoff
{
    internal static void Write(XDocument doc,string dir)
    {
        var screens=doc.Root!.Element("Screens")!;
        var display=doc.Root.Element("Display")!;
        int depth=(int?)display.Attribute("colorDepth")??16,rotation=(int?)display.Attribute("rotation")??0;
        string fs=(string?)display.Attribute("filesystem")??"none";
        int width=(int)display.Attribute("width")!,height=(int)display.Attribute("height")!;
        int lines=(int?)display.Attribute("bufferLines")??Math.Min(10,height),count=(int?)display.Attribute("buffers")??1;
        string flush=(string?)display.Attribute("transfer")=="async565"
            ? "完整源码包依次包含 ui.h 和 port/studio_display.h。仅 UI 模式可用 firmware.py export 生成 integration/studio_display.h。单独提供后台帧，在初始化时调用 studio_display_configure 读取工程阈值及超时。在 flush_area 中调用 studio_display_flush，禁止再次调用 sgl_fbdev_flush_ready。换帧前先 studio_display_drain，确认没有 rejected 再提交。单缓冲同步等待，双缓冲可以重叠。异步硬件与缓存维护由板级代码提供。"
            : "完成传输后调用 sgl_fbdev_flush_ready()。";
        var text=new StringBuilder($"""
            # 界面移植说明

            本工程按 {((string?)display.Attribute("engine")=="studio"?"Studio 增强引擎（基于 SGL 867c908）":"官方 SGL 867c908")} 生成，显示尺寸 {(int)display.Attribute("width")!} × {(int)display.Attribute("height")!}，{depth} 位颜色。适用于已移植 SGL 的 C99 工程。

            1. 添加 ui.c、assets.c 和用到的 user/ui_events.c，包含当前目录及 SGL 的 source、source/include。源文件和执行字符集使用 UTF-8。不要定义 SGL_STUDIO_PREVIEW。
            2. 在目标工程注册 LCD、输入设备和时基，调用 sgl_init() 成功后调用 ui_init()，用 ui_is_ready() 确认初始化成功。页面策略见下方页面入口，按实际工程设置 SGL 堆和刷新缓冲区。
            3. 在 GUI 线程持续运行 sgl_task_handler()。业务线程或中断通过队列将数据交给 GUI 线程，再调用下表的写接口。输入会被限制在声明范围。读取接口可获取滑块和开关回写的值。
            4. 不要手改 ui.c、ui.h 或 assets.*。用户回调文件仅首次创建，后续新增 Call 时请按 ui.h 自行补函数。若使用外置图片或字形点阵，按下文准备 assets.bin。

            ## 显示、内存与文件系统

            {((string?)display.Attribute("exportMode")=="full"?"本包包含选定内核、配置、CMake 和 Keil/EIDE 文件清单。集成步骤见 PORTING.md。":"如需完整内核和可移植的 CMake 工程，请选择完整源码包。")}已有移植项目请合并配置，避免同时编译两份 SGL。
            - 显示色深 {depth} 位，旋转 {rotation}°，RGB565 字节交换 {((string?)display.Attribute("swap") is "true" or "1"?"开启":"关闭")}。工程坐标为旋转后的逻辑坐标。LCD 注册尺寸为 {(rotation is 90 or 270?height:width)} × {(rotation is 90 or 270?width:height)}。桌面预览使用逻辑方向，不模拟物理总线交换。
            - 每个缓冲 {lines} 行，共 {count} 个，需要 {width*lines*count*(depth/8)} 字节。驱动自行分配并注册缓冲。{flush}
            - SGL 堆 {(int?)display.Attribute("heap")??16384} 字节，外置字体预读缓存 {(int?)display.Attribute("cache")??1024} 字节。请根据真机峰值调整，仿真堆大小不代表 MCU 实际用量。
            - 文件系统 {fs}。{(fs=="none"?"未要求挂载存储。":$"初始化介质后调用 sgl_{fs}_register()，按所选后端的参数调用 sgl_fs_mount()。设备名和媒体路径必须与界面属性一致。")} 介质驱动、挂载及文件部署由板级工程提供。
            - ui.h 定义 UI_HAS_KEYS 时，在 GUI 线程调用 ui_input。EC11 每个消抖后的定位格发送一次 UI_KEY_RIGHT 或 UI_KEY_LEFT，按下和松开分别发送 UI_KEY_PRESS 和 UI_KEY_RELEASE。独立返回键发送 UI_KEY_BACK。不要再把同一动作送到 sgl_event_encoder_input。
            - ui.h 定义 UI_HAS_TICK 时，在 GUI 线程按实际经过的毫秒数调用 ui_tick(ms)。它不替代 sgl_tick_inc(ms)。

            ## 触摸输入

            {(display.Attributes().Any(a=>a.Name.LocalName is "touchTrigger" or "touchTolerance" or "touchReleaseMs") ? $"在 GUI 线程每 5–10 ms 调用 `ui_touch_input(x, y, down, now_ms)`，包含松手期间的空采样。时间来自单调毫秒时钟。不要再直接调用 sgl_event_pos_input 或在驱动叠加松手去抖。触摸容差 {(int?)display.Attribute("touchTolerance")??2} px，松手去抖 {(int?)display.Attribute("touchReleaseMs")??0} ms，导航策略 {(string?)display.Attribute("touchTrigger")??"event"}。仅单事件、单跳转动作的按钮参与导航覆盖。" : "沿用原有 SGL 触摸输入，未生成额外过滤器。")}

            ## 图片资源

            images.json 记录实际尺寸、格式及压缩大小。SGL 原生背景贴图按目标色深、原始数组导出，透明图片请使用 Image 控件。QOI 使用 SGL 行索引格式，并非标准 .qoi 文件。
            若全部资源为 internal，固件编入 assets.c 即可。使用 external 时，将 assets.bin 原样放在外部存储，偏移和别名见 assets.json。两种访问方式任选其一。
            - 可寻址外存可在编译 assets.c 时定义 UI_ASSET_BASE 为 assets.bin 的 4 字节对齐映射基址，不另占资源数组 RAM。
            - 非映射外存通过 assets.h 中的 ui_assets_load() 传入读取回调，在 ui_init() 前一次性读入。回调参数依次为文件字节偏移、目标指针、字节数。读取失败返回 false，应暂停初始化。此模式需为外部图片和字形点阵分配与编码数据等大的静态 RAM。

            字体配置请参照 fonts.json。当前工程使用的 CONFIG_SGL_FONT_COMPRESSED 建议值为 {(File.ReadAllText(Path.Combine(dir,"assets.c")).Contains("SGL_FONT_FMT_COMPRESSED")?1:0)}，使用压缩字形时必须在 SGL 全部编译单元中启用。字体点阵由官方 sgl_font_conv_cli 和 FreeType 生成。

            ## 变量接口

            |变量|类型|范围|初值|写入|读取|
            |---|---|---|---|---|---|
            """);
        text.AppendLine();
        foreach(var v in doc.Descendants("Variable"))
        {
            var name=(string)v.Attribute("name")!;
            string type=(string)v.Attribute("type")!;
            string range=v.Attribute("min")!=null?$"{(string?)v.Attribute("min")} … {(string?)v.Attribute("max")}":"见 ui.h";
            string value=((string?)v.Attribute("value")??"").Replace("|","\\|").Replace("\n"," ");
            string arg=type=="array"?"index, value":"value";
            text.AppendLine($"|{name}|{type}|{range}|{value}|ui_set_{name}({arg})|ui_get_{name}({(type=="array"?"index":"")})|");
        }
        text.AppendLine("\n## 页面入口\n");
        foreach(var s in screens.Elements("Screen"))text.AppendLine($"- ui_show_{s.Attribute("id")!.Value}()");
        if(File.ReadAllText(Path.Combine(dir,"ui.h")).Contains("#define UI_HAS_ROUTER")){
            text.AppendLine($"\n使用 ui_push_页面标识() 记录来源页，ui_back() 返回，ui_home() 清空历史并回首页。最多记录 {(int?)screens.Attribute("history")??4} 层，满后丢弃最早记录。ui_show_页面标识() 不入栈。");
            if(File.ReadAllText(Path.Combine(dir,"ui.h")).Contains("#define UI_HAS_PAGE_CACHE")){
                text.AppendLine($"按需加载，最多缓存 {(int?)screens.Attribute("cachePages")??0} 个非活动、非常驻页面。必须在 GUI 主循环调用 ui_tick(ms) 回收，不可在事件回调中执行。切换可能短时同时占用新旧页。ui_loaded_pages() 查询已分配页数，ui_page_load_failed() 查询加载失败。");
                foreach(var p in screens.Elements("Screen")){
                    bool pinned=((string?)p.Attribute("resident")??(screens.Attribute("cachePages")==null?"true":"false")) is "true" or "1";
                    text.AppendLine($"- {p.Attribute("id")!.Value} · {(pinned?"常驻":"按需")}");
                }
            }else text.AppendLine("所有页面常驻。");
            text.AppendLine("OnLeave 先于 OnEnter，进出页时不允许递归跳转。"+
                ((string?)screens.Attribute("schedule")=="active"?"离开页面后暂停其 XML 定时器和动画，返回时继续。":"仍在内存中的后台页面继续推进 XML 任务。"));
        }
        text.AppendLine("\n## 容量核对\n\nbudget.json 仅统计已知资源、部分静态数据、配置堆和显示缓冲。请用最终固件 MAP 核对实际 Flash、RAM 和栈余量。");
        if(File.Exists(Path.Combine(dir,"ui_events.template.txt")))text.AppendLine("现有 user/ui_events.c 保持不变。请对照 ui_events.template.txt 补齐新增回调。");
        var ui=File.ReadAllText(Path.Combine(dir,"ui.c"));
        var builtins=new[]{"consolas14","consolas23","consolas24","consolas32","song23"}.Where(f=>System.Text.RegularExpressions.Regex.IsMatch(ui,@"&"+f+@"\b"));
        foreach(var f in builtins)text.AppendLine($"\n启用内置字库 CONFIG_SGL_FONT_{f.ToUpperInvariant()}。");
        File.WriteAllText(Path.Combine(dir,"INTEGRATION.md"),text.ToString());
        var rows=new List<string>{"screen,widget,kind,variable,mode"};
        foreach(var w in screens.Descendants().Where(w=>w.Attribute("bind")!=null))
            rows.Add(string.Join(",",w.Ancestors("Screen").Single().Attribute("id")!.Value,w.Attribute("id")!.Value,w.Name.LocalName,w.Attribute("bind")!.Value,(string?)w.Attribute("mode")??"OneWay"));
        File.WriteAllLines(Path.Combine(dir,"bindings.csv"),rows);
    }
}

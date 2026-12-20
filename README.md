# SGL Studio

**独立第三方工具，与 SGL 官方项目无隶属关系。** [Windows x64 下载](https://github.com/PlayerPencil/SGL-Studio/releases/latest) · [v0.1.3 更新日志](CHANGELOG.md) · [电池卡片组件设计](docs/ComponentDesign.md)

## 开源增强内核

[内核源码](engine) · [MIT 许可](engine/LICENSE) · [与官方逐文件对比](engine/CHANGES.md) · [仅下载内核及通用移植接口](https://github.com/PlayerPencil/SGL-Studio/releases/download/v0.1.3/SGL-Studio-Engine-1.0.0-dev.4.zip)

Studio Engine 1.0.0-dev.4 基于官方 SGL 867c908。可以独立编译使用，保留官方内核兼容模式。内核的 MIT 许可范围见 engine 目录，其他第三方依赖沿用各自许可。

[新建工程](docs/NewProject.md) · [独立源码包与实板统计](docs/Portable.md) · [自定义组件](docs/ComponentStudio.md) · [内核接口](engine/README.md) · [性能与资源对照](docs/StudioEngine.md)

新工程支持 Studio 增强内核及官方 SGL。导出提供仅内核与移植接口、完整源码包、仅 UI 三种模式，不生成硬件驱动。纯内核包使用 generated-engine，完整包使用 generated-full。推荐先打开工程配置确认容量与所选内核。参考 tests/portable_bundle.py 实测独立构建与 Cortex-M3 链接预算。

增强内核完整包默认按引用裁剪控件源码，含自定义 Call 时保留完整控件集。各控件的预设、绑定和编译依赖见[控件库与按需导出验收](docs/WidgetLibrary.md)。

dev.4 的[44 项控件对照报告](docs/Widget44.md)记录了耗时、Flash、静态 RAM、堆峰值和原生事件测试。选中控件后可在属性面板绑定显隐或位置，添加动画或使用「点击播放」。支持不透明度联动的 33 类还可填写 0–255 或表达式，例如 {power * 3}，运行时自动限幅。


[性能测试版使用说明](docs/PerformanceRuntime.md) · [开发与实测报告](docs/PerformanceResults.md) · [逐项验收表](docs/PerformanceAcceptance.csv)

**SGL Studio 是独立开发的第三方工具，不是 [SGL](https://github.com/sgl-org/sgl) 官方项目。** SGL 图形库由上游项目维护。本仓库提供 Windows x64 可视化编辑器、工程示例和代码生成工具。

[下载 Windows x64 发行包](https://github.com/PlayerPencil/SGL-Studio/releases/latest) · [澜光微网工程](samples/Helio/project.xml) · [控件与输入说明](FEATURES.md)

从一块 800 × 480 的储能屏开始，你可以拖放仪表和曲线，把电量、功率和温度绑定到变量，在电脑上检查交互，再将生成的 C 代码接入自己的固件。

![SGL Studio 中的澜光微网工程](docs/Studio.png)

## 可以做什么

| 工作 | 使用方式 |
| --- | --- |
| 设计界面 | 在画布和 XML 间切换，用主题、样式和可复用组件统一多个页面。控件图鉴覆盖 69 类控件 |
| 连接数据 | 设置变量、绑定、事件和回写，模拟输入，观察多个控件如何联动 |
| 管理页面和任务 | 为常用页面设置常驻，其他页面按需创建、缓存或离页释放。设置定时任务离页暂停或后台继续 |
| 调试交互 | 用原生 SGL 仿真检查绘制，配置触摸容差、按下触发、松手去抖、按键与 EC11 焦点导航 |
| 控制资源 | 从 XML 自动提取字形，按字体设置灰度和压缩，评估显示缓冲和资源预算。最终 Flash、RAM 以目标固件的链接结果和运行实测为准 |
| 交付固件界面 | 生成界面、资源、绑定清单及集成说明。开发者在板级工程中接入显示、输入、时钟和业务数据 |
| 用 AI 协作 | 通过本地 MCP 检查工程、修改页面、验证和生成代码，随附操作与控件美化两套技能 |

## 第一次使用

1. 在 Releases 下载文件名以 `-win-x64.zip` 结尾的附件，完整解压到独立的可写目录。双击 `SglStudio.exe`，保留旁边的 `app` 和 `示例` 目录。
2. 打开「示例 → 澜光微网 → 澜光微网.sglproj」，用工程菜单的「工程另存为」保存自己的副本。工程文件使用 XML 格式，也可打开已有的 `project.xml`。
3. 在「设计」中选中控件查看绑定，切到「仿真」试着切页和调整变量。点击「生成 C」，按照输出目录里的 `INTEGRATION.md` 集成。
4. 首次启动会为当前 Windows 用户注册可用的 `.sglproj` 工程图标和双击打开方式。可在工程菜单「工程文件关联」关闭，普通 XML 的关联保持原样。

## 版本更新

便携版启动后会联网检查本仓库最新正式 Release，也可以从工程菜单选择「检查更新」。确认后自动下载并核对 GitHub 提供的 SHA-256，正常关闭工作台后替换启动器和 `app` 并重启。离线时可以继续编辑。更新前请关闭其他实例与 MCP 客户端。

旧程序保留在安装目录的隐藏文件夹 `.sgl-ready-*/previous`。如需回退，关闭软件后将其中的启动器和 app 复制到独立目录运行。更新保留顶层「示例」和自建工程，新版内置示例位于 `app/samples`。请勿把个人文件保存在 `app` 内。下文的命令行、技能及工具路径均以发行包的 `app` 为基准。

源码构建请使用 `git clone --recurse-submodules https://github.com/PlayerPencil/SGL-Studio.git`。在 Windows x64 上安装 .NET 10 SDK、PowerShell 7 和 MinGW-w64（含 g++ 与 windres）、CMake 3.18+ 和 tar.exe，进入仓库执行 `pwsh -File ./release.ps1 -Version 0.1.3` 可生成便携目录、ZIP 和 SHA-256 文件。每次打包请使用新版本号或新输出目录。

## 让 AI 使用工作台

v0.1.1 的桌面 MCP 提供 29 个工具。点击底栏 MCP 复制配置，连接 `app/SglMCP.exe`，升级后请重新启动客户端的 MCP 服务以刷新工具清单。首次连接会返回两套技能的入口和调用说明。客户端是否自动执行取决于其实现，无需在客户端另装 Skill。可直接对 AI 说「先用 studio_overview 和 skill_read 阅读操作手册，再查澜光微网示例，暂不修改工程」。

7 个资料工具可以离线读取桥接程序内置的操作手册、美化配方、控件元数据和示例。支持 MCP Resources 和 Prompts 的客户端也可直接浏览资料或选择引导。详见[参数和调用示例](skills/sgl-studio/references/mcp.md)。只有桌面和板级操作需要连接正在运行的工作台。

维护控件目录时修改 `src/App/web/widgets.js` 后运行 `node tools/mcp-catalog.cjs` 更新快照，使用 `node tools/mcp-catalog.cjs --check` 检查一致性。增删技能文件时同步维护 `src/Mcp/Mcp.csproj` 内嵌清单。打包后可用 `python tests/knowledge.py 发行目录/app/SglMCP.exe` 逐项核对。

发行包内置 [sgl-studio 操作技能](skills/sgl-studio/SKILL.md)。可直接告诉 AI「请先读软件目录中 app/skills/sgl-studio/SKILL.md，核对当前工程后再按我的要求操作」。如果客户端未自动发现本地技能，直接指定文件路径即可。桌面联动另需连接下文的 MCP。技能和演示工程随发行包提供，无须修改全局技能目录。

需要美化设备界面时请先读 [控件美化技能](skills/sgl-studio-beautify/SKILL.md)，再查 [69 类控件配方](skills/sgl-studio-beautify/references/recipes.md)和[15 页原生前后对照](skills/sgl-studio-beautify/references/proof.md)。可用工作台直接打开 [深海青实验室](skills/sgl-studio-beautify/assets/Atelier/project.xml)。

优先浏览[特色功能与页面调度](skills/sgl-studio/references/features.md)、[任务与复用教程](skills/sgl-studio/references/tasks.md)和[控件查询](skills/sgl-studio/references/widgets.md)。在 app 目录执行 `py skills/sgl-studio/scripts/verify.py tasks` 可离线验证离页暂停、后台继续与组件独立绑定。该辅助脚本需 Python 3.10 以上。

## 启动

面向 SGL 的中文界面设计器。解压整个发行包到可写目录，双击 SglStudio.exe。已包含 .NET 10 桌面运行时。工作台需要 Microsoft Edge WebView2 Runtime，若未安装请从 [Microsoft 下载页](https://developer.microsoft.com/microsoft-edge/webview2/) 安装 Evergreen Runtime。新建、编辑、仿真变量、生成 C 均不需要 ARM 工具链。v0.1.3 Windows x64 发行包自带 TinyCC 和四套预编译 SGL 引擎。工作台、CLI 和 MCP 原生仿真离线可用，不需要安装 CMake、GCC、Ninja 或修改 PowerShell 策略。仅在可信工程上运行原生仿真。开发版保留 CMake 构建路径。

储能示例的最新 RAM、Flash、原生刷新开销及缓冲行数选择见[缓冲优化实测](docs/Buffers.md)。

请先阅读[六控件前后对比、页面缓存与 RAM 实测](docs/Modern.md)、[增强控件、调度与 MCU 容量说明](docs/StudioFlow.md)和[逐控件资源表](docs/widget-cost.csv)。工程菜单有十个示例。打开「电池组件设计」，双击卡片可编辑模板，详见[组件设计与工程主题](docs/ComponentDesign.md)。另见[EC11 与按键接入说明](FEATURES.md)和[增强前的 69 类控件对照基线](docs/SGL-69.html)。

## 堆与显示缓冲推荐

在「工程 → MCU 容量与用量」选择 Flash / RAM 预设，或手动填写两项容量。仅对可信工程运行。也可以点击「分析堆峰值并推荐」。确认方案后点击「应用推荐配置」，再保存工程、重新生成并编译。已有的页面常驻、缓存和显示缓冲块数保持不变。结果来自独立的 32 位原生进程，不需要 ARM 工具链。仅从源码运行时需先用 release.ps1 构建完整工具包。

命令行使用 `sglc.exe profile samples/Helio/project.xml` 输出 JSON。可读取每次切页后的当前堆用量、累计峰值、推荐余量和不满足预算的原因。未填写容量仍可测量，应用前需填写容量。详见[两款示例的 RAM 和刷新验证](docs/MemoryAdvisor.md)。

## 触摸输入

右侧「工程 → 触摸输入」可选择电容屏推荐配置，也可单独调整。内置「澜光微网 · 触摸」示例使用以下参数。示例中的采样与故障模拟由板端业务程序驱动，桌面上可以手工修改变量。

~~~xml
<Display width="800" height="480" touchTolerance="10" touchTrigger="press" touchReleaseMs="40"/>
~~~

- touchTolerance 为 2 至 64 像素。以首次落点为圆心，未超出容差时不发送移动事件，超出后连续传递拖动。容差过大会让滑块开始拖动较晚。
- touchTrigger 的 event 保留控件声明，press 在按下时跳转，click 在松手形成短按时跳转。仅覆盖具有单个 pressed 或 clicked 事件且唯一动作是 Navigate、Push、Home 或 Back 的 Button。普通按钮、开关、带业务动作的按钮和键盘不需要改事件。
- touchReleaseMs 为 0 至 200 毫秒，0 表示立即松手。连续空采样达到设定时间才确认松手。空档后相距至少 64 像素的新落点可直接开始下一次操作。过大的去抖时间会合并快速连点，也会影响短按与长按的区分。
- 未配置的旧工程不生成过滤器。设置任一项后，未指定的值按 2、event、0 处理。导出时写入 hardware.json 及 ui.h。检测 UI_HAS_TOUCH 后，在 GUI 线程以单调毫秒时间调用 ui_touch_input(x,y,down,now_ms)，每 5–10 ms 采样一次，包括松手后的空报告。不要再重复调用 sgl_event_pos_input。常规仿真按事件验证逻辑，原生仿真运行生成的触摸处理。
- 运行 tests/touch.ps1 -Cli 发行目录/sglc.exe 可检查范围、兼容性、导航与原生手势。tests/web.ps1 另检查工程面板保存和恢复默认。

## 桌面和前端结构

- src/App/Window.cs 使用 WinForms 承载 WebView2。菜单、页面、控件、图层、资源、变量、属性、代码和仿真均由本地 web 目录实现。仅工程文件选择和关闭确认等系统操作使用 Windows 对话框。
- src/App/web 使用所提供的 Panel Studio 源码 d0cb06d 中的布局、样式表、图标和标志。shell.js 调用离线 CodeMirror 5（许可证见 web/cm/LICENSE）。surface.js 绘制画布、缩略图和交互区域，inspector.js 管理表单，native.js 显示本地 SGL 渲染帧。
- src/App/Workspace.cs 通过 WebView2 消息桥提供工程读写、撤销重做、代码生成和仿真。只加载映射到本地 web 目录的工作台，无需启动 Web 服务器或安装 Python。修改网页后重新运行 publish.ps1 以同步发行目录。
- 编辑器使用 SGL XML 工程，不直接读写 Panel Studio 的 .tjcp 文件。保留 SGL 的变量绑定、原生仿真和生成 C 功能，未提供通用串口终端、宏库或通信协议编辑器。

## 第一次使用

1. 默认工程 Volt 包含运行概览、电芯信息和参数设置。左上角工程菜单可另存为项目目录下的 project.xml，避免在原示例上保存。不同工程请放在各自目录，生成物均写入 XML 同级的 generated。
2. 在“设计”中从左侧选择页面，打开控件库拖入控件。选中控件后可拖动位置、用右下角调整大小，在属性中设置变量和读写模式。Ctrl+D 复制，Ctrl+Z 撤销，Ctrl+S 保存。选择左侧“变量”或“资源”，在同一工作台搜索并选中条目，在右侧编辑属性或跳转到引用控件。按 Enter 或“应用修改”提交，按 Esc 放弃字段修改。切换条目或保存会提交有效修改，错误时保留输入。导入或替换文件时会打开文件选择器。
3. “代码”提供 XML 以及生成的 C/H 预览。Ctrl+空格补全，Ctrl+F 查找，Ctrl+Enter 应用 XML。代码工具栏可切换自动换行和字号。未改动工程与关联文件时复用 C 预览，正式导出始终重新生成。以 XML 为工程源文件。外部页面和组件先在原文件中修改或展开成单文件再编辑。
4. “仿真”或 F5 进入 网页交互预览。点屏内“参数设置”，拖动“电量模拟”到 42%，再点“返回概览”，环形电量和数字同步变化。改变 power 会追加功率曲线采样。仿真值不写回工程初值。切换模式会重建仿真。
5. 点“原生仿真”会在本机编译生成的 C 与锁定版 SGL，独立进程接收鼠标输入。核对真实渲染请以原生仿真和客户实屏为准。网页字体度量、曲线填充、圆角等细节可能不同。预览不执行用户 C 业务回调。
6. 点“生成 C”，将 generated 内的代码、资源和说明交给客户。只需单片机侧集成，与 PC 端设计器解耦。

## 客户如何集成

- 对照生成的 INTEGRATION.md、bindings.csv、ui.h，添加 ui.c、assets.c 和需要的 user/ui_events.c。以 SGL [867c908](https://github.com/sgl-org/sgl/tree/867c908100a5cb1ed5bffb6f469765086c75b298) 为基准，发行包 third_party/sgl 保留核心源码及 MIT 许可。请确保图形库配置与工程一致。
- 由客户完成屏幕、输入设备、时基、缓冲和 SGL 初始化。之后调用 ui_init() 并检查 ui_is_ready()。在 GUI 任务内持续调用 sgl_task_handler()，用 ui_set_soc(42) 更新示例，ui_get_soc() 可读取用户输入。请在 GUI 线程操作界面。
- 自定义业务回调用 Event 内的 Call 声明。新生成的 C/H 文件注明“由 SGL Studio 自动生成”。生成器首次创建 user/ui_events.c 后不会覆盖。新增函数时请对照 ui.h 补上实现。其他生成文件每次导出会更新。不要从生成代码反向修改布局。
- assets.c 默认内嵌资源，外置项需映射或加载。assets.bin 和 assets.json 提供去重后的图片及字形数据、字节偏移和校验值，使用外部 Flash 需客户接入读取接口。图片按尺寸和编码设置转换，支持透明格式、RLE 和 RGB565 QOI。字体支持系统字体或本地 TTF/OTF，按文本、格式串、动态数字和 charset 生成 1、2 或 4 位点阵子集。发布前请选用具备嵌入授权的字体。示例使用 Windows 本机微软雅黑和 Consolas。
- 支持 8、16、24、32 位色深。默认页面常驻，指定 cachePages 或 resident 可按需创建并回收。大型项目需按实际 SGL 版本、字体、堆、屏幕和链接结果评估。内存分析命令给出部分静态开销。可选的 CMake、Keil、EIDE 源文件清单与 GNU MAP 分析见 [工具说明](tools/README.md)。通用工程需客户提供板级驱动与下载流程，桌面 MCP 提供下文限定的澜光板级支持。

## 字库取模

点击“资源”，选中字体，在右侧单独设置灰度与压缩方式。保留 fontconv 文件夹，转换器已随软件发布，无需另装 FreeType。工程中的旧字体声明默认使用 4bpp 和 auto。

~~~xml
<Font id="cn" src="system:Microsoft YaHei" size="16" bpp="4" compression="auto" charset="故障报警"/>
<Font id="num" src="system:Microsoft YaHei" size="34" bpp="2" compression="rle"/>
<Font id="small" src="system:Microsoft YaHei" size="14" bpp="1" compression="none"/>
~~~

- bpp 为 1、2、4，分别提供黑白、4 级灰度、16 级灰度。compression 为 none、auto 或 rle。1bpp 只用原始点阵，显式指定 rle 会报错。
- auto 逐字体比较原始和 RLE 字节数，包括解码保护字节。仅点阵变小时压缩，不计整个工程共享的解码函数成本。项目特别小时请对比实际 MAP 文件。
- 生成时先展开组件与样式，逐字体对静态文本、格式串字面字符、charset 去重，数值绑定自动补数字，负数范围补负号。未引用且无补充字符的字体省略。业务代码自行设置的文字请写入 charset。导入文件使用字体文件自身的字重，字体集合取第一款。系统字体可选择常规或粗体。
- 生成目录的 fonts.json 与代码页显示各字体的字形数、灰度和点阵占用。使用 RLE 时，请在客户工程配置 CONFIG_SGL_FONT_COMPRESSED 为 1，重新编译 SGL。原生仿真与 tools/firmware.py 已适配。检查灰度效果请使用原生仿真，网页设计画布使用桌面字体。
- 官方转换器源版本及许可见 fontconv/README.md（源码工程内为 third_party/fontconv/README.md）。Portions of this software are copyright © 2026 The FreeType Project (https://freetype.org). All rights reserved.

## XML 数据绑定

~~~xml
<Project name="电量">
  <Display width="480" height="272" colorDepth="16"/>
  <Variables>
    <Variable name="soc" type="uint8" value="85" min="0" max="100"/>
  </Variables>
  <Screens startup="home">
    <Screen id="home" bg="#101A29">
      <Label id="percent" x="140" y="24" width="200" height="50" bind="soc" format="%u%%"/>
      <Progress id="bar" x="60" y="94" width="360" height="14" bind="soc"/>
      <Slider id="adjust" x="60" y="134" width="360" height="32" bind="soc" mode="TwoWay"/>
      <Button id="add" x="160" y="194" width="160" height="52" text="+5">
        <Event type="clicked"><Increment variable="soc" value="5"/></Event>
      </Button>
    </Screen>
  </Screens>
</Project>
~~~

| 用途 | 语法和限制 |
|---|---|
| 变量 | bool、uint8、uint16、int32、string 和 array。整数初值必须在范围内。运行时写入超限会饱和。变量名和对象 id 使用英文字母开头的 C 标识符 |
| 单向绑定 | bind 默认 OneWay。Label、Progress、Arc、Chart、Slider、Switch 等可订阅。一个变量可跨页面绑定多个控件 |
| 双向绑定 | Slider 绑定数值，Switch 绑定 bool，另支持复选框、步进器、选项卡、下拉框、滚轮与数字键盘。显式设置 mode="TwoWay"。SGL 滑块使用 0 到 100 的整数刻度映射 min 和 max，较大范围会量化 |
| 格式 | Label 使用一个 %d 或 %u 表示十进制，%% 表示百分号。两者都按变量实际符号显示 |
| 动作 | 控件 Event 支持 21 种原生事件标识和双向输入 valueChanged。可顺序放置 Set、Increment、Toggle、Navigate、Push、Back、Home、Call、Show、Hide、Start、Stop |
| 控件 | 见 samples/WidgetGallery 的 69 类控件。容器内子控件坐标相对父级 |
| 圆弧 | startAngle 以右侧为 0 度，顺时针方向。sweep 为扫角，thickness 为厚度 |
| 曲线 | points 设置 2 至 1024 个点，history 可用逗号分隔的整数预置历史。绑定值变化时推进一次。示例历史为演示数据 |
| 布局 | Screen 或容器可设置 layout="row"、"column" 或 "grid"，支持 padding、gap、columns。自动布局会在展开时覆盖子项坐标 |
| 复用 | 见 samples/Components。Styles 定义共享属性，控件显式属性优先。Component 的 View 含单个根控件，属性通过 ${参数名} 代入。外部 XML 路径均相对主工程目录 |
| 校验 | schemas/sgl.xsd 负责文档结构，Core 进一步检查范围、变量、页面、事件以及资源引用。请只打开可信的工程和资源 |

## 命令行和自动化

在发行包的 app 目录打开 PowerShell。命令行 simulate 按传入顺序执行模拟操作。render 将页面与变量最终值交给原生 SGL 截图，无法重放完整触摸或历史曲线。

~~~powershell
$p = "samples/Volt/project.xml"
./sglc.exe check $p
./sglc.exe expand $p --output flat.xml
./sglc.exe simulate $p --click navsettings --input socSlider=42 --click back
./sglc.exe generate $p --output generated
./sglc.exe render $p --set soc=42 --output preview.png
./sglc.exe analyze $p
./sglc.exe mcp $p
~~~

## 桌面 MCP 自动化

首次打开 SGL Studio 默认开启 MCP。底栏点击「MCP 等待连接」可以关闭接口、复制客户端配置、查看最近 30 条活动。手动关闭后下次启动仍关闭。设置保存在当前用户 LocalAppData 下的 SglStudio/mcp.disabled。仅一个窗口可以提供接口。切换工程时请先核对窗口，另一窗口需要先关闭原接口再开启。

1. 打开目标工程。将「复制配置」得到的 JSON 合并到可信客户端，或选择 stdio，命令填写app 目录中 SglMCP.exe 的绝对路径，参数留空。移动安装目录后请刷新路径。
2. 保持桌面运行。工具列表可离线读取，第一次实际调用才连接。底栏已连接表示最近 60 秒内收到请求。进程通过当前 Windows 用户的命名管道通信。同用户程序能操作当前工程，使用不可信程序前请关掉接口。
3. 先调用 project_inspect 核对 path、screen 和 version。传入最新 version 进行工程写入、保存、撤销、重做、导出或板级构建与烧录。版本冲突后重新读取再决定是否修改。XML 草稿、未提交表单、拖拽、手动仿真或原生仿真期间请先完成操作。工程修改同步画布，只有 project_save 才保存 XML。新工程先在桌面另存为，外部文件资源先从桌面导入。

| 用途 | 桌面工具 |
| --- | --- |
| 检查当前工程、读取 XML、校验 | project_inspect、project_open、project_validate |
| 选页、新建、增改控件、应用 XML | screen_select、screen_create、widget_add、widget_update、xml_apply |
| 历史与保存 | project_undo、project_redo、project_save |
| 仿真与双向绑定 | variable_set、simulation_click、simulation_input、simulation_reset |
| 原生 PNG、预算、生成到 generated、原生构建 | preview_render、memory_analyze、code_generate、build_verify |
| 串口状态、板级编译、确认后烧录 | board_status、board_build、board_flash |

可让助手在澜光案例中选中 home，点击 nav_control，将 set_level 滑块输入 76，检查 level 并渲染 control，最后 simulation_reset。MCP 仿真默认暂停计时，用户接管仿真后请退出再继续。内存预算仅计生成器已知数据，固件占用以目标编译日志为准。

板级工具只支持已校验的 EA4313-S3 800 × 480 工程 ui/Helio/project.xml，内置示例副本仅用于桌面工具。board_status 省略 port 可枚举端口，指定 COM11 则以 115200 读取约 4 秒。板级构建要求先保存，安装当前用户 PlatformIO，并通过板级源码和配置指纹检查。使用临时目录编译 helio，返回固件大小、SHA256 和日志，完成后清理。board_flash 需要明确授权和 90 秒内桌面确认，默认选否，覆盖所选串口设备固件。不会自动识别目标板身份，确认前请核对串口。板级代码变更后需要重新审查指纹。

在未开启其他 MCP 工作台时，可运行以下回归。普通模式在副本上修改，板级模式只读取 COM11 并编译。

~~~powershell
python tests/mcp.py dist/SglStudio.exe tests/build/mcp
python tests/mcp.py dist/SglStudio.exe tests/build/board --board "D:/your-board/ui/Helio/project.xml"
~~~

### 独立命令行模式

旧版 CLI MCP 使用标准输入输出，每个进程绑定一个工程。客户端 command 填 sglc.exe 的绝对路径，args 为 ["mcp","工程 XML 绝对路径"]。提供 project_open、project_validate、screen_create、widget_add、widget_update、xml_apply、variable_set、simulation_click、simulation_input、preview_render、memory_analyze、code_generate、build_verify。编辑仅改变进程内副本，使用 project_open 取回 XML。code_generate 写入工程下 generated。仅对可信项目启用本地自动化。Python 3.10+ 示例见 sdk/sgl_studio.py，无第三方依赖。

## 从源码构建

在 Windows x64 安装 .NET 10 SDK，准备好 Git 子模块以及上文原生仿真依赖。无需使用官方设计器。首次构建通过 NuGet 自动还原 Microsoft.Web.WebView2 1.0.3537.50。发行包附 WebView2 的 LICENSE 和 NOTICE。开发版未经代码签名。便携发行包从 GitHub Releases 检查更新，确认后下载并校验 SHA-256。

~~~powershell
git submodule update --init
dotnet build SglStudio.slnx
./publish.ps1
pwsh -File tests/integration.ps1
pwsh -File tests/gauges.ps1
pwsh -File tests/fonts.ps1 -Cli dist/sglc.exe
python -X utf8 -B tests/sdk.py dist/sglc.exe
pwsh -File tests/features.ps1 -Cli dist/sglc.exe
pwsh -File tests/extra-widgets.ps1
pwsh -File native/test-images.ps1 -Cli dist/sglc.exe
pwsh -File tests/web.ps1 -App dist/SglStudio.exe
~~~

上述测试覆盖 XML 校验、变量同步、原生触摸、页面导航、生成保护、圆弧及曲线像素、MCP、图片与布局。未在特定 MCU 或实屏验收。

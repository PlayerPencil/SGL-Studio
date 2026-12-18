# 生成 C、资源预算、输入和板级验证

## 交付到哪一步

用户只要 UI 代码时，提供可再编辑的源工程与依赖、生成文件、集成说明和验证结果。没有目标芯片也能完成这些。要比 Flash 或做驱动时才需要明确板型、工具链与链接配置。板级工具当前只提供一份经审核的 EA4313-S3 配置。其他板可导出通用 C 后在客户工程集成。

## 1. 生成并检查文件

保存正确 XML 版本，在工作台点「生成 C」，或用 code_generate，或在终端执行 sglc.exe generate。重新交付时用独立输出目录，避免上次工程遗留文件干扰；复用已有目录时先保护客户写的回调。按实际内容逐项核对。

| 文件 | 作用 |
|---|---|
| ui.c、ui.h | 页面创建、事件、绑定、输入和配置宏。以本次头文件决定可调用接口 |
| assets.c、assets.h | 生成的图形与字形数据及访问接口，按工程实际输出加入 |
| INTEGRATION.md、bindings.csv | 该工程的移植步骤、变量类型、读写映射 |
| hardware.json、budget.json | 目标配置和已知数据预算 |
| fonts.json、images.json、assets.json | 字体、图片及资源清单，用于核对压缩和外置项 |
| assets.bin | 按资源清单部署外部数据，不要和已内嵌的相同字节重复计费 |
| user/ui_events.c、ui_events.template.txt | 按需生成的业务回调文件与参考模板。已有用户实现受保护，新增声明要自行补齐 |

修改布局应改 XML 并重新生成。生成源文件采用工具标识，勿手改生成物、把客户业务写入会被重建的文件或擅加公司署名。交付可编辑源工程时核对 src 引用是否在另一台电脑可解析。

## 2. 接入已有固件

1. 阅读该次 INTEGRATION.md 和 ui.h，确认基线 SGL 版本和色深。随包源位于 third_party/sgl/source。已有引擎时合并配置，避免重复链接。使用 UTF-8 和 C99，客户工程不定义 SGL_STUDIO_PREVIEW。
2. 依据 hardware.json 配置实际显示、旋转、字节交换、缓冲、堆及文件系统。rotation 可选 0、90、180、270，swap 仅适用于 16 位。逻辑方向、物理扫描方向和触摸坐标变换要一起检查。
3. 客户完成 LCD、输入、时基和传输回调。注册显示设备、初始化 SGL 后调用 ui_init()，检查 ui_is_ready()。传输完成时按接口通知 sgl_fbdev_flush_ready()。连续扫描 RGB 屏的帧同步和换帧由板级驱动实现。
4. 维护 sgl_tick_inc(ms) 时间与 sgl_task_handler()。若 UI_HAS_TICK 存在，GUI 线程按实际经过的正毫秒调用 ui_tick(ms)，包括缓存回收。不能只运行引擎时基就期待 XML 任务前进。不要在中断里创建页面、调 GUI 或做大块分配。
5. 业务线程通过队列把数据带到 GUI 线程，再调生成的 ui_set_*。澜光示例可调用 ui_set_level(76)，再读 ui_get_level()。不同工程的名字、类型和数组接口以 ui.h 为准。Call 声明的业务由客户补实现。需要持久化时还要检验重启恢复。
6. 若需要工程清单，在发行目录执行 `py .\tools\firmware.py export "实际生成目录"`，先确认 Python 3.10+、CMake 与锁定源码可用。命令重建 integration，核对 sgl_config.h、keil-eide-sources.txt、keil-eide-includes.txt 或 CMake 接入说明。细节见软件目录 tools/README.md。

### 外置资源、文件系统和媒体

storage="external" 需按清单将数据放到预期地址。使用 UI_ASSET_BASE 映射或按生成接口 ui_assets_load 加载；后者可能一次读入所有外置项，需要预留 RAM。字体预读 cache 与页面 cachePages 无关。filesystem 可用 none、ramfs、fatfs、littlefs、kvfs，声明不等于已经挂载。GifDec 和 UnzipImage 要求 16 位，Avi 要求 16 或 24 位。设备路径要在实机核对。

Gif、GifDec 可声明 onStart、onReady、onComplete，Avi 使用 onLoad，文件控件 FileBrowser、Explorer 用 onSelect，FileDialog 用 onConfirm，Keyboard、NumberKeyboard 用 onKey。回调参数分别为无参数、int 状态、路径指针、按键码等，核对 ui.h。路径指针只在回调期间有效。桌面原生预览不会执行客户的真实硬件回调。

## 3. 容量和性能怎么回答

工程 → MCU 容量与用量填写 flashKiB、ramKiB，单位 KiB，1 KiB=1024 B。范围各为 1 至 1048576。填写后只改变预算，不改芯片、链接器和设备驱动。未配置容量时预算中的 0 不能当作设备零容量。

| 口径 | 注意事项 |
|---|---|
| 磁盘源码 | C 数组以十六进制文本、分隔符等保存，文件大小无法推算固件 Flash |
| 字库和图片 | 查看 fonts.json、images.json、assets.json，关注去重、存储位置、字形和索引 |
| 工程预算 | budget.json 的 assetBytes、externalBytes、staticBytes、chartBytes、textBytes、heapBytes、bufferBytes。不要把已包含在 staticBytes 里的明细重复相加 |
| 目标链接 | 用同一芯片、工具链、链接脚本和优化设置比较 MAP 与编译输出。常见简单裸机工程 Flash 看 text+data，静态 RAM 看 data+bss；多存储区按实际段映射核对 |
| 运行峰值 | 加入栈、驱动、动态分配、解码暂存、帧缓冲及切页峰值，已静态分配的堆或缓冲避免重复计算。PSRAM 和片内 RAM 单列 |

800×480 RGB565 每像素 2 B，整帧 768000 B 即 750 KiB。10 行单缓冲 800×10×2=16000 B 即 15.625 KiB，双缓冲 32000 B。8 行单缓冲 12800 B，较 10 行节省 3200 B，整屏块数由 48 变为 60。驱动另配的全屏帧和 DMA 缓冲也要单列。减少行数可能增加传输次数，不能承诺刷新更快。

优化顺序建议按实测大项选择。先看重复资源和未用字符，再试单字体灰度及压缩；按实际量程和点数优化图表；按最长 UTF-8 文本和符号设置字符串容量；按访问频率配常驻与缓存；最后调堆和行缓冲。每次只改一个因素，保留前后截图、MAP、切换耗时和峰值。数据预算的差额不等于实际节省的 Flash。参考 docs/Buffers.md、docs/Modern.md 和 docs/widget-cost.csv 时注明这些是指定配置的历史测量。

## 4. EC11 与独立按键

在 PowerLab 选「原生仿真」。用滚轮或方向键获得焦点，左右切换。步进器上回车进入编辑，右键将 45.0 调到 46.0，再回车或退格退出，已写回数值不会因退格撤销。复选框回车切换，下拉框回车展开、左右选择、回车收起。Esc 退出原生窗口。

设计中选控件 → 旋钮与按键 → focusOrder。支持 Button、Switch、Checkbox、Slider、Stepper、Roller、Dropdown。同一页面取互不重复的 1 至 16383，建议 10、20、30 留空档。隐藏、禁用和跨页情况要实际测试。复制后检查顺序，未填写的控件不会加入。某些控件有独立焦点组，混用时要协调。

检测 UI_HAS_KEYS 后，GUI 线程用 ui_input。顺时针一格发 UI_KEY_RIGHT，逆时针一格发 UI_KEY_LEFT，上下键用 UI_KEY_UP 或 UI_KEY_DOWN。确认按下和释放分别用 UI_KEY_PRESS、UI_KEY_RELEASE，返回用 UI_KEY_BACK。编码器每格与脉冲数由板级换算。不要把同一次动作又送给 sgl_event_encoder_input。原生键盘通过只能证明焦点逻辑，EC11 电气消抖和步进方向还要在实物核对。

## 5. 触摸输入

「工程 → 触摸输入」可选电容屏推荐。澜光实际配置为 touchTolerance="10"、touchTrigger="press"、touchReleaseMs="40"。不同屏幕从观察到的问题调参。

- 容差 2 至 64 像素，以首次落点为中心。小抖动不发移动，大了会让滑块拖动起步变迟。
- event 保留声明，press 按下跳转，click 短按松开跳转。仅覆盖只有一个 pressed 或 clicked 事件且唯一动作是 Navigate、Push、Back 或 Home 的 Button。开关、附带业务动作的按钮不随之改触发方式。
- 松手去抖 0 至 200 ms。连续空报告达到时间才确认松手。设置过长容易合并快速连点。三项都没有时旧工程不生成过滤器；只设部分时其余默认 2、event、0。
- 检查 UI_HAS_TOUCH，GUI 线程周期调用 ui_touch_input(x,y,down,now_ms)，now_ms 是单调累计毫秒，区别于 ui_tick 的增量。通常每 5 至 10 ms 采样一次，包括松手后的空报告。同一触摸不要再调用 sgl_event_pos_input。
- 单击「过温注入」切换两次时，分开记录原始接触、过滤后边沿、控件回写和业务事件，先检查是否双路上报或 TwoWay 加 Toggle。切页黄闪需要额外排查 LCD 连续扫描、VSYNC、传输和换帧，不能直接归因于触摸或页面调度。

## 6. EA4313-S3 实机流程

桌面必须打开已核验板级项目内 ui/Helio/project.xml，不能拿同名内置示例替代。板型 EA4313-S3 800×480，PlatformIO 环境 helio。校验会检查固定的板级源码和配置指纹，变更后先审核再更新支持，不绕过检查。不要要求客户端运行任意项目脚本。

1. project_inspect 核实 path、dirty、version。未保存时先弄清变更归属。board_status 不传 port 可枚举可用端口，确认哪一个是目标。COM11 是历史实例，实际按本机为准。
2. 已明确目标时，board_status 指定 port，以 115200 读取约 4 秒。received=false 只是没收到文字。检查串口占用、接线、固件是否输出。不要把端口存在当成目标身份已确认。
3. 已保存且磁盘一致时，board_build 传当前 version，在临时目录生成并编译。记录 environment、firmwareBytes、sha256、log，flashed 应为 false。该操作完成后清理临时目录，不会自动交付永久 bin。需要交付 bin 时另用客户已授权的工程构建流程。
4. 仅在用户明确要求并授权覆盖目标设备时才使用 board_flash，同时提供真实 port 和最新 version。桌面默认「否」，需用户在 90 秒内自行确认，不能代点或代替用户授权。端口变更、身份不清、用户取消、出现超时都停止自动重试。不要无故更改板上原固件。
5. 重新核对启动串口、首页、切页、中文和滑块。建议连续往返 10 次，观察整屏闪色、横移和漏触；在保护诊断短按与按住各验证一次，确认一次操作只改变一次。实际业务系统的故障注入和输出切换可能影响设备，只有在明确授权的安全测试环境下操作。仅有串口时如实说明无法确认肉眼观感。

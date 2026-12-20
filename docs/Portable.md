# Studio 可移植源码与性能采集

## 生成

在工程设置中选择内核和生成模式。新建工程默认使用 Studio 增强引擎和完整源码包。旧工程缺省使用官方 867c908 和仅 UI。所有模式均由客户提供板级接口，不生成 BSP、芯片驱动、引脚、启动、分区表、下载器或板级工程。

| Display 的 exportMode | 默认目录 | 内容 |
| --- | --- | --- |
| engine | generated-engine | 仅所选内核、配置、许可、移植接口、构建清单，适合先移植后设计 |
| full | generated-full | 上述内容及 ui.c、ui.h、工程资源、按需生成的业务回调、资源预算 |
| ui | generated | 原有 UI 与资源，用于已有匹配内核的客户工程 |

界面、页面管理、任务和数据绑定仍合并生成在 ui.c。完整包不用 Python 或网络。CMake 可独立生成静态库，也可作为子目录链接 sgl_studio_ui。Keil 和 EIDE 按两份清单添加文件。无需编译目录外的文件。配置和头文件必须与所选内核同版，切换时全量重编。链接器请打开未用节回收。已有内核项目使用 ui 模式时，应检查引擎版本及配置，特别注意默认字体、色深与对象结构。不要混用不同模式的产物。

```xml
<Display width="320" height="240" colorDepth="16" engine="studio" exportMode="engine"
         strategy="compact" flashKiB="128" ramKiB="32" heap="8192" bufferLines="4" buffers="1"/>
```

```powershell
sglc generate project.xml
cmake -S generated-engine -B build
cmake --build build
```

port/sgl_port.h 只在调用时注册由应用提供的显示描述符，校验行缓冲和提交回调，再初始化引擎。客户提供缓冲、输入和经过的毫秒数。单次刷块完成后归还缓冲，异步传输不能提前归还。移植说明见包内 PORTING.md。开启 async565 可获得后台帧复制接口。板上 DMA、缓存维护和实际换帧由客户负责。外部字体、文件系统和媒体需提供对应资源及回调。

manifest.json 列出所选内核、编译单元和受管理文件哈希。用户在 port 新增的文件和 user 下的业务回调不会被清空。若受管理模板已修改，将停止覆盖并提示手动合并。请把业务逻辑放在自己的文件内，勿改 ui.c、assets.c 等生成文件。切换模式不会清空旧目录，交付以当前清单为准。

## 性能采集

在底部性能面板点击「采集当前页」运行选定内核的 32 位原生仿真。已有报告可导入、保存。PC 端虚拟步进不代表目标硬件 FPS。Web 设计预览仍为网页绘制，请以原生或硬件为准。

「采集实板」在 Windows 以 115200、8N1 读取指定 COM 端口约 8 秒。现有 EBike 固件可直接上报 ROLL、EBike、SYNC、DMA、LAT。通用项目可选择包含 port/studio_metrics.h，由客户将 STUDIO_METRICS_FORMAT 和 STUDIO_METRICS_ARGS(m) 交给自己的输出函数。每个时间窗口输出一整行，使用实际窗口时长，按窗口重置计数。未使用时不分配统计结构或输出缓冲。输入示例

```text
STUDIO ms=1000 scans=35 frames=25 pixels=384000 heap=6244 draw_us=200000 wait_us=100000 max_us=11000
```

上例表示每秒扫描 35 次、提交 25 帧，每帧平均绘制 8 ms、等待 4 ms。heap 是窗口结束时 SGL 的已用堆字节数。计数由客户在 GUI 任务汇总。不要混合两种协议。客户端占用串口时应先退出串口助手。打开某些串口适配器可能触发自动复位。

MCP 的 performance_capture 接受可选 screen，performance_board 需要具体 port，performance_report 查询缓存。串口只返回数值统计。性能面板的串口采集不向开发板下发指令，不包含烧录。原有专用 board_build、board_flash 功能不适用于增强内核。

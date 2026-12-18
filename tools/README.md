# 固件工程导出与内存分析

在 SglStudio 根目录执行。需要 Python 3.10 以上版本，导出还需 CMake 3.18 以上版本及锁定的 SGL 源码。工具调用 SGL 自带的构建清单，请使用可信的源码目录。

## 生成移植文件

先用设计器或 sglc 导出 C 文件。将下方的 generated 替换为实际生成目录。

```powershell
python -B tools/firmware.py export generated --lines 10 --buffers 1 --heap 16384
```

脚本重建 generated/integration 下的移植文件，保留用户事件代码。每次修改 XML、重新生成资源或更换 SGL 后应重新导出。可用 --sgl-source 指定含 sgl.h 和 build.cmake 的 source 目录。

- CMake 工程可在自身 project() 之后使用下列命令，firmware 是已有目标名。生成库包含 SGL 和生成的界面，避免重复链接另一份 SGL。移动目录时可传递 -DSGL_STUDIO_SOURCE=实际路径。
- Keil 或 EIDE 依据 keil-eide-sources.txt 添加源文件，按 keil-eide-includes.txt 顺序配置包含目录。相对路径以 integration 为基准。清单排除桌面文件系统适配器，包含上游控件源码。请开启未使用节移除，按需继续裁剪。无需定义 SGL_STUDIO_PREVIEW。
- 已经移植 SGL 的工程可只加入 ui.c、存在的 assets.c 和 user/ui_events.c，将 sgl_config.h 的配置合并进原工程，确保所有编译单元使用同一份配置。工具不会修改原 IDE 工程。
- sgl_config.h 开启生成界面实际引用的内置字体，禁用启动图和小字表，默认使用 RGB565。默认 16 KiB SGL 堆只是起始建议。调用 sgl_fbdev_register() 和 sgl_init() 后调用 ui_init()，检查 ui_is_ready()。保持时基、任务和输入处理，业务变量通过 ui_set_* 在界面线程更新。
- UI_BUFFER_LINES 和 UI_BUFFER_COUNT 供板级代码分配缓冲时使用，需自行接入显示驱动。budget.json 仅合计预期帧缓冲、SGL 堆和绑定文本数组，未统计其他静态数据、栈和外设开销。真实 MAP 已含的缓冲和堆不要重复相加。

```cmake
add_subdirectory(generated/integration)
target_link_libraries(firmware PRIVATE sgl_studio_ui)
```

## GNU ld MAP

链接时加入 `-Wl,-Map=firmware.map`。提供链接脚本 MEMORY 表中的实际区域名称。多个区域用逗号分隔。

```powershell
python -B tools/firmware.py map firmware.map --flash FLASH --ram RAM,CCMRAM
```

输出 JSON，flashBytes 和 ramBytes 分别统计各区间并集。已初始化数据的 VMA 计入 RAM，LMA 计入 Flash。忽略常见调试段及 BSS、NOINIT、堆栈等无加载内容段的伪 LMA。extentBytes 包括从区域起始到最后一个分配地址之间的空隙，tailBytes 是尾部空间。选中区域越界返回 2，输入或构建失败返回 1。

只支持英文 GNU ld 带 MEMORY 表的 MAP，使用第 1 列起始的输出段名。区域外地址列在 unclassified，需要核对。特殊命名的 NOLOAD、自定义段和绝对定位可能需要对照 ELF 节标志。MAP 反映链接布局，不能推断运行时堆栈峰值。

## 回归测试

```powershell
python -B tools/test_firmware.py
./tools/test-arm.ps1 -Generated generated
```

第二条需要 Ninja 和 arm-none-eabi-gcc、arm-none-eabi-size。脚本以默认参数重建移植文件，并用 Cortex-M3 指令集构建静态库、执行链接、输出 tools/build/ui.map 与 ui.elf、核对 MAP 和 GNU size 的统计。

**链接测试产物不可烧录。** link-test.ld 使用示例地址空间，未配置启动代码、真实芯片、显示缓冲与驱动。以 BatteryMonitor 为例，GNU Arm 10.3.1 在本次验证时得到 text 68038、data 16、bss 16992 字节。界面及所保留的核心函数共占 Flash 68054、静态 RAM 17008 字节。800 像素宽、RGB565、单缓冲 10 行还需 16000 字节。更换编译器、资源或目标工程后以重新链接的数据为准。

## 显示与外部资源

```xml
<Display width="480" height="272" colorDepth="16" rotation="90" swap="true"
         heap="32768" bufferLines="10" buffers="2" cache="1024" filesystem="ramfs"/>
```

导出后 hardware.json 保存配置。执行 `python tools/firmware.py export generated` 可直接读取该配置，命令行 --heap、--lines、--buffers 显式指定时优先。旋转 90° 或 270° 时注册设备的物理宽高与工程逻辑宽高互换。仅 16 位显示允许 swap。cache 对应 CONFIG_SGL_FLASH_FONT_CACHE_SIZE，仅对 SGL 自带 Flash 字体读取路径生效。文件系统选项为 none、ramfs、kvfs、fatfs、littlefs。输出 UI_FILESYSTEM_* 宏供板级代码使用，介质初始化、后端注册、设备挂载和路径规划请参照生成的 INTEGRATION.md。

图片资源的 format 支持 auto、RGB332、RGB565、RGB888、ARGB2222、ARGB4444、ARGB8888 和仅限 ImageExt 的 ARGB8565。auto 对含透明通道的图片选择 ARGB8888，否则选择 RGB565。compression 支持 none、rle、qoi、auto。qoi 只用于 RGB565，宽不超过 240 像素，行索引表不超过 1024 字节。Sprite 强制 ARGB4444，背景贴图使用显示原生格式，ImageExt 和背景贴图采用未压缩数组。实际结果见 images.json。

Font 和 Image 均可设置 storage="external"。有内存映射时，将 assets.bin 置于 4 字节对齐的位置并定义 UI_ASSET_BASE。无映射时实现同步读取回调，在 ui_init() 前调用 ui_assets_load()，完整加载所有外置项到静态 RAM。字体索引表保留在固件中。Windows 仿真自动编入外置项，不依赖真实外设。此机制不会自动挂载文件系统或模拟总线时序。

# SGL Studio Engine

**基于 [SGL 官方提交 867c908](https://github.com/sgl-org/sgl/tree/867c908100a5cb1ed5bffb6f469765086c75b298) 的第三方增强内核**，由 PlayerPencil 独立维护。本分支对应 **1.0.0-dev.4**，随 SGL Studio v0.1.3 发布，沿用 [MIT 许可](LICENSE) 并保留上游作者声明。

[逐文件修改清单](CHANGES.md) · [下载与官方基线的补丁](https://github.com/PlayerPencil/SGL-Studio/releases/download/v0.1.3/SGL-Studio-Engine-867c908-dev.4.patch) · [下载含 CMake、配置和通用移植接口的源码包](https://github.com/PlayerPencil/SGL-Studio/releases/download/v0.1.3/SGL-Studio-Engine-1.0.0-dev.4.zip)

## 在官方版本上改了什么？

以仪表盘为例。传感器连续上报相同读数时，部分控件现在可以跳过重绘。进度条从 50% 变到 51% 时，符合条件的控件只刷新填充边界附近的变化列。这样既减少 CPU 绘制工作，也能减少支持局部传输的屏幕需要接收的像素。连续扫描的 RGB 屏仍按原时序读帧。

对比双方的内核源码、配置模板和许可证，忽略空白差异后，共**修改 58 个文件，新增 2 个头文件**。下表列出主要变化，点击模块名可直接查看实现。

| 模块 | 官方 867c908 的行为 | Studio 增强版的改动与边界 |
| --- | --- | --- |
| [脏区收集与合并](source/core/sgl_core.c) | 遍历对象树收集需要刷新的区域 | 用 16 项队列跟踪活动页直属叶节点。队列溢出、对象释放等情况回退到全树扫描。另可按传输启动成本调整矩形合并策略。 |
| [进度条](source/widgets/progress/sgl_progress.c) | 设置数值后标记整个控件重绘 | 布局稳定、直角无边框且位于活动页直属层时，只刷新新旧填充边界之间的列。圆角、嵌套等情况保留完整刷新。 |
| [滑块](source/widgets/slider/sgl_slider.c) | 设置数值后标记整个控件重绘 | 满足局部刷新条件时，按新旧滑块位置和中间轨道计算刷新范围，支持横向和纵向。 |
| [电池](source/widgets/battery/sgl_battery.c) | 电量变化会触发控件刷新 | 关闭百分比显示后，如果亮格数与配色区间都没变，只更新内部电量。跨格或切换告警色时仍重绘。 |
| [绘制与混色](source/draw) | 使用上游软件绘制路径 | RGB565 下跳过全透明像素，直接写入不透明像素。部分操作可使用桌面 SSE2、可选 ESP32-S3 向量指令或板级同步行加速接口。 |
| [列表](source/widgets/viewlist/sgl_viewlist.c)、[文件浏览器](source/widgets/filebrowser/sgl_filebrowser.c)与[曲线](source/widgets/curve/sgl_curve.c) | 按原有预取容量和蒙版范围分配空间 | 小数据集限制预取数量，曲线按当前绘制分块申请临时蒙版。实际节省量取决于数据量和分块大小。 |
| [动画节流](source/include/sgl_cfgfix.h) | 按原有控件节拍绘制 | Menu、Spinner、Charge 等可减少装饰性中间帧。对动画时序有严格要求时可将 SGL_STUDIO_AMBIENT_MS 设为 0。 |

**新增的两个接口需要应用主动调用。** [sgl_studio_pace.h](source/include/sgl_studio_pace.h) 累积不足一帧的时间，避免把 30 Hz 固定取整为 33 ms。[sgl_studio_reel.h](source/include/sgl_studio_reel.h) 让 RGB565 数字滚轮复用相邻行、跳过与后台帧一致的行。缓存由调用方提供。

## 实测效果与代价

下表来自 Win64 原生 RGB565 仿真，每项交替更新 100 次，记录累计耗时。各行标明对照版本，不能直接换算为单片机帧率。

| 场景 | 对照版本 | 累计耗时 | 耗时变化 |
| --- | --- | ---: | ---: |
| Progress，48 ↔ 85 | 官方 → dev.3 | 1.674 → 0.619 ms | −63.0% |
| Slider，50 ↔ 51 | dev.3 → dev.4 | 3.128 → 0.350 ms | −88.8% |
| Battery，50 ↔ 51，亮格数相同 | dev.3 → dev.4 | 2.962 → 0.031 ms | −99.0% |
| Battery，50 ↔ 56，亮格数变化 | dev.3 → dev.4 | 2.983 → 2.904 ms | −2.6% |

电池测试使用固定颜色的 10 格控件且不显示百分比。两组数据的差别体现了跳过相同画面的收益。进度条测试中，每步平均提交像素从 6,480 降到 2,394。

**资源取舍**　早期 Cortex-M3 空页对照中，脏对象队列增加 72 B 静态 RAM。dev.4 与 dev.3 的 44 个单控件工程对比中，静态 RAM 均未变化，Flash 有 37 项增加、6 项降低、1 项持平。请按目标配置查看链接结果。

[官方与 dev.3 对照](https://github.com/PlayerPencil/SGL-Studio/blob/v0.1.3/docs/WidgetReview.md) · [dev.3 与 dev.4 对照](https://github.com/PlayerPencil/SGL-Studio/blob/v0.1.3/docs/Widget44.md) · [ESP32-S3 实板记录（dev.2）](https://github.com/PlayerPencil/SGL-Studio/blob/v0.1.3/docs/EngineS3.md)

## 如何接入已有工程

1. 已有官方工程可直接替换内核源码，或在干净的 867c908 副本上应用发布页提供的补丁。两种方式任选其一。此分支已包含改动，请勿再次运行 enhance.py。
2. 新工程可下载上方独立源码包，从 PORTING.md 开始接入。LCD、触摸、DMA 完成通知和缓存一致性由板级代码负责。
3. XML、组件设计、页面调度代码生成和 MCP 由 [SGL Studio 主项目](https://github.com/PlayerPencil/SGL-Studio) 提供。手写 C 可以单独使用本内核。

## 编译与配置

编译时以本目录作为 SGL_ROOT。工程配置头的目录排在 source 和 source/include 之前。官方头文件与增强对象文件严禁交叉链接，修改配置后清理并重编所有引用 SGL 的翻译单元，尤其是 Menu、Spinner、Charge 的结构布局可能变化。使用全局编译定义或在 sgl_config.h 中设置以下开关。

| 配置项 | 默认 | 作用及边界 |
|---|---:|---|
| SGL_STUDIO_QUEUE | 1 | 16 个活动页直属叶节点的脏对象队列。遇到容器、释放、溢出等情况回退全树扫描。Cortex-M3 静态 RAM 增加 72 B。 |
| SGL_STUDIO_MERGE_COST | 0 | 0 到 65535，按像素折算传输启动成本。未测量总线时保留 0。 |
| SGL_STUDIO_AMBIENT_MS | 40 | 0 关闭。1 到 500 限制装饰动画中间帧，Menu 上限为 40，Charge 追赶目标电量不节流。 |
| SGL_STUDIO_SKIP_SAME | 1 | 相同尺寸、坐标及部分标量属性重复赋值跳过重绘。修改同地址图片内容时仍应明确调用资源刷新或 sgl_obj_set_dirty，不以重复写属性代替失效通知。 |
| SGL_STUDIO_FAST_ALPHA | 1 | RGB565 跳过 ARGB4444 透明像素的读改写，不透明像素直接覆盖。未压缩字体也优化全透明和不透明像素。 |
| SGL_STUDIO_SIMD | 1 | 仅编译器声明 __SSE2__ 且 RGB565 时加速 16 像素起的纯色混合，8 像素向量批次，尾部标量。其他条件回退标量，TinyCC 显式置 0。 |
| SGL_STUDIO_ACCEL_MIN | 128 | RGB565 同步行加速启动阈值，单位像素。 |

## 同步绘制与异步传输

板级头文件可以定义函数式宏 SGL_STUDIO_FILL565(dst,n,color)、SGL_STUDIO_COPY565(dst,n,src)、SGL_STUDIO_BLEND565(dst,n,color,alpha)。dst 和 src 指向 n 个 RGB565 像素，color 是 uint16_t，alpha 是 0 至 255 的覆盖系数。返回真必须表示已经完成全部操作并归还所有缓冲，返回假必须保证完全没有副作用。后端自行检查地址、重叠、对齐及缓存。混色结果应与 sgl_color_mixer 逐像素一致。不定义宏时不产生对应后端调用。异步 DMA 提交和归还应放在显示端，不能在这些同步宏内仅启动 DMA 就返回成功。

配套测试见[早期内核验证记录](https://github.com/PlayerPencil/SGL-Studio/blob/v0.1.3/docs/StudioEngine.md)。

## dev.2 可选加速与动画调度

- 单色数字滚轮见 source/include/sgl_studio_reel.h。RGB565 下用 sgl_studio_reel_build 对只读 ARGB4444 图集一次建表，返回零时保留常规图像绘制。将宽×高×2 字节的背景用 sgl_studio_reel_pack 打包，恢复一行背景到独占行缓冲后调用 sgl_studio_reel_row。旧索引必须对应正在写入的后台帧。首次绘制、切页、遮盖变化、改色或更换背景时传 UINT16_MAX。各实例可共享索引，内核不分配缓存。
- 演示时钟见 source/include/sgl_studio_pace.h。每条时间线提供一个清零的 uint32_t credit，GUI 循环按实际经过时间调用 sgl_studio_pace_ms(&credit, dt_ms, 30)，返回 1 才前进一帧。长阻塞后限制追赶，不改变 SGL 时基或调度其他任务的频率。
- ESP32-S3 的 RGB565 向量填充和贴图复制由编译宏 SGL_STUDIO_ESP32S3_SIMD=1 显式启用，须同时开启 SGL_STUDIO_SIMD 并使用支持 S3 扩展指令且保护向量上下文的工具链和运行环境。其他目标保持默认关闭。对齐条件不满足或行太短时使用标量。半透明混合使用整数路径。
- 脏区合并支持无额外面积的相邻区域。队列满时选择额外像素最少的区域合并。无需额外静态数组。
- Studio 导出增强内核时包含两个头文件。使用加速需要应用调用相应接口，旧工程的动画节拍不自动修改。硬件 GDMA、LCD 扫描和缓存写回仍由移植端负责。

## dev.3 进度条局部刷新

默认开启 SGL_STUDIO_SKIP_SAME 时，活动页直属、布局已稳定的直角无边框 Progress 叶节点按新旧填充边界间的列刷新。首次绘制、已有未处理的整控件更新、圆角、边框、嵌套和自定义绘制走完整刷新。未分配额外缓存。数值变化仍同步写回，量化到同一列时无需提交像素。开发板 R4 实测版本为 dev.2，不包含这项更新。

## dev.4 控件更新

开启 SGL_STUDIO_SKIP_SAME 时，原生 Slider 在活动页直属、几何稳定且无子控件时按新旧滑块的覆盖范围更新。Battery 在不显示百分比且亮格数和配色区间均不变时只更新数值。自定义绘制仍需主动声明自己的脏区。ViewList 与 FileBrowser 按非空数据集限制预取容量，Curve 蒙版按当前分块申请。Box 的滚动条采用整数截断，在浮点舍入边界可能相差一个像素。

这些改动未增加控件结构体字段。Flash 变化取决于具体模块和链接器裁剪。应用使用自定义 Canvas 绘图时，仅共享绘制路径生效，原生同名控件的专项改动不会自动作用于自定义绘制。

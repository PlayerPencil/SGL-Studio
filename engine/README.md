# SGL Studio Engine

版本 1.0.0-dev.4 由 Studio 独立维护，源自 [SGL 867c908](https://github.com/sgl-org/sgl/tree/867c908100a5cb1ed5bffb6f469765086c75b298)。本目录保留原始 MIT 许可和作者声明，新增文件头中的版权信息仅适用于 Studio 修改。本项目与上游官方发布独立。不要对本目录再次运行 enhance.py。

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

配套测试见主仓库 docs/StudioEngine.md。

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

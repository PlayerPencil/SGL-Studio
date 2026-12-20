# Studio 内核验证记录（历史记录）

> 最新结果见 [12 类控件复核与验收计划](WidgetReview.md) 和 [R4 实板报告](EngineS3.md)。以下内容及完成度仅代表当时版本。

[引擎配置与加速接口](../engine/README.md) · [十二类控件数据](StudioEngine.csv) · [官方版资源](StudioEngineBefore69.csv) · [增强版资源](StudioEngineAfter69.csv)

## 编译和资源

以 SGL 867c908 为基线，在两棵独立目录使用同一个 R2 sglc、同一批 WidgetGallery 工程、相同编译参数分别运行 tests/profile_widgets.py。Win64 原生 RGB565 渲染完成 69/69，Cortex-M3 GCC -Os 链接完成 69/69。Flash 为 text+data，静态 RAM 为 data+bss，不包含实际栈峰值。空页 7856 → 8156 B Flash，16848 → 16920 B 静态 RAM。可关队列节省静态 RAM。单控件测试的堆列取 Win64 两个采样点相对空页的最大增量，不能用作 MCU 实际峰值。

500 ms 采样时有 66 对 BMP 完全一致。Charge 和 Spinner 限频时动画进度存在可见差异，关掉优化后两者与基线一致。数字键盘原有两个内置图标采用 4 位覆盖蒙版，旧代码交给每像素 3 字节的图标例程，显示会受到相邻数据影响。增强版改成独立 A4 着色和按键边界限定，保留 300 和 195 字节原始蒙版。开启与关闭增强配置时数字键盘帧哈希一致，和未修复的官方基线有意不同。

使用 tests/perf_engine.py 复测 300 个对象中每次移动 3 个的场景，1000 次采样的脏区收集 P95 从 1400 ns 降至 100 ns。在透明重叠、移动、隐藏、显示、销毁和队列溢出的 100 对场景中，两版各自与自己的全屏重绘结果逐像素一致。5 秒逻辑时钟测试中，Charge 提交数 499 → 125，Spinner 495 → 125，DigitalClock 21 → 21。节流改变了中间帧数量。

## 重复赋值与实际绘制

两版每个控件各自启动七次，交替执行。CPU 时间为 Win64 进程内 100 次 GUI 步进累计微秒的中位数。先以数值 48 重复写入，再交替写入 85 和 48，每次之间推进 10 ms。Slider 和 Progress 写数值，Battery 写等级，Chart 的生成形式为自绘 Canvas，改变其宽度，其余写透明度。两阶段首末四帧全屏比较，12 组均一致。此项覆盖共用底层及属性更新，未测完所有控件属性、交互或所有样式。

12 组重复值都从 100 次提交减至 1 次。交替值的变化更接近需要持续重绘的应用。Menu 25.017 → 17.883 ms，Keyboard 32.823 → 27.791 ms，Table 18.991 → 15.614 ms。Progress 1.611 → 1.637 ms，Image 4.189 → 4.216 ms，并非所有场景都有加速。以上结果是本机实测，不能推导特定 MCU 帧率。

## 通用数字与加速验证

EBike 使用 tests/profile_ebike.py 生成的 NumericDisplay 界面，涵盖 09→10、60→59、0→90。两版 480×272 和 800×480 各 79 帧，逐张 BMP 比较一致。去除文件写入后各重新执行七次，78 次位置更新的 CPU 时间中位数分别从 46.871 降至 45.259 ms、128.872 降至 122.396 ms。通用 ARGB4444 路径没有固定坐标或轮盘尺寸，也不分配字形缓存。本项未将 EA4313-S3 板级专有 GDMA 预取、刻度差分及 VSYNC 驱动整体移入内核。

单独测试 RGB565 矩形行操作，SSE2 和标量各完成填充、复制、混色每种 2,962,432 像素的完整数组对照，覆盖 256 档透明度，后端拒绝 34,560 次，回退结果一致。运行平台为 x86-64 GCC；ARM 仅编译链接，ESP32-S3 向量指令、硬件混色和显示 DMA 需分平台实测。上述五项开关全部置 0 的编译配置也已通过构建、启动和帧统计检查。

## 复测

使用独立临时目录分别准备官方树和增强树。每棵树需要 native、tools、samples/WidgetGallery、tests/profile_widgets.py 和 third_party/sgl，后者在增强树放入 engine 的副本。请勿覆盖受版本控制的上游子模块。使用短英文路径、Python 3.10+、PowerShell 7、GCC、CMake、Ninja 和 arm-none-eabi-gcc。两棵树各运行一次 profile_widgets.py。把 tests/studio_engine_compare.py 放在官方测试树的 tests 下，按下列步骤测量。EBike 输入目录应为原先生成的两个尺寸输出目录的父级，内含 480/out 和 800/out。

```powershell
python tests/profile_widgets.py <sglc.exe>
python tests/perf_engine.py <官方树> <增强树>
python tests/studio_engine_compare.py <增强树> <输出.csv>
python tests/studio_engine_ebike.py <EBike输出> <官方树> <增强树>
```

在包含 engine/ 的 Studio 仓库根目录执行行操作测试，把 $win 指向增强树的 tests/build/profile/win。编译定义 1 和 0 分别测量两种分支。

```powershell
gcc -O3 -DSGL_STUDIO_SIMD=1 -I"$win" -Iengine/source -Iengine/source/include tests/studio_engine_vectors.c "$win/libengine.a" -o "$win/vectors.exe"
& "$win/vectors.exe"
```

# 性能测试版使用说明

在底部打开「性能」，点击「采集当前页」。采样在单独的原生仿真进程进行，含一次主动重绘。选中热点可定位控件，勾选末帧脏区可查看最近一帧的分块。静态画面只刷新一次很正常。将快照保存为 JSON 或导入原生快照，板端可导入包含 EBike 和 ROLL 的串口日志。MCP 只读查询已有报告，工程修改后旧报告失效。

## 先选择目标

- 兼容项目继续使用原版 SGL。批量更新、页面作用域、有限补算见 [调度](BindingSchedule.md)。若不使用合并更新，编译时定义 UI_BATCH_BINDINGS=0 可裁剪。
- 图标用 [A4、行索引、差分序列](ImagePerformance.md)。动态改写相同地址的像素后请[主动刷新](ImageRefresh.md)。小尺寸和随机噪声图片应先比较载荷及耗时。
- [数字](NumericDisplay.md) 由 XML 展开，普通固件无需加速器。[仪表和曲线](DataPerformance.md) 支持按列保留极值。[虚拟列表](VirtualList.md) 用编号模式可省字符串表。
- [回放说明](NativeSoak.md) 中的 30 分钟是逻辑时间。使用实际板卡时还需验证电气时序、带宽、触摸、背光和画面稳定性。

## 按需使用增强引擎

在含 tools 与 third_party 的目录执行下列命令。需要 Python 3.10 以上和 CMake。选择一个尚不存在的目标目录。

```powershell
python tools/enhance.py ./engine-fast --queue --ambient-ms 40
python tools/firmware.py export ./generated --sgl-source ./engine-fast/source
```

- queue 在活动页直属叶节点数量较多且每帧只改少量对象时有用。最多跟踪 16 个，容器、删除、溢出回退全树扫描。Cortex-M3 实测静态 RAM 增加 72 B。务必通过 SGL API 操作，不能直接写内部字段。默认禁用。
- ambient-ms 对 Charge、Spinner 和 Menu 设置最短更新间隔，40 ms 约为每秒 25 次。Charge 电量追赶时保持原更新频率，Menu 的最小间隔上限为 40 ms。降低更新次数会改变可见的时间采样，不提高单次绘制速度。需从源代码重编引擎和应用，不能把改过结构的头文件与旧库混用。
- merge-cost 可设为一次传输启动相当的像素数，默认为 0。非零值可能扩大重绘面积。未经实际总线测量不建议启用。
- 回退时重新执行 python tools/firmware.py export ./generated 并用全新构建目录重新编译。需要原版运行时的客户还应保留原 XML 和生成文件。

## 移植接口

执行 firmware.py export 后可在 integration 目录按需包含 studio_port.h。没有调用时不分配队列或帧缓存。由业务侧提供存储、串行化和硬件回调，未接管现有驱动。

1. 用 studio_queue 指定数组和容量，其余字段清零。studio_push 合并连续移动和同轴旋转。返回 false 后必须保留事件再试。用 studio_pop 顺序转交触摸、ui_input 或业务告警。ISR 只做采样和通知。
2. 由 studio_backend 指定 threshold 像素阈值及 timeout_ms。start 接受描述符后不能提前释放缓冲区。poll 只在硬件彻底完成后报告成功。cancel 需要确认已停止，混色取消必须保证目标未被改写。不能保证原子混色时，start 遇 ST_BLEND 应直接拒绝，走软件。
3. studio_submit 返回 true 表示受理。只有 studio_ready 返回 true 方可通知 SGL 刷新完成并复用缓冲。取消未确认时保持忙，外层应告警。实际总线的对齐、缓存一致性、换帧同步仍由驱动负责。
4. tools/small-test.ld 用于 128 KiB / 32 KiB 链接预算验证，含 320×240 RGB565 四行缓冲、2 KiB 栈和 8 KiB 业务预留。量产时采用目标芯片的启动和链接配置。


## 工程中的异步传输配置

在「工程 → 存储与缓冲 → 显示传输」选择「后台帧异步复制」。只有 RGB565 显示此选项，旧工程默认沿用板级驱动。启动阈值和超时是工程参数，并不保证硬件能在对应时间内完成复制。建议先从小块同步回退开始测量。

```xml
<Display width="320" height="240" colorDepth="16" bufferLines="4" buffers="2"
         transfer="async565" dmaMinPixels="128" dmaTimeoutMs="6" />
```

导出 C 后使用 firmware.py export 生成集成目录，依次包含 ui.h 和 studio_display.h。清零静态 studio_display 后调用 studio_display_configure。设置 back、pitch（每行像素数）、height 和单调 clock_ms。copy.ctx 由时钟和后端共用。底层填入 start、poll、cancel，缺少异步回调时由 CPU 复制。软件路径和异步路径都需要有效后台帧。320×240 双行缓冲共 5120 B，后台帧另需至少 153600 B，若已有可写的后台帧可复用。回调要保证缓存一致性，并在无法取消时报警。

在 flush_area 中调用 studio_display_flush(&display, area, pixels)。不再自行调用 sgl_fbdev_flush_ready。GUI 完成一轮绘制后，在换帧前执行 studio_display_drain，或用 studio_display_poll 等待完成。检查 rejected 是否增加，错误帧不得提交。传输未完成时不得更新 back 或释放画布。共享旋转缓冲和单缓冲同步排空，非连续窄矩形按行复制。该接口适用于内存后台帧，SPI 屏直写仍由板级驱动处理。

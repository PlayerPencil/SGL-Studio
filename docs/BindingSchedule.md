# 绑定、调度与按需页面

在同一个 GUI 线程中调用 `ui_begin_update()` 和 `ui_end_update()`。变量立即写入模型，下一条动作能读到新值。最外层结束时再刷新相关直接绑定和表达式，同一表达式标签和序列图索引会比较上次结果。连续的 Set、Toggle、Increment 自动合批，一般动作在回调、跳页或其他动作前提交。双向开关或滑块不含直接界面动作的 valueChanged 事件会在整个事件完成后统一提交，详见 [十变量验收](BindingOrder.md)。不要跨帧或跨页持有批次。图表和示波器仍逐次采样。连续相同的变量值沿用原来的过滤语义。有等值采样需求时应使用采样接口。

用 `-DUI_BATCH_BINDINGS=0` 一致编译所有依赖 ui.h 的文件，可在小容量工程关闭批处理。启用时增加一个 uint32_t 和每 8 位一个字节的标记（每个变量占一位，需要延迟主题刷新时再用一位），另有每个计算标签、图片索引各 4 字节结果缓存。

## XML 任务

```xml
<Timers>
  <Timer id="clock" scope="global" interval="40" catchUp="3">
    <Increment variable="seconds" value="1"/>
  </Timer>
  <Timer id="motion" scope="shared" screens="setup,review" interval="40">
    <Increment variable="delta" value="1"/>
  </Timer>
  <Timer id="hideTip" scope="once" screen="setup" interval="1500">
    <Hide target="tip"/>
  </Timer>
</Timers>
```

* 旧工程省略 scope 时仍遵循 Screens.schedule。page 仅当前页推进，隐藏暂停。once 只运行一次，离页取消，可在 OnEnter 用 Start 重启。动画可选 page、once。
* global 只依赖全局模型，shared 仅在 screens 列出的活动页推进。两者禁止直接 Show 或 Hide 页面控件。外部 Call 函数由业务方保证对象生命周期。
* 周期 Timer 的 catchUp 为 1 到 8，默认 1。大于 1 时不能声明切页或任务启停动作。超过上限的时间合并到余数，重复任务工程用 ui_missed_periods() 查询累计合并周期，计数饱和。该策略不适合逐条不可丢弃的采集或告警队列。
* 用 ui_tick(ms) 传入增量。也可在初始化后保存 uint32_t 毫秒时标，再用 ui_tick_at(&last, now) 处理回绕。两次调用间隔须小于完整回绕周期。两种入口只选一种。
* 按需工程可设置 Screen 的 peakBytes，包括该页预估建页峰值和安全余量。默认 0。只在建页前检查 SGL 堆的空闲总量，必要时从最旧的缓存页开始回收。保留常驻页、当前页及仍等待回收安全点的对象。堆碎片仍可能导致真实分配失败。失败后查询 ui_page_load_failed()，下次切换可重试。该门槛不限制系统堆、外置资源或显示缓冲。

## 可重复验收

在 Windows 上使用 PowerShell 7、MinGW GCC、Ninja、CMake 和已构建的 sglc.exe。测试脚本为 `tests/scheduling.ps1 -Cli 新版sglc.exe -BaselineCli 旧版sglc.exe`，省略旧版路径时只做新版断言。基线 b4b2369，使用同一原生 SGL 引擎。统计为 x64 原生进程，不能折算板端 Flash 或显示帧率。

* StudioFlow 增加一个八输入表达式，10 个模型写入一批，保留双向开关和 enabled 主题。第一轮预热后取五轮中位数，每轮 10000 批。表达式写入 80000 → 10000，耗时 10.050 → 5.030 ms。预览 ui.o 的 text（含预览名称）15720 → 17456 B，data 128 → 128 B，bss 528 → 544 B。真实按下开关能回写，1000 次重复值和相互抵消的一批表达式无额外数字写入。未穷举所有主题属性和回调组合。
* 240 ms 跨 uint32 回绕，40 ms 周期执行 3 次并累计合并 3 次。随后 1500 个 40 ms 时间步在 setup 和 review 交替，首页动画属性写入 0，共享执行 1500 次，含首次和返首页一步全局累计 1504 次。离页单次任务取消。这是模拟时间，未测硬件输入队列。
* Volt 每种策略连续 1002 次切页，按电芯、设置、首页顺序采集回收后 SGL 堆字节数。新旧稳定值相同。常驻 14192/14192/14192，按需 5936/3272/5224，固定首页 11040/8376/5224，缓存一页 11040/9088/8376。这里未计切页瞬时峰值。三个按需策略都注入一次根对象创建失败，首页保持活动，写入功率并再次切页成功。另测 20000000 字节门槛触发缓存淘汰、拒绝加载和恢复。未对每个控件内部的分配点逐一注入故障。

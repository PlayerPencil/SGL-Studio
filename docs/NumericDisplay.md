# 06 通用数字与 EBike 迁移

## XML 使用

NumericDisplay 是在 Studio.Expand 阶段展开的 XML 复合控件。生成器、仿真和字体取字均复用现有控件。在「控件」底部点击「添加数字显示」，或直接编辑 XML。需要至少一个整数变量。右侧属性可选择数值与单位、固定位数、逐位滚动。切换模式将移除不适用的配置，请先保存需要保留的设置。滚动时逐位选择位置变量，使用动画任务或业务代码驱动。图片模式需先导入十张数字图片，再按 0 到 9 逐一核对。必须设置 id，位置和尺寸按父容器的相对坐标计算。

```xml
<NumericDisplay id="voltage" x="20" y="30" width="220" height="60"
                bind="voltageTenths" decimals="1" unit=" V"
                font="consolas32" color="#FFFFFF" align="left"/>
<NumericDisplay id="speed" x="20" y="100" width="110" height="60"
                bind="speedValue" digits="2" gap="2" font="consolas32" color="#FFFFFF"/>
<NumericDisplay id="speedReadout" x="215" y="138" width="165" height="204"
                digits="2" gap="1" roll="tensRoll,onesRoll"
                images="wheel0,wheel1,wheel2,wheel3,wheel4,wheel5,wheel6,wheel7,wheel8,wheel9"/>
```

- 不指定 digits 和 roll 时，绑定整数变量并插入小数点，支持 0 至 6 位小数及负号。示例中 -123 显示为 -12.3 V。unit 按字面拼接，可写百分号。显示高度、单位和字体宽度需要自行留足。
- digits 指定 1 至 9 位无符号数字，左侧补零。负数按零显示，超出位数时显示低位。按位展开为带有独立值缓存的标签或图片。每位的间隔由 gap 指定。images 为按 0 到 9 顺序排列的十个图片资源，不能与 font 或 color 同时使用。
- roll 指定从左向右各数位的位置变量，不能同时指定 bind。每位一个千分位变量，9000 表示 9，9500 表示 9 和 0 各显示半幅。变量可以由现有定时器或业务代码驱动。整数像素位置按最接近值取整。未指定 images 时按字体绘制。十位和个位滚轮由独立容器裁剪，所有图片均走已有 Image 路径。
- 数位模式与带单位的单标签模式分开。相邻元素的 id 必须避开自动派生的后缀，如 speed_d0_0。

## 06-1 实测

Win64 Release、MinGW GCC、SGL 原生仿真。使用 EBike 两个原始 XML 案例作为参考，压缩方案将 46 张刻度图从 RGB565 裸图改为差分行 QOI，并将两个手写滚轮替换为 NumericDisplay。数位 PNG 保持 ARGB4444。原始图像与各自的压缩版在 09→10、60→59、0→90 上各检查 26 个位置，另加初始帧。每种分辨率 79 帧，分别对零缓存和 2048 B 像素缓存做全帧逐像素比对，所有对照一致。独立数字测试修改位置及字体，480×272 使用 consolas23，800×480 使用 consolas32。模拟器数值、符号、小数、单位及原生局部变化范围断言均通过。

| 案例 | 原始 / 压缩 assets.bin，B | Win64 SGL 堆在用，B | 78 帧原始 / 差分 / 差分开缓存 CPU，µs | 原始与差分提交像素 |
|---|---:|---:|---:|---:|
|480×272|5959643 / 3331627|6392 / 6496|7876 / 9500 / 13549|1680440|
|800×480|17502952 / 9374020|6392 / 6496|21103 / 23262 / 24242|4939856|

压缩方案的资源载荷分别减少 2628016 B 和 8128932 B，未计链接时代码和描述符。增加一个透明容器，在 Win64 观测的堆多 104 B。行缓存是额外静态内存，未计入堆。计时仅为该次 Windows 原生渲染统计，存在系统负载波动，不能换算为 LCD 刷新率。顺序播放时单行缓存没有获益，建议默认保持关闭。压缩降低容量但增加绘制时间，故板端转换使用原有编码。

## 复现与 06-2 边界

使用 Release 版 sglc.exe、Python 3、Pillow、CMake、Ninja 和 MinGW GCC。第一个命令要求输入目录下有原始 480 和 800 两个版本。第二个命令接收单独板端 EBike 目录，保留原变量、定时器、触摸配置、资源顺序和编码，只替换数字结构。若已有 generated/assets.bin，脚本自动比对新旧二进制。输出目录应单独指定。

```powershell
python tests/profile_ebike.py path/to/sglc.exe path/to/EBike path/to/desktop-results
python tests/profile_ebike.py path/to/sglc.exe path/to/board/ui/EBike path/to/board-output --board
```

板端原有加速程序按创建顺序查找从左到右的四张数位图片，迁移后保持该顺序及 215、298 两列的屏幕位置。已验证转换后 assets.bin 与板端原件完全相同。此脚本不烧录固件，不能验证物理换帧与 100 轮实板验收，也没有去除板级固定坐标优化。

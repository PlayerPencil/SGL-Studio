# SGL Studio 功能与验收说明

基于 SGL 867c908。工程菜单包含九个示例。另有两份[任务与复用练习](skills/sgl-studio/references/tasks.md)随技能提供。新版功能详见[六控件与内存实测](docs/Modern.md)和[主题、调度与选型](docs/StudioFlow.md)。建议先打开“储能测试台”，点“仿真”后开始升温，调整报警阈值，切换电芯，暂停，再长按复位并松开。点击“原生仿真”可独立运行导出的界面。点击“生成 C”会把集成说明和源文件写入工程的 generated 目录。

桌面 MCP 默认开启，底栏提供开关、客户端配置与活动记录。22 个工具的调用、权限、板型限制和澜光验收步骤见 [README](README.md#桌面-mcp-自动化)。

## 1　属性和事件

在属性栏编辑颜色、描边、透明度、圆角、字距偏移、虚线、滑块方向等相应属性。校验器检查控件属性白名单、取值、变量类型、任务和资源引用。Event 放在控件内，动作按顺序执行。

- 事件包括 clicked、pressed、released、longPressed、longClicked、motion、moveUp、moveDown、moveLeft、moveRight、focused、unfocused、keyUp、keyDown、keyLeft、keyRight、keyEsc、keyCancel、drawInit、drawMain、destroyed。
- 事件可声明与实际触发需区别看待。当前 SGL 触摸输入在按住至少 500 ms 且未超出移动阈值、松开时发送 longClicked。longPressed 需要事件源主动派发。按键、焦点、绘制与生命周期事件也依赖底层派发。绘制回调应避免反复修改触发自身刷新的属性。
- 动作有 Set、Increment、Toggle、Navigate、Call、Show、Hide、Start、Stop。Call 对应客户实现的 C 函数，网页不运行客户代码。

## 2　XML 数据绑定

[储能测试台完整 XML](samples/PowerLab/project.xml) 中的温度以十分之一摄氏度存储。下例使用该工程的变量，适合在 Screen 内添加。

~~~xml
<Label id="delta" x="30" y="40" width="160" height="36"
       expr="{limit-temp}" decimals="1" format="%d"
       color="{temp > limit ? '#FF916C' : '#48E4C1'}"/>
<Label id="mv" x="200" y="40" expr="{cells[index]}"/>
<Label id="notice" x="320" y="40" bind="status" visible="{enabled &amp;&amp; temp > limit}"/>
~~~

支持整数、比较、逻辑运算、条件表达式、数组下标。除零和数组越界返回 0。XML 中小于号写作 &lt;，与号写作 &amp;。string 的 capacity 以 UTF-8 字节计并包含结尾零，array 的初始元素用逗号分隔。动态字符串需通过字体 charset 补齐运行时可能出现的字符。表达式可用于标签、显隐、位置、切图及部分基础控件颜色。表达式不会作为任意 C 代码执行。

## 3　输入和双向回写

Slider、Switch、Checkbox、Stepper、TabView、Dropdown、Roller、NumberKeyboard 可按控件匹配变量并指定 mode="TwoWay"。列表索引从 0 开始。TextEdit 可连接字母键盘，尚未直接绑定 string。查看[控件图鉴](samples/WidgetGallery/README.md)第 2、3 页。

## 4　仪表、表格和曲线

控件库共 69 类。图鉴的 15 页均可生成 C 并切页。Chart 通过 bind 设置主序列，series 增加最多七个逗号分隔的变量，seriesColors 设置附加颜色。关联值变化时整组同步采样。图鉴中的频谱、柱状图、饼图使用预置序列。支持控件创建不代表已封装每个 SGL API。Canvas 画笔、Curve 节点等仍使用示例绘制，复杂定制需要扩展生成器。

## 5　布局和容器

Screen、Rect、Box、ScrollView、Window、WinSlate 可以组织子项。可选 row、column、grid，间距由 padding、gap、columns 控制。同级静态定位使用 relativeTo 和 anchor，在展开时计算，不能与同层自动布局或动态坐标混用。Launcher 以子按钮演示布局，未启动外部应用或销毁现有页面。

## 6　图片和字库

图片可选 RGB332、RGB565、RGB888、ARGB2222、ARGB4444、ARGB8888、ARGB8565。QOI 适用 RGB565，ARGB8565 不支持 RLE。字体按 XML 取字，独立设置 1、2、4 位灰度及压缩。字体和图片都可使用 storage="external"。外部资源可通过 UI_ASSET_BASE 映射，或用 ui_assets_load 加载。回调方式启动时整包读取外部项，需要相应 RAM。评估 Flash 请参考目标固件 MAP。

## 7　定时器、动画与复用

左栏“复用”管理定时器、动画、样式和组件。Timer 间隔和 Animation 的 duration、delay 单位都是毫秒。动画可改变位置、尺寸以及部分控件的透明度，支持 linear、easeIn、easeOut、easeInOut。任务可自动启动、重复或由事件控制。存在 UI_HAS_TICK 时需在 GUI 线程按实际时间差调用 ui_tick(ms)，每次每项最多执行一次，超期合并。它与 SGL 自身时基分别维护。共享组件参考 [Components](samples/Components/project.xml)。

## 8　媒体、文件系统与硬件配置

Display 的 colorDepth 可用 8、16、24、32，支持旋转、16 位字节交换、缓冲行数与数量、堆、缓存和文件系统选项。生成的 hardware.json 提供配置，详见[固件工具](tools/README.md)。网页预览使用离线 qrcode-generator 1.4.4 和 JsBarcode 3.12.1，MIT 许可随 web 目录分发。

原生仿真按逻辑分辨率渲染。物理旋转、总线、文件系统挂载和设备驱动由客户集成。GifDec、UnzipImage 需要 16 位，Avi 需要 16 或 24 位。图鉴未附实际视频、存储设备和解码用外部文件。设备路径、部分复杂控件、键盘和滚动操作在网页中简化显示。原生 SGL 用来核对像素和触摸，实机用于验收硬件行为、内存和速度。

## 可复现检查

~~~powershell
./sglc.exe simulate samples/PowerLab/project.xml --click start --tick 1000 --input cell=1 --input step=390
./sglc.exe simulate samples/PowerLab/project.xml --click start --tick 1000 --event reset=longClicked
./sglc.exe generate samples/PowerLab/project.xml --output generated
~~~

第一条应显示温度 33.4、余量 5.6、电压 3257。第二条复位后为 32.4。完整测试脚本在源码仓库 tests 和 native 目录。

## 9　EC11 与独立按键

在工程菜单打开“储能测试台”，选择“原生仿真”。本例保持触摸可用。普通网页仿真中的事件测试不会执行原生焦点组。

1. 滚动鼠标滚轮或按一次方向键获取首个焦点。青色边框标出当前控件。左右键或滚轮切换焦点。
2. 在步进器上按回车进入编辑，按右键将阈值从 45.0 °C 调为 46.0 °C。再次回车或退格退出编辑。调值立即写回，退格不回滚。
3. 右移到复选框，按回车切换。继续右移到下拉框，回车展开，左右切换，回车收起。按钮上按住回车至少 500 ms，再松开触发 longClicked。Esc 关闭仿真窗口。
4. 在设计界面选择控件，在右侧“旋钮与按键”填写焦点顺序。正整数 1 到 16383，同一页不能重复，可留间隔。留空不参与，复制控件会移除焦点顺序。隐藏项及祖先隐藏的控件在下次输入时跳过。切页后首次旋转重新获取焦点。

支持 Button、Switch、Checkbox、Slider、Stepper、Roller 和 Dropdown。值绑定需要 mode="TwoWay"。生成器仅在配置 focusOrder 时创建按键组。按键组和下拉框使用锁定版 SGL 的结构体字段，升级引擎后需要重跑测试。含自行加载其他按键组的控件（例如 CoverFlow）的混合页面需要额外协调焦点。当前焦点框由 SGL 绘制，未补发 XML 的 focused、unfocused，也未单独显示编辑态边框。

~~~xml
<Stepper id="limitEdit" focusOrder="10" bind="limit" mode="TwoWay"
         min="200" max="900" step="10" decimals="1" width="235" height="40"
         buttonColor="#234868" signColor="#48E4C1" borderColor="#365573" borderWidth="1"/>
<Button id="applyLimit" focusOrder="20" text="OK" y="60">
  <Event type="clicked"><Call function="save_limit"/></Event>
</Button>
~~~

### 给客户的驱动接入说明

由客户使用定时器编码器模式或 GPIO 正交解码 A、B 两相，按实际编码器每个定位格的计数换算有符号增量。按键单独消抖，保留按下和释放两个边沿。中断只记录输入，GUI 任务从队列按顺序取出事件，在 ui_init 成功后调用 ui_input。每个定位格发送一个方向事件，不要把每次 A/B 跳变都当成一个定位格。左右反转时可在驱动侧交换映射。

| 物理操作 | GUI 线程调用 |
|---|---|
| 顺时针一格或右键 | `ui_input(UI_KEY_RIGHT)` |
| 逆时针一格或左键 | `ui_input(UI_KEY_LEFT)` |
| 上键或下键 | `ui_input(UI_KEY_UP)` 或 `ui_input(UI_KEY_DOWN)` |
| 确认键按下 | `ui_input(UI_KEY_PRESS)` |
| 确认键松开 | `ui_input(UI_KEY_RELEASE)` |
| 独立返回键 | `ui_input(UI_KEY_BACK)` |

保持 SGL 毫秒时基和任务处理，长按时间由 SGL 判定。没有独立返回键的 EC11 可用再次短按退出编辑。当前不把所有长按改成返回，以保留长按复位等业务动作。底层使用 sgl_key_group_create、sgl_key_group_load、sgl_key_right 等官方接口。官方另有 sgl_event_encoder_input，正增量会调用 key_up，长按释放会执行 Esc。二者不要对同一输入重复调用。

使用工具生成的固件配置时自动启用焦点框。自行维护 sgl_config.h 时将 CONFIG_SGL_FOCUSED_WIDTH 设为 2，CONFIG_SGL_FOCUSED_COLOR 设为 sgl_rgb(72,228,193)。需要统一重编 SGL 源码。没有指定目标芯片和编码器型号，本次测试覆盖 Windows 原生 SGL、键盘和滚轮注入、通用交叉链接，不包含 GPIO、实际触点抖动或硬件验收。

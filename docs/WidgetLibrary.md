# 控件库与按需导出验收

设计器沿用常用、全部、我的组件三个入口。搜索名称、标签或能力会在全库匹配。现代绘制表示支持 modern 样式，官方兼容表示归入特殊用途分组。矩形的硬件加速为 RGB565 可选接口，需移植方提供实现。性能对照见 [控件复核报告](WidgetReview.md)。

## 分层与裁剪

- 设计器负责属性、主题、组件和 XML。预设仅在点击后写入，旧工程打开时不会自动转为新风格。
- 完整包中 ui.c 仍承载页面、调度、事件和绑定。manifest.json 将 applicationUnits 与 engineUnits 分列，尚未拆成独立 Framework 库。
- 增强内核完整包按创建接口、文件对话框及模块依赖选择控件源文件。保留公共头文件，config/sgl_config.h 用 STUDIO_USE_* 记录已选模块。请用 CMake 或 Keil/EIDE 清单编译，旧导出目录可能留有未引用的文件。
- 纯内核、官方兼容包和带 Call 的工程保留色深允许的全部控件，便于用户代码直接调用。未生成硬件驱动。按需编译能减少编译单元，最终 Flash 节省量仍取决于链接器。
- Counter 的增强完整包编入 button、label 两个控件模块。Cortex-M3 链接结果为官方 Flash 20,026 B、静态 RAM 21,476 B，增强 Flash 20,498 B、静态 RAM 21,548 B。两次均启用未引用节回收。

## 验收范围

下表来自设计器字段定义和每个样例的完整包清单。主绑定仅列 bind 声明，空白项仍可能有属性绑定或专用事件。模块为样例实际引用，非固定映射。全部 69 例都用筛选后的内核对象完成 Cortex-M3 链接。44 个常用控件在浏览器中逐一点击中间预设并生成 C。尚需逐个验收三套预设的视觉效果、事件回写、动画和板上性能。

## 常用控件 44 项

| 控件 | 属性预设 | 现代绘制 | 主绑定 | 样例模块 |
|---|---|---|---|---|
| Label 文本 | 配色 | — | 通用 | label |
| Button 按钮 | 配色 | 支持 | — | button |
| Switch 开关 | 配色 | 支持 | 布尔 双向 | switch |
| Slider 滑块 | 配色 | 支持 | 数值 双向 | slider |
| Progress 进度条 | 配色 | — | 数值 | progress |
| Image 图片 | 不透明度 | — | — | img |
| Checkbox 复选框 | 配色 | — | 布尔 双向 | checkbox |
| Dropdown 下拉框 | 配色 | — | 数值 双向 | dropdown |
| Roller 滚轮 | 配色 | — | 数值 双向 | roller |
| Stepper 步进器 | 配色 | — | 数值 双向 | stepper |
| NumberKeyboard 数字键盘 | 配色 | — | 数值 双向 | numberkbd |
| Keyboard 键盘 | 配色 | — | — | keyboard |
| TextEdit 文本输入 | 配色 | — | — | textedit |
| Calendar 日历 | 配色 | — | — | calendar |
| Box 容器 | 配色 | — | — | box |
| ScrollView 滚动视图 | 配色 | — | — | scrollview |
| TabView 选项卡 | 配色 | — | 数值 双向 | tabview |
| ViewList 虚拟列表 | 配色 | — | 数值 双向 | viewlist |
| Table 表格 | 配色 | — | — | table |
| Menu 菜单 | 配色 | — | — | menu |
| MessageBox 消息框 | 配色 | — | — | msgbox |
| Toast 提示条 | 配色 | — | — | toast |
| Arc 圆弧 | 配色 | — | 数值 | arc |
| Chart 曲线图 | 配色 | 支持 | 数值 | canvas |
| Gauge 仪表盘 | 配色 | 支持 | 数值 | canvas |
| Led 指示灯 | 配色 | — | 布尔 | led |
| Battery 电池 | 配色 | 支持 | 数值 | canvas |
| Scope 示波器 | 配色 | — | 数值 | scope |
| BarChart 柱状图 | 配色 | — | — | barchart |
| Spinner 加载动画 | 配色 | — | — | spinner |
| DigitalClock 数字时钟 | 配色 | — | — | digitalclock |
| Rect 矩形 | 配色 | — | — | rect |
| Line 线条 | 配色 | — | — | line |
| Circle 圆 | 配色 | — | — | circle |
| Ring 圆环 | 配色 | — | — | ring |
| Polygon 多边形 | 配色 | — | — | polygon |
| Curve 曲线 | 配色 | — | — | curve |
| Canvas 画布 | 配色 | — | — | canvas |
| TextBox 文本框 | 配色 | — | — | textbox |
| Icon 图标 | 配色 | — | — | icon |
| Gif GIF动画 | 帧间隔 | — | — | gif, img |
| QRCode 二维码 | 配色 | — | — | qrcode |
| Barcode 条形码 | 配色 | — | — | barcode |
| FileBrowser 文件浏览 | 配色 | — | — | filebrowser |

## 兼容控件 25 项

| 控件 | 属性预设 | 现代绘制 | 主绑定 | 样例模块 |
|---|---|---|---|---|
| TextList 文字列表 | — | — | — | textlist |
| Window 窗口 | — | — | — | win |
| WinSlate 窗格 | — | — | — | winslate |
| Launcher 启动器 | — | — | — | button, label, launcher, msgbox, rect, sprite |
| CoverFlow 卡片流 | — | — | — | coverflow |
| StatusBar 状态栏 | — | — | — | statusbar |
| Bar 条形进度 | — | — | 数值 | bar |
| Charge 充电动画 | — | — | 数值 | charge |
| Spectrum 频谱 | — | — | — | spectrum |
| PieChart 饼图 | — | — | — | piechart |
| AnalogClock 模拟时钟 | — | — | — | analogclock |
| RectExt 多圆角矩形 | — | — | — | rect_ext |
| Ball 球体 | — | — | — | 2dball |
| LabelExt 旋转文本 | — | — | — | label_ext |
| SlimLabel 紧凑文本 | — | — | — | slimlabel |
| ArcLabel 弧形文本 | — | — | — | arc_label |
| Span 混排文本 | — | — | — | span |
| TextLine 单行文本 | — | — | — | textline |
| ImageExt 旋转图片 | — | — | — | img_ext |
| UnzipImage 压缩图片 | — | — | — | unzip_image |
| Sprite 精灵图 | — | — | — | sprite |
| GifDec GIF解码 | — | — | — | gifdec |
| Avi AVI视频 | — | — | — | avi |
| Explorer 资源浏览 | — | — | — | explorer |
| FileDialog 文件对话框 | — | — | — | filedialog |

## 复测

先用 tests/profile_widgets.py 在增强内核测试树生成 profile 与 engine.a。将 WIDGET_PROFILE 环境变量设为该 profile 绝对路径，运行 node tests/components.cjs，再运行 python tests/widget_bundle.py <sglc.exe> <profile目录>。后者复用已编译内核对象，仅保留清单列出的对象进行链接。另用 tests/portable_bundle.py 从源码编译 Counter 和纯内核。

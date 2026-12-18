# 界面设计、主题与资源

## 先处理结构，再处理样式

1. 读取 Display 和目标屏实际方向，按逻辑坐标作图。用户要求沿用现有风格时，先读现有页面标题、导航、边距、颜色、字体和选中状态。不要把 PC 工作台的浅色外观强加给深色设备页面。
2. 以澜光 800×480 为例，上方约 56 像素放标题和状态，底部 y=415 起放导航，中间布置内容。先标出保留区域，避免在已有图表上再插控件。另一分辨率按可用宽高重新计算，勿直接沿用原坐标。
3. 同级对象按父级的局部坐标检查 x、y、x+width、y+height。正常控件的宽高各 1 至 4096。Switch 宽不小于高，Slider 最小 2×6。圆角 radius 最大 255，较小对象优先按短边调整。颜色通常用 #RRGGBB，alpha 为 0 至 255。标题、正文、数字、单位分配明确层级，预留最长负值和中文宽度。
4. 从 [控件索引](widgets.md) 找英文标签、字段和图鉴页面，再打开 WidgetGallery 核对变量、子项和资源。图鉴中的颜色、变量名、设备路径属于演示数据。属性不确定时先用最少字段通过 check，再逐项加。

### 三种布局不能混用

- 绝对定位最适合仪表盘。Screen、Rect、Box、ScrollView、Window、WinSlate 可以组织子项。子项 x、y 相对于容器。放在同一个坐标不自动建立父子关系。
- 行、列和网格分别使用 layout="row"、"column"、"grid"。grid 加 columns，范围 1 至 256。gap 和 padding 各 0 至 4096。每列按该列最大宽度排，每行按该行最大高度推进。子项坐标会被重新计算，布局不会自动保证总尺寸放得下。以 expand 结果为准。
- 相对定位 relativeTo 指向同父级的另一控件。anchor 选 left、right、top、bottom、center。left、right 使左右边对齐，另一轴居中，再加自身偏移。例如参照对象 x=20、宽 200，目标宽 60 用 right 和 x=-8，实际左边是 152。不要和自动布局、动态坐标、循环引用混用。

## 美化与主题

「控件 → 自定义」选择 16 类优化创建参数或原始参数，仅影响本机新增习惯。六类具有独立现代绘制的标签是 Button、Switch、Slider、Gauge、Chart、Battery，可显式写 variant="modern" 或 "classic"。旧 XML 未指定且无样式继承时为经典。不能给其余 63 类强加 variant。

把公共颜色集中在 Theme 中。同类默认样式使用 target，命名样式放在 Styles 并用 id。优先级从低到高为主题默认、继承的命名样式、具体命名样式、实例显式属性。新建 Theme 前先检查工程是否已有同名分区。

~~~xml
<Theme>
  <Color name="brand" value="#2563EB"/>
  <Style target="Button" bg="$brand" color="#FFFFFF" radius="8">
    <State name="Focused" bg="#3379E8"/>
    <State name="Pressed" bg="#1640AB"/>
    <State name="Disabled" bg="#64748B"/>
  </Style>
</Theme>
~~~

附加状态的优先级高到低为 Disabled、Error、Warning、Pressed、Editing、Focused、Checked。缺某个通道就沿用下一层。enabled、error、warning、checked 可用条件表达式。焦点态和编辑态依赖焦点组，视觉变化不自动触发业务事件。控件级字段用 pressedBg、warningColor、editingKnobColor 这样的名称。实际颜色通道见下表。

| 标签 | 通道 |
|---|---|
| Button、Progress | bg、color、borderColor |
| Rect | bg、borderColor |
| Switch | bg、color、borderColor、knobColor |
| Slider | bg、color、knobColor |
| Label、Checkbox | bg、color |

Button、Rect 可用 gradientColor、shadowSize 和 shadowColor，阴影大小 0 至 8，放在控件尺寸之内。与 pixmap 互斥。测压时比较同尺寸的纯色和增强版，核对脏区更新和实际链接。Icon 的 glyph 可选 diamond、check、play、pause、back、home。

## 常见控件决策

- Arc 起点在右侧 0°，顺时针。startAngle 为 0 至 359，sweep 为 1 至 360。thickness 不超过 (短边−1)/2。仪表需要警戒刻度和指针时用 Gauge，检查最大值和最小值是否压到文本。
- Chart 用 bind 绑定主变量，series 增加最多七个用逗号分隔的数值变量。seriesColors 写同序 #RRGGBB 列表。points 为 2 至 1024。history 是逗号分隔整数，不能拿演示历史冒充实测数据。关联值变化时推进整组采样；采样周期由数据更新决定。固定不变的输入不一定追加新点。多次更新不同变量也可能产生多次采样。需要严格同步采样时要核对目标端更新顺序。
- Chart 可先只做线条，再开启 grid、axisLabels、pointShape、fill、openAnim。曲线颜色不要直接填动态表达式。点型 circle 或 square，pointSize 为 1 至 16。资源紧张时先减少点数和额外序列，结合 budget.json 中 chartBytes 对比。
- Table 使用 columns 和 items 排列内容，检查行列数量、columnWidths、columnAlign、header、zebra、selectedRow。文本长时逐列检查。Keyboard 和 NumberKeyboard 要核对目标控件、输入长度和 onKey；不能把有键盘外观当作已实现所有输入法。
- 特殊控件 Canvas、Curve 可能需要生成器扩展才能定制绘制。Launcher 示例不真正启动外部程序。文件系统和媒体必须另备目标文件，详见 device.md。

## 字库与资源交付

~~~xml
<Fonts>
  <Font id="body" src="system:Microsoft YaHei" size="16" bpp="2" compression="auto" charset="故障恢复待机离线"/>
  <Font id="digits" src="system:Consolas" size="30" bpp="4" compression="auto" charset="0123456789.-+%"/>
</Fonts>
~~~

每份字体配置是一个字形子集。生成器会在样式和组件展开后按字体提取静态文字、格式串字面字符和数值所需字符。运行期业务传来的中文、单位、符号、状态枚举、数字小数点等用 charset 补齐。未引用且无补充字符的字体可以被省略。系统字体必须在生成电脑上可用，本地 TTF/OTF 应检查随工程交付与嵌入许可。字号范围 8 至 96。保留 fontconv 目录。

| bpp | 效果与选择 |
|---|---|
| 1 | 黑白，none 或 auto。指定 rle 会失败 |
| 2 | 4 级灰度，适合先试小字号与资源敏感项目 |
| 4 | 16 级灰度，检查大号曲线和细字边缘 |

compression 的 none 保留原始点阵，auto 按该字体字节数选择，rle 强制压缩。对比 fonts.json 的 glyphs、rawBytes、rleBytes、bytes、requested、compression。auto 不含共享解码代码成本。只在实际启用 RLE 时检查目标 SGL 的 CONFIG_SGL_FONT_COMPRESSED，并重新编译。网页使用桌面字体，缺字、点阵边缘和实际字号看原生图。

~~~xml
<Images>
  <Image id="logo" src="images/logo.png" format="RGB565" compression="auto"/>
</Images>
~~~

先准备真实文件。Images 下的 src 是相对主工程的文件路径；显示时在 Screen 下放 `<Image id="mark" src="logo" width="48" height="48"/>`。背景图 pixmap 也填资源 id。图片和字体不要重名。多图切换用 images="offPic,onPic" 与 imageIndex="{enabled ? 1 : 0}"，列表最多 256 项，索引从 0 开始。

图片格式支持 auto、RGB332、RGB565、RGB888、ARGB2222、ARGB4444、ARGB8888、ARGB8565。需要透明背景时选合适的带 alpha 格式。压缩有 none、auto、rle、qoi。QOI 用 RGB565，ARGB8565 不支持 RLE。资源 storage 选 internal 或 external。外置项核对 assets.bin、assets.json 偏移和读取接口，同时测试透明边缘、加载 RAM 与首次显示时延。

## 出图验收

至少核对首页、次页、最长文案、数值上下边界、告警状态、禁用态和返回后的选中态。输入设备涉及焦点时再核对导航与编辑态。对比同一块屏、同一倍率和同一组变量。确认圆角边缘不溢出、图例不遮挡、文本无遮挡、颜色对比可读，点击区域没有被上层对象覆盖。

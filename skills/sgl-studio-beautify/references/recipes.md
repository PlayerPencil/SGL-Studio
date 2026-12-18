# 每种控件如何美化

按英文标签或中文名搜索。所有属性片段从配套的 [Atelier 工程](../assets/Atelier/project.xml) 读取。定位方法是先找 Screen.id，再找该页的控件 id。每节给出图鉴所用尺寸和一组示例外观。尺寸不是强制值。不要将一页代码整体替换到用户工程。

有外观字段时，第一行是 XML 起始标签内可合并的属性，第二行是桌面 MCP 的 attributes 对象。两行二选一。先检查同名动态表达式、主题、样式、背景图和控件语义。合并时替换同名属性，不允许 XML 重复键。没有可安全直接套用外观的控件只给素材和布局建议。每个示例都保留原图鉴的事件与数据来源，设备文件需要另备。

## 分类索引

- 基础控件 · Label、Button、Switch、Slider、Progress、Image
- 输入与选择 · Checkbox、Dropdown、Roller、Stepper、NumberKeyboard、Keyboard、TextEdit、Calendar
- 容器与导航 · Box、ScrollView、TabView、ViewList、TextList、Table、Menu、Window、WinSlate、Launcher、CoverFlow、StatusBar、MessageBox、Toast
- 动态仪表 · Arc、Chart、Gauge、Bar、Led、Battery、Charge、Scope、Spectrum、BarChart、PieChart、Spinner、AnalogClock、DigitalClock
- 静态绘制 · Rect、Line、Circle、Ring、Polygon、Curve、Canvas、RectExt、Ball
- 文本与图标 · LabelExt、SlimLabel、ArcLabel、Span、TextLine、TextBox、Icon
- 图像与媒体 · ImageExt、UnzipImage、Sprite、Gif、GifDec、Avi、QRCode、Barcode
- 文件系统 · FileBrowser、Explorer、FileDialog

## Label · 文本

图鉴定位 `dashboard / label2`，样例尺寸 380 × 40。

大数字与单位分层，数值变化时优先固定右边线，标题与说明左对齐。先用最长的负数和单位测字宽，再留两侧空白。

~~~text
color="#EFF6FF"
{"color": "#EFF6FF"}
~~~

验收时，测试 9、100、负号和缺字。原先的 bind、format、expr、动态 color 都要保留。

## Button · 按钮

图鉴定位 `dialog / nextPage`，样例尺寸 120 × 42。

同屏只突出最重要动作，返回和取消用次级底色。800×480 可从 120×44 起步，按下时改变明度，焦点增加轮廓，禁用同时弱化底色。

~~~text
variant="modern" radius="9" bg="#48E2C3" color="#0A1727" pressedBg="#28BEAA" focusedBorderColor="#B9DDFF" disabledBg="#43566F" disabledColor="#CDD7E4"
{"variant": "modern", "radius": "9", "bg": "#48E2C3", "color": "#0A1727", "pressedBg": "#28BEAA", "focusedBorderColor": "#B9DDFF", "disabledBg": "#43566F", "disabledColor": "#CDD7E4"}
~~~

验收时，逐一触摸按下和松开，再用键盘看焦点。保留点击动作，别为换色重写 Event。深色文字不可直接沿用到深色次按钮。

## Switch · 开关

图鉴定位 `parameters / switch6`，样例尺寸 76 × 38。

宽高约 2 比 1，白色滑钮与开关两种底色都要分明，状态还可由滑钮位置识别。标签和开关垂直居中对齐。

~~~text
variant="modern" color="#48E2C3" bg="#38546F" knobColor="#FFFFFF" knobMargin="3" focusedKnobColor="#FFCD77"
{"variant": "modern", "color": "#48E2C3", "bg": "#38546F", "knobColor": "#FFFFFF", "knobMargin": "3", "focusedKnobColor": "#FFCD77"}
~~~

验收时，检查关、开、焦点、禁用。双向开关不另加 Toggle。暗色背景下也要看得见关闭轨道。

## Slider · 滑块

图鉴定位 `dashboard / adjust`，样例尺寸 364 × 32。

把可拖动区域和视觉轨道区分开，32 至 40 高的水平控件可先用 6 像素轨道；读数放上方或末端。编辑态滑钮用暖色。

~~~text
variant="modern" color="#48E2C3" bg="#38546F" knobColor="#FFFFFF" thickness="6" radius="5" editingKnobColor="#FFCE78"
{"variant": "modern", "color": "#48E2C3", "bg": "#38546F", "knobColor": "#FFFFFF", "thickness": "6", "radius": "5", "editingKnobColor": "#FFCE78"}
~~~

验收时，拖到两端查滑钮裁切，观察数值及变色。不要改动 min、max、direction、mode 或触摸容差来修外观。

## Progress · 进度条

图鉴定位 `dashboard / progress10`，样例尺寸 360 × 18。

用一条平静的底轨和连续填充表达完成度。18 高可试 9 圆角与连续填充，fillGap 会造成分格，旁边写百分比。

~~~text
bg="#38546F" color="#48E2C3" radius="9" fillGap="0" fillRadius="0" fillWidth="64" fillAlpha="255" trackAlpha="255"
{"bg": "#38546F", "color": "#48E2C3", "radius": "9", "fillGap": "0", "fillRadius": "0", "fillWidth": "64", "fillAlpha": "255", "trackAlpha": "255"}
~~~

验收时，核对 0、1、50、99、100，极小值不能看似大段进度。不要把无交互的进度条画上拖动手柄。

## Image · 图片

图鉴定位 `pictures / image4`，样例尺寸 92 × 92。

先处理素材比例、透明边缘和原始分辨率。图标放在统一方框中按视觉重心居中，细线图标在目标尺寸取整。

~~~text
alpha="255"
{"alpha": "255"}
~~~

验收时，分别叠在浅底和深底看毛边。保持 src、images、imageIndex 及顺序，不要为变色把业务图片替换成其他图。

## Checkbox · 复选框

图鉴定位 `parameters / check`，样例尺寸 190 × 40。

用勾形加底色传达选中，标签与勾框保留一段空隙。配对选项按勾框左边线排齐。

~~~text
bg="#48E2C3" color="#EFF6FF" checkColor="#0A1727" radius="4" focusedColor="#FFCC79"
{"bg": "#48E2C3", "color": "#EFF6FF", "checkColor": "#0A1727", "radius": "4", "focusedColor": "#FFCC79"}
~~~

验收时，选中与取消都检查文字和框，键盘焦点与选中通过不同线索表达。特别检查实机勾色。

## Dropdown · 下拉框

图鉴定位 `parameters / choice`，样例尺寸 206 × 42。

收起状态像输入框，展开选中行用更亮底色，右端为箭头留空。长选项需要更宽弹层或缩短可见文案。

~~~text
color="#EFF6FF" bg="#142A42" selectedColor="#20635F" radius="8" borderWidth="1" borderColor="#34506A"
{"color": "#EFF6FF", "bg": "#142A42", "selectedColor": "#20635F", "radius": "8", "borderWidth": "1", "borderColor": "#34506A"}
~~~

验收时，展开到屏幕底部检查裁切、前后层级和最末项。禁止为美化重排 items 而改变索引含义。

## Roller · 滚轮

图鉴定位 `parameters / roll`，样例尺寸 160 × 143。

中间选中带是视觉基准，建议奇数行，数字滚轮按列对齐，单位放固定外侧。

~~~text
color="#EFF6FF" bg="#142A42" selectedColor="#20635F" radius="9" borderColor="#34506A" borderWidth="1"
{"color": "#EFF6FF", "bg": "#142A42", "selectedColor": "#20635F", "radius": "9", "borderColor": "#34506A", "borderWidth": "1"}
~~~

验收时，检查首项、尾项能否对准中间和焦点状态。改变行数会影响操作，先确认用途。

## Stepper · 步进器

图鉴定位 `parameters / step`，样例尺寸 245 × 46。

中间读数区固定宽度，加减按钮对称，符号比底色亮。含小数时先按最长值和负号测量。

~~~text
color="#EFF6FF" bg="#142A42" radius="8" buttonColor="#234B61" signColor="#48E2C3" borderWidth="1" borderColor="#34506A"
{"color": "#EFF6FF", "bg": "#142A42", "radius": "8", "buttonColor": "#234B61", "signColor": "#48E2C3", "borderWidth": "1", "borderColor": "#34506A"}
~~~

验收时，在上下限点击，检查按钮命中与文本抖动。保留 step、decimals 和范围，颜色变化不能暗示越界可选。

## NumberKeyboard · 数字键盘

图鉴定位 `inputPad / pad`，样例尺寸 218 × 210。

按 4 列 5 行估算有效键面，统一间距，输入回显独占上方一行。小屏优先保证按键尺寸，再加圆角。

~~~text
bg="#142A42" color="#EFF6FF" buttonColor="#233F5D" buttonRadius="5" buttonBorderWidth="1" buttonBorderColor="#34506A" buttonMargin="4" radius="10"
{"bg": "#142A42", "color": "#EFF6FF", "buttonColor": "#233F5D", "buttonRadius": "5", "buttonBorderWidth": "1", "buttonBorderColor": "#34506A", "buttonMargin": "4", "radius": "10"}
~~~

验收时，检查全部边缘键、连续输入、删除和回写。当前锁定版原生预览的退格和确认图标有杂点，原图鉴亦可复现，XML 调色无法修复底层位图。只给数字键盘设置 buttonMargin，保留 target 和 onKey。

## Keyboard · 键盘

图鉴定位 `inputPad / keyboard5`，样例尺寸 464 × 210。

字母键比数字键密，减少外框和圆角，给空格和功能键留宽。输入框与键盘对齐，不用复杂背景纹理。

~~~text
bg="#142A42" color="#EFF6FF" buttonColor="#233F5D" buttonRadius="4" buttonBorderWidth="1" buttonBorderColor="#34506A" radius="10"
{"bg": "#142A42", "color": "#EFF6FF", "buttonColor": "#233F5D", "buttonRadius": "4", "buttonBorderWidth": "1", "buttonBorderColor": "#34506A", "radius": "10"}
~~~

验收时，实测最窄键和长键名，检查输入焦点、大小写与回调。此类型没有 buttonMargin 字段。

## TextEdit · 文本输入

图鉴定位 `inputPad / field`，样例尺寸 464 × 60。

用与键盘相关联的内嵌底色，输入框和键盘宽度协调，提示说明用独立标签放在上方。

~~~text
bg="#233F5D" color="#EFF6FF" radius="7"
{"bg": "#233F5D", "color": "#EFF6FF", "radius": "7"}
~~~

验收时，空文本和长文本都要能看清光标，核对 target。不能靠美化添加不支持的字符串双向绑定。

## Calendar · 日历

图鉴定位 `timePanel / calendar6`，样例尺寸 414 × 300。

原生星期标题为深色，改浅色面板后再按七列预留星期和日期宽度，给月份标题留独立高度。缺少独立日期配色字段时靠外围标题与留白建立层级。

~~~text
bg="#D1E5F3" color="#112944"
{"bg": "#D1E5F3", "color": "#112944"}
~~~

验收时，用 28、30、31 天及跨月页面核对六行空间，别用改变日期值来迁就版式。

## Box · 容器

图鉴定位 `containers / box4`，样例尺寸 360 × 149。

把功能相关的几项装进同一块平面，外沿和内部文字基线对齐。只有在内容确实是子节点时才按局部坐标排。

~~~text
bg="#142A42" radius="12"
{"bg": "#142A42", "radius": "12"}
~~~

验收时，检查整棵子树，避免把相邻同级控件误移入容器。圆角附近为子项留安全距离。

## ScrollView · 滚动视图

图鉴定位 `containers / scrollview6`，样例尺寸 360 × 149。

让首屏底部露出一部分后续内容，提示可滚动。内容区和固定导航之间留清晰边界。

~~~text
bg="#142A42" radius="10"
{"bg": "#142A42", "radius": "10"}
~~~

验收时，必须滑到最后一项检查，contentHeight 与实际子项底边对应。不要以缩小内容高度掩盖溢出。

## TabView · 选项卡

图鉴定位 `parameters / tab`，样例尺寸 254 × 130。

此版选中标签有固定深色字，先选浅底。每个标签分得相近宽度，保持短标题和统一字重，用主色突出当前项。与页面顶部导航避免重复强调。

~~~text
bg="#BFD8E9" color="#194A66"
{"bg": "#BFD8E9", "color": "#194A66"}
~~~

验收时，验证每一页签、最后一项、初始选中和回写；不支持的下划线字段不要臆造。

## ViewList · 视图列表

图鉴定位 `documents / viewlist6`，样例尺寸 238 × 250。

整组只有一个外框，行内对齐，避免每项叠卡片。选中项如果引擎没有单独颜色，就用旁边详情区域明确当前对象。

~~~text
bg="#142A42" color="#EFF6FF" radius="10"
{"bg": "#142A42", "color": "#EFF6FF", "radius": "10"}
~~~

验收时，长列表检查滚动末尾及高亮对比，不能把 Dropdown 的 selectedColor 硬套进来。

## TextList · 文字列表

图鉴定位 `documents / textlist4`，样例尺寸 238 × 250。

以纯文本和规则行距为主，长名称优先分配宽度；弱化容器外观，让行文案最清楚。

~~~text
bg="#142A42" color="#EFF6FF" radius="8"
{"bg": "#142A42", "color": "#EFF6FF", "radius": "8"}
~~~

验收时，检查最宽一项和符号。保留原分隔符与顺序，不要在列表文字中随意插入换行。

## Table · 表格

图鉴定位 `documents / table8`，样例尺寸 238 × 250。

先确定列数和每列真实内容。表头比正文深浅相差一级，弱分隔配隔行色，名称左对齐、状态居中、数值右对齐。示例是 238 宽两列。

~~~text
bg="#142A42" color="#EFF6FF" header="true" headerColor="#233F5D" zebra="true" lineColor="#34506A" lineWidth="1" cellPadding="7" selectedColor="#20635F" selectedTextColor="#FFFFFF" borderWidth="1" borderColor="#34506A" columnWidths="118,118" columnAlign="left,center" rowHeight="42"
{"bg": "#142A42", "color": "#EFF6FF", "header": "true", "headerColor": "#233F5D", "zebra": "true", "lineColor": "#34506A", "lineWidth": "1", "cellPadding": "7", "selectedColor": "#20635F", "selectedTextColor": "#FFFFFF", "borderWidth": "1", "borderColor": "#34506A", "columnWidths": "118,118", "columnAlign": "left,center", "rowHeight": "42"}
~~~

验收时，columnWidths、columnAlign 的项数必须对应 columns，不能照抄两列参数到三列表。已有首行确实是标题才能启用 header。

## Menu · 菜单

图鉴定位 `navPanel / menu5`，样例尺寸 240 × 227。

用短标题命名当前层级，菜单正文统一左对齐和字号。深层导航另留清晰返回入口。示例预留右侧子菜单空间，width 需按所在页单独计算。

~~~text
bg="#142A42" color="#EFF6FF" x="324" width="240"
{"bg": "#142A42", "color": "#EFF6FF", "x": "324", "width": "240"}
~~~

验收时，用真实触摸检查选中和返回，菜单内部栈与 Studio 页面路由分开验证。

## Window · 窗口

图鉴定位 `containers / window9`，样例尺寸 360 × 149。

标题区和内容区留出明确间隔，主窗口与外背景靠明度区分，避免过多描边。

~~~text
bg="#142A42" color="#EFF6FF" radius="12"
{"bg": "#142A42", "color": "#EFF6FF", "radius": "12"}
~~~

验收时，检查首个子控件与标题栏是否相撞。窗口移动后仍需可关闭和返回。

## WinSlate · 窗格

图鉴定位 `containers / winslate11`，样例尺寸 360 × 149。

原生白色标题栏应配深色字。并列窗格使用相同底色、标题基线和内边距，靠间隙分区。可与相邻 Window 同色。

~~~text
bg="#142A42" color="#0A1727"
{"bg": "#142A42", "color": "#0A1727"}
~~~

验收时，检查子项坐标。没有 radius 字段，不要为圆角增加会拦截触摸的覆盖层。

## Launcher · 启动器

图鉴定位 `navPanel / launcher6`，样例尺寸 280 × 102。

入口保持相同占位和短名称，常用项放易触位置需先核对原导航意图。深色底上保持符号与文字清楚。

~~~text
bg="#CFE1F2" color="#0A1727" width="280"
{"bg": "#CFE1F2", "color": "#0A1727", "width": "280"}
~~~

验收时，逐项点击检查真实动作。示例未启动外部应用，不要凭图标声称已支持业务。

## CoverFlow · 卡片流

图鉴定位 `pictures / coverflow14`，样例尺寸 624 × 128。

统一封面宽高比、中心主体和边缘安全区，左右适当露出下一张。通过素材和间距形成主次。

~~~text
radius="10"
{"radius": "10"}
~~~

验收时，滚动到首尾看图片裁切与焦点组，检查额外位图资源开销，不能用无效背景参数改卡片。

## StatusBar · 状态栏

图鉴定位 `navPanel / statusbar4`，样例尺寸 752 × 40。

把时间、连接、状态组织为稳定的横条。正常状态不占主读数的视觉位置，告警同时提供文本。

~~~text
color="#48E2C3" bg="#142A42"
{"color": "#48E2C3", "bg": "#142A42"}
~~~

验收时，测试最长状态和中英文切换，不用空格硬撑多列；需要独立刷新时另用多个绑定标签。

## MessageBox · 消息框

图鉴定位 `dialog / messagebox4`，样例尺寸 440 × 190。

原生标题默认深色，优先用浅底。对话框标题明确对象，正文交代后果，四周留出背景，控制宽度以保持短行。

~~~text
color="#0A1727" bg="#CFE1F2" radius="14"
{"color": "#0A1727", "bg": "#CFE1F2", "radius": "14"}
~~~

验收时，核对遮挡、确认与取消、长句和焦点默认项。保留原文和危险操作语义，不把确认伪装成返回。

## Toast · 提示条

图鉴定位 `navPanel / toast8`，样例尺寸 192 × 40。

短反馈使用一行高对比文字，放在不遮挡当前操作的位置，外围同屏只出现一个主要提示。

~~~text
color="#FFFFFF" bg="#20635F"
{"color": "#FFFFFF", "bg": "#20635F"}
~~~

验收时，检查弹出和消失两帧。duration 是交互时长，纯视觉请求不改。关键故障不要只靠短提示。

## Arc · 圆弧

图鉴定位 `reports / arc14`，样例尺寸 124 × 124。

弧线缺口对准下方说明，中心留出读数。直径 124 时先试 10 像素厚度，圆弧边缘和文字保持距离。

~~~text
color="#48E2C3" bg="#38546F" thickness="10"
{"color": "#48E2C3", "bg": "#38546F", "thickness": "10"}
~~~

验收时，核对起点、终点和方向，厚度不超过短边减一的一半。不可为对称而更改量程意义。

## Chart · 曲线图

图鉴定位 `reports / chart4`，样例尺寸 237 × 124。

主曲线使用清晰线色，网格和面积填充降低对比。多序列先区分线色，减少填充与点标记。重要数据保留原始峰形。

~~~text
variant="modern" color="#48E2C3" bg="#142A42" grid="true" gridColor="#6485A3" gridAlpha="55" lineWidth="2" fill="true" fillAlpha="40" pointSize="3"
{"variant": "modern", "color": "#48E2C3", "bg": "#142A42", "grid": "true", "gridColor": "#6485A3", "gridAlpha": "55", "lineWidth": "2", "fill": "true", "fillAlpha": "40", "pointSize": "3"}
~~~

验收时，用突变、极值、平线验证可读性。不要改变 points、history、series、量程或采样频率来制造好看的走势。

## Gauge · 仪表盘

图鉴定位 `dashboard / gauge5`，样例尺寸 218 × 218。

正方形表盘留边，主刻度和指针最醒目，读数与指针不相撞。小表盘减少数字密度，阈值在业务已定义时才突出。

~~~text
variant="modern" color="#48E2C3" bg="#142A42" pointerColor="#FFFFFF" scaleColor="#ABC3DA" hubColor="#48E2C3" textColor="#EFF6FF" arcWidth="8" pointerWidth="3" scaleWidth="2" scaleLength="8" hubRadius="6"
{"variant": "modern", "color": "#48E2C3", "bg": "#142A42", "pointerColor": "#FFFFFF", "scaleColor": "#ABC3DA", "hubColor": "#48E2C3", "textColor": "#EFF6FF", "arcWidth": "8", "pointerWidth": "3", "scaleWidth": "2", "scaleLength": "8", "hubRadius": "6"}
~~~

验收时，测最小、中点、最大和警戒附近。禁止发明 warningValue；查看旋转指针是否擦不干净，检查刷新开销。

## Bar · 条形进度

图鉴定位 `dashboard / bar9`，样例尺寸 360 × 18。

条形进度适合多行量值比较，统一底轨宽度和起点。细条圆角不超过半高。

~~~text
color="#77ACFF" bg="#38546F" radius="7"
{"color": "#77ACFF", "bg": "#38546F", "radius": "7"}
~~~

验收时，验证不同数据同量程再比较，防止圆角让低值看不出差异。

## Led · 指示灯

图鉴定位 `parameters / led5`，样例尺寸 40 × 40。

用面积小的状态灯搭配明确的文字或图形，关态仍保留轮廓，避免过亮的常亮灯抢占标题。

~~~text
color="#48E2C3" bg="#38546F"
{"color": "#48E2C3", "bg": "#38546F"}
~~~

验收时，同时测 0、1，若仅凭红绿无法区分则由相邻标签补充描述，不用额外高频动画。

## Battery · 电池

图鉴定位 `dashboard / battery7`，样例尺寸 142 × 67。

电池轮廓、端子和电量分格要清楚，分段数量按显示宽度选，低电量使用警示色同时保留百分比。

~~~text
variant="modern" bg="#0A1727" color="#48E2C3" borderColor="#ABC3DA" lowColor="#FF776F" mediumColor="#FFCC79" highColor="#48E2C3" chargingColor="#77ACFF" textColor="#FFFFFF" cells="5"
{"variant": "modern", "bg": "#0A1727", "color": "#48E2C3", "borderColor": "#ABC3DA", "lowColor": "#FF776F", "mediumColor": "#FFCC79", "highColor": "#48E2C3", "chargingColor": "#77ACFF", "textColor": "#FFFFFF", "cells": "5"}
~~~

验收时，检查 0、低电、中间、满电及正在充电。分格是视觉设置，不能改写项目原本代表真实电芯数量的语义。

## Charge · 充电动画

图鉴定位 `dashboard / charge8`，样例尺寸 127 × 78。

充电动画与静态 Battery 区分，把流动效果限于一个区域，旁边文字保持稳定。

~~~text
color="#77ACFF" bg="#142A42"
{"color": "#77ACFF", "bg": "#142A42"}
~~~

验收时，核对低电和满电帧，检查动态刷新与周围数值是否闪烁，不改变充电标志。

## Scope · 示波器

图鉴定位 `reports / scope6`，样例尺寸 237 × 124。

示波波形用深底亮线，留出峰谷空间。需要单位、周期或量程时在外围增加标注。

~~~text
color="#48E2C3" bg="#142A42"
{"color": "#48E2C3", "bg": "#142A42"}
~~~

验收时，高低峰测试看是否截顶，保留 history 顺序。避免在波形前加装饰网格遮线。

## Spectrum · 频谱

图鉴定位 `reports / spectrum8`，样例尺寸 237 × 124。

频谱柱统一基线和颜色，频段较多时优先增加绘图区宽度，标注置于图外。

~~~text
color="#77ACFF"
{"color": "#77ACFF"}
~~~

验收时，检查最窄柱与相邻柱间隙。该控件示例用预置 values，不应暗示正在实时采集。

## BarChart · 柱状图

图鉴定位 `reports / barchart10`，样例尺寸 237 × 124。

柱状图留足底部标签高度，柱宽与间距形成清晰分组；一个指标优先单色。

~~~text
color="#77ACFF" bg="#142A42"
{"color": "#77ACFF", "bg": "#142A42"}
~~~

验收时，核对最大柱、最小柱和基线，保留原数据次序，别为美观把原值排序。

## PieChart · 饼图

图鉴定位 `reports / piechart12`，样例尺寸 124 × 124。

保持正方形，预留独立图例区域，扇区过多时建议旁列数值。

~~~text
color="#48E2C3"
{"color": "#48E2C3"}
~~~

验收时，按原始比例检查小扇区，不能擅自删并数据。只有单个颜色入口时不要发明逐段调色数组。

## Spinner · 加载动画

图鉴定位 `navPanel / spinner7`，样例尺寸 68 × 68。

把加载指示缩到局部区域，环厚与直径匹配，旁边说明正在执行什么。

~~~text
color="#48E2C3" thickness="5" x="130"
{"color": "#48E2C3", "thickness": "5", "x": "130"}
~~~

验收时，看动画能否及时停止，检查低端机 CPU。保留 period，不把动画当实际百分比。

## AnalogClock · 模拟时钟

图鉴定位 `timePanel / analogclock4`，样例尺寸 189 × 189。

表盘保持正圆，四侧留等宽空白，指针和刻度对比清楚，避免数字压在边界。

~~~text
bg="#142A42" color="#EFF6FF"
{"bg": "#142A42", "color": "#EFF6FF"}
~~~

验收时，用指针接近重叠与整点姿态核对。底层未暴露的独立针色不要假设可用。

## DigitalClock · 数字时钟

图鉴定位 `timePanel / digitalclock5`，样例尺寸 232 × 60。

使用等宽数字，按最长时间串固定占位，冒号与各数字基线一致。

~~~text
color="#48E2C3" bg="#142A42" radius="9"
{"color": "#48E2C3", "bg": "#142A42", "radius": "9"}
~~~

验收时，从 09 到 10 或 59 到 00 检查跳动和裁切。仅调显示，不在项目里改时间来美化。

## Rect · 矩形

图鉴定位 `dashboard / rect4`，样例尺寸 302 × 310。

面板底色比画布亮一级，大容器圆角略大于内部按钮。优先用单色和间隙分区，避免每一层都加阴影。

~~~text
bg="#142A42" radius="14"
{"bg": "#142A42", "radius": "14"}
~~~

验收时，看四角与子控件的距离。无子项的装饰矩形不能盖住按钮；窄装饰条只用小圆角。

## Line · 线条

图鉴定位 `dashboard / line3`，样例尺寸 752 × 1。

分割线贴齐内容左右边界，次要分隔用一像素低对比颜色。参考线可用虚线但不要和数据线混淆。

~~~text
color="#34506A" thickness="1"
{"color": "#34506A", "thickness": "1"}
~~~

验收时，检查目标分辨率下连续性、端点和方向。x2、y2 会改线段几何，默认保留。

## Circle · 圆

图鉴定位 `shapes / circle4`，样例尺寸 118 × 118。

圆点适合状态或强调，宽高相等，以中心对齐旁边文字的可见区域。大圆形只保留一处主视觉。

~~~text
color="#48E2C3"
{"color": "#48E2C3"}
~~~

验收时，检查是否被容器裁切以及不同缩放下是否像椭圆。无 bg 字段，负空间由父容器控制。

## Ring · 圆环

图鉴定位 `shapes / ring6`，样例尺寸 118 × 118。

静态圆环厚度可从直径的约十六分之一开始，中心放图标或读数时避免与内沿相碰。

~~~text
color="#77ACFF" thickness="7"
{"color": "#77ACFF", "thickness": "7"}
~~~

验收时，圆环没有数据绑定进度语义。需要可变扫角时建议 Arc，未经允许不替换控件类型。

## Polygon · 多边形

图鉴定位 `shapes / polygon8`，样例尺寸 118 × 118。

用简单轮廓和统一包围盒，成组多边形靠视觉中心对齐。颜色优先取已有状态或强调色。

~~~text
color="#48E2C3"
{"color": "#48E2C3"}
~~~

验收时，vertices 决定形状，保持原意。不能把该字段当作任意 SVG 路径或将警示符号改为装饰。

## Curve · 曲线

图鉴定位 `shapes / curve10`，样例尺寸 118 × 118。

曲线用于装饰或示意时线宽保持统一，转折附近留出半个线宽，尽量避免底图干扰。

~~~text
color="#77ACFF" thickness="3"
{"color": "#77ACFF", "thickness": "3"}
~~~

验收时，示例节点由绘制实现决定，字段只有颜色与线宽。改路径需要核对生成器能力。

## Canvas · 画布

图鉴定位 `shapes / canvas12`，样例尺寸 118 × 118。

先确定画布背景和前景笔色，周围正文和单位用独立标签。动态绘制限制在必要区域。

~~~text
bg="#142A42" color="#48E2C3"
{"bg": "#142A42", "color": "#48E2C3"}
~~~

验收时，原生确认真实画笔效果。XML 不暴露任意绘图命令，避免默认申请全屏中间位图。

## RectExt · 多圆角矩形

图鉴定位 `shapes / rectext14`，样例尺寸 118 × 118。

当卡片代表一组的首尾时只圆外侧角，独立样例可用对角呼应。TL、TR、BL、BR 依次为左上、右上、左下、右下。

~~~text
bg="#233F5D" radiusTL="20" radiusTR="4" radiusBL="4" radiusBR="20"
{"bg": "#233F5D", "radiusTL": "20", "radiusTR": "4", "radiusBL": "4", "radiusBR": "20"}
~~~

验收时，让每边两角半径之和不大于边长。不要套用普通 Rect 的 radius 或假设能装子控件。

## Ball · 球体

图鉴定位 `shapes / ball16`，样例尺寸 118 × 118。

用中等亮度主色保留球体高光层次，底色贴近其周围面板。不要把每个状态都做成立体球。

~~~text
color="#77ACFF" bg="#142A42"
{"color": "#77ACFF", "bg": "#142A42"}
~~~

验收时，检查实机色阶和四角底色是否形成突兀色块，保证图形中心没有偏移。

## LabelExt · 旋转文本

图鉴定位 `textLab / labelext4`，样例尺寸 231 × 110。

旋转文字用于小范围标注，优先缩短文案并预留旋转后的外接矩形。主读数仍建议水平排。

~~~text
color="#EFF6FF" bg="#142A42"
{"color": "#EFF6FF", "bg": "#142A42"}
~~~

验收时，保持原 rotation 方向和语义，测试最长字符串四角，检查背景色是否与父级匹配。

## SlimLabel · 紧凑文本

图鉴定位 `textLab / slimlabel6`，样例尺寸 231 × 110。

紧凑文本用于辅助标记，优先提高前景与父背景的反差，数字或字母过密时先增加横向空间。

~~~text
color="#ABC3DA"
{"color": "#ABC3DA"}
~~~

验收时，没有独立底色和圆角。用真实小字号检查 0、O、1、I 以及汉字笔画。

## ArcLabel · 弧形文本

图鉴定位 `textLab / arclabel8`，样例尺寸 231 × 90。

弧形文字和表盘共用视觉中心，短词优先，预留内外圈间距，避免和刻度重叠。

~~~text
color="#48E2C3" angle="10" y="90" height="90"
{"color": "#48E2C3", "angle": "10", "y": "90", "height": "90"}
~~~

验收时，angle 影响排布，只在确认方向后修改。原生截图核对首尾字符朝向和裁切。

## Span · 混排文本

图鉴定位 `textLab / span10`，样例尺寸 231 × 110。

混排信息先确定主文案颜色，单位或说明弱一级。需要多段独立颜色时先确认真实接口。

~~~text
color="#EFF6FF" bg="#142A42"
{"color": "#EFF6FF", "bg": "#142A42"}
~~~

验收时，该版面板只提供整段文字、字体、颜色和背景。分段效果不满足时提出多个 Label 的方案，不能虚构富文本标签。

## TextLine · 单行文本

图鉴定位 `textLab / textline12`，样例尺寸 231 × 110。

单行标题保持清楚的左右空隙，最长值优先在固定宽度中显示。辅助说明另起一行。

~~~text
color="#EFF6FF" bg="#142A42"
{"color": "#EFF6FF", "bg": "#142A42"}
~~~

验收时，检查溢出和基线。不要把 Label 的滚动参数套到 TextLine。

## TextBox · 文本框

图鉴定位 `textLab / textbox14`，样例尺寸 231 × 110。

用于说明时留出段落呼吸空间，正文底色比主背景略亮，外框和标题对齐。

~~~text
color="#EFF6FF" bg="#142A42" radius="9"
{"color": "#EFF6FF", "bg": "#142A42", "radius": "9"}
~~~

验收时，长段落和换行需原生确认。没有行高或内边距字段时调整可用区域，不编造 CSS。

## Icon · 图标

图鉴定位 `shapes / icon18`，样例尺寸 118 × 118。

图标应与动作一致，同层级图标同色同占位。支持 diamond、check、play、pause、back、home，彩色图标旁仍留文本说明。

~~~text
color="#77ACFF"
{"color": "#77ACFF"}
~~~

验收时，保留已有 glyph 语义，核对原生实际像素尺寸。不要以为只增大外框就会得到高分辨率矢量图。

## ImageExt · 旋转图片

图鉴定位 `pictures / imageext6`，样例尺寸 92 × 92。

旋转图片要先按角度估算外接框，再缩放让四角留空。示例为 30 度，85 是样例缩放值，不能直接套在不同图形上。

~~~text
scale="85"
{"scale": "85"}
~~~

验收时，检查原素材中心、旋转裁切和透明边缘。rotation 为 0 至 360，scale 为 1 至 800。涉及业务指针时保留角度和比例映射。

## UnzipImage · 压缩图片

图鉴定位 `pictures / unzipimage8`，样例尺寸 92 × 92。

压缩图没有独立着色字段，靠源图像素、画布留白和背景选择统一外观。优先使用目标尺寸导出的清晰素材。

本例保留原控件参数。美化时优先检查素材、容器和留白。

验收时，保留 src，16 位模式验证解码、边缘与实际 RAM。仅有缩略图不代表实机解码正常。

## Sprite · 精灵图

图鉴定位 `pictures / sprite10`，样例尺寸 92 × 92。

统一每格尺寸、基准点和透明留边，素材中不要混用偏移的中心。图标序列按相同光源和线宽设计。

本例保留原控件参数。美化时优先检查素材、容器和留白。

验收时，只有 src 时从素材和外框入手。检查第一帧、末帧和循环交界，禁止擅改帧顺序或图集排布。

## Gif · GIF动画

图鉴定位 `pictures / gif12`，样例尺寸 92 × 92。

在源素材中统一背景和动画幅度，留固定外框防止抖动。避免把全屏背景做成持续解码动画。

本例保留原控件参数。美化时优先检查素材、容器和留白。

验收时，保留 interval、repeatCount、finishDelay 和完成回调。图鉴使用占位素材，必须另用有效多帧资源核验。

## GifDec · GIF解码

图鉴定位 `media / gifdec6`，样例尺寸 240 × 106。

解码控件的底色匹配容器，源文件四周留安全区，透明帧切换不能出现突兀黑块。

~~~text
bg="#142A42"
{"bg": "#142A42"}
~~~

验收时，16 位模式下检查设备 path、实际文件、循环与解码峰值。只有占位画面时标记未验收。

## Avi · AVI视频

图鉴定位 `media / avi7`，样例尺寸 240 × 106。

先按视频实际长宽比规划矩形，剩余区域用父背景留边。控制按钮放在视频外，避免叠加复杂刷新。

本例保留原控件参数。美化时优先检查素材、容器和留白。

验收时，保留 path、fps、loop、onLoad。支持 16 或 24 位，必须在可读介质上核对首帧、丢帧和音画需求。

## QRCode · 二维码

图鉴定位 `media / qrcode4`，样例尺寸 158 × 158。

用黑色码点配白色背景，保持正方形和清晰整像素模块，周围保留完整无干扰静区，禁止渐变和圆角遮盖码点。

~~~text
color="#000000" bg="#FFFFFF"
{"color": "#000000", "bg": "#FFFFFF"}
~~~

验收时，用真实数据和实屏扫码核对原文。留白应覆盖码制要求，不能为了融入深色主题反转颜色。

## Barcode · 条形码

图鉴定位 `media / barcode5`，样例尺寸 470 × 98。

保持水平长条、高对比黑白和左右静区。条宽尽量整数像素，文字与条纹之间留空。

~~~text
color="#000000" bg="#FFFFFF"
{"color": "#000000", "bg": "#FFFFFF"}
~~~

验收时，长短两组真实内容都要扫码，保留前导零和编码内容；换字体后不能压缩条纹高度。

## FileBrowser · 文件浏览

图鉴定位 `drives / filebrowser4`，样例尺寸 359 × 280。

路径栏弱一级，当前文件名最清晰；左侧图标统一占宽，选中行和背景有明显明度差。

~~~text
color="#EFF6FF" bg="#142A42" selectedColor="#20635F" pathColor="#254C6C" borderColor="#34506A" borderWidth="1" radius="8" iconWidth="22"
{"color": "#EFF6FF", "bg": "#142A42", "selectedColor": "#20635F", "pathColor": "#254C6C", "borderColor": "#34506A", "borderWidth": "1", "radius": "8", "iconWidth": "22"}
~~~

验收时，测试长路径、空目录和滚动后选中，保留 device 和 onSelect。设备没挂载时只验静态外框。

## Explorer · 资源浏览

图鉴定位 `drives / explorer5`，样例尺寸 359 × 280。

让目录层级、路径栏和文件区易区分，图标列与 FileBrowser 保持相同宽度，用选中底色定位操作对象。

~~~text
color="#EFF6FF" bg="#142A42" selectedColor="#20635F" pathColor="#254C6C" borderColor="#34506A" borderWidth="1" radius="8" iconWidth="22"
{"color": "#EFF6FF", "bg": "#142A42", "selectedColor": "#20635F", "pathColor": "#254C6C", "borderColor": "#34506A", "borderWidth": "1", "radius": "8", "iconWidth": "22"}
~~~

验收时，检查返回上级后焦点、路径截断及回调。不要仅凭桌面预览声称完成文件访问。

## FileDialog · 文件对话框

图鉴定位 `fileChoice / filedialog4`，样例尺寸 464 × 289。

与普通对话框对齐，给文件名区、路径区和操作栏分配空间。小屏优先保证选择和取消入口清楚。

~~~text
color="#EFF6FF" bg="#142A42" iconWidth="22"
{"color": "#EFF6FF", "bg": "#142A42", "iconWidth": "22"}
~~~

验收时，保留 device、directory 和 onConfirm。仅能设置已暴露的图标宽度与基础配色，不能照搬 Explorer 的行色和圆角。
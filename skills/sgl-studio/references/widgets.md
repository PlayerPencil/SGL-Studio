# 69 类控件检索手册

搜索二级标题的英文标签或中文名。字段来自 web/widgets.js 加载增强项后的属性面板，尺寸为新建参考值。实际示例取自 samples/WidgetGallery/project.xml，保留原始页面和控件 ID 便于反查。仅列首个实例的起始属性，嵌套内容与事件请查看原页面。复制时替换重复 ID 并核对坐标、资源、变量、目标控件、文件路径及回调。mark、card 是图片资源，power、level、entry、enabled 是图鉴变量。

通用几何用 id、x、y、width、height。主题、状态和焦点另看 xml.md、design.md、device.md。面板字段是候选项，组合仍须校验。无直接绑定也可能支持事件或表达式。TwoWay 需要显式添加 bind 与 mode。最终以 check 和原生验证为准。注意区分 Images 下的 Image 资源定义和 Screen 下的 Image 显示控件。

## Label · 文本

基础控件，参考尺寸 140 × 40。按内容选择字符串或数值。

属性候选 text、font、color、bg、align、radius、alpha、offsetX、scrollSpeed、bind、mode、format、decimals、expr。

图鉴页 dashboard，原元素无子节点。

~~~xml
<Label id="label2" x="38" y="12" width="380" height="40" text="01  /  LIVE POWER" align="left" font="consolas24" color="#E3EDFA" />
~~~

## Button · 按钮

基础控件，参考尺寸 140 × 46。无直接值绑定。

属性候选 text、font、color、bg、align、radius、alpha、borderWidth、borderColor、pixmap、gradientColor、shadowSize、shadowColor、variant。

图鉴页 dashboard，原元素包含子节点，下面仅示起始属性。

~~~xml
<Button id="prevPage" x="526" y="419" width="120" height="42" radius="8" text="&lt; PREV" font="consolas14" color="#E3EDFA" bg="#192C45" />
~~~

## Switch · 开关

基础控件，参考尺寸 64 × 32。布尔，支持 TwoWay。

属性候选 value、bind、mode、color、bg、radius、alpha、borderWidth、borderColor、knobColor、knobMargin、pixmap、variant。

图鉴页 parameters，原元素无子节点。

~~~xml
<Switch id="switch6" x="355" y="89" width="76" height="38" bind="enabled" mode="TwoWay" />
~~~

## Slider · 滑块

基础控件，参考尺寸 160 × 28。数值，支持 TwoWay。

属性候选 value、bind、mode、color、bg、radius、min、max、borderWidth、knobColor、direction、thickness、variant。

图鉴页 dashboard，原元素无子节点。

~~~xml
<Slider id="adjust" x="370" y="304" width="364" height="32" bind="power" mode="TwoWay" color="#40DCBE" />
~~~

## Progress · 进度条

基础控件，参考尺寸 160 × 18。数值。

属性候选 value、bind、mode、color、bg、radius、min、max、fillGap、fillRadius、fillWidth、fillAlpha、trackAlpha、borderWidth、borderColor、pixmap。

图鉴页 dashboard，原元素无子节点。

~~~xml
<Progress id="progress10" x="372" y="245" width="360" height="18" bind="power" color="#40DCBE" />
~~~

## Image · 图片

基础控件，参考尺寸 80 × 80。无直接值绑定。

属性候选 src、alpha、images、imageIndex。

图鉴页 pictures，原元素无子节点。

~~~xml
<Image id="image4" x="55" y="89" width="92" height="92" src="mark" />
~~~

## Checkbox · 复选框

输入与选择，参考尺寸 148 × 36。布尔，支持 TwoWay。

属性候选 text、font、color、bg、value、radius、checkColor、alpha。

图鉴页 parameters，原元素无子节点。

~~~xml
<Checkbox id="check" x="43" y="88" width="190" height="40" text="Enable" bind="enabled" mode="TwoWay" color="#E3EDFA" />
~~~

## Dropdown · 下拉框

输入与选择，参考尺寸 164 × 40。数值，支持 TwoWay。

属性候选 items、font、color、bg、radius、rows、value、selectedColor、borderColor、borderWidth、alpha。

图鉴页 parameters，原元素无子节点。

~~~xml
<Dropdown id="choice" x="42" y="195" width="206" height="42" items="Eco|Normal|Boost" rows="3" bind="level" mode="TwoWay" color="#E3EDFA" />
~~~

## Roller · 滚轮

输入与选择，参考尺寸 140 × 128。数值，支持 TwoWay。

属性候选 items、font、color、bg、radius、rows、value、selectedColor、borderColor、borderWidth、alpha。

图鉴页 parameters，原元素无子节点。

~~~xml
<Roller id="roll" x="309" y="191" width="160" height="143" items="Eco|Normal|Boost" bind="level" mode="TwoWay" color="#E3EDFA" />
~~~

## Stepper · 步进器

输入与选择，参考尺寸 182 × 42。数值，支持 TwoWay。

属性候选 font、color、bg、radius、value、min、max、step、decimals、buttonColor、signColor、borderColor、borderWidth。

图鉴页 parameters，原元素无子节点。

~~~xml
<Stepper id="step" x="500" y="85" width="245" height="46" step="5" bind="power" mode="TwoWay" color="#E3EDFA" />
~~~

## NumberKeyboard · 数字键盘

输入与选择，参考尺寸 168 × 182。数值，支持 TwoWay。

属性候选 font、color、bg、radius、target、buttonColor、buttonRadius、buttonBorderColor、buttonBorderWidth、borderColor、borderWidth、onKey、buttonMargin。

图鉴页 inputPad，原元素无子节点。

~~~xml
<NumberKeyboard id="pad" x="545" y="173" width="218" height="210" bind="entry" mode="TwoWay" target="field" />
~~~

## Keyboard · 键盘

输入与选择，参考尺寸 330 × 154。无直接值绑定。

属性候选 font、color、bg、radius、target、buttonColor、buttonRadius、buttonBorderColor、buttonBorderWidth、borderColor、borderWidth、onKey。

图鉴页 inputPad，原元素无子节点。

~~~xml
<Keyboard id="keyboard5" x="36" y="173" width="464" height="210" target="field" font="consolas14" />
~~~

## TextEdit · 文本输入

输入与选择，参考尺寸 186 × 38。无直接值绑定。

属性候选 text、font、color、bg、radius。

图鉴页 inputPad，原元素无子节点。

~~~xml
<TextEdit id="field" x="36" y="86" width="464" height="60" text="" color="#E3EDFA" />
~~~

## Calendar · 日历

输入与选择，参考尺寸 244 × 202。无直接值绑定。

属性候选 font、color、bg、year、month、day。

图鉴页 timePanel，原元素无子节点。

~~~xml
<Calendar id="calendar6" x="340" y="82" width="414" height="300" font="consolas14" year="2026" month="12" day="18" color="#E3EDFA" />
~~~

## Box · 容器

容器与导航，参考尺寸 234 × 144。无直接值绑定。

属性候选 bg、radius。

图鉴页 containers，原元素包含子节点，下面仅示起始属性。

~~~xml
<Box id="box4" x="26" y="80" width="360" height="149" bg="#192C45" />
~~~

## ScrollView · 滚动视图

容器与导航，参考尺寸 234 × 144。无直接值绑定。

属性候选 bg、radius、contentHeight。

图鉴页 containers，原元素包含子节点，下面仅示起始属性。

~~~xml
<ScrollView id="scrollview6" x="406" y="80" width="360" height="149" bg="#192C45" contentHeight="310" />
~~~

## TabView · 选项卡

容器与导航，参考尺寸 284 × 150。数值，支持 TwoWay。

属性候选 items、font、color、bg、value。

图鉴页 parameters，原元素无子节点。

~~~xml
<TabView id="tab" x="502" y="195" width="254" height="130" items="Eco|Normal|Boost" bind="level" mode="TwoWay" font="consolas14" color="#E3EDFA" />
~~~

## ViewList · 虚拟列表

容器与导航，参考尺寸 234 × 144。可使用 int32 变量双向绑定选中下标。第一行下标为 0，建议把变量范围设为 0 至总数减 1。按键操作指定 focusOrder，进入编辑后旋转 EC11 逐行选择，退出编辑后可切换焦点。

属性候选 items、itemCount、rowHeight、font、color、bg、selectedColor、radius、value、bind、mode、focusOrder。静态 items 使用竖线分隔，每项最多 63 个 UTF-8 字节。编号模式仅填 itemCount，按需生成 Item 0、Item 1 等文本。两种模式不能混用，上限均为 65535 条。静态内容占用 Flash，运行时只缓存可见窗口和预取行。未指定 rowHeight 时 SGL 行高为 40 像素，行间距 2 像素。

~~~xml
<ViewList id="records" x="0" y="0" width="300" height="202" rowHeight="38" itemCount="2000" bind="selected" mode="TwoWay" focusOrder="1" selectedColor="#26556B" />
~~~

图鉴页 documents，原元素无子节点。

~~~xml
<ViewList id="viewlist6" x="280" y="92" width="238" height="250" items="UART A|UART B|USB|CAN|SPI" color="#E3EDFA" font="consolas14" bg="#192C45" />
~~~

## TextList · 文字列表

容器与导航，参考尺寸 234 × 144。无直接值绑定。

属性候选 items、font、color、bg、radius。

图鉴页 documents，原元素无子节点。

~~~xml
<TextList id="textlist4" x="26" y="92" width="238" height="250" items="UART A|UART B|USB|CAN|SPI" color="#E3EDFA" font="consolas14" bg="#192C45" />
~~~

## Table · 表格

容器与导航，参考尺寸 234 × 144。无直接值绑定。

属性候选 items、font、color、bg、columns、rowHeight、header、zebra、cellPadding、headerColor、lineColor、lineWidth、selectedColor、selectedTextColor、selectedRow、borderColor、borderWidth、columnWidths、columnAlign。

图鉴页 documents，原元素无子节点。

~~~xml
<Table id="table8" x="534" y="92" width="238" height="250" items="Port|Mode|COM1|TX|COM2|RX|USB|Auto|CAN|Idle" color="#E3EDFA" font="consolas14" bg="#192C45" />
~~~

## Menu · 菜单

容器与导航，参考尺寸 234 × 144。无直接值绑定。

属性候选 items、font、color、bg、title。

图鉴页 navPanel，原元素无子节点。

~~~xml
<Menu id="menu5" x="500" y="145" width="276" height="227" items="Profile|Network|System" title="Device" color="#E3EDFA" font="consolas14" />
~~~

## Window · 窗口

容器与导航，参考尺寸 234 × 144。无直接值绑定。

属性候选 title、font、color、bg、radius。

图鉴页 containers，原元素包含子节点，下面仅示起始属性。

~~~xml
<Window id="window9" x="26" y="244" width="360" height="149" bg="#192C45" title="Window" font="consolas14" color="#E3EDFA" />
~~~

## WinSlate · 窗格

容器与导航，参考尺寸 234 × 144。无直接值绑定。

属性候选 title、font、color、bg。

图鉴页 containers，原元素包含子节点，下面仅示起始属性。

~~~xml
<WinSlate id="winslate11" x="406" y="244" width="360" height="149" bg="#192C45" title="WinSlate" font="consolas14" color="#E3EDFA" />
~~~

## Launcher · 启动器

容器与导航，参考尺寸 234 × 144。无直接值绑定。

属性候选 items、color、bg。

图鉴页 navPanel，原元素无子节点。

~~~xml
<Launcher id="launcher6" x="24" y="147" width="450" height="102" items="Home|Logs|Tools" color="#E3EDFA" />
~~~

## CoverFlow · 卡片流

容器与导航，参考尺寸 234 × 144。无直接值绑定。

属性候选 items、radius。

图鉴页 pictures，原元素无子节点。

~~~xml
<CoverFlow id="coverflow14" x="88" y="241" width="624" height="128" items="card|card|card" />
~~~

## StatusBar · 状态栏

容器与导航，参考尺寸 300 × 36。无直接值绑定。

属性候选 text、font、color、bg。

图鉴页 navPanel，原元素无子节点。

~~~xml
<StatusBar id="statusbar4" x="24" y="79" width="752" height="40" text="LIVE     12:30     READY" font="consolas14" color="#40DCBE" />
~~~

## MessageBox · 消息框

容器与导航，参考尺寸 234 × 144。无直接值绑定。

属性候选 title、text、font、color、bg、radius。

图鉴页 dialog，原元素无子节点。

~~~xml
<MessageBox id="messagebox4" x="180" y="130" width="440" height="190" title="SGL Studio" text="Keep current settings?" font="consolas24" color="#E3EDFA" />
~~~

## Toast · 提示条

容器与导航，参考尺寸 196 × 40。无直接值绑定。

属性候选 text、font、color、bg、duration。

图鉴页 navPanel，原元素无子节点。

~~~xml
<Toast id="toast8" x="132" y="251" width="192" height="40" text="Gallery ready" duration="2500" font="consolas14" />
~~~

## Arc · 圆弧

动态仪表，参考尺寸 128 × 128。数值。

属性候选 value、bind、mode、color、bg、min、max、alpha、startAngle、sweep、thickness、arcMode。

图鉴页 reports，原元素无子节点。

~~~xml
<Arc id="arc14" x="586" y="240" width="124" height="124" color="#40DCBE" bind="power" startAngle="135" sweep="270" thickness="9" />
~~~

## Chart · 曲线图

动态仪表，参考尺寸 300 × 110。数值。

属性候选 value、bind、mode、color、bg、min、max、points、history、series、seriesColors、grid、axisLabels、lineWidth、plotMode、fill、font、gridColor、gridAlpha、gridDashed、axisColor、axisTicks、xStep、yStep、pointShape、pointSize、fillAlpha、borderColor、openAnim、variant。

图鉴页 reports，原元素无子节点。

~~~xml
<Chart id="chart4" x="24" y="74" width="237" height="124" color="#40DCBE" bind="power" history="10,12,21,33,24,42,67,59,55,40,54,66" points="13" />
~~~

## Gauge · 仪表盘

动态仪表，参考尺寸 160 × 160。数值。

属性候选 font、bg、color、value、min、max、pointerColor、scaleColor、hubColor、textColor、arcWidth、pointerWidth、scaleWidth、scaleLength、hubRadius、startAngle、sweep、scaleAngle、scaleStep、textInterval、warningValue、variant。

图鉴页 dashboard，原元素无子节点。

~~~xml
<Gauge id="gauge5" x="66" y="91" width="218" height="218" font="consolas14" color="#40DCBE" bg="#192C45" bind="power" />
~~~

## Bar · 条形进度

动态仪表，参考尺寸 180 × 28。数值。

属性候选 bg、color、radius、value、min、max。

图鉴页 dashboard，原元素无子节点。

~~~xml
<Bar id="bar9" x="372" y="207" width="360" height="18" bind="power" color="#5D98F9" />
~~~

## Led · 指示灯

动态仪表，参考尺寸 36 × 36。布尔。

属性候选 bg、color、value。

图鉴页 parameters，原元素无子节点。

~~~xml
<Led id="led5" x="265" y="88" width="40" height="40" bind="enabled" color="#40DCBE" />
~~~

## Battery · 电池

动态仪表，参考尺寸 130 × 64。数值。

属性候选 bg、color、value、min、max、font、charging、borderColor、lowColor、mediumColor、highColor、chargingColor、textColor、vertical、cells、variant。

图鉴页 dashboard，原元素无子节点。

~~~xml
<Battery id="battery7" x="375" y="97" width="142" height="67" bind="power" font="consolas14" color="#40DCBE" />
~~~

## Charge · 充电动画

动态仪表，参考尺寸 110 × 110。数值。

属性候选 bg、color、value、min、max、font。

图鉴页 dashboard，原元素无子节点。

~~~xml
<Charge id="charge8" x="598" y="94" width="127" height="78" bind="power" font="consolas14" color="#5D98F9" />
~~~

## Scope · 示波器

动态仪表，参考尺寸 228 × 112。数值。

属性候选 bg、color、value、min、max、history。

图鉴页 reports，原元素无子节点。

~~~xml
<Scope id="scope6" x="278" y="74" width="237" height="124" color="#40DCBE" bind="power" history="75,74,73,72,71,70,69,68,67,66,65,64,63,62,61,60,59,58,57,56,55,54,53,52,51,50,49,48,47,46,45,44,43,42,41,40,39,38,37,36,35,34,33,32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,74,73,72,71,70,69,68,67,66,65,64,63,62,61,60,59,58,57,56,55,54,53,52,51,50,49,48,47,46,45,44,43,42,41,40,39,38,37,36,35,34,33,32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54" />
~~~

## Spectrum · 频谱

动态仪表，参考尺寸 212 × 98。无直接值绑定。

属性候选 color、values。

图鉴页 reports，原元素无子节点。

~~~xml
<Spectrum id="spectrum8" x="532" y="74" width="237" height="124" color="#40DCBE" values="30,50,61,37,57,70,55,24,67,34,17" />
~~~

## BarChart · 柱状图

动态仪表，参考尺寸 220 × 116。无直接值绑定。

属性候选 values、bg、color。

图鉴页 reports，原元素无子节点。

~~~xml
<BarChart id="barchart10" x="24" y="240" width="237" height="124" color="#40DCBE" values="30,50,61,37,57,70,55" />
~~~

## PieChart · 饼图

动态仪表，参考尺寸 138 × 138。无直接值绑定。

属性候选 values、color。

图鉴页 reports，原元素无子节点。

~~~xml
<PieChart id="piechart12" x="332" y="240" width="124" height="124" color="#40DCBE" values="30,50,61,37" />
~~~

## Spinner · 加载动画

动态仪表，参考尺寸 60 × 60。无直接值绑定。

属性候选 color、thickness、period。

图鉴页 navPanel，原元素无子节点。

~~~xml
<Spinner id="spinner7" x="210" y="294" width="68" height="68" period="850" thickness="8" />
~~~

## AnalogClock · 模拟时钟

动态仪表，参考尺寸 138 × 138。无直接值绑定。

属性候选 font、color、bg、hour、minute、second。

图鉴页 timePanel，原元素无子节点。

~~~xml
<AnalogClock id="analogclock4" x="51" y="84" width="189" height="189" hour="10" minute="12" second="35" color="#E3EDFA" font="consolas14" />
~~~

## DigitalClock · 数字时钟

动态仪表，参考尺寸 158 × 48。无直接值绑定。

属性候选 font、color、bg、hour、minute、second、radius。

图鉴页 timePanel，原元素无子节点。

~~~xml
<DigitalClock id="digitalclock5" x="42" y="312" width="232" height="60" hour="10" minute="12" second="35" color="#40DCBE" />
~~~

## Rect · 矩形

静态绘制，参考尺寸 160 × 96。无直接值绑定。

属性候选 bg、radius、alpha、mainAlpha、borderAlpha、borderWidth、borderColor、pixmap、gradientColor、shadowSize、shadowColor。

图鉴页 dashboard，原元素无子节点。

~~~xml
<Rect id="rect1" x="24" y="21" width="5" height="21" bg="#40DCBE" radius="2" />
~~~

## Line · 线条

静态绘制，参考尺寸 140 × 2。无直接值绑定。

属性候选 color、alpha、thickness、dashed、dash、gap、x2、y2。

图鉴页 dashboard，原元素无子节点。

~~~xml
<Line id="line3" x="24" y="58" width="752" height="1" color="#28405B" />
~~~

## Circle · 圆

静态绘制，参考尺寸 104 × 104。无直接值绑定。

属性候选 color。

图鉴页 shapes，原元素无子节点。

~~~xml
<Circle id="circle4" x="65" y="78" width="118" height="118" color="#40DCBE" />
~~~

## Ring · 圆环

静态绘制，参考尺寸 104 × 104。无直接值绑定。

属性候选 color、thickness。

图鉴页 shapes，原元素无子节点。

~~~xml
<Ring id="ring6" x="255" y="78" width="118" height="118" color="#5D98F9" />
~~~

## Polygon · 多边形

静态绘制，参考尺寸 104 × 104。无直接值绑定。

属性候选 color、vertices。

图鉴页 shapes，原元素无子节点。

~~~xml
<Polygon id="polygon8" x="445" y="78" width="118" height="118" color="#40DCBE" />
~~~

## Curve · 曲线

静态绘制，参考尺寸 104 × 104。无直接值绑定。

属性候选 color、thickness。

图鉴页 shapes，原元素无子节点。

~~~xml
<Curve id="curve10" x="635" y="78" width="118" height="118" color="#5D98F9" />
~~~

## Canvas · 画布

静态绘制，参考尺寸 104 × 104。无直接值绑定。

属性候选 bg、color。

图鉴页 shapes，原元素无子节点。

~~~xml
<Canvas id="canvas12" x="65" y="244" width="118" height="118" color="#40DCBE" />
~~~

## RectExt · 多圆角矩形

静态绘制，参考尺寸 104 × 104。无直接值绑定。

属性候选 bg、radiusTL、radiusTR、radiusBL、radiusBR。

图鉴页 shapes，原元素无子节点。

~~~xml
<RectExt id="rectext14" x="255" y="244" width="118" height="118" radiusTL="30" radiusTR="2" radiusBL="2" radiusBR="30" bg="#5D98F9" />
~~~

## Ball · 球体

静态绘制，参考尺寸 104 × 104。无直接值绑定。

属性候选 color、bg。

图鉴页 shapes，原元素无子节点。

~~~xml
<Ball id="ball16" x="445" y="244" width="118" height="118" color="#40DCBE" />
~~~

## LabelExt · 旋转文本

文本与图标，参考尺寸 186 × 46。无直接值绑定。

属性候选 text、font、color、bg、rotation。

图鉴页 textLab，原元素无子节点。

~~~xml
<LabelExt id="labelext4" x="26" y="80" width="231" height="110" text="LabelExt" font="consolas24" color="#E3EDFA" rotation="20" />
~~~

## SlimLabel · 紧凑文本

文本与图标，参考尺寸 186 × 46。无直接值绑定。

属性候选 text、font、color。

图鉴页 textLab，原元素无子节点。

~~~xml
<SlimLabel id="slimlabel6" x="277" y="80" width="231" height="110" text="SlimLabel" font="consolas24" color="#E3EDFA" />
~~~

## ArcLabel · 弧形文本

文本与图标，参考尺寸 170 × 132。无直接值绑定。

属性候选 text、font、color、angle。

图鉴页 textLab，原元素无子节点。

~~~xml
<ArcLabel id="arclabel8" x="528" y="80" width="231" height="110" text="ArcLabel" font="consolas24" color="#E3EDFA" angle="25" />
~~~

## Span · 混排文本

文本与图标，参考尺寸 186 × 46。无直接值绑定。

属性候选 text、font、color、bg。

图鉴页 textLab，原元素无子节点。

~~~xml
<Span id="span10" x="26" y="246" width="231" height="110" text="Span" font="consolas24" color="#E3EDFA" />
~~~

## TextLine · 单行文本

文本与图标，参考尺寸 186 × 46。无直接值绑定。

属性候选 text、font、color、bg。

图鉴页 textLab，原元素无子节点。

~~~xml
<TextLine id="textline12" x="277" y="246" width="231" height="110" text="TextLine" font="consolas24" color="#E3EDFA" />
~~~

## TextBox · 文本框

文本与图标，参考尺寸 186 × 46。无直接值绑定。

属性候选 text、font、color、bg、radius。

图鉴页 textLab，原元素无子节点。

~~~xml
<TextBox id="textbox14" x="528" y="246" width="231" height="110" text="TextBox" font="consolas24" color="#E3EDFA" />
~~~

## Icon · 图标

文本与图标，参考尺寸 40 × 40。无直接值绑定。

属性候选 color、glyph。

图鉴页 shapes，原元素无子节点。

~~~xml
<Icon id="icon18" x="635" y="244" width="118" height="118" color="#5D98F9" />
~~~

## ImageExt · 旋转图片

图像与媒体，参考尺寸 128 × 128。无直接值绑定。

属性候选 src、rotation、scale。

图鉴页 pictures，原元素无子节点。

~~~xml
<ImageExt id="imageext6" x="206" y="89" width="92" height="92" src="card" rotation="30" scale="85" />
~~~

## UnzipImage · 压缩图片

图像与媒体，参考尺寸 128 × 128。无直接值绑定。

属性候选 src。

图鉴页 pictures，原元素无子节点。

~~~xml
<UnzipImage id="unzipimage8" x="357" y="89" width="92" height="92" src="mark" />
~~~

## Sprite · 精灵图

图像与媒体，参考尺寸 128 × 128。无直接值绑定。

属性候选 src。

图鉴页 pictures，原元素无子节点。

~~~xml
<Sprite id="sprite10" x="508" y="89" width="92" height="92" src="mark" />
~~~

## Gif · GIF动画

图像与媒体，参考尺寸 128 × 128。无直接值绑定。

属性候选 src、interval、repeatCount、finishDelay、onStart、onReady、onComplete。

图鉴页 pictures，原元素无子节点。

~~~xml
<Gif id="gif12" x="659" y="89" width="92" height="92" src="mark" />
~~~

## GifDec · GIF解码

图像与媒体，参考尺寸 128 × 128。无直接值绑定。

属性候选 path、interval、repeatCount、bg、onStart、onReady、onComplete。

图鉴页 media，原元素无子节点。

~~~xml
<GifDec id="gifdec6" x="42" y="265" width="240" height="106" />
~~~

## Avi · AVI视频

图像与媒体，参考尺寸 128 × 128。无直接值绑定。

属性候选 path、loop、fps、onLoad。

图鉴页 media，原元素无子节点。

~~~xml
<Avi id="avi7" x="490" y="265" width="240" height="106" />
~~~

## QRCode · 二维码

图像与媒体，参考尺寸 128 × 128。无直接值绑定。

属性候选 text、color、bg。

图鉴页 media，原元素无子节点。

~~~xml
<QRCode id="qrcode4" x="50" y="95" width="158" height="158" text="SGL Studio" color="#0C1728" bg="#FFFFFF" />
~~~

## Barcode · 条形码

图像与媒体，参考尺寸 194 × 78。无直接值绑定。

属性候选 text、color、bg、font。

图鉴页 media，原元素无子节点。

~~~xml
<Barcode id="barcode5" x="262" y="109" width="470" height="98" text="1234567890" color="#0C1728" bg="#FFFFFF" font="consolas14" />
~~~

## FileBrowser · 文件浏览

文件系统，参考尺寸 240 × 156。无直接值绑定。

属性候选 device、font、color、bg、selectedColor、borderColor、borderWidth、pathColor、iconWidth、radius、onSelect。

图鉴页 drives，原元素无子节点。

~~~xml
<FileBrowser id="filebrowser4" x="24" y="88" width="359" height="280" device="DRIVES" color="#E3EDFA" font="consolas14" />
~~~

## Explorer · 资源浏览

文件系统，参考尺寸 240 × 156。无直接值绑定。

属性候选 device、font、color、bg、selectedColor、borderColor、borderWidth、pathColor、iconWidth、radius、onSelect。

图鉴页 drives，原元素无子节点。

~~~xml
<Explorer id="explorer5" x="406" y="88" width="359" height="280" device="MEDIA" color="#E3EDFA" font="consolas14" />
~~~

## FileDialog · 文件对话框

文件系统，参考尺寸 240 × 156。无直接值绑定。

属性候选 device、font、color、bg、directory、iconWidth、onConfirm。

图鉴页 fileChoice，原元素无子节点。

~~~xml
<FileDialog id="filedialog4" x="168" y="87" width="464" height="289" device="FILES" color="#E3EDFA" font="consolas14" />
~~~

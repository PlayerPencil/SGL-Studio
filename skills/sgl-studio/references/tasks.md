# 任务与复用操作手册

遇到“定时刷新、闪烁、动画完成、跨页暂停、做一排相同卡片、批量换色、复用外部文件”时按本章操作。随附 [TaskLab 完整工程](../assets/TaskLab/project.xml)。在左上工程菜单选择「打开工程」，定位到软件目录下 skills/sgl-studio/assets/TaskLab/project.xml。练习修改前复制整个 TaskLab 文件夹。这个练习没有放进内置示例菜单。

## 1. 先判断需要哪一种定义

| 需求 | 左栏「复用」中的分组 | XML 的位置和标识 |
|---|---|---|
| 每隔一段时间执行动作，或等待一段时间只执行一次 | 定时器 | Project → Timers → Timer，使用 id |
| 把位置、大小或透明度从起点过渡到终点 | 动画 | Project → Animations → Animation，使用 id |
| 统一按钮底色、字体、圆角，保留各自文案和事件 | 样式 | Project → Styles → Style，使用 id |
| 把一组控件当作可重复使用的结构，每份绑定不同变量 | 组件 | Project → Components → Component，使用 name；实例使用 id |
| 所有同类控件的默认颜色和状态 | 左栏「主题」 | Theme → Style，使用 target |
| 全局采样、串口解析、硬件保护、掉电保存 | 客户业务程序 | 界面用变量、Call、ui_set_* 对接 |

Timer 和 Animation 是随 GUI 时间推进的任务。它们不创建独立线程。Style 和 Component 在生成前展开。复用减少重复编辑，多个实例仍会分配各自的控件对象。

## 2. 从左栏创建定时器

1. 在「页面」先选目标页。进入「变量」准备计数变量 ticks，类型 uint16、初值 0、范围 0 至 9999。在页面加入 Label，绑定 ticks。单独添加定时器不会自动出现数字。
2. 左栏点「复用」。左面板标题为「任务与复用」，按分组显示数量。点击「定时器」旁的加号。选中新条目，右侧改名称为 sample。这个名字不能和现有定时器或动画重名。
3. 「运行设置」中核对「所属页面」home、「间隔 (ms)」1000、「自动启动」否、「重复执行」是。GUI 新增的定时器初始是自动启动、重复执行，做手动启动例子时要改掉。
4. 在「到时动作」下面的「快速添加」选「增减数值」，变量 ticks，数值 1。按顺序检查动作卡片。直接写 XML 时 Increment 直接放在 Timer 内，不要包 Event。
5. 回到页面，给启动按钮添加「点击 → 启动任务 → sample」，停止按钮添加「点击 → 停止任务 → sample」。如果选择列表没有 sample，先确认定义已经提交。启动和停止均用任务 id，不填变量名。
6. 按 F5 进入仿真，点启动，右侧可用「暂停」「前进 100 ms」「继续」。要精确测试 999 和 1000 ms 边界用下方 CLI。手工点暂停时可能已经过去一部分时间。

~~~xml
<Timers>
  <Timer id="sample" screen="home" interval="1000" autoplay="false" repeat="true">
    <Increment variable="ticks" value="1"/>
  </Timer>
</Timers>
~~~

已存在 Timers 就只插入 Timer。仅执行一次时用 repeat="false"。interval 取 1 至 86400000 毫秒，省略为 1000。Timer 没有 delay 字段。想等 3 秒后再启动另一个任务，可用 interval="3000"、repeat="false" 的 Timer，内部写 Start 指向 autoplay="false" 的另一任务。避免多个任务在同一次更新中相互启停而依赖精确先后顺序。

## 3. 做可验证的动画

1. 到 home 放一个 Rect，id 为 dot，宽 18、高 10、x=20、y=178。父级宽 480，终点取 442，因此最右边为 460。若是嵌套控件，用父容器尺寸计算。空页没有目标不能新增动画。
2. 「复用 → 动画」点加号，改名称 travel。先选所属页面，再选目标控件 dot，再选动画属性，最后填起始和结束。改变所属页会重新选择该页第一个目标，改变属性会按控件当前值重置起止数值，填写顺序不对会丢参数。
3. 选择水平位置，起始 20、结束 442、时长 1600、延迟 400、缓入缓出、自动启动否、重复执行是。动画默认不重复。在「完成动作」添加 Increment，变量 cycles，值 1。这个动作每次到达周期终点才执行。
4. 给原启动按钮追加 Start travel，停止按钮追加 Stop travel。在仿真里确认数字和移动同时工作。若只剩动画在运行，Running 仍可能为 true。

~~~xml
<Animations>
  <Animation id="travel" screen="home" target="dot" property="x" from="20" to="442"
             duration="1600" delay="400" path="easeInOut" autoplay="false" repeat="true">
    <Increment variable="cycles" value="1"/>
  </Animation>
</Animations>
~~~

| 字段 | 限制与排错 |
|---|---|
| target | 所属页展开后的控件 id，不能填色值、变量名或别页控件 |
| x、y | from、to 都必填，-32768 至 32767。防止越界或被父容器裁切 |
| width、height | 1 至 4096。宽高不能用 0 隐藏，隐藏用 Hide |
| alpha | 0 至 255，支持 Label、Button、Rect、Image、Switch、Arc、Line |
| duration、delay | 毫秒，时长 1 至 86400000，默认 500；延迟 0 至 86400000，默认 0 |
| path | linear 匀速，easeIn 先慢，easeOut 后慢，easeInOut 两端慢 |
| autoplay、repeat | true 或 false，也可 1 或 0。两类任务默认自动启动。定时器默认重复，动画默认单次 |

周期为 delay 加 duration。重复会再次经历延迟，不自动反向。起点、终点和默认控件位置应匹配预期，特别检查第二个周期的跳变。往返效果可用两个非重复动画，分别设置相反起止值，完成后 Start 对方，只自动启动第一个。停止往返时对两个任务都 Stop。不要同时用自动布局、绑定表达式和多个动画争写同一个属性。

## 4. 区分启动、暂停、离页、停止与回收

- Start 从时间 0 启动，运行中再 Start 也会重置进度。Stop 终止计时，已经改变的变量不会自动清零。重置数字另写 Set。停止任务也不会自动把控件恢复到原始位置。
- 网页「暂停」暂停仿真时间。「继续」是接着走。全局 Running 仅说明有任务处于启动状态。MCP 发起的仿真默认暂停自动计时，没有独立的 simulation_tick 工具。
- 在「工程 → 页面调度 → 任务更新范围」选「仅当前页面」对应 active，切走暂停，回来保留已用时间。「全部页面」对应 all，只有已加载页面的任务才推进。切换成 all 后，若任务所在页释放了仍不会推进。任务没写 screen 时归启动页，GUI 新建时会写当前选中页。
- 只想继续计时不要在每次 OnEnter 都 Start。想每次进页重新计时才在 OnEnter 显式 Start。需要退出即停止可在 OnLeave 写 Stop。先确认是否应该重置计数变量。
- 每次正时长 tick 每项最多执行一次到期动作，逾期合并。1000 ms 的重复 Timer 一次 tick 3000 只执行一次。要模拟三次，连续传三次 1000。不要用该计数作为不允许漏采的硬件时钟。
- 原生端查看 ui.h 中 UI_HAS_TICK，GUI 循环传入实际流逝毫秒 ui_tick(ms)，同时维护 SGL 自身时基。避免在中断或 XML 事件中再次推进同一帧。

## 5. 提取共享样式

从已经调好外观的控件出发，选中它，在「属性 → 行为」点「提取样式」。工具把显式的 bg、color、font、radius、borderWidth、borderColor、alpha、align、pixmap 中已配置项移到样式，并给原控件设置 style。控件已有 style 时应进入「复用 → 样式」修改原样式，或先解除引用。没有显式外观时可直接从样式组加号新建。

TaskLab 的 key 定义三个按钮的共同字体、宽高和底色。primary 用 basedOn="key" 继承，只覆盖前景和背景。只改变启动和返回按钮就改 primary，想全组变大就改 key 再核对越界。若只有某个按钮颜色不跟随，检查该实例上是否还写有 bg。不要把 Button 专属字段套到不支持的控件。继承不能形成环。

## 6. 创建、提取和实例化组件

1. 在设计页建立一个 Rect 容器，放入标题和读数两个 Label。确认图层父子关系，两个独立同级控件不会因为摆在矩形上就自动成为子项。
2. 选中根容器，在「属性 → 行为 → 提取组件」。工具复制整棵子树到 View，去掉根 id、x、y，原位置换成带原 id 和位置的实例。也可在「复用 → 组件」点加号，从默认 Button 开始。
3. 在「组件定义 → 编辑视图 XML」中填一个根控件，不能包含 Project、Component 或 View 外壳。用 `${caption}` 传标题，`${source}` 传变量名，`${ink}` 传颜色。写完点「应用」。若已有实例，新增必填参数时要用完整 XML 一次补齐定义和全部调用，否则中间状态无法校验。
4. 先选要放置的内联页面，再到「复用」选中该组件。「组件实例」中填写所有参数，点击「添加到当前页面」。新增位置默认为 (24,24)，会切到图层。立即调整位置，防止多个实例完全重叠。外部页面要修改其源文件。
5. 改模板影响每个实例。要只改一个实例，改它的参数。组件名称使用英文开头，不与内置控件同名。实例 id 在本页唯一。子节点 id 展开为 实例id_子id，控制动作引用时用 expand 查实际 id，不要假设所有 target 字符串都会自动重写。

下面是 TaskLab 的精简结构，放在对应分区。样式 card 和变量 ticks、cycles 需要已存在。

~~~xml
<Components>
  <Component name="Readout">
    <View>
      <Rect style="card">
        <Label id="title" x="12" y="8" width="180" height="30" text="${caption}"/>
        <Label id="number" x="12" y="44" width="180" height="40" bind="${source}" color="${ink}"/>
      </Rect>
    </View>
  </Component>
</Components>
~~~

~~~xml
<Readout id="a" x="20" y="49" caption="计时" source="ticks" ink="#50DEC0"/>
<Readout id="b" x="246" y="49" caption="完成" source="cycles" ink="#80B3FF"/>
~~~

模板参数是展开期文本替换，`source="ticks"` 传变量名，随后 `bind="ticks"` 才在运行期跟随变量。普通实例属性不会自动合并到模板根，直接覆盖的是 id、x、y、width、height。其他属性要在模板显式读取相应参数。不要让组件递归引用自己。提取后核对原有动画、动作和 focusOrder，特别是同页多实例的焦点编号。

## 7. 多文件项目与维护

参考 samples/Components。project.xml 引入 `<Component src="BatteryCell.xml"/>` 和 `<Screen src="home.xml"/>`。外部文件分别以单个 Component、Screen 为根；共享 Style 也能用 src。相对路径基于主工程目录。复制项目要连同所有依赖和相对路径。外部文件的修改要重新加载验证，先确保桌面没有待处理的修改。expand 的结果供排错，不能覆盖原来带参数的模板。

「在 XML 中查看」可跳到定义。更名任务后查 Start、Stop，更名样式后查 style、basedOn，更名组件后查所有实例标签。界面会更新能找到的内联引用，外部文件仍需逐个查。删除时先移除或改指所有使用者，再点「移除…」。MCP 没有单独的 Timer 编辑工具，使用 project_open → 编辑完整 XML → project_validate → xml_apply，一次提交依赖变更。

## 8. 逐步验收

~~~powershell
$p = '.\skills\sgl-studio\assets\TaskLab\project.xml'
.\sglc.exe check $p
.\sglc.exe simulate $p --click start --tick 999
.\sglc.exe simulate $p --click start --tick 1000 --tick 500 --click detail --tick 3000
.\sglc.exe simulate $p --click start --tick 1000 --tick 500 --click detail --tick 3000 --click back --tick 500 --click stop --tick 1000
.\sglc.exe simulate .\samples\Components\project.xml --set v1=3400
~~~

按命令顺序应看到两页五个变量；999 ms 时 ticks=0；进入 details 时 snapshot=1、ticks=1、cycles=0，停留 3 秒未推进首页；返回再走 500 ms 后 ticks=2、cycles=1、visits=2、Running=false，bindings 中 a_number 为 2、b_number 为 1。最后一个工程仅 first_voltage 变为 3400 mV，second_voltage 仍为 3320 mV。详情页的标题是静态说明，若改成 all 做对照实验，要看变量而非标题。

## 9. 对照实验 · 快照页也继续计时，并加第三栏

打开 [TaskLabAll 后台三通道](../assets/TaskLabAll/project.xml) 和前面的 TaskLab 比较。保持 home 常驻，将 schedule 从 active 改成 all。这样计时和动画都会在后台推进。如果只想让定时器继续，另给动画安排 Stop 和 Start，并说明进页时动画会从头开始。若要求保持动画原有进度，需重新设计任务归属和状态，不能承诺 Stop 能续播。

第三列用原有 visits 变量和原有 OnEnter，不新增第二个 OnEnter。把公共 card 宽度改为 136，内部标签 x=13、宽度 110。首页在 x=20、172、324 放三份 Readout，y 均为 49。第三份用 id="vis"、source="visits"。快照页仍然两列，给 c、d 实例显式 width="214" 覆盖共享宽度。修改原本写着“已暂停”的标题。切走时保存的 snapshot 是离开瞬间的读数，后续后台累加不会改写快照。

~~~powershell
$q = '.\skills\sgl-studio\assets\TaskLabAll\project.xml'
.\sglc.exe simulate $q --click start --tick 1000 --click detail --tick 1000 --tick 1000
.\sglc.exe simulate $q --click start --tick 1000 --click detail --tick 1000 --tick 1000 --click back --click stop --tick 1000
~~~

第一条 ticks=3、snapshot=1、cycles=1、visits=1。第二条首页 a_number=3、b_number=1、vis_number=2，Running=false。首次进入就计作一次。换成原始 TaskLab 做相同操作，离页期间 ticks 保持 1。

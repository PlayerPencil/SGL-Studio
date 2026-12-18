# SGL Studio 特色功能与选用方法

用户问“这个项目有没有用自己的调度系统”时，分别核对页面切换、历史、内存驻留、任务推进。先查工程 XML，再查同版生成的 ui.h、ui.c，最后看固件有没有调用对应接口。仅看导航按钮外观或 UI_HAS_ROUTER 宏无法推断是否实际压栈。

## 1. 页面调度系统

SGL 负责屏幕加载、控件、输入和绘制。Studio 在导出时为具体工程生成页面调度 C 代码，客户 MCU 运行这些函数，不用在板上解析 XML。以下机制可独立选用。

| 要解决的问题 | 在哪里配置 | 实际效果 |
|---|---|---|
| 启动后显示哪页 | Screens.startup | 必须填写存在的 Screen.id |
| 从哪里来、返回哪里 | 按钮 Event 与 Screens.history | 保存页号，返回历史与页面对象生命周期分开 |
| 哪些页面一直在 | 选中页面空白 → 属性 → 页面驻留 → 离开页面后 | resident=true 始终常驻，false 参与缓存，省略跟随工程 |
| 离页后可额外留几个页面 | 工程 → 页面缓存 | cachePages 为 0 至 32，按最近使用顺序淘汰，常驻页和当前页不占名额 |
| 哪些 XML 任务继续执行 | Screens.schedule 和 Timer/Animation 的 screen | active 只推进当前页，all 推进已加载页，默认 all |
| 进入或离开时更新数据 | Screen 下 OnEnter、OnLeave | 可以计数、存快照、控制任务，禁止在生命周期内再次跳转 |

### 根据交互方式选路由

| 需求 | 事件内 XML | 客户 C 示例 | 历史变化 |
|---|---|---|---|
| 底部平级导航 | `<Navigate target="setup"/>` | `ui_show_setup()` | 保留原历史，不新增 |
| 从列表进详情 | `<Push target="setup"/>` | `ui_push_setup()` | 记住来源页 |
| 返回来源页 | `<Back/>` | `ui_back()` | 弹一层，空栈时回启动页 |
| 完成向导回首页 | `<Home/>` | `ui_home()` | 清空历史回启动页 |

以上 setup 是示意目标，真实函数以 ui.h 声明为准。首页按钮如果还应清空历史就用 Home。平级导航反复 Push 会让返回键按经过的每个标签倒退。history 默认 4，可设 1 至 32，满时淘汰最早记录。具备路由接口时用 ui_history_depth() 验证。首次启动执行 OnEnter，重复进入同一活动页不重复执行生命周期。切页时旧页离开、目标页切换、焦点组更新、目标页进入。不要同时让 XML、业务回调和底层输入各跳一次。

### 给新工程加调度

在现有 Screens 上合并属性，在原页面上加 resident，保留所有旧子节点。下面仅演示配置结构，新建时可将此段放在 Project 下，已有工程不能再添加第二个 Screens。

~~~xml
<Screens startup="home" history="4" schedule="active" cachePages="1">
  <Screen id="home" resident="true">
    <Button id="open" x="12" y="12" width="130" height="48" text="Setup">
      <Event type="clicked"><Push target="setup"/></Event>
    </Button>
  </Screen>
  <Screen id="setup" resident="false">
    <Button id="back" x="12" y="12" width="130" height="48" text="Back">
      <Event type="clicked"><Back/></Event>
    </Button>
  </Screen>
</Screens>
~~~

**驻留策略选择**。小工程或首切不得卡顿时先评估全部常驻。RAM 紧时，保留频繁访问或局部状态重要的页，其余设为 false。频繁往返两页可从缓存 1 开始，偶尔进入且重建便宜的页可用 0。无 cachePages 且没有单页覆盖时沿用全常驻；只有某页显式 false 时该页离开即释放。不能把空白误写为 0。

**释放时机**。启动页和常驻页初始化时创建。切换时先创建目标页，成功才切换，旧对象延迟到下一次正时长 ui_tick 回收。瞬间可能同时存在新旧页面。不要在事件回调内部递归调 ui_tick，不要长期保存非常驻控件指针。对象释放归还 SGL 内存池，固件预留的池大小仍由配置决定。收小堆前要测最坏切换峰值和碎片。

**重建后保留什么**。变量、数组、文本缓冲、图表采样、任务进度、返回页号可保留。未绑定的滚动位置、一次性隐藏等局部状态可能重置。需要持续保留的数据放入变量，必要时把页面常驻。掉电持久化需要固件存储逻辑。

**后台任务**。Timer/Animation 未写 screen 时归启动页。active 离页暂停，回页接着计时。all 仍受页面加载状态影响。全局传感采样、保护等必须持续运行的业务放到独立业务任务，界面只接收结果。schedule 不控制 RTOS、外设、LCD 连续扫描或所有 SGL 内部定时器。

### 澜光五页怎样调度

在 `samples/Helio/project.xml` 中搜索 Screens、resident、Navigate。现有示例 home 常驻，cells、trends、alerts、control 四页为 false，cachePages=1。平级导航使用 Navigate。没有显式 schedule 时使用默认策略。板上的周期采样与故障模拟还依赖板端业务。不能声称示例已用遍所有路由、定时器或页面生命周期功能。

下面是基于生成策略的预期值。每次切页后让 GUI 循环执行有效的 ui_tick，再读取 ui_loaded_pages()。要实测数量，需客户固件输出该值，MCP project_inspect 只列定义的页面。

| 操作 | 预期驻留对象 | 数量 |
|---|---|---|
| 启动 | home | 1 |
| 进入 cells | home、cells | 2 |
| 进入 trends | home、trends，缓存 cells | 3 |
| 再进入 alerts | home、alerts，缓存 trends，回收 cells | 3 |
| 回 home | home，缓存 alerts | 2 |

验收时同时记录 ui_is_ready()、ui_page_load_failed()、当前页、加载数量、可用堆、切换耗时。压力测试可往返大表格与曲线页，再经首页回到设置，检查焦点、绑定、曲线与局部状态。单看截图不能证明已释放。

### 可复制的行为回归

`samples/StudioFlow` 专门演示返回栈、生命周期、任务和数据回写。发行目录 PowerShell 中运行下列两条，每条都从初始值开始。

~~~powershell
$p = '.\samples\StudioFlow\project.xml'
.\sglc.exe simulate $p --tick 1000 --click settings --tick 1000 --input adjust=65 --click review
.\sglc.exe simulate $p --tick 1000 --click settings --tick 1000 --input adjust=65 --click review --click prev --click prev --tick 1000
~~~

第一条应停在 review，PageStack 为 home、setup，seconds=1，visits=1，delta=-15，records=[65,937]。在 setup 等了一秒没有推进首页秒数。第二条回 home，栈空，visits=2，seconds=2，power=974。它验证了行为模型，尚未测量 MCU 内存。

## 2. 其他特色及演示路径

| 想给用户展示的效果 | 从哪里试 | 怎么确认 |
|---|---|---|
| 一份 XML 同时支持设计、编辑、仿真、导出 C | Counter 点击 plus，再回设计 | 运行期计数改变，工程初值保持；修改 XML 初值后重新仿真 |
| 双向回写和业务事件 | StudioFlow 调 adjust | 核对 limit、delta、records，比较直接 set 和真实 input |
| 数组、字符串、定点、表达式和多曲线 | PowerLab 开始采样、选择电芯、改阈值 | 核对电压、余量、告警显隐、曲线和状态文本 |
| 主题和六类现代绘制 | ModernKit，切换 variant | 原生图对比同尺寸与颜色的两种版本，链接后比较 Flash |
| 可复用参数化组件 | Components | 同一模板分别绑定 v1、v2，修改模板后两处同步 |
| 自动取字及单字体灰度压缩 | 资源 → 字体 | 改一个字体后比较 fonts.json、原生中文字形和固件 MAP |
| 选型和内存预算 | 工程 → MCU 容量与用量、存储与缓冲 | 分开报告预算、实编译静态段、运行峰值 |
| EC11、按键和触摸过滤 | PowerLab 原生滚轮与回车；Helio 导航与过温注入 | 一格一步，单次开关只变一次，跨页不误触 |
| AI 与人工共用当前工程 | 底栏 MCP → 复制配置 | 读版本，改一个属性，画布同步，撤销并验证原值 |
| 实机联调 | 已审核的 EA4313-S3 板级目录 | 串口状态、固件编译、授权后烧录和实屏分别取证 |

介绍特色请按用户场景选两三个实际演示，标出哪些是 Studio 生成器提供，哪些是桌面工具，哪些依赖客户固件。不要把内置样例数据说成真实采集。

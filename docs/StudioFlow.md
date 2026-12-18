# SGL Studio · 主题、页面调度和 MCU 选型

## 先试三页工程

从左上角工程菜单选择「示例 · 主题与页面调度」。[微电站工程](../samples/StudioFlow/project.xml) 使用 480 × 272、RGB565 和 6 行单缓冲。按 F5 后，首页每秒采样一次。关闭「输出使能」，设置按钮变为禁用，EC11 会跳过它。重新开启，进入「充电设置」，调整上限，进入「核对参数」。离页功率保留离开首页时的数据。返回、继续调整或者保存回首页，观察采样时间是否从原位置继续。

示例的“保存”只更新运行期变量。客户可添加 Call 动作，由固件持久化设置。原生仿真使用独立进程，按方向键移动焦点，回车进入编辑，修改即时生效。退格先退出编辑，有返回记录时再退格返回来源页。EC11 和硬件键驱动参见[接入说明](../FEATURES.md)。

## 主题和增强绘制

- 控件库保留 69 个 XML 标签。点击「控件 → 自定义」，可切换 16 类控件的优化和原始创建参数。每类只有一个入口，偏好保存在本机。界面不会批量改写旧工程。已有同类项目主题时优先按主题创建。
- 主题支持命名颜色、目标控件默认样式、字体资源引用和七种附加状态。显式属性覆盖命名样式，命名样式可用 basedOn 继承，优先于同类主题默认值。颜色与样式在生成时解析，不在 MCU 存 XML 解析器或主题表。
- Button、Rect、Switch、Slider、Progress、Label 和 Checkbox 支持状态颜色。通道按控件能力提供。状态优先级由高到低依次为 Disabled、Error、Warning、Pressed、Editing、Focused、Checked，未指定的颜色沿用下一层。可用 enabled、error、warning、checked 及表达式控制。焦点和编辑颜色依赖焦点组。状态变化不会自动产生同名业务事件。
- Button、Rect 可以用 gradientColor 指定垂直渐变的底色，用 shadowSize 指定 0 到 8 像素底部阴影，shadowColor 默认黑色。阴影在控件尺寸内留位，与 pixmap 互斥。C 端只为使用效果的工程生成绘制函数，按脏区裁剪、最多 32 条色带，无整张渐变位图。网页连续渐变、字体、阴影和实际色深可能略有差异。
- Icon 可选 diamond、check、play、pause、back、home。同图形同 RGB565 色只生成一份 16 × 16、768 B 数据。Chart 可设置网格、坐标颜色和刻度、数据点与填充，Gauge 可设置指针、轴心、警戒刻度，Battery 可设电量等级配色。Table 支持表头、斑马纹、列宽、对齐和选中颜色。键盘和文件控件也有专用外观选项。

~~~xml
<Theme>
  <Color name="brand" value="#2563EB"/>
  <Style target="Button" bg="$brand" font="body" radius="8">
    <State name="Pressed" bg="#1640AB"/>
    <State name="Disabled" bg="#697B94"/>
  </Style>
</Theme>
~~~

## 调度方式

官方 [sgl_screen_load](https://github.com/sgl-org/sgl/blob/867c908100a5cb1ed5bffb6f469765086c75b298/source/core/sgl_core.c#L806-L814) 切换活动屏幕并重新标脏。[菜单](https://github.com/sgl-org/sgl/blob/867c908100a5cb1ed5bffb6f469765086c75b298/source/widgets/menu/sgl_menu.h) 自带菜单内部栈。Studio 在工程层生成自己的调度逻辑，保留原有页面句柄和数据模型。

| XML | C 接口 | 行为 |
|---|---|---|
| Navigate target="setup" | ui_show_setup() | 直接替换当前页，已有历史不变 |
| Push target="setup" | ui_push_setup() | 记录当前页，进入目标 |
| Back | ui_back() | 弹出上一页，无历史时回到启动页 |
| Home | ui_home() | 清空历史并回到启动页 |
| OnLeave、OnEnter | 调度器内部 | 离开、加载新页、切换焦点组、进入，重复跳转当前页不重复执行 |

当 Screens 指定 history，或工程使用 Push、Back、Home 和页面生命周期时，ui.h 定义 UI_HAS_ROUTER，提供 ui_history_depth()。history 默认 4，可选 1 至 32。最多 255 页时每层一个字节，满后淘汰最早记录。启动时执行首次 OnEnter。生命周期内不允许再次导航。直接从业务代码切换时请使用生成的 ui_* 接口。回调、输入和定时更新都在 GUI 线程执行。

schedule 默认 all，已加载页面的 XML 任务继续。active 只推进当前页面所属 XML 定时器和动画，其余保留已走时间。未指定 screen 的任务属于启动页。旧工程默认全部常驻。设置 cachePages 后按需创建，单页可设 resident。详见[内存实测](Modern.md)。SGL 内部媒体、独立驱动和硬件采集不由该属性暂停。大型工程可先减少图表点数、字体子集和常驻页面，再按实测调整 SGL 堆。

## 数据与回调

valueChanged 要求 mode="TwoWay"。只针对用户输入导致的实际数值变化，写回后执行。程序直接调用 ui_set_* 不会反向发业务事件。eventValue 和 eventPrevious 是本次事件的新旧值。Set 和 Increment 支持数值表达式。固定长度数组支持按下标写入，表达式下标越界写入忽略。字符串通过 Set from 复制，目的容量不足时保留原值。

~~~xml
<Event type="valueChanged">
  <Set variable="delta" value="{eventValue - eventPrevious}"/>
  <Set variable="records" index="0" value="{eventValue}"/>
</Event>
~~~

| 属性 | 适用控件 | 客户函数参数 |
|---|---|---|
| onStart、onReady、onComplete | Gif、GifDec | void |
| onLoad | Avi | int status |
| onSelect | FileBrowser、Explorer | const char *path |
| onConfirm | FileDialog | const char *path |
| onKey | Keyboard、NumberKeyboard | uint8_t code |

函数返回 void。路径指针仅回调期间有效。已有 user/ui_events.c 不覆盖，新增函数对照 ui_events.template.txt 补齐。默认预览不执行客户业务代码。媒体文件必须实际可读，文件选择路径回传需在已挂载的目标机上验收。

## Flash、RAM 与推荐档位

右侧「工程 → MCU 容量与用量」提供 Flash / RAM 五档预设和自定义值，单位为 KiB。选择写入 Display 的 flashKiB、ramKiB。该容量是预算，不会自动修改链接脚本、堆或屏幕驱动。

1. 「估算用量」计算已知项。Flash 只累计去重后的内部字形和图片数据，RAM 累计配置堆、显示缓冲与部分生成的静态数据。未计入的代码、常量、字体索引、指针和对齐等可能很大。外部资源采用回调加载时还需等量 RAM。请勿使用估算余量直接定型。
2. 「导入 MAP」读取 GNU ld 的 FLASH/ROM、RAM/DTCM 等常见分区，或 Keil 的 Total ROM/RW Size 汇总及 Program Size 摘要。GNU 的初始化数据分别计入 Flash 和 RAM，重叠区间合并。自定义分区名、外部存储和多核工程应按链接脚本核查，可用 tools/firmware.py map 指定区域。
3. 只在导入链接结果后推荐预设。初筛规则为 Flash 和 RAM 各留至少 20%，可手动改为实际容量。最终测量必须包含客户的驱动、缓冲、任务、栈和业务。显示缓冲已在固件 MAP 中时不要重复加。更换工程或编辑后重新导入。

## 本次测试

使用 GNU Arm 10.3.1，通用 Cortex-M3，-Os、分段和链接垃圾回收。链接夹具保留 UI 初始化、输入、时基及 SGL 核心入口，未包含板级驱动、启动文件和真实业务。生成的测试 ELF 不可烧录。

| 对照 | Flash | 静态 RAM |
|---|---:|---:|
| 微电站，去掉渐变和阴影 | 31,632 B | 17,312 B |
| 微电站，完整 | 32,356 B | 17,320 B |
| 八控件状态测试，关闭状态 | 28,770 B | 16,912 B |
| 八控件状态测试，打开状态 | 29,606 B | 16,916 B |

微电站静态 RAM 包含 16 KiB 堆。另加 480 × 6 × 2 = 5,760 B 显示缓冲后为 23,080 B。Windows x64 原生 SGL 测得该例堆用量 3,728 B，回首页后 100 ms 内刷新 1,000 像素。该数据只反映测试时段，不能推算 MCU 的帧率或最小安全堆。

[逐控件资源表](widget-cost.csv) 使用 800 × 480 的图鉴，每类取第一个样本，移除子控件、业务动作和键盘目标，保留绑定、尺寸和图片。空页基准使用同一套变量、16 KiB 固定堆及引擎。每项单独编译、链接、运行并输出 BMP。Flash 增量含首次引用的内置字库、解码器和共享绘制函数，不能跨行相加。静态 RAM 不含显示缓冲。Win64 堆增量取启动和 500 ms 后两次采样中的较大值，未捕获中间峰值。无设备时文件和媒体样本只代表初始化开销。未覆盖所有属性组合。

源码仓库可运行下列测试。测试工具依赖见 README，单控件分析另需 pwsh、Ninja、MinGW GCC 和 GNU Arm 工具链。

~~~powershell
./tests/flow.ps1 -Cli dist/sglc.exe -Arm
./tests/themes.ps1 -Cli dist/sglc.exe -MeasureArm
./tests/advanced.ps1
python -X utf8 -B tests/profile_widgets.py dist/sglc.exe
~~~

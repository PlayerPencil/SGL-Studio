# 原生对照与验收

以下均为软件随包 sglc.exe render 在 Windows 原生 SGL 下输出的 800×480 PNG。左侧原始版本取自 samples/WidgetGallery，调整后取自 [Atelier](../assets/Atelier/project.xml)。它们是教学用控件组合图。对比时固定输入和尺寸，分开看静态外观、真实交互和 MCU 性能。

| 页 | Screen.id | 原图 | 新图 | 观察点 |
|---|---|---|---|---|
| 1 动态仪表 | dashboard | [原始](frames/dashboard-original.png) | [调整后](frames/dashboard.png) | 保留电量关联，比较刻度、指针、分格和滑钮 |
| 2 参数 | parameters | [原始](frames/parameters-original.png) | [调整后](frames/parameters.png) | 比较选中带、开关、步进器与页签对比度 |
| 3 键盘 | inputPad | [原始](frames/inputPad-original.png) | [调整后](frames/inputPad.png) | 观察键面、输入框和图标瑕疵 |
| 4 图表 | reports | [原始](frames/reports-original.png) | [调整后](frames/reports.png) | 比较网格、数据线与各类图形 |
| 5 列表与表格 | documents | [原始](frames/documents-original.png) | [调整后](frames/documents.png) | 核对表头、行高、分隔和列宽 |
| 6 日期与时间 | timePanel | [原始](frames/timePanel-original.png) | [调整后](frames/timePanel.png) | 检查星期标题与当前日期 |
| 7 容器 | containers | [原始](frames/containers-original.png) | [调整后](frames/containers.png) | 核对窗格标题、圆角与子项位置 |
| 8 导航与反馈 | navPanel | [原始](frames/navPanel-original.png) | [调整后](frames/navPanel.png) | 检查菜单活动区域和提示条 |
| 9 几何 | shapes | [原始](frames/shapes-original.png) | [调整后](frames/shapes.png) | 查看线宽、形状、图标和负空间 |
| 10 排版 | textLab | [原始](frames/textLab-original.png) | [调整后](frames/textLab.png) | 核对旋转文字边界与背景 |
| 11 图像 | pictures | [原始](frames/pictures-original.png) | [调整后](frames/pictures.png) | 比较原始素材、压缩和旋转边缘 |
| 12 多媒体与识别码 | media | [原始](frames/media-original.png) | [调整后](frames/media.png) | 核对黑白反差，媒体需真实文件 |
| 13 存储 | drives | [原始](frames/drives-original.png) | [调整后](frames/drives.png) | 比较路径栏明度，当前未注册块设备 |
| 14 文件选择 | fileChoice | [原始](frames/fileChoice-original.png) | [调整后](frames/fileChoice.png) | 查看外框，实机另测文件选择 |
| 15 消息框 | dialog | [原始](frames/dialog-original.png) | [调整后](frames/dialog.png) | 检查标题、正文与确认按钮 |

## 读图方法

- 先把 PNG 按目标像素查看，尤其注意字高、锯齿、角落和 1 像素边线。仪表首页用同一个 power 驱动多个对象。新表盘的指针、弧段和电池分格都服务于同一读数，不能通过改变数据来制造差异。
- 键盘页数字区的退格、确认图标在两版原生图中都有杂点。图标由当前 SGL 数字键盘底层绘制，给按钮换色不能保证修正图标。类似地，ArcLabel 有内部黑底、Launcher 示例入口呈弱化状态、部分文件对话框使用内置标题栏。要进一步控制这些细节需要单独检查绘制实现。
- 图像页含示范素材，多媒体页没有实际视频和 GIF 文件。文件系统页无真实挂载，不能据此宣称播放、路径选择、扫码识别或设备读取已通过。动画静帧也无法证明帧率。
- 照片参考与原生图不一样时先检查物理分辨率、屏幕方向、色深、主题继承和字库，再决定是否需要改底层。不要改动用户的触摸或扫描驱动来追逐截图差异。

## 离线复测

在发行目录打开 PowerShell。原始样例与新样例使用不同的输出路径。遇到非零退出码先处理首条错误。v0.1.2 发行包内置仿真工具。开发版需要 CMake、MinGW-w64 GCC 与 Ninja 或 mingw32-make。

~~~powershell
$old = '.\samples\WidgetGallery\project.xml'
$new = '.\skills\sgl-studio-beautify\assets\Atelier\project.xml'
$work = Join-Path ([IO.Path]::GetTempPath()) ('SglStyle-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
.\sglc.exe check $new
.\sglc.exe render $old --screen dashboard --output (Join-Path $work 'before.png')
.\sglc.exe render $new --screen dashboard --output (Join-Path $work 'after.png')
.\sglc.exe simulate $new --input adjust=35 --click nextPage --click switch6 --input choice=2
.\sglc.exe generate $old --output (Join-Path $work 'old')
.\sglc.exe generate $new --output (Join-Path $work 'new')
~~~

预期停留在 parameters。power=35，enabled=0，level=2。查看 step 是否为 35，check 与 led5 是否为 0，roll、tab 和 choice 是否都为 2。回归时需用相同输入对照原始 XML。真实滑动和弹出列表的操作体验应再用原生仿真确认。

## 资源对照

上述两个工程导出后的 budget.json 记录如下，单位为字节。示例覆盖 69 种控件，给定的堆空间不适合作为所有设备的默认值。

| 指标 | 原图鉴 | 美化版 |
|---|---:|---:|
| assetBytes | 78966 | 78966 |
| staticBytes | 644 | 673 |
| chartBytes | 13 | 13 |
| textBytes | 20 | 20 |
| heapBytes | 262144 | 262144 |
| bufferBytes | 19200 | 19200 |
| ramUsed | 281988 | 282017 |

已知 RAM 预算增加 29 B。图表和文本明细已在相关汇总中体现，不要再次累加。素材字节未增加，现代绘制和状态处理仍可能增加程序代码或运行开销。实际 Flash 用同一目标编译后的 MAP 对比；动态堆峰值、输入延迟、整屏刷新及功耗需另外实测。不能把 29 B 当成所有项目的固定代价。

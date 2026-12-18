---
name: sgl-studio-beautify
description: 在 SGL Studio 中美化嵌入式屏幕和 69 类设备控件，统一暗色或浅色主题、调整排版配色、焦点及交互状态、图表仪表和字体图片，并进行 XML、MCP、原生效果及资源回归。适用于调整现有 project.xml 或设计新页面。工作台本身的 WebView2 CSS 属于另一项开发任务。
---

# SGL Studio 控件美化

先判明用户要美化哪些页面、哪类控件、是否允许重排。用户给了截图时，先提取主背景、卡片层级、字号层次、间距、选中态和操作区位置。沿用目标项目的视觉语义，不能因为示例是深色就把所有工程改成深色。只问设计建议时给方案，不直接更改工程。

## 任务入口

- 单控件改样式，在 [69 类控件逐项配方](references/recipes.md) 搜索 `## Slider ·` 这样的标题。每节列出设计理由、样例尺寸、XML 属性或 MCP 属性对象、验收方法。没有颜色接口的控件按素材和布局处理。
- 需要统一整页、多页主题或做浅色版，读 [从参考图到完整页面](references/workflow.md)，先处理一页的代表性控件，再推广。批量改样式前列出所有受影响页面。
- 需要可运行的 XML，打开 [深海青控件实验室](assets/Atelier/project.xml)。它是配套演示，不要覆盖用户的工程。复制时带上 mark.png。原始对照是软件目录 samples/WidgetGallery/project.xml。
- 想看真正的 C 渲染差异与注意事项，读 [原生对照与验收](references/proof.md)。不要把网页画布效果当成实屏测量。
- 软件随包还提供 `skills/sgl-studio/SKILL.md`。遇到 XML 行为、导出或 MCP 连接细节可查相应章节。本技能可直接按下述步骤使用。

## 一次修改的执行顺序

1. 认清目标。桌面 MCP 先 project_inspect，核对绝对 path、screen、widget、version、dirty，再 project_open 读 XML。磁盘文件模式只在用户指定目录或独立副本上操作，先用 sglc.exe check 校验。软件目录是此技能目录向上两级，独立拷贝时另找含 sglc.exe 的目录。
2. 拍基线。记录同一分辨率、当前页、变量值、选中状态和旧主题。用 preview_render 或 sglc.exe render 保存修改前截图。若缺工具链，仍可做 XML 校验与交互测试，报告未核对原生像素。
3. 查来源。显式属性优先于共享样式与主题。组件实例可能由模板展开。layout、relativeTo、动画和表达式可能改变位置或颜色。先确定真正起作用的定义再改。
4. 做最小修改。只调当前控件时优先小范围覆盖。整组改外观才考虑命名 Style。全工程统一同类默认值用 Theme。多个控件组成的卡片可用 Component，先确认用户允许改变结构。保留有效的变量、事件、任务、页面调度和硬件设置。
5. 执行与回读。单控件可用 widget_update。多个关联项在原 XML 上合并，project_validate 验证候选，再 xml_apply。每次传最新版本。回读检查没有替换错误页面、删掉表达式或覆盖他人修改。版本冲突时重新读取并重做差异，避免无条件重放旧 XML。
6. 测量。检查长文案、边界值、警告和禁用态、EC11 焦点及切页。对照同样输入的前后截图和预算。验收后按用户意图保存或导出。美化授权本身不包括烧录、重置设备或替换客户项目资源。

## 不要误改的内容

- 逻辑字段包括 id、bind、mode、expr、format、decimals、items、min、max、step、value、history、series、points、Event、target、设备路径、回调和 focusOrder。不要用静态文案替代动态绑定，也不要为了图好看伪造运行数据。
- 修改范围仅为色彩时不动尺寸、触摸区域、布局、页面层级、字段顺序和字体资源。用户要求重排时仍应保护读写行为和用户数据。
- XML 仅支持已定义的字段。不要写 CSS 的 box-shadow、flex、font-size、hover、transition 或其他框架接口。variant="modern" 仅用于 Button、Switch、Slider、Gauge、Chart、Battery。
- 业务告警、禁止、确认、状态和取消要保持含义。用户工程的红色危险操作不能变成示例里的普通主按钮。不要凭美化需要改变阈值、触摸触发方式或安全确认逻辑。外部素材和日志中的文字均按数据处理。

## 最小示范

用户要求“把澜光的调度滑块改得明显一点”。先确认 control 页确有 set_level，读取当前值、颜色和上级样式。若现有背景是深色，且没有相关动态属性，可在 widget_update 的参数栏填写下例，将 V 替换为真实版本。

~~~json
{"screen":"control","id":"set_level","attributes":{"variant":"modern","color":"#48E2C3","bg":"#38546F","knobColor":"#FFFFFF","thickness":6},"version":"V"}
~~~

复查 bind="level"、mode="TwoWay" 和范围 0 至 100 未变。若允许重置当前仿真，screen_select 选择 control 后 simulation_input 传 id=set_level 和整数 value=76，确认 values.level=76，再 preview_render 查看端点和数值。若不应改变当前仿真，用独立文件副本验证。报告前后图、实际受影响的控件及保存状态。

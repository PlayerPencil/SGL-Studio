# 组件设计操作手册

## 先了解当前工程

1. 连接桌面 SglMCP，调用 project_inspect 获取当前版本，再用 component_catalog 查看内联定义、分类、revision 和实例位置。外部 src 先在桌面导入。不要直接改已展开的页面树。
2. 用 example_read({"example":"BatteryCard"}) 获取可编译的双卡片工程。用 project_open 取得当前工程 XML，只修改用户要求的部分。组件放在 Project/Components 下，名称避开现有控件名，View 内只有一个根控件。子控件 id 在单个模板内唯一。
3. 用 Param 声明接口，属性用 ${key} 引用。实例覆盖优先于 Param 的 default，再回退 default_key。不要声明 id、x、y、width、height 为参数。binding 填工程变量名，event 填 C 回调标识，颜色用 #RRGGBB 或 $主题色名。int 用 min、max，enum 用 options="V|A|W"，bool 用 true 或 false。缺省值留空时实例必须显式传值。

## 检查与应用

先 project_validate，再 component_expand({"screen":"home","id":"secondary","xml":"完整候选工程"})。检查 secondary_meter 绑定 reserve，报警阈值为 40，主卡仍绑定 charge。对于其他项目换成真实 screen 与实例 id。只校验的请求到此结束。用户授权修改时用 xml_apply 携带原 version 与完整 xml，版本冲突就重新读取差异。重新调用 component_catalog，检查所有受影响实例。通过 variable_set 改变数据，preview_render 查看原生截图，memory_analyze 检查资源。保存、生成、烧录按用户授权分别处理。

## 图形操作与交付

控件库 → 我的组件 → 新建组件，或双击页面实例。左栏加控件，中间拖动和调整尺寸，右侧填实际值再按 ↗ 开放参数。开放点击回调会生成 Call，业务函数由固件提供。用独立仿真修改变量并重新运行，检查阈值上下两侧。应用后模板更新所有实例，显式传值保留。复用页可导出 .sglpart，导入时核对版本和依赖冲突。系统字体需要目标电脑已安装，业务代码和跨页目标需在目标工程准备。

主题 → 主题与全局规范，可选择配色、圆角、字体和布局间距。默认保留局部覆盖。日夜模式通过 nightMode 布尔变量控制部分基础控件的 bg/color，检查两种状态的对比度。导出主题时先应用。不要把单实例工程的堆和显示缓冲重复计入每个组件。
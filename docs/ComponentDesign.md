# 组件设计与工程主题

![组件设计器](ComponentEditor.png)

## 用电池卡片开始

打开「示例 · 电池组件设计」，双击主卡。左侧选择 title，移动文字或拖动右下角调整尺寸。可撤销，也可取消整个草稿。应用会影响使用相同模板的所有实例。进入控件库「我的组件」，可按分类或名称查找，拖入页面或从空白矩形开始制作。当前画布编辑内联模板，单控件模板需用容器作根才能添加子控件。

先在属性栏填具体值，点 ↗ 开放接口，设置类型、默认值、整数上下限或以 | 分隔的枚举。绑定参数选择已有变量，事件参数对应点击回调。根节点的位置由实例控制。旧模板的 default_ 属性仍可读取。修改默认值只影响没有显式传值的实例。

![双卡原生渲染](BatteryCard.png)

独立仿真会临时生成只有一个实例的工程。修改变量、推进时间后重新渲染一帧，适合检查阈值、字号和布局。跨页导航、页面任务和连续触摸在整工程仿真里检查。预算包括当前工程声明和按模板尺寸计算的缓冲，堆与显示缓冲按工程共享。最终 Flash 和峰值 RAM 需结合目标链接和运行采样。

## 复用与主题

在复用页选中模板后导出 .sglpart。依赖按模板的静态引用递归收集，含变量、样式、图像、字体和内联子模板。文件合计上限 16 MiB。系统字体保留名称，需自行确认字体授权。导入含文件的包要先保存工程，文件写入工程目录并使用独立名称。同名主模板升级要求确认，保留实例参数。版本号用于人工核对，未提供自动迁移和历史仓库。同名同类型变量沿用目标值。动态拼接的资源、外部模板、业务代码和页面目标需手工核对。

主题页的「主题与全局规范」提供工业暗色、日间浅色、薄荷三套方案。可调整字体、圆角、已配置布局的间距和查看直接引用。默认保留显式属性。开启覆盖前请检查原有局部配色。应用后可以导出 Theme XML，导入替换主题节点，布局间距、页面显式值与字体文件需单独管理。日夜开关生成布尔变量 nightMode，作用于 Label、Button、Rect、Progress、Slider、Switch、Arc 支持的背景和前景，其他样式保持静态。保留的局部颜色会优先显示。

## 自定义绘制与验证

Canvas 设置 painter="spark"。固件编译定义 SGL_STUDIO_CUSTOM_DRAW=1，并由客户实现 void studio_paint_spark(sgl_surf_t *surf, sgl_area_t *area, sgl_obj_t *obj)，只绘制裁剪区。默认路径保留内置画布，桌面不会加载工程附带的任意 C 函数。

桌面 MCP 新增 component_catalog 与 component_expand，详见内置 Skill 的 references/component-design.md。使用 python tests/component_contract.py <sglc.exe> 比对独立展开前后的两套 C 和头文件、预算，并验证五组非法参数。运行浏览器回归前，用 sglc expand samples/BatteryCard/project.xml --output <临时目录>/card.flat.xml，然后运行 node tests/component_designer.cjs <临时目录>。需要 playwright-core 与 Chrome，可用 CHROME_PATH 指定浏览器。该测试模拟宿主通信。tests/mcp.py 使用真实桌面进程和隔离管道。
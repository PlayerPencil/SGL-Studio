# SGL Studio v0.1.3

本版更新自 v0.1.2。SGL Studio 是独立维护的第三方工具，与 SGL 官方项目无隶属关系。

## 下载与升级

- Windows 用户下载 SGL-Studio-v0.1.3-win-x64.zip，解压后运行 SglStudio.exe。运行环境需要 WebView2。旧版可在软件内确认更新。建议先保存工程，更新后从工程菜单打开新示例。
- 嵌入式开发者可单独下载 SGL-Studio-Engine-1.0.0-dev.4.zip。包含完整增强内核、示例配置、CMake 和通用移植接口，无需安装编辑器。LCD、触摸、DMA 和系统时钟由使用方接入。
- 已有上游代码的开发者可查看 [内核差异清单](https://github.com/PlayerPencil/SGL-Studio/blob/v0.1.3/engine/CHANGES.md) 或下载 .patch。基线为 sgl-org/sgl 的 867c908。增强内核按 MIT 许可开源，保留上游声明。

## 编辑器与代码生成

- 新建工程可配置屏幕、Flash、SRAM 和目标内核。支持导出完整 GUI、仅内核及通用移植接口、仅 UI。增强版完整包可按依赖裁剪模块。
- 控件库区分常用 44 类、全部 69 类和我的组件。增加属性联动、动画配置、点击播放、数字滚轮、虚拟列表及图像编码选项。
- 双击内联组件打开独立画布，支持拖动、调整尺寸、参数类型与范围、数据绑定、点击回调、缩略图、分类、搜索和组件包导入导出。新增「电池组件设计」示例。编辑器按模板展开生成 C。
- 增加工程主题与全局规范、主题导入导出、样式引用查看和部分控件日夜配色。Canvas 可关联固件自定义绘制函数。
- 增加堆峰值分析、显示缓冲建议和性能统计，完善页面调度、任务作用域、绑定批处理、原生仿真及实板报告采集。MCP 新增 component_catalog 和 component_expand，内置 Skill 补充组件设计指南。

## 内核与兼容性

- Studio Engine 1.0.0-dev.4 增加脏对象队列、相同属性跳过、RGB565 混合优化、帧时钟和滚轮行复用，改进进度条、滑块、电池和部分列表等控件。保留官方内核选项。
- 切换内核后请清理旧目标文件并完整重编。不同版本的结构布局可能变化。组件独立仿真按指定时间渲染单帧。日夜切换覆盖部分基础控件。板级加速效果依平台而异。
- [控件性能和资源对照](https://github.com/PlayerPencil/SGL-Studio/blob/v0.1.3/docs/Widget44.md) · [组件使用说明](https://github.com/PlayerPencil/SGL-Studio/blob/v0.1.3/docs/ComponentDesign.md) · [完整源码](https://github.com/PlayerPencil/SGL-Studio/tree/v0.1.3)

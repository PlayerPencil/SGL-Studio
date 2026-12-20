# SGL Studio Engine 1.0.0-dev.4 修改清单

随 SGL Studio v0.1.3 发布。由 PlayerPencil 独立维护，源自 [SGL 867c908](https://github.com/sgl-org/sgl/tree/867c908100a5cb1ed5bffb6f469765086c75b298)，保留原作者声明。此目录内的 Studio 增强代码亦按 [MIT](LICENSE) 开源。此声明仅适用于本内核目录。内核版本独立于编辑器版本。

## 相对上游的主要变化

- 核心与配置。增加脏对象队列、失效回退、按传输成本合并脏矩形以及重复写入抑制。队列溢出或几何关系复杂时回退，保留关闭开关。
- 绘制。优化 RGB565 透明和不透明像素、纯色混合及裁剪。提供可选 SSE2 和同步行加速接口。DMA 完成通知、缓存一致性及显示时序由移植方实现。
- dev.2。新增 sgl_studio_pace.h 分数帧计时与 sgl_studio_reel.h 滚动数字行复用。需要应用主动调用。接口本身不承诺固定帧率。
- dev.3。满足几何和样式条件的 Progress 按新旧填充区间刷新。复杂情况保持完整刷新。
- dev.4。增加 Slider 局部刷新、Battery 视觉状态判定，减少部分控件在不可见分块中的计算。调整 ViewList、FileBrowser 的预取容量和 Curve 的临时蒙版。Box 滚动条在舍入边界可能相差一个像素。
- Menu、Charge、Spinner 涉及结构或节流调整。切换内核后请用同一份配置完整重编，禁止混用头文件和目标文件。具体选项见 [README](README.md)。

编辑器的 XML、组件展开、页面调度生成、主题、MCP 和板级测试程序在内核之外。文件有改动不代表每种使用场景均有提速。实测范围见 [控件报告](https://github.com/PlayerPencil/SGL-Studio/blob/v0.1.3/docs/Widget44.md)。

## 文件对照

从双方 Git 树提取 source、cmake/config.h.in 和 LICENSE，用 git diff --no-index -w --numstat 忽略空白字符。共修改 58 个文件，新增 2 个文件。完整补丁额外包含空白规范化差异。上游 demos、examples 和根目录工程等未纳入内核分发。可在官方基线的干净副本中执行 git apply --check 和 git apply，参数均为发布页的 .patch 文件路径。补丁仅覆盖上述比较范围。

| 文件 | 类型 | 增行 | 删行 |
| --- | --- | ---: | ---: |
| [source/core/sgl_core.c](source/core/sgl_core.c) | 修改 | 76 | 3 |
| [source/draw/sgl_draw.c](source/draw/sgl_draw.c) | 修改 | 25 | 0 |
| [source/draw/sgl_draw_circle.c](source/draw/sgl_draw_circle.c) | 修改 | 16 | 0 |
| [source/draw/sgl_draw_line.c](source/draw/sgl_draw_line.c) | 修改 | 17 | 9 |
| [source/draw/sgl_draw_rect.c](source/draw/sgl_draw_rect.c) | 修改 | 139 | 2 |
| [source/include/sgl_cfgfix.h](source/include/sgl_cfgfix.h) | 修改 | 34 | 0 |
| [source/include/sgl_core.h](source/include/sgl_core.h) | 修改 | 11 | 0 |
| [source/include/sgl_studio_pace.h](source/include/sgl_studio_pace.h) | 新增 | 34 | 0 |
| [source/include/sgl_studio_reel.h](source/include/sgl_studio_reel.h) | 新增 | 101 | 0 |
| [source/widgets/arc/sgl_arc.c](source/widgets/arc/sgl_arc.c) | 修改 | 18 | 0 |
| [source/widgets/barcode/sgl_barcode.c](source/widgets/barcode/sgl_barcode.c) | 修改 | 19 | 0 |
| [source/widgets/battery/sgl_battery.c](source/widgets/battery/sgl_battery.c) | 修改 | 32 | 5 |
| [source/widgets/box/sgl_box.c](source/widgets/box/sgl_box.c) | 修改 | 23 | 6 |
| [source/widgets/button/sgl_button.c](source/widgets/button/sgl_button.c) | 修改 | 16 | 3 |
| [source/widgets/calendar/sgl_calendar.c](source/widgets/calendar/sgl_calendar.c) | 修改 | 21 | 1 |
| [source/widgets/canvas/sgl_canvas.c](source/widgets/canvas/sgl_canvas.c) | 修改 | 21 | 1 |
| [source/widgets/charge/sgl_charge.c](source/widgets/charge/sgl_charge.c) | 修改 | 15 | 0 |
| [source/widgets/charge/sgl_charge.h](source/widgets/charge/sgl_charge.h) | 修改 | 11 | 0 |
| [source/widgets/chart/barchart/sgl_barchart.c](source/widgets/chart/barchart/sgl_barchart.c) | 修改 | 42 | 20 |
| [source/widgets/chart/linechart/sgl_linechart.c](source/widgets/chart/linechart/sgl_linechart.c) | 修改 | 19 | 1 |
| [source/widgets/checkbox/sgl_checkbox.c](source/widgets/checkbox/sgl_checkbox.c) | 修改 | 11 | 1 |
| [source/widgets/circle/sgl_circle.c](source/widgets/circle/sgl_circle.c) | 修改 | 13 | 0 |
| [source/widgets/curve/sgl_curve.c](source/widgets/curve/sgl_curve.c) | 修改 | 23 | 0 |
| [source/widgets/digitalclock/sgl_digitalclock.c](source/widgets/digitalclock/sgl_digitalclock.c) | 修改 | 18 | 1 |
| [source/widgets/dropdown/sgl_dropdown.c](source/widgets/dropdown/sgl_dropdown.c) | 修改 | 22 | 1 |
| [source/widgets/filebrowser/sgl_filebrowser.c](source/widgets/filebrowser/sgl_filebrowser.c) | 修改 | 27 | 3 |
| [source/widgets/gauge/sgl_gauge.c](source/widgets/gauge/sgl_gauge.c) | 修改 | 23 | 4 |
| [source/widgets/gif/sgl_gif.c](source/widgets/gif/sgl_gif.c) | 修改 | 10 | 4 |
| [source/widgets/gifdec/sgl_gifdec.c](source/widgets/gifdec/sgl_gifdec.c) | 修改 | 0 | 1 |
| [source/widgets/gifdec/sgl_gifdec.h](source/widgets/gifdec/sgl_gifdec.h) | 修改 | 0 | 1 |
| [source/widgets/icon/sgl_icon.c](source/widgets/icon/sgl_icon.c) | 修改 | 9 | 1 |
| [source/widgets/img/sgl_img.c](source/widgets/img/sgl_img.c) | 修改 | 38 | 1 |
| [source/widgets/keyboard/sgl_keyboard.c](source/widgets/keyboard/sgl_keyboard.c) | 修改 | 17 | 2 |
| [source/widgets/label/sgl_label.c](source/widgets/label/sgl_label.c) | 修改 | 16 | 0 |
| [source/widgets/led/sgl_led.c](source/widgets/led/sgl_led.c) | 修改 | 29 | 1 |
| [source/widgets/line/sgl_line.c](source/widgets/line/sgl_line.c) | 修改 | 20 | 3 |
| [source/widgets/menu/sgl_menu.c](source/widgets/menu/sgl_menu.c) | 修改 | 29 | 2 |
| [source/widgets/menu/sgl_menu.h](source/widgets/menu/sgl_menu.h) | 修改 | 11 | 0 |
| [source/widgets/msgbox/sgl_msgbox.c](source/widgets/msgbox/sgl_msgbox.c) | 修改 | 25 | 17 |
| [source/widgets/numberkbd/sgl_numberkbd.c](source/widgets/numberkbd/sgl_numberkbd.c) | 修改 | 46 | 7 |
| [source/widgets/polygon/sgl_polygon.c](source/widgets/polygon/sgl_polygon.c) | 修改 | 36 | 24 |
| [source/widgets/progress/sgl_progress.c](source/widgets/progress/sgl_progress.c) | 修改 | 54 | 6 |
| [source/widgets/qrcode/qrcode.c](source/widgets/qrcode/qrcode.c) | 修改 | 0 | 1 |
| [source/widgets/qrcode/sgl_qrcode.c](source/widgets/qrcode/sgl_qrcode.c) | 修改 | 19 | 0 |
| [source/widgets/rect/sgl_rect.c](source/widgets/rect/sgl_rect.c) | 修改 | 12 | 0 |
| [source/widgets/ring/sgl_ring.c](source/widgets/ring/sgl_ring.c) | 修改 | 18 | 0 |
| [source/widgets/roller/sgl_roller.c](source/widgets/roller/sgl_roller.c) | 修改 | 21 | 2 |
| [source/widgets/scope/sgl_scope.c](source/widgets/scope/sgl_scope.c) | 修改 | 19 | 3 |
| [source/widgets/scrollview/sgl_scrollview.c](source/widgets/scrollview/sgl_scrollview.c) | 修改 | 23 | 2 |
| [source/widgets/slider/sgl_slider.c](source/widgets/slider/sgl_slider.c) | 修改 | 58 | 2 |
| [source/widgets/spinner/sgl_spinner.c](source/widgets/spinner/sgl_spinner.c) | 修改 | 17 | 0 |
| [source/widgets/spinner/sgl_spinner.h](source/widgets/spinner/sgl_spinner.h) | 修改 | 11 | 0 |
| [source/widgets/stepper/sgl_stepper.c](source/widgets/stepper/sgl_stepper.c) | 修改 | 14 | 2 |
| [source/widgets/switch/sgl_switch.c](source/widgets/switch/sgl_switch.c) | 修改 | 30 | 0 |
| [source/widgets/table/sgl_table.c](source/widgets/table/sgl_table.c) | 修改 | 30 | 0 |
| [source/widgets/tabview/sgl_tabview.c](source/widgets/tabview/sgl_tabview.c) | 修改 | 21 | 6 |
| [source/widgets/textbox/sgl_textbox.c](source/widgets/textbox/sgl_textbox.c) | 修改 | 19 | 0 |
| [source/widgets/textedit/sgl_textedit.c](source/widgets/textedit/sgl_textedit.c) | 修改 | 10 | 1 |
| [source/widgets/toast/sgl_toast.c](source/widgets/toast/sgl_toast.c) | 修改 | 9 | 14 |
| [source/widgets/viewlist/sgl_viewlist.c](source/widgets/viewlist/sgl_viewlist.c) | 修改 | 27 | 3 |

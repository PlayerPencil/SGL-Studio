# 组件制作与控件库

在「控件」中，默认展示 44 个常用入口。「全部」保留原有 69 个标签。按中文名称或 XML 标签搜索会自动检索全部控件，例如 GifDec。分类仅影响入口显示，旧工程仍按原标签解析。

## 从画布制作

1. 打开「计数器」示例。从画布空白区域拖动框住文本和按钮。如果背景上有控件，按住 Shift 再拖动。单个普通控件也可右键选择「制作组件」，或在「属性 → 行为」中选择「制作自定义组件」。
2. 右侧「制作组件」里输入英文标识，例如 MyCard。勾选允许实例修改的属性，可把参数名改成 reading、caption、counterVar。绑定变量和事件中的变量会分别开放，方便分别指定读写来源。多选会用透明矩形保留相对位置，框选支持固定坐标的页面直属控件。原对象保留，创建时不会改动其他控件对原对象的引用。
3. 对无点击事件的按钮，可填入 on_start 之类的 C 函数名。对尚未绑定的兼容控件可选择工程变量。已有事件和绑定随组件保留。创建后可从「复用」修改视图 XML，事件和参数遵循原有 Component、View 与 ${参数} 语法。
4. 点击「创建组件」。在右侧检查参数后点「添加到当前页面」。选中实例后可修改位置与参数。每个实例有独立的 ID 前缀。控件参数的默认值保存在定义的 default_ 前缀属性中，展开后不进入目标固件。
5. 「收藏到本机」保存在当前 WebView 用户配置目录。切到其他工程，打开「控件 → 我的组件」或「复用 → 我的组件」，点击收藏项导入。跨电脑使用「导出 XML」与「导入组件 XML」。同名导入会追加数字，不覆盖已有定义。

组件 XML 包含定义、事件和参数，不自动打包外部字体、图片、子组件、样式或关联变量。跨工程后应检查这些依赖以及目标页面、任务、回调和内部引用。仅导入受信任的 XML。外部引用的页面需要先在源文件中修改或转为内联。若桌面重装后需要恢复收藏，请提前导出 XML。

## 风格

选择按钮、滑块、开关、进度条、仪表、电池、曲线图、表格、键盘或数字键盘，在属性面板选择深蓝、薄荷或夜间。也可在「主题」选择对应控件默认样式后应用。会写入该控件支持的配色属性，部分控件会切换为现代绘制，显式属性优先于主题。可用撤销恢复。配色在生成阶段解析，不要求 MCU 维护额外的配色表。

## 验证

在源码根目录执行以下命令，开发测试需要 Node.js、可用的 playwright-core 模块、Chrome 和已编译的 sglc。可用 CHROME_PATH 指定浏览器路径，CLI 加到 PATH 后执行。使用独立的临时目录。

~~~powershell
$dir = New-Item -Type Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid()))
node tests/components.cjs "$dir/part.xml"
sglc generate "$dir/part.xml" --output "$dir/generated"
sglc expand "$dir/part.xml" --output "$dir/inline.xml"
sglc generate "$dir/inline.xml" --output "$dir/inline"
sglc simulate "$dir/part.xml" --click mycard1_plus
foreach($name in 'ui.c','ui.h','budget.json'){
    if((Get-FileHash "$dir/generated/$name").Hash -ne (Get-FileHash "$dir/inline/$name").Hash){throw $name}
}
~~~

网页测试模拟宿主消息，实际运行浏览器交互。其后使用真实生成器核验组件实例点击令 count 从 0 变为 1，原文本和实例文本同步为 1。此次实测中，与相同布局的展开版本对比，ui.c、ui.h、budget.json 逐字节一致。带三位固定数字和两位滚轮的测试工程中，两边预算均为 22,915 B，含 131 B 静态、16,384 B 堆预留和 6,400 B 显示缓冲。预算未含所有引擎及业务代码。这项验证说明组件抽象本身不引入额外目标代码，未测量实板帧率。

# 离线命令、验证与澜光实操

## 约定

从发行目录运行 PowerShell。各次调用重新读取磁盘 XML。命令的参数按传入顺序执行。每个参数开关都紧跟一个值。脚本中检查 `$LASTEXITCODE`，失败停止后续依赖步骤。路径包含空格用变量并保持为一个参数。XML、JSON、命令行的转义规则不同，不要把字符串拼成 shell 命令执行。

~~~powershell
$cli = (Resolve-Path -LiteralPath '.\sglc.exe').Path
$work = Join-Path ([IO.Path]::GetTempPath()) ('SglPractice-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
Copy-Item -LiteralPath '.\samples\Helio' -Destination $work -Recurse
$p = Join-Path $work 'Helio\project.xml'
& $cli check $p
if ($LASTEXITCODE) { throw '工程校验失败' }
& $cli expand $p --output (Join-Path $work 'expanded.xml')
& $cli analyze $p
~~~

澜光示例应通过校验，原版 5 页、28 个变量。expand 将样式、组件和引用等展开，供查找实例 id、默认字段和布局。请勿覆盖原工程。analyze 返回 width、height、fullFrameBytes、tenLineBytes、bufferBytes、widgets、textBufferBytes、variableBytes 等粗估数据，不是目标链接报告。

## 按顺序模拟操作

| 选项 | 含义 |
|---|---|
| --screen alerts | 直接到指定页，方便隔离检查；验证导航应实际点击入口 |
| --click nav_control | 当前页按 id 点击 |
| --input set_level=76 | 模拟输入数字，验证控件回写 |
| --set level=76 | 程序主动改变量，不证明 TwoWay 或 valueChanged |
| --event reset=longClicked | 直接派发特定事件，不涉及真实手指时长 |
| --tick 1000 | 推进 1000 ms，需要多个周期就重复传参 |
| --nav setup | 将当前页压栈进入 setup |
| --nav back 或 --nav home | 回上页或清空历史回启动页 |
| --output 路径 | expand、render 指文件，generate 指目录。预先创建输出父目录 |

~~~powershell
$r = & $cli simulate $p --click nav_control --input set_level=76
if ($LASTEXITCODE) { throw '仿真失败' }
$s = $r | ConvertFrom-Json
if ($s.Screen -ne 'control' -or $s.Values.level -ne 76) { throw '调度控制回写失败' }
& $cli simulate $p --click nav_alerts --click sw_fault
& $cli simulate $p --click nav_alerts --click sw_fault --click sw_fault
& $cli simulate .\samples\PowerLab\project.xml --click start --tick 1000 --input cell=1 --input step=390
& $cli simulate .\samples\PowerLab\project.xml --click start --tick 1000 --event reset=longClicked
~~~

看 Screen、PageStack、Values、Running、bindings。fault 第一次预期 1，第二次 0。PowerLab 第一个命令应有 temp=334、limit=390、index=1，绑定文字 t=33.4、marginValue=5.6、voltage=3257。下一条长按复位后 temp=324。不要把文本中的 33.4 当作保存的整数。

## 截图、导出与交付

~~~powershell
& $cli render $p --screen home --output (Join-Path $work 'home.png')
if ($LASTEXITCODE) { throw '原生渲染失败' }
& $cli render $p --click nav_control --input set_level=76 --output (Join-Path $work 'control.png')
$dest = Join-Path $work 'out'
& $cli generate $p --output $dest
if ($LASTEXITCODE) { throw '导出失败' }
Get-ChildItem -LiteralPath $dest
Get-Content -LiteralPath (Join-Path $dest 'budget.json') -Raw -Encoding UTF8
~~~

render 运行生成的 C 与本机 SGL，PNG 使用逻辑尺寸。它重建预览并传递页面和变量最终状态，不能精确重放触摸、所有动画中间帧或历史曲线。检查 800×480 全图、中文、标题、数值与单位、导航选中态。generate 从 XML 生成，不会把上一个命令的运行期值落盘。未指定 --output 时 generate 写工程旁 generated，render 写当前目录 preview.png。交付要求是源代码时不必额外烧录。

## 其他入口

- `.\sglc.exe map "路径\firmware.map"` 用于可识别的 GNU MAP。与编译器汇总交叉核对，不能用其他工程的 MAP 代替。
- `.\sglc.exe mcp $p` 是早期独立进程模式，使用自己的内存副本，工具集和参数与桌面不同。没有桌面联动和 project_save。只适用于用户明确要离线旧接口的情况，先读取其 tools/list。
- Python SDK 位于 sdk/sgl_studio.py。要复现本文练习，首选随技能提供的 scripts/verify.py。它不需要额外 pip 依赖，不改用户工程。

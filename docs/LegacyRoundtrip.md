# 旧工程回归 · 01-2 与 10-2

[逐项结果及 SHA-256](bench/legacy-roundtrip.csv)

| 检查项 | b4b2369 旧版桌面 | 251c074 测试版桌面 |
|---|---:|---:|
| 打开、导出、保存、重建工作区并重新打开 | 78 / 78 | 78 / 78 |
| 源 XML 与保存文件的 XML 树相同 | 78 / 78 | 78 / 78 |
| 保存前后重新导出，文件清单和逐文件哈希相同 | 936 / 936 | 936 / 936 |
| 编译生成的 C，启动原生仿真并解码 BMP | 78 / 78 | 78 / 78 |
| 对照同一份原生包、同一同步点的帧 | 基准 | 78 / 78 相同 |
| 对照保存后的工程文件 SHA-256 | 基准 | 78 / 78 相同 |

## 样本和判定

输入来自冻结版的 BatteryMonitor、Components、Counter、Helio、ModernKit、PowerLab、StudioFlow、Volt、WidgetGallery，以及由 tests/profile_widgets.py 提取的 69 份单控件 XML。空白与纯引擎基准不计入。每次运行复制 83 个输入文件，结束时复查原文件 SHA-256，未修改原工程。样本中的引用文件、图片和字体状态也参与重开核对。

在 Windows x64 发布版程序集上直接调用桌面工作区 Load、init、export、save、native、frame。每项都在新进程里运行，保存后释放工作区再重建并从磁盘读取。覆盖真实读写及仿真路径，未逐项点击 WebView2 菜单。XML 树比较忽略声明、缩进和换行格式的重新序列化。打开前后核对 XML、展开后的 XML、启动页、变量值、图片和字体状态。导出结果在每个版本内部按字节比对，包含 ui.c、ui.h、assets、bindings.csv、字体和图片清单等。生成器版本改变后 C 文本预期会变化，表中另列新旧 ui.c 哈希。

两组分别发布桌面程序，固定同一个原生包，preview-kit.zip 的 SHA-256 为 D95904A9279AAC3A6414DDF1D788734A2FCC6EABCFE61F2E16BC93FA3838F387。保存后生成的 C 可编译、可运行，取选页和 sync-end 完成后、桌面推进墙钟时间前的 BMP 比对。再通过正常 frame 请求读取、解码并核对分辨率。同步帧相同只代表同一输入和时刻，未覆盖每个控件的全部事件或物理显示效果。

## 交叉检查

首次使用不同原生包及普通 frame 请求时 76 / 78 一致，Menu 和 NumberKeyboard 有差异。普通请求会按主机经过的时间推进动画。固定同一包但保留墙钟推进时差异项变成 PowerLab 和 WidgetGallery。独立交换新旧工作区程序集与原生包，各组合运行两次，Menu 均重现同一帧。NumberKeyboard 的 800 × 480 画面有 8 个像素的颜色随原生包变化，同包切换工作区没有该差异。旧包源自此前的 E-Bike 测试目录，SHA-256 为 5636AD5E7B3FDEF82095BCF101070D1941586A71829E3B36A8E06CD362ED09D7。跨原生包的像素差异原因未定位到引擎代码行，独立保留该观察。

## 复测方法

需要 Windows、.NET 10 SDK、Python 3 和完整发布目录。先在冻结版生成 69 个控件的基准 XML。准备好两个独立发布目录，为桌面程序兼容性对照使用相同的 native 文件夹。命令中的发布目录指含 SglStudio.dll、Core.dll 和 native 子目录的 app 文件夹。所有输出写入新建临时子目录，可设置环境变量 SGL_ROUNDTRIP_FRAMES=1 保留两个时间点的 BMP。并行度默认 4，本轮使用 5。

```powershell
python tests/legacy_roundtrip.py 冻结源码 旧版app 临时目录 --jobs 5
python tests/legacy_roundtrip.py 冻结源码 新版app 临时目录 --jobs 5
python tests/compare_legacy.py 旧版结果目录/results.csv 新版结果目录/results.csv 对比.csv
```

如某个项目失败，先查看该行 error 与对应 project.xml.result.json。每次测试都使用新的临时目录，禁止把工作中的项目改为测试输出。

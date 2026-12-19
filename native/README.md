# SGL 原生离屏仿真

预览按锁定的 SGL 版本编译真实的 ui.c 和可选 assets.c。Windows x64 子进程读取 hardware.json 指定的 8、16、24 或 32 位色深，使用 16 行显示缓冲和 10 MiB 模拟堆。像素、触摸派发、事件、文本和控件由 SGL 处理。此内存配置仅用于桌面验证。启动后检查 ui_is_ready()，初始化失败返回退出码 1。

## 构建

v0.1.2 的完整发行包内置 TinyCC 0.9.28rc（3d75aa81），支持 8/16/24/32 位色深。运行时只编译预览入口、生成的 UI 和资源，在独立临时目录链接对应 engine.o。打包脚本 native/package.ps1 从 GitHub 下载固定版本源码并核验 SHA-256，在开发机编译 Win64 工具，缓存于 native/obj/downloads。发行包 app/native 内包含编译器、源码压缩包、TinyCC-LGPL.txt、和 preview-kit.zip。可从源代码重新打包替换工具。以下为开发者手工构建流程。

使用 Windows PowerShell 或 PowerShell 7，确保 PATH 包含 MinGW-w64 GCC、CMake 3.18+ 及 Ninja 或 mingw32-make。在源代码根目录执行以下命令。发行版如已含 third_party/sgl，可跳过 submodule 命令。generated 目录应已由当前版本编译器导出。

```powershell
git submodule update --init
./native/build.ps1 -Generated ./generated -BuildDir ./native/build
'frame native/build/首页.bmp','quit' | ./native/build/sgl_preview.exe
```

v0.1.2 的完整发行包内置 TinyCC 0.9.28rc（3d75aa81），支持 8/16/24/32 位色深。运行时只编译预览入口、生成的 UI 和资源，在独立临时目录链接对应 engine.o。打包脚本 native/package.ps1 从 GitHub 下载固定版本源码并核验 SHA-256，在开发机编译 Win64 工具，缓存于 native/obj/downloads。发行包 app/native 内包含编译器、源码压缩包、TinyCC-LGPL.txt、和 preview-kit.zip。可从源代码重新打包替换工具。以下为开发者手工构建流程。

使用 Windows PowerShell 5.1 管道发送中文路径时请先设置 `$OutputEncoding = [Text.UTF8Encoding]::new($false)`。仅构建可信的 C 文件。定义 SGL_STUDIO_PREVIEW 后，生成器忽略自定义 Call 函数，预览不链接 user/ui_events.c。实际业务回调须另做目标工程测试。

## 进程协议

标准输入和输出均使用 UTF-8，以换行符分隔，每条命令最多 4094 字节。启动响应 READY。每条命令返回 OK 或 ERR，get 返回 OK 加空格及十进制整数。坐标以屏幕左上角为原点，单位为像素。

| 命令 | 作用 |
|---|---|
| frame 文件路径.bmp | 保存未压缩 32 位 BMP，文件路径可含空格，无需引号 |
| click x y | 按下 60 ms 并松开 |
| down x y、move x y、up x y | 分步注入触摸动作 |
| set 变量名 整数 | 写入有符号 32 位数值，布尔使用 0 或 1 |
| get 变量名 | 读取当前值 |
| screen 页面标识 | 切换当前页 |
| tick 毫秒数 | 推进虚拟时钟 0 至 60000 ms |
| quit | 正常结束；关闭输入流也会退出 |

预览初始化时运行 100 ms，每次触摸、切屏或写变量后再运行 40 ms。等待下一条指令时虚拟时钟暂停。读取或抓帧不改变时钟。

C# 封装 NativePreview.StartAsync 会在 %TEMP%\sglpreview\build-目录散列 下缓存引擎、最近一次构建的生成文件与可执行文件。由文件锁串行化多个客户端的构建，独立运行目录允许同时打开多个预览。关闭客户端后可以清理此缓存。切换 GCC、生成器或编译环境后请使用新的构建目录或清理旧缓存。
导出 samples/BatteryMonitor 后运行 `./native/test.ps1 -Generated ./generated`，可自动验证两页间导航、开关和滑块回写、按钮、变量及三个不同的帧。

## 图像回归

先构建 src/Cli，并保证 dotnet 运行时可用。执行 `./native/test-images.ps1` 或通过 -Cli 指定 sglc.exe。脚本创建 RGBA 输入，实际编译和运行 SGL，逐像素比较 RGB565 原图、RLE 和 QOI 的帧输出，验证多种透明格式以及多尺寸、动态图片和额外控件。测试产物在 native/build/pictures 下。

原生预览按逻辑宽高渲染，保留 SGL 各色深的颜色量化特征，包括 8 位下文本边缘的混色偏差。总线字节交换、物理旋转、外部存储和目标板堆大小由实际驱动及固件验证。上游 Avi 只支持 16 或 24 位，GifDec 和 UnzipImage 采用 16 位。引擎缓存按源码路径和色深隔离。

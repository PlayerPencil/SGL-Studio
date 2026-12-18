# sgl_font_conv_cli

Windows x64 可执行文件来自 [sgl-org/sgl_font_conv_cli](https://github.com/sgl-org/sgl_font_conv_cli/tree/f64d43af91b827a3e9cd6d572a3f5828be460caf)，版本 f64d43af91b827a3e9cd6d572a3f5828be460caf。未修改上游源码。使用该版本仓库内的 FreeType 2.14.3 静态构建。CLI 的 MIT 许可证见 LICENSE.txt，FreeType 许可证见 FTL.TXT。GeneratedNotice.txt 保留上游生成文件的 MIT 声明。

Portions of this software are copyright © 2026 The FreeType Project (https://freetype.org). All rights reserved.

重建时在临时目录运行以下 PowerShell 命令，要求 MinGW GCC、ar 和 mingw32-make。将产物复制至本目录后重新发布软件。不同编译器版本与时间戳会改变文件哈希。

~~~powershell
git clone https://github.com/sgl-org/sgl_font_conv_cli.git
Set-Location sgl_font_conv_cli
git checkout f64d43af91b827a3e9cd6d572a3f5828be460caf
Set-Location source
New-Item -ItemType Directory -Force ft_objs
mingw32-make -j8 CC=gcc
~~~

本次交付的 sgl_font_conv.exe SHA-256 为 3FC18040ADD1DE779756232225495789D81E1821B6118E6C939C0CAD3CE0779E。

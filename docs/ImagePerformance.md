# 04 图片资源实测

以下数据来自 Windows x64、MinGW GCC 15.2、SGL 867c908。真实生成 assets.c 和 ui.c，编译并启动原生仿真，再用同一 SGL 引擎直接绘制到内存并与参考图逐像素比较。数据仅代表合成图片和桌面处理器。下表容量只计编码载荷，未计解码程序、描述符、对齐及最终链接布局。

## 使用方法

在 Images 区声明资源并通过 Image 的 src 或 images 引用。增强编码仅支持 16 位显示和普通 Image。旧工程的 none、auto、rle、qoi 不改变解码策略。保留原生格式对接不带 Studio 扩展的程序。

```xml
<Images>
  <Image id="icon" src="icon.png" format="A4" compression="none"/>
  <Image id="wide" src="sky.png" format="RGB565" compression="rowQoi"/>
  <Image id="plate" src="plate.png" format="RGB565" compression="rowRle"/>
  <Image id="pose0" src="0.png" format="RGB565" compression="delta"/>
  <Image id="pose1" src="1.png" format="RGB565" compression="delta"/>
</Images>
```

- A4 取最不透明像素的颜色作为单色前景，Alpha 四舍五入到 16 级，适合单色图标。不同颜色可共享同一遮罩。多色图片会丢失原有配色。
- rowRle 用于重复色块，rowQoi 用于宽图。每行独立，32 位小端行偏移表含末尾边界。两者仅存 RGB565，指定 RGB565 会舍弃透明度。
- delta 使用同一尺寸、同一存储类型下第一张参与生成的 delta 图片为关键帧，后续帧仅存与关键帧不同的完整行。跳转任意帧只需一次关键帧引用。若每行都变化，推荐直接使用 rowQoi。
- 生成的 ui.c 自动绑定解码器。业务代码直接切换时调用 assets.h 的 sgls_image_bind(obj,&pose1)。增强资源不能直接交给普通 SGL 图片接口或背景绘制。外存映射更新后调用 sgls_image_invalidate()，再标记相关控件为脏。ui_assets_load 已自动失效。单 UI 线程使用。
- 默认像素缓存 0 B。给 assets.c 增加编译定义 SGLS_IMAGE_CACHE_PIXELS=1024 可开启共享单行缓存，像素数据 2048 B，另有一个指针及一项 unsigned 的缓存标记。宽度超过预算则直接绘制，无动态分配。A4 始终与当前背景混合。不要仅为顺序整帧播放开启缓存。
- 可定义 SGLS_IMAGE_ERROR(pix,y) 记录异常。损坏行显示黑色。解码器检查范围与编码语法，不验证完整性，外存内容建议另做哈希校验。

## 04-1 去重与遮罩

100×100 ARGB8888 载荷 40000 B，A4 为 5000 B，降低 87.5%。红绿两版共用一份，逐像素混色比对通过。不同路径的相同图片只存一份。另用全零 RGB565 与 ARGB4444 验证相同字节不会误合并。

## 04-2 读第 450 行

每组 201 次，单位 µs。冷指每次手动失效软件行缓存，暖指重复读同一行。未清除 CPU 缓存。覆盖 480 行的每一行、跨游程局部区域、首尾、短表、越界偏移、非法游程和截断 QOI。断言全部通过。

| 像素宽度 | 分行 RLE 载荷 B | 分行 QOI 载荷 B | RLE 冷 / 暖 P95 | QOI 冷 / 暖 P95 |
|---|---:|---:|---:|---:|
|480|144484|95872|1.0 / 0.2|1.2 / 0.2|
|800|239524|156498|1.6 / 0.3|2.0 / 0.3|
|1024|305764|200624|2.0 / 0.3|2.6 / 0.3|

同一 2048 B 缓存配置，800 宽原生 RLE 载荷 237600 B，P95 377.6 µs，原生裸图 768000 B，P95 0.1 µs。分行 RLE 额外增加 1924 B 索引。独立解码计数为冷 201 行、暖 0 行，零缓存时两组均为 201 行。零缓存进程中原生 RLE 为 453.2 µs，分行 RLE 1.4 µs，分行 QOI 3.4 µs。计时受同机负载影响。

## 04-3 序列

4 张 800×480 图，后 3 张分别改变 10 行。独立 rowQoi 合计 616831 B，差分序列 162750 B，减少 454081 B，约 73.6%。每组 20 次顺播、跳帧及逆播序列，共 180 帧、86400 次行解码，切换资源后完整画面与局部裁剪逐像素一致。实测一次运行如下，耗时仅为内存绘制，不含 LCD、传输与 VSYNC。

|像素缓存|独立序列 µs/帧|差分序列 µs/帧|
|---|---:|---:|
|0 B|874.222|1124.759|
|2048 B|999.977|985.386|

零缓存该轮差分慢约 29%，前一次运行 822.436 与 819.097 µs/帧。差分侧重降低存储，速度受测试负载影响，未将其设为默认。

## 复现

使用已构建的 Release sglc.exe、Python 3、Pillow、GCC、Ninja 和 CMake，在仓库根目录执行以下命令。测试输出目录应当单独指定。

```powershell
python -m pip install Pillow
python tests/profile_images.py path/to/sglc.exe path/to/isolated-test
```

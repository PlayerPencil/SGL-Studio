# 03-1 相同数据与原地址图片更新

同一数值可重复写入生成的 ui_set_* 函数。Studio 增强 Image 使用 sgls_image_bind 绑定不可变资源，重复绑定相同描述符会跳过绘制。普通 SGL 的 sgl_img_set_pixmap 仍然支持无条件重设，保持原有行为。动态采样、逐帧动画和其他需要时间推进的业务应单独测试。

若外置图像的内容发生变化，而描述符与像素流地址不变，应在 UI 线程完成写入后调用 assets.h 中的 **sgls_image_refresh(obj)**。参数为已初始化 Image 的 sgl_obj_t 指针，传 NULL 无操作。函数清除可选 Studio 行缓存，调用原生设置函数重置解码器和行索引，并标记对象为脏。下一次 sgl_task_handler 执行刷新。多个对象共享同一外部存储时，应逐个标记受影响的对象。

只允许这样更新可写像素存储，如 ui_assets_load 载入的非映射外存副本。不要写入 const 内置资源。格式、宽高和缓冲长度必须保持不变。若需切换描述符，应重新绑定完整资源。生成的辅助函数为 static inline，不增加静态变量。

## 实测

Win64 Release、SGL 原生引擎、96×64 RGB565，16×1 红色 rowRle 图片和绑定整数 7 的标签。预热后分别重复写入 7 并重设同一张图片 1000 次，每次推进时钟 10 ms 并运行一次任务，统计实际 flush 回调。零缓存和 16 像素缓存结果相同。

| 操作 | 新增提交 | 提交像素 |
|---|---:|---:|
| 原生 sgl_img_set_pixmap 与同值写入 1000 次 | 1000 | 16000 |
| 增强 sgls_image_bind 与同值写入 1000 次 | 0 | 0 |
| 在同地址将红色游程改为绿色，未请求刷新 | 0 | 0 |
| 调用 sgls_image_refresh 后 | 1 | 16 |

断言验证了刷新前显示红色、刷新后全部 16 个像素均为纯绿，且像素流与描述符指针始终未变。该对照隔离的是原生 setter 与 Studio 增强绑定方式的差异，不能推断旧版变量写入本身存在重复刷新。

使用 Release sglc.exe、Python 3、Pillow、GCC、CMake 和 Ninja 复现。

```powershell
python tests/same_image.py path/to/sglc.exe path/to/isolated-test
```

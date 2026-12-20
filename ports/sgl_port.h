/**
  * @file      sgl_port.h
  * @brief     与芯片无关的 SGL 帧缓冲注册、提交和时间推进接口
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-20
  * @version   V1.0 - 同步和异步传输共用的移植契约
  */
#pragma once
#include "sgl_config.h"
#include "sgl.h"
#ifdef __cplusplus
extern "C" {
#endif
/**
 * @brief 注册应用提供的缓冲与提交回调并启动 SGL。
 * @details 像素数组和描述符必须长驻。回调收到闭区间坐标，传输真正结束后调用一次 sgl_fbdev_flush_ready()。
 * @param[in,out] fb 应用持有的显示描述符，buffer_size 单位是像素，双缓冲时两个地址必须不同。
 * @return 成功返回零，配置无效返回 -1，引擎启动失败返回非零。
 * @note 仅在 GUI 线程启动时调用一次，成功后由应用调用 ui_init 或创建自己的页面。
 */
static inline int studio_port_init(sgl_fbinfo_t *fb)
{
    if (!fb || !fb->flush_area || !fb->buffer[0] ||
        fb->xres != STUDIO_WIDTH || fb->yres != STUDIO_HEIGHT ||
        fb->buffer_size < (uint32_t)STUDIO_WIDTH * UI_BUFFER_LINES) return -1;
#if UI_BUFFER_COUNT == 2
    if (!fb->buffer[1] || fb->buffer[0] == fb->buffer[1]) return -1;
#else
    if (fb->buffer[1]) return -1;
#endif
    if (sgl_fbdev_register(fb)) return -1;
    return sgl_init();
}
/**
 * @brief 在 GUI 线程推进实际经过的毫秒数。
 * @details 传入同一时段的计时增量，业务任务在绘制前执行。不可再由中断重复累加 SGL 时基。
 * @param[in] elapsed_ms 实际经过的毫秒数，空闲轮询可为零。
 * @param[in] tick 可传 ui_tick 或空指针。
 * @return 无。
 * @note 非重入，传输回调必须保证缓冲最终归还。
 */
static inline void studio_port_step(uint32_t elapsed_ms, void (*tick)(uint32_t))
{
    sgl_tick_inc(elapsed_ms);
    if (tick) tick(elapsed_ms);
    sgl_task_handler();
}
#ifdef __cplusplus
}
#endif

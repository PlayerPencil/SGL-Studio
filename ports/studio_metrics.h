/**
  * @file      studio_metrics.h
  * @brief     与设备和传输方式无关的实板性能窗口
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-20
  * @version   V1.0 - 通用计数与文本记录格式
  */
#pragma once
#include <stdint.h>
typedef struct {
    uint32_t ms, scans, frames, pixels, heap, draw_us, wait_us, max_us;
} studio_metrics_t;
/**
 * @brief 记录一次完整的界面提交。
 * @details 多块刷新合并为一帧，所有耗时为微秒。应用负责填写窗口 ms、独立扫描增量 scans 和当前已用 heap 字节。
 * @param[in,out] m 已清零的当前统计窗口，建议每秒输出后重置。
 * @param[in] pixels 该帧提交的总像素数。
 * @param[in] draw_us 绘制累计耗时，不含硬件等待。
 * @param[in] wait_us 此帧等待换帧或传输完成的时间。
 * @return 无。
 * @note GUI 线程调用。使用应用提供的时钟或计数器，不在中断打印。
 */
static inline void studio_metrics_frame(studio_metrics_t *m, uint32_t pixels, uint32_t draw_us, uint32_t wait_us)
{
    ++m->frames;
    m->pixels+=pixels;
    m->draw_us+=draw_us;
    m->wait_us+=wait_us;
    if(draw_us>m->max_us) m->max_us=draw_us;
}
#define STUDIO_METRICS_FORMAT "STUDIO ms=%lu scans=%lu frames=%lu pixels=%lu heap=%lu draw_us=%lu wait_us=%lu max_us=%lu\n"
#define STUDIO_METRICS_ARGS(m) (unsigned long)(m).ms,(unsigned long)(m).scans,(unsigned long)(m).frames, \
    (unsigned long)(m).pixels,(unsigned long)(m).heap,(unsigned long)(m).draw_us,(unsigned long)(m).wait_us,(unsigned long)(m).max_us

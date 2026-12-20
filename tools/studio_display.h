/**
  * @file      studio_display.h
  * @brief     连接 SGL 单双行缓冲与 RGB565 后台帧异步复制
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-19
  * @version   V1.0 - 初版
  */
#ifndef STUDIO_DISPLAY_H
#define STUDIO_DISPLAY_H
#include "sgl.h"
#include "studio_port.h"

#if CONFIG_SGL_FBDEV_PIXEL_DEPTH != 16
#error "studio_display.h requires a 16-bit SGL framebuffer"
#endif

typedef struct {
    studio_backend copy;
    uint16_t *back;
    uint16_t pitch, height;
    uint32_t (*clock_ms)(void *);
    void (*yield_cpu)(void *);
    uint32_t blocks, launched, synchronous, waits, wait_ms, rejected;
    bool pending;
} studio_display;

#ifdef UI_TRANSFER_ASYNC565
/**
 * @brief 从工程参数初始化复制阈值。
 * @details 先将显示状态清零，再设置驱动、时钟和后台帧参数。需先包含 ui.h。
 * @param[in,out] d 尚未开始传输的显示状态。
 * @return 无。
 * @note 仅在驱动初始化时调用。
 */
static inline void studio_display_configure(studio_display *d)
{
    d->copy.threshold=UI_DMA_MIN_PIXELS;
    d->copy.timeout_ms=UI_DMA_TIMEOUT_MS;
}
#endif

/**
 * @brief 查询最后一次行传输并按序归还缓冲。
 * @details 已完成的作业只通知一次，回调须在报告完成前处理目标缓存一致性。
 * @param[in,out] d 独占一个复制通道的显示状态。
 * @return true 表示已可交换后台帧，false 表示 DMA 仍持有源和目标。
 * @note 仅在 GUI 线程且 SGL 绘制调用之外使用。中断不另行调用 flush_ready。
 */
static inline bool studio_display_poll(studio_display *d)
{
    if (!d->pending) return true;
    if (!studio_ready(&d->copy,d->clock_ms(d->copy.ctx))) return false;
    d->pending=false;
    sgl_fbdev_flush_ready();
    return true;
}

/**
 * @brief 等待一项未完成的行传输。
 * @details 不依赖 UI tick。超时后仅在驱动确认停止时执行同步补拷。
 * @param[in,out] d 已初始化的显示状态。
 * @return 无。
 * @note 可阻塞。yield_cpu 必须允许硬件进展，不能重入 SGL。取消始终失败时需由板级看门狗或故障处理接管。
 */
static inline void studio_display_drain(studio_display *d)
{
    if (!d->pending) return;
    uint32_t begin=d->clock_ms(d->copy.ctx);
    while (!studio_display_poll(d)) {
        ++d->waits;
        if (d->yield_cpu) d->yield_cpu(d->copy.ctx);
    }
    d->wait_ms+=d->clock_ms(d->copy.ctx)-begin;
}

/**
 * @brief 在 SGL 的 flush_area 回调中提交一块 RGB565 像素。
 * @details 上一块的 DMA 可以与下一块绘制重叠。单行缓冲、共享旋转缓冲须返回前排空。
 *          对存在行间隙的子矩形逐行复制，避免覆盖未更新的像素。
 * @param[in,out] d 已清零并指定后台帧、实际行距和高度的持久状态。
 * @param[in] a 后台帧中的闭区间，坐标以像素计。
 * @param[in] pixels 有效且紧密排列的源像素，长度等于矩形面积。
 * @return false 表示配置或矩形非法，已记录拒绝并归还当前块，不应显示该帧。
 * @note GUI 线程调用。后台帧不能与两块行缓冲重叠。仅本接口通知 SGL，换帧前必须排空。
 */
static inline bool studio_display_flush(studio_display *d,const sgl_area_t *a,const sgl_color_t *pixels)
{
    studio_display_drain(d);
    if (!d->back || !pixels || !a || a->x1<0 || a->y1<0 || a->x1>a->x2 ||
        a->y1>a->y2 || a->x2>=d->pitch || a->y2>=d->height ||
        (uint64_t)d->height*d->pitch>SIZE_MAX/sizeof(uint16_t)) {
        ++d->rejected;
        sgl_fbdev_flush_ready();
        return false;
    }
    ++d->blocks;
    uint32_t w=(uint32_t)(a->x2-a->x1+1), h=(uint32_t)(a->y2-a->y1+1);
    uint16_t *dst=d->back+(uint32_t)a->y1*d->pitch+a->x1;
    if ((w!=d->pitch && h>1) || !d->clock_ms) {
        for(uint32_t y=0;y<h;++y)
            memcpy(dst+y*d->pitch,pixels+y*w,w*sizeof(uint16_t));
    } else {
        studio_job job={ST_COPY,dst,(const uint16_t *)pixels,w*h,0,0};
        if (!studio_submit(&d->copy,job,d->clock_ms(d->copy.ctx))) {
            ++d->rejected;
            return false;
        }
        if (d->copy.busy) {
            ++d->launched;
            d->pending=true;
            sgl_fbdev_t *fb=&sgl_system.fbdev;
            if (!fb->fbinfo.buffer[1] || pixels!=fb->fbinfo.buffer[fb->fb_emit])
                studio_display_drain(d);
            return true;
        }
    }
    ++d->synchronous;
    sgl_fbdev_flush_ready();
    return true;
}
#endif

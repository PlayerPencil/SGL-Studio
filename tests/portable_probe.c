/**
  * @file      portable_probe.c
  * @brief     在无硬件依赖的宿主进程验证可移植包
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-20
  * @version   V1.0 - 检查缓冲契约和初始化
  */
#include "sgl_port.h"
#include "studio_metrics.h"
#include <stdio.h>
#ifdef WITH_UI
#include "ui.h"
#endif
static unsigned blocks;
/**
 * @brief 检查提交区域并同步归还。
 * @details 模拟立即完成的显示设备。
 * @param[in] area 本次提交的闭区间。
 * @param[in] pixels 有效的显示像素。
 * @return 无。
 * @note 仅统计本轮 GUI 任务的提交。
 */
static void submit(sgl_area_t *area,sgl_color_t *pixels)
{
    if(area && pixels && area->x1>=0 && area->x2<STUDIO_WIDTH) ++blocks;
    sgl_fbdev_flush_ready();
}
/**
 * @brief 初始化并驱动一个独立的 SGL 实例。
 * @details 先拒绝空描述符，再检查有效描述符和首帧。
 * @return 零为成功，非零表示相应步骤失败。
 */
int main(void)
{
    static sgl_color_t rows[UI_BUFFER_COUNT][STUDIO_WIDTH * UI_BUFFER_LINES];
    static sgl_fbinfo_t fb={.buffer={rows[0]},.buffer_size=STUDIO_WIDTH*UI_BUFFER_LINES,
        .xres=STUDIO_WIDTH,.yres=STUDIO_HEIGHT,.flush_area=submit};
#if UI_BUFFER_COUNT == 2
    fb.buffer[1]=rows[1];
#endif
    if(!studio_port_init(NULL) || studio_port_init(&fb)) return 1;
#ifdef WITH_UI
    ui_init();
    if(!ui_is_ready())return 2;
#else
    sgl_obj_t *screen=sgl_obj_create(NULL);
    if(!screen)return 3;
    sgl_screen_load(screen);
#endif
    studio_port_step(30,NULL);
    studio_metrics_t sample={.ms=1000,.scans=35,.heap=4096};
    studio_metrics_frame(&sample,STUDIO_WIDTH*STUDIO_HEIGHT,1200,400);
    printf(STUDIO_METRICS_FORMAT,STUDIO_METRICS_ARGS(sample));
    printf("blocks=%u\n",blocks);
    return blocks==0;
}

/**
  * @file      measure-arm.c
  * @brief     使用虚拟 LCD 测量 Cortex-M3 工程的 SGL 堆用量
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-18
  * @version   V1.1 - 使用导出的分块高度
  */
#include "ui.h"
#include "sgl.h"
#include "sgl_mm.h"

static sgl_color_t line_buffer[UI_WIDTH * UI_BUFFER_LINES];
static uint32_t flushes;

/**
  * @brief  应答虚拟 LCD 传输
  * @details 模拟同步传输完成，只累计刷新次数，不保存像素。
  * @param [in] area 当前有效脏区
  * @param [in] pixels 对应的像素数据
  * @return 无
  * @note 仅限 SGL 任务调用，修改全局刷新计数。
  */
static void flush(sgl_area_t *area, sgl_color_t *pixels)
{
    (void)area;
    (void)pixels;
    ++flushes;
    sgl_fbdev_flush_ready();
}

/**
  * @brief  注册虚拟屏幕
  * @details 在 ui_init 之前由仿真器调用一次，配置工程指定的行缓冲区。
  * @return 成功返回零，失败返回一
  * @note 初始化 SGL 全局状态，不可重入。
  */
int probe_start(void)
{
    static sgl_fbinfo_t lcd = {
        .xres = UI_WIDTH, .yres = UI_HEIGHT, .flush_area = flush,
        .buffer = {line_buffer, NULL}, .buffer_size = UI_WIDTH * UI_BUFFER_LINES
    };
    return sgl_fbdev_register(&lcd) || sgl_init();
}

/**
  * @brief  读取 SGL 运行统计
  * @details 在仿真器的每个采样点返回堆或屏幕刷新计数。
  * @param [in] field 零表示已用字节，一表示总字节，二表示传输次数
  * @return 对应的无符号统计值
  * @note 仅读取当前任务的全局计数及 SGL 堆信息。
  */
uint32_t probe_stat(uint32_t field)
{
    if (field == 2) return flushes;
    if (field == 1) return sgl_mm_get_monitor().total_size;
    return sgl_mm_get_monitor().used_size;
}

/**
  * @brief  推进虚拟时间
  * @details 先更新 SGL 时间和界面任务，再触发事件处理和刷新。
  * @param [in] ms 单步时间，单位毫秒，范围 1 至 10
  * @return 无
  * @note 仅供仿真器调用，修改全局时钟与 UI，不可重入。
  */
void probe_step(uint32_t ms)
{
    sgl_tick_inc(ms);
#ifdef UI_HAS_TICK
    ui_tick(ms);
#endif
    sgl_task_handler();
}

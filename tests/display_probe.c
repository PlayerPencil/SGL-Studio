/**
  * @file      display_probe.c
  * @brief     检查嵌入式工程可编译的显示接口及对象尺寸
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-19
  * @version   V1.0 - 初版
  */
#include "ui.h"
#include "studio_display.h"
static studio_display display;

/**
 * @brief 将上层提供的后台帧和驱动绑定到测试对象。
 * @details 硬件回调由调用者设置，在第一帧之前调用。
 * @param[in] state 已清零并设置驱动的显示对象。
 * @return 无。
 * @note 仅在未启动传输时调用。
 */
void test_bind(const studio_display *state)
{
    display=*state;
    studio_display_configure(&display);
}

/**
 * @brief 提交一段已渲染的行数据。
 * @details 直接转发 SGL 刷新回调，供尺寸测量。
 * @param[in] area 有效区域。
 * @param[in] pixels 行缓冲指针。
 * @return 提交是否有效。
 * @note 仅由 GUI 线程调用。
 */
bool test_display(sgl_area_t *area,sgl_color_t *pixels)
{
    return studio_display_flush(&display,area,pixels);
}

/**
 * @brief 排空传输。
 * @details 在交换前后台帧前调用。
 * @return 无。
 * @note 在硬件未交还传输所有权前等待。
 */
void test_finish(void){ studio_display_drain(&display); }


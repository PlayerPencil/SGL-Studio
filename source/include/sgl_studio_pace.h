/**
  * @file      sgl_studio_pace.h
  * @brief     以整数毫秒时基驱动分数周期动画
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-20
  * @version   V1.0 - 余数累加与限次追赶
  */
#ifndef SGL_STUDIO_PACE_H
#define SGL_STUDIO_PACE_H
#include <stdint.h>

/**
 * @brief 计算本次应推进的动画步数。
 * @details 将不足一帧的时间带入下轮，30 Hz 无需取整为 33 ms。
 *          单次最多返回一步，短时积压最多保留一步，长阻塞后不连续补画。
 * @param[in,out] credit 每条动画独占的余数，初值为零，切换频率时清零。
 * @param[in] ms 距上轮调用的毫秒数，支持无符号时标回绕后的差值。
 * @param[in] hz 每秒 1 至 1000 步。零时暂停。
 * @return 需要推进时返回 1，否则返回 0。
 * @note GUI 线程调用。不同动画可独立使用，不分配内存。
 */
static inline unsigned sgl_studio_pace_ms(uint32_t *credit, uint32_t ms, unsigned hz)
{
    if (!hz || hz > 1000) return 0;
    uint32_t value = *credit + (ms > 2000 ? 2000 : ms) * hz;
    if (value < 1000) {
        *credit = value;
        return 0;
    }
    *credit = value >= 3000 ? value % 1000 : value - 1000;
    return 1;
}
#endif

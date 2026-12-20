/**
  * @file      binding_order.c
  * @brief     在真实 SGL 触摸事件中验证生成代码的回调顺序和属性提交次数
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-19
  * @version   V1.0 - 增加十变量事务与逐次更新的对照探针
  */
#include <stdio.h>
#include <string.h>
#include <stdint.h>
#include "ui.h"
#include "sgl.h"
static int audit;
static sgl_color_t lines[UI_WIDTH*UI_PREVIEW_LINES];
static sgl_color_t image[UI_HEIGHT][UI_WIDTH];

/**
 * @brief 记录生成的属性调用。
 * @details 只在按下阶段计数，释放是独立事件。
 * @param[in] property 控件和属性组成的名称。
 * @return 无。
 * @note 测试线程独占输出。
 */
static void hit(const char *property)
{
    if(audit)printf("WRITE %s\n",property);
}
#include "observed.inc"

/**
 * @brief 输出业务回调读取的模型快照。
 * @details 保留事件发生时的模型顺序，不读屏幕。
 * @param[in] tag 回调阶段。
 * @return 无。
 * @note 限 GUI 线程。
 */
static void snapshot(const char *tag)
{
    printf("MODEL %s %d %d %d %d %d %d %d %d %d %s %s\n",tag,ui_get_live(),
           (int)ui_get_count(),(int)ui_get_base(),(int)ui_get_limit(),(int)ui_get_power(),(int)ui_get_delta(),
           (int)ui_get_samples(0),(int)ui_get_samples(1),ui_get_target(),ui_get_text(),ui_get_copy());
}

/**
 * @brief 记录首次回写。
 * @details 读取开关的即时模型值。
 * @return 无。
 * @note 由生成的事件处理器调用。
 */
void onRead(void){snapshot("read");}

/**
 * @brief 记录中间计算结果。
 * @details 在第二次写入功率前采集。
 * @return 无。
 * @note 由生成的事件处理器调用。
 */
void onStage(void){snapshot("stage");}

/**
 * @brief 记录最终计算结果。
 * @details 检查所有变量，包含数组和字符串。
 * @return 无。
 * @note 由生成的事件处理器调用。
 */
void onFinal(void){snapshot("final");}

/**
 * @brief 执行原始绘制器。
 * @details 兼容预览版引擎的插桩入口，保留正式 C 的业务回调。
 * @param[in,out] surf 分块缓冲。
 * @param[in,out] obj 当前控件。
 * @param[in,out] evt SGL 事件。
 * @return 无。
 * @note 仅测试程序。
 */
void studio_draw(sgl_surf_t *surf,sgl_obj_t *obj,sgl_event_t *evt)
{
    obj->construct_fn(surf,obj,evt);
}

/**
 * @brief 保存当前绘制区域。
 * @details 将每个 RGB565 分块复制到对照帧。
 * @param[in] area 有效矩形。
 * @param[in] src 当前分块。
 * @return 无。
 * @note GUI 线程同步回调。
 */
static void flush(sgl_area_t *area,sgl_color_t *src)
{
    int width=area->x2-area->x1+1;
    for(int y=area->y1;y<=area->y2;y++,src+=width)
        memcpy(&image[y][area->x1],src,width*sizeof(*src));
    sgl_fbdev_flush_ready();
}

/**
 * @brief 推进原生引擎。
 * @details 每步十毫秒，保留按下、释放及后续动画。
 * @param[in] steps 正整数步数。
 * @return 无。
 * @note 不等待墙钟。
 */
static void advance(int steps)
{
    while(steps--){sgl_tick_inc(10);sgl_task_handler();}
}

/**
 * @brief 读取最终属性和帧。
 * @details 记录主题通道、坐标、文本、可见性以及原生 RGB565 输出。
 * @param[in] tag 当前触摸状态。
 * @return 无。
 * @note 限主线程。
 */
static void report(const char *tag)
{
    uint64_t hash=1469598103934665603ULL;
    for(int y=0;y<UI_HEIGHT;y++)for(int x=0;x<UI_WIDTH;x++)
        hash=(hash^image[y][x].full)*1099511628211ULL;
    sgl_button_t *button=(sgl_button_t *)obj_2_state;
    sgl_switch_t *sw=(sgl_switch_t *)obj_1_source;
    printf("UI %s %d %u %u %d %u %u %s %u %s %s %s %u %d %d %d %u %016llx\n",tag,
           sgl_switch_get_status(obj_1_source),sw->color.full,sw->knob_color.full,
           sgl_obj_is_clickable(obj_2_state),button->color.full,button->text_color.full,
           sgl_label_get_text(obj_3_number),((sgl_label_t *)obj_3_number)->color.full,
           sgl_label_get_text(obj_4_watts),sgl_label_get_text(obj_5_primary),sgl_label_get_text(obj_6_secondary),
           sgl_slider_get_value(obj_7_meter),(int)sgl_obj_get_pos_x(obj_8_mark),
           (int)sgl_obj_get_pos_y(obj_8_mark),sgl_obj_is_hidden(obj_8_mark),
           ((sgl_rect_t *)obj_8_mark)->color.full,(unsigned long long)hash);
}

/**
 * @brief 驱动三次开关输入。
 * @details 覆盖启用、禁用和告警三种分支，按下和释放分别读取快照。
 * @return 零表示成功，非零表示初始化或输入异常。
 * @note 独占原生预览引擎和显示缓冲区。
 */
int main(void)
{
    sgl_fbinfo_t lcd={.xres=UI_WIDTH,.yres=UI_HEIGHT,.flush_area=flush,
        .buffer={lines,NULL},.buffer_size=UI_WIDTH*UI_PREVIEW_LINES};
    if(sgl_fbdev_register(&lcd)||sgl_init())return 1;
    ui_init();
    if(!ui_is_ready())return 2;
    advance(10);
    for(int i=1;i<=3;i++){
        printf("PRESS %d\n",i);
        audit=1;
        sgl_event_pos_input(48,24,true);
        advance(4);
        audit=0;
        if(ui_get_count()!=i)return 3;
        report("down");
        sgl_event_pos_input(48,24,false);
        advance(25);
        report("up");
    }
    return 0;
}

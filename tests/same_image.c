/**
  * @file      same_image.c
  * @brief     回归静态页面同值写入与原地址图像更新
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-19
  * @version   V1.0 - 同地址刷新与按行缓存验证
  */
#include <assert.h>
#include <stdio.h>
#include <string.h>
#include "ui.h"
#include "assets.h"

static unsigned submissions,submitted_pixels;
static sgl_color_t line[UI_WIDTH],screen[UI_HEIGHT][UI_WIDTH];
static FILE *storage;

/** @brief 转发原生绘制
 * @details 使用预览引擎的绘制钩子，关闭单对象计时。
 * @param surf 当前显示切片
 * @param obj 当前控件
 * @param event 绘制事件
 * @return 无 */
void studio_draw(sgl_surf_t *surf,sgl_obj_t *obj,sgl_event_t *event)
{
    obj->construct_fn(surf,obj,event);
}

/** @brief 记录真实提交区域
 * @details 将 RGB565 切片合入测试画面，模拟传输完成。
 * @param area 可见脏区
 * @param src 源像素
 * @return 无
 * @note 写入全局帧计数和像素缓冲 */
static void flush(sgl_area_t *area,sgl_color_t *src)
{
    submissions++;
    for(int y=area->y1;y<=area->y2;y++)for(int x=area->x1;x<=area->x2;x++){
        assert(x>=0 && x<UI_WIDTH && y>=0 && y<UI_HEIGHT);
        screen[y][x]=*src++;
        submitted_pixels++;
    }
    sgl_fbdev_flush_ready();
}

/** @brief 加载外存资源
 * @details 用二进制读取回调填充生成的可写静态存储。
 * @param offset 资源偏移
 * @param dst 目标地址
 * @param len 字节长度
 * @return 是否完整读取
 * @note 读取当前测试文件 */
static bool load(uint32_t offset,uint8_t *dst,uint32_t len)
{
    return !fseek(storage,offset,SEEK_SET) && fread(dst,1,len,storage)==len;
}

/** @brief 运行虚拟时钟
 * @details 每次更新后均提供刷新机会，防止漏检重复提交。
 * @return 无
 * @note 驱动 SGL 全局任务 */
static void tick(void)
{
    sgl_tick_inc(10);
    sgl_task_handler();
}

/** @brief 验证零刷新与主动刷新
 * @details 1 行的外部 RLE 图片从红色更新为绿色，像素流与描述符地址必须不变。
 * @return 0 代表所有断言通过
 * @note 仅写测试资源的可变外存副本，禁止对内置常量这样操作 */
int main(void)
{
    sgl_fbinfo_t lcd={.xres=UI_WIDTH,.yres=UI_HEIGHT,.flush_area=flush,.buffer={line,NULL},.buffer_size=UI_WIDTH};
    storage=fopen("assets.bin","rb");
    assert(storage && ui_assets_load(load));
    fclose(storage);
    assert(!sgl_fbdev_register(&lcd)&&!sgl_init());
    ui_init();
    assert(ui_is_ready());
    for(int i=0;i<20;i++)tick();
    assert(submissions && screen[0][0].ch.red==31);
    sgl_obj_t *image=sgl_obj_get_child(sgl_system.fbdev.active);
    assert(image && ((sgl_img_t*)image)->pixmap==&signalFrame);
    uint8_t *data=(uint8_t *)signalFrame.bitmap.array;
    assert(data[8]==16 && data[9]==0 && data[10]==248);
    submissions=submitted_pixels=0;
    for(int i=0;i<1000;i++){
        ui_set_sample(7);
        sgl_img_set_pixmap(image,&signalFrame);
        tick();
    }
    assert(submissions>0);
    printf("Native setter: %u blocks, %u pixels\n",submissions,submitted_pixels);
    submissions=submitted_pixels=0;
    for(int i=0;i<1000;i++){
        ui_set_sample(7);
        sgls_image_bind(image,&signalFrame);
        tick();
    }
    assert(submissions==0 && submitted_pixels==0);
    data[9]=224;
    data[10]=7;
    tick();
    assert(!submissions && screen[0][0].ch.red==31);
    sgls_image_refresh(image);
    for(int i=0;i<10;i++)tick();
    assert(data==signalFrame.bitmap.array && ((sgl_img_t *)image)->pixmap==&signalFrame);
    assert(submissions>0);
    for(int x=0;x<16;x++)
        assert(!screen[0][x].ch.red && screen[0][x].ch.green==63 && !screen[0][x].ch.blue);
    printf("PASS 1000 identical writes + rebinds: 0 submissions, explicit refresh: %u blocks, %u pixels\n",
           submissions,submitted_pixels);
    return 0;
}

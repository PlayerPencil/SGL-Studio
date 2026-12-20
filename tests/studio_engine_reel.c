/**
  * @file      studio_engine_reel.c
  * @brief     验证导出包中的调度、背景复用和脏区饱和策略
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-20
  * @version   V1.0 - 验证独立增强内核
  */
#include "sgl.h"
#include "sgl_studio_reel.h"
#include "sgl_studio_pace.h"
#include <assert.h>
#include <stdio.h>

/**
 * @brief 在单独进程中验证纯内核路径。
 * @details 构造相邻重复行、不同跨度的背景和超过队列容量的离散刷新点。
 * @return 所有断言通过返回零。
 * @note 清空并直接访问全局脏区队列，不与 GUI 并行运行。
 */
int main(void)
{
    uint32_t credit = 0;
    unsigned ticks = 0;
    for (unsigned i=0; i<60000; ++i) ticks += sgl_studio_pace_ms(&credit,1,30);
    assert(ticks==1800 && credit==0);
    assert(sgl_studio_pace_ms(&credit,UINT32_MAX,30)==1 && credit<1000);
    assert(!sgl_studio_pace_ms(&credit,1,0));
    const uint8_t pixels[]={0,0,255,255,0,0,255,255};
    sgl_pixmap_t glyph={.format=SGL_PIXMAP_FMT_ARGB4444,.width=2,.height=2};
    glyph.bitmap.array=pixels;
    const sgl_pixmap_t *images[]={&glyph};
    uint16_t lines[2];
    uint8_t runs[8];
    assert(!sgl_studio_reel_build(images,1,2,2,4095,lines,runs,3));
    assert(sgl_studio_reel_build(images,1,2,2,4095,lines,runs,8)==4);
    assert(lines[0]==lines[1]);
    sgl_color_t row[4],white=sgl_rgb(255,255,255);
    const uint16_t bg[]={1,2,7,3,4,7};
    sgl_studio_reel_pack(row,bg,3,2,2);
    assert(row[2].full==3 && row[3].full==4);
    assert(sgl_studio_reel_row(row,runs,lines[0],UINT16_MAX,2,white));
    assert(row[0].full==1 && row[1].full==white.full);
    assert(!sgl_studio_reel_row(row,runs,lines[1],lines[0],2,white));
    sgl_fbdev_t *fb=&sgl_system.fbdev;
    fb->dirty_num=0;
    sgl_area_t dot={.x1=0,.x2=0,.y1=0,.y2=0};
    for (unsigned i=0; i<SGL_DIRTY_AREA_NUM_MAX; ++i) {
        dot.x1=dot.x2=i*4;
        sgl_dirty_area_push(&dot);
    }
    assert(fb->dirty_num==SGL_DIRTY_AREA_NUM_MAX);
    dot.x1=dot.x2=2;
    sgl_dirty_area_push(&dot);
    assert(fb->dirty[0].x2==2);
    fb->dirty_num=0;
    sgl_dirty_area_push(&dot);
    dot.x1=dot.x2=3;
    sgl_dirty_area_push(&dot);
    assert(fb->dirty_num==1 && fb->dirty[0].x1==2 && fb->dirty[0].x2==3);
    puts("PASS pace, reel, cache and dirty regions");
    return 0;
}

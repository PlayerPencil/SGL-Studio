/**
  * @file      studio_engine_vectors.c
  * @brief     校验 RGB565 混色、边界、后端拒绝和短行回退
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-20
  * @version   V1.0 - 比较所有透明度及单双像素偏移
  */
#include <stdio.h>
#include <string.h>
#include <stdint.h>

static int requests;
#define SGL_STUDIO_BLEND565(d,n,c,a) (++requests,0)
#define SGL_STUDIO_COPY565(d,n,s) (++requests,0)
#define SGL_STUDIO_FILL565(d,n,c) (++requests,0)
#include "draw/sgl_draw_rect.c"

/**
  * @brief 为仿真引擎提供正常绘制分发。
  * @details 测试只调用行操作，不启用性能分析。
  * @param surf 目标绘制表面。
  * @param obj 正在绘制的对象。
  * @param event 引擎绘制事件。
  * @return 无。
  */
void studio_draw(sgl_surf_t *surf, sgl_obj_t *obj, sgl_event_t *event)
{
    obj->construct_fn(surf,obj,event);
}

/**
  * @brief 在主机比较标量和向量输出。
  * @details 覆盖所有透明度以及小于和大于硬件阈值的长度，用完整数组比较左右边界。
  * @return 零为通过，一为像素或边界错误，二为回退次数错误。
  * @note 测试后端只计数并拒绝，不接管绘图缓冲。
  */
int main(void)
{
    sgl_color_t src[272], dst[272], ref[272];
    unsigned count = 0, expected = 0;
    for (int a=0; a<256; ++a) {
        for (int x=0; x<272; ++x) src[x].full = (uint16_t)(x*6419u+a*7177u);
        for (int n=1; n<=263; n+=3) {
            int offset = (n & 3) + 1;
            sgl_color_t fg = src[n+3];
            memcpy(dst,src,sizeof(src));
            memcpy(ref,src,sizeof(src));
            for (int j=offset; j<offset+n; ++j) ref[j]=sgl_color_mixer(fg,ref[j],(uint8_t)a);
            sgl_rect_span_blend(dst+offset,n,fg,(uint8_t)a);
            if (memcmp(ref,dst,sizeof(dst))) return 1;
            for (int j=offset; j<offset+n; ++j) ref[j]=fg;
            sgl_rect_span_set(dst+offset,n,fg);
            if (memcmp(ref,dst,sizeof(dst))) return 1;
            sgl_rect_span_copy(dst+offset,src+offset,n);
            if (memcmp(src,dst,sizeof(dst))) return 1;
            if (n>=SGL_STUDIO_ACCEL_MIN) expected+=3;
            count+=n;
        }
    }
    printf("SSE2=%d pixels_per_op=%u rejected=%d expected=%u\n", STUDIO_SSE2,count,requests,expected);
    return (unsigned)requests==expected ? 0:2;
}

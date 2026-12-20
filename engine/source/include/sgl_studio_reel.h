/**
  * @file      sgl_studio_reel.h
  * @brief     RGB565 滚轮的行缓存、差异合成和静态背景打包
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-20
  * @version   V1.0 - 复用相邻等值行，按后台帧跳过未变化行
  */
#ifndef SGL_STUDIO_REEL_H
#define SGL_STUDIO_REEL_H
#include <sgl_core.h>
#include <string.h>

/**
 * @brief 为单色 ARGB4444 垂直图集建立共享行程索引。
 * @details 行程记录结束列和八位透明度，连续相同行引用同一记录。只在加载时执行。
 * @param images 按滚动顺序排列的只读同尺寸图像，像素按小端存储。
 * @param count 图像个数，至少一张。
 * @param w 图像宽度，1 到 255。
 * @param h 每张图像高度，1 到 65535。
 * @param rgb 可见像素的十二位 RGB444 原色。
 * @param lines 输出行偏移数组，至少 count*h 项。
 * @param runs 输出行程缓冲。
 * @param capacity 行程容量，字节数，上限 65535。
 * @return 成功返回使用的行程字节数，失败返回 0，此时应丢弃部分输出并回退。
 * @note 调用者提供所有存储，创建后可在多个滚轮间共享只读缓存。
 */
static inline unsigned sgl_studio_reel_build(const sgl_pixmap_t *const *images,
    unsigned count,unsigned w,unsigned h,unsigned rgb,uint16_t *lines,uint8_t *runs,unsigned capacity)
{
    if(!images || !lines || !runs || !w || w>255 || !h || h>65535 || !count ||
       count>65535/h || capacity>65535 || rgb>4095)return 0;
    const uint8_t *prev=NULL;
    unsigned used=0,row=0;
    for(unsigned i=0;i<count;i++){
        const sgl_pixmap_t *img=images[i];
        if(!img || img->width!=w || img->height!=h ||
           img->format!=SGL_PIXMAP_FMT_ARGB4444 || !img->bitmap.array)return 0;
        const uint8_t *p=img->bitmap.array;
        for(unsigned y=0;y<h;y++,p+=2*w,row++){
            if(prev && !memcmp(p,prev,2*w)){
                lines[row]=lines[row-1];
                continue;
            }
            prev=p;
            lines[row]=(uint16_t)used;
            for(unsigned x=0;x<w;){
                unsigned lo=p[x*2],hi=p[x*2+1];
                if(used+2>capacity || ((hi>>4) && (lo+((hi&15)<<8))!=rgb))return 0;
                do{x++;}while(x<w && p[2*x]==lo && p[2*x+1]==hi);
                runs[used++]=(uint8_t)x;
                runs[used++]=(uint8_t)((hi>>4)*17);
            }
        }
    }
    return used;
}

/**
 * @brief 将不可变背景矩形打包成连续的 RGB565 行。
 * @details 在启动或背景版本改变时调用，供同步复制或板级 DMA 预取。
 * @param dst 独占目标缓冲，至少 w*h*2 字节。
 * @param src 已定位到矩形左上角的只读 RGB565 源图。
 * @param stride 源图行跨度，像素数，不小于 w。
 * @param w 矩形宽度，像素数。
 * @param h 矩形高度，行数。
 * @return 无。
 * @note 源与目标不得重叠，调用前由上层校验图像和目标容量。
 */
static inline void sgl_studio_reel_pack(void *dst,const void *src,unsigned stride,unsigned w,unsigned h)
{
    for(unsigned y=0;y<h;y++)
        memcpy((uint8_t *)dst+2*w*y,(const uint8_t *)src+2*stride*y,2*w);
}

/**
 * @brief 在已恢复背景的行缓冲上合成一行单色滚轮。
 * @details 仅接受构建成功的索引。后台原行引用相同记录时跳过整行写入。
 * @param buf 一行原始静态背景，至少 w 个像素。
 * @param runs 构建后的只读行程缓冲。
 * @param offset 当前图集行偏移，取自 lines。
 * @param old 后台帧同一位置旧行偏移，背景失效时传 UINT16_MAX。
 * @param w 与构建参数一致的行宽。
 * @param color 经 SGL 转换的前景色。
 * @return true 表示需要把该行提交到后台帧，false 表示保留该帧原行。
 * @note 切页、修改背景、改色、叠加其他元素后必须使旧行失效。
 */
static inline bool sgl_studio_reel_row(sgl_color_t *buf,const uint8_t *runs,
    uint16_t offset,uint16_t old,unsigned w,sgl_color_t color)
{
    if(offset==old)return false;
    const uint8_t *p=runs+offset;
    for(unsigned x=0;x<w;p+=2){
        unsigned end=p[0],alpha=p[1];
        if(!alpha)x=end;
        else if(alpha==255)while(x<end)buf[x++]=color;
        else for(;x<end;x++)buf[x]=sgl_color_mixer(color,buf[x],alpha);
    }
    return true;
}
#endif

/**
  * @file      profile_images.c
  * @brief     在 Win64 SGL 引擎中验证生成的图片资源及随机行解码开销
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-19
  * @version   V1.0 - 增加图片编码回归
  */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <assert.h>
#include <stdio.h>
#include <string.h>
static unsigned decodes;
#define SGLS_IMAGE_DECODE(p,y) (++decodes)
#include "assets.c"

static sgl_color_t pixels[1024],buffer[10240];
static sgl_obj_t *obj;

/** @brief 转发预览引擎的回调
 * @details 单独验证解码时不启用逐对象计时。
 * @param surf 绘制面
 * @param widget 目标对象
 * @param evt 绘制事件
 * @return 无 */
void studio_draw(sgl_surf_t *surf,sgl_obj_t *widget,sgl_event_t *evt)
{
    widget->construct_fn(surf,widget,evt);
}

/** @brief 接收测试帧
 * @details 基准直接调用绘制函数，不向物理设备传输。
 * @param area 刷新区域
 * @param src 源缓冲
 * @return 无 */
static void sink(sgl_area_t *area,sgl_color_t *src)
{
    (void)area;(void)src;
}

/** @brief 计算参考像素
 * @details 对应 Python 生成的 RGB565 合成图与红色差分条带。
 * @param x 横坐标
 * @param y 行号
 * @param f 序列索引，0 为基准图
 * @return RGB565 数值 */
static unsigned reference(unsigned x,unsigned y,unsigned f)
{
    if(f&&y>=100*f&&y<100*f+10)return 0xf800;
    return (((x/17+y)%32)<<11)|(((x/73+y)%64)<<5)|((x/7)%32);
}

/** @brief 绘制一行或横跨多个游程的局部区域
 * @details 复用真实 SGL 对象与构造回调。
 * @param x 首列
 * @param y 行号
 * @param n 列数
 * @return 无
 * @note 写入全局测试缓冲 */
static void paint(int x,int y,int n)
{
    sgl_area_t area={.x1=x,.y1=y,.x2=x+n-1,.y2=y};
    sgl_surf_t surf={.x1=x,.y1=y,.x2=x+n-1,.y2=y,.w=n,.h=1,.buffer=pixels,.size=n,.dirty=&area};
    sgl_event_t event={.type=SGL_EVENT_DRAW_MAIN};
    obj->construct_fn(&surf,obj,&event);
}

/** @brief 计时样本升序比较
 * @details 用于计算第 95 百分位数。
 * @param a 第一个时间
 * @param b 第二个时间
 * @return 排序关系 */
static int compare(const void *a,const void *b)
{
    long long x=*(const long long*)a,y=*(const long long*)b;
    return (x>y)-(x<y);
}

/** @brief 记录直接读取第 450 行的 P95
 * @details 预热后计时 201 次，冷缓存仅指软件缓存失效。
 * @param p 图像
 * @param name 结果名称
 * @param cold 非零则每次失效
 * @return 无
 * @note 修改全局对象与计数器 */
static void bench(const sgl_pixmap_t *p,const char *name,int cold)
{
    LARGE_INTEGER freq,a,b;
    long long t[201];
    QueryPerformanceFrequency(&freq);
    sgls_image_bind(obj,p);
    paint(0,450,p->width);
    decodes=0;
    for(int i=0;i<201;i++){
        if(cold)sgls_image_invalidate();
        QueryPerformanceCounter(&a);
        paint(0,450,p->width);
        QueryPerformanceCounter(&b);
        t[i]=b.QuadPart-a.QuadPart;
        for(int x=0;x<p->width;x++){
            sgl_color_t ref=sgl_rgb565_to_color(reference(x,450,0));
            assert(!memcmp(&pixels[x],&ref,sizeof(ref)));
        }
    }
    qsort(t,201,sizeof(*t),compare);
    printf("%s width=%u cold=%d p95=%.3fus decodes=%u\n",name,p->width,cold,1e6*t[190]/freq.QuadPart,decodes);
    if(sgls_lookup(p))assert(decodes==((cold||SGLS_IMAGE_CACHE_PIXELS<p->width)?201u:0u));
}

/** @brief 在同一 SGL 对象上验证编解码路径
 * @details 逐像素比对全部行、局部裁剪、跳帧、倒序、换色、损坏输入与原生回退。
 * @return 0 表示断言全部通过
 * @note 独占 SGL 全局状态，使用 Windows 高分辨率计时器 */
int main(void)
{
    sgl_fbinfo_t lcd={.xres=1024,.yres=480,.flush_area=sink,.buffer={buffer,NULL},.buffer_size=10240};
    assert(!sgl_fbdev_register(&lcd)&&!sgl_init());
    obj=sgl_img_create(sgl_obj_create(NULL));
    assert(obj);
    sgl_obj_set_size(obj,1024,480);
    obj->area=(sgl_area_t){.x1=0,.y1=0,.x2=1023,.y2=479};
    obj->coords.x1=obj->coords.y1=0;
    const sgl_pixmap_t *seq[]={&seq0,&seq1,&seq2,&seq3,&seq0,&seq3,&seq2,&seq1,&seq0,
                               &rowRle480,&rowQoi480,&rowRle800,&rowQoi800,&rowRle1024,&rowQoi1024};
    unsigned frame[]={0,1,2,3,0,3,2,1,0,0,0,0,0,0,0};
    for(unsigned i=0;i<sizeof(seq)/sizeof(*seq);i++){
        sgls_image_bind(obj,seq[i]);
        for(unsigned y=0;y<480;y++){
            paint(0,y,seq[i]->width);
            for(unsigned x=0;x<seq[i]->width;x++){
                sgl_color_t ref=sgl_rgb565_to_color(reference(x,y,frame[i]));
                assert(!memcmp(pixels+x,&ref,sizeof(ref)));
            }
            paint(13,y,320);
            for(unsigned x=0;x<320;x++){
                sgl_color_t ref=sgl_rgb565_to_color(reference(x+13,y,frame[i]));
                assert(!memcmp(pixels+x,&ref,sizeof(ref)));
            }
        }
    }
    for(int k=0;k<2;k++){
        sgls_image_bind(obj,k?&mask1:&mask0);
        sgl_color_t c=k?sgl_rgb(0,255,0):sgl_rgb(255,0,0);
        for(unsigned y=0;y<100;y++){
            memset(pixels,0,sizeof(pixels));
            paint(0,y,100);
            for(unsigned x=0;x<100;x++){
                unsigned a=(((y*100+x)%256+8)/17)*17;
                sgl_color_t ref=a==255?c:sgl_color_mixer(c,SGL_COLOR_BLACK,a);
                assert(!memcmp(&ref,pixels+x,sizeof(ref)));
            }
        }
    }
    uint8_t data[]={8,0,0,0,11,0,0,0,0,0,0};
    sgl_pixmap_t pm={.width=1,.height=1,.bitmap.array=data};
    sgls_row_image bad={&pm,NULL,11,0,SGLS_ROW_RLE};
    assert(!sgls_unpack(&bad,0,0,1,pixels,255));
    data[8]=2;
    assert(!sgls_unpack(&bad,0,0,1,pixels,255));
    data[8]=1;
    assert(sgls_unpack(&bad,0,0,1,pixels,255));
    data[4]=255;
    assert(!sgls_unpack(&bad,0,0,1,pixels,255));
    data[4]=9;data[8]=254;bad.codec=SGLS_ROW_QOI;
    assert(!sgls_unpack(&bad,0,0,1,pixels,255));
    bad.size=7;
    assert(!sgls_unpack(&bad,0,0,1,pixels,255));
    printf("PASS cache=%u bytes\n",SGLS_IMAGE_CACHE_PIXELS*(unsigned)sizeof(sgl_color_t));
    for(int mode=0;mode<2;mode++){
        const sgl_pixmap_t *independent[]={&independent0,&independent1,&independent2,&independent3};
        LARGE_INTEGER start,finish,freq;
        QueryPerformanceFrequency(&freq);
        decodes=0;
        QueryPerformanceCounter(&start);
        for(int loop=0;loop<20;loop++)for(int i=0;i<9;i++){
            sgls_image_bind(obj,mode?seq[i]:independent[frame[i]]);
            for(int y=0;y<480;y++)paint(0,y,800);
        }
        QueryPerformanceCounter(&finish);
        printf("sequence mode=%s decodes=%u average=%.3fus/frame\n",mode?"delta":"independent",
               decodes,1e6*(finish.QuadPart-start.QuadPart)/freq.QuadPart/180);
        assert(decodes==86400);
    }
    bench(&legacy800,"nativeRle",1);
    bench(&raw800,"nativeRaw",1);
    for(int cold=1;cold>=0;cold--){
        for(int i=9;i<15;i++)bench(seq[i],i%2?"rowRle":"rowQoi",cold);
        bench(&seq3,"delta",cold);
    }
    return 0;
}

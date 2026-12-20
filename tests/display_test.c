/**
  * @file      display_test.c
  * @brief     在真实 SGL 刷新循环中模拟双缓冲复制故障
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-19
  * @version   V1.0 - 初版
  */
#include <assert.h>
#include <stdio.h>
#include <stdlib.h>
#include "ui.h"
#include "studio_display.h"

static studio_display screen;
static sgl_color_t lines[2][320*4];
static uint16_t target[320*240];
static const studio_job *held;
static uint8_t snapshot[sizeof(lines[0])];
static unsigned time_ms, state, countdown, overlap, retries;

/**
 * @brief 使用可回绕的测试时钟。
 * @details 每次读取精确推进 1 毫秒，以确定超时分支。
 * @param[in] ctx 未使用。
 * @return 模拟时间。
 * @note 仅由主线程调用。
 */
static uint32_t clock_ms(void *ctx){ (void)ctx; return ++time_ms; }

/**
 * @brief 提交模拟 DMA 并记录源快照。
 * @details 每七项注入一次拒绝、错误和超时。
 * @param[in] ctx 未使用。
 * @param[in] job 持久描述符。
 * @return 是否已启动。
 * @note 单设备，模拟传输期间不允许重用源。
 */
static bool start(void *ctx,const studio_job *job)
{
    (void)ctx;
    assert(!held && job->count<=320*4);
    state=(state+1)%7;
    if (!state) return false;
    held=job;
    memcpy(snapshot,job->src,job->count*2);
    countdown=2;
    return true;
}

/**
 * @brief 查询测试传输。
 * @details 每次查询比较未完成作业的源数据。
 * @param[in] ctx 未使用。
 * @return 负值为故障，零为忙，正值为完成。
 * @note 单线程调用。
 */
static int poll_task(void *ctx)
{
    (void)ctx;
    assert(held && !memcmp(snapshot,held->src,held->count*2));
    if (state==1) return -1;
    if (state==2 || countdown-- > 0) return 0;
    memcpy(held->dst,snapshot,held->count*2);
    held=NULL;
    return 1;
}

/**
 * @brief 模拟延迟取消。
 * @details 初次取消明确拒绝，下一次才归还通道。
 * @param[in] ctx 未使用。
 * @return 是否已释放通道。
 * @note 只在超时或故障时调用。
 */
static bool cancel_task(void *ctx)
{
    (void)ctx;
    if (++retries%2) return false;
    held=NULL;
    return true;
}

/**
 * @brief 接收实际 SGL 输出。
 * @details 双缓冲重叠时验证两块源互不相同。
 * @param[in] area 当前脏区。
 * @param[in] src 当前行缓冲。
 * @return 无。
 * @note 在 GUI 线程内运行。
 */
static void flush(sgl_area_t *area,sgl_color_t *src)
{
    if (held) { assert((void *)held->src!=(void *)src); ++overlap; }
    assert(studio_display_flush(&screen,area,src));
}

/**
 * @brief 拦截测试用绘制钩子。
 * @details 不加入额外时间开销统计。
 * @param[in,out] surf 目标画布。
 * @param[in,out] obj 活动对象。
 * @param[in] evt 绘制事件。
 * @return 无。
 * @note 限模拟器。
 */
void studio_draw(sgl_surf_t *surf,sgl_obj_t *obj,sgl_event_t *evt){obj->construct_fn(surf,obj,evt);}

/**
 * @brief 运行真实渲染和故障测试。
 * @details 生成 101 帧 RGB565，供外层逐字节比较。
 * @param[in] argc 参数个数，含程序名共三个。
 * @param[in] argv 模式 0、1、2 分别表示软件、单缓冲和双缓冲，末项为文件名。
 * @return 测试通过返回零。
 * @note 本程序拥有进程中的 SGL 状态。
 */
int main(int argc,char **argv)
{
    assert(argc==3);
    int mode=atoi(argv[1]);
    FILE *f=fopen(argv[2],"wb");
    assert(f);
    screen.back=target;
    screen.pitch=320; screen.height=240;
    time_ms=UINT32_MAX-10;
    if(mode) {
        screen.clock_ms=clock_ms;
        screen.copy=(studio_backend){.start=start,.poll=poll_task,.cancel=cancel_task,
                                      .threshold=0,.timeout_ms=0};
        studio_display_configure(&screen);
        assert(screen.copy.threshold==128 && screen.copy.timeout_ms==6);
    }
    sgl_fbinfo_t lcd={.xres=320,.yres=240,.flush_area=flush,
        .buffer={lines[0],mode==2?lines[1]:NULL},.buffer_size=320*4};
    assert(!sgl_fbdev_register(&lcd)&&!sgl_init());
    sgl_obj_t *page=sgl_obj_create(NULL);
    sgl_page_set_color(page,sgl_rgb(12,33,55));
    sgl_obj_t *rect=sgl_rect_create(page);
    sgl_obj_set_size(rect,58,67);
    sgl_rect_set_color(rect,sgl_rgb(111,223,28));
    sgl_screen_load(page);
    for(int i=0;i<=100;i++){
        sgl_obj_set_pos(rect,(i*17)%260,(i*3)%170);
        if(!(i%10))sgl_obj_set_dirty(page);
        sgl_tick_inc(20);
        sgl_task_handler();
        studio_display_drain(&screen);
        assert(!held && !screen.rejected && (sgl_system.fbdev.fb_ready&3)==3);
        assert(fwrite(target,sizeof(target),1,f)==1);
    }
    fclose(f);
    assert(screen.blocks>660 && (mode==2?overlap>0:overlap==0));
    assert(!mode || (screen.copy.recoveries>0 && retries==screen.copy.recoveries*2));
    printf("mode=%d blocks=%u launched=%u synchronous=%u recovered=%u overlap=%u\n",
        mode,screen.blocks,screen.launched,screen.synchronous,screen.copy.recoveries,overlap);
    return 0;
}

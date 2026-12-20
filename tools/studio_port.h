/**
  * @file      studio_port.h
  * @brief     提供可选的有界输入队列、异步传输和 RGB565 运算接口
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-19
  * @version   V1.0 - 初版
  */
#ifndef STUDIO_PORT_H
#define STUDIO_PORT_H
#include <stdbool.h>
#include <stdint.h>
#include <string.h>
#include <limits.h>

enum studio_kind { ST_MOVE, ST_ROTATE, ST_PRESS, ST_RELEASE, ST_ALERT };
typedef struct { enum studio_kind kind; int32_t a,b; } studio_input;
typedef struct {
    studio_input *data;
    uint16_t capacity, first, used;
    uint32_t refused;
} studio_queue;

/**
 * @brief 将输入放入有界队列。
 * @details 仅合并相邻移动或同轴旋转，事件边界保持原顺序。
 * @param[in,out] q 已初始化存储和容量的队列。
 * @param[in] v 事件与坐标，旋转时 a 为增量、b 为轴号。
 * @return false 表示队满，调用者须保留并重试。
 * @note 调用者应串行访问，ISR 只采样和通知。
 */
static inline bool studio_push(studio_queue *q, studio_input v)
{
    if (q->used) {
        studio_input *prev=&q->data[(q->first+q->used-1u)%q->capacity];
        if (prev->kind==v.kind && v.kind==ST_MOVE) { *prev=v; return true; }
        if (prev->kind==ST_ROTATE && v.kind==ST_ROTATE && prev->b==v.b &&
            (v.a>=0 ? prev->a<=INT32_MAX-v.a : prev->a>=INT32_MIN-v.a)) {
            prev->a+=v.a;
            return true;
        }
    }
    if (q->used>=q->capacity) { ++q->refused; return false; }
    q->data[(q->first+q->used)%q->capacity]=v;
    ++q->used;
    return true;
}

/**
 * @brief 取出最早的事件。
 * @details 调度周期开始时取出输入，按顺序交给工程接口。
 * @param[in,out] q 有效队列。
 * @param[out] out 接收事件的地址。
 * @return 队列为空时返回 false。
 * @note 仅在持有队列所有权时调用。
 */
static inline bool studio_pop(studio_queue *q,studio_input *out)
{
    if (!q->used) return false;
    *out=q->data[q->first];
    q->first=(uint16_t)((q->first+1u)%q->capacity);
    --q->used;
    return true;
}

enum studio_op { ST_FILL, ST_COPY, ST_BLEND };
typedef struct {
    enum studio_op op;
    uint16_t *dst;
    const uint16_t *src;
    uint32_t count;
    uint16_t color;
    uint8_t alpha;
} studio_job;
typedef struct {
    void *ctx;
    bool (*start)(void *, const studio_job *);
    int (*poll)(void *); /* positive=complete, zero=busy, negative=error */
    bool (*cancel)(void *); /* true only after DMA stops touching both buffers */
    uint32_t threshold, timeout_ms;
    studio_job current;
    uint32_t started, recoveries;
    bool busy;
} studio_backend;

/**
 * @brief 执行 RGB565 软件路径。
 * @details 混色以 255 为不透明值，逐通道四舍五入。
 * @param[in] j 非重叠且长度有效的源和目标，填充时允许空源。
 * @return 无。
 * @note 同步执行，仅在缓冲区归 CPU 所有时调用。
 */
static inline void studio_cpu(const studio_job *j)
{
    if (j->op==ST_COPY) { memcpy(j->dst,j->src,sizeof(uint16_t)*j->count); return; }
    for(uint32_t i=0;i<j->count;++i) {
        if(j->op==ST_FILL) { j->dst[i]=j->color; continue; }
        uint32_t a=j->alpha,b=255-a,s=j->src[i],d=j->dst[i];
        uint32_t r=((s>>11)*a+(d>>11)*b+127)/255;
        uint32_t g=(((s>>5)&63)*a+((d>>5)&63)*b+127)/255;
        uint32_t blue=((s&31)*a+(d&31)*b+127)/255;
        j->dst[i]=(uint16_t)((r<<11)|(g<<5)|blue);
    }
}

/**
 * @brief 提交一项绘制或复制。
 * @details 小任务直接由 CPU 完成。异步混色后端必须原子提交，避免中断后重复混色。
 * @param[in,out] b 已清零并配置的后端，start 返回 false 时必须未写目标。
 * @param[in] job 有效作业，源与目标需保持有效至完成。
 * @param[in] now 单调毫秒时间。
 * @return false 表示前一作业未完成；true 表示已受理。
 * @note 仅由单个 GUI 线程提交和轮询。
 */
static inline bool studio_submit(studio_backend *b,studio_job job,uint32_t now)
{
    if(b->busy) return false;
    b->current=job;
    b->started=now;
    if(job.count && job.count>=b->threshold && b->start && b->poll && b->cancel &&
        b->start(b->ctx,&b->current)) b->busy=true;
    else if(job.count) studio_cpu(&job);
    return true;
}

/**
 * @brief 获取完成状态及处理超时。
 * @details 只有硬件明确完成或取消成功才可释放缓冲。混色取消需由后端保证目标未变。
 * @param[in,out] b 传输状态。
 * @param[in] now 单调毫秒时间，超时须短于一次计时回绕。
 * @return true 时方可复用缓冲或通知 SGL 完成。
 * @note 取消失败保持忙状态，外层需记录并处理硬件故障。
 */
static inline bool studio_ready(studio_backend *b,uint32_t now)
{
    if(!b->busy) return true;
    int status=b->poll(b->ctx);
    if(status<=0) {
        if(status==0 && now-b->started<b->timeout_ms) return false;
        if(!b->cancel(b->ctx)) return false;
        ++b->recoveries;
        studio_cpu(&b->current);
    }
    b->busy=false;
    return true;
}
#endif

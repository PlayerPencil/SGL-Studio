/**
  * @file      port_test.c
  * @brief     验证输入顺序、异步传输状态和 RGB565 像素
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-19
  * @version   V1.0 - 初版
  */
#include "../tools/studio_port.h"
#include <assert.h>
#include <stdio.h>
typedef struct { int state, starts; bool stopped; const studio_job *job; } mock;

/**
 * @brief 模拟异步提交。
 * @details 仅保留描述符，轮询时才写入数据。
 * @param[in,out] p 模拟后端。
 * @param[in] j 有效任务。
 * @return 始终受理。
 */
static bool start(void *p,const studio_job *j)
{
    mock *m=p;
    ++m->starts; m->job=j;
    return true;
}

/**
 * @brief 模拟完成或故障。
 * @details 仅成功时提交结果。
 * @param[in,out] p 后端状态。
 * @return 正数表示成功，负数表示错误，零表示未完成。
 */
static int poll_job(void *p)
{
    mock *m=p;
    if(m->state>0) studio_cpu(m->job);
    return m->state;
}

/**
 * @brief 查询取消确认。
 * @details 允许测试取消未完成的状态。
 * @param[in] p 后端状态。
 * @return 是否已停止访问。
 */
static bool cancel(void *p){ return ((mock *)p)->stopped; }

/**
 * @brief 运行协议与像素回归。
 * @details 逐通道核对混色，覆盖计时回绕、队满和故障。
 * @return 成功为零。
 */
int main(void)
{
    studio_input buf[4],v;
    studio_queue q={.data=buf,.capacity=4};
    for(int i=0;i<256;i++)assert(studio_push(&q,(studio_input){ST_ROTATE,1,0}));
    assert(studio_push(&q,(studio_input){ST_PRESS,1,0}));
    assert(studio_push(&q,(studio_input){ST_ROTATE,-3,0}));
    assert(studio_push(&q,(studio_input){ST_ALERT,9,0}));
    v=(studio_input){ST_RELEASE,1,0};
    assert(!studio_push(&q,v)&&q.refused==1);
    assert(studio_pop(&q,&v)&&v.kind==ST_ROTATE&&v.a==256);
    assert(studio_push(&q,(studio_input){ST_RELEASE,1,0}));
    assert(studio_pop(&q,&v)&&v.kind==ST_PRESS);
    assert(studio_pop(&q,&v)&&v.kind==ST_ROTATE&&v.a==-3);
    assert(studio_pop(&q,&v)&&v.kind==ST_ALERT);
    assert(studio_pop(&q,&v)&&v.kind==ST_RELEASE);
    assert(!studio_pop(&q,&v));
    uint16_t d[257],s[257],expected[257];
    mock m={0};
    studio_backend b={.ctx=&m,.start=start,.poll=poll_job,.cancel=cancel,.threshold=32,.timeout_ms=10};
    for(int op=0;op<3;op++)for(int a=0;a<256;a++) {
        for(unsigned i=0;i<257;i++){
            s[i]=(uint16_t)(i*673); d[i]=(uint16_t)(i*373+443);
            expected[i]=op==ST_FILL?0x7db2:op==ST_COPY?s[i]:0;
            if(op==ST_BLEND)for(int j=0;j<3;j++){
                int shift=j==0?0:j==1?5:11,mask=j==1?63:31;
                double f=((s[i]>>shift)&mask)*a+((d[i]>>shift)&mask)*(255-a);
                expected[i]|=(uint16_t)((int)(f/255.0+0.5)<<shift);
            }
        }
        studio_job job={op,d,s,257,0x7db2,(uint8_t)a};
        m.state=0; m.stopped=false;
        assert(studio_submit(&b,job,UINT32_MAX-4));
        assert(!studio_ready(&b,0)&&!studio_submit(&b,job,1));
        if(a%3==0)m.state=1;
        else{
            if(a%3==1)m.state=-1;
            assert(!studio_ready(&b,6));
            m.stopped=true;
        }
        assert(studio_ready(&b,7));
        assert(!memcmp(d,expected,sizeof(d)));
        job.count=1;
        assert(studio_submit(&b,job,9)&&!b.busy);
    }
    assert(m.starts==768&&b.recoveries==510);
    printf("PASS 768 jobs, 510 recoveries, 197376 pixels, queue order, wrap and backpressure\n");
    return 0;
}

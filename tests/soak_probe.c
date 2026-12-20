/**
  * @file      soak_probe.c
  * @brief     在 Windows 的原生预览引擎推进半小时混合操作并记录每次换页结果
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-19
  * @version   V1.0 - 增加原生回放和独立全刷校验
  */
#include "ui.c"
#define main preview_main
#include "preview.c"
#undef main

static unsigned failures, calls, toggles, virtual_ms;
void *__real_sgl_malloc(size_t bytes);
void *__real_sgl_realloc(void *ptr,size_t bytes);

/**
 * @brief 统计 SGL 分配请求。
 * @details 链接器重定向外部调用，不改变分配器结果。
 * @param[in] bytes 请求字节数。
 * @return 实际分配器返回值。
 * @note 测试线程独占计数器。
 */
void *__wrap_sgl_malloc(size_t bytes)
{
    void *p=__real_sgl_malloc(bytes);
    ++calls;
    if(bytes && !p)++failures;
    return p;
}

/**
 * @brief 统计 SGL 重分配请求。
 * @details 保留大小为零的释放行为。
 * @param[in] ptr 原对象。
 * @param[in] bytes 目标字节数。
 * @return 实际重分配器返回值。
 * @note 测试线程独占计数器。
 */
void *__wrap_sgl_realloc(void *ptr,size_t bytes)
{
    void *p=__real_sgl_realloc(ptr,bytes);
    ++calls;
    if(bytes && !p)++failures;
    return p;
}

/**
 * @brief 注入一次轻触或长按。
 * @details 释放位置偏移两个像素，并预留去抖和收尾时间。
 * @param[in] x 按下的屏幕横坐标。
 * @param[in] y 按下的屏幕纵坐标。
 * @param[in] hold 按住的毫秒数，60 或 600。
 * @return 消耗的虚拟毫秒数。
 * @note 仅在 UI 线程执行。
 */
static int tap(int x,int y,int hold)
{
    preview_touch(x,y,true);
    advance(hold);
    preview_touch(x+2,y+1,false);
    advance(140);
    return hold+140;
}

/**
 * @brief 执行可复现的 30 分钟混合操作。
 * @details 每四秒触摸一次导航，更新模型并在指定页切换开关，记录帧哈希和堆。
 * @return 零表示正常，其他值表示初始化、交互、内存、画面或输出失败。
 * @note 仅在单线程测试进程执行，REFERENCE 进程在采样前强制重绘。
 */
int main(void)
{
#if defined(VOLT)
    sgl_obj_t **pages[]={&screen_cells,&screen_settings,&screen_home};
    int nav[][2]={{162,441},{264,441},{60,441}};
    int index=2, tx=733, ty=444;
#define READ_SWITCH ui_get_running
#elif defined(HELIO)
    sgl_obj_t **pages[]={&screen_cells,&screen_trends,&screen_alerts,&screen_control,&screen_home};
    int nav[][2]={{246,442},{400,442},{554,442},{708,442},{92,442}};
    int index=2, tx=465, ty=359;
#define READ_SWITCH ui_get_fault
#else
    sgl_obj_t **pages[]={&screen_settings,&screen_stat,&screen_home};
    int nav[][2]={{763,134},{763,240},{763,346}};
    int index=0, tx=675, ty=106;
#define READ_SWITCH ui_get_bt
#endif
    int count=sizeof(pages)/sizeof(*pages),reference=getenv("REFERENCE")!=NULL;
    sgl_fbinfo_t lcd={.xres=UI_WIDTH,.yres=UI_HEIGHT,.flush_area=flush_region,
        .buffer={lines,NULL},.buffer_size=sizeof(lines)/sizeof(lines[0])};
    setvbuf(stdout,NULL,_IONBF,0);
    if(sgl_fbdev_register(&lcd)||sgl_init())return 1;
    ui_init();
    if(!ui_is_ready())return 2;
    advance(100);
    puts("sec,page,toggles,heap,alloc_calls,alloc_failed,flushes,pixels,hash");
    for(int sec=0;sec<1800;sec++){
        int p=(sec/4)%count, spent=0;
        if(sec%4==0)spent=tap(nav[p][0],nav[p][1],60);
        if(!*pages[p]||sgl_screen_act()!=*pages[p]){fprintf(stderr,"page mismatch sec %d index %d\n",sec,p);return 3;}
        if(sec%4==1 && p==index){
            int previous=READ_SWITCH();
            spent=tap(tx,ty,(toggles%7==0)?600:60);
            if(READ_SWITCH()==previous){fprintf(stderr,"switch mismatch sec %d\n",sec);return 4;}
            ++toggles;
        }
#if defined(EBIKE)
        ui_set_brightness((sec*17)%101);
        ui_set_week(sec%4);
#else
        ui_set_power((sec*539)%5001);
#endif
        advance(990-spent);
        if(reference && sec%4==3)sgl_obj_set_dirty(sgl_screen_act());
        advance(10);
        virtual_ms+=1000;
#ifdef UI_HAS_PAGE_CACHE
        if(ui_page_load_failed())return 5;
#endif
        if(failures)return 6;
        if(sec%4!=3)continue;
        uint64_t hash=1469598103934665603ULL;
        unsigned different=0;
        for(int y=0;y<UI_HEIGHT;y++)for(int x=0;x<UI_WIDTH;x++){
            uint32_t color=frame[y][x];
            hash=(hash^color)*1099511628211ULL;
            if(color!=frame[0][0])++different;
        }
        if(different<UI_WIDTH*UI_HEIGHT/100)return 7;
        printf("%u,%d,%u,%zu,%u,%u,%u,%llu,%016llx\n",virtual_ms/1000,p,toggles,
            sgl_mm_get_monitor().used_size,calls,failures,flush_count,(unsigned long long)flush_pixels,
            (unsigned long long)hash);
        if(!reference && ((sec/60)%10==0||sec/60==29) && sec%60<count*4){
            char file[64];
            snprintf(file,sizeof(file),"frame-%04d-%d.bmp",sec+1,p);
            if(!save_frame(file))return 8;
        }
    }
    return calls?0:9;
}

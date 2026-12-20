/**
  * @file      preview.c
  * @brief     在 Windows 上以独立进程运行生成的 SGL 界面并导出帧
  * @copyright 石家庄云鼎科技有限公司
  * @author    杨鏊腾
  * @date      2026-12-18
  * @version   V1.7 - 采集绘制热点和帧提交统计
  */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include <stdint.h>
#include <string.h>
#include <stdlib.h>
#include <errno.h>
#include "sgl.h"
#include "sgl_mm.h"
#include "ui.h"
#ifdef STUDIO_HEAP_PROBE
#include "mm/lwmem/lwmem.h"
#endif

#ifndef UI_PREVIEW_LINES
#define UI_PREVIEW_LINES 16
#endif
static sgl_color_t lines[UI_WIDTH * UI_PREVIEW_LINES];
static uint32_t frame[UI_HEIGHT][UI_WIDTH];
static uint64_t flush_pixels;
static uint32_t flush_count;
static int syncing;

static struct {
    uint64_t frames, blocks, pixels, ticks, worst, ms, frequency, last;
    unsigned count, n, mode;
    sgl_area_t areas[256];
    struct { const char *id; uint64_t ticks, calls; } hot[512];
} perf;

/**
 * @brief 读取单调时钟。
 * @details 使用主机高分辨率计数器。
 * @return 自系统起点起的计数。
 */
static uint64_t counter(void)
{
    LARGE_INTEGER t;
    QueryPerformanceCounter(&t);
    return (uint64_t)t.QuadPart;
}

/**
 * @brief 统计实际绘制调用。
 * @details 深度模式仅记录有名称的控件。
 * @param[in,out] surf 当前分块画布。
 * @param[in,out] obj 正在绘制的控件。
 * @param[in] evt 当前绘制事件。
 * @return 无。
 * @note 仅限模拟器主线程，不保存对象指针。
 */
void studio_draw(sgl_surf_t *surf, sgl_obj_t *obj, sgl_event_t *evt)
{
#ifdef STUDIO_PROFILE_NAMES
    if (perf.mode == 2) {
        const char *id = ui_profile_name(obj);
        if (id) {
            unsigned i = 0;
            while (i < perf.n && strcmp(perf.hot[i].id,id)) ++i;
            if (i < 512) {
                if (i == perf.n) perf.hot[perf.n++].id = id;
                uint64_t start = counter();
                obj->construct_fn(surf,obj,evt);
                perf.hot[i].ticks += counter()-start;
                ++perf.hot[i].calls;
                return;
            }
        }
    }
#endif
    obj->construct_fn(surf,obj,evt);
}

/**
 * @brief 输出累计采样结果。
 * @details 输出最近一次提交的分块并保留累计计数。
 * @return 无。
 * @note 同步写入主机管道。
 */
static void profile_report(void)
{
    sgl_mm_monitor_t mon = sgl_mm_get_monitor();
    double us = 1000000.0 / perf.frequency;
    printf("OK {\"frames\":%llu,\"blocks\":%llu,\"pixels\":%llu,\"cpuUs\":%llu,\"maxUs\":%llu,\"heap\":%u,\"timeMs\":%llu,\"areas\":[",
        perf.frames,perf.blocks,perf.pixels,(uint64_t)(perf.ticks*us),(uint64_t)(perf.worst*us),(unsigned)mon.used_size,perf.ms);
    for(unsigned i=0;i<perf.count;++i) {
        sgl_area_t a=perf.areas[i];
        printf("%s[%d,%d,%d,%d]",i?",":"",a.x1,a.y1,a.x2-a.x1+1,a.y2-a.y1+1);
    }
    printf("],\"hotspots\":[");
    for(unsigned i=0;i<perf.n;++i)
        printf("%s{\"id\":\"%s\",\"us\":%llu,\"calls\":%llu}",i?",":"",perf.hot[i].id,(uint64_t)(perf.hot[i].ticks*us),perf.hot[i].calls);
    puts("]}");
}
#ifdef UI_HAS_TOUCH
static uint32_t touch_ms;
static bool touch_down;
#endif

/**
 * @brief 送入原生仿真触点。
 * @details 按工程配置过滤触摸，未配置的旧工程使用原输入链路。
 * @param[in] x 横坐标，范围 0 至 UI_WIDTH - 1。
 * @param[in] y 纵坐标，范围 0 至 UI_HEIGHT - 1。
 * @param[in] down 当前是否按下。
 * @return 无。
 * @note 主线程调用，与仿真时钟共用时间基准。
 */
static void preview_touch(int x,int y,bool down)
{
#ifdef UI_HAS_TOUCH
    touch_down=down;
    ui_touch_input(x,y,down,touch_ms);
#else
    sgl_event_pos_input(x,y,down);
#endif
}

/**
  * @brief 将 SGL 脏区合成到 Windows 顶向下位图
  * @details 按显示色深将颜色分量扩展至 8 位，完成传输后通知渲染器。
  * @param[in] area SGL 当前有效显示范围，包含右下端点
  * @param[in] src 紧密排列的区域像素
  * @return 无
  * @note 在单线程渲染任务中修改全局 frame，不可重入。
  */
static void flush_region(sgl_area_t *area, sgl_color_t *src)
{
    if (perf.mode) {
        if (perf.blocks == perf.last) perf.count = 0;
        if (perf.count < 256) perf.areas[perf.count++] = *area;
        ++perf.blocks;
        perf.pixels += (uint64_t)(area->x2-area->x1+1)*(area->y2-area->y1+1);
    }
    ++flush_count;
    flush_pixels += (uint64_t)(area->x2 - area->x1 + 1) * (area->y2 - area->y1 + 1);
    for (int y = area->y1; y <= area->y2; ++y) {
        for (int x = area->x1; x <= area->x2; ++x, ++src) {
            if ((unsigned)y < UI_HEIGHT && (unsigned)x < UI_WIDTH) {
#if CONFIG_SGL_FBDEV_PIXEL_DEPTH == 8
                frame[y][x] = 0xff000000u | (src->ch.red * 255u / 7u << 16)
                            | (src->ch.green * 255u / 7u << 8) | (src->ch.blue * 255u / 3u);
#elif CONFIG_SGL_FBDEV_PIXEL_DEPTH == 16
                frame[y][x] = 0xff000000u | (src->ch.red * 255u / 31u << 16)
                            | (src->ch.green * 255u / 63u << 8) | (src->ch.blue * 255u / 31u);
#else
                frame[y][x] = 0xff000000u | ((uint32_t)src->ch.red << 16)
                            | ((uint32_t)src->ch.green << 8) | src->ch.blue;
#endif
            }
        }
    }
    sgl_fbdev_flush_ready();
}

/**
  * @brief 按固定步长推进虚拟时钟
  * @details 每步最多 10 ms，保证连续处理触摸事件与动画。
  * @param[in] ms 虚拟毫秒，范围 0 至 60000
  * @return 无
  * @note 在主线程同步调用 SGL，不可重入。
  */
static void advance(int ms)
{
    while (ms > 0) {
        int step = ms > 10 ? 10 : ms;
        uint64_t start = perf.mode ? counter() : 0;
        perf.last = perf.blocks;
        sgl_tick_inc(step);
#ifdef UI_HAS_TOUCH
        touch_ms+=(uint32_t)step;
        if(!touch_down)ui_touch_input(0,0,false,touch_ms);
#endif
#ifdef UI_HAS_TICK
        if (!syncing) ui_tick((uint32_t)step);
#endif
        sgl_task_handler();
        if (perf.mode) {
            uint64_t dt=counter()-start;
            perf.ms += step;
            perf.ticks += dt;
            if (dt > perf.worst) perf.worst = dt;
            if (perf.blocks != perf.last) ++perf.frames;
        }
        ms -= step;
    }
}

/**
  * @brief 写出当前帧
  * @details 以 UTF-8 接收 BMP 路径，通过宽字符路径支持中文目录。
  * @param[in] name 非空文件路径，扩展名必须为 .bmp
  * @return 成功为 1，路径错误或写入失败为 0
  * @note 同步读取全局 frame，阻塞至文件关闭。
  */
static int save_frame(const char *name)
{
    wchar_t path[4096];
    const char *ext = strrchr(name, '.');
    if (!ext || _stricmp(ext, ".bmp") || !MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS,
            name, -1, path, sizeof(path) / sizeof(*path))) return 0;
    FILE *out = _wfopen(path, L"wb");
    if (!out) return 0;
    BITMAPINFOHEADER info = { .biSize = sizeof(info), .biWidth = UI_WIDTH,
        .biHeight = -UI_HEIGHT, .biPlanes = 1, .biBitCount = 32, .biSizeImage = sizeof(frame) };
    BITMAPFILEHEADER head = { .bfType = 0x4d42, .bfOffBits = sizeof(head) + sizeof(info),
        .bfSize = sizeof(head) + sizeof(info) + sizeof(frame) };
    int ok = fwrite(&head, sizeof(head), 1, out) && fwrite(&info, sizeof(info), 1, out)
          && fwrite(frame, sizeof(frame), 1, out);
    return fclose(out) == 0 && ok;
}

/**
  * @brief 校验十进制参数
  * @details 拒绝超出 Windows 32 位有符号整数范围的输入及尾随字符。
  * @param[in] text 参数字符串，可为空指针
  * @param[out] result 转换后的整数
  * @return 成功为 1，否则为 0
  */
static int number(char *text, int *result)
{
    char *end;
    if (!text || !*text) return 0;
    errno = 0;
    long val = strtol(text, &end, 10);
    if (errno || *end) return 0;
    *result = (int)val;
    return 1;
}

/**
  * @brief 执行单条预览指令
  * @details 向原生 SGL 注入触控与变量变更，通过回执同步帧和读取结果。
  * @param[in,out] line 可修改的无换行符 UTF-8 命令，最多 4094 字节
  * @return 0 表示失败，1 表示成功，2 表示已输出读取结果
  * @note 修改全局 SGL 状态，仅限主线程调用。
  */
static int execute(char *line)
{
#ifdef UI_HAS_PAGE_CACHE
    if (!strcmp(line, "pages")) {
        printf("OK %u %u\n", ui_loaded_pages(), (unsigned)ui_page_load_failed());
        return 2;
    }
#endif
#ifdef STUDIO_HEAP_PROBE
    if (!strcmp(line, "heap")) {
        lwmem_stats_t stats;
        lwmem_get_stats_ex(NULL, &stats);
        sgl_mm_monitor_t mon = sgl_mm_get_monitor();
        unsigned peak = mon.total_size - stats.minimum_ever_mem_available_bytes;
        printf("OK %u %u %u\n", (unsigned)mon.used_size, peak, (unsigned)sizeof(void *));
        return 2;
    }
#endif
    if (!strcmp(line, "sync-end")) {
        advance(40);
        syncing = 0;
        return 1;
    }
    if (!strcmp(line,"profile-deep") || !strcmp(line,"profile-frames") || !strcmp(line,"profile-off")) {
        LARGE_INTEGER freq;
        QueryPerformanceFrequency(&freq);
        memset(&perf,0,sizeof(perf));
        perf.frequency = freq.QuadPart;
        perf.mode = !strcmp(line,"profile-deep") ? 2 : !strcmp(line,"profile-frames");
        return 1;
    }
    if (!strcmp(line,"profile-repaint")) {
        if (!sgl_system.fbdev.active) return 0;
        sgl_obj_set_dirty(sgl_system.fbdev.active);
        advance(10);
        return 1;
    }
    if (!strcmp(line,"profile")) {
        if (!perf.mode) return 0;
        profile_report();
        return 2;
    }
    if (!strcmp(line, "changed")) {
        printf("OK %u\n", (unsigned)(flush_count != 0));
        flush_count = 0;
        flush_pixels = 0;
        return 2;
    }
    if (!strcmp(line, "stats")) {
        printf("OK %lu %lu %llu\n", (unsigned long)sgl_mm_get_monitor().used_size,
            (unsigned long)flush_count, (unsigned long long)flush_pixels);
        flush_count = 0;
        flush_pixels = 0;
        return 2;
    }
    if (!strncmp(line, "frame ", 6)) return save_frame(line + 6);
    char *op = strtok(line, " ");
    char *a = strtok(NULL, " ");
    char *b = strtok(NULL, " ");
    int x, y;
    int32_t val;
    if (!op || !a || strtok(NULL, " ")) return 0;
#ifdef UI_HAS_KEYS
    if (!strcmp(op, "key") && !b && number(a, &x) && x >= UI_KEY_UP && x <= UI_KEY_BACK) {
        ui_input((ui_input_key_t)x);
        advance(1);
        return 1;
    }
#endif
    if (!strcmp(op, "tick") && !b && number(a, &x) && x >= 0 && x <= 60000) {
        advance(x);
        return 1;
    }
    if (!strcmp(op, "get") && !b && ui_preview_get(a, &val)) {
        printf("OK %ld\n", (long)val);
        return 2;
    }
    if (!strcmp(op, "set") && number(b, &x)) {
        if (!ui_preview_set(a, x)) return 0;
    } else if (!strcmp(op, "screen") && !b) {
        if (!ui_preview_screen(a)) return 0;
    } else {
        if (!number(a, &x) || !number(b, &y) || (unsigned)x >= UI_WIDTH || (unsigned)y >= UI_HEIGHT) return 0;
        if (!strcmp(op, "click")) {
            preview_touch(x, y, true);
            advance(60);
            preview_touch(x, y, false);
        } else if (!strcmp(op, "down") || !strcmp(op, "move") || !strcmp(op, "up")) {
            preview_touch(x, y, strcmp(op, "up") != 0);
        } else return 0;
    }
    if (!syncing) advance(40);
    return 1;
}

/**
  * @brief 启动独立 SGL 预览进程
  * @details 注册虚拟 LCD，初始化生成的 UI，逐行读取命令直至 quit 或 EOF。
  * @return 0 表示正常结束，1 表示硬件或引擎初始化失败
  * @note 阻塞等待标准输入，独占 SGL 上下文和显示缓冲区。
  */
int main(void)
{
    char line[4096];
    sgl_fbinfo_t lcd = { .xres = UI_WIDTH, .yres = UI_HEIGHT, .flush_area = flush_region,
        .buffer = { lines, NULL }, .buffer_size = sizeof(lines) / sizeof(lines[0]) };
    setvbuf(stdout, NULL, _IONBF, 0);
    if (sgl_fbdev_register(&lcd) || sgl_init()) return 1;
    ui_init();
    if (!ui_is_ready()) return 1;
    syncing = getenv("SGL_STUDIO_SYNC") != NULL;
    advance(100);
    puts("READY");
    while (fgets(line, sizeof(line), stdin)) {
        if (!strchr(line, '\n') && !feof(stdin)) {
            int c;
            do { c = getchar(); } while (c != '\n' && c != EOF);
            puts("ERR");
            continue;
        }
        line[strcspn(line, "\r\n")] = 0;
        if (!strcmp(line, "quit")) { puts("OK"); break; }
        int result = execute(line);
        if (result != 2) puts(result ? "OK" : "ERR");
    }
    return 0;
}

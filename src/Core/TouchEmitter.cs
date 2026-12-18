using System.Xml.Linq;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        void EmitTouch()
        {
            if(!display.Attributes().Any(a=>a.Name.LocalName is "touchTolerance" or "touchTrigger" or "touchReleaseMs"))return;
            H("#define UI_HAS_TOUCH 1");
            H($"#define UI_TOUCH_TOLERANCE {Number(display,"touchTolerance",2)}");
            H($"#define UI_TOUCH_RELEASE_MS {Number(display,"touchReleaseMs")}u");
            H($"#define UI_TOUCH_TRIGGER_{A(display,"touchTrigger","event").ToUpperInvariant()} 1");
            Begin(Doc("提交原始单点触摸采样", "在 GUI 线程周期调用，松手后继续提交空采样以确认释放。不要再将同一触点送入 SGL。", "去抖后的按下状态",
                "[in] x 触点横坐标，单位像素","[in] y 触点纵坐标，单位像素","[in] down 有有效触点时为 true",
                "[in] now_ms 单调毫秒时间，允许 32 位回绕"),"bool ui_touch_input(int16_t x, int16_t y, bool down, uint32_t now_ms)");
            C("""
                static bool held, dragging;
                static int16_t first_x, first_y, last_x, last_y;
                static sgl_obj_t *origin;
            #if UI_TOUCH_RELEASE_MS > 0
                static bool gap;
                static uint32_t since;
            #else
                (void)now_ms;
            #endif
                if (!ui_ready) return false;
                if (down && (x<0 || y<0 || x>=UI_WIDTH || y>=UI_HEIGHT)) return held;
                if (held) {
            #if UI_TOUCH_RELEASE_MS > 0
                    if (!down && !gap) { since=now_ms; gap=true; }
                    if (gap) {
                        bool expired=(uint32_t)(now_ms-since)>=UI_TOUCH_RELEASE_MS;
                        if (!down && !expired) return true;
                        int32_t dx=(int32_t)x-last_x, dy=(int32_t)y-last_y;
                        gap=false;
                        if (expired || (down && dx*dx+dy*dy>=64*64)) {
                            sgl_event_pos_input(last_x,last_y,false);
                            held=false;
                        }
                    }
            #else
                    if (!down) { sgl_event_pos_input(last_x,last_y,false); held=false; }
            #endif
                }
                if (!down) return false;
                if (!held) {
                    origin=sgl_screen_act();
                    first_x=last_x=x; first_y=last_y=y;
                    held=true; dragging=false;
                    sgl_event_pos_input(x,y,true);
                } else if (origin==sgl_screen_act()) {
                    int32_t dx=(int32_t)x-first_x, dy=(int32_t)y-first_y;
                    last_x=x; last_y=y;
                    if (!dragging && dx*dx+dy*dy>UI_TOUCH_TOLERANCE*UI_TOUCH_TOLERANCE) dragging=true;
                    if (dragging) sgl_event_pos_input(x,y,true);
                }
                return true;
            """);
            End();
        }
    }
}

"""Compare native slider and battery partial updates to full repaints using a staged profile_widgets build."""
from pathlib import Path
import subprocess, sys, tempfile

repo=Path(__file__).resolve().parents[1]
lib=Path(sys.argv[1]).resolve()
kind=sys.argv[2] if len(sys.argv)>2 else "Slider"
assert kind in ("Battery","Slider")
obj=lib/kind
engine=repo/"engine/source"
host=(repo/"native/preview.c").read_text(encoding="utf8")
entry="    if (!ui_is_ready()) return 1;"
code=host[:host.rindex(entry)]+entry+r"""
    advance(500);
    sgl_obj_t *obj=sgl_obj_get_child(sgl_screen_act());
    if (!obj) return 5;
    static uint32_t saved[UI_HEIGHT][UI_WIDTH];
    unsigned count=0, changed=0;
    static uint32_t last[UI_HEIGHT][UI_WIDTH];
    for(int variant=0;variant<12;variant++){
        int vertical=variant&1;
        int length=variant/2==1?41:variant/2==4?713:395;
        int size=variant/2==1?24:23;
        if(vertical && length>450)length=450;
        sgl_obj_set_pos(obj,variant/2==2?-9:24,variant/2==2?-5:13);
        sgl_obj_set_size(obj,vertical?size:length,vertical?length:size);
        sgl_slider_set_direct(obj,vertical?SGL_DIRECT_VERTICAL:SGL_DIRECT_HORIZONTAL);
        sgl_slider_set_radius(obj,variant/2==0?0:8);
        sgl_slider_set_thickness(obj,variant/2==3?4:10);
        sgl_slider_set_border_width(obj,variant/2==3?2:0);
        sgl_obj_set_dirty(sgl_screen_act());
        advance(10);
        unsigned moving=0, dragging=0;
        memcpy(last,frame,sizeof(frame));
        for(int step=0;step<=260;step++){
            if(step<=200) {
                int v=step>100?200-step:step;
                if(step%17==0)sgl_slider_set_value(obj,100-v);
                sgl_slider_set_value(obj,v);
                sgl_slider_set_value(obj,v);
            }else {
                sgl_event_t ev={0};
                ev.type=step==201?SGL_EVENT_PRESSED:step==256?SGL_EVENT_RELEASED:
                  step>=257?(step%2?SGL_EVENT_KEY_UP:SGL_EVENT_KEY_DOWN):
                  (vertical?SGL_EVENT_MOVE_DOWN:SGL_EVENT_MOVE_RIGHT);
                int offset=(step-201)*length/54;
                ev.pos.x=obj->coords.x1+(vertical?size/2:offset);
                ev.pos.y=obj->coords.y1+(vertical?offset:size/2);
                obj->construct_fn(NULL,obj,&ev);
            }
            advance(10);
            if(memcmp(last,frame,sizeof(frame))){
                if(step<=200)moving++;
                if(step>201 && step<256)dragging++;
                changed++;
            }
            memcpy(last,frame,sizeof(frame));
            memcpy(saved,frame,sizeof(frame));
            sgl_obj_set_dirty(sgl_screen_act());
            advance(10);
            if(memcmp(saved,frame,sizeof(frame))){
                fprintf(stderr,"Slider mismatch variant=%d step=%d\n",variant,step);
                return 9;
            }
            count++;
        }
        if(!moving || !dragging){fprintf(stderr,"no motion: %d (%u, %u)\n",variant,moving,dragging);return 8;}
    }
    printf("PASS %u slider comparisons, %u changed frames\n",count,changed);
    return 0;
}
"""
if kind=="Battery":
    code=code[:code.index("    static uint32_t saved")]+r"""
    static uint32_t saved[UI_HEIGHT][UI_WIDTH];
    unsigned count=0;
    for(int variant=0;variant<8;variant++){
        sgl_battery_set_vertical(obj,variant&1);
        sgl_battery_show_percentage(obj,(variant&2)!=0);
        sgl_battery_set_cells(obj,variant&4?7:10);
        sgl_battery_set_fill_color(obj,variant&4?sgl_rgb(0,0,0):sgl_rgb(32,210,169));
        for(int i=0;i<=200;i++){
            unsigned value=i<=100?i:200-i;
            sgl_battery_set_level(obj,value);
            advance(10);
            memcpy(saved,frame,sizeof(frame));
            sgl_obj_set_dirty(sgl_screen_act());
            advance(10);
            if(memcmp(saved,frame,sizeof(frame))){
                fprintf(stderr,"Battery mismatch variant=%d step=%d\n",variant,i);
                return 9;
            }
            count++;
        }
    }
    printf("PASS %u battery comparisons\n",count);
    return 0;
}
"""
with tempfile.TemporaryDirectory() as path:
    tmp=Path(path)
    (tmp/"probe.c").write_text(code,encoding="utf8")
    subprocess.run(["gcc","-O2","-DSGL_STUDIO_PREVIEW=1","-DCONFIG_SGL_FOCUSED_WIDTH=2",
        "-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)","-I"+str(lib/"win"),"-I"+str(obj),
        "-I"+str(engine),"-I"+str(engine/"include"),"probe.c",obj/"ui.c",obj/"assets.c",
        engine/f"widgets/{kind.lower()}/sgl_{kind.lower()}.c",lib/"win/libengine.a","-o","probe.exe"],cwd=tmp,check=True)
    subprocess.run([tmp/"probe.exe"],cwd=tmp,check=True,timeout=90)

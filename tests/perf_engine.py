"""Run after profile_widgets.py in the compatible and optional engine trees."""
import json, statistics, subprocess, sys
from pathlib import Path

def run(root):
    root=root.resolve()
    lab=root/'tests/build/profile'
    src=root/'third_party/sgl/source'
    host=(root/'native/preview.c').read_text(encoding='utf8')
    engine=(lab/'win/preview_core.c').read_text(encoding='utf8')
    assert '/* foreach all object tree' in engine
    engine=engine.replace('/* foreach all object tree','extern uint64_t probe_time(void); extern uint64_t dt; uint64_t begin=probe_time(); /* foreach all object tree').replace('/* reset the flag */','dt=probe_time()-begin; /* reset the flag */')
    (lab/'probe_core.c').write_text(engine,encoding='utf8')
    host=host.replace('int main(','''uint64_t dt;
/** @brief Read a measurement timestamp.
 * @details Uses the simulator clock on the UI thread.
 * @return Performance counter in ticks.
 */
uint64_t probe_time(void){ return counter(); }
int main(''').replace('    ui_init();',r'''
    sgl_obj_t *page=sgl_obj_create(NULL), *items[300];
    static uint32_t ref[UI_HEIGHT][UI_WIDTH];
    LARGE_INTEGER freq;
    QueryPerformanceFrequency(&freq);
    sgl_page_set_color(page,sgl_rgb(7,18,31));
    for(int i=0;i<300;i++){
        items[i]=sgl_rect_create(page);
        if (!items[i]) return 9;
        sgl_obj_set_size(items[i],18,18);
        sgl_obj_set_pos(items[i],i%25*26,i/25*26);
        sgl_rect_set_color(items[i],sgl_rgb(88,124,34));
        sgl_rect_set_alpha(items[i],140);
    }
    sgl_screen_load(page);
    advance(50);
    for(int j=0;j<1100;j++){
        for(int k=0;k<3;k++)sgl_obj_set_pos_x(items[k*115],(j+k)%45);
        advance(10);
        if(j>=100)printf("%llu\n",dt*1000000000ULL/freq.QuadPart);
    }
    for(int j=0;j<100;j++){
        for(int k=0;k<(j%5==0?25:3);k++)sgl_obj_set_pos(items[k],(j+k)%30,(j*2+k)%32);
        if(j%3==0)sgl_obj_set_hidden(items[5]);
        if(j%3==1)sgl_obj_set_visible(items[5]);
        if(j%10==0)sgl_obj_set_destroyed(items[299-j/10]);
        advance(10);
        memcpy(ref,frame,sizeof(frame));
        sgl_obj_set_dirty(page);
        advance(10);
        if(memcmp(ref,frame,sizeof(frame))) {fprintf(stderr,"pixel difference frame %d\n",j);return 7;}
    }
    return 0;
    ui_init();''')
    (lab/'probe.c').write_text(host,encoding='utf8')
    subprocess.run(['gcc','-O2','-DSGL_STUDIO_PREVIEW=1','-DCONFIG_SGL_FOCUSED_WIDTH=2','-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)','-Iwin','-Iengine','-I'+str(src),'-I'+str(src/'include'),'probe.c','probe_core.c','engine/ui.c','win/libengine.a','-o','probe.exe'],cwd=lab,check=True)
    data=list(map(int,subprocess.check_output([lab/'probe.exe'],cwd=lab).splitlines()))
    assert len(data)==1000
    result={'collect_p95_ns':sorted(data)[949],'pixel_checks':100}
    for tag in ['Charge','Spinner','Menu','DigitalClock']:
        rows=[]
        for _ in range(7):
            lines=subprocess.check_output([lab/tag/'test.exe'],input=b'profile-deep\ntick 5000\nprofile\nquit\n').splitlines()
            row=json.loads(lines[3][3:])
            rows.append([row['frames'],row['pixels'],row['cpuUs'],sum(x['us'] for x in row['hotspots'])])
        result[tag]=dict(zip(['frames','pixels','total_us','draw_us'],map(statistics.median,zip(*rows))))
    return result

for folder in sys.argv[1:]:
    print(json.dumps(run(Path(folder))),flush=True)

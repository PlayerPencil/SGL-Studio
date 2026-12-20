"""Measure 200 page touches and 100 switch clicks in the generated native Helio UI."""
import sys,subprocess,statistics,json
from pathlib import Path
repo=Path(__file__).resolve().parents[1]
lib=repo/'tests/build/profile/win'
src=repo/'third_party/sgl/source'
for arg in sys.argv[1:]:
    d=Path(arg).resolve()
    view=(repo/'native/preview.c').read_text(encoding='utf8')
    view=view.replace('    puts("READY");',r'''
    LARGE_INTEGER f;
    QueryPerformanceFrequency(&f);
    for(int mode=0;mode<3;++mode) {
        execute(mode==0?"profile-off":mode==1?"profile-frames":"profile-deep");
        for(int i=0;i<200;i++) {
            int target=(i+1)%5, x=92+target*154;
            uint64_t t=counter();
            preview_touch(x,442,true);
            advance(40);
            if(ui_current!=target){fprintf(stderr,"miss at %d current=%d\n",i,ui_current);return 7;}
            printf("%d nav %llu\n",mode,(counter()-t)*1000000/f.QuadPart);
            preview_touch(x+3,444,false);
            advance(120);
        }
        ui_preview_screen("alerts"); advance(120);
        for(int i=0;i<100;i++) {
            bool before=ui_get_fault();
            uint64_t t=counter();
            preview_touch(465,359,true); advance(i==0?1000:60);
            preview_touch(466,361,false); advance(100);
            if(ui_get_fault()==before){fprintf(stderr,"switch miss at %d\n",i);return 8;}
            printf("%d toggle %llu\n",mode,(counter()-t)*1000000/f.QuadPart);
        }
        ui_preview_screen("home"); advance(200);
        printf("%d heap %u\n",mode,(unsigned)sgl_mm_get_monitor().used_size);
    }
    return 0;
    puts("READY");''')
    (d/'run.c').write_text('#include "ui.c"\n'+view,encoding='utf8')
    subprocess.run(['gcc','-O2','-DSGL_STUDIO_PREVIEW=1','-DCONFIG_SGL_FOCUSED_WIDTH=2','-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)','-I'+str(lib),'-I'+str(src),'-I'+str(src/'include'),'run.c','assets.c',lib/'libengine.a','-o','run.exe'],cwd=d,check=True)
    data=subprocess.check_output([d/'run.exe'],cwd=d,text=True).splitlines()
    (d/'results.txt').write_text('\n'.join(data))
    for m in range(3):
        print(d.name,m,{k:sorted([int(x.split()[2]) for x in data if x.startswith(f'{m} {k} ')])[index] for k,index in [('nav',189),('toggle',94),('heap',0)]})

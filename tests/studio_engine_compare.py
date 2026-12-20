"""Compare two profile_widgets builds with visually identical repeated and alternating writes."""
from pathlib import Path
import argparse, csv, json, os, statistics, subprocess, tempfile
from concurrent.futures import ThreadPoolExecutor

repo=Path(__file__).resolve().parents[1]
args=argparse.ArgumentParser(description=__doc__)
args.add_argument("enhanced",type=Path,help="Separate tree with engine staged as third_party/sgl")
args.add_argument("output",type=Path)
args.add_argument("--detail",type=Path,help="Write all paired trials, including submitted pixels")
args.add_argument("--pixels",type=Path,help="Compare submitted areas and changed display pixels")
options=args.parse_args()
trees=[repo,options.enhanced.resolve()]
tags="Label Button Switch Slider Progress Gauge Chart Battery Table Keyboard Menu Image".split()
special={"Slider":"sgl_slider_set_value(obj,v)","Progress":"sgl_progress_set_value(obj,v)",
         "Battery":"sgl_battery_set_level(obj,v)",
         "Chart":"sgl_obj_set_size(obj,200+v,124)","Image":"sgl_img_set_alpha(obj,v)"}
probe=r"""
    advance(500);
    sgl_obj_t *obj=sgl_obj_get_child(sgl_system.fbdev.active);
    if (!obj) return 5;
    LARGE_INTEGER freq;
    QueryPerformanceFrequency(&freq);
    FILE *fp=fopen("frames.bin","wb");
    if (!fp) return 6;
    for(int phase=0;phase<2;phase++){
        memset(&perf,0,sizeof(perf));
        perf.frequency=freq.QuadPart;
        perf.mode=1;
        for(int i=0;i<100;i++){
            int v=phase && !(i&1)?85:48;
            /*WRITE*/;
            advance(10);
            if((i==0 || i==99) && fwrite(frame,sizeof(frame),1,fp)!=1)return 7;
        }
        profile_report();
    }
    /*EXAMPLE*/
    return fclose(fp)!=0;
}
"""
example=r"""
    sgl_obj_set_pos(obj,0,0);
    sgl_obj_set_size(obj,400,20);
    sgl_progress_set_fill_gap(obj,1);
    sgl_progress_set_radius(obj,0);
    sgl_progress_set_border_width(obj,0);
    sgl_progress_set_value(obj,50);
    advance(10);
    if(fwrite(frame,sizeof(frame),1,fp)!=1)return 7;
    memset(&perf,0,sizeof(perf));
    perf.frequency=freq.QuadPart;
    perf.mode=1;
    sgl_progress_set_value(obj,51);
    advance(10);
    if(fwrite(frame,sizeof(frame),1,fp)!=1)return 7;
    printf("EXAMPLE %llu\n",(unsigned long long)perf.pixels);
    if(getenv("SGL_VERIFY_STRIP")){
        static uint32_t saved[UI_HEIGHT][UI_WIDTH];
        for(int variant=0;variant<5;variant++){
            sgl_obj_set_pos(obj,variant==2?-24:17,21);
            sgl_obj_set_size(obj,variant==1?19:400,20);
            sgl_progress_set_fill_gap(obj,variant==3?4:1);
            sgl_progress_set_radius(obj,variant==4?6:0);
            sgl_progress_set_border_width(obj,variant==4?1:0);
            sgl_progress_set_fill_alpha(obj,variant==3?121:255);
            advance(10);
            for(int step=0;step<=200;step++){
                int v=step>100?200-step:step;
                if(step%17==0)sgl_progress_set_value(obj,100-v);
                sgl_progress_set_value(obj,v);
                advance(10);
                memcpy(saved,frame,sizeof(frame));
                sgl_obj_set_dirty(sgl_screen_act());
                advance(10);
                if(memcmp(saved,frame,sizeof(frame))){
                    fprintf(stderr,"progress mismatch variant=%d step=%d\n",variant,step);
                    return 9;
                }
            }
        }
    }
"""
costs=[]
for tree in trees:
    with (tree/"tests/build/profile/cost.csv").open(encoding="utf-8-sig") as f:
        r=csv.reader(f)
        next(r)
        costs.append({k:list(map(int,v)) for k,*v in r})

def build(src):
    i,tag=src
    tree=trees[i]
    lib=tree/"tests/build/profile"
    engine=tree/"third_party/sgl/source"
    directory=tmp/f"{tag}{i}"
    directory.mkdir()
    obj=lib/tag
    host=(repo/"native/preview.c").read_text(encoding="utf8")
    code=host[:host.rindex("    if (!ui_is_ready()) return 1;")]+ "    if (!ui_is_ready()) return 1;\n"
    code+=probe.replace("/*WRITE*/",special.get(tag,f"sgl_{tag.lower()}_set_alpha(obj,v)"))
    code=code.replace("/*EXAMPLE*/",example if tag=="Progress" and options.pixels else "")
    (directory/"probe.c").write_text(code,encoding="utf8")
    subprocess.run(["gcc","-O2","-DSGL_STUDIO_PREVIEW=1","-DCONFIG_SGL_FOCUSED_WIDTH=2",
        "-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)","-I"+str(lib/"win"),"-I"+str(obj),
        "-I"+str(engine),"-I"+str(engine/"include"),"probe.c",obj/"ui.c",obj/"assets.c",
        lib/"win/libengine.a","-o","probe.exe"],cwd=directory,check=True)

rows=[]
trials=[]
pixel_rows=[]
with tempfile.TemporaryDirectory() as path:
    tmp=Path(path)
    with ThreadPoolExecutor(4) as pool:
        list(pool.map(build,[(i,t) for t in tags for i in range(2)]))
    for tag in tags:
        samples=[[],[]]
        demo=[[],[]]
        for trial in range(7):
            for i in ([0,1] if trial%2==0 else [1,0]):
                d=tmp/f"{tag}{i}"
                lines=subprocess.check_output([d/"probe.exe"],cwd=d,text=True,timeout=20).splitlines()
                demo[i].extend(int(line.split()[1]) for line in lines if line.startswith("EXAMPLE "))
                samples[i].append([json.loads(line[3:]) for line in lines if line.startswith("OK {")])
        if tag=="Progress" and options.pixels:
            d=tmp/"Progress1"
            subprocess.run([d/"probe.exe"],cwd=d,env=dict(os.environ,SGL_VERIFY_STRIP="1"),
                           timeout=60,stdout=subprocess.DEVNULL,check=True)
        assert (tmp/f"{tag}0/frames.bin").read_bytes()==(tmp/f"{tag}1/frames.bin").read_bytes(),tag
        for trial,(before,after) in enumerate(zip(*samples),1):
            if len(before)!=2 or len(after)!=2:
                raise ValueError(f"{tag}: missing profile phase")
            for phase,(left,right) in enumerate(zip(before,after)):
                trials.append([tag,trial,["repeat","alternate"][phase],
                               *[v[k] for k in ("frames","pixels","cpuUs") for v in (left,right)]])
        if options.pixels:
            data=memoryview((tmp/f"{tag}0/frames.bin").read_bytes()).cast("I")
            n=800*480
            def changed(a,b):
                return sum(x!=y for x,y in zip(data[a*n:(a+1)*n],data[b*n:(b+1)*n]))
            pixels=[statistics.median(x[1]["pixels"] for x in series)/100 for series in samples]
            pixel_rows.append([tag,"48->85",*pixels,changed(1,2)])
            if tag=="Progress":
                assert len(data)==6*n and all(len(d)==7 and len(set(d))==1 for d in demo)
                pixel_rows.append([tag,"400x20 50->51",demo[0][0],demo[1][0],changed(4,5)])
        row=[tag]
        for key in [0,1,4]:
            row.extend(c[tag][key] for c in costs)
        for phase,key in [(0,"frames"),(0,"cpuUs"),(1,"cpuUs")]:
            row.extend(statistics.median(s[phase][key] for s in series) for series in samples)
        print(row,flush=True)
        rows.append(row)
with options.output.open("w",encoding="utf-8-sig",newline="") as f:
    out=csv.writer(f)
    out.writerow(["Widget"]+[name+"_"+build for name in ["Flash_B","staticRam_B","heapDelta_B","repeatFrames","repeatUs","changeUs"] for build in ["before","after"]])
    out.writerows(rows)

if options.detail:
    with options.detail.open("w",encoding="utf-8-sig",newline="") as f:
        out=csv.writer(f)
        out.writerow(["Widget","Trial","Phase"]+[name+"_"+v for name in ("Frames","Pixels","StepUs") for v in ("official","studio")])
        out.writerows(trials)

if options.pixels:
    with options.pixels.open("w",encoding="utf-8-sig",newline="") as f:
        out=csv.writer(f)
        out.writerow(["Widget","Input","MeanSubmitted_official","MeanSubmitted_studio","ChangedPixels_firstTransition"])
        out.writerows(pixel_rows)

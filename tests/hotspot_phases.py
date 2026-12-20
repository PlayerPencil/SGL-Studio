"""Benchmark WidgetGallery's four animation controls in separate startup, idle and active intervals.
Pass an enhanced tree previously built with profile_widgets.py and a separate output directory.
The probe runs freshly compiled C against each tree's prebuilt Win64 SGL archive.
"""
import argparse
import os
import sys
import json
import math
from pathlib import Path
import statistics
import subprocess
import tempfile

repo=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument("enhanced",type=Path)
parser.add_argument("results",type=Path)
parser.add_argument("--repeats",type=int,default=7)
args=parser.parse_args()
if args.repeats<3:parser.error("use at least three repetitions")
work=args.results.resolve()
work.mkdir(parents=True,exist_ok=True)
phases={"startup":50,"idle":500,"active":500}
tags={
    "Charge":("sgl_charge_set_animated(widget,false);","sgl_charge_set_animated(widget,true);",
              "if(i%100==0)ui_set_power((i/100)%2 ? 72 : 45);"),
    "Spinner":("sgl_spinner_stop(widget);","sgl_spinner_start(widget);",""),
    "Menu":("","",r"""
        static const sgl_menu_item_t choices[]={{.text="Profile"},{.text="Network"},{.text="System"}};
        static const sgl_menu_def_t sub={.title="Details",.items=choices,.item_num=3};
        if(i%100==0)sgl_menu_push(widget,&sub);
        if(i%100==50)sgl_menu_pop(widget);
        if(i%50==49 && sgl_menu_get_depth(widget)!=(i%100==49 ? 2 : 1))return 8;
    """),
    "DigitalClock":("","","if(i%100==0)sgl_digitalclock_set_time(widget,10,12,(uint8_t)(36+i/100));"),
}
probe=r"""
    LARGE_INTEGER rate;
    QueryPerformanceFrequency(&rate);
    sgl_obj_t *widget=NULL;
    for(int phase=0;phase<3;phase++){
        if(phase==1){
            /*STOP*/
            advance(500);
        }
        if(phase==2){ /*START*/ }
        memset(&perf,0,sizeof(perf));
        perf.frequency=rate.QuadPart;
        perf.mode=2;
        if(!phase){
            ui_init();
            if(!ui_is_ready())return 7;
            widget=sgl_obj_get_child(sgl_system.fbdev.active);
            if(!widget || !ui_profile_name(widget))return 9;
        }
        for(int i=0;i<(phase?500:50);i++){
            uint64_t previous=perf.hot[0].ticks,prev_pixels=perf.pixels;
            if(phase==2){ /*STEP*/ }
            advance(10);
            /*CHECKPOINT*/
            if(perf.n>1)return 10;
            if(perf.pixels!=prev_pixels)
                printf("F %llu %llu\n",(perf.hot[0].ticks-previous)*1000000000ull/perf.frequency,perf.pixels-prev_pixels);
        }
        profile_report();
    }
    /*TOUCH*/
    return 0;
"""

def compile_probe(tree,tag,directory):
    lab=tree/"tests/build/profile"
    host=(repo/"native/preview.c").read_text(encoding="utf8")
    src=tree/"third_party/sgl/source"
    stop,start,step=tags[tag]
    code=probe.replace("/*STOP*/",stop).replace("/*START*/",start).replace("/*STEP*/",step)
    extra=[]
    if tag=="Menu":
        # Compare the initial menu and all ten settled frames, plus a simulated touch.
        code=code.replace("/*CHECKPOINT*/",r"""
            if((phase==0 || phase==2) && i%50==25){
                if(((sgl_menu_t *)widget)->slide_ofs!=0 || ((sgl_menu_t *)widget)->anim_dir!=SGL_MENU_ANIM_NONE)return 11;
            }
            if(getenv("TEST_SNAPSHOTS") && (phase==0 || phase==2) && i%50==49){
                FILE *snap=fopen("settled.bin",phase?"ab":"wb");
                if(!snap || fwrite(frame,sizeof(frame),1,snap)!=1 || fclose(snap))return 12;
            }
        """).replace("/*TOUCH*/",r"""
            preview_touch(550,204,true);advance(60);preview_touch(550,204,false);advance(100);
            if(((sgl_menu_t *)widget)->stack[0].selected!=1)return 13;
            if(!getenv("TEST_SNAPSHOTS"))return 0;
            FILE *snap=fopen("settled.bin","ab");
            if(!snap||fwrite(frame,sizeof(frame),1,snap)!=1||fclose(snap))return 14;
        """)
    if tag=="Charge":
        code=code.replace("/*CHECKPOINT*/",'printf("L %u\\n",(unsigned)((sgl_charge_t *)widget)->disp_level);')
    if tag=="Spinner":
        code=code.replace("/*CHECKPOINT*/","if(((sgl_spinner_t *)widget)->radius_in!=25 || ((sgl_spinner_t *)widget)->radius_out!=33)return 15;")
    if tree!=repo and tag in ("Menu","Charge"):
        # Rebuild only the modified widgets, preserving the prebuilt engine flags.
        src=directory/"overlay/source"
        if not src.exists():subprocess.run([sys.executable,str(repo/"tools/enhance.py"),str(src.parent),"--queue","--ambient-ms","40"],check=True)
        module=src/f"widgets/{tag.lower()}/sgl_{tag.lower()}.c"
        extra=[str(directory/f"{tag}.o")]
        subprocess.run(["gcc","-O3","-DNDEBUG","-std=gnu99","-DCONFIG_SGL_FOCUSED_WIDTH=2",
            "-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)","-I"+str(lab/"win"),
            "-I"+str(src),"-I"+str(src/"include"),"-c",str(module),"-o",*extra],cwd=directory,check=True)
        subprocess.run(["arm-none-eabi-gcc","-mcpu=cortex-m3","-mthumb","-Os","-ffunction-sections",
            "-fdata-sections","-nostartfiles","--specs=nosys.specs","-Wl,--gc-sections","-I"+str(lab/"engine/integration"),
            "-I"+str(src),"-I"+str(src/"include"),"-T",str(repo/"tools/link-test.ld"),str(lab/tag/"ui.c"),
            str(lab/tag/"assets.c"),str(module),str(lab/"engine.a"),"-lm","-o",f"{tag}.elf"],cwd=directory,check=True)
    marker="    ui_init();"
    assert host.count(marker)==1
    (directory/"probe.c").write_text(host.replace(marker,code),encoding="utf8")
    exe=directory/"probe.exe"
    subprocess.run(["gcc","-O2","-DSGL_STUDIO_PREVIEW=1","-DCONFIG_SGL_FOCUSED_WIDTH=2",
        "-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)","-I"+str(lab/"win"),"-I"+str(lab/tag),
        "-I"+str(src),"-I"+str(src/"include"),str(directory/"probe.c"),str(lab/tag/"ui.c"),
        str(lab/tag/"assets.c"),*extra,str(lab/"win/libengine.a"),"-o",str(exe)],cwd=directory,check=True)
    return exe

def collect(exe):
    out={}
    per_frame=[]
    levels=[]
    for line in subprocess.check_output([str(exe)],cwd=exe.parent,text=True,timeout=30).splitlines():
        if line.startswith("L "):levels.append(int(line.split()[1]))
        if line.startswith("F "):
            per_frame.append(int(line.split()[1]))
        elif line.startswith("OK {"):
            data=json.loads(line[3:])
            name=list(phases)[len(out)]
            assert data["timeMs"]==phases[name]*10 and data["frames"]==len(per_frame)
            if name=="idle":assert not data["blocks"] and not per_frame and not data["hotspots"],data
            else:assert data["frames"] and data["hotspots"],data
            n=len(per_frame)
            out[name]={"frames":n,"blocks":data["blocks"],"pixels":data["pixels"],"heap_B":data["heap"],
                       "task_us":data["cpuUs"],"draw_us":round(sum(per_frame)/1000,3),
                       "mean_frame_us":round(sum(per_frame)/1000/n,3) if n else None,
                       "p95_frame_us":sorted(per_frame)[math.ceil(0.95*n)-1]/1000 if n else None}
            per_frame=[]
    if levels:(exe.parent/"level.bin").write_bytes(bytes(levels))
    assert len(out)==3
    return out

def size(tree,tag,directory):
    elf=directory/f"{tag}.elf" if tag in ("Menu","Charge") and tree!=repo else tree/"tests/build/profile"/tag/"test.elf"
    text,data,bss=map(int,subprocess.check_output(["arm-none-eabi-size",str(elf)],text=True).splitlines()[-1].split()[:3])
    return text+data,data+bss

def run(tree,tag,d):
    exe=compile_probe(tree,tag,d)
    flash,ram=size(tree,tag,d)
    base_flash,base_ram=size(tree,"empty",d)
    if tag=="Menu":
        subprocess.run([str(exe)],env={**os.environ,"TEST_SNAPSHOTS":"1"},cwd=d,check=True,stdout=subprocess.DEVNULL)
    samples=[collect(exe) for _ in range(args.repeats)]
    medians={}
    for phase in phases:
        medians[phase]={k:statistics.median(s[phase][k] for s in samples) if v is not None else None
                        for k,v in samples[0][phase].items()}
    return {"flash_B":flash,"ram_B":ram,"extra_flash_B":flash-base_flash,"extra_ram_B":ram-base_ram,
            **medians,"samples":samples}

results={}
with tempfile.TemporaryDirectory(dir=work) as tmp:
    for tag in tags:
        results[tag]={}
        for variant,tree in (("baseline",repo),("enhanced",args.enhanced.resolve())):
            result=run(tree,tag,Path(tmp))
            if tag=="Charge":
                levels=(Path(tmp)/"level.bin").read_bytes()
                if variant=="baseline":ref_levels=levels
                else:assert len(levels)==1050 and levels==ref_levels
            if tag=="Menu":
                snap=(Path(tmp)/"settled.bin").read_bytes()
                if variant=="baseline":reference=snap
                else:assert len(snap)==12*800*480*4 and snap==reference
            results[tag][variant]=result
            print(tag,variant,json.dumps({k:v for k,v in result.items() if k!="samples"}),flush=True)
ranking=sorted(tags,key=lambda tag:results[tag]["baseline"]["active"]["draw_us"],reverse=True)
print("Active ranking",ranking,flush=True)
for tag in ranking:
    gain=100*(1-results[tag]["enhanced"]["active"]["draw_us"]/results[tag]["baseline"]["active"]["draw_us"])
    print(tag,round(gain,2),"%",flush=True)
(work/"phases.json").write_text(json.dumps(results,indent=2),encoding="utf8")
for tag in ranking[:2]:
    a,b=results[tag]["baseline"]["active"],results[tag]["enhanced"]["active"]
    if not any(b[key]<=0.8*a[key] for key in ("draw_us","p95_frame_us")):
        raise SystemExit(f"{tag}: active draw time and p95 both missed the 20% target")


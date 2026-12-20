"""Pair two profile_widgets builds. Run the same generated UI on both staged kernels."""
import os, csv, hashlib, json, statistics, subprocess, sys, tempfile
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor

repo=Path(__file__).resolve().parents[1]
trees=[Path(x).resolve() for x in sys.argv[1:3]]
output=Path(sys.argv[3])
output.mkdir(parents=True,exist_ok=True)
tags=[s.split()[1] for s in (repo/"docs/WidgetLibrary.md").read_text(encoding="utf8").split("## 常用控件")[1].split("## 兼容控件")[0].splitlines() if s.startswith("| ")][1:]
assert len(tags)==44
if os.environ.get("SGL_BENCH_ONLY"):
    selected=os.environ["SGL_BENCH_ONLY"].split(",")
    assert set(selected)<=set(tags)
    tags=selected
rounds=int(os.environ.get("SGL_BENCH_PAIRS","7"))
probe=r"""
    advance(500);
    sgl_obj_t *obj=sgl_obj_get_child(sgl_system.fbdev.active);
    while(obj && !ui_profile_name(obj)) obj=sgl_obj_get_next_sibling(obj);
    if(!obj)return 5;
    LARGE_INTEGER hz;
    QueryPerformanceFrequency(&hz);
    FILE *fp=fopen("frames.bin","wb");
    if(!fp)return 6;
    for(int phase=0;phase<PHASES;phase++){
        memset(&perf,0,sizeof(perf));
        perf.frequency=hz.QuadPart;
        perf.mode=1;
        for(int i=0;i<100;i++){
            if(phase==0)sgl_obj_set_dirty(obj);
            else if(phase==1){
                sgl_area_t a=obj->area;
                int height=a.y2-a.y1+1;
                if(height>8){
                    a.y1+=(i*7)%(height-7);
                    a.y2=a.y1+7;
                }
                sgl_update_area(&a);
            }
            else { UPDATE; }
            advance(10);
            if((i==0||i==49||i==99)&&fwrite(frame,sizeof(frame),1,fp)!=1)return 7;
        }
        profile_report();
    }
    return fclose(fp)!=0;
}
"""
updates={"Chart":"ui_set_power(50+(i&1)*(phase==3?6:1))","Slider":"sgl_slider_set_value(obj,50+(i&1)*(phase==3?6:1))","Progress":"sgl_progress_set_value(obj,50+(i&1)*(phase==3?6:1))","Battery":"sgl_battery_set_level(obj,50+(i&1)*(phase==3?6:1))"}
costs=[]
for tree in trees:
    with (tree/"tests/build/profile/cost.csv").open(encoding="utf-8-sig") as f:
        rows=csv.reader(f)
        next(rows)
        costs.append({k:list(map(int,v)) for k,*v in rows})

heap_only="--heap" in sys.argv
monitor=r"""
static size_t peak;
extern void *__real_sgl_malloc(size_t);
extern void *__real_sgl_realloc(void *,size_t);
/**
 * @brief Record allocator use after a public heap request.
 * @details Only compiled for the separate allocation probe, outside timing runs.
 * @param ptr Result of the original allocator.
 * @return The unmodified pointer.
 * @note Updates the process-local peak on the GUI thread.
 */
static void *sample_alloc(void *ptr) {
    size_t used=sgl_mm_get_monitor().used_size;
    if(used>peak)peak=used;
    return ptr;
}
/**
 * @brief Intercept allocations for the host test.
 * @details Forward a single allocation to the original SGL heap.
 * @param n Requested bytes.
 * @return Allocated block or NULL.
 * @note Writes the local high-water mark.
 */
void *__wrap_sgl_malloc(size_t n){return sample_alloc(__real_sgl_malloc(n));}
/**
 * @brief Intercept reallocations in the same test.
 * @details Record use after the allocator returns.
 * @param ptr Existing allocation or NULL.
 * @param n Requested bytes.
 * @return Replacement block or NULL.
 * @note Writes the local high-water mark.
 */
void *__wrap_sgl_realloc(void *ptr,size_t n){return sample_alloc(__real_sgl_realloc(ptr,n));}
"""
def build(pair):
    tag,i=pair
    root=trees[i]
    lib=root/"tests/build/profile"
    src=root/"third_party/sgl/source"
    obj=lib/tag
    for f in ("ui.c","assets.c"):
        assert (obj/f).read_bytes()==(trees[0]/"tests/build/profile"/tag/f).read_bytes(),tag
    d=tmp/f"{tag}{i}"
    d.mkdir()
    host=(repo/"native/preview.c").read_text(encoding="utf8")
    start=host.index("    syncing = getenv(")
    code=host[:start]+probe.replace("PHASES","4" if tag in updates else "2").replace("UPDATE",updates.get(tag,""))
    if heap_only:
        code=code.replace("int main(void)",monitor+"int main(void)").replace("return fclose(fp)",'printf("PEAK %zu\\n",peak);return fclose(fp)')
    (d/"probe.c").write_text(code,encoding="utf8")
    subprocess.run(["gcc","-O2","-DSGL_STUDIO_PREVIEW=1","-DCONFIG_SGL_FOCUSED_WIDTH=2",
        "-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)",*[f"-I{x}" for x in (lib/"win",obj,src,src/"include")],
        "probe.c",obj/"ui.c",obj/"assets.c",lib/"win/libengine.a",*(["-Wl,--wrap=sgl_malloc,--wrap=sgl_realloc"] if heap_only else []),"-o","probe.exe"],cwd=d,check=True)

def digest(path):
    return hashlib.sha256(path.read_bytes()).digest()
if heap_only:
    def peak(pair):
        build(pair)
        tag,i=pair
        d=tmp/f"{tag}{i}"
        lines=subprocess.check_output([d/"probe.exe"],cwd=d,text=True,timeout=30).splitlines()
        return int(next(line.split()[1] for line in lines if line.startswith("PEAK ")))
    with tempfile.TemporaryDirectory() as path, ThreadPoolExecutor(4) as pool:
        tmp=Path(path)
        peaks=list(pool.map(peak,[(t,i) for t in tags for i in range(2)]))
    with (output/"Widget44Heap.csv").open("w",newline="",encoding="utf-8-sig") as file:
        writer=csv.writer(file)
        writer.writerow(["控件","Win64前堆高水位B","Win64后堆高水位B"])
        writer.writerows(zip(tags,peaks[::2],peaks[1::2]))
    sys.exit(0)

with tempfile.TemporaryDirectory() as path, (output/"Widget44.csv").open("w",newline="",encoding="utf-8-sig") as out, (output/"Widget44Trials.csv").open("w",newline="",encoding="utf-8-sig") as raw:
    tmp=Path(path)
    with ThreadPoolExecutor(4) as pool:
        list(pool.map(build,[(t,i) for t in tags for i in range(2)]))
    report=csv.writer(out)
    detail=csv.writer(raw)
    report.writerow(["控件","场景","前us","后us","耗时变化%","前提交像素","后提交像素","前Flash","后Flash","前静态RAM","后静态RAM","前堆增量","后堆增量","采样帧一致"])
    detail.writerow(["控件","轮次","内核","场景","耗时us","提交像素","提交帧数","堆B"])
    for tag in tags:
        data=[[],[]]
        dirs=[tmp/f"{tag}{i}" for i in (0,1)]
        match=True
        for trial in range(rounds):
            for i in ([0,1] if trial%2==0 else [1,0]):
                d=dirs[i]
                lines=subprocess.check_output([d/"probe.exe"],cwd=d,text=True,timeout=20).splitlines()
                samples=[json.loads(line[3:]) for line in lines if line.startswith("OK {")]
                assert len(samples)==2+2*(tag in updates),tag
                data[i].append(samples)
                for phase,s in enumerate(samples):
                    detail.writerow([tag,trial+1,i,phase,s["cpuUs"],s["pixels"],s["frames"],s["heap"]])
            if trial==0 or trial==rounds-1:
                match &= digest(dirs[0]/"frames.bin")==digest(dirs[1]/"frames.bin")
        for phase,name in enumerate(["整控件","8行分片","50↔51","50↔56"][:len(samples)]):
            a,b,x,y=[statistics.median(r[phase][key] for r in group) for key in ["cpuUs","pixels"] for group in data]
            report.writerow([tag,name,a,b,round(100*(b-a)/a,1) if a else "",x,y,*[v[tag][j] for j in (0,1,4) for v in costs],match])
        print(tag,match,flush=True)

"""Link each WidgetGallery specimen against one engine and measure native heap and framebuffer activity."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import csv, sys, subprocess, copy, shutil, xml.etree.ElementTree as ET

repo = Path(__file__).resolve().parents[1]
run = repo / "tests/build/profile"
src = repo / "third_party/sgl/source"
cli = Path(sys.argv[1]).resolve()
run.mkdir(exist_ok=True, parents=True)
sample = repo / "samples/WidgetGallery"
shutil.copyfile(sample / "mark.png",run / "mark.png")
xml = ET.parse(sample / "project.xml").getroot()
items = {}
for widget in xml.findall(".//Screen//*[@width]"):
    items.setdefault(widget.tag,widget)
assert len(items)==69
def command(*args,stdin="",cwd=run):
    r=subprocess.run(list(map(str,args)),input=stdin,text=True,encoding="utf8",errors="replace",stdout=subprocess.PIPE,stderr=subprocess.STDOUT,cwd=cwd,timeout=120)
    if r.returncode:
        raise RuntimeError(str(args[:3])+" "+str(cwd)+" "+r.stdout[-1400:])
    return r.stdout

def generate(tag):
    d=run/tag
    d.mkdir(exist_ok=True)
    root=ET.Element("Project",name="Cost")
    ET.SubElement(root,"Display",width="800",height="480",heap="16384")
    for key in ("Images","Variables"):
        root.append(copy.deepcopy(xml.find(key)))
    for img in root.find("Images"):
        img.set("src","../mark.png")
    screen=ET.SubElement(ET.SubElement(root,"Screens",startup="home"),"Screen",id="home",bg="#0C1728")
    if tag=="engine":
        for font in ("consolas14","consolas23","consolas24","consolas32","song23"):
            ET.SubElement(screen,"Label",id=font+"sample",font=font,text="0")
    elif tag!="empty":
        obj=copy.deepcopy(items[tag])
        for child in list(obj):obj.remove(child)
        obj.attrib.pop("target",None)
        screen.append(obj)
    ET.ElementTree(root).write(d/"project.xml",encoding="utf-8")
    command(cli,"generate",d/"project.xml","--output",d,cwd=d)
    return d

engine=generate("engine")
command("pwsh","-NoProfile","-File",repo/"native/build.ps1","-Generated",engine,"-BuildDir",run/"win")
command("pwsh","-NoProfile","-File",repo/"tools/test-arm.ps1","-Generated",engine,"-BuildDir",run/"arm")
arm=run/"arm/libsgl_studio_ui.a"
lib=run/"engine.a"
shutil.copyfile(arm,lib)
command("arm-none-eabi-ar","d",lib,"ui.c.obj","assets.c.obj")
incs=["-I"+str(src),"-I"+str(src/"include")]
pc=["gcc","-O2","-DSGL_STUDIO_PREVIEW=1","-DCONFIG_SGL_FOCUSED_WIDTH=2","-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)","-I"+str(run/"win"),*incs]
command(*pc,"-I"+str(engine),"-c",repo/"native/preview.c","-o","host.o")

def measure(tag):
    d=generate(tag)
    files=["ui.c","assets.c"]
    command(*pc,*files,run/"host.o",run/"win/libengine.a","-o","test.exe",cwd=d)
    r=command(d/"test.exe",cwd=d,stdin="stats\ntick 500\nstats\nframe frame.bmp\nquit\n")
    assert r.startswith("READY") and "ERR" not in r and (d/"frame.bmp").stat().st_size==800*480*4+54,(tag,r)
    startup,after=[[int(n) for n in row.split()[1:]] for row in r.splitlines()[1:4:2]]
    command("arm-none-eabi-gcc","-mcpu=cortex-m3","-mthumb","-Os","-ffunction-sections","-fdata-sections","-nostartfiles","--specs=nosys.specs","-Wl,--gc-sections","-I"+str(engine/"integration"),*incs,"-T",repo/"tools/link-test.ld",*files,lib,"-lm","-o","test.elf",cwd=d)
    text,data,bss=map(int,command("arm-none-eabi-size","test.elf",cwd=d).splitlines()[-1].split()[:3])
    return tag,text+data,data+bss,max(startup[0],after[0]),after[1],after[2]

baseline=measure("empty")
print("baseline",baseline,flush=True)
with ThreadPoolExecutor(4) as pool:
    rows=list(pool.map(measure,sorted(items)))
with (run/"cost.csv").open("w",encoding="utf-8-sig",newline="") as f:
    out=csv.writer(f)
    out.writerow(["控件","单控件工程Flash_B","单控件工程RAM_B","相对空页Flash增量_B","相对空页RAM增量_B","Win64两个采样点最大堆增量_B","500ms刷新块数","500ms刷新像素数"])
    for row in [baseline,*rows]:
        out.writerow([*row[:3],*[row[i]-baseline[i] for i in range(1,4)],*row[4:]])
print("PASS",len(rows),"native frames + Cortex-M3 links",run/"cost.csv")

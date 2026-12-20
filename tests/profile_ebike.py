"""Migrate the separate EBike sample into a clean output folder and compare native frames.
Requires Python 3 + Pillow, GCC, CMake and Ninja. Does not patch generated C or the source project.
"""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import xml.etree.ElementTree as ET
from PIL import Image, ImageChops

root=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument("cli",type=Path)
parser.add_argument("ebike",type=Path)
parser.add_argument("work",type=Path)
parser.add_argument("--board",action="store_true",help="Migrate a single board XML folder, preserving image codecs and skipping desktop tests.")
args=parser.parse_args()
work=args.work.resolve()
work.mkdir(parents=True,exist_ok=True)
if args.ebike.resolve() in [work,*work.parents] or work in args.ebike.resolve().parents:
    raise ValueError("Use a separate work directory")
cli=args.cli.resolve()


def build(project,case):
    folder=work/case
    out=folder/"out"
    build=folder/"build"
    subprocess.run([str(cli),"generate",str(project),"--output",str(out)],check=True)
    subprocess.run(["cmake","-S",str(root/"native"),"-B",str(build),"-G","Ninja",f"-DGENERATED={out}",
                    "-DCMAKE_BUILD_TYPE=Release","-DCMAKE_C_COMPILER=gcc"],check=True,stdout=subprocess.DEVNULL)
    subprocess.run(["cmake","--build",str(build),"--parallel","4"],check=True,stdout=subprocess.DEVNULL)
    return build/"sgl_preview.exe"


def run(binary,commands):
    result=subprocess.run([str(binary)],input="\n".join(commands+["quit",""]),cwd=binary.parent,
                          env={**os.environ,"SGL_STUDIO_SYNC":"1"},capture_output=True,text=True,check=True)
    assert "READY" in result.stdout and "ERR" not in result.stdout,result.stdout
    return result.stdout


for size in (("",) if args.board else ("480","800")):
    source=args.ebike.resolve()/size
    folder=work/size
    folder.mkdir(exist_ok=True)
    project=folder/"project.xml"
    tree=ET.parse(source/"project.xml")
    for resource in tree.findall("./Images/Image")+tree.findall("./Fonts/Font"):
        path=resource.get("src")
        if path.startswith("system:"):
            continue
        src=(source/path).resolve()
        if not src.is_relative_to(source):
            raise ValueError(path)
        (folder/path).parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(src,folder/path)
        if not args.board and resource.get("id").startswith("scale"):
            resource.set("compression","delta")
    home=tree.find('./Screens/Screen[@id="home"]')
    left,right=[next(e for e in home.findall("Rect") if e.find(f'Image[@id="{key}0"]') is not None)
                for key in ("tensRoll","onesRoll")]
    gap=int(right.get("x"))-int(left.get("x"))-int(left.get("width"))
    width=int(left.get("width"))+int(right.get("width"))+gap
    num=ET.Element("NumericDisplay",id="speedReadout",x=left.get("x"),y=left.get("y"),width=str(width),
                   height=left.get("height"),gap=str(gap),digits="2",roll="tensRoll,onesRoll",
                   images=left.find("Image").get("images"))
    home.insert(list(home).index(left),num)
    home.remove(left)
    home.remove(right)
    ET.indent(tree)
    tree.write(project,encoding="utf-8",xml_declaration=True)
    if args.board:
        subprocess.run([str(cli),"generate",str(project),"--output",str(work/"generated")],check=True)
        original=source/"generated/assets.bin"
        if original.exists():
            assert original.read_bytes()==(work/"generated/assets.bin").read_bytes()
        raise SystemExit(0)
    new=build(project,size)
    old=build(source/"project.xml",size+"-reference")
    commands=["stats","profile-frames","frame initial.bmp"]
    index=0
    for start,target in ((9,10),(60,59),(0,90)):
        for step in range(26):
            ease=step*step*(75-2*step)*1000//15625
            tens=start//10*1000+(target//10-start//10)*ease
            ones=((start*1000+(target-start)*ease)%10000 if abs(target-start)<10
                  else start%10*1000+(target%10-start%10)*ease)
            speed=(start*1000+(target-start)*ease)//100
            commands += [f"set tensRoll {tens}", f"set onesRoll {ones}", f"set velocity {speed}",
                         "tick 40",f"frame frame{index}.bmp"]
            index+=1
    commands+=["stats","profile"]
    # Reuse the same engine/library and regenerate only the cache-enabled asset object.
    cached=new.parent/"cached.exe"
    sgl=root/"third_party/sgl/source"
    obj=new.parent/"CMakeFiles/sgl_preview.dir"
    ui_obj=next(obj.rglob("ui.c.obj"))
    subprocess.run(["gcc","-O3","-std=gnu99","-DSGL_STUDIO_PREVIEW=1","-DSGLS_IMAGE_CACHE_PIXELS=1024",
                    "-DCONFIG_SGL_FOCUSED_WIDTH=2","-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)",
                    "-I",str(new.parent),"-I",str(sgl),"-I",str(sgl/"include"),str(folder/"out/assets.c"),
                    str(ui_obj),str(obj/"preview.c.obj"),str(new.parent/"libengine.a"),"-o",str(cached)],check=True)
    for exe in (old,new,cached):
        script=[c.replace("frame ","frame warm-") if exe==cached else c for c in commands]
        stats=run(exe,script)
        profile=json.loads(next(s[3:] for s in stats.splitlines() if s.startswith("OK {")))
        print(size,exe.name,profile["cpuUs"],"us",profile["frames"],"frames")
        print(size,exe.parent.parent.name,"assets.bin",(exe.parent.parent/"out/assets.bin").stat().st_size,
              "heap/flush/pixels",[s for s in stats.splitlines() if s.startswith("OK ") and not s.startswith("OK {")],flush=True)
    for name in ("initial",*(f"frame{n}" for n in range(index))):
        diff=ImageChops.difference(Image.open(old.parent/f"{name}.bmp"),Image.open(new.parent/f"{name}.bmp"))
        assert diff.getbbox() is None,(size,name,diff.getbbox())
        warm=ImageChops.difference(Image.open(new.parent/f"warm-{name}.bmp"),Image.open(new.parent/f"{name}.bmp"))
        assert warm.getbbox() is None,(size,name,warm.getbbox())
    assert ImageChops.difference(Image.open(new.parent/"frame0.bmp"),Image.open(new.parent/"frame25.bmp")).getbbox()
    print(size,index+1,"native frames identical",flush=True)

# The text variant must use the same renderer and rounding as ordinary SGL labels.
for width,height,font,x,y in [(480,272,"consolas23",18,30),(800,480,"consolas32",157,106)]:
    path=work/f"numeric{width}.xml"
    path.write_text(f"""<Project name="Numeric"><Display width="{width}" height="{height}"/>
    <Variables><Variable name="speed" type="int32" value="9"/>
    <Variable name="temperature" type="int32" value="-123"/></Variables>
    <Screens startup="home"><Screen id="home" bg="#000000">
    <NumericDisplay id="speedValue" x="{x}" y="{y}" width="110" height="60" bind="speed" digits="2" font="{font}" color="#ffffff"/>
    <NumericDisplay id="tempValue" x="{x}" y="{y+70}" width="220" height="60" bind="temperature" decimals="1" unit=" V" font="{font}" color="#ffffff" align="left"/>
    </Screen></Screens></Project>""",encoding="utf-8")
    for speed in [9,10,60,59]:
        state=json.loads(subprocess.check_output([str(cli),"simulate",str(path),"--set",f"speed={speed}"]))
        labels=state["bindings"]
        assert labels["speedValue_d0_0"]+labels["speedValue_d1_0"]==f"{speed:02}"
        assert labels["tempValue"]=="-12.3 V",labels
    binary=build(path,"numeric"+str(width))
    run(binary,["frame base.bmp","set speed 10","tick 40","frame next.bmp","set temperature 456","tick 40","frame positive.bmp"])
    base,changed,positive=[Image.open(binary.parent/name) for name in ["base.bmp","next.bmp","positive.bmp"]]
    for a,b,limit in [(base,changed,(x,y,x+110,y+60)),(changed,positive,(x,y+70,x+220,y+130))]:
        bbox=ImageChops.difference(a,b).getbbox()
        assert bbox and bbox[0]>=limit[0] and bbox[1]>=limit[1] and bbox[2]<=limit[2] and bbox[3]<=limit[3],bbox
    print(width,"numeric glyphs and units passed",flush=True)


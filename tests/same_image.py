"""03-1: pass the Release CLI and an isolated build directory. Requires Pillow, CMake, Ninja and GCC."""
import argparse
from pathlib import Path
import subprocess
from PIL import Image

root=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument("cli",type=Path)
parser.add_argument("work",type=Path)
args=parser.parse_args()
work=args.work.resolve()
work.mkdir(parents=True,exist_ok=True)
out=work/"out"
build=work/"build"
project=work/"project.xml"
project.write_text("""<Project name="Refresh"><Display width="96" height="64"/>
<Variables><Variable name="sample" type="int32" value="7"/></Variables>
<Images><Image id="signalFrame" src="signal.png" format="RGB565" storage="external" compression="rowRle"/></Images>
<Screens startup="home"><Screen id="home" bg="#000000">
<Image id="signalLamp" x="0" y="0" width="16" height="1" src="signalFrame"/>
<Label id="readout" x="0" y="16" width="64" height="40" bind="sample" font="consolas23"/>
</Screen></Screens></Project>""",encoding="utf-8")
Image.new("RGB",(16,1),(255,0,0)).save(work/"signal.png")
subprocess.run([str(args.cli.resolve()),"generate",str(project),"--output",str(out)],check=True)
subprocess.run(["cmake","-S",str(root/"native"),"-B",str(build),"-G","Ninja",f"-DGENERATED={out}",
                "-DCMAKE_BUILD_TYPE=Release","-DCMAKE_C_COMPILER=gcc"],check=True)
subprocess.run(["cmake","--build",str(build),"--target","engine","--parallel","4"],check=True)
sgl=root/"third_party/sgl/source"
for cache in [0,16]:
    exe=work/f"refresh{cache}.exe"
    subprocess.run(["gcc","-std=c99","-O2","-I",str(out),"-I",str(build),"-I",str(sgl),"-I",str(sgl/"include"),
                    "-DCONFIG_SGL_FOCUSED_WIDTH=2","-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)",
                    f"-DSGLS_IMAGE_CACHE_PIXELS={cache}",str(root/"tests/same_image.c"),
                    str(out/"ui.c"),str(out/"assets.c"),str(build/"libengine.a"),"-o",str(exe)],check=True)
    subprocess.run([str(exe)],cwd=out,check=True)

"""Exercise portable packages away from the source tree, including ARM link budgets."""
import subprocess as sp
import tempfile, sys, json
from pathlib import Path

repo=Path(__file__).resolve().parents[1]
cli=Path(sys.argv[1]).resolve()
xml=(repo/"samples/Counter/project.xml").read_text(encoding="utf8")
def run(*args,cwd=None):
    p=sp.run(args,cwd=cwd,stdout=sp.PIPE,stderr=sp.STDOUT)
    if p.returncode: raise RuntimeError(p.stdout.decode("utf8","replace")[-2000:])
    return p.stdout.decode("utf8","replace")
with tempfile.TemporaryDirectory(prefix="bundle-") as tmp:
    root=Path(tmp)
    for e in ["official","studio"]:
        for mode in ["full","engine"]:
            project=root/"project.xml"
            display=f'<Display engine="{e}" exportMode="{mode}" ramKiB="32" flashKiB="128" heap="8192" bufferLines="4" '
            project.write_text(xml.replace("<Display ",display),encoding="utf8")
            path=root/f"{e}-{mode}"
            run(cli,"generate",project,"--output",path)
            manifest=json.loads((path/"manifest.json").read_text())
            assert manifest["engine"]==e and (path/"ui.c").exists()==(mode=="full")
            assert not (path/"platformio.ini").exists() and not (path/"bsp").exists()
            for f in manifest["units"]:assert (path/f).is_file()
            assert manifest["engineUnits"]+manifest["applicationUnits"]==manifest["units"]
            if e=="studio" and mode=="full":
                assert manifest["widgetModules"]==["button","label"],manifest["widgetModules"]
            else:
                assert "launcher" in manifest["widgetModules"]
            custom=path/"port/my_input.c"
            custom.write_text("/* local */")
            run(cli,"generate",project,"--output",path)
            assert custom.read_text()=="/* local */"
            custom.unlink()
            portable=root/("独立 目录 "+e+mode)
            path.rename(portable)
            run("cmake","-G","Ninja","-S",portable,"-B",path,"-DCMAKE_BUILD_TYPE=MinSizeRel")
            run("cmake","--build",path,"-j","5")
            run("gcc","-Iconfig","-I.","-Iengine/source","-Iengine/source/include","-Iport",
                "-DWITH_UI" if mode=="full" else "-DNO_UI",repo/"tests/portable_probe.c",
                path/"libsgl_studio_ui.a","-o",path/"test.exe",cwd=portable)
            print(e,mode,run(path/"test.exe").strip(),flush=True)
            if e=="studio" and mode=="engine":
                run("gcc","-Iconfig","-I.","-Iengine/source","-Iengine/source/include",
                    repo/"tests/studio_engine_reel.c",path/"libsgl_studio_ui.a",
                    "-o",path/"reel.exe",cwd=portable)
                print(run(path/"reel.exe").strip(),flush=True)
            if mode=="full":
                arm=root/("arm"+e)
                run("cmake","-G","Ninja","-S",portable,"-B",arm,"-DCMAKE_SYSTEM_NAME=Generic",
                    "-DCMAKE_TRY_COMPILE_TARGET_TYPE=STATIC_LIBRARY","-DCMAKE_C_COMPILER=arm-none-eabi-gcc",
                    "-DCMAKE_C_FLAGS=-mcpu=cortex-m3 -mthumb -Os -ffunction-sections -fdata-sections")
                run("cmake","--build",arm,"-j","5")
                run("arm-none-eabi-gcc","-mcpu=cortex-m3","-mthumb","-nostartfiles","--specs=nosys.specs",
                    "-Wl,--gc-sections,-Map=app.map","-T",repo/"tools/small-test.ld","libsgl_studio_ui.a","-lm","-o","app.elf",cwd=arm)
                print(e,run("arm-none-eabi-size","app.elf",cwd=arm),flush=True)
            hook=portable/"port/sgl_port.h"
            hook.write_text("/* user edit */")
            assert sp.run([cli,"generate",project,"--output",portable],capture_output=True).returncode!=0
            assert hook.read_text()=="/* user edit */"

"""Use the two desktop outputs from tests/profile_ebike.py and twin profile_widgets.py builds."""
from pathlib import Path
import json, statistics, subprocess, sys, tempfile
root=Path(__file__).resolve().parents[1]
generated=Path(sys.argv[1]).resolve()
trees=[Path(arg).resolve() for arg in sys.argv[2:]]
assert len(trees)==2
with tempfile.TemporaryDirectory() as tmp:
    work=Path(tmp)
    for size in ('480','800'):
        ui=generated/size/"out"
        commands=["profile-frames","frame initial.bmp"]
        for start,target in ((9,10),(60,59),(0,90)):
            for step in range(26):
                ease=step*step*(75-2*step)*1000//15625
                tens=start//10*1000+(target//10-start//10)*ease
                ones=((start*1000+(target-start)*ease)%10000 if abs(target-start)<10
                      else start%10*1000+(target%10-start%10)*ease)
                speed=(start*1000+(target-start)*ease)//100
                commands.extend((f"set tensRoll {tens}",f"set onesRoll {ones}",f"set velocity {speed}",
                                "tick 40",f"frame f{start}_{step}.bmp"))
        commands.extend(["profile","quit"])
        for i,tree in enumerate(trees):
            folder=work/str(i)
            folder.mkdir(exist_ok=True)
            win=tree/"tests/build/profile/win"
            engine=tree/"third_party/sgl/source"
            subprocess.run(["gcc","-O3","-std=gnu99","-DSGL_STUDIO_PREVIEW=1",
                "-DCONFIG_SGL_FOCUSED_WIDTH=2","-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)",
                "-I"+str(win),"-I"+str(ui),"-I"+str(engine),"-I"+str(engine/"include"),
                root/"native/preview.c",ui/"ui.c",ui/"assets.c",win/"libengine.a","-o",folder/"bench.exe"],check=True)
        results=[[],[]]
        for trial in range(8):
            for i in ([0,1] if trial%2==0 else [1,0]):
                folder=work/str(i)
                script=commands if not trial else [c for c in commands if not c.startswith("frame ")]
                log=subprocess.check_output([folder/"bench.exe"],input="\n".join(script)+"\n",text=True,cwd=folder,timeout=60)
                assert "ERR" not in log, log[-300:]
                data=json.loads(next(s[3:] for s in log.splitlines() if s.startswith("OK {")))
                if trial: results[i].append(data["cpuUs"])
        for cmd in commands:
            if cmd.startswith("frame "):
                name=cmd.split()[1]
                assert (work/"0"/name).read_bytes()==(work/"1"/name).read_bytes(),(size,name)
        print(size, "79 frames equivalent. CPU us", [statistics.median(r) for r in results], results,flush=True)

"""Cross-check profile accumulation with legacy per-tick flush observations."""
import subprocess,sys,json
from pathlib import Path
root=Path(__file__).resolve().parents[1]
engine=root/'tests/build/profile/win'
src=root/'third_party/sgl/source'
ui=Path(sys.argv[1]).resolve()
host=ui/'replay.exe'
subprocess.run(['gcc','-O2','-DSGL_STUDIO_PREVIEW=1','-DCONFIG_SGL_FOCUSED_WIDTH=2','-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)','-I'+str(engine),'-I'+str(ui),'-I'+str(src),'-I'+str(src/'include'),root/'native/preview.c','ui.c','assets.c',engine/'libengine.a','-o',host],cwd=ui,check=True)
results=[]
for mode in ['frames','frames','deep']:
    lines=subprocess.check_output([host],input=('stats\nprofile-'+mode+'\n'+'tick 10\nstats\n'*6000+'profile\nquit\n').encode(),cwd=ui).splitlines()
    assert lines[0]==b'READY' and not any(x.startswith(b'ERR') for x in lines)
    stats=[list(map(int,x.split()[2:])) for x in lines[4:-2:2]]
    sample=json.loads(lines[-2][3:])
    actual=(sum(n>0 for n,p in stats),sum(n for n,p in stats),sum(p for n,p in stats))
    assert len(stats)==6000 and sample['timeMs']==60000
    assert actual==(sample['frames'],sample['blocks'],sample['pixels'])
    results.append(actual)
    print(mode,actual,sample['cpuUs'],len(sample['hotspots']))
assert len(set(results))==1

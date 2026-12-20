"""Run deterministic native SGL soaks. No hardware or physical scanout is sampled."""
import argparse
import csv
import json
import os
from pathlib import Path
import subprocess
import time

repo=Path(__file__).resolve().parents[1]
src=repo/'third_party/sgl/source'
out=repo/'tests/build/soak'
parser=argparse.ArgumentParser()
parser.add_argument('--cli',type=Path,required=True)
parser.add_argument('--ebike',type=Path,required=True)
args=parser.parse_args()
cli=args.cli.resolve()
projects={'Volt':repo/'samples/Volt/project.xml','Helio':repo/'samples/Helio/project.xml','EBike':args.ebike.resolve()}

def run(cmd,**opts):
    subprocess.run(cmd,check=True,timeout=300,**opts)

def soak(name,project,build):
    work=out/name
    work.mkdir(parents=True,exist_ok=True)
    run([cli,'generate',project,'--output',work])
    engine=out/'engine'
    if build:
        run(['pwsh','-NoProfile','-File',repo/'native/build.ps1','-Generated',work,'-BuildDir',engine],stdout=subprocess.DEVNULL)
    run(['gcc','-O2','-std=c99','-D'+name.upper(),'-DSGL_STUDIO_PREVIEW=1','-DCONFIG_SGL_FOCUSED_WIDTH=2',
         '-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)','-I'+str(work),'-I'+str(repo/'native'),'-I'+str(engine),
         '-I'+str(src),'-I'+str(src/'include'),repo/'tests/soak_probe.c',work/'assets.c',engine/'libengine.a',
         '-Wl,--wrap=sgl_malloc','-Wl,--wrap=sgl_realloc','-o',work/'run.exe'])
    results=[]
    for mode in ['normal','full']:
        env=os.environ.copy()
        env.pop('REFERENCE',None)
        if mode=='full':env['REFERENCE']='1'
        log=work/(mode+'.csv')
        start=time.monotonic()
        with log.open('w') as output:
            run([work/'run.exe'],cwd=work,stdout=output,env=env)
        with log.open() as f:
            rows=list(csv.DictReader(f))
        print(name,mode,round(time.monotonic()-start,2),rows[-1],flush=True)
        assert len(rows)==450 and int(rows[-1]['sec'])==1800
        results.append(rows)
    a,b=results
    diffs=[int(x['sec']) for x,y in zip(a,b) if x['hash']!=y['hash']]
    heaps={p:sorted({int(x['heap']) for x in a if x['page']==p}) for p in sorted({x['page'] for x in a})}
    report={'last':a[-1],'heaps_by_navigation_index':heaps,'checkpoints':len(a),'mismatch_seconds':diffs}
    (work/'summary.json').write_text(json.dumps(report,indent=2))
    print(name,'heap values',heaps,'mismatches',len(diffs),flush=True)
    return not diffs

status=[soak(name,project,i==0) for i,(name,project) in enumerate(projects.items())]
if not all(status):raise SystemExit('Full repaint mismatch, inspect summary.json')

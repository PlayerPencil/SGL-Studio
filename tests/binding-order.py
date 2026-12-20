"""Compile real application hooks with both batching modes, then audit every generated setter."""
import argparse
from collections import Counter
import json
from pathlib import Path
import re
import subprocess

repo=Path(__file__).resolve().parents[1]
src=repo/'third_party/sgl/source'
out=repo/'tests/build/binding-order'
engine=out/'engine'
args=argparse.ArgumentParser()
args.add_argument('--cli',required=True,type=Path)
cli=args.parse_args().cli.resolve()
subprocess.run([cli,'generate',repo/'tests/binding-order.xml','--output',out],check=True)
subprocess.run(['pwsh','-NoProfile','-File',repo/'native/build.ps1','-Generated',out,'-BuildDir',engine],
               check=True,stdout=subprocess.DEVNULL)
code=(out/'ui.c').read_text(encoding='utf8')

def observe(m):
    kind,method,name=m.groups()
    prop={'unmovable':'movable','unclickable':'clickable','hidden':'visible','text_fmt':'text'}.get(method,method)
    if prop=='dirty':return m[0]
    return f'(hit("{name}.{prop}"),{m[0]})'

pattern=r'sgl_(\w+?)_set_(\w+)\(obj_\d+_(\w+)\b[^;]*?\)(?=;)'
(out/'observed.inc').write_text(re.sub(pattern,observe,code),encoding='utf8')
result=[]
for mode in (0,1):
    exe=out/f'audit{mode}.exe'
    options=['gcc','-O2','-std=c99',f'-DUI_BATCH_BINDINGS={mode}','-DCONFIG_SGL_FOCUSED_WIDTH=2',
             '-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)','-I'+str(out),'-I'+str(engine),
             '-I'+str(src),'-I'+str(src/'include')]
    obj=out/f'ui{mode}.o'
    subprocess.run(options+['-c',out/'ui.c','-o',obj],check=True)
    print(subprocess.check_output(['size',obj],text=True).strip())
    subprocess.run(options+[repo/'tests/binding_order.c',engine/'libengine.a','-o',exe],check=True)
    log=subprocess.check_output([exe],text=True,timeout=20)
    (out/f'audit{mode}.txt').write_text(log,encoding='utf8')
    rows=[]
    for line in log.splitlines():
        if line.startswith('PRESS '):rows.append(dict(writes=Counter(),events=[],ui=[]))
        if line.startswith('WRITE '):rows[-1]['writes'][line.split()[1]]+=1
        if line.startswith('MODEL '):rows[-1]['events'].append(line)
        if line.startswith('UI '):rows[-1]['ui'].append(line)
    result.append(rows)
(out/'result.json').write_text(json.dumps(result,indent=2),encoding='utf8')
assert len(result[0])==len(result[1])==3
expected=[
    ["1 0 7 2 3 0 0 1 5 idle copy","1 1 4 9 18 0 0 1 5 staged copy","1 1 4 9 28 14 23 24 29 done staged"],
    ["0 1 4 9 28 14 23 24 29 done staged","0 2 6 12 24 14 23 24 29 staged staged","0 2 6 12 38 18 30 32 40 done staged"],
    ["1 2 6 12 38 18 30 32 40 done staged","1 3 10 15 30 18 30 32 40 staged staged","1 3 10 15 48 20 35 38 51 done staged"]
]
for i,(a,b) in enumerate(zip(*result),1):
    print(i,'sequential',dict(a['writes']),'batch',dict(b['writes']))
    assert a['events']==b['events'] and [r.split()[1] for r in a['events']]==['read','stage','final']
    assert [r.split(' ',2)[2] for r in b['events']]==expected[i-1]
    assert len(a['ui'])==2 and a['ui']==b['ui'],(a['ui'],b['ui'])
    assert set(a['writes'])==set(b['writes']) and len(b['writes'])>=14
    assert max(b['writes'].values())<=1
print('PASS three native presses, nine callbacks, all attributes and RGB565 hashes')

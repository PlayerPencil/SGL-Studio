"""Generate one application per widget and drive the enhanced engine's event queue."""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import re, subprocess, sys, xml.etree.ElementTree as ET
repo=Path(__file__).resolve().parents[1]
cli=Path(sys.argv[1]).resolve()
lib=Path(sys.argv[2]).resolve()
engine=repo/'engine/source'
tags=[s.split()[1] for s in (repo/'docs/WidgetLibrary.md').read_text(encoding='utf-8').split("## 常用控件")[1].split("## 兼容控件")[0].splitlines() if s.startswith('| ')][1:]
alpha=set(re.search(r"AlphaWidgets=new Set\('([^']+)",(repo/'src/App/web/widgets.js').read_text(encoding='utf-8'))[1].split())
assert len(tags)==44 and len(alpha)==33
host=(repo/'native/preview.c').read_text(encoding='utf-8')
code=host[:host.index("    syncing = getenv(")]+r"""
    advance(100);
    sgl_obj_t *o=sgl_obj_get_child(sgl_screen_act());
    while (o && !ui_profile_name(o)) o=sgl_obj_get_next_sibling(o);
    if (!o) return 10;
    ui_set_enabled(false);
    advance(10);
    if(!o->hide)return 11;
    ui_set_enabled(true);
    ui_set_power(99);
    advance(10);
    if(o->hide)return 12;
    int value=ui_get_entry();
    sgl_event_send_obj(o,SGL_EVENT_CLICKED);
    advance(100);
    int x=o->coords.x1;
    if(ui_get_entry()!=value+1)return 13;
    if(x<=10||x>=40)return 14;
    advance(450);
    if(o->coords.x1!=40)return 15;
    return 0;
}
"""
def run(k):
    d=lib/k
    project=ET.parse(d/'project.xml')
    root=project.getroot()
    root.find('Display').set('engine','studio')
    w=root.find('.//Screen/'+k)
    w.set('visible','{enabled}')
    if k in alpha:w.set('alpha','{power*3}')
    e=ET.SubElement(w,'Event',type='clicked')
    ET.SubElement(e,'Start',target='motion')
    ET.SubElement(e,'Increment',variable='entry',value='1')
    ET.SubElement(ET.SubElement(root,'Animations'),'Animation',id='motion',screen='home',target=w.get('id'),property='x',autoplay='false',duration='500',to='40',**{'from':'10'})
    project.write(d/'motion.xml',encoding='utf-8')
    out=d/'motion'
    def execute(*cmd):
        result=subprocess.run(cmd,cwd=d,capture_output=True,timeout=30)
        if result.returncode:raise RuntimeError(k,result.returncode,(result.stdout+result.stderr).decode('utf8','replace')[-420:])
    execute(cli,'generate','motion.xml','--output',out)
    (out/'probe.c').write_text(code,encoding='utf-8')
    execute('gcc','-O2','-DSGL_STUDIO_PREVIEW=1','-DCONFIG_SGL_FOCUSED_WIDTH=2',
        '-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)',*[f'-I{x}' for x in (lib/'win',out,engine,engine/'include')],
        out/'probe.c',out/'ui.c',out/'assets.c',lib/'win/libengine.a','-o',out/'motion.exe')
    execute(out/'motion.exe')
    print('PASS',k,flush=True)

with ThreadPoolExecutor(4) as pool:
    tasks=[pool.submit(run,k) for k in tags]
    errors=[task.exception() for task in tasks if task.exception()]
    if errors:raise RuntimeError(errors)

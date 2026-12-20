"""Generate and render alpha bindings and event-driven animations in both engines."""
from pathlib import Path
import tempfile, subprocess, xml.etree.ElementTree as ET, sys, re, shutil
repo=Path(__file__).resolve().parents[1]
cli=Path(sys.argv[1]).resolve()
gallery=repo/'samples/WidgetGallery'
names=set(re.search(r"AlphaWidgets=new Set\('([^']+)",(repo/'src/App/web/widgets.js').read_text(encoding='utf-8'))[1].split())
assert len(names)==33
special=set(re.search(r"specialWidgetKinds=new Set\('([^']+)",(repo/'src/App/web/surface.js').read_text(encoding='utf-8'))[1].split())
with tempfile.TemporaryDirectory() as td:
    folder=Path(td)
    shutil.copyfile(gallery/'mark.png',folder/'mark.png')
    project=folder/'project.xml'
    root=ET.parse(gallery/'project.xml').getroot()
    tasks=ET.SubElement(root,'Animations')
    found=set()
    for page in root.findall('Screens/Screen'):
        for w in list(page.iter()):
            if w.tag in special or w.tag in found or not w.get('width') or not w.get('id'): continue
            found.add(w.tag)
            if w.tag in names: w.set('alpha','{power * 3}')
            w.set('visible','{enabled}')
            key='fade'+w.tag
            task=ET.SubElement(tasks,'Animation',id=key,screen=page.get('id'),target=w.get('id'),property='alpha' if w.tag in names else 'x',autoplay='false',duration='500',to='0')
            task.set('from','255')
            event=w.find("Event[@type='clicked']")
            if event is None: event=ET.SubElement(w,'Event',type='clicked')
            ET.SubElement(event,'Start',target=key)
    assert names<=found and len(found)==44,(names-found,found)
    for engine in ('official','studio'):
        root.find('Display').set('engine',engine)
        ET.ElementTree(root).write(project,encoding='utf-8')
        def run(action,output):
            subprocess.run([cli,action,project,'--output',output],check=True)
        run('generate',folder/engine)
        source=(folder/engine/'ui.c').read_text(encoding='utf-8')
        assert source.count('int64_t opacity=')==len(names)
        run('render',folder/(engine+'.png'))
        print('PASS',engine,len(found),'visibility bindings and click animations,',len(names),'opacity expressions compiled')

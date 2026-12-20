"""Compare the compiler with an independently assembled two-card page."""
import copy, re, subprocess, sys, tempfile
from pathlib import Path
import xml.etree.ElementTree as ET

cli = sys.argv[1]
project = Path('samples/BatteryCard/project.xml')
with tempfile.TemporaryDirectory() as directory:
    base = Path(directory)
    tree = ET.parse(project)
    page = tree.find('Screens/Screen')
    template = tree.find('Components/Component')
    for key,value in [('threshold','101'),('unit','mV'),('source','missing'),('onClick','bad-name'),('alarm','#abc')]:
        node = page.find('BatteryCard')
        node.set(key,value)
        tree.write(base/'bad.xml', encoding='utf-8')
        proc = subprocess.run([cli,'check',base/'bad.xml'],capture_output=True)
        assert proc.returncode and key.encode() in proc.stdout+proc.stderr, (key,proc)
        del node.attrib[key]
    for instance in page.findall('BatteryCard'):
        data = {p.get('name'): p.get('default') for p in template.findall('Param')}
        data.update(instance.attrib)
        root = copy.deepcopy(template.find('View/Rect'))
        for child in root.iter():
            for k,v in child.items():
                child.set(k,re.sub(r'\$\{(\w+)\}', lambda m:data[m[1]],v))
            if child.get('id'):
                child.set('id', data['id']+'_'+child.get('id'))
        for k in ('id','x','y'):
            root.set(k,data[k])
        page.insert(list(page).index(instance),root)
        page.remove(instance)
    tree.getroot().remove(tree.find('Components'))
    tree.write(base/'manual.xml',encoding='utf-8')
    for src,target in [(project,'template'),(base/'manual.xml','manual')]:
        subprocess.run([cli,'generate',src,'--output',base/target],check=True)
    for leaf in ('ui.c','ui.h','assets.c','assets.h','budget.json'):
        data = (base/'manual'/leaf).read_bytes()
        assert data==(base/'template'/leaf).read_bytes(),leaf
        print('PASS',leaf,len(data))
    print((base/'manual/budget.json').read_text(encoding='utf-8-sig')[:600])

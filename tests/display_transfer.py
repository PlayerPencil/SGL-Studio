"""Validate Studio XML -> exported bridge -> actual SGL single/double buffer ownership."""
import argparse, hashlib, json, subprocess, sys
from pathlib import Path

repo=Path(__file__).resolve().parents[1]
src=repo/'third_party/sgl/source'
parser=argparse.ArgumentParser()
parser.add_argument('cli',type=Path)
parser.add_argument('out',type=Path)
parser.add_argument('--xtensa',type=Path,help="Xtensa ESP32-S3 GCC executable")
args=parser.parse_args()
out=args.out.resolve()
out.mkdir(exist_ok=True,parents=True)
cli=args.cli.resolve()
xml=(repo/'samples/Counter/project.xml').read_text(encoding='utf8')
def generate(name,attrs,valid=True):
    doc=out/(name+'.xml')
    doc.write_text(xml.replace('<Display ',f'<Display {attrs} '),encoding='utf8')
    folder=out/name
    result=subprocess.run([cli,'generate',doc,'--output',folder],capture_output=True)
    assert (result.returncode==0)==valid,(name,result.stderr[-500:])
    if valid:
        subprocess.run([sys.executable,repo/'tools/firmware.py','export',folder],check=True,stdout=subprocess.DEVNULL)
        return folder
for i,attr in enumerate(['transfer="bad"','transfer="async565" colorDepth="24"',
                         'dmaTimeoutMs="0"','dmaTimeoutMs="60001"','dmaMinPixels="0"','dmaMinPixels="16777217"']):
    generate(f'bad{i}',attr,False)
legacy=generate('legacy','')
assert 'UI_TRANSFER_ASYNC565' not in (legacy/'ui.h').read_text(encoding='utf8')
assert not (legacy/'integration/studio_display.h').exists()
ui=generate('test','transfer="async565" buffers="2" bufferLines="4" dmaMinPixels="128" dmaTimeoutMs="6"')
inc=ui/'integration'
for d in [ui,inc]:
    assert json.loads((d/'budget.json').read_text(encoding='utf8'))['backFrameBytes']==153600
assert 'studio_display_configure' in (ui/'INTEGRATION.md').read_text(encoding='utf8')
host=out/'host'
subprocess.run(['pwsh','-NoProfile','-File',repo/'native/build.ps1','-Generated',ui,'-BuildDir',host],check=True,stdout=subprocess.DEVNULL)
flags=['-I'+str(d) for d in (ui,inc,src,src/'include')]
subprocess.run(['gcc','-std=c99','-O2','-Wall','-Werror','-I'+str(host),*flags,repo/'tests/display_test.c',host/'libengine.a','-o',out/'lcd.exe'],check=True)
for mode in range(3):
    target=out/f'test-{mode}.raw'
    subprocess.run([out/'lcd.exe',str(mode),target],check=True,timeout=25)
    assert target.stat().st_size==320*240*2*101
    digest=hashlib.sha256(target.read_bytes()).hexdigest()
    if not mode: ref=digest
    assert digest==ref
print('RGB565 SHA256',ref)
for name,cc,options in [('m3','arm-none-eabi-gcc',['-mcpu=cortex-m3','-mthumb']),('s3',args.xtensa,[])]:
    if not cc: continue
    obj=out/(name+'.o')
    subprocess.run([cc,'-std=gnu99','-Os','-Wall','-Werror',*options,*flags,'-c',repo/'tests/display_probe.c','-o',obj],check=True)
    subprocess.run([str(cc).replace('gcc','size'),obj],check=True)
print('PASS transfer XML, legacy output, thresholds, rollback, same pixels and buffer lifetime')

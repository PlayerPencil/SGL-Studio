"""After profile_widgets.py and components.cjs, verify the selected widget objects for every export."""
import json, sys, subprocess, shutil
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor

cli, root = map(lambda x: Path(x).resolve(), sys.argv[1:3])
link = Path(__file__).resolve().parents[1]/"tools/link-test.ld"
def run(d, *args):
    proc = subprocess.run(args, cwd=d, capture_output=True)
    if proc.returncode:
        raise RuntimeError(d.parent.name+" "+(proc.stdout+proc.stderr).decode("utf8","replace")[-900:])
    return proc.stdout.decode().splitlines()

objects = run(root, "arm-none-eabi-ar", "t", "engine.a")
def check(d):
    project = d/"styled.xml"
    if not project.exists():
        project = d/"project.xml"
    (d/"bundle.xml").write_text(project.read_text(encoding="utf8").replace("<Display ", '<Display exportMode="full" engine="studio" '), encoding="utf8")
    path = d/"portable"
    run(d, cli,"generate","bundle.xml","--output",path)
    data=json.loads((path/"manifest.json").read_text())
    keep={Path(f).name+".obj" for f in data["engineUnits"]}
    assert keep.issubset(objects),keep-set(objects)
    shutil.copyfile(root/"engine.a",path/"subset.a")
    run(path,"arm-none-eabi-ar","d","subset.a",*sorted(set(objects)-keep))
    run(path,"arm-none-eabi-gcc","-mcpu=cortex-m3","-mthumb","-Os","-ffunction-sections","-fdata-sections","-nostartfiles",
        "--specs=nosys.specs","-Wl,--gc-sections",*["-I"+s for s in data["includes"]],"-T",link,*data["applicationUnits"],"subset.a","-lm","-o","test.elf")
    return project.name=="styled.xml"

dirs=[p.parent for p in root.glob("*/project.xml") if p.parent.name not in ("empty","engine")]
with ThreadPoolExecutor(4) as pool:
    results=list(pool.map(check, dirs))
assert len(results)==69 and sum(results)==44
print("PASS", len(results), "Cortex-M3 subset links including",sum(results),"designer presets")

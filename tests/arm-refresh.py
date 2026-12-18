"""Trace a Volt redraw in Thumb instructions. This does not predict LCD transfer time."""
from pathlib import Path
from tempfile import TemporaryDirectory
import runpy
import json
from unicorn import UC_HOOK_CODE

root=Path(__file__).resolve().parent
probe=runpy.run_path(str(root.parent/"tools"/"measure-arm.py"))
build=root/"build"/"slim"

def trace(key,elf):
    probe["link"](build/key,build/(key+"-arm"),["home"],elf,True,["ui_set_voltage","ui_set_power"])
    call=probe["load"](elf)
    if call("probe_start"): raise RuntimeError("Startup failed")
    call("ui_init")
    for _ in range(10): call("probe_step",10)
    assert call("ui_is_ready")
    def count(cpu,address,size,state):
        state[0]+=1
    totals={}
    for name,value in [("voltage",100),("power",5000)]:
        before=call("probe_stat",2)
        ticks=[0]
        cpu=call.cpu
        hook=cpu.hook_add(UC_HOOK_CODE,count,ticks)
        cpu.ctl_flush_tb()
        call("ui_set_"+name,value)
        setter=ticks[0]
        for _ in range(4): call("probe_step",10)
        cpu.hook_del(hook)
        cpu.ctl_flush_tb()
        flushes=call("probe_stat",2)-before
        assert flushes>0
        totals[name]=dict(setter=setter,withRefresh=ticks[0],flushes=flushes)
    print(key,totals,flush=True)
    return totals

with TemporaryDirectory() as tmp:
    results={k:trace(k,Path(tmp)/(k+".elf")) for k in ["old","new","nine","eight"]}
    (build/"instructions.json").write_text(json.dumps(results,indent=2))
    for name in ("voltage","power"):
        assert results["new"][name]["withRefresh"]<=results["old"][name]["withRefresh"]

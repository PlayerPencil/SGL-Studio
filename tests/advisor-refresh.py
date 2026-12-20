"""Compare Cortex-M3 redraw instruction counts and buffer flushes on two linked builds."""
import json, runpy, tempfile
from pathlib import Path
from unicorn import UC_HOOK_CODE

here=Path(__file__).resolve().parent
probe=runpy.run_path(str(here.parent/"tools/measure-arm.py"))
build=here/"build/advisor"

def run(name,mode,elf):
    key=f"{name}-{mode}"
    probe["link"](build/key,build/(key+"-arm"),["home","cells"],elf,name=="Helio",["ui_set_power"])
    call=probe["load"](elf,timeout_us=120_000_000)
    assert not call("probe_start")
    call("ui_init")
    for _ in range(10):call("probe_step",10)
    assert call("ui_is_ready")
    result={}
    def count(cpu,address,size,totals):
        totals[0]+=1
    for label,fn,arg in [("power","ui_set_power",3250),("cells","ui_show_cells",0)]:
        start=call("probe_stat",2)
        total=[0]
        cpu=call.cpu
        hook=cpu.hook_add(UC_HOOK_CODE,count,total)
        cpu.ctl_flush_tb()
        call(fn,arg)
        for _ in range(4):call("probe_step",10)
        cpu.hook_del(hook)
        cpu.ctl_flush_tb()
        n=call("probe_stat",2)-start
        assert n and call("ui_is_ready")
        result[label]=dict(instructions=total[0],flushes=n)
    print(key,result,flush=True)
    return result

with tempfile.TemporaryDirectory() as tmp:
    results={}
    for name in ["Volt","Helio"]:
        results[name]={mode:run(name,mode,Path(tmp)/"test.elf") for mode in ["base","speed"]}
    (build/"refresh.json").write_text(json.dumps(results,indent=2))
    for pair in results.values():
        for action,data in pair["base"].items():
            assert pair["speed"][action]["flushes"]==data["flushes"]
            assert pair["speed"][action]["instructions"]<=data["instructions"]

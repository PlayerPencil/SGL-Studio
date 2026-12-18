"""Replay the Volt project on native SGL, compare BMP frames and time batches."""
from pathlib import Path
import subprocess, sys, statistics, time, hashlib, json

root = Path(__file__).resolve().parent / "build" / "slim"
names = sys.argv[1:] or ["old", "new", "nine", "eight"]
workers = {}
def batch(proc, cmds):
    proc.stdin.write("\n".join(cmds)+"\n")
    proc.stdin.flush()
    for _ in cmds:
        line = proc.stdout.readline().strip()
        if not line.startswith("OK"):
            raise RuntimeError(f"Preview failed: {line}")
    return line

def frames(name, proc):
    hashes = []
    for i, cmds in enumerate([[], ["set power 5000","set soc 100"], ["set power 0","set soc 0"],
                              ["screen cells","set cell01 5000"], ["screen settings","set limit 60"],
                              ["screen home"], [f"set power {(j*719)%5001}" for j in range(90)]]):
        path = root / f"{name}-{i}.bmp"
        batch(proc,cmds+["frame "+path.name])
        hashes.append(hashlib.sha256(path.read_bytes()).hexdigest())
    return hashes

try:
    rows = {}
    for name in names:
        proc = subprocess.Popen([root/(name+"-host")/"sgl_preview.exe"], cwd=root, text=True,
                                stdin=subprocess.PIPE,stdout=subprocess.PIPE)
        workers[name]=proc
        if proc.stdout.readline().strip()!="READY": raise RuntimeError("Startup failed")
        batch(proc,["stats"])
        hashes=frames(name,proc)
        rows[name]=dict(hashes=hashes)
        print(name,"identical frames", [a==b for a,b in zip(hashes,rows[names[0]]["hashes"])])
    # Warm up and rotate the execution order between runs.
    for task,ops in dict(chart=[f"set power {(j*719)%5001}" for j in range(180)],
                         pages=["screen cells","screen settings","screen home"]*20,
                         label=["set voltage 50","set voltage 100"]*200).items():
        timings={key:[] for key in names}
        for i in range(13):
            start=i%len(names)
            for key in names[start:]+names[:start]:
                proc=workers[key]
                batch(proc,["stats"])
                t=time.perf_counter_ns()
                batch(proc,ops)
                elapsed=(time.perf_counter_ns()-t)/len(ops)/1000
                if i: timings[key].append(elapsed)
                info=batch(proc,["stats"]).split()
                rows[key][task]=dict(heap=int(info[1]), flushes=int(info[2]),pixels=int(info[3]),ops=len(ops))
        for key in names:
            rows[key][task]["medianUs"]=round(statistics.median(timings[key]),2)
            print(key,task,rows[key][task])
    for key in names[1:]:
        for task in ("pages","label","chart"):
            assert rows[key][task]["pixels"]==rows[names[0]][task]["pixels"],(key, task, "redraw changed")
            if key=="new" or key=="nine" and task!="pages":
                assert rows[key][task]["flushes"]==rows[names[0]][task]["flushes"],(key,task,"extra flushes")
    (root/"refresh.json").write_text(json.dumps(rows,indent=2))
    if any(row["hashes"]!=rows[names[0]]["hashes"] for row in rows.values()):
        raise RuntimeError("Rendered pixels changed")
finally:
    for proc in workers.values():
        if proc.poll() is None:
            batch(proc,["quit"])
            proc.wait(timeout=5)

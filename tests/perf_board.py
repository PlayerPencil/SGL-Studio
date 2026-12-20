"""Match contiguous EBike animation sequences without including idle intervals."""
import re,sys,statistics,json
from pathlib import Path
pattern=re.compile(r'ROLL (-?\d+)->(-?\d+) n=(\d+) span=(\d+) gap=(\d+) draw=(\d+) wait=(\d+) mirror=(\d+) maxwork=(\d+)')
def read(path):
    lines=Path(path).read_text(encoding='utf-8-sig').splitlines()
    return [(i,*map(int,m.groups())) for i,line in enumerate(lines) if (m:=pattern.search(line))],lines

a,old=read(sys.argv[1])
b,new=read(sys.argv[2])
out=Path(sys.argv[3])
out.mkdir(exist_ok=True,parents=True)
n=100
assert len(b)>=n, f'only {len(b)} of {n} rounds'
key=[row[1:3] for row in b[:n]]
start=next(i for i in range(len(a)-n+1) if [row[1:3] for row in a[i:i+n]]==key)
report={}
for name,records,lines in [('before',a[start:start+n],old),('after',b[:n],new)]:
    trace=lines[records[0][0]:records[-1][0]+1]
    (out/f'ebike-{name}.log').write_text('\n'.join(trace)+'\n',encoding='utf8')
    _,x,y,count,span,gap,draw,wait,mirror,peak=zip(*records)
    stat=dict(rounds=len(records),steps=sum(count),bad=sum(v!=25 for v in count),
              fps=round((sum(count)-n)*1e6/sum(span),4),max_gap_us=max(gap),
              mean_draw_us=round(statistics.mean(draw),2),p95_draw_us=sorted(draw)[94],
              mean_wait_us=round(statistics.mean(wait),2),peak_work_us=max(peak),
              mean_mirror_us=round(statistics.mean(mirror),2),
              small=sum(abs(p-q)<10 for p,q in key),decreasing=sum(p>q for p,q in key),
              failures=sum('fail=' in s and 'fail=0 ' not in s for s in trace))
    report[name]=stat
print(json.dumps(report,indent=2))
(out/'ebike.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf8')
for s in report.values():
    assert not s['bad'] and s['fps']>=24.5 and s['max_gap_us']<=60000 and not s['failures']

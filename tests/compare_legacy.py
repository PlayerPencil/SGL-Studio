"""Pair legacy_roundtrip.py results from the same frozen inputs and precompiled simulator."""
import csv,sys
from pathlib import Path

def read(path):
    with path.open(encoding='utf8') as fp:
        rows=list(csv.DictReader(fp))
    by_key={(r['kind'],r['name']):r for r in rows}
    assert len(rows)==len(by_key)==78
    return by_key

before,after,output=map(Path,sys.argv[1:])
a,b=read(before),read(after)
assert set(a)==set(b)
fields=['type','name','before','after','open','save','reopen','generate','native','files','resolution',
        'sameSavedXML','sameSyncedFrame','inputSha256','savedSha256','oldUiSha256','newUiSha256','oldSyncedSha256','newSyncedSha256']
bad=[]
with output.open('w',encoding='utf8',newline='') as fp:
    writer=csv.DictWriter(fp,fieldnames=fields,lineterminator='\n')
    writer.writeheader()
    for key,x in a.items():
        y=b[key]
        assert x['inputSha256']==y['inputSha256'] and x['inputSha256'],key
        checks={k:x[k]=='True' and y[k]=='True' for k in ['open','save','reopen','generate','native']}
        checks['sameSavedXML']=bool(x['savedSha256']) and x['savedSha256']==y['savedSha256']
        checks['sameSyncedFrame']=bool(x['syncedSha256']) and x['syncedSha256']==y['syncedSha256']
        if not all(checks.values()) or x['status']!='PASS' or y['status']!='PASS':bad.append(key)
        writer.writerow(dict(type=key[0],name=key[1],before=x['status'],after=y['status'],**checks,
            files=y['files'],resolution=y['resolution'],inputSha256=y['inputSha256'],savedSha256=y['savedSha256'],
            oldUiSha256=x['uiSha256'],newUiSha256=y['uiSha256'],
            oldSyncedSha256=x['syncedSha256'],newSyncedSha256=y['syncedSha256']))
print(len(a)-len(bad),'passed, discrepancies',bad)
sys.exit(int(bool(bad)))

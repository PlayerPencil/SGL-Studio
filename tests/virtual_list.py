"""Compile actual XML output with the 32-bit native kit and inspect live SGL ViewList state."""
from pathlib import Path
import json, shutil, subprocess, sys, zipfile

cli,native,out=[Path(s).resolve() for s in sys.argv[1:4]]
old=Path(sys.argv[4]).resolve() if len(sys.argv)>4 else None
out.mkdir(parents=True,exist_ok=True)

def test(n,numbered,baseline=None):
    folder=out/((baseline or ('numbered' if numbered else 'static'))+'-'+str(n))
    folder.mkdir(exist_ok=True)
    data=f'itemCount="{n}"' if numbered else 'items="'+'|'.join(f'R{i}' for i in range(n))+'"'
    project=folder/'project.xml'
    project.write_text(f'''<Project name="List test">
    <Display width="320" height="240" colorDepth="16" heap="32768"/>
    <Variables><Variable name="selected" type="int32" value="0" min="0" max="{n-1}"/>
      <Variable name="changes" type="int32" value="0" min="0" max="65535"/></Variables>
    <Screens startup="home" cachePages="0">
      <Screen id="home"><ViewList id="logList" x="0" y="0" width="300" height="202" rowHeight="38" {data}
          selectedColor="#1166AA" bind="selected" mode="TwoWay" focusOrder="1">
        <Event type="valueChanged"><Increment variable="changes" value="1"/></Event>
      </ViewList>
      <Button id="show" x="0" y="204" width="90" height="34" text="Open"><Event type="clicked"><Push target="info"/></Event></Button></Screen>
      <Screen id="info"><Button id="back" x="0" y="204" width="90" height="34" text="Back"><Event type="clicked"><Back/></Event></Button></Screen>
    </Screens></Project>''',encoding='utf8')
    if baseline:
        xml=project.read_text(encoding='utf8').replace('rowHeight="38"','')
        xml=xml[:xml.index('selectedColor=')]+' />'+xml[xml.index('</ViewList>')+len('</ViewList>'):]
        project.write_text(xml,encoding='utf8')
    generator=old if baseline=='before' else cli
    generated=subprocess.run([generator,'generate',project],capture_output=True)
    if baseline=='before' and n>100:
        assert generated.returncode and b'100' in generated.stderr+generated.stdout
        return dict(count=n,build='rejected')
    assert generated.returncode==0,(generated.stderr,generated.stdout)
    target=folder/'generated'
    with zipfile.ZipFile(native/'preview-kit.zip') as z:z.extractall(target)
    shutil.copyfile(native/'profile-16.o',target/'profile.o')
    # Export this single pointer only in the disposable test build.
    ui=target/'ui.c'
    code=ui.read_text(encoding='utf8')
    assert 'static sgl_obj_t *obj_1_logList;' in code
    ui.write_text(code.replace('static sgl_obj_t *obj_1_logList;','sgl_obj_t *obj_1_logList;'),encoding='utf8')
    host=target/'preview.c'
    host.write_text(host.read_text(encoding='utf8').replace('    if (!strcmp(line, "stats")) {',r'''
    if (!strcmp(line,"inspect-list")) {
        extern sgl_obj_t *obj_1_logList;
        sgl_viewlist_t *v=(sgl_viewlist_t *)obj_1_logList;
        if (!v) return 0;
        printf("OK %d %u %u %d %d %d %u\n", (int)v->item_num, (unsigned)v->cache_capacity,
            (unsigned)v->cache_count, (int)v->sc.offset, (int)v->item_selected,
            (int)sgl_obj_is_focused(&v->obj), (unsigned)sizeof(sgl_viewlist_item_t));
        return 2;
    }
    if (!strcmp(line, "stats")) {'''),encoding='utf8')
    subprocess.run([native/'i386-win32-tcc.exe','-B./tcc','-I.','-I16','-Isgl/source','-Isgl/source/include',
        '-D__MINGW32__','-DSGL_STUDIO_PREVIEW=1','-DSTUDIO_HEAP_PROBE=1','-DLWMEM_CFG_ENABLE_STATS=1',
        '-DCONFIG_SGL_FOCUSED_WIDTH=2','-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)',
        'preview.c','ui.c',*(['assets.c'] if (target/'assets.c').exists() else []),'profile.o','-o','list.exe'],cwd=target,check=True)
    commands=['inspect-list','heap','down 100 170','move 100 120','move 100 80','move 100 25','up 100 25','tick 900',
        'inspect-list','set selected 1','set selected 0','click 40 108','get selected','get changes',
        'key 4','key 5','key 6','key 4','get selected','get changes','inspect-list','key 7',
        f'set selected {n-1}','tick 120','inspect-list','click 30 220','tick 120','click 30 220','tick 120',
        'inspect-list','key 4','key 5','key 6','key 3','key 7','get selected','get changes','inspect-list','heap']
    if baseline:commands=['inspect-list','heap','profile-frames']+['profile-repaint','profile']*50
    process=subprocess.run([target/'list.exe'],input='\n'.join(commands+['quit','']),text=True,stdout=subprocess.PIPE,
        cwd=target,timeout=15,check=True)
    lines=process.stdout.splitlines()
    assert lines[0]=='READY' and len(lines)==len(commands)+2,lines
    (folder/'trace.txt').write_text(''.join(f'{cmd} -> {result}\n' for cmd,result in zip(commands,lines[1:])),encoding='utf8')
    assert all(line.startswith('OK') for line in lines[1:]),lines
    def read(name):
        return [list(map(int,r.split()[1:])) for c,r in zip(commands,lines[1:]) if c==name]
    if baseline:
        counters=[json.loads(line[3:])['cpuUs'] for line in lines if line.startswith('OK {')]
        durations=sorted(b-a for a,b in zip([0]+counters,counters))
        return dict(count=n,build=baseline,capacity=read('inspect-list')[0][1],
                    initialHeap=read('heap')[0][0],cpuMedianUs=durations[24],cpuP95Us=durations[47])
    initial,scroll,key,last,returned,final=read('inspect-list')
    assert all(item[0]==n and item[1]==12 and 0<item[2]<=12 for item in read('inspect-list'))
    assert scroll[3]>0 and key[5]==final[5]==1,(scroll,key,final)
    assert read('get selected')==[[2],[3],[n-2]] and read('get changes')==[[1],[2],[3]]
    assert last[3:5]==returned[3:5]==[(n-5)*40,n-1],(last,returned)
    heap,peak,bits=read('heap')[-1]
    assert bits==4
    return dict(count=n,numbered=numbered,capacity=initial[1],cacheBytes=initial[1]*initial[6],
                initialHeap=read('heap')[0][0],finalHeap=heap,peakHeap=peak,lastOffset=last[3],
                selected=final[4],focused=final[5])

result=[test(n,mode) for mode in [True,False] for n in [20,200,2000]]
for key in ['capacity','cacheBytes','initialHeap','finalHeap','peakHeap']:
    assert len({row[key] for row in result})==1,(key,result)
(out/'summary.json').write_text(json.dumps(result,indent=2),encoding='utf8')
print(json.dumps(result))
if old:
    comparison=[test(n,False,side) for n in [20,200,2000] for side in ['before','after']]
    assert comparison[0]['initialHeap']==comparison[1]['initialHeap']
    (out/'comparison.json').write_text(json.dumps(comparison,indent=2),encoding='utf8')
    print(json.dumps(comparison))


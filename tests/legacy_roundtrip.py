"""Exercise the desktop workspace against frozen, isolated fixtures (9 projects + 69 widgets)."""
import argparse, concurrent.futures, csv, hashlib, json, shutil, subprocess, sys, tempfile
from pathlib import Path

def digest(file):
    return hashlib.sha256(file.read_bytes()).hexdigest().upper()

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('base',type=Path,help='frozen source checkout with tests/build/profile from profile_widgets.py')
    parser.add_argument('app',type=Path,help='published app folder containing SglStudio.dll and native')
    parser.add_argument('output',type=Path,help='parent of a new temporary test run')
    parser.add_argument('--dotnet',default='dotnet')
    parser.add_argument('--jobs',type=int,default=4)
    args=parser.parse_args()
    base=args.base.resolve(strict=True)
    app=args.app.resolve(strict=True)
    assert (app/'SglStudio.dll').is_file() and (app/'native/preview-kit.zip').is_file()
    args.output.mkdir(exist_ok=True,parents=True)
    root=Path(tempfile.mkdtemp(prefix='roundtrip-',dir=args.output.resolve()))
    print(root,flush=True)
    runner=root/'runner'
    cs=Path(__file__).with_name('LegacyRoundtrip.cs')
    shutil.copyfile(cs,root/cs.name)
    (root/'Verify.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup><TargetFramework>net10.0-windows</TargetFramework><UseWindowsForms>true</UseWindowsForms>
    <OutputType>Exe</OutputType><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup><FrameworkReference Include="Microsoft.WindowsDesktop.App.WPF"/></ItemGroup></Project>''',encoding='utf8')
    subprocess.run([args.dotnet,'publish',str(root/'Verify.csproj'),'-c','Release','-r','win-x64','--self-contained','true',
                    '-p:NuGetAudit=false','-o',str(runner)],check=True)
    if (app/'fontconv').exists():shutil.copytree(app/'fontconv',runner/'fontconv')
    fixtures=runner/'fixtures'
    frozen=base/'tests/build/profile'
    cases=[]
    inputs={}
    def copy(path,target):
        assert not path.is_symlink()
        target.parent.mkdir(parents=True,exist_ok=True)
        inputs[path]=digest(path)
        shutil.copyfile(path,target)
        assert digest(target)==inputs[path]
    copy(frozen/'mark.png',fixtures/'widget/mark.png')
    for kind,source,total in [('project',base/'samples',9),('widget',frozen,69)]:
        files=[f for f in sorted(source.glob('*/project.xml')) if f.parent.name not in {'empty','engine'}]
        assert len(files)==total,(kind,len(files))
        for original in files:
            folder=fixtures/kind/original.parent.name
            for f in (original.parent.rglob('*') if kind=='project' else [original]):
                if f.is_file() and 'generated' not in f.relative_to(original.parent).parts:
                    copy(f,folder/f.relative_to(original.parent))
            project=folder/'project.xml'
            Path(str(project)+'.scratch').touch()
            cases.append((kind,original.parent.name,project))
    def verify(item):
        kind,name,project=item
        row=dict(kind=kind,name=name)
        try:
            process=subprocess.run([runner/'Verify.exe',project],cwd=app,timeout=180,capture_output=True)
            result=Path(str(project)+'.result.json')
            if not result.exists():
                raise RuntimeError(f'exit {process.returncode}: '+process.stderr.decode(errors='replace')[-600:])
            row.update(json.loads(result.read_text(encoding='utf8')))
            if process.returncode and row.get('status')=='PASS':
                raise RuntimeError('Runner exit '+str(process.returncode))
        except Exception as e:
            row.update(status='FAIL',error=str(e))
        print(name,row['status'],row.get('error',''),flush=True)
        return row
    with concurrent.futures.ThreadPoolExecutor(max_workers=args.jobs) as pool:
        rows=list(pool.map(verify,cases))
    assert all(digest(path)==h for path,h in inputs.items()),'Frozen input modified'
    fields=['kind','name','status','open','save','reopen','generate','native','files','resolution',
            'inputSha256','savedSha256','uiSha256','syncedSha256','frameSha256','roundtripMs','error']
    with (root/'results.csv').open('w',encoding='utf8',newline='') as fp:
        writer=csv.DictWriter(fp,fields)
        writer.writeheader()
        writer.writerows(rows)
    failed=[r['name'] for r in rows if r['status']!='PASS']
    print(root,len(rows)-len(failed),'passed;',len(inputs),'unchanged inputs;',failed)
    return int(bool(failed))

if __name__=='__main__':
    sys.exit(main())


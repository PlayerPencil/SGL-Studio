"""Run the extracted Windows release without development tools on PATH."""
import os, subprocess, sys, tempfile, struct
from pathlib import Path
import xml.etree.ElementTree as ET

root=Path(sys.argv[1]).resolve(strict=True)
cli=root/"app"/"sglc.exe"
env=dict(os.environ, PATH=str(Path(os.environ["SystemRoot"])/"System32"),
         PSExecutionPolicyPreference="Restricted")
with tempfile.TemporaryDirectory(prefix="仿真 test ") as tmp:
    cwd=Path(tmp)
    env.update(TEMP=tmp,TMP=tmp)
    def render(project,name):
        output=cwd/(name+".png")
        p=subprocess.run([cli,"render",project,"--output",output],env=env,cwd=cwd,
                         capture_output=True,timeout=90)
        if p.returncode: raise RuntimeError(name+"\n"+(p.stderr+p.stdout).decode("utf8","replace")[-1500:])
        data=output.read_bytes()
        assert data.startswith(b"\x89PNG") and len(data)>200
        print(name,struct.unpack(">II",data[16:24]),len(data),flush=True)
    projects=list((root/"示例").glob("*/*.sglproj"))
    assert len(projects)==9
    for i,project in enumerate(projects):
        render(project,project.stem)
    for depth in (8,16,24,32):
        doc=ET.parse(root/"app/samples/Counter/project.xml")
        doc.find("Display").set("colorDepth",str(depth))
        doc.write(cwd/"test.xml",encoding="utf-8")
        render(cwd/"test.xml",str(depth))
    signal=cwd/"web.txt"
    subprocess.run([root/"SglStudio.exe","--smoke",signal],cwd=cwd,env=env,timeout=105,check=True)
    assert signal.read_text()=="PASS"
    print("PASS native desktop smoke and portable rendering")

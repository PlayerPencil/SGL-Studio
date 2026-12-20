"""Test the complete Windows package. Pass the extracted SglStudio.exe path."""
import json, os, subprocess, sys, tempfile
from pathlib import Path
from xml.etree import ElementTree as ET

exe=Path(sys.argv[1]).resolve(strict=True)
app=exe.parent/"app"
env=dict(os.environ,PATH=str(Path(os.environ["SystemRoot"])/"System32"),PSExecutionPolicyPreference="Restricted")
with tempfile.TemporaryDirectory() as tmp:
    path=Path(tmp)/"project.xml"
    def profile(name,flash,ram):
        doc=ET.parse(app/"samples"/name/"project.xml")
        d=doc.find("Display")
        d.set("flashKiB",str(flash))
        d.set("ramKiB",str(ram))
        doc.write(path,encoding="utf-8")
        output=subprocess.check_output([app/"sglc.exe","profile",path],env=env,timeout=100)
        return json.loads(output)

    for name,saved in [("Volt",5120),("Helio",7168)]:
        data=profile(name,256,64)
        speed,balanced,compact=data["plans"]
        assert speed["heap"]>data["peak"]>=max(x["used"] for x in data["rows"])
        assert not speed["reasons"] and speed["saved"]==saved
        assert speed["buffer"]==16000 and speed["blocks"]==data["blocks"]==48
        assert compact["lines"]<balanced["lines"]<=speed["lines"]
        print(name,data["peak"],speed,flush=True)
    assert all(p["reasons"] for p in profile("Volt",8,64)["plans"])
    assert all(p["reasons"] for p in profile("Helio",256,8)["plans"])
    signal=Path(tmp)/"ui.txt"
    subprocess.run([exe,"--smoke","--advisor",signal],env=env,check=True,timeout=105)
    assert signal.read_text()=="PASS"
    print("PASS capacity guards, mode selection, apply and undo")

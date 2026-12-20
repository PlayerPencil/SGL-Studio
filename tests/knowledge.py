"""Exercise the installed stdio bridge without opening or changing a project."""
import base64, json, subprocess, sys
from pathlib import Path

bridge=Path(sys.argv[1]).resolve()
proc=subprocess.Popen([str(bridge)],stdin=subprocess.PIPE,stdout=subprocess.PIPE,encoding="utf8")
seq=0
def rpc(method, params=None, error=None):
    global seq
    seq+=1
    proc.stdin.write(json.dumps(dict(jsonrpc="2.0",id=seq,method=method,params=params or {}))+"\n")
    proc.stdin.flush()
    msg=json.loads(proc.stdout.readline())
    assert msg["id"]==seq
    if error:
        assert msg["error"]["code"]==error,msg
        return
    assert "result" in msg,msg
    return msg["result"]

def call(name, reject=False, **args):
    r=rpc("tools/call",dict(name=name,arguments=args))
    assert bool(r.get("isError"))==reject,(name,args,str(r)[:300])
    return r.get("structuredContent",r["content"][0])

def test():
    init=rpc("initialize",dict(protocolVersion="2025-06-18",capabilities={},clientInfo=dict(name="test",version="1")))
    assert {"resources","tools","prompts"}<=init["capabilities"].keys()
    assert "skill_read" in init["instructions"] and "sgl-studio-beautify" in init["instructions"]
    proc.stdin.write('{"jsonrpc":"2.0","method":"notifications/initialized"}\n')
    tools=rpc("tools/list")["tools"]
    assert len(tools)==32 and {"performance_capture","performance_board","performance_report"}<={t["name"] for t in tools}
    assert call("studio_overview")["version"]==init["serverInfo"]["version"]
    skills=call("skill_list")["skills"]
    assert len(skills)==2 and call("skill_read")["text"]==call("skill_read",skill="sgl-studio")["text"]
    resources=rpc("resources/list")["resources"]
    assert len(set(x["uri"] for x in resources))==len(resources)>=65
    for res in resources:
        f=res["name"]
        data=rpc("resources/read",{"uri":res["uri"]})["contents"][0]
        assert data["mimeType"]==res["mimeType"]
        if f.startswith("skills/"):
            _,skill,path=f.split("/",2)
            block=call("skill_read",skill=skill,path=path)
        else:
            _,example,path=f.split("/",2)
            block=call("example_read",example=example,path=path)
        if f.endswith(".png"):
            assert base64.b64decode(data["blob"])[:8]==b"\x89PNG\r\n\x1a\n" and block["data"]==data["blob"]
        else:
            assert data["text"] and block["text"]==data["text"]
        local=bridge.parent/f
        if local.is_file():
            if f.endswith(".png"): assert base64.b64decode(data["blob"])==local.read_bytes()
            else: assert data["text"].replace("\r\n","\n")==local.read_text(encoding="utf-8-sig")
    prompts=rpc("prompts/list")["prompts"]
    assert len(prompts)==2
    for p in prompts: assert len(rpc("prompts/get",{"name":p["name"]})["messages"][0]["content"]["text"])>500
    examples=call("example_list")["examples"]
    assert len(examples)==12
    for e in examples: assert "<Project" in call("example_read",example=e["title"])["text"]
    widgets=call("widget_catalog")["widgets"]
    assert len(widgets)==69 and call("design_guide")["workflow"]
    for w in widgets:
        tag=w["tag"]
        detail=call("widget_catalog",widget=tag)
        assert detail["metadata"]["twoWay"]==("valueChanged" in detail["events"])
        assert tag in call("design_guide",widget=tag)["recipe"]
    assert call("widget_catalog",widget="开关")["tag"]=="Switch"
    for path in ["../SKILL.md",r"C:\Windows\win.ini","../../samples/Helio/project.xml","%2e%2e/secret"]:
        call("skill_read",reject=True,path=path)
        call("example_read",reject=True,example="Helio",path=path)
    rpc("resources/read",{"uri":"file:///C:/Windows/win.ini"},-32002)
    call("widget_catalog",reject=True,widget="missing")
    print("PASS",init["serverInfo"],len(resources),"resources, 32 tools, 2 prompts, 12 examples, 69 widgets & recipes, path isolation")
try:
    test()
finally:
    proc.stdin.close()
    proc.wait(timeout=10)

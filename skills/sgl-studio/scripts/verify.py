"""SGL Studio packaged-skill diagnostics. Python 3.10+, no pip dependencies."""
from pathlib import Path
import argparse
import json
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[3]


def require(ok, message):
    if not ok:
        raise ValueError(message)


def run(exe, *args, data=None):
    program = ROOT / exe
    require(program.is_file(), f"找不到 {program}，请用 --studio 指定含 exe 的发行目录")
    result = subprocess.run([program, *args], input=data if data is not None else "",
                            encoding="utf-8", errors="replace", capture_output=True,
                            cwd=ROOT, timeout=300, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    require(result.returncode == 0, result.stderr or result.stdout or f"{exe} 退出码 {result.returncode}")
    return result.stdout.strip()


def rpc(method, params):
    packet = {"jsonrpc": "2.0", "id": 1, "method": method, "params": params}
    reply = json.loads(run("SglMCP.exe", data=json.dumps(packet) + "\n"))
    require("result" in reply, str(reply.get("error")))
    result = reply["result"]
    require(not result.get("isError"), str(result.get("content")))
    return result


def cli(*args):
    return run("sglc.exe", *args)


def main():
    global ROOT
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--studio", type=Path, default=ROOT)
    sub = p.add_subparsers(dest="command", required=True)
    sub.add_parser("tools", help="离线列出 MCP 参数")
    sub.add_parser("inspect", help="只读查询桌面活动工程")
    check = sub.add_parser("check", help="只读检查磁盘 XML")
    check.add_argument("project", type=Path)
    sub.add_parser("tasks", help="验证两种调度策略、组件绑定和页面历史")
    demo = sub.add_parser("demo", help="在独立临时目录验证澜光副本，保留结果")
    demo.add_argument("--render", action="store_true", help="另做本机原生编译和截图")
    args = p.parse_args()
    ROOT = args.studio.resolve(strict=True)
    if args.command == "tools":
        tools = rpc("tools/list", {})["tools"]
        for tool in tools:
            spec = tool["inputSchema"]
            print(tool["name"], " ".join(k if k in spec["required"] else f"[{k}]" for k in spec["properties"]))
        print("工具数", len(tools))
    elif args.command == "inspect":
        info = rpc("tools/call", {"name":"project_inspect", "arguments":{}})["structuredContent"]
        print(json.dumps({k:info.get(k) for k in ("name","path","version","dirty","screen","widget")}, ensure_ascii=False))
        for page in info["screens"]:
            print(page["id"], page["title"], len(page["widgets"]))
    elif args.command == "tasks":
        for name, ticks, cycles in (("TaskLab", 1, 0), ("TaskLabAll", 3, 1)):
            path = Path(__file__).resolve().parents[1] / "assets" / name / "project.xml"
            print(cli("check", path))
            steps = ["--click","start","--tick","1000","--click","detail","--tick","1000","--tick","1000"]
            mid = json.loads(cli("simulate",path,*steps))
            require(mid["Screen"] == "details" and mid["PageStack"] == ["home"], "Push 未记录首页")
            v = mid["Values"]
            require((v["ticks"],v["cycles"],v["snapshot"]) == (ticks,cycles,1), f"{name} 后台计时异常")
            end = json.loads(cli("simulate",path,*steps,"--click","back","--click","stop","--tick","1000"))
            require(end["Screen"] == "home" and not end["PageStack"] and not end["Running"], "返回或停止异常")
            labels = end["bindings"]
            require((labels["a_number"],labels["b_number"]) == (str(ticks),str(cycles)), "组件读数错误")
            require(end["Values"]["visits"] == 2, "进入首页计数错误")
            if name == "TaskLabAll":
                require(labels["vis_number"] == "2", "第三个实例没有独立绑定")
            print("PASS", name, labels)
        path = ROOT / "samples/Components/project.xml"
        labels = json.loads(cli("simulate",path,"--set","v1=3400"))["bindings"]
        require(labels["first_voltage"] == "3400 mV" and labels["second_voltage"] == "3320 mV", "外部组件绑定异常")
        print("PASS Components", labels)
    elif args.command == "check":
        path = args.project.resolve(strict=True)
        print(cli("check", path))
        print(cli("analyze", path))
    else:
        folder = Path(tempfile.mkdtemp(prefix="SglStudio-Helio-"))
        print("测试目录", folder, flush=True)
        xml = folder / "project.xml"
        xml.write_bytes((ROOT / "samples/Helio/project.xml").read_bytes())
        print(cli("check", xml))
        tree = ET.parse(xml)
        screens = tree.findall("./Screens/Screen")
        require(len(screens) == 5, "澜光示例版本变化，请先核对页面")
        title = tree.find("./Screens/Screen[@id='home']/Label[@id='item3']")
        require(title is not None, "找不到首页标题")
        title.set("text", "澜光 / 监控测试")
        tree.write(xml, encoding="utf-8", xml_declaration=True)
        print(cli("check", xml))
        for steps, page, key, value in [
            (["--click","nav_control","--input","set_level=76"],"control","level",76),
            (["--screen","alerts","--click","sw_fault"],"alerts","fault",1),
            (["--screen","alerts","--click","sw_fault","--click","sw_fault"],"alerts","fault",0)]:
            state = json.loads(cli("simulate", xml, *steps))
            require(state["Screen"] == page and state["Values"][key] == value, f"仿真不符合预期 {steps}")
            print("PASS", page, key, value)
        dest = folder / "generated"
        print(cli("generate", xml, "--output", dest))
        for name in ("ui.c","ui.h","assets.c","assets.h","budget.json","bindings.csv","INTEGRATION.md"):
            require((dest/name).stat().st_size > 0, f"生成文件缺失 {name}")
        if args.render:
            image = folder / "home.png"
            print(cli("render", xml, "--screen", "home", "--output", image))
            data = image.read_bytes()
            require(data.startswith(b"\x89PNG\r\n\x1a\n") and data[16:24] == b"\x00\x00\x03\x20\x00\x00\x01\xe0", "PNG 尺寸错误")
        print("PASS 示例副本已验证，未连接桌面或硬件")


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    try:
        main()
    except (OSError, ValueError, KeyError, subprocess.SubprocessError, ET.ParseError) as exc:
        sys.exit(f"失败 {exc}")

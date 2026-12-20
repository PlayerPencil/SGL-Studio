"""Hidden end-to-end test of the packaged editor and its stdio bridge.

python tests/mcp.py path/to/SglStudio.exe out
python tests/mcp.py path/to/SglStudio.exe out --board path/to/Helio/project.xml

The optional board path is opened in place. That mode only inspects the project,
queries COM11 and builds the firmware. This test never flashes a device.
"""
from __future__ import annotations

import argparse
import base64
import json
import os
from pathlib import Path
from queue import Empty, Queue
import shutil
import struct
import subprocess
import threading
import time
import xml.etree.ElementTree as ET

HIDDEN = getattr(subprocess, "CREATE_NO_WINDOW", 0)
PROJECT_TOOLS = {
    "project_inspect", "project_open", "component_catalog", "component_expand", "project_validate", "screen_create", "widget_add",
    "widget_update", "xml_apply", "project_undo", "project_redo", "project_save",
    "screen_select", "variable_set", "simulation_click", "simulation_input",
    "performance_report", "performance_capture", "simulation_reset", "preview_render", "memory_analyze", "code_generate", "build_verify",
}
SERIAL_TOOL = {"performance_board"}
BOARD_TOOLS = {"project_inspect", "board_status", "board_build"}


def check(condition, message):
    if not condition:
        raise RuntimeError(message)


def wait_ready(host, signal, timeout=100):
    error = Path(str(signal) + ".error")
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        if error.exists():
            raise RuntimeError(error.read_text(encoding="utf-8-sig", errors="replace"))
        if signal.exists() and signal.read_text(encoding="utf-8-sig").strip() == "ready":
            return
        check(host.poll() is None, f"Editor exited before ready ({host.returncode})")
        time.sleep(0.1)
    raise TimeoutError("Editor did not signal ready")


def receive(stream, replies):
    for line in stream:
        replies.put(line)
    replies.put(None)


class Client:
    def __init__(self, exe, log, board):
        self.allowed = BOARD_TOOLS if board else PROJECT_TOOLS
        self.calls = set()
        self.seq = 0
        self.version = None
        self.replies = Queue()
        self.proc = subprocess.Popen([str(exe)], cwd=exe.parent, stdin=subprocess.PIPE,
                                     stdout=subprocess.PIPE, stderr=log, creationflags=HIDDEN)
        threading.Thread(target=receive, args=(self.proc.stdout, self.replies), daemon=True).start()

    def close(self):
        try:
            self.proc.stdin.close()
            self.proc.wait(timeout=8)
        except (BrokenPipeError, subprocess.TimeoutExpired):
            self.proc.kill()
            self.proc.wait()

    def rpc(self, method, params=None, notification=False):
        message = {"jsonrpc": "2.0", "method": method, "params": params or {}}
        if not notification:
            self.seq += 1
            message["id"] = self.seq
        self.proc.stdin.write((json.dumps(message, ensure_ascii=False) + "\n").encode("utf-8"))
        self.proc.stdin.flush()
        if notification:
            return None
        try:
            line = self.replies.get(timeout=255)
        except Empty as exc:
            raise TimeoutError(f"Timed out waiting for {method} #{self.seq}") from exc
        check(line, "Bridge closed stdout, see mcp.log")
        msg = json.loads(line)
        check(msg.get("id") == self.seq and msg.get("jsonrpc") == "2.0", "Invalid JSON-RPC response")
        check("error" not in msg, f"{method} RPC error {msg.get('error')}")
        return msg["result"]

    def initialize(self):
        info = self.rpc("initialize", {"protocolVersion": "2025-06-18", "capabilities": {},
                                      "clientInfo": {"name": "SglIntegration", "version": "1"}})
        check(info["protocolVersion"] == "2025-06-18" and "tools" in info["capabilities"], "MCP negotiation")
        self.rpc("notifications/initialized", notification=True)
        declared = {tool["name"]: tool for tool in self.rpc("tools/list")["tools"]}
        check(set(declared) == PROJECT_TOOLS | BOARD_TOOLS | SERIAL_TOOL | {"board_flash","studio_overview","skill_list","skill_read","widget_catalog","example_list","example_read","design_guide"}, "Unexpected tool catalog")
        for name in ("widget_update", "project_save", "code_generate", "board_build", "board_flash"):
            check("version" in declared[name]["inputSchema"]["required"], f"{name} missing version gate")

    def call(self, tool, *, reject=False, png=None, **args):
        check(tool in self.allowed, f"Disallowed call in this test mode: {tool}")
        if self.version and tool != "project_inspect":
            args.setdefault("version", self.version)
        print(f"{self.seq+1:02} {tool}" + (" (expect rejection)" if reject else ""), flush=True)
        result = self.rpc("tools/call", {"name": tool, "arguments": args})
        blocks = result["content"]
        text = next((b["text"] for b in blocks if b["type"] == "text"), "")
        if reject:
            check(result.get("isError") and text, f"{tool} unexpectedly accepted invalid input")
            return
        check(not result.get("isError"), f"{tool}: {text[:1200]}")
        value = result["structuredContent"] if "structuredContent" in result else json.loads(text)
        check(isinstance(value, dict) and isinstance(value.get("version"), str) and value["version"],
              f"{tool} did not return a version")
        self.version = value["version"]
        self.calls.add(tool)
        if png:
            image = next((b for b in blocks if b["type"] == "image" and b["mimeType"] == "image/png"), None)
            check(image, "Missing native PNG image")
            data = base64.b64decode(image["data"], validate=True)
            check(data.startswith(b"\x89PNG\r\n\x1a\n") and struct.unpack(">II", data[16:24]) == (800, 480),
                  "Native preview is not an 800 x 480 PNG")
            png.write_bytes(data)
        return value


def exercise(client, project, output, board, serial=None):
    client.initialize()
    info = client.call("project_inspect")
    check(Path(info["path"]).resolve() == project.resolve(), "Wrong open document or another editor instance")
    check("澜光" in info["name"] and len(info["screens"]) >= 5, "Expected Helio project")
    if board:
        status = client.call("board_status", port="COM11")
        build = client.call("board_build")
        (output / "board.json").write_text(json.dumps({"status": status, "build": build},
                                                     ensure_ascii=False, indent=2), encoding="utf-8")
        check(client.calls == BOARD_TOOLS, "Incomplete board checks")
        return

    if (output / "signal.board.json").is_file():
        snapshot = client.call("performance_report")
        expected = json.loads((output / "signal.board.json").read_text(encoding="utf-8"))
        check(snapshot["available"] and snapshot["report"] == expected, "Panel/MCP report mismatch")
        (output / "performance.json").write_text(json.dumps(snapshot,indent=2),encoding="utf-8")
    check("components" in client.call("component_catalog"),"Missing catalog")
    sample = (Path(__file__).resolve().parents[1]/"samples/BatteryCard/project.xml").read_text(encoding="utf-8")
    part = client.call("component_expand",screen="home",id="secondary",xml=sample)
    check("secondary_meter" in part["xml"] and 'bind="reserve"' in part["xml"],"Incorrect parameter expansion")
    for tool,arguments,marker in [("skill_read",{"path":"references/component-design.md"},"component_expand"),("example_read",{"example":"BatteryCard"},"BatteryCard")]:
        result=client.rpc("tools/call",{"name":tool,"arguments":arguments})
        check(marker in str(result["content"]) and not result.get("isError"),tool)
    capture=client.call("performance_capture")
    check(capture["report"]["source"]=="native","Missing active native report")
    client.allowed=client.allowed|SERIAL_TOOL
    client.call("performance_board",port="invalid",reject=True)
    if serial:
        live=client.call("performance_board",port=serial)
        check(live["report"]["source"]=="board","No board report")
        (output/"serial.json").write_text(json.dumps(live,indent=2),encoding="utf8")
    def root():
        return ET.fromstring(client.call("project_open")["xml"])

    def title():
        return root().find("./Screens/Screen[@id='mcpPage']/Label[@id='mcpTitle']").get("text")

    original = client.call("project_open")["xml"]
    client.call("project_validate")
    client.call("project_validate", xml=original)
    invalid = "<Project><Screens>"
    client.call("xml_apply", xml=invalid, reject=True)
    check(client.call("project_open")["xml"] == original, "Invalid XML changed the document")
    old = client.version
    client.call("screen_create", id="mcpPage", title="接口测试", bg="#0F1D30")
    check(client.version != old, "Editing did not advance the version")
    client.call("xml_apply", xml=original, version=old, reject=True)
    check(root().find("./Screens/Screen[@id='mcpPage']") is not None, "Stale request replaced the screen")
    client.call("widget_add", screen="mcpPage",
                xml='<Label id="mcpTitle" x="40" y="32" width="220" height="50" font="body" text="接口测试"/>')
    client.call("widget_update", screen="mcpPage", id="mcpTitle", attributes={"text": "编辑完成", "x": 48})
    check(title() == "编辑完成", "Widget update did not reach XML")
    xml = client.call("project_open")["xml"]
    changed = xml.replace("编辑完成", "已应用", 1)
    check(changed != xml, "Test text missing")
    client.call("project_validate", xml=changed)
    client.call("xml_apply", xml=changed)
    check(title() == "已应用", "XML changes not applied")
    client.call("project_undo")
    check(title() == "编辑完成", "Undo failed")
    client.call("project_redo")
    check(title() == "已应用" and client.call("project_inspect")["dirty"], "Redo or dirty tracking failed")
    client.call("project_save")
    check(not client.call("project_inspect")["dirty"], "Saved document remains dirty")
    check(ET.parse(project).find(".//Label[@id='mcpTitle']").get("text") == "已应用", "XML not persisted")
    saved = project.read_bytes()
    project.write_bytes(saved + b" ")
    client.call("project_save", reject=True)
    check(project.read_bytes() == saved + b" ", "External edits overwritten")
    project.write_bytes(saved)
    client.call("screen_select", screen="home")
    check(client.call("project_inspect")["screen"] == "home", "Screen selection failed")
    result = client.call("simulation_click", id="nav_control")
    check(result["screen"] == "control", "Navigation event failed")
    check(int(client.call("variable_set", name="level", value=29)["values"]["level"]) == 29, "Variable write failed")
    result = client.call("simulation_input", id="set_level", value=76)
    check(int(result["values"]["level"]) == 76, "Two-way slider write failed")
    check(int(client.call("simulation_reset")["values"]["level"]) == 60, "Simulation reset failed")
    client.call("preview_render", screen="home", png=output / "preview.png")
    check(not client.call("performance_report")["available"], "Stale report after version change")
    client.call("memory_analyze")
    generated = client.call("code_generate")
    check(any(project.parent.rglob("ui.c")), f"No generated ui.c in sample copy: {str(generated)[:250]}")
    client.call("build_verify")
    check(client.calls == PROJECT_TOOLS | (SERIAL_TOOL if serial else set()), f"Untested tools: {PROJECT_TOOLS-client.calls}")


def main():
    import uuid
    os.environ['SGL_STUDIO_TEST_PIPE']=uuid.uuid4().hex
    parser = argparse.ArgumentParser()
    parser.add_argument("exe", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--board", type=Path, metavar="PROJECT_XML")
    parser.add_argument("--performance-log", type=Path)
    parser.add_argument("--serial")
    args = parser.parse_args()
    exe = args.exe.resolve(strict=True)
    bridge = (exe.parent / "app" / "SglMCP.exe" if (exe.parent / "app" / "SglStudio.dll").is_file() else exe.with_name("SglMCP.exe")).resolve(strict=True)
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    if (output / "signal").exists() or (output / "Helio").exists() or (output / "signal.error").exists() or (output / "signal.done").exists():
        output = output / f"run-{time.time_ns()}"
        output.mkdir()
    if args.performance_log and args.board:
        parser.error("Performance test only runs against the temporary Helio copy")
    if args.board:
        project = args.board.resolve(strict=True)
    else:
        source = Path(__file__).resolve().parents[1] / "samples" / "Helio"
        if not source.is_dir():
            source = bridge.parent / "samples" / "Helio"
        project = output / "Helio" / "project.xml"
        project.parent.mkdir()
        shutil.copyfile(source / "project.xml", project)
    signal = output / "signal"
    print("Output:", output, flush=True)
    flags = {"creationflags": HIDDEN}
    if os.name == "nt":
        si = subprocess.STARTUPINFO()
        si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        si.wShowWindow = subprocess.SW_HIDE
        flags["startupinfo"] = si
    with (output / "mcp.log").open("wb") as log:
        extra = ["--performance-test",str(args.performance_log.resolve(strict=True))] if args.performance_log else []
        host = subprocess.Popen([str(exe), str(project), "--mcp-test", *extra, str(signal)], cwd=exe.parent,
                                stdin=subprocess.DEVNULL, stdout=log, stderr=log, **flags)
        try:
            wait_ready(host, signal)
            if args.performance_log:
                import re
                serial = args.performance_log.read_text(encoding="utf-8",errors="replace")
                samples = [[int(n) for n in pair] for pair in re.findall(r"EBike speed_x10=-?\d+ scans=(\d+) swaps=(\d+)", serial)]
                rolls = [[int(n) for n in pair] for pair in re.findall(r"ROLL -?\d+->-?\d+ n=(\d+) span=(\d+)", serial)]
                report = json.loads((output / "signal.board.json").read_text(encoding="utf-8"))
                check(report["scans"] == sum(s for s, _ in samples) and report["frames"] == sum(f for _, f in samples), "Board counters")
                fps = sum(n-1 for n, _ in rolls)*1e6/sum(span for _, span in rolls)
                check(abs(report["animation"]["fps"]-fps) < 0.000001, "Animation FPS")
                native = json.loads((output / "signal.native.json").read_text(encoding="utf-8"))
                imported = json.loads((output / "signal.imported.json").read_text(encoding="utf-8"))
                check(imported.pop("imported") and imported==native, "Native report roundtrip")
                snap = native["snapshot"]
                check(snap["areas"] and snap["hotspots"] and snap["pixels"] >= 800*480, "Native trace")
                check(native["staticBytes"] > 0 and native["heapBytes"] >= native["peak"] >= snap["heap"], "Native memory")
            client = Client(bridge, log, args.board is not None)
            try:
                exercise(client, project, output, args.board is not None, args.serial)
            finally:
                client.close()
        finally:
            Path(str(signal) + ".done").write_text("done", encoding="utf-8")
            try:
                host.wait(timeout=45)
            except subprocess.TimeoutExpired:
                host.kill()
                host.wait()
                raise TimeoutError("Test editor did not exit after signal.done")
    error = Path(str(signal) + ".error")
    if error.exists():
        raise RuntimeError(error.read_text(encoding="utf-8-sig", errors="replace"))
    check(host.returncode == 0, f"Editor exit code {host.returncode}")
    check((output / "signal.png").stat().st_size > 100, "Missing management screenshot")
    print("PASS", "board status and build only" if args.board else f"{len(PROJECT_TOOLS)} desktop MCP tools", flush=True)


if __name__ == "__main__":
    main()

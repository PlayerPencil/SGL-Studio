"""Small, dependency-free Python client for SGL Studio's local stdio server."""
from pathlib import Path
from itertools import count
import base64
import json
import subprocess


class Studio:
    def __init__(self, project, executable=None):
        self.ids = count(1)
        root = Path(__file__).resolve().parents[1]
        cli = Path(executable) if executable else root / "sglc.exe"
        if not cli.exists() and not executable:
            cli = root / "dist" / "sglc.exe"
        self.proc = subprocess.Popen([str(cli.resolve()), "mcp", str(Path(project).resolve())],
                                     stdin=subprocess.PIPE, stdout=subprocess.PIPE, encoding="utf-8")
        self.rpc("initialize", {"protocolVersion": "2025-06-18", "capabilities": {},
                                "clientInfo": {"name": "sgl-python", "version": "1.0"}})
        self.send({"method": "notifications/initialized"})

    def send(self, message):
        self.proc.stdin.write(json.dumps({"jsonrpc": "2.0", **message}) + "\n")
        self.proc.stdin.flush()

    def rpc(self, method, params):
        seq = next(self.ids)
        self.send({"id": seq, "method": method, "params": params})
        reply = json.loads(self.proc.stdout.readline())
        if reply.get("id") != seq or "error" in reply:
            raise ValueError(reply.get("error", reply))
        return reply["result"]

    def call(self, tool, **args):
        result = self.rpc("tools/call", {"name": tool, "arguments": args})["content"][0]
        if result["type"] == "image":
            return base64.b64decode(result["data"])
        try:
            return json.loads(result["text"])
        except json.JSONDecodeError:
            return result["text"]

    def __enter__(self):
        return self

    def __exit__(self, *args):
        self.proc.stdin.close()
        self.proc.wait(timeout=10)
        self.proc.stdout.close()


if __name__ == "__main__":
    with Studio(Path(__file__).resolve().parents[1] / "samples/Volt/project.xml") as client:
        print(client.call("variable_set", name="soc", value=42))
        print(client.call("simulation_click", id="navsettings"))
        print(client.call("simulation_input", id="socSlider", value=65))
        client.call("simulation_click", id="back")
        Path("preview.png").write_bytes(client.call("preview_render"))


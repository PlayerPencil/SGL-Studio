from pathlib import Path
from tempfile import TemporaryDirectory
import sys
import shutil
import struct
import json
root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root / "sdk"))
from sgl_studio import Studio

with TemporaryDirectory() as tmp:
    folder = Path(tmp)
    project = folder / "project.xml"
    shutil.copy(root / "samples/Volt/project.xml", project)
    with Studio(project, sys.argv[1]) as client:
        assert len(client.rpc("tools/list", {})["tools"]) == 13
        assert client.call("variable_set", name="soc", value=42)["bindings"]["percent"] == "42%"
        client.call("simulation_click", id="navsettings")
        client.call("simulation_input", id="socSlider", value=65)
        assert client.call("simulation_click", id="back")["bindings"]["gauge"] == "65"
        try:
            client.call("xml_apply", xml="<bad/>")
        except ValueError:
            pass
        else:
            raise AssertionError("invalid XML accepted")
        assert client.call("project_validate")["Values"]["soc"] == 65
        assert client.call("preview_render").startswith(b"\x89PNG")
        client.call("screen_create", id="extra")
        client.call("widget_add", screen="extra", xml='<Label id="text1" text="A"/>')
        client.call("widget_update", screen="extra", id="text1", key="text", text="B")
        assert 'text="B"' in client.call("project_open")
        client.call("code_generate")
        assert "ui_get_soc" in (folder / "generated/INTEGRATION.md").read_text(encoding="utf-8")
        assert project.read_bytes() == (root / "samples/Volt/project.xml").read_bytes()
        # Four test pixels with known colors, padded rows, Windows BMP.
        (folder / "fixture.bmp").write_bytes(struct.pack("<2sIHHIIiiHHIIiiII", b"BM",70,0,0,54,40,2,2,1,24,0,16,0,0,0,0)+bytes.fromhex("0000ff00ff000000ff0000ffffff0000"))
        client.call("xml_apply", xml="""<Project><Display width="128" height="80"/>
            <Images><Image id="icon" src="fixture.bmp"/></Images>
            <Screens><Screen id="example" layout="row" padding="8" gap="8">
            <Image id="a" src="icon" width="32" height="32"/>
            <Image id="b" src="icon" width="48" height="48"/>
            </Screen></Screens></Project>""")
        client.call("code_generate")
        assert (folder/"generated/assets.bin").stat().st_size == 2*(32*32+48*48)
        assert len(json.loads((folder/"generated/assets.json").read_text())) == 2
        assert client.call("preview_render").startswith(b"\x89PNG")
        print("PASS MCP, Python API, chart, native render, image resources, row layout and failed edit recovery")

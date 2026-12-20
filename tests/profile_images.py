"""Generate and exercise Studio image resources. Requires Python 3, Pillow, gcc and CMake."""
import argparse
import json
import subprocess
from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument("cli", type=Path)
parser.add_argument("work", type=Path)
args = parser.parse_args()
work = args.work.resolve()
work.mkdir(parents=True, exist_ok=True)
images, controls = [], []


def add(name, path, fmt, codec):
    width, height = Image.open(work / path).size
    images.append(f'<Image id="{name}" src="{path}" format="{fmt}" compression="{codec}"/>')
    controls.append(f'<Image id="obj_{name}" x="0" y="0" width="{width}" height="{height}" src="{name}"/>')


for index, rgb in enumerate([(255, 0, 0), (0, 255, 0)]):
    image = Image.new("RGBA", (100, 100))
    image.putdata([(*rgb, p % 256) for p in range(10000)])
    image.save(work / f"icon{index}.png")
    add(f"mask{index}", f"icon{index}.png", "A4", "none")
add("normalMask", "icon0.png", "ARGB8888", "none")
# Same bytes and dimensions, different native pixel formats. Never alias them.
Image.new("RGBA", (16, 16), (0, 0, 0, 0)).save(work/"zero.png")
for fmt in ("RGB565", "ARGB4444"):
    add("zero" + fmt, "zero.png", fmt, "none")
for width in [480, 800, 1024]:
    image = Image.new("RGB", (width, 480))
    image.putdata([((x // 17 * 8 + y * 8) % 256, (x // 73 * 4 + y * 4) % 256, (x // 7 * 8) % 256)
                   for y in range(480) for x in range(width)])
    path = f"row{width}.png"
    image.save(work / path)
    for codec in ("rowRle", "rowQoi"):
        add(f"{codec}{width}", path, "RGB565", codec)
    if width == 800:
        image.save(work / "copy.png")
        add("dup", "copy.png", "RGB565", "rowQoi")
        add("raw800", path, "RGB565", "none")
        add("legacy800", path, "RGB565", "rle")
        for frame in range(4):
            variant = image.copy()
            if frame:
                variant.paste((255, 0, 0), (0, frame * 100, width, frame * 100 + 10))
            variant.save(work / f"frame{frame}.png")
            add(f"seq{frame}", f"frame{frame}.png", "RGB565", "delta")
            add(f"independent{frame}", f"frame{frame}.png", "RGB565", "rowQoi")
xml = ('<Project name="Images"><Display width="1024" height="480"/><Variables/>'
       '<Images>' + ''.join(images) + '</Images><Screens startup="home"><Screen id="home" bg="#000000">'
       + ''.join(controls) + '</Screen></Screens></Project>')
(work / "project.xml").write_text(xml, encoding="utf-8")
subprocess.run([str(args.cli.resolve()), "generate", str(work / "project.xml"), "--output", str(work / "out")], check=True)
out = work / "out"
rows = json.loads((out / "assets.json").read_text())
payload = {r['name']: r for r in rows}
assert payload["mask0_pixels"]["bytes"] == 5000
assert payload["mask1_pixels"]["alias"] == "mask0_pixels"
assert payload["dup_pixels"]["alias"] == "rowQoi800_pixels"
assert "alias" not in payload["raw800_pixels"]
assert payload["zeroRGB565_pixels"]["sha256"] == payload["zeroARGB4444_pixels"]["sha256"]
assert "alias" not in payload["zeroARGB4444_pixels"]
print({r["symbol"]:r["bytes"] for r in json.loads((out/"images.json").read_text())})
build = work / "build"
subprocess.run(["cmake", "-S", str(root/"native"), "-B", str(build), "-G", "Ninja", f"-DGENERATED={out}",
                "-DCMAKE_BUILD_TYPE=Release","-DCMAKE_C_COMPILER=gcc"],check=True)
subprocess.run(["cmake","--build",str(build),"--parallel","4"],check=True)

result = subprocess.run([str(build / "sgl_preview.exe")], input="quit\n", capture_output=True, text=True, check=True)
assert "READY" in result.stdout
sgl = root / "third_party/sgl/source"
for cache in [0,1024]:
    binary=work / f"probe{cache}.exe"
    subprocess.run(["gcc","-std=c99","-O2","-I",str(out),"-I",str(build),"-I",str(sgl),"-I",str(sgl/"include"),
                    "-DCONFIG_SGL_FOCUSED_WIDTH=2","-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)",
                    f"-DSGLS_IMAGE_CACHE_PIXELS={cache}",str(root/"tests/profile_images.c"),str(build/"libengine.a"),
                    "-o",str(binary)],check=True)
    subprocess.run([str(binary)],check=True)


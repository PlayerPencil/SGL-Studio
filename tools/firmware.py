"""Generate firmware integration files and read GNU ld memory maps."""
import argparse
import datetime
import json
from pathlib import Path
import os
import re
import subprocess
import sys
import tempfile

TOOLS = Path(__file__).resolve().parent
DEFAULT_SGL = TOOLS.parent / "third_party" / "sgl" / "source"


def write(path, text):
    path.write_text(text, encoding="utf-8", newline="\n")


def export(args):
    root = args.generated.resolve()
    ui = (root / "ui.c").read_text(encoding="utf-8-sig")
    header = (root / "ui.h").read_text(encoding="utf-8-sig")
    size = dict(re.findall(r"^#define UI_(WIDTH|HEIGHT) (\d+)", header, re.M))
    if len(size) != 2:
        raise ValueError("ui.h lacks UI_WIDTH or UI_HEIGHT")
    width, height = int(size["WIDTH"]), int(size["HEIGHT"])
    cfg = root / "hardware.json"
    profile = json.loads(cfg.read_text(encoding="utf-8-sig")) if cfg.is_file() else {}
    source=(args.sgl_source or (TOOLS.parent/"engine/source" if profile.get("engine")=="studio" else DEFAULT_SGL)).resolve()
    depth = int(profile.get("colorDepth", 16))
    angle = int(profile.get("rotation", 0))
    swap = int(profile.get("swap", False))
    cache = int(profile.get("cache", 1024))
    fs = profile.get("filesystem", "none")
    if depth not in (8, 16, 24, 32) or angle not in (0, 90, 180, 270):
        raise ValueError("Unsupported color depth or rotation")
    if swap not in (0, 1) or (depth != 16 and swap) or not 16 <= cache <= 65535:
        raise ValueError("Invalid swap or cache size")
    if fs not in ("none", "ramfs", "fatfs", "littlefs", "kvfs"):
        raise ValueError("Unsupported filesystem")
    if args.heap is None:
        args.heap = int(profile.get("heap", 16384))
    if args.buffers is None:
        args.buffers = int(profile.get("buffers", 1))
    if args.buffers not in (1, 2):
        raise ValueError("Invalid buffer count")
    lines = min(int(profile.get("bufferLines", 10)) if args.lines is None else args.lines, height)
    if lines < 1 or args.heap < 1 or args.heap > 0x7fffffff:
        raise ValueError("Invalid line count or heap size")
    fonts = {f.upper(): int(bool(re.search(r"&" + f + r"\b", ui)))
             for f in ("song23", "consolas14", "consolas23", "consolas24", "consolas32")}
    with tempfile.TemporaryDirectory() as tmp:
        manifest = Path(tmp) / "sources.txt"
        subprocess.run(["cmake", f"-DSGL_SOURCE_DIR={source.as_posix()}",
                        f"-DMANIFEST={manifest.as_posix()}", f"-DPANEL_DEPTH={depth}",
                        *(f"-DSGL_FONT_{k}={v}" for k, v in fonts.items()),
                        "-P", str(TOOLS / "sources.cmake")], check=True)
        engine = manifest.read_text(encoding="utf-8").splitlines()
    files = ["ui.c"]
    if '#include "assets.h"' in ui:
        for name in ("assets.c", "assets.h"):
            if not (root / name).is_file():
                raise ValueError(f"Missing {name}")
        files.append("assets.c")
    if (root / "user/ui_events.c").is_file():
        files.append("user/ui_events.c")
    out = root / "integration"
    out.mkdir(exist_ok=True)
    transfer=profile.get("transfer","driver")
    if transfer not in ("driver","async565") or (transfer=="async565") != ("#define UI_TRANSFER_ASYNC565 1" in header):
        raise ValueError("Transfer profile mismatch. Regenerate the project.")
    if transfer == "async565":
        if depth != 16 or any(f"#define {macro} {int(profile.get(key,0))}u" not in header for key,macro in (("dmaMinPixels","UI_DMA_MIN_PIXELS"),("dmaTimeoutMs","UI_DMA_TIMEOUT_MS"))):
            raise ValueError("Transfer profile mismatch. Regenerate the project.")
        write(out/"studio_display.h",(TOOLS/"studio_display.h").read_text(encoding="utf8"))
    port = TOOLS / "studio_port.h"
    if port.exists():
        write(out / "studio_port.h", port.read_text(encoding="utf-8"))
    try:
        sgl_path = Path(os.path.relpath(source, out)).as_posix()
    except ValueError:  # Different Windows drive
        sgl_path = source.as_posix()
    if any(c in sgl_path for c in '$";\n\r'):
        raise ValueError("Unsupported CMake source path")
    file_list = ["../" + f for f in files] + [sgl_path + "/" + f for f in engine]
    includes = [".", "..", sgl_path, sgl_path + "/include"]
    write(out / "keil-eide-sources.txt", "\n".join(file_list) + "\n")
    write(out / "keil-eide-includes.txt", "\n".join(includes) + "\n")
    cmake_path = sgl_path if Path(sgl_path).is_absolute() else "${CMAKE_CURRENT_LIST_DIR}/" + sgl_path
    write(out / "CMakeLists.txt", '''cmake_minimum_required(VERSION 3.18)
if(CMAKE_CURRENT_SOURCE_DIR STREQUAL CMAKE_SOURCE_DIR)
  project(SglFirmwareUI LANGUAGES C)
endif()
set(SGL_STUDIO_SOURCE "''' + cmake_path + '''" CACHE PATH "Pinned SGL source directory")
add_library(sgl_studio_ui STATIC
''' + "".join(f'  "../{f}"\n' for f in files) +
          "".join('  "${SGL_STUDIO_SOURCE}/' + f + '"\n' for f in engine) + ''')
target_compile_features(sgl_studio_ui PUBLIC c_std_99)
target_include_directories(sgl_studio_ui BEFORE PUBLIC
  "${CMAKE_CURRENT_LIST_DIR}" "${CMAKE_CURRENT_LIST_DIR}/.."
  "${SGL_STUDIO_SOURCE}" "${SGL_STUDIO_SOURCE}/include")
''')
    options = {"FBDEV_PIXEL_DEPTH": depth, "FBDEV_ROTATION": angle, "COLOR16_SWAP": swap,
               "FLASH_FONT_CACHE_SIZE": cache, "HEAP_MEMORY_SIZE": args.heap, "HEAP_ALGO": "lwmem",
               "FONT_COMPRESSED": int((root/"assets.c").exists() and "SGL_FONT_FMT_COMPRESSED" in (root/"assets.c").read_text(encoding="utf-8")),
               "BOOT_LOGO": 0, "FONT_SMALL_TABLE": 0, "MONITOR_TRACE": 0,
               **{"FONT_" + name: value for name, value in fonts.items()}}
    if "#define UI_HAS_KEYS" in header:
        options.update(FOCUSED_WIDTH=2, FOCUSED_COLOR="sgl_rgb(72,228,193)")
    write(out / "sgl_config.h", f"""/**
  * @file      sgl_config.h
  * @brief     SGL 界面工程的显示和资源配置建议
  * @note      由 SGL Studio 自动生成
  * @author    SGL Studio
  * @date      {datetime.date.today().isoformat()}
  * @version   V1.0 - 自动生成配置
  */
#ifndef SGL_STUDIO_CONFIG_H
#define SGL_STUDIO_CONFIG_H
#define UI_BUFFER_LINES {lines}
#define UI_BUFFER_COUNT {args.buffers}
#define UI_FILESYSTEM_{fs.upper()} 1
""" + "".join(f"#define CONFIG_SGL_{name} {value}\n" for name, value in options.items()) + "#endif\n")
    stats = {"colorDepth": depth, "rotation": angle, "swap": bool(swap), "cache": cache, "filesystem": fs,
             "width": width, "height": height, "bufferLines": lines, "bufferCount": args.buffers,
             "frameBufferBytes": width * (depth // 8) * lines * args.buffers, "heapBytes": args.heap,
             "chartBytes": sum(int(bits)//8*int(n) for bits,n in re.findall(r"^static u?int(8|16|32)_t samples_\w+\[(\d+)\]",ui,re.M)),
             "boundTextBytes": sum(map(int, re.findall(r"^static char text_\w+\[(\d+)\];", ui, re.M))),
             "builtInFonts": [name for name, value in fonts.items() if value],
             "sourceCount": len(file_list)}
    stats["backFrameBytes"] = width*height*2 if profile.get("transfer")=="async565" else 0
    stats["partialRamBytes"] = sum(stats[k] for k in ("frameBufferBytes", "heapBytes", "boundTextBytes", "chartBytes"))
    write(out / "budget.json", json.dumps(stats, indent=2) + "\n")
    return stats


def union_size(ranges):
    total = end = 0
    for start, stop in sorted(ranges):
        total += max(0, stop - max(start, end))
        end = max(stop, end)
    return total


def analyze(text, flash, ram):
    """Read only output sections at column zero, avoiding nested input sections."""
    if "Memory Configuration" not in text or "Linker script and memory map" not in text:
        raise ValueError("Expected a GNU ld map with a MEMORY table")
    config, body = text.split("Linker script and memory map", 1)
    config = config.split("Memory Configuration")[-1]
    regions = {name: (int(addr, 16), int(size, 16)) for name, addr, size in
               re.findall(r"^\s*(\S+)\s+(0x[\da-fA-F]+)\s+(0x[\da-fA-F]+)", config, re.M)}
    chosen = flash + ram
    if len(set(chosen)) != len(chosen) or not set(chosen) <= regions.keys():
        raise ValueError("Choose distinct --flash/--ram names from " + ", ".join(regions))
    spans = {k: [] for k in chosen}
    sections, unclassified = [], []
    pattern = (r"^([^\s*=]+)(?:[ \t]*\r?\n)?[ \t]+(0x[\da-fA-F]+)[ \t]+(0x[\da-fA-F]+)"
               r"(?:[ \t]+load address[ \t]+(0x[\da-fA-F]+))?")
    for m in re.finditer(pattern, body, re.M):
        name, vma, size, lma = m.groups()
        n = int(size, 16)
        if not n or name.startswith((".debug", ".zdebug", ".comment", ".ARM.attributes", ".riscv.attributes", ".stab")):
            continue
        # GNU ld may still print a load address for implicit and NOLOAD BSS.
        if name.lower().lstrip(".").startswith(("bss", "sbss", "noinit", "heap", "stack", "_user_heap_stack")):
            lma = None
        assigned = []
        for address in (vma, lma):
            if address is None:
                continue
            start = int(address, 16)
            matches = [k for k in chosen if regions[k][0] <= start < sum(regions[k])]
            if len(matches) > 1:
                raise ValueError(f"Overlapping MEMORY regions for {name}")
            if matches:
                key = matches[0]
                spans[key].append((start, start + n))
                assigned.append(key)
            else:
                unclassified.append({"section": name, "address": address, "bytes": n})
        sections.append({"name": name, "bytes": n, "vma": vma, "lma": lma, "regions": assigned})
    if not any(spans.values()):
        raise ValueError("No output sections found in selected memory ranges")
    result = {}
    for key, ranges in spans.items():
        origin, capacity = regions[key]
        used = union_size(ranges)
        extent = max((end for _, end in ranges), default=origin) - origin
        result[key] = {"origin": hex(origin), "capacityBytes": capacity, "usedBytes": used,
                       "extentBytes": extent, "tailBytes": capacity - extent, "overflow": extent > capacity}
    return {"flashBytes": sum(result[k]["usedBytes"] for k in flash),
            "ramBytes": sum(result[k]["usedBytes"] for k in ram), "regions": result,
            "sections": sections, "unclassified": unclassified}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="action", required=True)
    pack = commands.add_parser("export")
    pack.add_argument("generated", type=Path)
    pack.add_argument("--sgl-source", type=Path)
    pack.add_argument("--lines", type=int)
    pack.add_argument("--buffers", type=int, choices=(1, 2))
    pack.add_argument("--heap", type=int)
    report = commands.add_parser("map")
    report.add_argument("file", type=Path)
    report.add_argument("--flash", default="FLASH")
    report.add_argument("--ram", default="RAM")
    args = parser.parse_args()
    if args.action == "export":
        result = export(args)
    else:
        result = analyze(args.file.read_text(encoding="utf-8", errors="replace"),
                         args.flash.split(","), args.ram.split(","))
    print(json.dumps(result, indent=2))
    return 2 if any(r["overflow"] for r in result.get("regions", {}).values()) else 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        sys.exit(str(error))

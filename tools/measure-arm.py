"""Relink the test-arm archive with a virtual display and sample its real SGL heap.

Requires arm-none-eabi-gcc and Python packages installed with
    py -m pip install "unicorn>=2.1,<3" pyelftools
Run tools/test-arm.ps1 -Generated generated -BuildDir arm-build first.
Example: py tools/measure-arm.py generated arm-build home setup review home

The measurement image is temporary. A separate configured display buffer and
the emulated stack are outside the SGL allocator. No board peripherals run.
The highest sampled usage includes the call boundaries and 10 ms steps.
Allocations freed within one call or task can be missed.
"""
import argparse
import json
from pathlib import Path
import re
import subprocess
import tempfile

from elftools.elf.elffile import ELFFile
from unicorn import Uc, UcError, UC_ARCH_ARM, UC_MODE_MCLASS, UC_MODE_THUMB, UC_PROT_EXEC, UC_PROT_READ, UC_PROT_WRITE
from unicorn.arm_const import UC_ARM_REG_LR, UC_ARM_REG_PC, UC_ARM_REG_R0, UC_ARM_REG_R1, UC_ARM_REG_SP, UC_CPU_ARM_CORTEX_M3

TOOLS = Path(__file__).resolve().parent
FLASH = 0x08000000
RAM = 0x20000000
STACK = RAM + 0x40000
STOP = FLASH + 0xFFFF0


def link(generated, build, pages, elf, cached, extra=()):
    source = (TOOLS.parent / "third_party/sgl/source").resolve()
    cache = build / "CMakeCache.txt"
    if cache.exists():
        match = re.search(r"^SGL_STUDIO_SOURCE:PATH=(.+)$", cache.read_text(encoding="utf8"), re.M)
        if match:
            source = Path(match[1]).resolve()
        home = re.search(r"^CMAKE_HOME_DIRECTORY:INTERNAL=(.+)$", cache.read_text(encoding="utf8"), re.M)
        if home and Path(home[1]).resolve() != (generated / "integration").resolve():
            raise RuntimeError("Generated directory does not match the supplied test-arm build")
    required = ["probe_start", "probe_stat", "probe_step", "ui_is_ready"]
    if cached:
        required.extend(["ui_loaded_pages", "ui_page_load_failed"])
    required.extend(extra)
    required.extend("ui_show_" + page for page in dict.fromkeys(pages))
    args = ["arm-none-eabi-gcc", "-mcpu=cortex-m3", "-mthumb", "-Os", "-ffunction-sections",
            "-fdata-sections", "-nostartfiles", "--specs=nosys.specs", "-Wl,--gc-sections",
            "-T", TOOLS / "link-test.ld"]
    for folder in [generated / "integration", generated, source, source / "include"]:
        args.extend(["-I", folder])
    args.extend("-Wl,-u," + name for name in required)
    subprocess.run([*args, TOOLS / "measure-arm.c", build / "libsgl_studio_ui.a", "-lm", "-o", elf], check=True)


def load(elf, timeout_us=5_000_000):
    cpu = Uc(UC_ARCH_ARM, UC_MODE_THUMB | UC_MODE_MCLASS)
    cpu.ctl_set_cpu_model(UC_CPU_ARM_CORTEX_M3)
    cpu.mem_map(FLASH, 0x100000, UC_PROT_READ | UC_PROT_EXEC)
    cpu.mem_map(RAM, STACK - RAM, UC_PROT_READ | UC_PROT_WRITE)
    with elf.open("rb") as stream:
        image = ELFFile(stream)
        for segment in image.iter_segments():
            if segment["p_type"] == "PT_LOAD" and segment["p_filesz"]:
                cpu.mem_write(segment["p_vaddr"], segment.data())
        symbols = {s.name: s["st_value"] for s in image.get_section_by_name(".symtab").iter_symbols()
                   if s.name and s["st_shndx"] != "SHN_UNDEF"}
    cpu.reg_write(UC_ARM_REG_SP, STACK)

    def call(name, arg=0):
        if name not in symbols:
            raise RuntimeError("Missing symbol " + name + ", rebuild the matching test-arm archive")
        cpu.reg_write(UC_ARM_REG_LR, STOP | 1)
        cpu.reg_write(UC_ARM_REG_R0, arg & 0xffffffff)
        cpu.reg_write(UC_ARM_REG_R1, (arg >> 32) & 0xffffffff)
        try:
            cpu.emu_start(symbols[name] | 1, STOP, timeout=timeout_us)
        except UcError as ex:
            raise RuntimeError(f"{name} at PC={cpu.reg_read(UC_ARM_REG_PC):#x}: {ex}") from ex
        if cpu.reg_read(UC_ARM_REG_PC) != STOP or cpu.reg_read(UC_ARM_REG_SP) != STACK:
            raise RuntimeError(f"{name} timeout or invalid return, PC={cpu.reg_read(UC_ARM_REG_PC):#x}")
        return cpu.reg_read(UC_ARM_REG_R0)
    call.cpu = cpu
    return call


def measure(call, pages, ms, cached):
    if call("probe_start"):
        raise RuntimeError("SGL initialization failed")
    data = {"heapBytes": call("probe_stat", 1), "engineBytes": call("probe_stat"), "settleMs": ms, "samples": []}

    def sample(name, fn):
        before = call("probe_stat")
        count = call("ui_loaded_pages") if cached else None
        flushes = call("probe_stat", 2)
        call(fn)
        immediate = call("probe_stat")
        after = call("ui_loaded_pages") if cached else None
        if cached and call("ui_page_load_failed"):
            raise RuntimeError(f"{name} page allocation failed. Heap in use {immediate} B, loaded pages {after}")
        if not call("ui_is_ready"):
            raise RuntimeError(f"{name} initialization failed, heap in use {immediate} B")
        peak = max(before, immediate)
        for t in range(0, ms, 10):
            call("probe_step", min(ms - t, 10))
            usage = call("probe_stat")
            if cached and call("ui_page_load_failed"):
                raise RuntimeError(f"{name} page allocation failed while settling. Heap in use {usage} B")
            if t == 0:
                first = usage
            peak = max(peak, usage)
        record = dict(page=name, beforeBytes=before, immediateBytes=immediate,
                                    firstStepBytes=first, settledBytes=usage, sampledPeakBytes=peak,
                                    flushCount=call("probe_stat", 2) - flushes)
        if cached:
            record.update(beforePages=count, immediatePages=after, loadedPages=call("ui_loaded_pages"))
        data["samples"].append(record)

    sample("ui_init", "ui_init")
    for page in pages:
        sample(page, "ui_show_" + page)
    return data


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("generated", type=Path)
    parser.add_argument("build", type=Path)
    parser.add_argument("pages", nargs="*")
    parser.add_argument("--settle-ms", type=int, default=100)
    args = parser.parse_args()
    if not 1 <= args.settle_ms <= 60000:
        parser.error("--settle-ms must be 1..60000")
    header = (args.generated / "ui.h").read_text(encoding="utf-8-sig")
    cached = bool(re.search(r"^#define\s+UI_HAS_PAGE_CACHE\s+1\b", header, re.M))
    names = re.findall(r"void\s+ui_show_([A-Za-z0-9_]+)\s*\(void\)", header)
    for page in args.pages:
        if page not in names:
            parser.error(f"Unknown page {page}. Options: {names}")
    pages = args.pages or names
    with tempfile.TemporaryDirectory() as folder:
        elf = Path(folder) / "measure.elf"
        link(args.generated.resolve(), args.build.resolve(), pages, elf, cached)
        print(json.dumps(measure(load(elf), pages, args.settle_ms, cached), indent=2))


if __name__ == "__main__":
    main()

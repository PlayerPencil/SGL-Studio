"""Regression tests for GNU ld region accounting."""
import unittest
from firmware import analyze

MAP = """
Memory Configuration
Name Origin Length Attributes
ROM 0x08000000 0x00000100 xr
SRAM 0x20000000 0x00000080 xrw
CCM 0x10000000 0x00000010 rw
Linker script and memory map

.text 0x08000000 0x20
 .text.foo 0x08000000 0x10 foo.o
.alias 0x08000010 0x04
.data 0x20000000 0x08 load address 0x08000028
.bss 0x20000008 0x30 load address 0x08000030
.long_section_name
                0x10000000 0x10
.external 0x60000000 0x08
.debug_info 0x00000000 0xff00
"""


class FirmwareTests(unittest.TestCase):
    def test_map(self):
        result = analyze(MAP, ["ROM"], ["SRAM", "CCM"])
        self.assertEqual(result["flashBytes"], 40)
        self.assertEqual(result["ramBytes"], 72)
        self.assertEqual(result["regions"]["ROM"]["extentBytes"], 48)
        self.assertEqual(result["regions"]["CCM"]["tailBytes"], 0)
        self.assertEqual([s["section"] for s in result["unclassified"]], [".external"])

    def test_overflow_and_errors(self):
        result = analyze(MAP.replace("0x10000000 0x10", "0x10000000 0x11"), ["ROM"], ["CCM"])
        self.assertTrue(result["regions"]["CCM"]["overflow"])
        with self.assertRaises(ValueError):
            analyze(MAP, ["BAD"], ["CCM"])
        with self.assertRaises(ValueError):
            analyze("bad map", ["ROM"], ["CCM"])


if __name__ == "__main__":
    unittest.main()


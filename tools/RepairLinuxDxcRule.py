import re
import sys
from pathlib import Path

path = Path(sys.argv[1])
source = path.read_text()
pattern = r"(?m)^build tools/clang/lib/CodeGen/CMakeFiles/clangCodeGen\.dir/CGHLSLMS\.cpp\.o:[^\n]*\n(?:[ ]+[^\n]*\n)*"
blocks = list(re.finditer(pattern, source))
if len(blocks) != 1:
    raise SystemExit("Expected exactly one CGHLSLMS.cpp object rule")
block = blocks[0]
flags = re.findall(r"(?m)^  FLAGS = (.*)$", block.group())
if len(flags) != 1 or "-O3" not in flags[0].split():
    raise SystemExit("Expected the original Release optimization flags")
if "-fno-if-conversion" not in flags[0].split():
    replacement = block.group().replace("  FLAGS = " + flags[0], "  FLAGS = " + flags[0] + " -fno-if-conversion", 1)
    updated = source[:block.start()] + replacement + source[block.end():]
    temporary = path.with_suffix(".hlsx-repair.tmp")
    temporary.write_text(updated)
    temporary.replace(path)
print("Verified GCC workaround on CGHLSLMS.cpp only")

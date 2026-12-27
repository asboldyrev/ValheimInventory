from pathlib import Path
import struct
import zlib
import zipfile
import json

root = Path(__file__).parent
manifest = json.loads((root / "manifest.json").read_text())

def chunk(kind, data):
    return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xffffffff)

rows = bytearray()
for y in range(256):
    rows.append(0)
    for x in range(256):
        c = (23, 22, 17)
        if 14 <= x <= 241 and 14 <= y <= 241:
            c = (37, 33, 27)
            if min(x-14, 241-x, y-14, 241-y) < 3:
                c = (136, 112, 74)
        for iy in range(3):
            for ix in range(3):
                dx, dy = x-(39+ix*61), y-(39+iy*61)
                if 0 <= dx < 55 and 0 <= dy < 55:
                    c = (55, 48, 37) if min(dx, dy, 54-dx, 54-dy) > 2 else (168, 137, 88)
                    if iy == 2 and ix > 0 and 11 <= dx <= 43 and 11 <= dy <= 43:
                        c = (196, 159, 97)
        rows.extend(c)
icon = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", 256, 256, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b"")
dist = root / "dist"
dist.mkdir(exist_ok=True)
out = dist / ("asboldyrev-ValheimInventory-" + manifest["version_number"] + ".zip")
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for name in ("manifest.json", "README.md", "LICENSE", "CHANGELOG.md", "THIRD_PARTY_NOTICES.md"):
        z.write(root / name, name)
    z.writestr("icon.png", icon)
    z.write(root / "src/bin/Release/net462/ValheimInventory.dll", "plugins/ValheimInventory.dll")
with zipfile.ZipFile(out) as z:
    assert z.testzip() is None
    assert set(z.namelist()) == {"manifest.json", "README.md", "LICENSE", "CHANGELOG.md", "THIRD_PARTY_NOTICES.md", "icon.png", "plugins/ValheimInventory.dll"}
print(out)

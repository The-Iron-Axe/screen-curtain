import math
import struct
import zlib
from pathlib import Path


def chunk(kind, data):
    return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data) & 0xffffffff)


def png(size):
    raw = bytearray()
    for y in range(size):
        raw.append(0)
        for x in range(size):
            u, v = (x + .5) / size, (y + .5) / size
            dx, dy = max(.15 - u, 0, u - .85), max(.15 - v, 0, v - .85)
            rgba = (18, 22, 29, 255) if dx * dx + dy * dy < .13 ** 2 else (0, 0, 0, 0)
            if .18 < u < .82 and .23 < v < .73:
                rgba = (78, 93, 111, 255)
            if .23 < u < .77 and .28 < v < .68:
                rgba = (0, 0, 0, 255)
            if .44 < u < .56 and .73 < v < .81 or .32 < u < .68 and .80 < v < .84:
                rgba = (78, 93, 111, 255)
            if (.15 < u < .36 and .20 < v < .25) or (.15 < u < .20 and .20 < v < .41):
                rgba = (91, 225, 192, 255)
            if (.64 < u < .85 and .71 < v < .76) or (.80 < u < .85 and .55 < v < .76):
                rgba = (91, 225, 192, 255)
            raw.extend(rgba)
    return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', size, size, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw)) + chunk(b'IEND', b'')


sizes = [16, 32, 48, 256]
blobs = [png(n) for n in sizes]
header = struct.pack('<HHH', 0, 1, len(sizes))
offset = 6 + len(sizes) * 16
entries = []
for size, blob in zip(sizes, blobs):
    entries.append(struct.pack('<BBBBHHII', size % 256, size % 256, 0, 0, 1, 32, len(blob), offset))
    offset += len(blob)
(Path(__file__).resolve().parents[2] / 'src/Assets/ScreenCurtain.ico').write_bytes(header + b''.join(entries) + b''.join(blobs))

"""Draws heightmap.png, the height map of the terrain example (samples/blitz/terrain).

    python make-terrain.py [output file]

Needs Python 3 with numpy and nothing else; no network. Deterministic (fixed seed). A 256 x 256 grey-scale picture
(a power of two, as LoadTerrain wants): soft hills from three octaves of value noise, a bowl in the middle to start
in, and lowered edges. White is high, black is low.
"""
import os
import struct
import sys
import zlib

import numpy as np

SIZE = 256


def smooth_noise(rng, cells):
    """Value noise with `cells` lattice cells a side, cosine-interpolated, tiling is not needed."""
    lattice = rng.random((cells + 1, cells + 1))
    t = np.linspace(0, cells, SIZE, endpoint=False)
    i = t.astype(int)
    f = t - i
    f = (1 - np.cos(f * np.pi)) / 2
    top = lattice[np.ix_(i, i)] * (1 - f)[None, :] + lattice[np.ix_(i, i + 1)] * f[None, :]
    bottom = lattice[np.ix_(i + 1, i)] * (1 - f)[None, :] + lattice[np.ix_(i + 1, i + 1)] * f[None, :]
    return top * (1 - f)[:, None] + bottom * f[:, None]


def height_map():
    rng = np.random.default_rng(20261210)
    h = 0.6 * smooth_noise(rng, 4) + 0.3 * smooth_noise(rng, 8) + 0.1 * smooth_noise(rng, 16)
    h = (h - h.min()) / (h.max() - h.min())
    y, x = np.mgrid[0:SIZE, 0:SIZE] / (SIZE - 1) * 2 - 1
    r = np.sqrt(x * x + y * y)
    bowl = np.clip(1 - r / 0.35, 0, 1) ** 2          # flattens and lowers the middle
    edge = np.clip((r - 0.8) / 0.2, 0, 1) ** 2        # lowers the border
    h = h * (1 - 0.6 * bowl) * (1 - 0.8 * edge)
    h = (h - h.min()) / (h.max() - h.min())
    return np.round(h * 255).astype(np.uint8)


def write_png(path, pixels):
    rows = b"".join(b"\0" + row.tobytes() for row in pixels)

    def chunk(tag, data):
        body = tag + data
        return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF)

    height, width = pixels.shape
    png = (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 0, 0, 0, 0))
           + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))
    with open(path, "wb") as f:
        f.write(png)


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
        os.path.dirname(os.path.abspath(__file__)), "..", "..", "samples", "blitz", "terrain", "media", "heightmap", "heightmap.png")
    write_png(out, height_map())
    print(out)

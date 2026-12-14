"""Draws the island demo's generated media (samples/blitz/island/media): the heightmap, the terrain layer masks,
and the textures no download supplies (grass, the wet-stone specular map, the Bolt emblem with its normal map,
seaweed, a soft glow for flames and drips).

    python tools/IslandMedia/make_island_media.py [media folder]

Needs Python 3 with numpy and nothing else; no network. Deterministic: the same pixels on every run (fixed seeds;
the PNG bytes, written here with zlib level 9, can differ with the zlib build). The outputs are committed, each in
the folder of its own (media/grass, media/glow, ...); this script documents and remakes them.

The cave's axis and the brook's course below are the same numbers as the Data lines in samples/blitz/island/src/world.bb
(CavePath, BrookPath) and are splined the same way: change both together. So are the volcano's middle and its rim's
radius (VOLCANO_X, VOLCANO_Z, VOLCANO_RIM): world.bb lays boulders and green on it by them.
"""
import os
import struct
import sys
import zlib

import numpy as np

# ---------------------------------------------------------------- shared with world.bb

GRID = 193            # heightmap pixels a side (192 cells)
CELL = 1.5            # metres per cell: the terrain spans -144..144 in x and z
HEIGHT_MIN = -16.0    # heights are stored as (h - HEIGHT_MIN) / HEIGHT_SPAN * 65535, red the high byte, green the low
HEIGHT_SPAN = 64.0
CAVE_FLOOR = 14.0     # the cave's flat floor
BEACH_FROM = 17.0     # metres inland from the sea's edge where grass may begin (world.bb's header)

# the cave's axis from outside the mouth to its far end: x, z, half width, half height
CAVE_PATH = [
    (15.95, -12.8, 2.4, 2.6),
    (14.0, -4.0, 2.4, 2.6),
    (12.0, 5.0, 2.2, 2.4),
    (10.0, 14.0, 2.6, 2.8),
    (4.0, 19.5, 5.5, 4.2),
    (-4.0, 22.5, 8.5, 6.0),
    (-12.0, 23.5, 9.0, 6.5),
    (-19.0, 23.0, 6.0, 4.5),
    (-24.0, 22.5, 0.6, 0.6),
]
CAVE_STEPS = 8        # spline samples per stretch

# the brook outside the cave, from the mouth to the sea: x, z
BROOK_PATH = [
    (15.95, -12.8), (18.5, -22.0), (21.0, -32.0), (25.0, -43.0), (25.0, -55.0), (30.0, -66.0),
    (34.0, -77.0), (36.5, -87.0), (38.0, -97.0), (39.0, -106.0),
]
BROOK_STEPS = 8

# the volcano on the hill's top: its crater's middle, the rim's radius (the crest; it wobbles round this), how high the
# crest stands and the crater's floor; beyond the rim its flanks fall away like a cone and blend into the hill
VOLCANO_X, VOLCANO_Z = -19.0, 32.0
VOLCANO_RIM = 11.0
VOLCANO_TOP = 51.0
VOLCANO_FLOOR = 43.5
VOLCANO_REACH = 42.0  # metres from the middle where the hill is the old one again
VOLCANO_NOTCH = -72.0  # the rim dips here (degrees, 0 east, 90 north) and stands highest opposite: the near side
                       # seen from the sea at the last stop, where the notch shows the crater's far wall through it


def catmull(p0, p1, p2, p3, t):
    """Catmull-Rom between p1 and p2 (the formula of world.bb's Spline#)."""
    return 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                  + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t)


def spline(points, steps):
    """The polyline through the control points, `steps` samples per stretch, the last point included."""
    pts = np.array(points, dtype=np.float64)
    out = []
    n = len(pts)
    for i in range(n - 1):
        p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, n - 1)]
        for s in range(steps):
            out.append(catmull(p0, p1, p2, p3, s / steps))
    out.append(pts[-1])
    return np.array(out)


# ---------------------------------------------------------------- helpers

def write_png(path, pixels):
    """Writes an (h, w, 3 or 4) uint8 array as an 8-bit PNG (no filtering, one IDAT, zlib level 9)."""
    h, w, c = pixels.shape
    raw = np.zeros((h, w * c + 1), dtype=np.uint8)
    raw[:, 1:] = pixels.reshape(h, w * c)

    def chunk(kind, data):
        body = kind + data
        return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF)

    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2 if c == 3 else 6, 0, 0, 0)))
        f.write(chunk(b"IDAT", zlib.compress(raw.tobytes(), 9)))
        f.write(chunk(b"IEND", b""))
    print(f"{os.path.relpath(path)}: {w}x{h}, {os.path.getsize(path)} bytes")


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def value_noise(size, cells, rng):
    """Tiling value noise in 0..1: a `cells` x `cells` lattice of random values, smoothly interpolated."""
    lattice = rng.random((cells, cells))
    u = np.arange(size) * cells / size
    i = u.astype(int)
    f = u - i
    f = f * f * (3 - 2 * f)
    i1 = (i + 1) % cells
    a = lattice[np.ix_(i, i)]
    b = lattice[np.ix_(i, i1)]
    c = lattice[np.ix_(i1, i)]
    d = lattice[np.ix_(i1, i1)]
    fx = f[None, :]
    fy = f[:, None]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(size, cells, octaves, rng):
    """Tiling fractal noise, about 0..1."""
    total = np.zeros((size, size))
    amplitude, weight = 1.0, 0.0
    for _ in range(octaves):
        total += amplitude * value_noise(size, cells, rng)
        weight += amplitude
        amplitude *= 0.5
        cells *= 2
    return total / weight


def blur(a, radius, wrap=True):
    """A box blur of `radius` pixels, run three times (close to a Gaussian)."""
    for _ in range(3):
        for axis in (0, 1):
            acc = np.zeros_like(a)
            for k in range(-radius, radius + 1):
                if wrap:
                    acc += np.roll(a, k, axis=axis)
                else:
                    idx = np.clip(np.arange(a.shape[axis]) + k, 0, a.shape[axis] - 1)
                    acc += np.take(a, idx, axis=axis)
            a = acc / (2 * radius + 1)
    return a


def normal_map(height, strength, wrap=True):
    """A tangent-space normal map of a height picture: red towards the right, green up, 128 flat."""
    if wrap:
        dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5
        dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5
    else:
        dy, dx = np.gradient(height)
    nx, ny, nz = -dx * strength, dy * strength, np.ones_like(height)   # rows run down, green is up
    length = np.sqrt(nx * nx + ny * ny + nz * nz)
    rgb = np.stack([nx / length, ny / length, nz / length], axis=-1)
    return np.clip(np.rint(128 + 127 * rgb), 0, 255).astype(np.uint8)


def to_bytes(a):
    return np.clip(np.rint(a * 255), 0, 255).astype(np.uint8)


def distance_to_polyline(x, z, pts):
    """For every grid point: the distance to the polyline and the index (with fraction) of the nearest place on it."""
    best = np.full(x.shape, 1e9)
    where = np.zeros(x.shape)
    for i in range(len(pts) - 1):
        ax, az = pts[i][0], pts[i][1]
        bx, bz = pts[i + 1][0], pts[i + 1][1]
        dx, dz = bx - ax, bz - az
        t = np.clip(((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz), 0.0, 1.0)
        d = np.hypot(x - (ax + t * dx), z - (az + t * dz))
        closer = d < best
        best = np.where(closer, d, best)
        where = np.where(closer, i + t, where)
    return best, where


# ---------------------------------------------------------------- the terrain

def cover(h, patchy, d, brook_distance, near_mouth):
    """The island's grass, rock and plant masks (0..1) for the heights h."""
    gz, gx = np.gradient(h, CELL)
    slope = np.hypot(gx, gz)
    grass = smooth(1.2, 3.0, h + (patchy - 0.5) * 1.5) * (1 - smooth(0.55, 0.9, slope))
    grass *= 1 - 0.85 * (1 - smooth(1.2, 3.0, brook_distance))          # a sandy, stony bed
    # a wide beach: no grass for the first BEACH_FROM metres inland (the parasols stand there, world.bb's MakeBeach),
    # its edge wavering by the same patchy noise; the sea's edge and the heights are not changed
    grass *= smooth(BEACH_FROM, BEACH_FROM + 6, d + (patchy - 0.5) * 6)
    rock = np.maximum(smooth(0.6, 1.0, slope), smooth(27, 32, h + (patchy - 0.5) * 6))
    rock = np.maximum(rock, near_mouth * 0.9)
    rock = np.maximum(rock, 0.35 * (1 - smooth(0.8, 2.5, brook_distance)) * (h > 0.3))
    plants = grass * (1 - smooth(0.35, 0.6, slope)) * smooth(3.0, 5.5, brook_distance) * (1 - near_mouth) \
        * (1 - rock) * smooth(1.8, 3.0, h)
    return grass, rock, plants


def make_volcano(x, z, h, rng):
    """The hill's round top made a small extinct volcano: a crest round a crater with a flat floor, its walls steep
    inside, its flanks falling away like a cone with shallow gullies down them, the whole fading into the old hill at
    VOLCANO_REACH. Returns the new heights and what volcano_cover needs."""
    dx, dz = x - VOLCANO_X, z - VOLCANO_Z
    r = np.hypot(dx, dz)
    a = np.arctan2(dz, dx)
    rim_r = VOLCANO_RIM * (1 + 0.08 * np.sin(3 * a + 0.7) + 0.05 * np.sin(5 * a + 2.1))
    rim_h = VOLCANO_TOP + 1.5 * np.sin(a - np.radians(VOLCANO_NOTCH + 180)) + 0.6 * np.sin(5 * a + 1.3)
    gap = np.angle(np.exp(1j * (a - np.radians(VOLCANO_NOTCH))))                  # radians from the notch, -pi..pi
    rim_h -= 4.0 * np.exp(-(gap / 0.32) ** 2)
    q = r / rim_r
    inside = VOLCANO_FLOOR + (rim_h - VOLCANO_FLOOR) * q ** 4                    # a flat floor, walls rising to the crest
    out = np.maximum(r - rim_r, 0)
    outside = rim_h - 1.15 * out + 0.009 * out ** 2                              # the cone, flattening as it goes down
    outside = np.where(r < rim_r, rim_h + 1.15 * (rim_r - r), outside)            # (carried on inside, to be cut away)
    k = 1.0                                                                      # a smooth minimum: a rounded crest
    t = np.clip(0.5 + 0.5 * (outside - inside) / k, 0, 1)
    top = outside + (inside - outside) * t - k * t * (1 - t)
    flank = smooth(0, 4, r - rim_r) * (1 - smooth(20, 38, r))
    gullies = (0.5 + 0.5 * np.cos(13 * a + 2.0 * np.sin(3 * a))) ** 3              # shallow runnels down the flanks
    top -= 0.9 * gullies * flank
    rough = fbm(GRID, 24, 3, rng) - 0.5
    top += rough * 0.8 * (1 - smooth(VOLCANO_REACH - 10, VOLCANO_REACH, r))
    w = 1 - smooth(VOLCANO_REACH - 12, VOLCANO_REACH, r)
    new = h + (top - h) * w
    return new, {"r": r, "rim_r": rim_r, "gullies": gullies, "w": w,
                 "rim_mask": np.abs(r - rim_r) < 0.75, "floor_mask": r < 0.4 * VOLCANO_RIM}


def volcano_cover(h, grass, rock, volcano, rng):
    """Bare rock round the crest and down the crater's walls, loose stones (scree) on the floor and down the upper
    flanks in tongues along the gullies, and patches of green coming up between them to the rim, where world.bb puts
    its shrubs and little palms. The three are made to share each place out (grass and rock are drawn in either order,
    whichever surface the camera finds farther comes first, so overlapping masks would change with the view)."""
    r, rim_r, gullies, w = volcano["r"], volcano["rim_r"], volcano["gullies"], volcano["w"]
    noise = fbm(GRID, 20, 3, rng) - 0.5
    gz, gx = np.gradient(h, CELL)
    slope = np.hypot(gx, gz)
    crest = 1 - smooth(1.2, 3.5, np.abs(r - rim_r) + noise * 3)
    walls = (r < rim_r) * smooth(0.45, 0.8, slope)
    bare = np.maximum(crest, walls) * smooth(0.3, 0.6, w)
    loose = (1 - smooth(rim_r + 6, rim_r + 18, r - gullies * 7 + noise * 9))       # tongues reaching down the gullies
    loose = np.maximum(loose, (r < rim_r) * 1.0)                                   # the crater's floor
    green = smooth(0.02, 0.12, noise + 0.12 * (r - rim_r) / VOLCANO_RIM) * (r > rim_r + 1.5)
    loose = loose * (1 - green) * smooth(0.3, 0.6, w)
    v_rock = np.maximum(bare, smooth(1.05, 1.4, slope))                           # and wherever it is steepest
    v_scree = loose * (1 - v_rock)
    v_grass = (1 - v_rock) * (1 - v_scree)
    inside = smooth(0.0, 0.2, w)                     # 0 on the old hill, 1 on the volcano
    grass = grass + (v_grass - grass) * inside
    rock = rock + (v_rock - rock) * inside
    scree = v_scree * inside
    return grass, rock, scree


def terrain(folder):
    rng = np.random.default_rng(20261204)
    idx = np.arange(GRID)
    x = ((idx - (GRID - 1) / 2) * CELL)[None, :].repeat(GRID, axis=0)
    z = (((GRID - 1) / 2 - idx) * CELL)[:, None].repeat(GRID, axis=1)   # row 0 is the north edge

    # the coast: a wobbly circle; d is the distance inland from it
    angle = np.arctan2(z, x)
    coast = 92 + 10 * np.sin(3 * angle + 1.0) + 6 * np.sin(5 * angle + 2.3) + 4 * np.sin(7 * angle)
    d = coast - np.hypot(x, z * 1.05)
    inland = np.maximum(d, 0)
    offshore = np.maximum(-d, 0)
    h = np.where(d > 0, 0.07 * np.minimum(inland, 25) + 0.05 * np.maximum(inland - 25, 0),
                 -(0.06 * offshore + (offshore / 22) ** 2))
    h = np.maximum(h, -11.0)

    # the hill the cave is in, a lower one to the east, and rolling ground
    h += 34 * np.exp(-((x + 18) ** 2 + (z - 34) ** 2) / 38 ** 2) * smooth(0, 30, d)
    h += 9 * np.exp(-((x - 52) ** 2 + (z - 8) ** 2) / 24 ** 2) * smooth(0, 25, d)
    h += 8 * np.exp(-(x ** 2 + (z + 10) ** 2) / 60 ** 2) * smooth(0, 30, d)       # the slope the brook runs down
    rolling = fbm(GRID, 6, 4, rng)[:GRID, :GRID] - 0.5
    h += rolling * 5.0 * smooth(4, 40, d) + (fbm(GRID, 24, 2, rng) - 0.5) * 0.5 * smooth(-30, 0, d)

    # rock over the cave: at least 2.5 m above its roof, falling away outside it at a slope of 1.3; nothing is asked
    # for the first metres behind the mouth, which is how the mouth opens in the hillside
    cave = spline(CAVE_PATH, CAVE_STEPS)
    travelled = np.concatenate([[0.0], np.cumsum(np.hypot(np.diff(cave[:, 0]), np.diff(cave[:, 1])))])
    mouth = travelled[CAVE_STEPS]                   # the second control point is the mouth
    for (cx, cz, rw, rh), run in zip(cave, travelled):
        if run - mouth < 2.5:
            continue
        need = CAVE_FLOOR + 1.3 * rh + 2.5 - 1.3 * np.maximum(np.hypot(x - cx, z - cz) - rw - 1.0, 0)
        h = np.maximum(h, need)

    # level ground in front of the mouth, a little below the cave's floor
    front, _ = distance_to_polyline(x, z, [CAVE_PATH[0][:2], BROOK_PATH[1]])
    h = np.where(front < 9, np.minimum(h, CAVE_FLOOR - 0.1 + 1.0 * np.maximum(front - 3.5, 0)), h)

    # the brook's bed: never rising on its way down, flat 1.7 m either side, banks fading out at 3.6 m
    brook = spline(BROOK_PATH, BROOK_STEPS)
    col = np.clip(np.rint(brook[:, 0] / CELL + (GRID - 1) / 2).astype(int), 0, GRID - 1)
    row = np.clip(np.rint((GRID - 1) / 2 - brook[:, 1] / CELL).astype(int), 0, GRID - 1)
    bed = np.minimum.accumulate(np.minimum(h[row, col], CAVE_FLOOR - 0.1)) - 0.9
    brook_distance, brook_where = distance_to_polyline(x, z, brook)
    lower = np.floor(brook_where).astype(int)
    upper = np.minimum(lower + 1, len(bed) - 1)
    bed_here = bed[lower] + (bed[upper] - bed[lower]) * (brook_where - lower)
    carve = 1 - smooth(1.7, 3.6, brook_distance)
    carve = np.where(bed_here < h, carve, 0)        # the bed only ever lowers the ground
    h = h + (bed_here - h) * carve

    # ---- the volcano on the top (its own noise: the numbers drawn from rng below stay as they were)
    hill = h
    h, volcano = make_volcano(x, z, h, np.random.default_rng(20261214))
    for (cx, cz, rw, rh), run in zip(cave, travelled):          # the rock over the cave, as above
        if run - mouth < 2.5:
            continue
        h = np.maximum(h, CAVE_FLOOR + 1.3 * rh + 2.5 - 1.3 * np.maximum(np.hypot(x - cx, z - cz) - rw - 1.0, 0))

    # ---- layers: red grass, green rock, blue where plants may stand; scree.png where loose stones lie
    patchy = fbm(GRID, 16, 3, rng)
    cave_distance, cave_where = distance_to_polyline(x, z, cave[:, :2])
    near_mouth = (1 - smooth(5, 10, cave_distance)) * (cave_where < 3 * CAVE_STEPS)
    # where plants may stand is worked out on the hill as it was before the volcano: the island's plants are placed by
    # the program's random numbers, drawn one after another, and one plant moved would move every one after it
    _, _, plants = cover(hill, patchy, d, brook_distance, near_mouth)
    grass, rock, _ = cover(h, patchy, d, brook_distance, near_mouth)
    grass, rock, scree = volcano_cover(h, grass, rock, volcano, np.random.default_rng(20261215))

    stored = np.clip(np.rint((h - HEIGHT_MIN) / HEIGHT_SPAN * 65535), 0, 65535).astype(np.uint32)
    height_png = np.zeros((GRID, GRID, 3), dtype=np.uint8)
    height_png[..., 0] = stored >> 8
    height_png[..., 1] = stored & 255
    write_png(os.path.join(folder, "terrain", "height.png"), height_png)
    write_png(os.path.join(folder, "terrain", "layers.png"),
              np.stack([to_bytes(grass), to_bytes(rock), to_bytes(plants)], axis=-1))
    grey = to_bytes(scree)
    write_png(os.path.join(folder, "terrain", "scree.png"), np.stack([grey, grey, grey], axis=-1))
    print(f"  volcano: rim {h[volcano['rim_mask']].min():.1f} .. {h[volcano['rim_mask']].max():.1f} m, "
          f"crater floor {h[volcano['floor_mask']].min():.1f} m")
    print(f"  heights {h.min():.2f} .. {h.max():.2f} m; brook bed " + " ".join(f"{b:.1f}" for b in bed[::BROOK_STEPS]))


# ---------------------------------------------------------------- textures

def grass(folder):
    rng = np.random.default_rng(11)
    size = 512
    broad = fbm(size, 4, 4, rng)
    fine = fbm(size, 64, 3, rng)
    # short blades: fine noise stretched along one diagonal
    blades = value_noise(size, 128, rng)
    blades = (blades + np.roll(blades, (2, 1), axis=(0, 1)) + np.roll(blades, (4, 2), axis=(0, 1))) / 3
    shade = 0.55 + 0.4 * (broad - 0.5) + 0.5 * (fine - 0.5) + 0.7 * (blades - 0.5)
    dry = smooth(0.55, 0.75, fbm(size, 8, 3, rng))                     # yellowed patches
    r = (0.25 + 0.13 * dry) * shade * 1.3
    g = (0.40 + 0.03 * dry) * shade * 1.3
    b = (0.15 + 0.01 * dry) * shade * 1.3
    write_png(os.path.join(folder, "grass", "grass.png"), np.stack([to_bytes(r), to_bytes(g), to_bytes(b)], axis=-1))
    write_png(os.path.join(folder, "grass", "grass_n.png"), normal_map(blur(fine + blades, 1), 6.0))


def wet_specular(folder):
    """How wet a stone is: bright (shiny) in runs and pools, dark where dry."""
    rng = np.random.default_rng(12)
    size = 512
    pools = smooth(0.42, 0.62, fbm(size, 6, 4, rng))
    streaks = value_noise(size, 32, rng)
    for k in range(1, 24):                                             # smear downwards: water runs
        streaks = np.maximum(streaks, np.roll(streaks, 1, axis=0) * 0.97)
    streaks = smooth(0.80, 0.97, streaks)
    wet = np.clip(0.12 + 0.75 * np.maximum(pools, streaks * 0.9) + 0.15 * (fbm(size, 64, 2, rng) - 0.5), 0, 1)
    grey = to_bytes(wet)
    write_png(os.path.join(folder, "wet-stone", "wet_spec.png"), np.stack([grey, grey, grey], axis=-1))


def inside_polygon(px, py, polygon):
    inside = np.zeros(px.shape, dtype=bool)
    n = len(polygon)
    for i in range(n):
        x0, y0 = polygon[i]
        x1, y1 = polygon[(i + 1) % n]
        crosses = ((y0 > py) != (y1 > py)) & (px < (x1 - x0) * (py - y0) / (y1 - y0 + 1e-12) + x0)
        inside ^= crosses
    return inside


def emblem(folder):
    """The Bolt emblem: a coin with a raised rim, a ring of studs and a lightning bolt, with its normal map."""
    rng = np.random.default_rng(13)
    size = 512
    c = (np.arange(size) + 0.5) / size * 2 - 1
    px = c[None, :].repeat(size, axis=0)
    py = -c[:, None].repeat(size, axis=1)          # up is positive
    r = np.hypot(px, py)

    bolt = [(0.10, 0.62), (-0.34, -0.06), (-0.06, -0.06), (-0.20, -0.64), (0.36, 0.12), (0.06, 0.12), (0.30, 0.62)]
    bolt_mask = inside_polygon(px, py, bolt).astype(float)
    rim = ((r > 0.84) & (r < 0.97)).astype(float)
    ring = ((r > 0.74) & (r < 0.77)).astype(float)
    studs = np.zeros_like(r)
    for k in range(24):
        a = k * np.pi / 12
        studs = np.maximum(studs, (np.hypot(px - 0.805 * np.cos(a), py - 0.805 * np.sin(a)) < 0.022).astype(float))

    height = blur(bolt_mask, 5, wrap=False) * 1.0 + blur(rim, 4, wrap=False) * 0.8 \
        + blur(ring, 2, wrap=False) * 0.4 + blur(studs, 2, wrap=False) * 0.5
    height += (fbm(size, 48, 3, rng) - 0.5) * 0.06 * (r < 0.97)            # a hammered face
    coin = (r < 0.985).astype(float)
    height *= blur(coin, 2, wrap=False)

    raised = np.clip(height, 0, 1)
    wear = fbm(size, 10, 4, rng)
    r_ = 0.80 + 0.20 * raised - 0.10 * wear
    g_ = 0.58 + 0.24 * raised - 0.12 * wear
    b_ = 0.14 + 0.16 * raised - 0.05 * wear
    dark = 1 - 0.35 * np.clip(blur(bolt_mask + rim + studs, 7, wrap=False) - (bolt_mask + rim + studs), 0, 1)
    rgb = np.stack([r_ * dark, g_ * dark, b_ * dark], axis=-1) * coin[..., None] \
        + np.array([0.35, 0.24, 0.05]) * (1 - coin[..., None])
    write_png(os.path.join(folder, "emblem", "emblem.png"), to_bytes(rgb))
    write_png(os.path.join(folder, "emblem", "emblem_n.png"), normal_map(height, 9.0, wrap=False))


def seaweed(folder):
    """Fronds on black with alpha: a few wavy ribbons growing from the bottom edge."""
    rng = np.random.default_rng(14)
    w, h = 256, 512
    col = np.arange(w)[None, :].repeat(h, axis=0).astype(float)
    up = (h - 1 - np.arange(h))[:, None].repeat(w, axis=1) / (h - 1)      # 0 at the bottom, 1 at the top
    alpha = np.zeros((h, w))
    shade = np.zeros((h, w))
    for k in range(7):
        base = 28 + k * 33 + rng.uniform(-8, 8)
        tall = rng.uniform(0.55, 0.98)
        sway = rng.uniform(10, 26)
        phase = rng.uniform(0, 6.28)
        waves = rng.uniform(1.2, 2.4)
        centre = base + sway * np.sin(up * waves * 6.28 + phase) * up
        half = (9.0 + 4.0 * np.sin(up * 9 + phase)) * np.clip(1 - up / tall, 0, 1) ** 0.6
        across = np.abs(col - centre)
        frond = np.clip(half - across, 0, 1) * (up < tall)
        rib = 1 - 0.45 * np.clip(1 - across / 1.6, 0, 1)                   # a darker midrib
        tone = (0.75 + 0.25 * rng.random()) * (0.65 + 0.35 * up) * rib
        shade = np.where(frond > alpha, tone, shade)
        alpha = np.maximum(alpha, frond)
    rgb = np.stack([shade * 0.34, shade * 0.52, shade * 0.20], axis=-1)
    rgb = np.maximum(rgb, 0.02) * (alpha[..., None] > 0.5)               # not black where it shows, black elsewhere
    rgba = np.concatenate([to_bytes(rgb), to_bytes((alpha > 0.5).astype(float))[..., None]], axis=-1)
    write_png(os.path.join(folder, "seaweed", "seaweed.png"), rgba)


def glow(folder):
    """A soft round glow on black, for flames, the gold's shine and falling drops (drawn added)."""
    size = 64
    c = (np.arange(size) + 0.5) / size * 2 - 1
    r = np.hypot(c[None, :], c[:, None])
    v = np.clip(1 - r, 0, 1) ** 2.2
    grey = to_bytes(v)
    write_png(os.path.join(folder, "glow", "glow.png"), np.stack([grey, grey, grey], axis=-1))


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "..", "..", "samples", "blitz", "island", "media")
    folder = os.path.normpath(folder)
    terrain(folder)
    grass(folder)
    wet_specular(folder)
    emblem(folder)
    seaweed(folder)
    glow(folder)


if __name__ == "__main__":
    main()

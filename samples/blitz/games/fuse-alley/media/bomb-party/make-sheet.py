"""Makes sheet.png, the game's frames, from Bomb Party's sprite sheet (bomb_party_v4.png, 16 x 16 cells).

    python make-sheet.py            (in this folder; needs Pillow)

Every frame is a 16 x 16 cell scaled twice with nearest neighbour, so 32 x 32, in rows of 8 (src/media.bb loads them
with LoadAnimImage and names the frames). Added here: the side frames mirrored for walking left, and the vertical
flame pieces turned from the horizontal ones. The transparent background becomes black, the mask colour Blitz uses.
"""
from PIL import Image

src = Image.open("bomb_party_v4.png").convert("RGBA")


def cell(col, row):
    """The 16 x 16 cell at a column and row of the source sheet, doubled."""
    c = src.crop((col * 16, row * 16, col * 16 + 16, row * 16 + 16))
    return c.resize((32, 32), Image.NEAREST)


frames = []
# 0-3: floor (grass), the border wall, the inner block, a crate.
frames += [cell(1, 13), cell(0, 0), cell(2, 2), cell(9, 13)]
# 4-9: the bomb, its fuse burning.
frames += [cell(c, 18) for c in range(4, 10)]
# 10-16: flames: the middle, a piece along a row, the left and right ends; a piece along a column, the top and bottom ends.
mid, along, left, right = cell(2, 18), cell(1, 18), cell(0, 18), cell(3, 18)
frames += [mid, along, left, right, along.rotate(90), left.rotate(-90), left.rotate(90)]
# 17-19: power-up pictures: a small bomb, a ball of fire, and the fire's small flame (speed is drawn by the game).
frames += [cell(11, 15), cell(14, 17), cell(14, 16)]
# 20 on: four characters, 14 frames each: 0 back, 1 front, 2-3 front walking, 4-7 right, 8-9 back walking,
# 10-13 the right frames mirrored (left).
for row in range(14, 18):
    own = [cell(c, row) for c in range(10)]
    frames += own + [f.transpose(Image.FLIP_LEFT_RIGHT) for f in own[4:8]]

cols = 8
rows = (len(frames) + cols - 1) // cols
sheet = Image.new("RGBA", (cols * 32, rows * 32), (0, 0, 0, 255))
for i, f in enumerate(frames):
    x, y = (i % cols) * 32, (i // cols) * 32
    back = Image.new("RGBA", (32, 32), (0, 0, 0, 255))
    back.alpha_composite(f)
    # A pixel that is black in the art would vanish with the mask: lift it to the darkest grey.
    px = back.load()
    for yy in range(32):
        for xx in range(32):
            r, g, b, a = px[xx, yy]
            if f.getpixel((xx, yy))[3] > 0 and r == g == b == 0:
                px[xx, yy] = (1, 1, 1, 255)
    sheet.paste(back, (x, y))
sheet.convert("RGB").save("sheet.png", optimize=True)
print(f"sheet.png: {len(frames)} frames, {sheet.width} x {sheet.height}")

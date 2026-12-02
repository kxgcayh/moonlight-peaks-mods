# SPDX-License-Identifier: GPL-3.0-or-later
"""Turn render_icon.py output into a 256x253 icon in the game's style: the hair, outlined, on a painted
bare purple head with sparkles, like the game's own hairstyle icons. No game files are needed.

Usage: python3 compose_icon.py <render_dir> <out_icon.png> [reference_icon.png]
With a reference icon (one of the game's, for comparison), also writes <render_dir>/preview.png.
Needs Pillow.
"""
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

W, H = 256, 253
# Where the bare head sits in the icon (left, top, right, bottom), matching the game's icons.
HEAD_BOX = (57, 56, 222, 239)
OUTLINE = (0x6c, 0x3c, 0x30)
HEAD_RIM = (160, 157, 217)     # pale lavender edge
HEAD_CORE = (87, 54, 158)      # deep purple centre
HEAD_GLOW = (214, 210, 248)    # thin light rim just inside the edge
HEAD_EDGE = (165, 156, 230)    # pale outline around the head
HEAD_ALPHA = 186               # the head is slightly see-through


def outline(img, px=11, color=OUTLINE):
    a = img.getchannel("A").point(lambda v: 255 if v > 100 else 0)
    grown = a.filter(ImageFilter.MaxFilter(px * 2 + 1)).filter(ImageFilter.GaussianBlur(1.5))
    ring = Image.new("RGBA", img.size, color + (0,)); ring.putalpha(grown)
    ring.alpha_composite(img); return ring


def sparkle(draw, x, y, size, alpha):
    for i in range(size, 0, -1):
        a = int(alpha * (1 - i / (size + 1)) ** 1.5)
        draw.line((x - i, y, x + i, y), fill=(255, 255, 255, a))
        draw.line((x, y - i, x, y + i), fill=(255, 255, 255, a))
    draw.point((x, y), fill=(255, 255, 255, alpha))


def paint_head(bald):
    """Paint the bare head from render_icon.py's bald pass (head white, ears red), at icon scale."""
    alpha = bald.getchannel("A").point(lambda v: 255 if v > 128 else 0)
    ears = ImageChops.subtract(bald.getchannel("R"), bald.getchannel("G")).point(lambda v: 255 if v > 128 else 0)
    ears = ImageChops.multiply(ears, alpha)
    m = alpha.filter(ImageFilter.GaussianBlur(1.0))
    w, h = m.size
    # Depth: how far inside the head, from a wide blur, normalised so the middle is 255.
    depth = alpha.filter(ImageFilter.GaussianBlur(max(w, h) / 6))
    depth = ImageChops.multiply(depth, alpha)
    peak = max(depth.getextrema()[1], 1)
    depth = depth.point(lambda v: min(255, int(v * 255 / peak)))
    # Light comes from the top left: lighter there, deeper purple toward the lower right.
    ramp = Image.linear_gradient("L")
    slope = ImageChops.add(ramp.rotate(90).resize((w, h)).point(lambda v: v // 2),
                           ramp.resize((w, h)).point(lambda v: v // 2))
    shade = ImageChops.add(depth.point(lambda v: int(v * .8)), slope.point(lambda v: int(v * .4)))
    shade = shade.point(lambda v: int(255 * (v / 255) ** 1.1))  # soft lavender rim, deep purple middle
    body = Image.composite(Image.new("RGB", m.size, HEAD_CORE), Image.new("RGB", m.size, HEAD_RIM), shade)
    # Ear: a darker blob with a light rim, as in the game's icons.
    ear_core = ears.filter(ImageFilter.GaussianBlur(3)).point(lambda v: int(v * .75))
    body = Image.composite(Image.new("RGB", m.size, HEAD_CORE), body, ear_core)
    ear_rim = ImageChops.subtract(ears, ears.filter(ImageFilter.MinFilter(5))).filter(ImageFilter.GaussianBlur(1))
    # Light glow band just inside the head's edge, plus the ear's rim.
    band = ImageChops.subtract(alpha, alpha.filter(ImageFilter.MinFilter(9))).filter(ImageFilter.GaussianBlur(1.5))
    glow = ImageChops.lighter(band.point(lambda v: int(v * .55)), ear_rim.point(lambda v: int(v * .45)))
    body = Image.composite(Image.new("RGB", m.size, HEAD_GLOW), body, glow)
    head = body.convert("RGBA")
    head.putalpha(m.point(lambda v: v * HEAD_ALPHA // 255))
    # A thin pale outline around the head.
    ring = Image.new("RGBA", m.size, HEAD_EDGE + (0,))
    edge = ImageChops.subtract(alpha.filter(ImageFilter.MaxFilter(5)), alpha.filter(ImageFilter.MinFilter(3)))
    ring.putalpha(edge.filter(ImageFilter.GaussianBlur(1)).point(lambda v: v * 200 // 255))
    ring.alpha_composite(head)
    head = ring
    # Faint stars, more toward the edge, and a few four-point sparkles.
    rnd = random.Random(7)
    sky = Image.new("RGBA", m.size, (255, 255, 255, 0))
    draw = ImageDraw.Draw(sky)
    box = alpha.getbbox()
    stars = tries = 0
    while stars < 45 and tries < 20000:
        tries += 1
        x, y = rnd.randint(box[0], box[2] - 1), rnd.randint(box[1], box[3] - 1)
        if alpha.getpixel((x, y)) and depth.getpixel((x, y)) < rnd.randint(60, 255):
            draw.point((x, y), fill=(255, 255, 255, rnd.randint(90, 210)))
            stars += 1
    sparks = tries = 0
    while sparks < 3 and tries < 20000:
        tries += 1
        x, y = rnd.randint(box[0], box[2] - 1), rnd.randint(box[1], box[3] - 1)
        if 80 < depth.getpixel((x, y)) < 200:
            sparkle(draw, x, y, rnd.randint(5, 9), 230)
            sparks += 1
    sky.putalpha(ImageChops.multiply(sky.getchannel("A"), alpha))
    head.alpha_composite(sky)
    return head


def compose(d, out, ref=None):
    hair = Image.open(f"{d}/hair.png").convert("RGBA")
    mask = Image.open(f"{d}/head.png").convert("RGBA")
    bald = Image.open(f"{d}/bald.png").convert("RGBA")
    mb = mask.getchannel("A").point(lambda a: 255 if a > 128 else 0).getbbox()
    hb = HEAD_BOX
    # Scale the render so the hidden head matches the icon head's width.
    s = (hb[2] - hb[0]) / (mb[2] - mb[0])
    ids = Image.open(f"{d}/ids.png").convert("RGB")
    sh = [ImageChops.difference(ids, ids.transform(ids.size, Image.AFFINE, (1, 0, dx, 0, 1, dy))) for dx, dy in ((1, 0), (0, 1))]
    edge = ImageChops.add(sh[0], sh[1]).convert("L").point(lambda v: 255 if v > 20 else 0)
    edge = ImageChops.multiply(edge, hair.getchannel("A").point(lambda v: 255 if v > 200 else 0))
    edge = edge.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.2))
    lines = Image.new("RGBA", hair.size, OUTLINE + (0,)); lines.putalpha(edge.point(lambda v: v * 0.6))
    hair.alpha_composite(lines)
    hair = outline(hair)
    size = (round(hair.width * s), round(hair.height * s))
    big = hair.resize(size, Image.LANCZOS)
    head = paint_head(bald.resize(size, Image.LANCZOS))
    ox = round(hb[0] - mb[0] * s); oy = round(hb[1] - mb[1] * s)
    canvas = Image.new("RGBA", (W * 3, H * 3), (0, 0, 0, 0))
    canvas.alpha_composite(head, (W + ox, H + oy)); canvas.alpha_composite(big, (W + ox, H + oy))
    canvas = canvas.crop((0, 0, canvas.width, H + hb[3] + 3))  # bust framing: cut at the head bottom
    crop = canvas.crop(canvas.getbbox())
    # Fit into the icon with the same ~17 px margin the game's icons use.
    m = 18; f = min((W - 2 * m) / crop.width, (H - 2 * m) / crop.height, 1.0)
    crop = crop.resize((round(crop.width * f), round(crop.height * f)), Image.LANCZOS)
    icon = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    icon.alpha_composite(crop, ((W - crop.width) // 2, H - m - crop.height))
    icon.save(out)
    if ref:
        r = Image.open(ref).convert("RGBA")
        pv = Image.new("RGBA", (W * 4, H * 2), (60, 60, 70, 255))
        pv.alpha_composite(r.resize((W * 2, H * 2)), (0, 0)); pv.alpha_composite(icon.resize((W * 2, H * 2)), (W * 2, 0))
        pv.save(f"{d}/preview.png")
    print("Wrote", out)


if __name__ == "__main__":
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    compose(sys.argv[1], sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else None)

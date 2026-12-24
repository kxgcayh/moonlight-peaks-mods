"""Paints a hairstyle icon in the game's style from the passes icon_passes.py renders.

Usage: python3 paint_icon.py <passes folder> <icon.png>      (needs Pillow and NumPy)
"""
import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

SRC, OUT = sys.argv[1:3]
SIZE, SCALE = (256, 253), 5
SHADOW, MID, LIGHT, SHINE, RIM, LINE = (np.array(c) / 255 for c in (
    (132, 80, 66), (174, 114, 97), (206, 155, 138), (246, 219, 209), (255, 240, 233), (84, 46, 27)))
rng = np.random.default_rng(5)
W, H = SIZE[0] * SCALE, SIZE[1] * SCALE


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def blur(x, sigma):
    """Gaussian blur, separable."""
    if sigma <= 0:
        return x
    r = int(3 * sigma + 1)
    k = np.exp(-.5 * (np.arange(-r, r + 1) / sigma) ** 2)
    k /= k.sum()
    flat = x if x.ndim == 3 else x[..., None]
    n0, n1 = flat.shape[0] + 2 * r, flat.shape[1] + 2 * r
    pad = np.pad(flat, ((r, r), (r, r), (0, 0)))
    for axis, n in ((0, n0), (1, n1)):
        size = n + 2 * r
        shape = [1, 1, 1]
        spec = np.fft.rfft(k, size)
        shape[axis] = len(spec)
        pad = np.fft.irfft(np.fft.rfft(pad, size, axis=axis) * spec.reshape(shape), size, axis=axis)
        pad = np.take(pad, np.arange(r, r + n), axis=axis)
    out = pad[r:-r, r:-r]
    return out if x.ndim == 3 else out[..., 0]


def shift(x, dx, dy, fill=0):
    out = np.full_like(x, fill)
    h, w = x.shape[:2]
    out[max(dy, 0):h + min(dy, 0), max(dx, 0):w + min(dx, 0)] = x[max(-dy, 0):h + min(-dy, 0), max(-dx, 0):w + min(-dx, 0)]
    return out


def grow(mask, radius):
    """Soft-edged dilation by a disc."""
    r = int(radius + 1)
    out = np.zeros(mask.shape, bool)
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dx * dx + dy * dy <= radius * radius:
                out |= shift(mask, dx, dy, False)
    return blur(out.astype(float), SCALE * .22)


def area(mask, pad):
    y, x = np.nonzero(mask)
    return (slice(max(y.min() - pad, 0), y.max() + pad + 1), slice(max(x.min() - pad, 0), x.max() + pad + 1))


# ---- load, crop to the artwork and scale to the working size
meta = json.load(open(os.path.join(SRC, "pieces.json")))
images = {k: Image.open(os.path.join(SRC, k + ".png")).convert("RGBA") for k in ("id", "normal", "strand", "info", "depth")}
# Every icon in the game has the head in the same place, so the scale and position are fixed:
# the head's centre line lands on x 139 and its chin on y 238.
ZOOM, CENTRE, CHIN = .223, (1110, 139), (1380, 238)
box = images["id"].getchannel("A").getbbox()
fit = ZOOM * SCALE
size = (round((box[2] - box[0]) * fit), round((box[3] - box[1]) * fit))
at = (round((box[0] - CENTRE[0]) * fit + CENTRE[1] * SCALE), round((box[1] - CHIN[0]) * fit + CHIN[1] * SCALE))
edges = [round(v / SCALE) for v in (at[0], at[1], at[0] + size[0], at[1] + size[1])]
print("Artwork spans x %d-%d, y %d-%d of %dx%d" % (edges[0], edges[2], edges[1], edges[3], *SIZE))
if min(edges[:2]) < 2 or edges[2] > SIZE[0] - 2 or edges[3] > SIZE[1] - 2:
    print("WARNING: hair is cut off by the tile")


def place(name, how):
    canvas = Image.new("RGBA", (W, H))
    canvas.paste(images[name].crop(box).resize(size, how), at)
    return np.asarray(canvas).astype(float) / 255


raw = place("id", Image.NEAREST)
ids = np.where(raw[..., 3] > .5, np.round(raw[..., 0] * 255 / 5).astype(int), 0)   # 0 empty, 1 head, 2 ear, 3+ hair
ids[ids == 2] = 1
names = {i + 1: name for i, name in enumerate(meta["pieces"])}
shells = [i for i, name in names.items() if name in ("Swept hair", "Pulled hair", "Side layer", "Long back layer")]
wide = [i for i, name in names.items() if name in ("Side layer", "Long back layer")]   # broad locks: keep their lines thin
for i, name in names.items():
    if name == "Scalp underlayer":   # only peeks out at the parting
        ids[ids == i] = shells[0]
normal, strand, info = (place(k, Image.NEAREST)[..., :3] for k in ("normal", "strand", "info"))
depth = place("depth", Image.NEAREST)[..., 0] * 1.6
depth[ids == 0] = 9

# head outline, in icon pixels
OUTLINE = [(137, 57), (170, 64), (197, 84), (214, 110), (221, 137), (220, 165), (217, 190), (210, 212), (196, 228), (175, 237),
           (155, 237), (135, 231), (118, 220), (107, 212), (92, 208), (78, 198), (69, 181), (70, 165), (62, 148), (58, 122),
           (62, 100), (74, 80), (95, 66), (115, 59)]
curve = []
for i in range(len(OUTLINE)):
    a, b, c, d = (np.array(OUTLINE[(i + j - 1) % len(OUTLINE)], float) for j in range(4))
    curve += [tuple(SCALE * .5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3))
              for u in np.linspace(0, 1, 8, endpoint=False)]
mask = Image.new("L", (W, H))
ImageDraw.Draw(mask).polygon(curve, fill=255)
egg = np.asarray(mask) > 127
ids = np.where(ids > 2, ids, egg.astype(int))
depth[ids == 1] = 1.2   # behind the locks

# smooth piece outlines so the line art flows, and drop slivers
best, clean = np.full((H, W), -1.0), np.zeros((H, W), int)
for i in np.unique(ids):
    s = area(ids == i, 4 * SCALE)
    b = blur((ids[s] == i).astype(float), SCALE * .75)
    clean[s] = np.where(b > best[s], i, clean[s])
    best[s] = np.maximum(best[s], b)
filled = {}
for key, x in (("normal", normal * 2 - 1), ("strand", strand * 2 - 1), ("info", info), ("depth", depth[..., None])):
    out = np.zeros_like(x)
    for i in np.unique(clean):
        if i == 0:
            continue
        s = area((ids == i) | (clean == i), 5 * SCALE)
        m = (ids[s] == i).astype(float)
        sigma = SCALE * (1.4 if key == "normal" else .5)
        w = blur(m, sigma)[..., None]
        val = blur(x[s] * m[..., None], sigma) / np.maximum(w, 1e-4)
        sel = clean[s] == i
        out[s][sel] = val[sel]
    filled[key] = out
N = filled["normal"] / np.maximum(np.linalg.norm(filled["normal"], axis=-1, keepdims=True), 1e-4)
T = filled["strand"] / np.maximum(np.linalg.norm(filled["strand"], axis=-1, keepdims=True), 1e-4)
along, across = filled["info"][..., 0], filled["info"][..., 1]
D = filled["depth"][..., 0]
D[clean == 0] = 9
hair, head, solid = clean > 2, clean == 1, clean > 0

# ---- light from the upper left of the picture
view = np.array(meta["view"])
right = np.cross(np.array([0, 0, 1.0]), view)
right /= np.linalg.norm(right)
up = np.cross(view, right)
light = -.50 * right + .72 * up + .60 * view
light /= np.linalg.norm(light)
half = light + view
half /= np.linalg.norm(half)
ndl = N @ light


def noise1(x, seed):
    """Smooth 1-D noise, different for every piece."""
    table = np.random.default_rng(seed).random(512)
    i = np.floor(x).astype(int)
    f = x - i
    f = f * f * (3 - 2 * f)
    return table[i % 512] * (1 - f) + table[(i + 1) % 512] * f


streak = noise1(across * 7 + clean * 13.7, 1) * .65 + noise1(across * 17 + clean * 5.3, 2) * .35
wisp = noise1(along * 5 + clean * 3.1, 3)

# ---- hair paint
near = np.where(solid, D, 9.0)
hidden = np.zeros((H, W))
for dx, dy, r in ((2, 3, 1), (4, 6, .8), (1, 8, .6)):       # soft contact shadow under locks lying above
    k = SCALE * .55
    over = shift(np.where(hair, near, 9.0), int(dx * k), int(dy * k), 9.0)
    hidden = np.maximum(hidden, r * smooth(.008, .05, near - over))
hidden = blur(hidden * hair, SCALE * 1.1)
edge = np.abs(across * 2 - 1)
tone = .92 * smooth(-.45, 1.15, ndl) - .42 * hidden - .16 * smooth(.55, 1, edge) + .22 * (streak - .5)
tone = np.clip(tone, 0, 1)[..., None]
paint = np.where(tone < .5, SHADOW + (MID - SHADOW) * tone * 2, MID + (LIGHT - MID) * (tone * 2 - 1))
th = np.sum(T * half, axis=-1) + .30 * (streak - .5)
gloss = np.maximum(0, 1 - th ** 2) ** 9 * smooth(.25, .85, ndl) * (1 - hidden)
gloss = smooth(.28, .80, gloss * (.62 + .60 * streak) * (.75 + .4 * wisp))
gloss = blur(gloss * hair, SCALE * .45)[..., None]
paint = paint + (SHINE - paint) * gloss * .88
soft = np.maximum(0, 1 - (th + .42) ** 2) ** 14 * smooth(-.1, .5, ndl) * (1 - hidden)
paint = paint + (LIGHT - paint) * blur(soft * streak, SCALE * .6)[..., None] * .55

# ---- line art
k = 2
jump, change, sil = np.zeros((H, W)), np.zeros((H, W), bool), np.zeros((H, W), bool)
for dx, dy in ((k, 0), (0, k), (k, k), (k, -k)):
    a, b = shift(clean, dx, dy), shift(near, dx, dy, 9.0)
    both = hair & (a > 2)
    jump = np.maximum(jump, np.where(both, np.abs(near - b), 0))
    change |= both & (a != clean)
    sil |= (hair != (a > 2))
outer = grow(sil, SCALE * 1.12)
strong = grow((jump > .020) & hair, SCALE * .74)
weak = grow(change, SCALE * .42)
fade = .40 + .55 * smooth(.15, .8, noise1(along * 3 + clean * 7.7, 4))
# strand valleys on the smooth surfaces, tapering out toward the hairline
valley = np.isin(clean, shells) & (blur(edge, SCALE * .3) > np.where(np.isin(clean, wide), .84, .60)) & (blur(hair.astype(float), SCALE) > .97)
groove = grow(valley, SCALE * .22) * (.35 + .6 * smooth(.2, .7, noise1(along * 2.5 + clean * 3.3, 6)))
line = np.maximum.reduce([outer, strong * .95, weak * fade, groove])[..., None]

# ---- rim light just inside the upper-left contour, weaker on inner locks
def rim(mask, reach):
    inner = np.ones(mask.shape, bool)
    for s in np.linspace(.3, 1, 4):
        inner &= shift(mask, int(reach * s), int(reach * .55 * s), False)
    return mask & ~inner


core = blur(hair.astype(float), SCALE * .9) > .93   # inside the outline
glow = blur(rim(core, SCALE * 2.6).astype(float), SCALE * .35) * smooth(-.35, .25, -(N @ right)) * (.70 + .75 * wisp)
front = np.zeros((H, W))
back = shift(near, int(SCALE * 2.6), int(SCALE * 1.3), 9.0)
front = blur(((back - near > .022) & hair).astype(float), SCALE * .35) * smooth(0, .6, ndl) * (.25 + .55 * wisp)
paint = paint + (RIM - paint) * np.clip(np.maximum(glow, front * .75), 0, .95)[..., None]

# ---- head: colours and see-through amount measured from the game's icons
yy, xx = (g / SCALE for g in np.mgrid[0:H, 0:W].astype(float))
CORE, PALE, EDGE, GLOW, STAR = (np.array(c) / 255 for c in (
    (86, 53, 158), (162, 158, 216), (158, 151, 229), (92, 98, 202), (240, 240, 245)))
HEAD_ALPHA = 186 / 255


def tint(base, colour, amount):
    return base + (colour - base) * np.clip(amount, 0, 1)[..., None]


dx, dy = xx - 160, yy - 150
r = np.hypot(dx / np.where(dx < 0, 92, 75), dy / np.where(dy < 0, 82, 108))
sky = tint(np.broadcast_to(CORE, (H, W, 3)), PALE, smooth(.25, 1.05, r))
sky = tint(sky, np.array((104, 100, 190)) / 255, .55 * np.exp(-(((xx - 208) / 26) ** 2 + ((yy - 205) / 30) ** 2)))
ear_r = np.hypot((xx - 97) / 21, (yy - 187) / 21)
sky = tint(sky, PALE, .55 * np.exp(-((ear_r - 1.15) / .35) ** 2) * (xx < 128))
sky = tint(sky, CORE, 1 - smooth(.25, 1.05, ear_r))
under = (1 - smooth(168, 205, yy)) * (.25 + .75 * smooth(112, 134, xx))   # the glow comes from the hairline, not from locks beside the face
sky = tint(sky, GLOW, 3.2 * blur(hair.astype(float), SCALE * 14) * under)
sky = tint(sky, np.array((150, 148, 232)) / 255, 1.5 * blur(hair.astype(float), SCALE * 2.6) * under)

stars = np.zeros((H, W))
for x, y, size_, turn in ((80, 190, 13, .45), (197, 134, 8, .08), (181, 221, 4.5, 0), (208, 203, 5, .5)):
    u = (xx - x) * np.cos(turn) + (yy - y) * np.sin(turn)
    v = (yy - y) * np.cos(turn) - (xx - x) * np.sin(turn)
    far = np.hypot(u, v) / size_
    arms = np.exp(-np.abs(u * v) / (size_ * .11) ** 2 / 2) * np.clip(1 - far, 0, 1) ** 1.3
    stars = np.maximum(stars, np.maximum(arms, np.exp(-(far / .16) ** 2)))
for n in range(46):   # small dots, mostly along the lower edge
    x, y = (rng.normal(196, 16), rng.normal(208, 16)) if n < 26 else (rng.normal(108, 14), rng.normal(200, 14)) if n < 38 \
        else (rng.uniform(120, 210), rng.uniform(140, 215))
    stars = np.maximum(stars, rng.uniform(.25, .8) * np.exp(-((xx - x) ** 2 + (yy - y) ** 2) / rng.uniform(.35, .75) ** 2))
sky = tint(sky, STAR, stars)
rim_mask = Image.new("L", (W, H))
ImageDraw.Draw(rim_mask).line(curve + curve[:2], fill=255, width=round(2 * 3.4 * SCALE), joint="curve")
sky = tint(sky, EDGE, blur((np.asarray(rim_mask) > 127).astype(float), SCALE * .45) * .96)

# ---- composite (see-through head, then solid hair, then line art) and scale down
def bleed(colour, mask):
    """Extend a layer's colour slightly past its edge, so soft edges don't darken."""
    near_edge = blur(colour * mask[..., None], SCALE * .4) / np.maximum(blur(mask.astype(float), SCALE * .4)[..., None], 1e-3)
    return np.where(mask[..., None], colour, near_edge)


head_alpha = blur(egg.astype(float), SCALE * .3) * HEAD_ALPHA
hair_alpha = blur(hair.astype(float), SCALE * .2)
layers = [(bleed(sky, egg), head_alpha), (bleed(paint, hair), hair_alpha), (np.broadcast_to(LINE, (H, W, 3)), np.clip(line[..., 0], 0, 1))]
rgba = np.zeros((H, W, 4))
for colour, cover in layers:
    cover = cover[..., None]
    rgba[..., :3] = np.clip(colour, 0, 1) * cover + rgba[..., :3] * (1 - cover)
    rgba[..., 3:] = cover + rgba[..., 3:] * (1 - cover)
small = rgba.reshape(SIZE[1], SCALE, SIZE[0], SCALE, 4).mean((1, 3))
small[..., :3] /= np.maximum(small[..., 3:], 1e-4)
Image.fromarray((np.clip(small, 0, 1) * 255 + .5).astype(np.uint8), "RGBA").save(OUT)
print("Painted", OUT)

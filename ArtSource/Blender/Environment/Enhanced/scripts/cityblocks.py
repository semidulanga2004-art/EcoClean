"""City buildings, shops and skyline. Origin on the ground in the middle of the footprint, street side to -Y (Unity +Z).

Every building keeps the footprint and height of the old one. Shops have a real display window, a doorway people can step
into, a sign, an awning and a flat or roof garden above.
"""
import math, random, os, csv
from mathutils import Vector, Matrix
import bpy, ecokit
from ecokit import Kit, Template
from beach import two_sided, lathe

TAU = 2 * math.pi
FLOOR = 3.0
WALLS = {"Slate": "wall_slate", "Mint": "wall_mint", "Sand": "wall_butter", "Lilac": "wall_lilac", "Sky": "wall_sky", "Clay": "wall_peach", "Rose": "wall_rose"}
TRIM = {"wall_slate": "white", "wall_mint": "cream", "wall_butter": "white", "wall_lilac": "white", "wall_sky": "white", "wall_peach": "cream", "wall_rose": "cream", "wall_brick": "wall_stone"}


def glass_material():
    m = bpy.data.materials.get("M_Env_Glass") or bpy.data.materials.new("M_Env_Glass"); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); b.inputs["Base Color"].default_value = (.62, .85, .95, 1); b.inputs["Alpha"].default_value = .25; m.surface_render_method = "BLENDED"; return m


def as_glass(ob):
    ob.data.materials.clear(); ob.data.materials.append(glass_material()); return ob


class Side:
    """Draws on one wall as if it were the front: x along the wall, y outwards from it."""

    def __init__(self, k, yaw, half): self.k, self.M = k, Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Translation((0, -half, 0))
    def __enter__(self): self.old, self.k.M = self.k.M, self.k.M @ self.M; return self.k
    def __exit__(self, *a): self.k.M = self.old


def window(k, x, z, w, h, trim, rng, style=0, box=None):
    """Window with a frame, a cross bar and a sill, set 6 cm into the wall. Wall face at y = 0."""
    lit = rng.random() < .10; g = "window_lit" if lit else "window"; s = 5 if lit else 4 + rng.uniform(-.7, .9)
    k.add([(x - w / 2, -.012, z - h / 2), (x + w / 2, -.012, z - h / 2), (x + w / 2, -.012, z + h / 2), (x - w / 2, -.012, z + h / 2)], [[0, 1, 2, 3]], g, s, 0)
    k.add([(x - w * .42, -.016, z + h * .10), (x - w * .16, -.016, z + h * .44), (x - w * .02, -.016, z + h * .44), (x - w * .28, -.016, z + h * .10)], [[0, 1, 2, 3][::-1]], g, min(7, s + 1.2), 0)      # reflection
    f = .07
    for sx in (-1, 1): k.box((x + sx * (w / 2 + f / 2), -.035, z), (f, .09, h + f * 2), trim, 5, jitter=.1)
    k.box((x, -.035, z + h / 2 + f / 2), (w, .09, f), trim, 5, jitter=.1)
    k.box((x, -.075, z - h / 2 - .05), (w + .30, .20, .09), trim, 5.3, bevel=.0, jitter=.1)
    if style != 1: k.box((x, -.025, z), (.05, .05, h), trim, 4.8, jitter=0)
    if style == 1: k.box((x, -.025, z + h * .16), (w, .05, .05), trim, 4.8, jitter=0)
    if box == "flowers":
        k.box((x, -.20, z - h / 2 + .06), (w * .95, .22, .16), "timber", 4.6, jitter=.1)
        for i in range(4): k.blob((x - w * .36 + w * .24 * i, -.21, z - h / 2 + .20), (.12, .10, .11), ["leaf_oak", "pink", "leaf_lime", "yellow"][(i + int(x * 3)) % 4], 4.6, subdiv=1, amp=.15, seed=i)
    elif box == "shutters":
        for sx in (-1, 1): k.box((x + sx * (w / 2 + .24), -.03, z), (.32, .06, h + .08), "teal" if trim == "cream" else "navy", 4.8, jitter=.1)
    elif box == "ac":
        k.box((x, -.22, z - h / 2 - .30), (.74, .36, .42), "white", 4.6, bevel=.02); lathe_y(k, x - .10, -.405, z - h / 2 - .30, .15, "steel")


def lathe_y(k, x, y, z, r, col, n=8): k.add([(x, y, z)] + [(x + math.cos(TAU * i / n) * r, y, z + math.sin(TAU * i / n) * r) for i in range(n)], [[0, 1 + i, 1 + (i + 1) % n] for i in range(n)], col, 4, .2)


def balcony(k, x, z, w, trim, rng):
    k.box((x, -.48, z), (w, .96, .12), trim, 4.8, jitter=.1)
    for i in range(int(w / .28) + 1): k.box((x - w / 2 + .03 + (w - .06) * i / int(w / .28), -.93, z + .48), (.035, .035, .84), "iron", 4.6, jitter=0)
    k.box((x, -.93, z + .92), (w, .06, .05), "iron", 5, jitter=0)
    for s in (-1, 1): k.box((x + s * (w / 2 - .02), -.48, z + .92), (.05, .92, .05), "iron", 5, jitter=0); k.box((x + s * (w / 2 - .02), -.48, z + .48), (.035, .035, .84), "iron", 4.6, jitter=0)
    k.blob((x - w * .30, -.62, z + .34), (.20, .18, .26), "leaf_oak", 4.4, subdiv=1, amp=.2, seed=int(x * 7 + z)); k.box((x - w * .30, -.62, z + .14), (.22, .22, .20), "brick", 4.6)
    if rng.random() < .5: k.box((x + w * .24, -.60, z + .30), (.40, .34, .05), "canvas_blue", 5); k.box((x + w * .24, -.44, z + .52), (.40, .04, .42), "canvas_blue", 5)


GOODS = {"BAKERY": "bread", "CAFE": "cups", "MARKET": "fruit", "GROCERY": "fruit", "FLOWERS": "flowers", "TOYS": "toys", "BOOKS": "books", "PHARMACY": "care"}
NAMES = {"BAKERY": ["SUNNY BAKERY", "CRUMB & CO", "GOLDEN LOAF"], "CAFE": ["LEAF CAFE"], "MARKET": ["GREEN MARKET", "CORNER MARKET", "DAILY MARKET", "CITY MARKET", "FRESH MARKET"], "GROCERY": ["HILL GROCERY", "GOOD GROCERY"],
         "FLOWERS": ["LOTUS FLOWERS", "PETAL HOUSE"], "TOYS": ["KITE TOYS", "TINY TOWN TOYS", "PUZZLE BOX", "WONDER TOYS"], "BOOKS": ["PAGE ONE BOOKS"], "PHARMACY": ["CARE PHARMACY", "WELL PHARMACY"]}
AWNINGS = [("canvas_red", "white"), ("canvas_green", "white"), ("canvas_blue", "white"), ("canvas_orange", "cream"), ("canvas_teal", "white"), ("purple", "white"), ("canvas_yellow", "white")]


def goods(k, kind, x0, x1, y, z, rng):
    """Things in the shop window, standing on the display shelf at height z."""
    n = max(4, int((x1 - x0) / .42)); C = ["canvas_red", "canvas_yellow", "canvas_blue", "canvas_green", "canvas_orange", "purple", "coral_pink"]
    for i in range(n):
        x = x0 + (x1 - x0) * (i + .5) / n; c = C[(i * 3 + int(x)) % 7]
        if kind == "bread": k.blob((x, y, z + .10), (.17, .10, .09), "timber_light" if i % 3 else "canvas_orange", 5, subdiv=1, amp=.06, seed=i)
        elif kind == "fruit":
            k.box((x, y, z + .08), (.38, .34, .16), "timber_light", 5, jitter=.1)
            for j in range(4): k.blob((x - .10 + .20 * (j % 2), y - .08 + .16 * (j // 2), z + .20), (.09,) * 3, c, 5, subdiv=1, amp=0)
        elif kind == "flowers": k.tube([(x, y, z), (x, y, z + .20)], [.08, .11], "steel" if i % 2 else "brick", 5, sides=7); [k.blob((x + .09 * math.cos(j * 2.1), y + .09 * math.sin(j * 2.1), z + .34 + .05 * (j % 2)), (.09,) * 3, C[(i + j) % 7] if j else "leaf_oak", 5, subdiv=1, amp=.1, seed=j) for j in range(4)]
        elif kind == "toys":
            if i % 3 == 0: k.blob((x, y, z + .13), (.13,) * 3, c, 5, subdiv=1, amp=0)
            elif i % 3 == 1: k.box((x, y, z + .10), (.20, .20, .20), c, 5); k.box((x, y, z + .27), (.14, .14, .14), C[(i + 2) % 7], 5, rot=(0, 0, 25))
            else: k.blob((x, y, z + .14), (.10, .09, .13), "timber", 4.6, subdiv=1, amp=0); k.blob((x, y - .02, z + .32), (.09,) * 3, "timber", 5, subdiv=1, amp=0)
        elif kind == "books": [k.box((x - .12 + .08 * j, y, z + .16 + .02 * (j % 2)), (.065, .22, .32 + .04 * (j % 2)), C[(i + j) % 7], 5, jitter=.1) for j in range(4)]
        elif kind == "cups": k.tube([(x, y, z), (x, y, z + .13)], [.055, .075], "white" if i % 2 else c, 5, sides=7); k.box((x + .16, y, z + .07), (.12, .12, .14), "timber_dark", 5) if i % 3 == 0 else None
        else: k.box((x, y, z + .14), (.16, .12, .28), "white" if i % 2 else c, 5); k.box((x, y - .064, z + .16), (.09, .005, .09), "canvas_green" if i % 2 else "white", 5)


def shopfront(k, G, w, wall, trim, label, title, door_x, rng, awn):
    """See open_front. A door on the -X side is built mirrored, except for the lettering."""
    if door_x >= 0: open_front(k, G, w, wall, trim, label, title, door_x, rng, awn, title); return
    F = Matrix.Scale(-1, 4, (1, 0, 0)); a, b = k.M, G.M; k.M, G.M = k.M @ F, G.M @ F
    open_front(k, G, w, wall, trim, label, title, -door_x, rng, awn, None); k.M, G.M = a, b
    sw = min(w - .9, 7.6); k.text(title, (0, -.298, 3.52), .34, "navy" if awn[0] != "canvas_blue" else "leaf_deep", 3.4, width=sw - .5)


def open_front(k, G, w, wall, trim, label, title, door_x, rng, awn, words):
    """Ground floor of the street side: display window, doorway, sign and awning. k draws opaque parts, G the glass. Front face at y = 0."""
    H = FLOOR; c1, c2 = awn; dw = 1.25; x0, x1 = -w / 2 + .35, door_x - dw / 2 - .22
    base = "wall_stone" if trim == "white" else "timber"
    for s in (-1, 1): k.box((s * (w / 2 - .16), -.05, H / 2), (.32, .26, H), trim, 4.8, bevel=.02)
    k.box((door_x - dw / 2 - .11, -.04, H / 2 - .1), (.22, .22, H - .2), trim, 4.8); xr = w / 2 - .32
    if xr - (door_x + dw / 2) > .06: k.box(((xr + door_x + dw / 2) / 2, .04, H / 2 - .1), (xr - door_x - dw / 2, .20, H - .2), wall, 4.4)
    # display: a box 0.75 deep behind the wall line
    k.box(((x0 + x1) / 2, .02, .28), (x1 - x0, .24, .56), base, 4.4, jitter=.1); k.box(((x0 + x1) / 2, -.12, .58), (x1 - x0 + .06, .16, .07), trim, 5.2)
    z0, z1, dp = .60, 2.50, .75
    k.add([(x0, dp, z0), (x1, dp, z0), (x1, dp, z1), (x0, dp, z1)], [[0, 1, 2, 3]], "cream", 4.4, 0); k.add([(x0, 0, z0), (x1, 0, z0), (x1, dp, z0), (x0, dp, z0)], [[0, 1, 2, 3]], "timber_light", 5, 0)
    k.add([(x0, 0, z1), (x1, 0, z1), (x1, dp, z1), (x0, dp, z1)], [[3, 2, 1, 0]], "white", 4.6, 0); k.add([(x0, 0, z0), (x0, dp, z0), (x0, dp, z1), (x0, 0, z1)], [[0, 1, 2, 3]], "cream", 4, 0); k.add([(x1, 0, z0), (x1, dp, z0), (x1, dp, z1), (x1, 0, z1)], [[3, 2, 1, 0]], "cream", 4, 0)
    kind = GOODS[label]; goods(k, kind, x0 + .1, x1 - .1, .38, z0, rng); k.box(((x0 + x1) / 2, .58, 1.42), (x1 - x0 - .1, .28, .04), "timber_light", 5); goods(k, kind, x0 + .1, x1 - .1, .58, 1.44, rng)
    m = max(2, round((x1 - x0) / 1.9))
    for i in range(1, m): k.box((x0 + (x1 - x0) * i / m, -.02, (z0 + z1) / 2), (.07, .09, z1 - z0), trim, 5, jitter=0)
    G.add([(x0, -.01, z0), (x1, -.01, z0), (x1, -.01, z1), (x0, -.01, z1)], [[0, 1, 2, 3]], "window", 5)
    # doorway: 0.9 deep, dark inside, with the door standing open
    d0, d1, zd, dd = door_x - dw / 2, door_x + dw / 2, 2.35, .95
    k.add([(d0, dd, 0), (d1, dd, 0), (d1, dd, zd), (d0, dd, zd)], [[0, 1, 2, 3]], "timber_dark", 1.6, 0); k.add([(d0, 0, 0), (d0, dd, 0), (d0, dd, zd), (d0, 0, zd)], [[0, 1, 2, 3]], "timber_dark", 3, 0); k.add([(d1, 0, 0), (d1, dd, 0), (d1, dd, zd), (d1, 0, zd)], [[3, 2, 1, 0]], "timber_dark", 2.6, 0)
    k.add([(d0, -.10, .012), (d1, -.10, .012), (d1, dd, .012), (d0, dd, .012)], [[0, 1, 2, 3]], "tile_warm", 4.4, 0); k.add([(d0, 0, zd), (d1, 0, zd), (d1, dd, zd), (d0, dd, zd)], [[3, 2, 1, 0]], "timber_dark", 2, 0)
    k.box((d1 - .03, .44, zd / 2), (.06, .86, zd - .06), c1, 4.4, bevel=.01); k.box((d1 - .065, .44, 1.45), (.012, .56, .95), "window", 4.6, jitter=0)
    k.box((door_x, -.02, zd + .10), (dw + .16, .16, .18), trim, 5)
    k.box((0, -.02, 2.74), (w - .60, .20, .50), wall, 4.2)
    # sign band, awning, wall lamps
    sw = min(w - .9, 7.6); k.box((0, -.20, 3.52), (sw, .16, .72), "navy" if c1 != "canvas_blue" else "leaf_deep", 4, bevel=.03); k.box((0, -.285, 3.52), (sw - .16, .02, .56), "cream", 5.4, jitter=0)
    if words: k.text(words, (0, -.298, 3.52), .34, "navy" if c1 != "canvas_blue" else "leaf_deep", 3.4, width=sw - .5)
    aw = w - .56; n = max(6, int(aw / .52)); s = aw / n; y0, za, y1, zb = -.12, 3.06, -1.30, 2.60
    for i in range(n):
        a, b = -aw / 2 + s * i, -aw / 2 + s * (i + 1); c = c1 if i % 2 == 0 else c2
        two_sided(k, [(a, y0, za), (b, y0, za), (b, y1, zb), (a, y1, zb)], [[0, 3, 2, 1]], c, 5, .1, -1.2); two_sided(k, [(a, y1, zb), (b, y1, zb), (b, y1, zb - .12), ((a + b) / 2, y1, zb - .21), (a, y1, zb - .12)], [[0, 4, 3, 2, 1]], c, 4.6, .1, -.8)
    for q in (-1, 1): k.tube([(q * (aw / 2 - .05), -.05, 2.42), (q * (aw / 2 - .05), -1.26, 2.60)], [.018, .018], "iron", 4.6, sides=4)


def roof_things(k, w, d, z, rng, garden):
    if garden:
        for i in range(3): x = -w * .30 + w * .28 * i; k.box((x, -d * .22, z + .22), (1.6, .6, .44), "timber", 4.6, bevel=.02); [k.blob((x - .5 + .5 * j, -d * .22, z + .58), (.34, .30, .28), ["leaf_oak", "leaf_lime", "leaf_deep"][(i + j) % 3], 4.2, subdiv=1, amp=.2, seed=i * 3 + j) for j in range(3)]
        for i in range(3): k.box((-w * .22 + 1.5 * i, d * .20, z + .55), (1.35, 1.0, .06), "navy", 4.4, rot=(24, 0, 0)); k.box((-w * .22 + 1.5 * i, d * .32, z + .30), (.06, .06, .60), "steel", 4.6)
    else:
        k.tube([(-w * .22, d * .12, z), (-w * .22, d * .12, z + .5)], [.9, .9], "steel", 4, sides=8); k.tube([(-w * .22, d * .12, z + .5), (-w * .22, d * .12, z + 2.0), (-w * .22, d * .12, z + 2.35)], [.82, .82, .1], "navy", 5, sides=10)
        for i in range(2): x = w * .10 + 1.7 * i; k.box((x, -d * .10, z + .42), (1.3, 1.1, .84), "white", 4.5, bevel=.04); lathe(k, [(.38, z + .85), (.38, z + .90)], "iron", 4.6, 8, 0, (True, True), c=(x, -d * .10))
    k.box((w * .26, d * .30, z + 1.05), (2.2, 1.9, 2.1), "wall_stone", 4.4, bevel=.03); k.box((w * .26, d * .30, z + 2.15), (2.5, 2.2, .14), "tile_grey", 4.6); k.box((w * .26 - .4, d * .30 - .96, z + .92), (.80, .05, 1.75), "canvas_red", 4)
    k.tube([(w * .36, d * .36, z + 2.2), (w * .36, d * .36, z + 4.0)], [.03, .015], "steel", 5, sides=4)


def parapet(k, w, d, z, trim, wall, h=.62):
    for y in (-1, 1): k.box((0, y * (d / 2 - .06), z + h / 2 - .05), (w, .24, h), wall, 4.5); k.box((0, y * (d / 2 - .02), z + h - .02), (w + .20, .42, .12), trim, 5.2, bevel=.0)
    for x in (-1, 1): k.box((x * (w / 2 - .06), 0, z + h / 2 - .05), (.24, d - .3, h), wall, 4.5); k.box((x * (w / 2 - .02), 0, z + h - .02), (.42, d - .25, .12), trim, 5.2)
    k.box((0, -d / 2 - .10, z - .12), (w + .16, .34, .20), trim, 4.8); k.add([(-w / 2, -d / 2, z + .02), (w / 2, -d / 2, z + .02), (w / 2, d / 2, z + .02), (-w / 2, d / 2, z + .02)], [[0, 1, 2, 3]], "tile_grey", 4, 0)


def shop_building(name, w, d, floors, wall, label, title, door_x, seed):
    """Shop with flats above, w along X, d along Y. The door sits at door_x; the display window fills the rest."""
    k, G, rng = Kit(seed), Kit(seed), random.Random(seed); trim = TRIM[wall]; H = floors * FLOOR; F = -d / 2
    style = seed % 3; box = [None, "flowers", "shutters"][seed % 3]
    if seed % 5 == 2: wall, trim = "wall_brick", "wall_stone"
    # walls: the ground floor of the street side stays open for the shop
    def wallq(P, s): k.add(P, [[0, 1, 2, 3]], wall, s, 0)
    wallq([(-w / 2, F, FLOOR), (w / 2, F, FLOOR), (w / 2, F, H), (-w / 2, F, H)], 4.6); wallq([(w / 2, F, 0), (w / 2, -F, 0), (w / 2, -F, H), (w / 2, F, H)], 4.2); wallq([(-w / 2, -F, 0), (-w / 2, F, 0), (-w / 2, F, H), (-w / 2, -F, H)], 4.2); wallq([(w / 2, -F, 0), (-w / 2, -F, 0), (-w / 2, -F, H), (w / 2, -F, H)], 4)
    with Side(k, 0, d / 2), Side(G, 0, d / 2):
        shopfront(k, G, w, wall, trim, label, title, door_x, rng, AWNINGS[seed % len(AWNINGS)])
        n = max(2, round((w - 1.0) / 2.35)); s = (w - .9) / n
        for f in range(1, floors):
            z = f * FLOOR + 1.62
            if f == 1: z += .28
            for i in range(n):
                x = -(w - .9) / 2 + s * (i + .5); balc = style == 0 and i in (0, n - 1) and n > 2 and f > 1
                window(k, x, z - (.22 if balc else 0), 1.18 if not balc else 1.30, 1.42 if not balc else 1.86, trim, rng, seed % 2, None if balc else (box if (i + f) % 2 == 0 else ("ac" if rng.random() < .16 and f > 1 else None)))
                if balc: balcony(k, x, z - 1.24, 1.9, trim, rng)
            if f > 1: k.box((0, -.045, f * FLOOR + .06), (w - .30, .13, .14), trim, 4.9)
        for q in (-1, 1): k.box((q * (w / 2 - .13), -.05, FLOOR + (H - FLOOR) / 2), (.26, .16, H - FLOOR), trim, 4.8)
    for yaw, half, L in ((90, w / 2, d), (270, w / 2, d), (180, d / 2, w)):          # plain windows on the other sides
        with Side(k, yaw, half):
            n = max(2, int(L / 3.2))
            for f in range(1, floors):
                for i in range(n):
                    x = -L / 2 + L * (i + .5) / n; z = f * FLOOR + 1.6; s = 4 + rng.uniform(-.7, .9); k.add([(x - .72, -.02, z - .82), (x + .72, -.02, z - .82), (x + .72, -.02, z + .82), (x - .72, -.02, z + .82)], [[0, 1, 2, 3]], trim, 4.6, 0); k.add([(x - .60, -.035, z - .70), (x + .60, -.035, z - .70), (x + .60, -.035, z + .70), (x - .60, -.035, z + .70)], [[0, 1, 2, 3]], "window", s, 0)
    parapet(k, w, d, H, trim, wall); roof_things(k, w, d, H, rng, seed % 2 == 0)
    return k.finish(name), as_glass(G.finish(name + "_Glass"))


def tower(name, w, d, floors, wall, seed, near=True):
    """Tall block: recessed glass between piers and floor slabs, with a different crown each time."""
    k, rng = Kit(seed), random.Random(seed); trim = TRIM[wall]; H = floors * FLOOR; style = seed % 4; g = .22
    for yaw, half, L in ((0, d / 2, w), (180, d / 2, w), (90, w / 2, d), (270, w / 2, d)):
        with Side(k, yaw, half):
            n = 5 if near else 4; s = (L - .5) / n
            for f in range(floors if near else 0):                                    # panes in slightly different tones
                for i in range(n):
                    x = -(L - .5) / 2 + s * i; z = f * FLOOR; c, sh = ("window_lit", 5) if rng.random() < .06 else ("window", 3.7 + rng.uniform(-.8, 1.1)); k.add([(x, g, z), (x + s, g, z), (x + s, g, z + FLOOR), (x, g, z + FLOOR)], [[0, 1, 2, 3]], c, sh, 0)
            if not near:
                for f in range(0, floors, 3): h = min(3, floors - f) * FLOOR; k.add([(-L / 2, g, f * FLOOR), (L / 2, g, f * FLOOR), (L / 2, g, f * FLOOR + h), (-L / 2, g, f * FLOOR + h)], [[0, 1, 2, 3]], "window", 3.6 + rng.uniform(-.6, .8), 0)
            pw = [.62, .34, .95, .46][style]
            for i in range(n + 1): x = -(L - .5) / 2 + s * i; k.add([(x - pw / 2, 0, 0), (x + pw / 2, 0, 0), (x + pw / 2, 0, H), (x - pw / 2, 0, H), (x - pw / 2, g, 0), (x + pw / 2, g, 0), (x + pw / 2, g, H), (x - pw / 2, g, H)], [[0, 1, 2, 3], [4, 0, 3, 7], [1, 5, 6, 2]], wall, 4.7, .12)
            step = 1 if near else 2
            for f in range(step, floors, step): h = [.95, 1.25, .55, 1.05][style]; z = f * FLOOR; k.add([(-L / 2, .04, z - h / 2), (L / 2, .04, z - h / 2), (L / 2, .04, z + h / 2), (-L / 2, .04, z + h / 2), (-L / 2, g, z + h / 2), (L / 2, g, z + h / 2), (-L / 2, g, z - h / 2), (L / 2, g, z - h / 2)], [[0, 1, 2, 3], [3, 2, 5, 4], [6, 7, 1, 0]], wall if style != 1 else trim, 4.3 if style != 1 else 4.9, .1)
            if near: k.box((0, -.03, 1.7), (L, .10, 3.4), "wall_stone", 4.4); k.box((0, -.10, 1.25), (1.9, .10, 2.5), "timber_dark", 3); k.box((0, -.50, 2.75), (3.0, 1.0, .16), trim, 5); [k.box((q * 3.0, -.09, 1.6), (1.5, .06, 1.5), "window", 4.4) for q in (-1, 1)]
    if style == 2: k.box((0, 0, H + 1.4), (w * .66, d * .66, 2.8), wall, 4.6); k.box((0, 0, H + 2.9), (w * .72, d * .72, .30), trim, 5)
    parapet(k, w, d, H, trim, wall, .8)
    if near: roof_things(k, w, d, H, rng, style == 1)
    elif style == 0: k.tube([(0, 0, H), (0, 0, H + 5)], [.16, .05], "steel", 5, sides=5); k.box((w * .2, d * .2, H + .9), (3, 2.4, 1.8), "wall_stone", 4.4)
    elif style == 3: k.tube([(-w * .2, 0, H), (-w * .2, 0, H + 2.2)], [1.2, 1.2], "steel", 5, sides=8); k.box((w * .22, d * .1, H + .8), (2.4, 2.4, 1.6), "white", 4.4)
    return k.finish(name)


def rows():
    with open(os.path.join(ecokit.ART, "layouts", "city_buildings.tsv"), encoding="utf-8-sig") as f:
        for r in csv.reader(f, delimiter="\t"):
            v = lambda s: [float(x) for x in s.split(",")]
            yield dict(kind=r[0], pos=v(r[1]), yaw=float(r[2]), center=v(r[3]), size=v(r[4]), label=r[5], door=v(r[6]) if r[6] else None, wall=WALLS[r[8].split("#")[0].split("_")[1]])


def slug(r): return "%s_%d_%d" % ("Shop" if r["label"] else "Block", round(r["pos"][0]), round(r["pos"][2]))


def run(REL=r"Level3_City\Models"):
    ecokit.new_file("L3_Buildings.blend"); ecokit.write_palette(); out = {}; used = {}; sky = {}; tem = {}
    for i, r in enumerate(rows()):
        w, d = r["size"][0], r["size"][2]                     # the old buildings of the side streets had these two swapped and overlapped each other
        floors = round(r["size"][1] / FLOOR)
        if r["kind"].startswith("Tower"):
            key = (round(w), round(d), floors, r["wall"]); seed = i * 7 % 13
            if (key, seed % 4) not in tem: tem[(key, seed % 4)] = Template(tower("t", w, d, floors, r["wall"], seed, False))
            x, z = r["center"][0], r["center"][2]; sky.setdefault((x > 0, z > 0, abs(x) > abs(z)), []).append((tem[(key, seed % 4)], ecokit.unity((x, r["pos"][1], z), r["yaw"]))); continue
        name = "L3_" + slug(r)
        if r["label"]:
            L = NAMES[r["label"]]; j = used.get(r["label"], 0); used[r["label"]] = j + 1; half = w / 2 - .9; dx = -min(r["door"][0], half)          # Unity +X is Blender -X
            a, g = shop_building(name, w, d, floors, r["wall"], r["label"], L[j % len(L)], dx, i * 5 + 3)
        else: a, g = tower(name, w, d, floors, r["wall"], i * 3 + 1), None
        a.name = name + "_LOD0"; low = ecokit.lod(a, .22); ecokit.export([a, low] + ([g] if g else []), REL + "\\Buildings\\" + name + ".fbx"); out[name] = [ecokit.stats(o)["tris"] for o in (a, low)]; low.hide_render = True
    for j, (c, items) in enumerate(sorted(sky.items())): n = "L3_Skyline_%d" % j; ob = ecokit.scatter(n, items); ecokit.export([ob], REL + "\\Buildings\\" + n + ".fbx"); out[n] = ecokit.stats(ob)["tris"]
    ecokit.save(); return out

"""Park furniture and structures. All sit on z = 0 and face -Y (Unity +Z) unless noted."""
import math, random
from mathutils import Vector, Matrix
from ecokit import Kit
from furniture import rail

TAU = 2 * math.pi


def post(k, x, y, h, w=.12, col="timber_dark", sh=4, cap=True, z0=-.05):
    k.box((x, y, z0 + (h - z0) / 2), (w, w, h - z0), col, sh, bevel=.014)
    if cap: k.box((x, y, h + .02), (w * 1.28, w * 1.28, .045), col, sh + .7, bevel=.012, taper=(.72, .72))


def picnic_table(name):
    """2.4 x 2.0 m table with two benches and splayed legs. 0.93 high."""
    k = Kit(3)
    for i in range(6): k.box((0, -.40 + .16 * i, .885), (2.36, .146, .055), "timber", 5.2 + .5 * ((i * 7) % 3 - 1), bevel=.012, jitter=.2)
    for s in (-1, 1):
        for j in (0, 1): k.box((0, s * (.77 + .155 * j), .505), (2.30, .142, .050), "timber", 5 + .5 * (j - .5) * s, bevel=.012, jitter=.2)
        x = s * .82
        for q in (-1, 1):
            k.box((x, q * .46, .43), (.085, .10, 1.02), "timber_dark", 4.4, rot=(q * 27, 0, 0), bevel=.012)
        k.box((x + s * .0, 0, .455), (.075, 1.86, .085), "timber_dark", 4.0, bevel=.012)
        k.box((x, 0, .835), (.075, .92, .075), "timber_dark", 4.0, bevel=.012)
        k.box((s * .45, 0, .66), (.80, .070, .070), "timber_dark", 3.7, rot=(0, s * 28, 0), bevel=.010)
    return k.finish(name)


def lamp(name):
    """Park lantern, 3.6 m. The glass uses the second material slot (glow)."""
    k = Kit(5); c = "iron_green"
    k.tube([(0, 0, 0), (0, 0, .10), (0, 0, .16), (0, 0, .42), (0, 0, .50), (0, 0, .56)], [.20, .20, .15, .115, .13, .085], c, 4, sides=8, jitter=.2)
    k.tube([(0, 0, .55), (0, 0, 2.9)], [.062, .046], c, 4.2, sides=8, jitter=.15)
    for z in (1.1, 2.72): k.tube([(0, 0, z - .03), (0, 0, z), (0, 0, z + .03)], [.052, .078, .052], c, 5, sides=8)
    for i in range(4):                                       # scroll brackets
        a = TAU * i / 4 + TAU / 8; o = Vector((math.cos(a), math.sin(a), 0))
        k.tube([o * .04 + Vector((0, 0, 2.74)), o * .15 + Vector((0, 0, 2.86)), o * .13 + Vector((0, 0, 3.0))], [.016, .016, .014], c, 4.6, sides=5)
    k.tube([(0, 0, 2.92), (0, 0, 2.99), (0, 0, 3.02)], [.10, .17, .17], c, 4.4, sides=8)
    for i in range(8):                                       # lantern bars
        a = TAU * i / 8
        k.tube([(math.cos(a) * .165, math.sin(a) * .165, 3.0), (math.cos(a) * .225, math.sin(a) * .225, 3.36)], [.012, .012], c, 4.2, sides=4, caps=(False, False))
    k.tube([(0, 0, 3.36), (0, 0, 3.39), (0, 0, 3.50), (0, 0, 3.55)], [.235, .285, .11, .05], c, 4.6, sides=8)
    k.tube([(0, 0, 3.54), (0, 0, 3.58), (0, 0, 3.66)], [.028, .045, .010], "brass", 4.6, sides=6)
    ob = k.finish(name)
    glow = Kit(1); glow.tube([(0, 0, 3.02), (0, 0, 3.36)], [.150, .208], "yellow", 6, sides=8, jitter=0)
    return ob, glow.finish(name + "_Glow")


def fence(name, broken=False):
    """2 m fence section, 1.4 high: a post at -1 m and two bowed rails that run into the next section."""
    k = Kit(11 if not broken else 12)
    for x in (-1.0,) if not broken else (-1.0, 1.0):
        post(k, x, 0, 1.30, .135, "timber_dark", 4.2)
    for z, h in ((.50, .125), (.94, .135)):
        k.box((0, -.045, z), (2.0, .050, h), "timber", 4.6 if z < .7 else 5.2, bevel=.012, jitter=.35)
        for x in (-1.0, 1.0): k.box((x * .985, -.078, z), (.022, .018, .022), "iron", 5, jitter=0)
    return k.finish(name)


def planting_bed(name, w=3.15, d=2.15, h=.30, soil=True):
    """Raised timber bed. The soil mound sits just under the rim."""
    k = Kit(6)
    for s in (-1, 1):
        for i, z in enumerate((.075, .222)):
            k.box((0, s * (d / 2 - .045), z), (w - .02, .085, .142), "timber", 4.6 + .5 * i, bevel=.012)
            k.box((s * (w / 2 - .045), 0, z), (.085, d - .18, .142), "timber", 5.0 - .5 * i, bevel=.012)
    for x in (-1, 1):
        for y in (-1, 1): k.box((x * (w / 2 - .09), y * (d / 2 - .09), .17), (.12, .12, .36), "timber_dark", 4.2, bevel=.014)
    if soil: k.blob((0, 0, .15), (w * .455, d * .44, .13), "soil", 4, subdiv=3, amp=.05, freq=3, seed=4, flat=.1, jitter=.7, light=.6, ratio=.5)
    return k.finish(name)


def garden_frame(name, w=9.5, d=6.8, h=.60):
    """Large raised garden for Area 2: stacked sleepers with corner posts and a wide rim to sit on."""
    k = Kit(8)
    for s in (-1, 1):
        for i, z in enumerate((.10, .295, .48)):
            for j in range(4):
                L = w / 4
                k.box((-w / 2 + L * (j + .5), s * (d / 2 - .11), z), (L - .015, .19, .185), "timber", 4.4 + .45 * ((i + j) % 3), bevel=.018)
            for j in range(3):
                L = (d - .4) / 3
                k.box((s * (w / 2 - .11), -d / 2 + .2 + L * (j + .5), z), (.19, L - .015, .185), "timber", 4.4 + .45 * ((i + j + 1) % 3), bevel=.018)
        k.box((0, s * (d / 2 - .13), .592), (w + .04, .30, .045), "timber", 5.8, bevel=.012)
        k.box((s * (w / 2 - .13), 0, .592), (.30, d - .52, .045), "timber", 5.6, bevel=.012)
    for x in (-1, 1):
        for y in (-1, 1): k.box((x * (w / 2 - .13), y * (d / 2 - .13), .34), (.30, .30, .72), "timber_dark", 4.4, bevel=.02)
    return k.finish(name)


# ------------------------------------------------------------------ signs

def park_sign(name):
    """Entrance sign, 1.93 m high. The board's face is at y = -0.045 and 2.5 m wide enough for its lettering."""
    k = Kit(9)
    for s in (-1, 1): post(k, s * 1.32, .05, 1.92, .15, "timber_dark", 4.2)
    k.box((0, .03, 1.585), (2.62, .10, .86), "leaf_deep", 2.6, bevel=.018, jitter=0)
    for z in (1.13, 2.04): k.box((0, .022, z), (2.72, .15, .085), "timber", 5.2, bevel=.014)
    for s in (-1, 1): k.box((s * 1.30, .022, 1.585), (.085, .15, .86), "timber", 4.8, bevel=.014)
    k.box((0, .04, 2.16), (2.94, .34, .06), "roof_red", 4.4, bevel=.012)                       # little roof
    for s in (-1, 1): k.box((0, .04 + s * .13, 2.225), (3.0, .32, .05), "roof_red", 4.8 + .4 * s, rot=(s * -26, 0, 0), bevel=.010)
    for i, x in enumerate((-1.0, .98)):                                                          # painted leaves in the corners
        k.blob((x, -.025, 1.30), (.10, .010, .055), "leaf_lime", 5, subdiv=1, amp=0, light=0); k.blob((x + .09, -.025, 1.34), (.08, .010, .045), "leaf_oak", 5, subdiv=1, amp=0, light=0)
    return k.finish(name)


def garden_sign(name):
    """Post and plate for the community garden. Built along Y because its text lies on the X faces. Plate 0.24 x 3.8 x 0.55 at z 0."""
    k = Kit(10)
    k.box((0, 0, 0), (.225, 3.78, .53), "timber_dark", 3.2, bevel=.02, jitter=.1)
    for z in (-.285, .285): k.box((0, 0, z), (.262, 3.92, .065), "timber", 5, bevel=.012)
    for s in (-1, 1): k.box((0, s * 1.93, 0), (.262, .075, .60), "timber", 4.6, bevel=.012)
    k.box((0, 0, .36), (.40, 4.10, .05), "roof_red", 4.6, bevel=.012)
    for s in (-1, 1): post(k, 0, s * 1.35, -.24, .15, "timber_dark", 4.2, False, -1.66)
    return k.finish(name)


# ------------------------------------------------------------------ sorting stations

def recycle_bin(name, col, icon):
    """Sorting bin, 1.0 x 0.94 m, 1.45 high: tapered body, hooded slot, wheels, handle and a raised picture of what goes in."""
    k = Kit(20)
    fr = lambda z: 1 - .05 * (1 - z / 1.2)                                                    # slightly narrower at the foot
    lv = [.09, .13, .60, 1.13, 1.17]
    rings = []
    for z in lv:
        w, d = .45 * fr(z), .40 * fr(z); c = .07
        if z in (.09, 1.17): w -= .02; d -= .02
        rings.append([(w - c, -d, z), (w, -d + c, z), (w, d - c, z), (w - c, d, z), (-w + c, d, z), (-w, d - c, z), (-w, -d + c, z), (-w + c, -d, z)])
    k.loft(rings, col, 4.1, .18)
    for s in (-1, 1):                                                                           # moulded side ribs
        for y in (-.18, .0, .18): k.box((s * .442, y, .62), (.03, .055, .84), col, 4.7, bevel=.010)
        k.tube([(s * .33, .39, .10), (s * .43, .39, .10)], [.105, .105], "rubber", 4, sides=10); k.tube([(s * .425, .39, .10), (s * .445, .39, .10)], [.05, .05], "steel", 5, sides=8)
        k.box((s * .34, -.33, .05), (.10, .12, .10), "rubber", 4, bevel=.015)
    k.box((0, 0, 1.19), (1.0, .92, .075), "iron", 4.4, bevel=.02)                               # rim and lid
    ld = [(1.0, .92, 1.225), (.96, .88, 1.30), (.74, .62, 1.41), (.50, .40, 1.435)]
    k.loft([[(w / 2 - .06, -d / 2, z), (w / 2, -d / 2 + .06, z), (w / 2, d / 2 - .06, z), (w / 2 - .06, d / 2, z), (-w / 2 + .06, d / 2, z), (-w / 2, d / 2 - .06, z), (-w / 2, -d / 2 + .06, z), (-w / 2 + .06, -d / 2, z)] for w, d, z in ld], col, 4.8, .2)
    k.box((0, -.415, 1.035), (.60, .035, .165), "black", 3, bevel=.008)                         # slot with a hood
    k.box((0, -.455, 1.135), (.68, .11, .035), "iron", 5, rot=(16, 0, 0), bevel=.008)
    for s in (-1, 1): k.box((s * .325, -.430, 1.04), (.035, .055, .20), "iron", 4.6, bevel=.008)
    k.box((0, -.402, .84), (.80, .035, .235), "cream", 5.4, bevel=.012, jitter=0)               # label plate, lettering goes on top
    k.tube([(-.30, .455, 1.18), (-.30, .52, 1.20), (.30, .52, 1.20), (.30, .455, 1.18)], [.022] * 4, "iron", 4, sides=6)
    y = -.415                                                                                    # raised picture
    def disc(x, z, rx, rz, c, s, dy=0): k.add([(x, y - .022 - dy, z)] + [(x + math.cos(TAU * i / 12) * rx, y - .014 - dy, z + math.sin(TAU * i / 12) * rz) for i in range(12)], [[0, 1 + i, 1 + (i + 1) % 12] for i in range(12)], c, s, 0)
    disc(0, .455, .215, .215, "white", 5)
    if icon == "bottle":
        P = [(-.062, .29), (.062, .29), (.072, .34), (.072, .47), (.035, .545), (.035, .575), (-.035, .575), (-.035, .545), (-.072, .47), (-.072, .34)]
        k.add([(x, y - .030, z) for x, z in P], [list(range(len(P)))], col, 3.6, 0); k.box((0, y - .030, .605), (.085, .012, .045), "iron", 4); k.box((0, y - .034, .405), (.144, .006, .07), "white", 5, jitter=0)
    elif icon == "paper":
        for dx, dz, r, s in ((.03, .015, -9, 4.6), (-.02, -.01, 6, 3.4)):
            k.box((dx, y - .026 - (.008 if s < 4 else 0), .455 + dz), (.185, .008, .25), "bin_yellow", s, rot=(0, r, 0), jitter=0)
        for i in range(4): k.box((-.02, y - .040, .525 - .045 * i), (.12 if i < 3 else .07, .005, .014), "white", 5, rot=(0, 6, 0), jitter=0)
    else:
        P = [(0, .305), (.085, .345), (.118, .43), (.10, .515), (.035, .545), (0, .525), (-.035, .545), (-.10, .515), (-.118, .43), (-.085, .345)]
        k.add([(x, y - .030, z) for x, z in P], [list(range(len(P)))], "red", 4.4, 0); k.box((.012, y - .032, .575), (.016, .010, .07), "bark", 4, rot=(0, 14, 0))
        k.add([(.02, y - .034, .565), (.075, y - .034, .615), (.125, y - .034, .605), (.08, y - .034, .565)], [[0, 1, 2, 3][::-1]], "leaf_oak", 4.6, 0)
    return k.finish(name, fix_normals=False)


def shingle_roof(k, w, d, z, rise, col="roof_red", rows=5, over=.0):
    """Gable roof with the ridge along X, made of staggered shingle courses."""
    ang = math.atan2(rise, d / 2); L = math.hypot(rise, d / 2)
    for s in (-1, 1):
        for r in range(rows):
            t = (r + .5) / rows; y = s * (d / 2) * (1 - t); zz = z + rise * t
            n = max(3, int(w / .85)); off = .5 * (r % 2)
            for i in range(n + 1):
                x0, x1 = max(-w / 2, -w / 2 + (i - off) * w / n), min(w / 2, -w / 2 + (i + 1 - off) * w / n)
                if x1 - x0 < .05: continue
                k.box(((x0 + x1) / 2, y, zz + .03 + .012 * ((i + r) % 2)), (x1 - x0 - .012, L / rows * 1.22, .05), col, 4 + .55 * ((i * 5 + r * 3) % 3 - 1), rot=(s * -math.degrees(ang) + s * 3, 0, 0), jitter=.15)
    k.box((0, 0, z + rise + .055), (w + .10, .17, .075), "timber_dark", 4.6, bevel=.015)


def shelter_small(name):
    """Sorting shelter for Area 1. Two posts 5.2 m apart, header board with a clean face at y = -1.065 for its lettering.
    Origin on the ground midway between the posts."""
    k = Kit(30)
    for s in (-1, 1):
        k.box((s * 2.6, 0, 1.30), (.19, .19, 2.64), "timber_dark", 4.2, bevel=.018); k.box((s * 2.6, 0, .10), (.32, .32, .24), "stone", 4, bevel=.03, taper=(.86, .86))
        k.box((s * 2.6, -.52, 2.36), (.13, 1.24, .14), "timber", 4.6, bevel=.012)                 # arm to the front
        k.box((s * 2.6, -.38, 2.05), (.10, .10, .86), "timber", 4.4, rot=(48, 0, 0), bevel=.012)  # brace
        k.box((s * 2.19, 0, 2.17), (.90, .10, .10), "timber", 4.4, rot=(0, s * 45, 0), bevel=.012)
    k.box((0, 0, 2.43), (5.5, .17, .17), "timber", 4.8, bevel=.015)
    k.box((0, -.995, 2.235), (5.5, .13, .34), "timber_dark", 3.4, bevel=.02, jitter=0)            # header with the lettering
    for z in (2.05, 2.42): k.box((0, -1.01, z), (5.62, .17, .055), "timber", 5.4, bevel=.012)
    M = Matrix.Translation((0, -.42, 0)); old, k.M = k.M, k.M @ M
    shingle_roof(k, 5.9, 1.95, 2.50, .46, rows=4)
    for s in (-1, 1): k.add([(s * 2.86, -.93, 2.47), (s * 2.86, .93, 2.47), (s * 2.86, 0, 2.93)], [[0, 1, 2] if s > 0 else [2, 1, 0]], "timber", 5, .1)
    k.M = old
    return k.finish(name)


def pavilion(name, w=8.25, d=9.5):
    """Collection pavilion for Area 2. Ridge along X, 8.25 wide, 9.5 deep, open on the front. Origin on the ground under the middle.
    Eaves at 3.0 m, the flat collider of the old roof lies inside the frame."""
    k = Kit(31)
    for x in (-3.65, 3.65):
        for y in (-3.75, 4.0):
            k.box((x, y, 1.52), (.24, .24, 3.05), "timber_dark", 4.2, bevel=.02); k.box((x, y, .14), (.42, .42, .32), "stone", 4, bevel=.04, taper=(.85, .85))
            t = -1 if y < 0 else 1
            k.box((x, y - t * .42, 2.62), (.12, .12, .95), "timber", 4.6, rot=(t * 45, 0, 0), bevel=.012)   # braces lean from the post up to the beam
            k.box((x - math.copysign(.42, x), y, 2.62), (.12, .12, .95), "timber", 4.6, rot=(0, -math.copysign(45, x), 0), bevel=.012)
        k.box((x, .125, 3.05), (.20, 8.6, .20), "timber", 4.6, bevel=.016)
    for y in (-3.75, .125, 4.0): k.box((0, y, 3.02), (7.9, .18, .20), "timber", 5, bevel=.016)
    for i in range(7): k.box((-3.6 + 1.2 * i, 0, 3.16), (.09, 9.1, .10), "timber_dark", 4.4, bevel=.01)
    shingle_roof(k, w + .3, d, 3.18, 1.35, rows=7)
    for s in (-1, 1):
        k.add([(s * (w / 2 - .05), -d / 2 + .12, 3.16), (s * (w / 2 - .05), d / 2 - .12, 3.16), (s * (w / 2 - .05), 0, 4.48)], [[0, 1, 2] if s > 0 else [2, 1, 0]], "timber", 5.2, .1)
        for i in range(5): k.box((s * (w / 2 + .0), -3 + 1.5 * i, 3.18 + (1.32 * (1 - abs(-3 + 1.5 * i) / 4.75)) / 2), (.05, .07, 1.32 * (1 - abs(-3 + 1.5 * i) / 4.75)), "timber_dark", 4.4)
    for z in (.95, 1.55): k.box((0, 4.0, z), (7.1, .07, .16), "timber", 4.8, bevel=.012)          # back rails
    return k.finish(name)


# ------------------------------------------------------------------ gate and bridge (built along Y: the way runs along X)

def gate_frame(name):
    """Gate to Area 2. Pillars at y = -5.2 and 5.2, sign face at x = -0.15 between z 3.24 and 4.24. Origin on the ground in the middle."""
    k = Kit(40)
    for s in (-1, 1):
        y = s * 5.2
        for i in range(9):                                                                       # stacked stone courses
            z = .225 + .45 * i; q = .80 if i % 2 else .765
            k.box((0, y, z), (q, q, .435), "stone_warm" if i % 3 else "stone", 4 + .5 * ((i * 5) % 3 - 1), bevel=.035, jitter=.3)
        k.box((0, y, 4.10), (1.0, 1.0, .14), "stone", 5, bevel=.035); k.box((0, y, 4.24), (.72, .72, .16), "stone", 4.4, bevel=.04, taper=(.55, .55))
        k.box((0, y, .09), (1.02, 1.02, .22), "stone_dark", 4.6, bevel=.04)
    k.box((0, 0, 4.45), (.50, 11.2, .30), "timber_dark", 4.2, bevel=.03)                          # lintel
    k.box((0, 0, 4.67), (.86, 11.7, .10), "timber", 5, bevel=.02)
    for i in range(12): k.box((0, -5.5 + 1.0 * i, 4.78), (1.10, .13, .13), "timber", 4.4 + .5 * (i % 2), bevel=.015)
    for s in (-1, 1):                                                                              # braces
        k.box((0, s * 4.42, 3.98), (.16, .16, 1.25), "timber", 4.6, rot=(s * 48, 0, 0), bevel=.015)
        for y in (3.32,): k.box((0, s * y, 3.74), (.24, .12, 1.12), "timber", 5.2, bevel=.016)     # sign frame ends
        k.tube([(0, s * 2.6, 4.32), (0, s * 2.6, 4.22)], [.03, .03], "iron", 4, sides=6)
    k.box((-.06, 0, 3.74), (.176, 6.58, .98), "timber_dark", 2.9, bevel=.012, jitter=0)            # board behind the lettering
    for z in (3.22, 4.26): k.box((-.06, 0, z), (.25, 6.75, .075), "timber", 5.4, bevel=.014)
    return k.finish(name)


def gate_leaf(name):
    """One gate leaf hinged at the origin, closing towards +Y in Blender. 2.4 wide, 2.36 high, bottom at z 0."""
    k = Kit(41)
    n = 7; w = 2.36 / n
    for i in range(n):
        h = 2.12 + .20 * math.sin(math.pi * (i + .5) / (n * 2))
        k.box((0, .02 + w * (i + .5), h / 2), (.075, w - .014, h), "timber", 4.6 + .45 * ((i * 4) % 3 - 1), bevel=.012, jitter=.2)
        k.box((0, .02 + w * (i + .5), h + .02), (.075, (w - .02) * .7, .07), "timber", 5.2, bevel=.012, taper=(1, .3))
    for s in (-1, 1):
        for z in (.36, 1.86): k.box((s * .062, 1.20, z), (.05, 2.34, .16), "timber_dark", 4.4, bevel=.012)
        L = math.hypot(2.2, 1.34)
        k.box((s * .060, 1.20, 1.11), (.045, L, .13), "timber_dark", 4.0, rot=(math.degrees(math.atan2(1.34, 2.2)), 0, 0), bevel=.012)
        for z in (.36, 1.86):
            k.box((s * .094, .42, z), (.018, .84, .075), "iron", 4.6, bevel=.006); k.tube([(s * .094, .86, z), (s * .106, .86, z)], [.055, .055], "iron", 5, sides=8)
            for y in (.18, .42, .66): k.box((s * .108, y, z), (.014, .032, .032), "steel", 5, jitter=0)
        k.tube([(s * .10, 2.18, 1.02), (s * .15, 2.18, 1.06), (s * .15, 2.18, 1.24), (s * .10, 2.18, 1.28)], [.016] * 4, "iron", 5, sides=6)
    for z in (.36, 1.86): k.tube([(0, 0, z - .11), (0, 0, z + .11)], [.045, .045], "iron", 4, sides=8)
    return k.finish(name)


def bridge(name, L=12.65, W=3.80):
    """Timber bridge along X. Deck top at z 0, rails 1.06 above it. The last 2 m (Unity +X end) dips 0.085 to meet Area 2."""
    k = Kit(42); rng = random.Random(4); n = 38
    dip = lambda x: -.085 * max(0, min(1, (-x - 4.32) / 2))
    for i in range(n):
        x = -L / 2 + L * (i + .5) / n
        k.box((x, rng.uniform(-.02, .02), -.045 + dip(x)), (L / n - .022, W + rng.uniform(-.05, .02), .09), "timber", 4.8 + rng.uniform(-.7, .7), bevel=0, jitter=0)
    for s in (-1, 1):
        k.box((0, s * 1.55, -.20), (L, .16, .16), "timber_dark", 3.8, bevel=.015)
        for i in range(8):
            x = -L / 2 + .16 + (L - .32) * i / 7
            k.box((x, s * 1.83, .48), (.15, .15, 1.20), "timber_dark", 4.3, bevel=.016); k.box((x, s * 1.83, 1.10), (.20, .20, .06), "timber_dark", 5, bevel=.014, taper=(.6, .6))
            if i < 7:
                m = x + (L - .32) / 14; g = (L - .32) / 7
                q = math.degrees(math.atan2(.46, g))
                for t in (-1, 1): k.box((m, s * 1.83, .72), (math.hypot(g, .46) - .12, .045, .06), "timber", 4.2, rot=(0, t * q, 0))
        k.box((0, s * 1.83, .52), (L, .075, .10), "timber", 4.8, bevel=.012); k.box((0, s * 1.83, 1.01), (L, .15, .11), "timber", 5.4, bevel=.016)
    return k.finish(name)


# ------------------------------------------------------------------ play

def swing_frame(name):
    """Two-seat swing frame, 3.6 wide, 2.35 high."""
    k = Kit(50)
    for s in (-1, 1):
        for q in (-1, 1): k.tube([(s * 1.95, q * .82, -.05), (s * 1.72, 0, 2.32)], [.062, .055], "bin_blue" if s < 0 else "red", 4.4, sides=8)
        k.tube([(s * 1.845, -.44, 1.05), (s * 1.845, .44, 1.05)], [.04, .04], "yellow", 4.6, sides=6)
        for q in (-1, 1): k.box((s * 1.95, q * .82, .02), (.20, .20, .06), "iron", 4, bevel=.015)
    k.tube([(-1.86, 0, 2.32), (1.86, 0, 2.32)], [.062, .062], "yellow", 4.6, sides=8)
    for x in (-.86, .86):
        for d in (-.31, .31): k.tube([(x + d, 0, 2.24), (x + d, 0, 2.40)], [.078, .078], "iron", 4.4, sides=8)
    return k.finish(name)


def swing_seat(name):
    """Seat and ropes. Origin at the pivot, seat 1.82 below."""
    k = Kit(51)
    for s in (-1, 1):
        k.tube([(s * .31, 0, 0), (s * .31, 0, -1.80)], [.012, .012], "timber_grey", 4, sides=5, caps=(False, False))
        k.blob((s * .31, 0, -1.86), (.028, .028, .035), "timber_grey", 3.6, subdiv=1, amp=0)
    k.box((0, 0, -1.82), (.72, .26, .045), "red", 4.6, bevel=.014)
    return k.finish(name)


def ball(name, a="red", b="white"):
    """Play ball, 0.26 across, with coloured panels."""
    import bmesh
    k = Kit(52); t = bmesh.new(); bmesh.ops.create_uvsphere(t, u_segments=12, v_segments=8, radius=.13)
    return_faces = k.add_bm(t, lambda f, i: (["red", "white", "bin_blue", "white", "yellow", "white"][int((math.atan2(f.calc_center_median().y, f.calc_center_median().x) + math.pi) / TAU * 5.999)], 5))
    return k.finish(name)


def cup(name):
    """Takeaway coffee cup, 0.13 high. Origin at the grip."""
    k = Kit(53)
    k.tube([(0, 0, -.065), (0, 0, .055)], [.030, .041], "white", 5, sides=10, jitter=0)
    k.tube([(0, 0, -.030), (0, 0, .024)], [.0345, .0400], "timber", 5, sides=10, jitter=.1, caps=(False, False))
    k.tube([(0, 0, .050), (0, 0, .060), (0, 0, .068), (0, 0, .074)], [.0455, .0455, .037, .036], "bark", 3.4, sides=10, jitter=0)
    return k.finish(name)


def noticeboard(name):
    """Map board beside the fountain plaza."""
    k = Kit(54)
    for s in (-1, 1): post(k, s * .72, 0, 1.72, .11, "timber_dark", 4.2)
    k.box((0, 0, 1.24), (1.42, .06, .84), "cream", 5, bevel=.010, jitter=0)
    for z in (.80, 1.68): k.box((0, 0, z), (1.52, .10, .065), "timber", 5, bevel=.010)
    k.box((0, -.02, 1.80), (1.80, .44, .05), "roof_red", 4.6, rot=(12, 0, 0), bevel=.010)
    k.box((0, -.036, 1.24), (1.28, .012, .72), "leaf_oak", 4.6, jitter=0)                          # map
    ringp = [(math.cos(TAU * i / 16), math.sin(TAU * i / 16)) for i in range(16)]
    k.add([(-.28 + c * r, -.046, 1.24 + s * r) for r in (.26, .20) for c, s in ringp], [[i, (i + 1) % 16, 16 + (i + 1) % 16, 16 + i] for i in range(16)], "path", 5, 0)
    k.add([(-.28, -.046, 1.24)] + [(-.28 + c * .075, -.046, 1.24 + s * .075) for c, s in ringp], [[0, 1 + i, 1 + (i + 1) % 16] for i in range(16)], "water", 5, 0)
    for x, z, w, h in ((.17, 1.24, .30, .05), (.45, 1.24, .30, .05), (.42, 1.40, .22, .04), (.32, 1.32, .04, .16), (.52, 1.32, .04, .16), (.38, 1.12, .04, .2)): k.box((x, -.046, z), (w, .004, h), "path", 5, jitter=0)
    k.box((.42, -.046, 1.345), (.12, .005, .06), "water", 5, jitter=0)
    k.blob((-.28, -.052, 1.01), (.022, .01, .022), "red", 5, subdiv=1, amp=0)
    return k.finish(name)

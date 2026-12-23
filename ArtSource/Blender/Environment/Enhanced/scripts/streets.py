"""Roads, pavements, street furniture, the city park pieces, the metro station, the train and the road tunnels.

Large pieces are laid out in Unity metres with U(x, z, h): road centre lines are the two axes, road surface at 0.02,
pavement at 0.12. Small pieces stand on z = 0 with the front to -Y.
"""
import math, random
from mathutils import Vector, Matrix
import bpy, ecokit
from ecokit import Kit
from ground import U, turned
from beach import two_sided, lathe, ring
from cityblocks import as_glass
from nature import crown, limb

TAU = 2 * math.pi
ROAD, WALK = .02, .12


def slab(k, x0, x1, z0, z1, h, col, s, jitter=0.0): k.add([U(x0, z0, h), U(x1, z0, h), U(x1, z1, h), U(x0, z1, h)], [[0, 1, 2, 3][::1]], col, s, jitter)
def block(k, x0, x1, z0, z1, h0, h1, col, s, top=None, jitter=.1):
    """Box given by its Unity corners; the bottom is left out."""
    P = [U(x, z, h) for h in (h0, h1) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]; k.add(P, [[4, 5, 6, 7]], top or col, s + .5, jitter); k.add(P, [[0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]], col, s - .2, jitter)


# ------------------------------------------------------------------ roads

def roads(name):
    """Both roads up to the tunnels, with patched asphalt, gutters, kerbs and markings."""
    k = Kit(1); rng = random.Random(1); far = 84
    def strip(a, b, along):                                                # a..b along the road, asphalt in uneven repairs
        p = a
        while p < b - .01:
            q = min(b, p + rng.choice((3.4, 4.6, 6.2))); m = rng.uniform(-1.2, 1.2) if rng.random() < .22 else None; s = 4 + rng.uniform(-.35, .35)
            cuts = [(-4, 4, "asphalt", s)] if m is None else [(-4, m, "asphalt", s), (m, 4, "asphalt_new", 4 + rng.uniform(-.3, .3))]
            for u, v, c, sh in cuts: (slab(k, p, q, u, v, ROAD, c, sh) if along == "x" else slab(k, u, v, p, q, ROAD, c, sh))
            p = q
    slab(k, -4, 4, -4, 4, ROAD, "asphalt", 4.2)
    for s in (-1, 1): strip(4, far, "x") if s > 0 else strip(-far, -4, "x"); strip(4, far, "z") if s > 0 else strip(-far, -4, "z")
    h = ROAD + .008
    def mark(x0, x1, z0, z1, c="white", s=5.2): slab(k, x0, x1, z0, z1, h, c, s, .15)
    for sg in (-1, 1):
        a = 11.2
        while a < far - 2:                                                 # centre dashes
            if sg > 0: mark(a, a + 1.7, -.07, .07, "canvas_yellow"); mark(-.07, .07, a, a + 1.7, "canvas_yellow")
            else: mark(-a - 1.7, -a, -.07, .07, "canvas_yellow"); mark(-.07, .07, -a - 1.7, -a, "canvas_yellow")
            a += 3.1
        for e in (-3.62, 3.62): mark(*(sorted((sg * 10.2, sg * far))), e - .05, e + .05); mark(e - .05, e + .05, *(sorted((sg * 10.2, sg * far))))       # edge lines
        for i in range(9):                                                 # zebra bars run along the traffic
            y = -3.52 + .88 * i; mark(*(sorted((sg * 5.35, sg * 9.05))), y - .24, y + .24, s=5.6); mark(y - .24, y + .24, *(sorted((sg * 5.35, sg * 9.05))), s=5.6)
    for (x0, x1, z0, z1) in ((-10.25, -9.95, .15, 3.5), (9.95, 10.25, -3.5, -.15), (-3.5, -.15, -10.25, -9.95), (.15, 3.5, 9.95, 10.25)): mark(x0, x1, z0, z1, s=5.6)    # stop lines (traffic keeps left)
    for x, z in ((22, 1.4), (-18, -2.2), (1.6, 27), (-2.4, -19), (.8, .9)):                                                                             # manholes
        c = [(x + math.cos(TAU * i / 10) * .38, z + math.sin(TAU * i / 10) * .38) for i in range(10)]; k.add([U(x, z, h)] + [U(a, b, h) for a, b in c], [[0, 1 + (i + 1) % 10, 1 + i][::-1] for i in range(10)], "iron", 5, .2)
    # kerbs with gutters; lowered at the crossings
    for sx in (-1, 1):
        for sz in (-1, 1):
            for a, b in ((4, 5.1), (9.3, 60)):
                x0, x1 = sorted((sx * a, sx * b)); z0, z1 = sorted((sz * 4, sz * 4.24)); block(k, x0, x1, z0, z1, 0, WALK + .012, "kerb", 5); g0, g1 = sorted((sz * 3.82, sz * 4)); slab(k, x0, x1, g0, g1, h - .003, "concrete", 4, .1)
                x0, x1 = sorted((sx * 4, sx * 4.24)); z0, z1 = sorted((sz * a, sz * b)); block(k, x0, x1, z0, z1, 0, WALK + .012, "kerb", 5); g0, g1 = sorted((sx * 3.82, sx * 4)); slab(k, g0, g1, z0, z1, h - .003, "concrete", 4, .1)
            for horizontal in (True, False):                                # dropped kerb: a short ramp with yellow blister paving
                a0, a1 = sorted((sx * 5.1, sx * 9.3)); b0, b1 = sorted((sz * 4, sz * 4.5)); P = [(a0, sz * 4, ROAD + .004), (a1, sz * 4, ROAD + .004), (a1, sz * 4.5, WALK + .008), (a0, sz * 4.5, WALK + .008)]
                if not horizontal: a0, a1 = sorted((sz * 5.1, sz * 9.3)); P = [(sx * 4, a0, ROAD + .004), (sx * 4, a1, ROAD + .004), (sx * 4.5, a1, WALK + .008), (sx * 4.5, a0, WALK + .008)]
                q = [U(x, z, hh) for x, z, hh in P]; n = (q[1] - q[0]).cross(q[2] - q[0]); k.add(q if n.z > 0 else q[::-1], [[0, 1, 2, 3]], "kerb", 4.6, .1)
                P2 = [(x, (sz * 5.1 if abs(z) > 4.4 else sz * 4.5), WALK + .010) for x, z, _ in P] if horizontal else [((sx * 5.1 if abs(x) > 4.4 else sx * 4.5), z, WALK + .010) for x, z, _ in P]
                q = [U(x, z, hh) for x, z, hh in P2]; n = (q[1] - q[0]).cross(q[2] - q[0]); k.add(q if n.z > 0 else q[::-1], [[0, 1, 2, 3]], "canvas_yellow", 4.4, .2)
    return k.finish(name)


def pavement(name, sx, sz, cut=None, seed=1):
    """Paving of one 42 m block in slabs of mixed tone. cut = (x0, x1, z0, z1) stays open for the station stairs."""
    k = Kit(seed); rng = random.Random(seed); n = 28; s = 42 / n; base = "tile_warm" if (sx > 0) == (sz > 0) else "tile_grey"
    for i in range(n):
        for j in range(n):
            x0, x1 = sorted((sx * (4 + s * i), sx * (4 + s * (i + 1)))); z0, z1 = sorted((sz * (4 + s * j), sz * (4 + s * (j + 1))))
            if cut and x1 > cut[0] + .01 and x0 < cut[1] - .01 and z1 > cut[2] + .01 and z0 < cut[3] - .01:
                # clip the slab against the opening
                for a0, a1, b0, b1 in ((x0, min(x1, cut[0]), z0, z1), (max(x0, cut[1]), x1, z0, z1), (max(x0, cut[0]), min(x1, cut[1]), z0, min(z1, cut[2])), (max(x0, cut[0]), min(x1, cut[1]), max(z0, cut[3]), z1)):
                    if a1 - a0 > .01 and b1 - b0 > .01: slab(k, a0, a1, b0, b1, WALK, base, 4.6 + rng.uniform(-.12, .12))
                continue
            edge = i < 2 or j < 2; slab(k, x0, x1, z0, z1, WALK, "tile_grey" if edge and base == "tile_warm" else "tile_warm" if edge else base, 4.6 + (rng.uniform(-.55, .55) if rng.random() < .12 else rng.uniform(-.12, .12)) + (.18 if (i + j) % 2 else 0))
    for a, b, c, d in ((4, 46, 45.8, 46), (45.8, 46, 4, 46)): x0, x1 = sorted((sx * a, sx * b)); z0, z1 = sorted((sz * c, sz * d)); block(k, x0, x1, z0, z1, -.2, WALK, "kerb", 4.6)
    return k.finish(name)


def pavement_ends(name):
    """Pavement strips from the edge of the blocks (46 m) to the tunnels (60 m), where the last shops stand."""
    k = Kit(6); rng = random.Random(6)
    for sx in (-1, 1):
        for sz in (-1, 1):
            base = "tile_warm" if (sx > 0) == (sz > 0) else "tile_grey"; edge = "tile_grey" if base == "tile_warm" else "tile_warm"
            for i in range(10):
                for j in range(3):
                    a0, a1 = 46 + 1.4 * i, 47.4 + 1.4 * i; b0, b1 = 4 + 1.4 * j, 5.4 + 1.4 * j; s = 4.6 + rng.uniform(-.12, .12) + (.18 if (i + j) % 2 else 0); c = edge if j < 2 else base
                    slab(k, *sorted((sx * a0, sx * a1)), *sorted((sz * b0, sz * b1)), WALK, c, s); slab(k, *sorted((sx * b0, sx * b1)), *sorted((sz * a0, sz * a1)), WALK, c, s)
            block(k, *sorted((sx * 46, sx * 60)), *sorted((sz * 8.2, sz * 8.36)), -.2, WALK, "kerb", 4.6); block(k, *sorted((sx * 8.2, sx * 8.36)), *sorted((sz * 46, sz * 60)), -.2, WALK, "kerb", 4.6)
    return k.finish(name)


def surroundings(name):
    """Grass and streets under the skyline, one large sheet with quiet tone changes."""
    k = Kit(4); rng = random.Random(4); X = [-250, -150, -108, -84, -46, -4, 4, 46, 84, 108, 150, 250]
    for i in range(len(X) - 1):
        for j in range(len(X) - 1):
            x0, x1, z0, z1 = X[i], X[i + 1], X[j], X[j + 1]; cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
            if abs(cx) < 46 and abs(cz) < 46 or abs(cx) < 4 or abs(cz) < 4: continue
            slab(k, x0, x1, z0, z1, -.05, "grass" if (i + j) % 2 else "leaf_oak", 3.8 + rng.uniform(-.4, .4))
    for s in (-1, 1): slab(k, *sorted((s * 84, s * 250)), -4, 4, -.02, "asphalt", 3.8); slab(k, -4, 4, *sorted((s * 84, s * 250)), -.02, "asphalt", 3.8)
    return k.finish(name)


# ------------------------------------------------------------------ street furniture

def railing(name, L):
    """Guard railing along X with rounded posts, planters' green and a reflective band. 0.95 high."""
    k = Kit(5); n = max(2, round(L / 2)); c = "iron_green"
    for i in range(n + 1): x = -L / 2 + L * i / n; k.tube([(x, 0, 0), (x, 0, .92), (x, 0, .97), (x, 0, 1.0)], [.038, .038, .052, .02], c, 4.6, sides=7); k.box((x, 0, .03), (.15, .13, .06), c, 4, bevel=.015); k.tube([(x, 0, .72), (x, 0, .80)], [.041, .041], "white", 5.6, sides=7)
    for z, r in ((.90, .030), (.18, .024)): k.tube([(-L / 2, 0, z), (L / 2, 0, z)], [r, r], c, 5, sides=6)
    m = round(L / .25)
    for i in range(m): x = -L / 2 + L * (i + .5) / m; k.box((x, 0, .54), (.022, .022, .70), c, 4.4, jitter=0)
    return k.finish(name)


def street_lamp(name):
    """Lamp 5.2 m high, arm towards -Y (the road). Returns the post and the glowing panel."""
    k = Kit(6); c = "iron"; k.tube([(0, 0, 0), (0, 0, .12), (0, 0, .18), (0, 0, .85), (0, 0, .95)], [.17, .17, .12, .10, .075], c, 4.4, sides=8); k.tube([(0, 0, .9), (0, 0, 4.6), (0, -.18, 5.02), (0, -.62, 5.20), (0, -1.05, 5.22)], [.062, .048, .046, .042, .040], c, 4.8, sides=7)
    k.box((0, -1.28, 5.20), (.34, .86, .10), c, 5, bevel=.035, taper=(.8, .9)); k.tube([(0, 0, 3.4), (0, 0, 3.52)], [.075, .075], "brass", 4.6, sides=7)
    k.box((0, -.10, 3.05), (.05, .20, .05), c, 4.6); two_sided(k, [(-.02, -.12, 3.0), (-.02, -.52, 3.0), (-.02, -.52, 2.12), (-.02, -.12, 2.12)], [[0, 1, 2, 3]], "canvas_green", 4.6, 0, -.2); k.box((0, -.32, 3.02), (.035, .46, .035), c, 5)
    G = Kit(6); G.box((0, -1.30, 5.142), (.24, .66, .03), "yellow", 6, jitter=0); return k.finish(name), G.finish(name + "_Glow")


def traffic_light(name):
    """Signal pole. The vehicle lamps look to -Y... placed so the lamps meet the game's positions: three lamps at height 4.25,
    3.68 and 3.11 on the -Y side, and the walking signal at 2.6 on the +X side... lenses are separate models."""
    k = Kit(7); c = "iron"; k.tube([(0, 0, 0), (0, 0, .16), (0, 0, .20)], [.20, .20, .10], c, 4, sides=8); k.tube([(0, 0, .18), (0, 0, 4.62)], [.075, .060], c, 4.6, sides=8); [k.tube([(0, 0, z), (0, 0, z + .16)], [.080, .080], "canvas_yellow", 5, sides=8) for z in (.5, .95)]
    k.box((0, -.19, 3.68), (.46, .24, 1.80), "iron", 4, bevel=.06); k.box((0, -.125, 3.68), (.72, .035, 2.05), "iron", 2.8, bevel=.02); [k.box((s * .35, -.146, 3.68), (.03, .01, 2.03), "white", 5.4, jitter=0) for s in (-1, 1)]; [k.box((0, -.146, 3.68 + s * 1.01), (.70, .01, .03), "white", 5.4, jitter=0) for s in (-1, 1)]
    for z in (4.25, 3.68, 3.11):                                            # round hoods
        n = 7
        for i in range(n): a, b = math.pi * i / n, math.pi * (i + 1) / n; two_sided(k, [(math.cos(a) * .20, -.31, z + math.sin(a) * .20), (math.cos(b) * .20, -.31, z + math.sin(b) * .20), (math.cos(b) * .20, -.50, z + math.sin(b) * .19), (math.cos(a) * .20, -.50, z + math.sin(a) * .19)], [[0, 1, 2, 3]], c, 4.4, 0, -1)
    k.tube([(0, 0, 4.60), (0, 0, 4.70)], [.09, .03], c, 5, sides=8)
    k.box((0, -.10, 1.25), (.17, .12, .30), "canvas_yellow", 5, bevel=.02); k.box((0, -.168, 1.30), (.09, .02, .09), "white", 5.6, bevel=.008); return k.finish(name)


def walk_light(name):
    """Pedestrian signal box, facing -Y, hung on the pole. Origin at the pole at the height of the box."""
    k = Kit(8); k.box((0, -.13, 0), (.06, .26, .06), "iron", 4.6); k.box((0, -.40, 0), (.40, .24, .80), "iron", 4, bevel=.04); [k.box((0, -.53, z), (.36, .02, .34), "iron", 2.4, jitter=0) for z in (.19, -.19)]; [k.box((0, -.58, z + .20), (.40, .14, .03), "iron", 5) for z in (.19, -.19)]; return k.finish(name)


def lens(name, r):
    """Round lamp lens facing -Y, origin in its middle. Painted by the signal controller."""
    k = Kit(9); n = 12; k.add([(0, -.035, 0)] + [(math.cos(TAU * i / n) * r * .6, -.028, math.sin(TAU * i / n) * r * .6) for i in range(n)] + [(math.cos(TAU * i / n) * r, 0, math.sin(TAU * i / n) * r) for i in range(n)], [[0, 1 + i, 1 + (i + 1) % n] for i in range(n)] + [[1 + i, 1 + n + i, 1 + n + (i + 1) % n, 1 + (i + 1) % n] for i in range(n)], "white", 5, 0); return k.finish(name)


def figure(name, walking):
    """Standing or walking person of the pedestrian signal, facing -Y, 0.27 high."""
    k = Kit(10); disc = [(math.cos(TAU * i / 8) * .038, 0, .115 + math.sin(TAU * i / 8) * .038) for i in range(8)]; k.add(disc, [list(range(8))], "white", 5, 0)
    def bar(a, b, w): d = Vector((b[0] - a[0], 0, b[1] - a[1])).normalized(); n = Vector((-d.z, 0, d.x)) * w; A, B = Vector((a[0], 0, a[1])), Vector((b[0], 0, b[1])); q = [A - n, B - n, B + n, A + n]; k.add(q if (q[1] - q[0]).cross(q[2] - q[0]).y < 0 else q[::-1], [[0, 1, 2, 3]], "white", 5, 0)
    bar((0, .07), (0, -.03), .032)
    if walking: bar((0, -.02), (-.065, -.13), .018); bar((0, -.02), (.060, -.13), .018); bar((0, .06), (-.075, -.005), .013); bar((0, .06), (.070, .0), .013)
    else: bar((-.018, -.02), (-.018, -.13), .017); bar((.018, -.02), (.018, -.13), .017); bar((-.035, .06), (-.045, -.03), .013); bar((.035, .06), (.045, -.03), .013)
    return k.finish(name)


def bus_shelter(name):
    """Bus stop 4.2 wide and 1.9 deep, open to -Y (the road). Returns the frame and the glass."""
    k, G = Kit(11), Kit(11); c = "canvas_blue"
    for x in (-1.95, 1.95):
        for y in (-.80, .70): k.box((x, y, 1.32), (.10, .10, 2.64), "steel", 4.6, bevel=.015); k.box((x, y, .04), (.20, .20, .08), "iron", 4.4, bevel=.02)
        G.add([(x, -.74, .35), (x, .64, .35), (x, .64, 2.3), (x, -.74, 2.3)], [[0, 1, 2, 3] if x > 0 else [3, 2, 1, 0]], "window", 5) if x < 0 else None
        k.box((x, 0, .32), (.05, 1.5, .06), "steel", 5); k.box((x, 0, 2.33), (.05, 1.5, .06), "steel", 5)
    G.add([(1.9, .68, .35), (-1.9, .68, .35), (-1.9, .68, 2.3), (1.9, .68, 2.3)], [[3, 2, 1, 0]], "window", 5); [k.box((0, .70, z), (3.8, .05, .06), "steel", 5) for z in (.32, 2.33)]
    k.loft([[(-2.18, -1.02, z), (2.18, -1.02, z), (2.18, .98, z + .10), (-2.18, .98, z + .10)] for z in (2.66, 2.80)], c, 4.8, .1, (True, True)); k.box((0, -1.03, 2.73), (4.38, .05, .20), "white", 5.4, bevel=.01, jitter=0); k.text("BUS STOP", (0, -1.06, 2.73), .13, c, 3.6)
    k.box((0, .42, .47), (2.6, .42, .06), "timber_light", 5, bevel=.015); [k.box((x, .42, .22), (.08, .36, .44), "steel", 4.6) for x in (-1.0, 1.0)]; k.box((0, .62, .82), (2.6, .05, .20), "timber_light", 5, rot=(-8, 0, 0), bevel=.012)
    k.box((1.93, 0, 1.32), (.07, 1.20, 1.76), "iron", 3.4, bevel=.02)                                   # poster box
    for s in (-1, 1): M = k.M; k.M = M @ Matrix.Translation((1.93 + s * .037, 0, 1.32)) @ Matrix.Rotation(s * math.pi / 2, 4, "Z"); k.box((0, 0, 0), (1.06, .006, 1.60), "mint", 5.2, jitter=0); k.text("KEEP", (0, -.006, .52), .20, "leaf_deep", 3.6); k.text("OUR CITY", (0, -.006, .26), .16, "leaf_deep", 3.6, width=.92); k.text("CLEAN", (0, -.006, .0), .20, "leaf_deep", 3.6); lathe_flat(k, 0, -.42, .22, "leaf_oak"); k.M = M
    k.box((-1.30, .64, 1.55), (.62, .03, .82), "white", 5, jitter=0); [k.box((-1.30, .618, 1.80 - .11 * i), (.46, .006, .045), "navy" if i else "canvas_red", 4.4, jitter=0) for i in range(6)]
    x = -2.55; k.tube([(x, -.72, 0), (x, -.72, 3.2)], [.045, .040], "steel", 4.8, sides=7); k.box((x, -.72, 3.0), (.62, .11, .62), c, 4.6, bevel=.03); [k.text("BUS", (x, -.72 - .060, 3.06), .20, "white", 5.6), k.text("42 - 7", (x, -.72 - .060, 2.82), .11, "canvas_yellow", 5)]; M = k.M; k.M = M @ Matrix.Translation((x, -.72, 0)) @ Matrix.Rotation(math.pi, 4, "Z"); k.text("BUS", (0, -.060, 3.06), .20, "white", 5.6); k.text("42 - 7", (0, -.060, 2.82), .11, "canvas_yellow", 5); k.M = M
    return k.finish(name), as_glass(G.finish(name + "_Glass"))


def lathe_flat(k, x, z, r, col, y=-.006): k.add([(x, y, z)] + [(x + math.cos(TAU * i / 12) * r, y, z + math.sin(TAU * i / 12) * r) for i in range(12)], [[0, 1 + i, 1 + (i + 1) % 12] for i in range(12)], col, 4.6, 0)


def city_bench(name):
    """Bench 2 m wide: iron ends, warm slats, seat at 0.46."""
    k = Kit(12)
    for s in (-1, 1): x = s * .86; k.tube([(x, -.26, .02), (x, -.22, .44), (x, .10, .42), (x, .20, .02)], [.034, .032, .032, .034], "iron", 4.4, sides=6); k.tube([(x, .08, .42), (x, .22, .96)], [.032, .024], "iron", 4.4, sides=6); k.tube([(x, -.22, .44), (x, -.24, .64), (x, .13, .66)], [.026, .026, .024], "iron", 4.6, sides=6)
    for i in range(4): k.box((0, -.20 + .105 * i, .455), (1.98, .092, .042), "timber", 5 + .3 * (i % 2), bevel=.010)
    for i in range(3): k.box((0, .115 + .036 * i, .60 + .135 * i), (1.98, .036, .105), "timber", 5 + .3 * (i % 2), rot=(-14, 0, 0), bevel=.010)
    return k.finish(name)


def street_bin(name, col, word, icon):
    """Pavement recycling bin, 0.9 wide and 1.36 high, picture and word on the front."""
    from furniture2 import recycle_bin
    ob = recycle_bin(name + "_t", col, icon); k = Kit(13); me = ob.data; uv = me.uv_layers.active.data; s = .90
    pts = [v.co * s for v in me.vertices]; k.bm.verts.ensure_lookup_table(); f = [list(p.vertices) for p in me.polygons]; out = k.add([tuple(p) for p in pts], f, "white", 4, 0)
    lay = k.uv
    for face, p in zip(out, me.polygons):
        for l, li in zip(face.loops, p.loop_indices): l[lay].uv = uv[li].uv
    bpy.data.objects.remove(ob, do_unlink=True); k.text(word, (0, -.402 * s - .020 * s, .84 * s), .13 * s, "iron", 3, width=.70 * s); return k.finish(name)


def sorting_bin(name, col, label, icon):
    """City sorting bin with the footprint of the game's cylinder, 1.05 across and 1.3 high, origin in the middle.
    Brushed steel body with a coloured hood; word and picture on front and back."""
    k = Kit(14); R, n = .50, 16
    lathe(k, [(R * .90, -.65), (R * .92, -.60), (R * .96, -.56), (R * .96, .20)], "steel", 4.8, n, .12); lathe(k, [(R * .90, -.65), (R * .93, -.58)], "iron", 3.4, n, 0)
    lathe(k, [(R * .98, .16), (R * 1.03, .19), (R * 1.03, .46), (R * .94, .56), (R * .60, .635), (R * .2, .65)], col, 4.8, n, .1, (False, True)); lathe(k, [(R * .985, -.42), (R * .985, -.36)], col, 4.8, n, 0)
    for i in range(n): a = TAU * (i + .5) / n; k.box((math.cos(a) * R * .955, math.sin(a) * R * .955, -.17), (.018, .03, .62), "steel", 3.6, rot=(0, 0, math.degrees(a)), jitter=0)
    for yaw in (0, 180):
        M = k.M; k.M = M @ Matrix.Rotation(math.radians(yaw), 4, "Z")
        k.box((0, -R * 1.01, .395), (.42, .08, .11), "black", 3, bevel=.012); k.box((0, -R * 1.05, .47), (.50, .12, .03), col, 5.2, rot=(14, 0, 0))
        k.box((0, -R * 1.005, .035), (.70, .055, .20), "cream", 5.4, bevel=.012, jitter=0); k.text(label, (0, -R * 1.005 - .031, .035), .11, col if col != "bin_yellow" else "timber_dark", 2.6, width=.62)
        y = -R * 1.0; k.add([(0, y - .015, -.235)] + [(math.cos(TAU * i / 14) * .145, y - .008, -.235 + math.sin(TAU * i / 14) * .145) for i in range(14)], [[0, 1 + i, 1 + (i + 1) % 14] for i in range(14)], "white", 5.4, 0)
        def shape(P, c, s, dy=.022): k.add([(x * .58, y - dy, -.235 + (z - .455) * .58) for x, z in P], [list(range(len(P)))], c, s, 0)
        if icon == "bottle": shape([(-.062, .29), (.062, .29), (.072, .34), (.072, .47), (.035, .545), (.035, .60), (-.035, .60), (-.035, .545), (-.072, .47), (-.072, .34)], "bin_blue", 3.6)
        elif icon == "paper": shape([(-.10, .31), (.10, .31), (.10, .54), (.04, .60), (-.10, .60)], "bin_yellow", 4); [shape([(-.07, .37 + .06 * i), (.07, .37 + .06 * i), (.07, .39 + .06 * i), (-.07, .39 + .06 * i)], "white", 5, .026) for i in range(3)]
        else: shape([(0, .305), (.085, .345), (.118, .43), (.10, .515), (.035, .545), (0, .525), (-.035, .545), (-.10, .515), (-.118, .43), (-.085, .345)], "red", 4.4); shape([(0, .535), (.055, .585), (.10, .60), (.06, .545)], "leaf_oak", 4.6, .026)
        k.M = M
    return k.finish(name)


def hydrant(name):
    k = Kit(15); lathe(k, [(.17, 0), (.17, .05), (.11, .08), (.10, .46), (.14, .48), (.14, .53), (.11, .58), (.05, .66), (.03, .70)], "signal_red", 4.8, 9, .1, (False, True)); [k.tube([(s * .08, 0, .36), (s * .19, 0, .36)], [.055, .055], "signal_red", 5, sides=7) for s in (-1, 1)]; k.tube([(0, -.08, .34), (0, -.18, .34)], [.07, .07], "canvas_yellow", 5, sides=7); return k.finish(name)


def post_box(name):
    k = Kit(16); lathe(k, [(.27, 0), (.27, .10), (.23, .13), (.23, 1.18), (.29, 1.22), (.29, 1.30), (.20, 1.40), (.02, 1.45)], "canvas_red", 4.4, 12, .1, (False, True)); k.box((0, -.225, 1.04), (.28, .05, .05), "black", 3); k.box((0, -.235, .72), (.24, .02, .30), "white", 5.2, jitter=0); k.text("POST", (0, -.247, .78), .075, "navy", 4); return k.finish(name)


def planter(name, seed=1, flowers=("pink", "yellow")):
    """Round concrete planter with a clipped shrub and flowers."""
    k = Kit(seed); rng = random.Random(seed); lathe(k, [(.42, 0), (.55, .08), (.62, .46), (.66, .48), (.66, .56), (.56, .56), (.55, .48)], "wall_stone", 4.6, 12, .15); k.add([(math.cos(TAU * i / 12) * .56, math.sin(TAU * i / 12) * .56, .50) for i in range(12)], [list(range(12))], "soil", 4)
    crown(k, [((0, 0, .86), (.36, .36, .34), 0), ((.16, .10, .74), (.26, .26, .22), 1), ((-.18, -.06, .74), (.26, .26, .22), 0)], [], ("leaf_deep", "leaf_oak"), seed + 60, .5, 1.2, subdiv=1)
    for i in range(12): a = TAU * i / 12; k.blob((math.cos(a) * .47, math.sin(a) * .47, .60), (.075, .075, .07), flowers[i % 2] if i % 3 else "white", 5, subdiv=1, amp=.1, seed=i)
    return k.finish(name)


def newsstand(name):
    """Small kiosk with papers and drinks, 2.4 wide, open to -Y."""
    k = Kit(17); c = "canvas_green"
    k.box((0, .55, 1.2), (2.4, .10, 2.4), c, 4.2, bevel=.02); [k.box((s * 1.18, .05, 1.2), (.08, 1.1, 2.4), c, 4.4, bevel=.02) for s in (-1, 1)]; k.box((0, -.38, .48), (2.4, .28, .96), c, 4.6, bevel=.02); k.box((0, -.42, .98), (2.56, .50, .06), "timber_light", 5.2, bevel=.015); k.box((0, .0, 2.46), (2.8, 1.7, .14), "white", 5, bevel=.03); k.box((0, -.80, 2.62), (2.3, .10, .40), c, 4.2, bevel=.02); k.text("DAILY NEWS", (0, -.855, 2.62), .20, "white", 5.6)
    C = ["white", "canvas_yellow", "sky", "coral_pink", "mint"]
    for i in range(6): k.box((-1.0 + .34 * i, -.48, 1.02 + .02 * (i % 2)), (.28, .22, .05), C[i % 5], 5); k.box((-1.0 + .34 * i, -.532, .62), (.27, .02, .36), C[(i + 2) % 5], 5); k.box((-1.0 + .34 * i, -.545, .72), (.18, .006, .06), "navy", 4)
    for z in (1.45, 1.85): k.box((0, .40, z), (2.2, .22, .03), "timber_light", 5); [k.box((-.95 + .19 * i, .40, z + .11), (.11, .11, .19), ["canvas_red", "canvas_blue", "canvas_orange", "canvas_teal"][i % 4], 5) for i in range(11)]
    return k.finish(name)


def shopping_bag(name, col):
    """Paper bag, origin at the handles, hanging down."""
    k = Kit(18); k.box((0, 0, -.32), (.24, .12, .30), col, 5, bevel=.008, taper=(1.05, 1.1)); [k.tube([(-.06, s * .055, -.17), (-.05, s * .05, -.02), (.05, s * .05, -.02), (.06, s * .055, -.17)], [.007] * 4, "white", 5, sides=4) for s in (-1, 1)]; k.box((0, -.063, -.32), (.10, .004, .10), "white", 5.4, jitter=0); return k.finish(name)


def briefcase(name):
    k = Kit(19); k.box((0, 0, -.20), (.36, .10, .26), "leather", 4.2, bevel=.02); k.box((0, 0, -.17), (.37, .105, .02), "timber_dark", 4); k.tube([(-.07, 0, -.07), (-.06, 0, -.01), (.06, 0, -.01), (.07, 0, -.07)], [.012] * 4, "timber_dark", 5, sides=5); [k.box((x, -.054, -.13), (.035, .012, .03), "brass", 5) for x in (-.10, .10)]; return k.finish(name)


def phone(name): k = Kit(20); k.box((0, 0, 0), (.072, .012, .145), "iron", 3, bevel=.005); k.box((0, -.0068, 0), (.062, .001, .128), "sky", 6, jitter=0); return k.finish(name)


# ------------------------------------------------------------------ trees of the city

def pine(name, seed=1):
    """Layered pine, 1 unit = 1 m: 6.4 high, 4.8 wide."""
    k = Kit(seed); rng = random.Random(seed); k.tube([(0, 0, -.1), (0, 0, .25), (0, 0, 2.2)], [.30, .20, .14], "bark", 3.8, sides=7, jitter=.5, caps=(False, False)); z = 1.05; r = 2.35
    for t in range(6):
        n = 11; a0 = rng.uniform(0, 1); h = 1.45 - .10 * t; lo = [(math.cos(a0 + TAU * i / n) * r * (1.0 if i % 2 else .80), math.sin(a0 + TAU * i / n) * r * (1.0 if i % 2 else .80), z - (.22 if i % 2 else .02) + rng.uniform(-.05, .05)) for i in range(n)]; hi = [(math.cos(a0 + TAU * i / n) * r * .30, math.sin(a0 + TAU * i / n) * r * .30, z + h * .72) for i in range(n)]
        k.loft([lo, hi], "leaf_blue" if t % 2 else "leaf_deep", 3.4 + .28 * t, .45, (False, False)); k.add(lo + [(0, 0, z + .28)], [[(i + 1) % n, i, n] for i in range(n)], "leaf_deep", 2.2, .3); z += .84; r *= .80
    k.loft([ring(r * 1.25, z - .42, 7), ring(.03, z + .85, 7)], "leaf_blue", 5, .4, (True, True)); return k.finish(name)


def birch(name, seed=1):
    """Birch with a white marked trunk and light drooping crown: 8.2 high, 3.9 wide."""
    k = Kit(seed); rng = random.Random(seed); lean = rng.uniform(-.2, .2); path = [(0, 0, -.1), (0, 0, .15), (lean * .3, 0, 2.2), (lean, 0, 4.6), (lean * 1.2, 0, 6.8)]
    k.tube(path, [.24, .17, .14, .11, .05], "bark_pale", 5.2, sides=7, jitter=.3, caps=(False, False))
    for i in range(12): z = .5 + .36 * i; a = i * 2.2; t = z / 6.8; x = lean * t * t; r = .165 - .012 * i; k.box((x + math.cos(a) * r, math.sin(a) * r, z), (.03, .13, .05), "iron", 3.4, rot=(0, 0, math.degrees(a)), jitter=0)
    clumps = [((lean + math.cos(2.1 * i) * (.75 - .06 * i), math.sin(2.1 * i) * (.75 - .06 * i), 3.6 + .62 * i), (1.05 - .09 * i, 1.05 - .09 * i, .92 - .05 * i), i % 3 == 1) for i in range(7)]; clumps = [(c, r, int(f)) for c, r, f in clumps]
    tufts = [((lean + math.cos(2.4 * i) * 1.35, math.sin(2.4 * i) * 1.35, 3.1 + .40 * i), (.36, .36, .46), i % 2) for i in range(8)]; crown(k, clumps, tufts, ("leaf_lime", "leaf_oak"), seed + 80, 3, 8, subdiv=2); [limb(k, 1.1 + i * 2.1, 2.7 + .5 * i, .7, 1.0, .06, "bark_pale", .06) for i in range(4)]; return k.finish(name)


def street_tree(name, seed=1, leaf=("leaf_oak", "leaf_lime")):
    """Clipped street tree in an iron grate, 3.6 high, 2.5 wide."""
    k = Kit(seed); rng = random.Random(seed); k.box((0, 0, .015), (1.15, 1.15, .03), "iron", 4, bevel=.0); [k.box((-.44 + .22 * i, 0, .034), (.10, .95, .012), "iron", 5.4, jitter=0) for i in range(5)]
    k.tube([(0, 0, 0), (0, 0, .2), (.02, 0, 1.4), (0, 0, 2.2)], [.13, .095, .085, .07], "bark_red", 4, sides=7, jitter=.4, caps=(False, False)); k.tube([(.22, .10, 0), (.22, .10, 1.35)], [.022, .022], "timber_light", 5, sides=5); k.box((.11, .05, 1.2), (.26, .03, .05), "rubber", 4, rot=(0, 0, 24))
    clumps = [((0, 0, 2.55), (1.0, 1.0, .86), 0)] + [((math.cos(TAU * i / 5 + .3) * .62, math.sin(TAU * i / 5 + .3) * .62, 2.35 + .16 * (i % 2)), (.60, .60, .56), 1 if i % 3 == 1 else 0) for i in range(5)] + [((.05, .02, 3.12), (.70, .70, .50), 0)]
    tufts = [((math.cos(2.4 * i) * (1.05 - .5 * (i / 7)), math.sin(2.4 * i) * (1.05 - .5 * (i / 7)), 2.2 + 1.1 * i / 7), (.24, .24, .21), i % 2) for i in range(7)]; crown(k, clumps, tufts, leaf, seed + 40, 1.8, 3.6, subdiv=1); [limb(k, 1 + TAU * i / 3, 1.35, .42, .62, .055, "bark_red", .05) for i in range(3)]; return k.finish(name)


# ------------------------------------------------------------------ city park

FOUNT = (-26, -26)
def park_ground(name):
    """Lawn of the park block with paved paths around the fountain, a pond bay and flower edges. Unity coordinates."""
    k = Kit(21); rng = random.Random(21); n = 42; h = WALK
    def on_path(x, z): return abs(x - FOUNT[0]) < 1.3 or abs(z - FOUNT[1]) < 1.3 or math.hypot(x - FOUNT[0], z - FOUNT[1]) < 9.4
    for i in range(21):
        for j in range(21): x0, z0 = -46 + 2 * i, -46 + 2 * j; slab(k, x0, x0 + 2, z0, z0 + 2, h, "leaf_oak", (4.35 if (i // 2 + j // 2) % 2 else 3.9) + rng.uniform(-.15, .15))
    def paved(pts, s): q = [U(x, z, h + .014) for x, z in pts]; k.add(q if (q[1] - q[0]).cross(q[2] - q[0]).z > 0 else q[::-1], [list(range(len(q)))], "path" if rng.random() < .75 else "tile_warm", s, .3)
    for a in range(-46, -4, 1):
        if math.hypot(a + .5 - FOUNT[0], 0) > 8.9:
            for q in (-.6, .6): paved([(a + .03, FOUNT[1] + q - .57), (a + .97, FOUNT[1] + q - .57), (a + .97, FOUNT[1] + q + .57), (a + .03, FOUNT[1] + q + .57)], 4.8 + rng.uniform(-.4, .4)); paved([(FOUNT[0] + q - .57, a + .03), (FOUNT[0] + q + .57, a + .03), (FOUNT[0] + q + .57, a + .97), (FOUNT[0] + q - .57, a + .97)], 4.8 + rng.uniform(-.4, .4))
    for r0, r1, m in ((5.4, 7.2, 40), (7.2, 9.0, 52)):
        for i in range(m): a, b = TAU * (i + .04) / m, TAU * (i + .96) / m; paved([(FOUNT[0] + math.cos(t) * r, FOUNT[1] + math.sin(t) * r) for t, r in ((a, r0 + .03), (b, r0 + .03), (b, r1 - .03), (a, r1 - .03))], 4.8 + rng.uniform(-.4, .4))
    x0, x1, z0, z1 = -46, -4, -46, -4
    for a, b, c, d in ((-46, -4, -46, -45.8), (-46, -45.8, -46, -4)): block(k, a, b, c, d, -.2, h, "kerb", 4.6)
    # pavement along the two roads
    for i in range(28):
        for j in range(2):
            t = -46 + 1.5 * i; e = -4 - 1.0 * j
            for q in ([(t, e - 1), (t + 1.5, e - 1), (t + 1.5, e), (t, e)], [(e - 1, t), (e, t), (e, t + 1.5), (e - 1, t + 1.5)]): v = [U(x, z, h + .010) for x, z in q]; k.add(v if (v[1] - v[0]).cross(v[2] - v[0]).z > 0 else v[::-1], [[0, 1, 2, 3]], "tile_warm" if j else "tile_grey", 4.6 + rng.uniform(-.4, .4))
    return k.finish(name)


def pond_shape(n=26): return [(-38.6 + math.cos(TAU * i / n) * (6.0 + .8 * math.sin(3 * TAU * i / n + .5)), -36.6 + math.sin(TAU * i / n) * (7.4 + .7 * math.cos(2 * TAU * i / n))) for i in range(n)]


def park_pond(name):
    """Stone rim, planting and lilies of the pond bay."""
    k = Kit(22); rng = random.Random(22); P = pond_shape(); c = Vector((-38.6, -36.6)); n = len(P)
    for i in range(n):
        a, b = Vector(P[i]), Vector(P[(i + 1) % n]); m = (a + b) / 2; d = (m - c).normalized(); L = (b - a).length; ang = math.degrees(math.atan2((b - a).y, (b - a).x)); p = U(m.x + d.x * .12, m.y + d.y * .12, WALK + .06); k.box(p, (L * 1.04, .52, .26 + .05 * (i % 2)), "stone_warm" if i % 3 else "stone", 4.4 + rng.uniform(-.5, .5), rot=(0, 0, ang), bevel=.05)
    for i in range(6): a = rng.uniform(0, TAU); q = c + Vector((math.cos(a) * 6.9, math.sin(a) * 8.2)); k.blob(U(q.x, q.y, WALK + .12), (.42, .36, .30), "stone", 4, subdiv=1, amp=.2, seed=i)
    return k.finish(name)


def pond_water(name):
    import ground; P = pond_shape(); c = (-38.6, -36.6); n = len(P); pts = [U(c[0], c[1], WALK + .075)]; cols = [(0, 1, 0)]; f = []
    for r, g, fo in ((.55, .8, 0), (.88, .35, 0), (1.0, .05, .55)):
        for x, z in P: pts.append(U(c[0] + (x - c[0]) * r, c[1] + (z - c[1]) * r, WALK + .075)); cols.append((fo, g, 0))
    f += [[0, 1 + (i + 1) % n, 1 + i][::-1] for i in range(n)]; f += [[1 + a * n + i, 1 + a * n + (i + 1) % n, 1 + (a + 1) * n + (i + 1) % n, 1 + (a + 1) * n + i][::-1] for a in range(2) for i in range(n)]
    q = [pts[j] for j in f[0]]; flip = (q[1] - q[0]).cross(q[2] - q[0]).z < 0; f = [g[::-1] for g in f] if flip else f
    return ground.raw(name, pts, f, ground.material("M_Env_Water", (.2, .6, .8)), cols=cols, smooth=True)


def park_fence(name, L=6.0):
    k = Kit(23); n = 4
    for i in range(n + 1): x = -L / 2 + L * i / n; k.tube([(x, 0, 0), (x, 0, 1.02), (x, 0, 1.12)], [.045, .042, .012], "iron_green", 4.6, sides=6)
    for z in (.22, .90): k.box((0, 0, z), (L, .03, .05), "iron_green", 5)
    for i in range(int(L / .22)): x = -L / 2 + .11 + .22 * i; k.box((x, 0, .56), (.022, .022, .78), "iron_green", 4.4, jitter=0)
    return k.finish(name)


# ------------------------------------------------------------------ metro

def metro_entrance(name):
    """Station entrance over the stairs (x 9..13, z 9..19.4): parapets, handrails, steps, sign arch and a glass roof at the
    back. Unity coordinates."""
    k, G = Kit(24), Kit(24)
    for x0, x1 in ((8.70, 9.0), (13.0, 13.30)): block(k, x0, x1, 9.0, 19.4, -6.3, WALK + .92, "tile_grey", 4.6); block(k, x0 - .05, x1 + .05, 8.95, 19.45, WALK + .92, WALK + 1.02, "canvas_blue", 4.6)
    block(k, 8.7, 13.3, 19.1, 19.4, -1.0, WALK + .92, "tile_grey", 4.4); block(k, 8.65, 13.35, 19.05, 19.45, WALK + .92, WALK + 1.02, "canvas_blue", 4.6)
    for i in range(30):                                                    # steps match the walking surface of the old ones
        z = 9.17 + (18.83 - 9.17) * i / 29; top = -3.19 + 3.11 - .20 * i; block(k, 9, 13, z - .165, z + .165, top - .22, top, "tile_grey", 4.2 + .3 * (i % 2)); q = [U(9.05, z - .165, top + .004), U(12.95, z - .165, top + .004), U(12.95, z - .105, top + .004), U(9.05, z - .105, top + .004)]; k.add(q if (q[1] - q[0]).cross(q[2] - q[0]).z > 0 else q[::-1], [[0, 1, 2, 3]], "canvas_yellow", 5)
    for x in (9.10, 11.0, 12.90): k.tube([U(x, 9.0, 1.0), U(x, 18.9, -5.05)], [.030, .030], "steel", 5.2, sides=6); [k.tube([U(x, 9.2 + 1.9 * i, .85 - 1.165 * i), U(x, 9.2 + 1.9 * i, -.02 - 1.165 * i)], [.022, .022], "steel", 4.8, sides=5) for i in range(6)]
    for x in (8.55, 13.45): k.tube([U(x, 8.6, 0), U(x, 8.6, 4.05)], [.085, .075], "iron", 4.4, sides=8); k.tube([U(x, 8.6, 4.05), U(x, 8.6, 4.18)], [.11, .05], "brass", 4.8, sides=8)
    k.box(U(11, 8.6, 3.42), (5.0, .20, .96), "canvas_blue", 4.2, bevel=.04); [k.box(U(11, 8.6 + s * .0, 3.42 + s * .50), (5.06, .26, .06), "white", 5.4) for s in (-1, 1)]
    for yaw, z in ((0, 8.6 + .105), (180, 8.6 - .105)): M = k.M; k.M = M @ Matrix.Translation(U(11, z, 3.42)) @ Matrix.Rotation(math.radians(yaw), 4, "Z"); k.text("METRO", (.45, -.004, .02), .50, "white", 5.6); lathe_flat(k, -1.55, 0, .33, "white", -.004); k.text("M", (-1.55, -.010, .0), .36, "canvas_blue", 3.6); k.M = M
    for x in (8.85, 13.15):                                                # glass roof on slim posts over the deep end
        for z in (13.2, 19.25): k.tube([U(x, z, 1.0), U(x, z, 3.05)], [.05, .05], "steel", 5, sides=6)
    k.box(U(11, 16.2, 3.10), (4.7, 6.5, .08), "steel", 5) if False else None
    for z in (13.1, 16.2, 19.3): k.box(U(11, z, 3.10), (4.7, .10, .12), "steel", 5)
    for x in (8.75, 13.25): k.box(U(x, 16.2, 3.10), (.10, 6.4, .12), "steel", 5)
    G.add([U(8.75, 13.1, 3.17), U(13.25, 13.1, 3.17), U(13.25, 19.3, 3.17), U(8.75, 19.3, 3.17)], [[0, 1, 2, 3]], "window", 5)
    return k.finish(name), as_glass(G.finish(name + "_Glass"))


def tiles(k, P0, ax, up, L, H, tw, th, cols, rng, band=None):
    """Wall of large tiles. P0 lower corner (Unity), ax direction along the wall, normal chosen by winding."""
    nx, nz = max(1, round(L / tw)), max(1, round(H / th)); w, h = L / nx, H / nz
    for i in range(nx):
        for j in range(nz):
            c = cols[0]
            if band and band[0] <= j < band[1]: c = cols[1]
            a = [(i * w + .012, j * h + .012), ((i + 1) * w - .012, j * h + .012), ((i + 1) * w - .012, (j + 1) * h - .012), (i * w + .012, (j + 1) * h - .012)]; k.add([U(P0[0] + ax[0] * u, P0[1] + ax[1] * u, P0[2] + v) for u, v in a], [[0, 1, 2, 3]] if up else [[3, 2, 1, 0]], c, 4.7 + rng.uniform(-.25, .25), 0)


def station(name):
    """Platform hall: x 8..26, z 8..23, floor at -6, ceiling at -0.45. Tiled walls, benches, maps, posters, machines, columns, lights."""
    k = Kit(25); rng = random.Random(25); fl = -6.0
    for i in range(18):                                                    # floor
        for j in range(14): x, z = 8 + i, 8 + j; slab(k, x, x + 1, z, z + 1, fl + .004, "tile_warm" if (i + j) % 2 else "wall_stone", 4.4 + rng.uniform(-.2, .2))
    slab(k, 8, 26, 22.0, 22.42, fl + .010, "canvas_yellow", 4.6); slab(k, 8, 26, 22.42, 23.0, fl + .006, "wall_stone", 5); block(k, 8, 26, 22.95, 23.0, fl - 1, fl + .006, "white", 4.6)
    for i in range(45): x = 8.2 + .4 * i; [k.box(U(x + d, 22.13 + .16 * e, fl + .016), (.05, .05, .012), "canvas_yellow", 5.4, jitter=0) for d in (0,) for e in (0, 1)]
    cw, cb = "white", "canvas_teal"
    # west wall leaves the foot of the stairs open is not needed: the stairs come down inside the hall
    tiles(k, (8.02, 8, fl), (0, 1), True, 15, 5.5, 1.0, .5, (cw, cb), rng, (2, 4)); tiles(k, (25.98, 8, fl), (0, 1), False, 15, 5.5, 1.0, .5, (cw, cb), rng, (2, 4)); tiles(k, (8, 8.02, fl), (1, 0), False, 18, 5.5, 1.0, .5, (cw, cb), rng, (2, 4))
    for P, f in (([U(8.0, 8, fl), U(8.0, 23, fl), U(8.0, 23, -.48), U(8.0, 8, -.48)], 1), ([U(26, 8, fl), U(26, 23, fl), U(26, 23, -.48), U(26, 8, -.48)], 0), ([U(8, 8.0, fl), U(26, 8.0, fl), U(26, 8.0, -.48), U(8, 8.0, -.48)], 0)): k.add(P, [[0, 1, 2, 3]] if f else [[3, 2, 1, 0]], "tile_grey", 3.6)      # grout behind the tiles
    for x0, x1, z0, z1 in ((8, 8.7, 8, 23), (13.3, 26, 8, 23), (8.7, 13.3, 8, 8.95), (8.7, 13.3, 19.1, 23)): k.add([U(x0, z0, -.48), U(x1, z0, -.48), U(x1, z1, -.48), U(x0, z1, -.48)], [[3, 2, 1, 0]], "wall_stone", 4.8, 0)      # ceiling, open over the stairs
    for x in (14, 20): k.box(U(x, 15.5, -.60), (.40, 15, .24), "canvas_teal", 4.4, bevel=.03)
    for x0, x1, z in ((13.3, 26, 11.5), (8, 26, 19)): k.box(U((x0 + x1) / 2, z, -.58), (x1 - x0, .30, .20), "wall_stone", 4.2)      # beams, none across the stairs
    for x, z in ((15.2, 19.6), (20.0, 19.6), (24.6, 19.6)):                                                                                             # columns
        lathe_at(k, U(x, z, 0), [(.36, fl), (.36, fl + .25), (.27, fl + .32), (.27, -1.0), (.40, -.62), (.40, -.48)], "white", 4.8, 10); lathe_at(k, U(x, z, 0), [(.278, fl + 1.0), (.278, fl + 1.9)], "canvas_teal", 4.8, 10)
    def bench(x, z, yaw): M = k.M; k.M = M @ Matrix.Translation(U(x, z, fl)) @ Matrix.Rotation(-math.radians(yaw), 4, "Z"); [k.box((s * .75, 0, .21), (.08, .36, .42), "steel", 4.4) for s in (-1, 1)]; [k.box((-.80 + .54 * i + .0, 0, .45), (.50, .42, .07), "canvas_yellow" if i % 2 else "canvas_orange", 5, bevel=.02) for i in range(4)]; [k.box((-.80 + .54 * i, .20, .74), (.50, .05, .44), "canvas_yellow" if i % 2 else "canvas_orange", 5, rot=(-9, 0, 0), bevel=.02) for i in range(4)]; k.M = M
    bench(17.6, 8.75, 0); bench(20.4, 8.75, 0); bench(25.35, 13.2, 270)
    def poster(x, z, yaw, col, l1, l2, art): M = k.M; k.M = M @ Matrix.Translation(U(x, z, fl + 1.95)) @ Matrix.Rotation(-math.radians(yaw), 4, "Z"); k.box((0, 0, 0), (1.5, .06, 2.0), "iron", 4, bevel=.02); k.box((0, -.034, 0), (1.38, .01, 1.88), col, 5, jitter=0); k.text(l1, (0, -.042, .66), .20, "white", 5.6, width=1.2); k.text(l2, (0, -.042, .38), .13, "white", 5.6, width=1.2); art(k); k.M = M
    def leaf(k): lathe_flat(k, 0, -.34, .42, "white", -.042); lathe_flat(k, 0, -.34, .30, "leaf_oak", -.046)
    def wave(k): [k.box((0, -.044, -.30 - .20 * i), (1.1 - .15 * i, .006, .10), "white" if i % 2 else "sky", 5, jitter=0) for i in range(3)]
    poster(12.6 + 2.4, 8.10, 0, "canvas_green", "ECO WEEK", "PLANT A TREE", leaf); poster(23.2, 8.10, 0, "canvas_blue", "VISIT THE BEACH", "LINE 7", wave); poster(25.90, 17.4, 270, "purple", "REDUCE", "REUSE  RECYCLE", leaf)
    M = k.M; k.M = M @ Matrix.Translation(U(25.88, 10.6, fl + 1.9)) @ Matrix.Rotation(-math.radians(270), 4, "Z"); k.box((0, 0, 0), (2.2, .06, 1.5), "iron", 4, bevel=.02); k.box((0, -.034, 0), (2.08, .01, 1.38), "white", 5.4, jitter=0); k.text("CITY METRO", (0, -.042, .55), .13, "navy", 4)       # map
    for z, c in ((.24, "canvas_red"), (-.05, "canvas_blue"), (-.34, "canvas_green")): k.box((0, -.044, z), (1.8, .006, .05), c, 5, jitter=0); [lathe_flat(k, -.8 + .4 * i, z, .055, "iron", -.050) for i in range(5)]
    k.M = M
    for i, c in enumerate(("canvas_blue", "canvas_red")): x = 8.55; z = 21.0 - .0 - 1.1 * i; k.box(U(x, z, fl + .95), (.80, .95, 1.90), c, 4.4, bevel=.04); k.box(U(x + .41, z, fl + 1.35), (.02, .60, .70), "window_lit" if i else "sky", 5, jitter=0); k.box(U(x + .41, z, fl + .55), (.02, .60, .18), "black", 3)     # ticket and drinks machines
    k.box(U(17, 22.70, -2.60), (6.0, .16, 1.05), "canvas_blue", 4.2, bevel=.03); [k.box(U(x, 22.70, -1.35), (.06, .06, 1.6), "steel", 5) for x in (14.4, 19.6)]
    M = k.M; k.M = M @ Matrix.Translation(U(17, 22.70, -2.60)) @ Matrix.Rotation(math.pi, 4, "Z") if False else M @ Matrix.Translation(U(17, 22.61, -2.60)) @ Matrix.Rotation(math.pi, 4, "Z"); k.text("PLATFORM 1", (0, -.006, .14), .36, "white", 5.6); k.text("ECO CENTRE  -  CITY PARK  -  BEACH", (0, -.006, -.28), .16, "canvas_yellow", 5.4, width=5.2); k.M = M
    for yaw, x in ((90, 8.10),): M = k.M; k.M = M @ Matrix.Translation(U(x, 15.0, -2.6)) @ Matrix.Rotation(-math.radians(yaw), 4, "Z"); k.box((0, 0, 0), (1.9, .06, .62), "canvas_green", 4, bevel=.02); k.text("EXIT", (-.18, -.036, 0), .32, "white", 5.6); k.add([(.50, -.036, -.14), (.78, -.036, 0), (.50, -.036, .14)], [[0, 1, 2]], "white", 5.6); k.M = M
    for x in (17, 23): k.box(U(x, 15, -.72), (3.2, .60, .12), "steel", 5, bevel=.02)
    return k.finish(name)


def lathe_at(k, p, prof, col, s, n): M = k.M; k.M = M @ Matrix.Translation((p.x, p.y, 0)); lathe(k, prof, col, s, n, .1); k.M = M


def station_lights(name):
    k = Kit(26); [k.box(U(x, 15, -.785), (3.0, .44, .02), "yellow", 6, jitter=0) for x in (17, 23)]; return k.finish(name)


def rail_tunnel(name):
    """Track bed, sleepers, rails and tunnel walls, x -62..94, z 23..26.1."""
    k = Kit(27); rng = random.Random(27); slab(k, -62, 94, 23.0, 26.1, -6.895, "stone_dark", 3)
    for i in range(130): k.box(U(-61.4 + 1.2 * i, 24.5, -6.84), (.26, 2.1, .12), "timber_dark" if i % 3 else "timber", 3.6, jitter=.3)
    for z in (23.9, 25.1): k.box(U(16, z, -6.65), (156, .07, .12), "steel", 5); k.box(U(16, z, -6.755), (156, .16, .05), "iron", 4)
    k.add([U(-62, 26.0, -6.9), U(94, 26.0, -6.9), U(94, 26.0, -.5), U(-62, 26.0, -.5)], [[0, 1, 2, 3]], "stone_dark", 2.6)
    for i in range(39): x = -60 + 4 * i; k.box(U(x, 25.92, -4.9), (.36, .20, 3.9), "stone_dark", 3.8, bevel=.0); (k.box(U(x + 2, 25.90, -3.7), (.9, .08, .10), "window_lit", 5.4, jitter=0) if i % 2 else None)
    for z, h, r in ((25.86, -5.2, .05), (25.86, -5.38, .035)): k.tube([U(-62, z, h), U(94, z, h)], [r, r], "iron", 4.4, sides=5)
    for a, b in ((-62, 8), (26, 94)): k.add([U(a, 23.06, -6.9), U(b, 23.06, -6.9), U(b, 23.06, -3.2), U(a, 23.06, -3.2)], [[3, 2, 1, 0]], "stone_dark", 2.8); k.add([U(a, 23.0, -3.2), U(b, 23.0, -3.2), U(b, 26.1, -3.2), U(a, 26.1, -3.2)], [[3, 2, 1, 0]], "stone_dark", 2.4)
    for x, s in ((8.02, 1), (25.98, -1)):                                    # arches at the platform ends
        f = [[0, 1, 2, 3]] if s > 0 else [[3, 2, 1, 0]]; k.add([U(x, 23.0, -3.2), U(x, 26.1, -3.2), U(x, 26.1, -.48), U(x, 23.0, -.48)], f, "white", 4.4); k.box(U(x, 24.5, -3.16), (.24, 3.3, .22), "canvas_yellow", 4.6)
    slab(k, 8, 26, 23, 26.1, -.49, "wall_stone", 4)
    k.add([U(8, 23, -.485), U(26, 23, -.485), U(26, 26.1, -.485), U(8, 26.1, -.485)], [[3, 2, 1, 0]], "wall_stone", 4.6)
    for x in (-62, 94): k.box(U(x, 24.5, -5), (.2, 3.4, 4), "black", 2)
    return k.finish(name)


def carriage(name):
    """Metro carriage 8.4 long along X, floor at 0.65, doors at x -2.6 and 2.6 left open for the sliding leaves. Origin at the carriage pivot (rail level)."""
    k, G = Kit(28), Kit(28); L, W = 8.4, 2.74; c, t = "white", "canvas_teal"; f0, z1 = .50, 2.86; gap = .66
    k.box((0, 0, .57), (L, W - .06, .15), "iron", 4); k.box((0, 0, .645), (L - .1, W - .14, .012), "tile_grey", 4.6, jitter=0); k.box((0, 0, .34), (6.6, 1.8, .26), "iron", 3.2, bevel=.03)
    for x in (-2.9, 2.9):
        k.box((x, 0, .50), (2.0, 1.6, .20), "iron", 4, bevel=.03)
        for dx in (-.62, .62): [disc_wheel(k, x + dx, s * .60) for s in (-1, 1)]
    spans = [(-L / 2, -2.6 - gap), (-2.6 + gap, 2.6 - gap), (2.6 + gap, L / 2)]
    for s in (-1, 1):
        y = s * (W / 2 - .02)
        for a, b in spans:
            k.box(((a + b) / 2, y, 1.02), (b - a, .10, .96), c, 4.8, bevel=.02); k.box(((a + b) / 2, y + s * .045, 1.06), (b - a, .03, .20), t, 4.8, jitter=0); k.box(((a + b) / 2, y + s * .045, .66), (b - a, .03, .10), "navy", 4.4, jitter=0)
            k.box(((a + b) / 2, y, 2.40), (b - a, .10, .30), c, 4.8); wide = b - a > 2; n = 3 if wide else 1
            for i in range(n + 1): x = a + (b - a) * i / n; k.box((min(max(x, a + .06), b - .06), y, 1.88), (.12, .10, .80), c, 4.8)
            G.add([(a, y, 1.48), (b, y, 1.48), (b, y, 2.27), (a, y, 2.27)], [[0, 1, 2, 3] if s < 0 else [3, 2, 1, 0]], "window", 5)
            if wide: k.box((0, s * 1.05, .92), (3.2, .48, .10), "canvas_blue", 4.8, bevel=.03); k.box((0, s * 1.24, 1.26), (3.2, .08, .50), "canvas_blue", 4.8, rot=(-s * 6, 0, 0), bevel=.03); k.box((0, s * 1.10, .76), (3.1, .34, .22), "steel", 4.4)
        k.box((0, y, z1 - .22), (L, .10, .20), c, 4.8); k.box((0, y + s * .05, z1 - .30), (L, .02, .05), t, 5, jitter=0)
        for x in (-2.6, 2.6): k.box((x, y + s * .045, 2.62), (1.5, .03, .06), "canvas_yellow", 5, jitter=0)
    k.loft([[(-L / 2, -W / 2, z1 - .06), (L / 2, -W / 2, z1 - .06), (L / 2, W / 2, z1 - .06), (-L / 2, W / 2, z1 - .06)], [(-L / 2, -W / 2 + .10, z1 + .08), (L / 2, -W / 2 + .10, z1 + .08), (L / 2, W / 2 - .10, z1 + .08), (-L / 2, W / 2 - .10, z1 + .08)], [(-L / 2 + .05, -W / 2 + .55, z1 + .18), (L / 2 - .05, -W / 2 + .55, z1 + .18), (L / 2 - .05, W / 2 - .55, z1 + .18), (-L / 2 + .05, W / 2 - .55, z1 + .18)]], "steel", 5, .1, (True, True))
    [k.box((x, 0, z1 + .26), (1.7, 1.3, .18), "white", 4.6, bevel=.04) for x in (-2.0, 2.0)]; k.box((0, 0, 2.77), (7.4, .34, .03), "window_lit", 6, jitter=0)
    for x in (-L / 2 + .05, L / 2 - .05): k.box((x, 0, 1.10), (.10, W - .1, 1.0), c, 4.4); [k.box((x, s * .92, 1.95), (.10, .84, .82), c, 4.4) for s in (-1, 1)]; k.box((x, 0, 2.56), (.10, W - .1, .44), c, 4.4)
    for x in (-1.0, 1.0): k.tube([(x, 0, .65), (x, 0, 2.78)], [.028, .028], "canvas_yellow", 5, sides=6)
    for x in (-2.6, 2.6): [k.tube([(x, s * .55, .65), (x, s * .55, 2.78)], [.028, .028], "canvas_yellow", 5, sides=6) for s in (-1, 1)]
    for s in (-1, 1):
        k.tube([(-1.7, s * .72, 2.32), (1.7, s * .72, 2.32)], [.018, .018], "steel", 5.4, sides=5); [(k.tube([(x, s * .72, 2.32), (x, s * .72, 2.12)], [.010, .010], "rubber", 4, sides=4), k.box((x, s * .72, 2.08), (.14, .03, .09), "canvas_yellow", 5, bevel=.01)) for x in (-1.4, -.7, 0, .7, 1.4)]
    return k.finish(name), as_glass(G.finish(name + "_Glass"))


def disc_wheel(k, x, y): M = k.M; k.M = M @ Matrix.Translation((x, y, .28)) @ Matrix.Rotation(math.pi / 2, 4, "X"); lathe(k, [(.25, -.05), (.25, .05)], "steel", 4.4, 12, 0, (True, True)); lathe(k, [(.28, -.02), (.28, .0)], "iron", 4, 12, 0, (True, True)); k.M = M


def train_door(name):
    """One sliding leaf, 0.64 x 1.62, origin in its middle."""
    k, G = Kit(29), Kit(29); k.box((0, 0, -.52), (.64, .05, .58), "canvas_teal", 5, bevel=.012); k.box((0, 0, .74), (.64, .05, .14), "canvas_teal", 5, bevel=.012); [k.box((s * .275, 0, .22), (.09, .05, .92), "canvas_teal", 5, bevel=.012) for s in (-1, 1)]; [k.box((s * .20, q * .036, -.10), (.03, .03, .30), "canvas_yellow", 5) for s in (1,) for q in (-1, 1)]; G.add([(-.23, 0, -.23), (.23, 0, -.23), (.23, 0, .67), (-.23, 0, .67)], [[0, 1, 2, 3]], "window", 5); G.add([(-.23, .001, -.23), (.23, .001, -.23), (.23, .001, .67), (-.23, .001, .67)], [[3, 2, 1, 0]], "window", 5); return k.finish(name), as_glass(G.finish(name + "_Glass"))


def engine(name):
    """Cab car 6.5 long, nose to +X in Blender (Unity -X, the way the train runs). Origin at its pivot, rail level."""
    k, G = Kit(30), Kit(30); W = 2.74; c, t = "white", "canvas_teal"; x0, x1 = -3.25, 3.25                # tail at -X, nose at +X
    prof = [(x0, .50), (x1 - .15, .50), (x1, .78), (x1, 1.25), (x1 - .62, 2.45), (x1 - 1.05, 2.90), (x0, 2.90)]
    def ringy(y, i): return [(x - (i if x > 0 else 0), y, z - (i * .8 if z > 2 else 0)) for x, z in prof]
    k.loft([ringy(-W / 2, .10), ringy(-W / 2 + .12, 0), ringy(W / 2 - .12, 0), ringy(W / 2, .10)], lambda f, i: (c, 4.8 - (.8 if f.normal.z < -.3 else 0)), 4.8, .05); k.box((0, 0, .34), (4.6, 1.8, .26), "iron", 3.2, bevel=.03)
    n = Vector((x1 - .62 - x1, 0, 2.45 - 1.25)); w = Vector((n.z, 0, -n.x)).normalized() * .012                                                  # windscreen lies on the slope
    A, B = Vector((x1 - .06, 0, 1.36)), Vector((x1 - .58, 0, 2.36)); q = [A + w + Vector((0, -1.12, 0)), A + w + Vector((0, 1.12, 0)), B + w + Vector((0, 1.0, 0)), B + w + Vector((0, -1.0, 0))]; k.add(q, [[0, 1, 2, 3]], "navy", 3.6); k.add([p + w * .4 for p in (q[0].lerp(q[3], .5) + Vector((0, .2, 0)), q[0].lerp(q[3], .5) + Vector((0, .55, 0)), q[3] + Vector((0, .75, 0)), q[3] + Vector((0, .4, 0)))], [[0, 1, 2, 3]], "sky", 5)
    for s in (-1, 1):
        y = s * (W / 2 + .004); k.box((-.2, y, 1.06), (6.1, .02, .20), t, 4.8, jitter=0); k.box((-.2, y, .66), (6.0, .02, .10), "navy", 4.4, jitter=0); k.box((1.45, y, 1.65), (1.0, .02, 1.70), "steel", 5, jitter=0); k.box((1.45, y + s * .012, 2.05), (.70, .01, .62), "navy", 3.8, jitter=0)
        [k.box((x, y, 1.92), (1.15, .02, .72), "navy", 3.8, jitter=0) for x in (-2.4, -.95, .35)]; M = k.M; k.M = M @ Matrix.Translation((-1.6, s * (W / 2 + .016), 1.36)) @ Matrix.Rotation(0 if s < 0 else math.pi, 4, "Z"); k.text("CITY METRO", (0, 0, 0), .24, t, 3.6, width=2.4); k.M = M
        k.box((x1 + .01, s * .86, .98), (.06, .34, .20), "window_lit", 6, bevel=.02, jitter=0); k.box((x1 + .01, s * .86, .80), (.05, .34, .07), "signal_red", 5, jitter=0)
    k.box((x1 + .0, 0, 1.02), (.05, 1.0, .30), "iron", 3); M = k.M; k.M = M @ Matrix.Translation((x1 + .028, 0, 1.02)) @ Matrix.Rotation(math.pi / 2, 4, "Z"); k.text("7 ECO CENTRE", (0, 0, 0), .15, "canvas_yellow", 5.6, width=.9); k.M = M
    k.box((x1 + .02, 0, .62), (.26, W - .1, .20), "navy", 4.4, bevel=.05); k.box((x1 + .28, 0, .56), (.45, .28, .15), "iron", 4.4, bevel=.02); k.box((-1.2, 0, 3.02), (1.9, 1.3, .26), "white", 4.6, bevel=.05); k.box((.7, 0, 2.98), (.8, .8, .18), "steel", 4.6, bevel=.03)
    for x in (-2.0, 2.0): k.box((x, 0, .50), (2.0, 1.6, .20), "iron", 4, bevel=.03); [disc_wheel(k, x + d, s * .60) for d in (-.62, .62) for s in (-1, 1)]
    return k.finish(name)


# ------------------------------------------------------------------ road tunnel

def road_portal(name):
    """Tunnel mouth for a road running along X: face at x 60, lined tube to x 83. Unity coordinates of the +X arm."""
    k = Kit(31); rng = random.Random(31)
    for s in (-1, 1): block(k, 60, 83, *sorted((s * 7.0, s * 8.0)), 0, 6.0, "wall_stone", 4.4); block(k, 59.6, 60.8, *sorted((s * 6.7, s * 8.3)), 0, 6.6, "stone_warm", 4.6); block(k, 60, 83, *sorted((s * 4.05, s * 7.0)), -.05, .10, "tile_grey", 4.2)
    block(k, 59.6, 83, -8.2, 8.2, 6.0, 7.05, "wall_stone", 4.6); block(k, 59.5, 60.9, -8.5, 8.5, 7.05, 7.35, "stone_warm", 5)
    k.add([U(60, -7, 6.0), U(83, -7, 6.0), U(83, 7, 6.0), U(60, 7, 6.0)], [[3, 2, 1, 0]], "stone_dark", 3)
    for s in (-1, 1): z = s * 6.98; f = [[0, 1, 2, 3]] if s > 0 else [[3, 2, 1, 0]]; k.add([U(60.8, z, .1), U(83, z, .1), U(83, z, 6), U(60.8, z, 6)], f, "stone_dark", 3.4); [k.box(U(62 + 3 * i, s * 6.9, 3.9), (1.4, .10, .24), "window_lit", 5.4, jitter=0) for i in range(7)]; k.box(U(71.5, s * 6.94, 1.05), (22, .06, .22), "canvas_yellow", 4.4)
    k.add([U(82.4, -7, 0), U(82.4, 7, 0), U(82.4, 7, 6), U(82.4, -7, 6)], [[3, 2, 1, 0]], "black", 1.4)
    for i in range(9): a = math.pi * i / 8; k.box(U(59.72, -math.cos(a) * 6.9 * (1 if abs(math.cos(a)) > .3 else 1), 5.2 + .8 * math.sin(a) - .3), (.30, 1.2, .5), "stone", 4.6 + .4 * (i % 2), bevel=.04) if False else None
    M = k.M; k.M = M @ Matrix.Translation(U(59.48, 0, 6.52)) @ Matrix.Rotation(-math.radians(270), 4, "Z"); k.box((0, .02, 0), (6.4, .10, .74), "canvas_green", 3.8, bevel=.02); k.text("GREEN HILL TUNNEL", (0, -.034, 0), .36, "white", 5.6, width=5.8); k.M = M
    for i in range(16): z = -7.8 + 1.04 * i; k.blob(U(60.6 + rng.uniform(0, 1.6), z, 7.5), (.7, .6, .45), ["leaf_oak", "leaf_deep", "leaf_lime"][i % 3], 4, subdiv=1, amp=.2, seed=i)
    return k.finish(name)


def two_part(ob):
    """Leaves in the first material slot, wood in the second, so the game can fade only the leaves in front of the camera."""
    names = [n for n, _ in ecokit.FAMILIES]; leafy = {i for i, n in enumerate(names) if n.startswith("leaf") or n in ("pink", "white", "yellow")}
    m = bpy.data.materials.get("M_Env_Leaves")
    if not m: m = ecokit.palette_material().copy(); m.name = "M_Env_Leaves"
    wood = ob.data.materials[0]; ob.data.materials.clear(); ob.data.materials.append(m); ob.data.materials.append(wood); uv = ob.data.uv_layers.active.data
    for p in ob.data.polygons: u, v = uv[p.loop_start].uv; f = int(v * 32) * 4 + int(u * 32) // 8; p.material_index = 0 if f in leafy else 1
    return ob


def road_mark(name):
    """Round painted mark for lettering on the road, 2.4 across, flat enough to drive over."""
    k = Kit(9); lathe(k, [(1.20, 0), (1.20, .012), (1.08, .012)], "white", 5, 28, 0); lathe(k, [(1.08, .012), (0, .012)], "canvas_green", 3.0, 28, 0)
    return k.finish(name)


def run(REL=r"Level3_City\Models"):
    ecokit.new_file("L3_Streets.blend"); ecokit.write_palette(); out = {}
    from level1_furniture import glow_material
    def put(obs, ratio=None):
        obs = list(obs) if isinstance(obs, tuple) else [obs]; a = obs[0]; base = a.name
        if base.startswith("L3_Tree") and ratio:
            a.name = base + "_LOD0"; low = ecokit.lod(a, ratio); two_part(a); two_part(low); low.hide_render = True; ecokit.export([a, low], REL + "\\" + base + ".fbx"); out[base] = [ecokit.stats(o)["tris"] for o in (a, low)]; return
        if ratio: a.name = base + "_LOD0"; low = ecokit.lod(a, ratio); low.hide_render = True; obs.insert(1, low)
        ecokit.export(obs, REL + "\\" + base + ".fbx"); out[base] = [ecokit.stats(o)["tris"] for o in obs]
    put(roads("L3_Roads")); put(pavement("L3_Pavement_Plaza", 1, 1, (9, 13, 9, 19.1), 1)); put(pavement("L3_Pavement_NW", -1, 1, None, 2)); put(pavement("L3_Pavement_SE", 1, -1, None, 3)); put(pavement_ends("L3_Pavement_Ends")); put(surroundings("L3_Surroundings"))
    put(railing("L3_Railing_10", 10), .3); put(railing("L3_Railing_11", 11), .3)
    l, g = street_lamp("L3_Lamp_Street"); g.data.materials.clear(); g.data.materials.append(glow_material()); put((l, g))
    put(road_mark("L3_Mark_Helper"))
    put(traffic_light("L3_Signal_Pole")); put(walk_light("L3_Signal_Walk")); put(lens("L3_Signal_Lens", .175)); put(figure("L3_Signal_Stop", False)); put(figure("L3_Signal_Go", True))
    put(bus_shelter("L3_Bus_Shelter")); put(city_bench("L3_Bench"), .3)
    for n, c, w, i in (("Plastic", "bin_blue", "PLASTIC", "bottle"), ("Paper", "bin_yellow", "PAPER", "paper"), ("Organic", "bin_green", "ORGANIC", "apple")): put(street_bin("L3_Recycle_" + n, c, w, i), .3); put(sorting_bin("L3_Bin_" + n, c, w, i), .3)
    put(hydrant("L3_Hydrant")); put(post_box("L3_Post_Box")); put(planter("L3_Planter_A", 1), .3); put(planter("L3_Planter_B", 4, ("purple", "white")), .3); put(newsstand("L3_Newsstand"), .3)
    put(shopping_bag("L3_Bag_Red", "canvas_red")); put(shopping_bag("L3_Bag_Paper", "timber_light")); put(shopping_bag("L3_Bag_Green", "canvas_green")); put(briefcase("L3_Briefcase")); put(phone("L3_Phone"))
    for v, s in (("A", 1), ("B", 5)): put(pine("L3_Tree_Pine_" + v, s), .3); put(birch("L3_Tree_Birch_" + v, s), .28)
    for v, s, lf in (("A", 1, ("leaf_oak", "leaf_lime")), ("B", 4, ("leaf_deep", "leaf_oak")), ("C", 8, ("leaf_lime", "leaf_oak"))): put(street_tree("L3_Tree_Street_" + v, s, lf), .28)
    import nature as N
    for v, sd, sp in (("A", 4, 1.0), ("B", 7, 1.04), ("C", 12, .97)): put(N.oak("L3_Tree_Oak_" + v, sd, spread=sp, stub=v != "B"), .24)
    for v, sd, l in (("A", 3, ("leaf_lime", "leaf_oak")), ("B", 8, ("leaf_oak", "leaf_lime"))): put(N.maple("L3_Tree_Maple_" + v, sd, l), .26)
    put(park_ground("L3_Park_Ground")); put(park_pond("L3_Pond")); put(pond_water("L3_Pond_Water")); put(park_fence("L3_Park_Fence"), .3)
    put(metro_entrance("L3_Metro_Entrance")); put(station("L3_Station")); s = station_lights("L3_Station_Lights"); s.data.materials.clear(); s.data.materials.append(glow_material()); put(s); put(rail_tunnel("L3_Rail_Tunnel"))
    put(carriage("L3_Train_Carriage")); put(train_door("L3_Train_Door")); put(engine("L3_Train_Engine")); put(road_portal("L3_Road_Tunnel"))
    ecokit.save(); return out

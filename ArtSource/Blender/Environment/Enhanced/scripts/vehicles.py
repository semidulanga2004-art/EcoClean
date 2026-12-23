"""Cars, tuk-tuks, vans, buses and their wheels. Front to -X (Unity +X), kerb side to -Y (Unity +Z), driver on the right.
Origin on the road in the middle. Wheels are separate models whose axle is Y (Unity Z)."""
import math, random
from mathutils import Vector, Matrix
import ecokit
from ecokit import Kit
from beach import two_sided, lathe
from cityblocks import as_glass, lathe_y

TAU = 2 * math.pi


def disc(k, c, r, col, s, side, n=10):
    """Flat disc on a side wall; side is -1 for -Y, 1 for +Y."""
    x, y, z = c; P = [(x, y, z)] + [(x + math.cos(TAU * i / n) * r, y, z + math.sin(TAU * i / n) * r) for i in range(n)]; f = [[0, 1 + i, 1 + (i + 1) % n] for i in range(n)]; k.add(P, f if side < 0 else [q[::-1] for q in f], col, s, 0)


def wheel(name, r, w, style=0, cap="steel"):
    k = Kit(3); n = 14; R = Matrix.Rotation(math.pi / 2, 4, "X"); k.M = R
    lathe(k, [(r * .62, -w * .42), (r * .93, -w / 2), (r, -w * .34), (r, w * .34), (r * .93, w / 2), (r * .62, w * .42)], "rubber", 4, n, .1)
    for s in (-1, 1):
        lathe(k, [(r * .64, s * w * .40), (r * .56, s * w * .30)][::s], cap, 5, n, 0); lathe(k, [(r * .56, s * w * .30), (.001, s * w * .33)][::s], "iron", 3.4, n, 0)
        for i in range(5): a = TAU * i / 5; k.box((math.cos(a) * r * .34, math.sin(a) * r * .34, s * w * .36), (r * .50, r * (.17 if style == 0 else .24), .03), cap, 5.2, rot=(0, 0, math.degrees(a)), jitter=0)
        lathe(k, [(r * .17, s * w * .33), (r * .13, s * w * .43), (.001, s * w * .43)][::s], cap, 5.6, 8, 0)
    k.M = Matrix.Identity(4); return k.finish(name)


def outline(L, sill, top, arches, r):
    """Side view from the front sill along the ground to the back and over the top, with round wheel arches."""
    P = [(-L / 2 + .06, sill)]
    for x in arches:
        a0 = math.asin(max(-1, min(1, (sill - .02 - r * .82) / r)))
        for i in range(9): t = math.pi - a0 - (math.pi - 2 * a0) * i / 8; P.append((x + math.cos(t) * r, r * .82 + math.sin(t) * r))
    P.append((L / 2 - .06, sill)); return P + top


def shell(k, pts, W, col, s=4.6, tuck=.07, inset=.05):
    """Body from a side outline: full width in the middle, chamfered and slightly narrower at the shoulders."""
    zc = sum(p[1] for p in pts) / len(pts); xc = 0
    def ring(y, f): return [(xc + (x - xc) * (1 - f * inset / 2), y * (1 - tuck * max(0, (z - .55)) / .5), zc + (z - zc) * (1 - f * inset * 1.2)) for x, z in pts]
    R = [ring(-W / 2, 1), ring(-W / 2 + .055, 0), ring(W / 2 - .055, 0), ring(W / 2, 1)]
    k.loft([r[::-1] for r in R], lambda f, i: (col, s + (.35 if f.normal.z > .5 else -.5 if f.normal.z < -.3 else 0)), s, .06)


def cabin(k, G, base, roof, W, z0, z1, col, posts, tuck=.86):
    """Roof on slim posts with glass between them. base/roof: (front x, back x) at the belt line and at the roof."""
    yb, yt = W / 2 - .07, W / 2 * tuck - .05
    def at(t, up): x = (base[0] + (base[1] - base[0]) * t, roof[0] + (roof[1] - roof[0]) * t)[up]; return x
    k.loft([[(roof[0] - .04 + i, -yt - .02 + i * .8, z), (roof[1] + .04 - i, -yt - .02 + i * .8, z), (roof[1] + .04 - i, yt + .02 - i * .8, z), (roof[0] - .04 + i, yt + .02 - i * .8, z)] for z, i in ((z1 - .035, 0), (z1 + .02, .0), (z1 + .065, .13))], col, 5, .05, (True, True))
    for s in (-1, 1):
        for t in posts: k.tube([(at(t, 0), s * yb, z0 - .03), (at(t, 1), s * yt, z1)], [.042, .036], col, 4.8, sides=4, caps=(False, False))
        for a, b in zip(posts, posts[1:]): q = [(at(a, 0), s * yb, z0), (at(b, 0), s * yb, z0), (at(b, 1), s * yt, z1 - .03), (at(a, 1), s * yt, z1 - .03)]; G.add(q, [[0, 1, 2, 3] if s < 0 else [3, 2, 1, 0]], "window", 5)
    for t, f in ((0, 1), (1, -1)): q = [(at(t, 0), yb, z0), (at(t, 0), -yb, z0), (at(t, 1), -yt, z1 - .03), (at(t, 1), yt, z1 - .03)]; G.add(q, [[0, 1, 2, 3] if f > 0 else [3, 2, 1, 0]], "window", 5)
    return yb


def seat(k, x, y, z, col, w=.46): k.box((x, y, z + .06), (.46, w, .14), col, 4.4, bevel=.04); k.box((x + .22, y, z + .31), (.13, w, .50), col, 4.8, rot=(0, 10, 0), bevel=.04); k.box((x + .27, y, z + .62), (.09, w * .5, .13), col, 4.4, bevel=.03)
def steering(k, x, y, z): k.M, old = k.M @ Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(-62), 4, "Y"), k.M; [k.tube([(math.cos(TAU * i / 8) * .155, math.sin(TAU * i / 8) * .155, 0), (math.cos(TAU * (i + 1) / 8) * .155, math.sin(TAU * (i + 1) / 8) * .155, 0)], [.016, .016], "rubber", 4, sides=4, caps=(False, False)) for i in range(8)]; k.box((0, 0, 0), (.28, .05, .02), "rubber", 4.4); k.M = old


def lights(k, L, W, zf, zr, dy=.60, big=1.0):
    for s in (-1, 1):
        k.box((-L / 2 - .005, s * W * dy / 2 * 1.15, zf), (.07, .30 * big, .15 * big), "white", 6, bevel=.02, jitter=0); k.box((-L / 2 - .015, s * W * dy / 2 * 1.15 - s * .0, zf - .12 * big), (.05, .30 * big, .05), "canvas_orange", 5, jitter=0)
        k.box((L / 2 + .0, s * W * dy / 2 * 1.20, zr), (.06, .20 * big, .22 * big), "signal_red", 5, bevel=.015, jitter=0); k.box((L / 2 + .005, s * W * dy / 2 * 1.20, zr - .15 * big), (.05, .20 * big, .06), "canvas_orange", 5, jitter=0)


def bumpers(k, L, W, z=.40, col="iron", plate="ECO 26"):
    for s in (-1, 1): k.box((s * (L / 2 - .01), 0, z), (.16, W * .94, .17), col, 4.2, bevel=.04); k.box((s * (L / 2 + .078), 0, z), (.012, .46, .12), "white" if s < 0 else "canvas_yellow", 5, jitter=0)
    M = k.M; k.M = M @ Matrix.Translation((-L / 2 - .086, 0, z)) @ Matrix.Rotation(-math.pi / 2, 4, "Z"); k.text(plate, (0, 0, 0), .07, "iron", 3, detail=1); k.M = M @ Matrix.Translation((L / 2 + .086, 0, z)) @ Matrix.Rotation(math.pi / 2, 4, "Z"); k.text(plate, (0, 0, 0), .07, "iron", 3, detail=1); k.M = M


def mirrors(k, x, W, z, col):
    for s in (-1, 1): k.box((x, s * (W / 2 + .09), z), (.11, .16, .12), col, 4.8, bevel=.03); k.box((x + .058, s * (W / 2 + .09), z), (.008, .12, .085), "sky", 5.4, jitter=0)


def doors(k, xs, W, z0, z1, col):
    for s in (-1, 1):
        for x in xs: k.box((x, s * (W / 2 - .004), (z0 + z1) / 2), (.018, .012, z1 - z0), "iron", 3.4, jitter=0)
        for a, b in zip(xs, xs[1:]): k.box((b - .16, s * (W / 2 + .004), z1 - .09), (.17, .025, .035), "steel", 5.4, jitter=0)


def car(name, kind, col, seed=1):
    """hatch, sedan, suv or taxi. 4.2 long, wheels at x -1.28 and 1.28, radius 0.34."""
    k, G = Kit(seed), Kit(seed); L, W = 4.20, 1.74; suv = kind == "suv"; up = .12 if suv else 0; ar = .435
    if kind == "hatch": top = [(L / 2, .55), (L / 2 - .02, .92 + up), (L / 2 - .18, .98), (-1.02, .94), (-1.80, .82), (-L / 2 + .02, .66), (-L / 2, .46)]; b, r = (-1.00, 1.88), (-.42, 1.42); post = (0, .40, .74, 1); zt = 1.46
    elif suv: top = [(L / 2, .60), (L / 2 - .02, 1.02), (L / 2 - .12, 1.08), (-1.05, 1.06), (-1.88, .98), (-L / 2 + .02, .84), (-L / 2, .52)]; b, r = (-1.02, 1.94), (-.50, 1.70); post = (0, .36, .68, 1); zt = 1.68
    else: top = [(L / 2, .55), (L / 2 - .03, .90), (L / 2 - .16, .95), (1.36, .95), (-.92, .94), (-1.80, .82), (-L / 2 + .02, .66), (-L / 2, .46)]; b, r = (-.94, 1.42), (-.34, .86); post = (0, .46, .84, 1); zt = 1.43
    zb = top[-4][1] if kind != "sedan" and kind != "taxi" else .95; zb = 1.06 if suv else .945
    shell(k, outline(L, .25 + up * .5, top, (-1.28, 1.28), ar), W, col)
    k.box((0, 0, .36), (3.5, W - .52, .30), "iron", 2.6, jitter=0)                       # chassis between the wheels
    for x in (-1.28, 1.28): k.box((x, 0, .42), (.94, W - .56, .72), "rubber", 2, jitter=0)
    yb = cabin(k, G, b, r, W, zb, zt, col, post)
    k.add([(b[0], -yb, zb + .005), (b[1], -yb, zb + .005), (b[1], yb, zb + .005), (b[0], yb, zb + .005)], [[0, 1, 2, 3]], "iron", 2.4, 0)
    k.box((b[0] + .26, 0, zb + .05), (.42, W - .24, .14), "iron", 4, bevel=.03); steering(k, b[0] + .58, .38, zb + .08)
    for y in (-.38, .38): seat(k, .22, y, zb - .36, "cream" if seed % 2 else "leather")
    seat(k, .86 if kind in ("sedan", "taxi") else 1.12, 0, zb - .36, "cream" if seed % 2 else "leather", 1.18)
    k.box((-L / 2 - .01, 0, .64 + up), (.05, .78, .17), "iron", 3, bevel=.01); [k.box((-L / 2 - .035, 0, .60 + up + .05 * i), (.02, .72, .018), "steel", 5, jitter=0) for i in range(3)]
    lights(k, L, W, .70 + up, .74 + up); bumpers(k, L, W, .40 + up * .5, "iron" if suv else col, "ECO %d" % (20 + seed * 7)); mirrors(k, b[0] + .20, W, zb + .10, col); doors(k, (-.72, .36, 1.12) if kind != "sedan" else (-.72, .40, 1.10), W, .34, zb - .06, col)
    for s in (-1, 1): k.box((0, s * (W / 2 - .01), .30 + up * .4), (1.66, .05, .10), "iron", 4, bevel=.015)
    if suv:
        for s in (-1, 1): k.tube([(r[0] + .1, s * .58, zt + .12), (r[1] - .1, s * .58, zt + .12)], [.022, .022], "steel", 5, sides=5); [k.box((x, s * .58, zt + .085), (.05, .05, .08), "steel", 4.4) for x in (r[0] + .2, r[1] - .2)]
    if kind == "taxi":
        k.box((.20, 0, zt + .15), (.24, .62, .18), "white", 5.6, bevel=.03)
        for q in (-1, 1): M = k.M; k.M = M @ Matrix.Translation((.20 + q * .124, 0, zt + .15)) @ Matrix.Rotation(q * math.pi / 2, 4, "Z"); k.text("TAXI", (0, 0, 0), .12, "iron", 3); k.M = M
        for s in (-1, 1):
            for i in range(12): k.box((-.98 + .18 * i, s * (W / 2 + .003), .80 + .05 * (i % 2)), (.09, .01, .05), "iron", 3, jitter=0)
    return k.finish(name), as_glass(G.finish(name + "_Glass"))


def tuktuk(name, col, trim, seed=1):
    """Three-wheeler, 2.7 long, 1.36 wide. Front wheel at x -0.98, back wheels at 0.84. Radius 0.26."""
    k, G = Kit(seed), Kit(seed); L, W = 2.7, 1.36
    body = [(-.62, .26), (.46, .26)]
    for i in range(7): t = math.pi - .1 - (math.pi - .2) * i / 6; body.append((.84 + math.cos(t) * .34, .24 + math.sin(t) * .34))
    body += [(1.30, .26), (1.35, .55), (1.32, .92), (.52, .92), (.44, .46), (-.55, .42)]
    shell(k, body, W, col, inset=.04)
    k.loft([[(-1.30, -.20, .46), (-1.30, .20, .46), (-1.34, .16, .80), (-1.34, -.16, .80)], [(-1.02, -.36, .40), (-1.02, .36, .40), (-1.04, .40, 1.00), (-1.04, -.40, 1.00)], [(-.62, -.62, .30), (-.62, .62, .30), (-.74, .62, .98), (-.74, -.62, .98)]], col, 4.8, .1)
    k.box((-.98, 0, .50), (.44, .20, .16), trim, 4.6, bevel=.04)
    for s in (-1, 1): k.tube([(-.76, s * .60, .95), (-.48, s * .58, 1.62)], [.030, .028], "iron", 4.6, sides=5); k.tube([(1.28, s * .62, .90), (1.18, s * .60, 1.62)], [.032, .030], "iron", 4.6, sides=5); k.tube([(.16, s * .62, .50), (.16, s * .60, 1.62)], [.026, .026], "iron", 4.6, sides=5); k.box((-1.32, s * .30, .90), (.10, .16, .14), "white", 6, bevel=.03); k.box((1.35, s * .50, .62), (.04, .12, .20), "signal_red", 5); k.box((-.80, s * .74, 1.10), (.05, .10, .16), "iron", 5, bevel=.02)
    k.loft([[(-.60, -.64, 1.60), (1.26, -.66, 1.60), (1.26, .66, 1.60), (-.60, .64, 1.60)], [(-.62, -.66, 1.66), (1.30, -.68, 1.66), (1.30, .68, 1.66), (-.62, .66, 1.66)], [(-.36, -.44, 1.80), (1.12, -.48, 1.80), (1.12, .48, 1.80), (-.36, .44, 1.80)]], trim, 4.8, .1)
    G.add([(-.76, .60, .98), (-.76, -.60, .98), (-.50, -.56, 1.60), (-.50, .56, 1.60)], [[0, 1, 2, 3]], "window", 5); k.box((-.62, 0, 1.0), (.10, 1.16, .05), "iron", 4)
    seat(k, -.12, 0, .42, "iron", .56); seat(k, .82, 0, .56, "canvas_red", 1.14); k.tube([(-.66, -.24, .96), (-.62, 0, 1.0), (-.66, .24, .96)], [.022] * 3, "rubber", 4, sides=5)
    for i in range(9): k.box((-.36 + .18 * i, -.675, 1.57), (.08, .02, .10), ["canvas_yellow", "canvas_red", "white"][i % 3], 5, jitter=0); k.box((-.36 + .18 * i, .675, 1.57), (.08, .02, .10), ["canvas_yellow", "canvas_red", "white"][i % 3], 5, jitter=0)
    k.box((1.40, 0, .42), (.012, .40, .12), "canvas_yellow", 5); k.box((.84, 0, .34), (.60, .82, .30), "iron", 2.6)
    return k.finish(name), as_glass(G.finish(name + "_Glass"))


def van(name, kind, col, trim, words=None, seed=1):
    """Delivery van or passenger van, 4.9 long. Wheels at x -1.55 and 1.45, radius 0.38."""
    k, G = Kit(seed), Kit(seed); L, W = 4.90, 1.86; box = kind == "box"; ar = .48; H = 2.02
    top = [(L / 2, .5), (L / 2 - .02, .98), (-1.72, .98), (-2.20, .90), (-L / 2, .74), (-L / 2, .46)]
    shell(k, outline(L, .28, top, (-1.55, 1.45), ar), W, col, tuck=.03)
    k.box((0, 0, .40), (4.1, W - .56, .34), "iron", 2.6)
    for x in (-1.55, 1.45): k.box((x, 0, .46), (1.02, W - .60, .76), "rubber", 2)
    if box:
        yb = cabin(k, G, (-1.70, -.30), (-1.16, -.34), W, .98, 1.88, col, (0, .5, 1), .93); k.box((1.06, 0, 1.52), (2.72, W + .10, 1.62), "white", 4.8, bevel=.05); k.box((1.06, 0, 2.36), (2.76, W + .14, .07), trim, 4.6, bevel=.02); k.box((1.06, 0, .76), (2.76, W + .14, .10), trim, 4.6, bevel=.02)
        for s in (-1, 1):
            k.box((1.06, s * (W / 2 + .055), 1.14), (2.6, .02, .30), trim, 5, jitter=0); M = k.M; k.M = M @ Matrix.Translation((1.06, s * (W / 2 + .056), 1.72)) @ Matrix.Rotation(0 if s < 0 else math.pi, 4, "Z"); k.text(words or "FRESH", (0, 0, 0), .34, trim, 3.8, width=2.3); k.M = M
        k.box((2.43, 0, 1.52), (.02, .03, 1.5), "iron", 3.6); [k.box((2.44, s * .16, 1.40), (.03, .04, .36), "steel", 5) for s in (-1, 1)]
    else:
        yb = cabin(k, G, (-1.70, 2.38), (-1.12, 2.26), W, .98, H - .10, col, (0, .22, .42, .62, .81, 1), .93)
        for s in (-1, 1): k.box((.3, s * (W / 2 - .006), .78), (4.0, .02, .16), trim, 5, jitter=0); M = k.M
        if words:
            for s in (-1, 1): M = k.M; k.M = M @ Matrix.Translation((-.05, s * (W / 2 + .006), .56)) @ Matrix.Rotation(0 if s < 0 else math.pi, 4, "Z"); k.text(words, (0, 0, 0), .19, trim, 3.6, width=1.7); k.M = M
        for x in (.28, 1.06, 1.84): seat(k, x, 0, .74, "navy", 1.46)
    x1 = -.30 if box else 2.38; k.add([(-1.70, -yb, .985), (x1, -yb, .985), (x1, yb, .985), (-1.70, yb, .985)], [[0, 1, 2, 3]], "iron", 2.4, 0)
    k.box((-1.40, 0, 1.03), (.40, W - .22, .14), "iron", 4, bevel=.03); steering(k, -1.10, .42, 1.14); [seat(k, -.70, y, .78, "iron") for y in (-.42, .42)]
    k.box((-L / 2 - .01, 0, .70), (.05, .86, .20), "iron", 3, bevel=.01); lights(k, L, W, .80, .82, big=1.1); bumpers(k, L, W, .42, "iron", "ECO %d" % (31 + seed * 9)); mirrors(k, -1.42, W, 1.16, "iron"); doors(k, (-1.18, -.36), W, .36, .94, col)
    return k.finish(name), as_glass(G.finish(name + "_Glass"))


def bus(name, col, trim, route, seed=1):
    """City bus, 8.8 long and 2.42 wide, with open rows of seats, two kerb doors and route signs. Wheels at x -2.95 and 2.75, radius 0.48."""
    k, G = Kit(seed), Kit(seed); L, W = 8.8, 2.42; ar = .60; z0, z1 = 1.24, 2.46
    top = [(L / 2, .5), (L / 2, z0), (-L / 2 + .10, z0), (-L / 2, 1.0), (-L / 2, .46)]
    shell(k, outline(L, .34, top, (-2.95, 2.75), ar), W, col, tuck=.0, inset=.03); k.box((0, 0, .52), (7.9, W - .64, .40), "iron", 2.6)
    for x in (-2.95, 2.75): k.box((x, 0, .56), (1.26, W - .70, .92), "rubber", 2)
    k.add([(-L / 2 + .12, -W / 2 + .1, z0 + .01), (L / 2 - .06, -W / 2 + .1, z0 + .01), (L / 2 - .06, W / 2 - .1, z0 + .01), (-L / 2 + .12, W / 2 - .1, z0 + .01)], [[0, 1, 2, 3]], "tile_grey", 3.4, 0)
    y = W / 2 - .06; X = [-4.24, -3.42, -2.30, -1.10, .10, 1.30, 2.50, 3.70, 4.32]
    for s in (-1, 1):
        for i, x in enumerate(X): k.box((x, s * y, (z0 + z1) / 2), (.13 if i else .11, .10, z1 - z0), col if i in (0, 8) else "iron", 4.6, rot=(0, 7 if i == 0 else 0, 0), jitter=.05)
        for a, b in zip(X, X[1:]): G.add([(a, s * (y + .01), z0), (b, s * (y + .01), z0), (b, s * (y + .01), z1), (a, s * (y + .01), z1)], [[0, 1, 2, 3] if s < 0 else [3, 2, 1, 0]], "window", 5)
        k.box((0, s * (W / 2 - .01), 1.12), (8.5, .03, .16), trim, 5, jitter=0)
    for x, f in ((-4.32, 1), (4.36, -1)): G.add([(x, y, z0 - .1), (x, -y, z0 - .1), (x + .12 * f, -y, z1), (x + .12 * f, y, z1)], [[0, 1, 2, 3] if f > 0 else [3, 2, 1, 0]], "window", 5); [k.box((x + .05 * f, s * (y - .03), (z0 + z1) / 2), (.13, .13, z1 - z0 + .1), col, 4.6, rot=(0, 6 * f, 0)) for s in (-1, 1)]
    k.loft([[(-L / 2 + .10 + i, -W / 2 + .02 + i, z), (L / 2 - .02 - i, -W / 2 + .02 + i, z), (L / 2 - .02 - i, W / 2 - .02 - i, z), (-L / 2 + .10 + i, W / 2 - .02 - i, z)] for z, i in ((z1 - .04, 0), (z1 + .26, 0), (z1 + .36, .16))], col, 4.9, .05, (True, True))
    k.box((1.2, 0, z1 + .46), (2.4, 1.5, .22), "white", 4.8, bevel=.05); k.box((-1.9, 0, z1 + .42), (1.2, 1.2, .14), "white", 4.6, bevel=.04)
    for x, f, w in ((-L / 2 + .10, 1, 1.7), (L / 2 + .0, -1, 1.2)): M = k.M; k.box((x - .02 * f, 0, z1 + .12), (.06, w, .26), "iron", 2.4, bevel=.01); k.M = M @ Matrix.Translation((x - .056 * f, 0, z1 + .12)) @ Matrix.Rotation(-f * math.pi / 2, 4, "Z"); k.text(route, (0, 0, 0), .15, "canvas_yellow", 5.6, width=w - .2); k.M = M
    for q in (-1, 1): M = k.M; k.M = M @ Matrix.Translation((-1.05 if q < 0 else 0, q * (W / 2 + .004), .80)) @ Matrix.Rotation(0 if q < 0 else math.pi, 4, "Z"); k.text("ECO CITY BUS", (0, 0, 0), .26, "white", 5.4, width=2.15 if q < 0 else 2.6); k.M = M
    for x in (-3.42 - .41, .70):                                            # kerb doors
        k.box((x, -W / 2 - .004, 1.32), (.98, .035, 1.94), "iron", 3.6, bevel=.01); [k.box((x + s * .235, -W / 2 - .024, 1.42), (.38, .015, 1.55), "window", 4.8, jitter=0) for s in (-1, 1)]; k.box((x, -W / 2 - .03, 1.3), (.03, .02, 1.8), "rubber", 4)
    for x in (-1.70, -.60, 1.60, 2.70, 3.70): [seat(k, x, s * .72, .98, "canvas_teal", .84) for s in ((-1, 1) if x not in (.70,) else (1,))]
    seat(k, -3.35, .62, 1.02, "iron", .52); steering(k, -3.86, .62, 1.52); k.box((-4.08, 0, 1.30), (.40, W - .30, .20), "iron", 4, bevel=.04); [k.tube([(x, s * .34, z0), (x, s * .34, z1)], [.02, .02], "canvas_yellow", 5, sides=5, caps=(False, False)) for x in (-2.6, .2, 2.2) for s in (-1, 1)]
    lights(k, L, W, .82, 1.0, .72, 1.25); bumpers(k, L, W, .46, "iron", "ECO %d" % (62 + seed)); [k.box((-4.42, s * 1.36, 1.92), (.10, .08, .46), "iron", 4.6, bevel=.03) for s in (-1, 1)]; [k.tube([(-4.30, s * 1.16, 2.34), (-4.42, s * 1.36, 2.18)], [.02, .02], "iron", 4.6, sides=4) for s in (-1, 1)]
    return k.finish(name), as_glass(G.finish(name + "_Glass"))


def models():
    M = {}
    for v, kd, c, s in (("Hatch_A", "hatch", "canvas_red", 1), ("Hatch_B", "hatch", "canvas_teal", 2), ("Hatch_C", "hatch", "canvas_yellow", 3), ("Sedan_A", "sedan", "canvas_blue", 4), ("Sedan_B", "sedan", "white", 5), ("Sedan_C", "sedan", "purple", 6), ("SUV_A", "suv", "canvas_green", 7), ("SUV_B", "suv", "canvas_orange", 8), ("Taxi_A", "taxi", "bin_yellow", 9)): M["Car_" + v] = lambda n, kd=kd, c=c, s=s: car(n, kd, c, s)
    M["Tuk_A"] = lambda n: tuktuk(n, "canvas_green", "iron", 1); M["Tuk_B"] = lambda n: tuktuk(n, "canvas_red", "iron", 2)
    M["Van_Box_A"] = lambda n: van(n, "box", "canvas_orange", "canvas_red", "SUNNY BREAD", 1); M["Van_Box_B"] = lambda n: van(n, "box", "canvas_teal", "leaf_deep", "GREEN MARKET", 2); M["Van_People_A"] = lambda n: van(n, "people", "white", "canvas_blue", "ISLAND TOURS", 3); M["Van_People_B"] = lambda n: van(n, "people", "canvas_yellow", "navy", "SCHOOL RUN", 4)
    M["Bus_A"] = lambda n: bus(n, "canvas_red", "canvas_yellow", "42 ECO CENTRE", 1); M["Bus_B"] = lambda n: bus(n, "canvas_green", "white", "7 BEACH ROAD", 2)
    return M


def run(REL=r"Level3_City\Models\Vehicles"):
    ecokit.new_file("L3_Vehicles.blend"); ecokit.write_palette(); out = {}
    for n, fn in models().items(): name = "L3_" + n; a, g = fn(name); a.name = name + "_LOD0"; low = ecokit.lod(a, .25); ecokit.export([a, low, g], REL + "\\" + name + ".fbx"); low.hide_render = True; out[name] = [ecokit.stats(a)["tris"], ecokit.stats(low)["tris"], ecokit.stats(a)["size"]]
    for n, r, w, st in (("Car", .34, .22, 0), ("Van", .38, .24, 1), ("Bus", .48, .28, 1), ("Tuk", .26, .13, 0)): o = wheel("L3_Wheel_" + n, r, w, st); ecokit.export([o], REL + "\\" + o.name + ".fbx"); out[o.name] = ecokit.stats(o)["tris"]
    ecokit.save(); return out

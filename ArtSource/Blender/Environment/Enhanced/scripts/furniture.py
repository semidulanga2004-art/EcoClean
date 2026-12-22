"""Benches, tables, bins, lamps, signs."""
import math
from mathutils import Vector
from ecokit import Kit


def rail(k, w, prof, y, z, tilt, thick, col, shade, bow=0.0, n=6):
    """Back rail across X whose top edge is an arch (bow) and whose edges are chamfered. prof = height."""
    c = .014
    a = math.radians(tilt)
    def place(x, d, h):                       # d: depth from the rail centre, h: height above its lower edge
        return (x, y + d * math.cos(a) - (h - prof / 2) * math.sin(a), z + (h - prof / 2) * math.cos(a) + d * math.sin(a))
    rings = []
    for i in range(n + 1):
        t = -1 + 2 * i / n
        x = t * w / 2
        top = prof + bow * (1 - t * t)
        e = c if i in (0, n) else 0           # end grain is slightly smaller
        t2 = thick / 2
        rings.append([place(x, -t2, c + e), place(x, -t2, top - c - e), place(x, -t2 + c, top - e), place(x, t2 - c, top - e),
                      place(x, t2, top - c - e), place(x, t2, c + e), place(x, t2 - c, e), place(x, -t2 + c, e)])
    k.loft(rings, col, shade, 0)


def park_bench(name, timber="timber", iron="iron_green", seed=3):
    """Slatted park bench with cast frames. 1.86 wide, 0.70 deep, 1.03 high. Sits facing -Y.
    The seat is low (0.33) because the cartoon people have short legs: at the scene scale of 1.25 their feet reach the ground."""
    k = Kit(seed)
    W = 1.80
    for y, z, rx, sh in [(-.262, .298, 12, 5.6), (-.110, .310, 0, 4.7), (.042, .304, -4, 5.4)]:       # deep seat slats
        k.box((0, y, z), (W, .128, .052), timber, sh, rot=(rx, 0, 0), bevel=.014, jitter=.3)
    rail(k, W, .138, .168, .540, -17, .046, timber, 4.8, n=2)
    rail(k, W, .138, .220, .712, -17, .046, timber, 5.5, n=2)
    rail(k, W + .03, .134, .270, .884, -17, .054, timber, 5.0, bow=.055, n=6)
    for s in (-1, 1):
        x = s * .775
        f = dict(sides=6, jitter=.25)
        k.tube([(x, -.318, .03), (x, -.268, .16), (x, -.285, .290), (x, -.335, .47), (x, -.262, .592), (x, -.05, .606), (x, .185, .575)],
               [(.050, .040), (.042, .034), (.044, .036), (.038, .030), (.038, .032), (.038, .026), (.034, .024)], iron, 4.4, **f)       # front leg flowing into the arm
        k.tube([(x, .305, .03), (x, .205, .18), (x, .140, .310), (x, .208, .65), (x, .318, 1.02)],
               [(.050, .040), (.042, .034), (.046, .040), (.040, .030), (.030, .022)], iron, 4.4, **f)                                   # back leg and upright
        k.box((x, -.06, .261), (.062, .44, .050), iron, 4.0, bevel=.012)                                                                 # seat bearer
        k.tube([(x, -.268, .10), (x, -.02, .165), (x, .222, .10)], [.024, .028, .024], iron, 3.8, sides=5, jitter=.2, caps=(False, False))
        k.box((x, -.075, .642), (.100, .400, .036), timber, 5.8, bevel=.012)                                                             # arm rest
        for y in (-.322, .308):
            k.box((x, y, .022), (.135, .130, .044), iron, 3.6, bevel=.014, taper=(.78, .78))
    k.tube([(-.775, -.02, .165), (.775, -.02, .165)], [.022, .022], iron, 3.8, sides=5, jitter=.2, caps=(False, False))
    k.box((0, .236, .902), (.230, .014, .070), "brass", 4.6, rot=(-17, 0, 0), bevel=.006, jitter=0)                                      # dedication plate
    return k.finish(name)

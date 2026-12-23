"""Dogs for the park: soft sculpted bodies that match the people, a four-legged rig and planted-foot gaits.

Faces -Y. Shoulder height about 0.36 m at size 1. In every gait a paw on the ground moves back at exactly the walking
speed, so it does not slide when Unity moves the dog at that speed (see SPEEDS).
"""
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector, Matrix, Quaternion
import ecokit, people
from people import Extras, hexrgb, flat_paint, fbm, raster, dilate
from sdf import Clay

TEX = 512
FPS = 30
# joints (y, z) in the side view; x is the half width
F = dict(x=.070, S=(-.150, .300), E=(-.100, .197), W=(-.148, .085), P=(-.183, .022))      # front: shoulder, elbow, wrist, paw
H = dict(x=.066, S=(.155, .305), E=(.103, .205), W=(.190, .105), P=(.153, .022))         # hind: hip, knee, hock, paw
GAITS = {                                      # cycle in frames, ground contact share, half stride, paw lift, bob, phases LH LF RH RF
    "Walk": dict(n=20, duty=.62, A=.095, lift=.045, bob=.006, drop=.010, ph=(0, .25, .5, .75)),
    "Trot": dict(n=12, duty=.50, A=.105, lift=.060, bob=.013, drop=.012, ph=(0, .5, .5, 0)),
}
SPEEDS = {k: 2 * g["A"] / (g["duty"] * g["n"] / FPS) for k, g in GAITS.items()}


# ------------------------------------------------------------------ body

def sculpt(look):
    c = Clay((-.20, -.62, -.01), (.20, .46, .78), .0085)
    slim = look.get("slim", 1.0)
    c.add(c.ellipsoid((0, -.110, .325), (.098 * slim, .135, .108)), .001)                           # chest
    c.add(c.ellipsoid((0, .100, .335), (.084 * slim, .150, .086)), .05)                             # belly and rump
    c.add(c.ellipsoid((0, .165, .335), (.086 * slim, .080, .085)), .03)
    c.add(c.lock([(0, -.175, .365), (0, -.255, .440), (0, -.300, .490)], [.082, .068, .070]), .03)  # neck
    c.add(c.ellipsoid((0, -.330, .535), (.112, .108, .100)), .03)                                   # skull
    m = look.get("muzzle", 1.0)
    c.add(c.lock([(0, -.390, .505), (0, -.390 - .085 * m, .492)], [.066, .046]), .025)              # muzzle
    for s in (-1, 1):
        c.add(c.ellipsoid((s * .052, -.385, .500), (.045, .045, .040)), .02)                        # cheeks
        c.add(c.lock([(s * .058, -.140, .335), (s * F["x"], *F["E"])], [.062, .036]), .025)         # front leg
        c.add(c.lock([(s * F["x"], *F["E"]), (s * F["x"], *F["W"]), (s * F["x"], F["P"][0] + .012, .040)], [.036, .029, .032]), .010)
        c.add(c.ellipsoid((s * F["x"], F["P"][0], .026), (.036, .050, .029)), .012)
        c.add(c.lock([(s * .052, .150, .330), (s * .064, H["E"][0] + .012, H["E"][1] + .012)], [.082, .050]), .025)    # thigh
        c.add(c.lock([(s * H["x"], *H["E"]), (s * H["x"], *H["W"])], [.043, .026]), .012)
        c.add(c.lock([(s * H["x"], *H["W"]), (s * H["x"], H["P"][0] + .010, .038)], [.026, .029]), .010)
        c.add(c.ellipsoid((s * H["x"], H["P"][0] - .004, .026), (.035, .048, .028)), .012)
        for leg in (F, H):                                                                          # toes
            for t in (-.017, .017):
                c.add(c.ellipsoid((s * leg["x"] + t, leg["P"][0] - .034, .022), (.016, .020, .019)), .005)
    c.cut(c.p[..., 2] - .002, .004)
    return c


TAIL = {"plume": [(0, .235, .375), (0, .300, .420), (0, .345, .490), (0, .345, .565)], "curl": [(0, .235, .380), (0, .285, .440), (0, .285, .510), (0, .235, .545)], "short": [(0, .235, .378), (0, .272, .415), (0, .295, .455), (0, .308, .490)]}


def coat(look):
    """Paint from position: main coat, light underside, socks, blaze, saddle and patches."""
    base, light = hexrgb(look["coat"]), hexrgb(look["light"])
    dark = hexrgb(look.get("dark", look["coat"]))
    def soft(v, a, b): return np.clip((v - a) / (b - a), 0, 1)
    def f(p, n):
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        wob = .012 * fbm(p, 30)
        under = soft(-n[..., 2], .25, .65) * soft(z, .17, .20) * soft(.52 - z, 0, .06)
        chest = soft(-y + wob, .205, .235) * soft(.52 - z + wob, 0, .07) * soft(.105 - np.abs(x) + wob, 0, .02) * (z > .22)
        socks = soft(look.get("socks", .10) - z + wob, 0, .012)
        muzzle = soft(.098 - np.sqrt(x ** 2 * .8 + ((y + .465) * .85) ** 2 + ((z - .478) * 1.15) ** 2) + wob * .6, 0, .016)
        blaze = soft(.026 - np.abs(x) + wob * .5, 0, .010) * (z > .50) * soft(-y, .33, .36) if look.get("blaze") else 0 * x
        l = np.clip(under + chest + socks + muzzle + blaze, 0, 1)[..., None]
        col = np.broadcast_to(base, p.shape)
        if look.get("saddle"):
            sd = (soft(z + wob * 1.5, .345, .365) * soft(y, -.20, -.17))[..., None]; col = col * (1 - sd) + dark * sd
        if look.get("patches"):
            sp = soft(np.sin(x * 19 + 1.1) + np.sin(y * 15 + 2.0) + np.sin(z * 17 + x * 6), .75, .95)[..., None]
            col = col * (1 - sp) + dark * sp
            eye = soft(.062 - np.sqrt((x - .055) ** 2 + (y + .40) ** 2 + (z - .565) ** 2) + wob, 0, .012)[..., None]; col = col * (1 - eye) + dark * eye
            l = l * (1 - np.maximum(sp, eye) * .9)
        col = col * (1 - l) + light * l
        fur = 1 + .045 * fbm(p * np.array([1, .45, 1]), 95) + .06 * n[..., 2]
        return np.clip(col * fur[..., None], 0, 1)
    return f


BONES = {}      # name: (head, tail, parent)


def bones(look):
    B = {"Root": ((0, 0, 0), (0, .10, 0), None), "Body": ((0, .130, .345), (0, .030, .350), "Root"), "Chest": ((0, -.010, .350), (0, -.160, .360), "Body"),
         "Neck": ((0, -.185, .375), (0, -.290, .490), "Chest"), "Head": ((0, -.290, .490), (0, -.440, .510), "Neck")}
    t = TAIL[look["tail"]]
    for i in range(3): B["Tail%d" % (i + 1)] = (t[i], t[i + 1], "Body" if i == 0 else "Tail%d" % i)
    for side, s in (("L", 1), ("R", -1)):
        for tag, leg, par in (("F", F, "Chest"), ("H", H, "Body")):
            q = lambda k: (s * leg["x"], *leg[k])
            B[tag + side + "_Upper"] = (q("S"), q("E"), par); B[tag + side + "_Lower"] = (q("E"), q("W"), tag + side + "_Upper"); B[tag + side + "_Paw"] = (q("W"), q("P"), tag + side + "_Lower")
        B["Ear" + side] = ((s * .070, -.300, .600), (s * .150, -.300, .560), "Head")
    return B


def weights(co):
    """Blend by distance to the bones, legs only on their own side and below the body."""
    x, z = co.x, co.z
    out = {}
    for n, (a, b, par) in BONES.items():
        if n == "Root" or n.startswith("Ear"): continue
        leg = n[0] in "FH" and "_" in n
        if leg and (n[1] == "L") != (x > 0): continue
        a, b = Vector(a), Vector(b)
        if n == "Body": a, b = Vector((0, .215, .345)), Vector((0, .02, .345))
        if n == "Chest": a, b = Vector((0, -.02, .345)), Vector((0, -.165, .350))
        t = max(0, min(1, (co - a).dot(b - a) / (b - a).length_squared))
        d = (co - a - (b - a) * t).length
        if n in ("Body", "Chest"): d = max(.004, d - .062)
        if n in ("Neck", "Head"): d = max(.004, d - .045)
        if n == "Head" and co.y > -.24: d += .1
        if leg and n.endswith("Upper"): d += max(0, z - .285) * .9
        if leg and n.endswith("Lower"): d += max(0, z - .225) * 3
        if n.startswith("Tail"): d += max(0, .245 - co.y) * 4
        out[n] = 1 / (d + .004) ** 5
    top = sorted(out.items(), key=lambda k: -k[1])[:4]
    s = sum(v for _, v in top)
    return {k: v / s for k, v in top}


def ear(x, look, s):
    p = coat(look) if look.get("ear_coat") else flat_paint(look.get("dark", look["coat"]), .05)
    kind = look["ears"]
    c = Clay((-.22, -.44, .38), (.22, -.18, .80), .0085)
    if kind == "floppy":
        c.add(c.lock([(s * .072, -.300, .605), (s * .118, -.305, .600), (s * .142, -.315, .530), (s * .138, -.322, .462)], [.026, .034, .042, .030], flat=((1, 0, .25), .45)), .01)
    elif kind == "pointed":
        c.add(c.lock([(s * .060, -.305, .595), (s * .082, -.300, .660), (s * .100, -.296, .728)], [.044, .032, .007], flat=((0, 1, 0), .45)), .01)
    else:                                                                    # half-folded
        c.add(c.lock([(s * .062, -.300, .595), (s * .096, -.300, .655), (s * .128, -.328, .640), (s * .142, -.352, .600)], [.036, .034, .028, .010], flat=((0, 1, .3), .5)), .01)
    def w(co):
        t = max(0, min(1, (abs(co.x) - .070) / .030)) if kind != "pointed" else max(0, min(1, (co.z - .605) / .04))
        return {"Head": 1 - t, "EarL" if s > 0 else "EarR": t}
    x.clay("ear%d" % s, c, p, ratio=.30, weight=w)


def build(name, look, folder):
    global BONES
    BONES = bones(look)
    for n in (name, name + "_LOD1", name + "_Rig"):
        if n in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
    x = Extras()
    x.clay("body", sculpt(look), coat(look), ratio=look.get("ratio", .20), weight=weights)
    for s in (-1, 1): ear(x, look, s)
    t = TAIL[look["tail"]]
    c = Clay((-.09, .18, .32), (.09, .43, .64), .0085)
    c.add(c.lock([(0, .205, .355)] + t, {"plume": [.030, .032, .042, .040, .012], "curl": [.030, .032, .036, .034, .020], "short": [.028, .028, .024, .018, .010]}[look["tail"]]), .01)
    tip, base = hexrgb(look["light"]), coat(look)
    def tail_paint(p, n):
        k = np.clip((p[..., 2] - .505) / .02, 0, 1)[..., None]
        return base(p * np.array([1, 1, 0]) + np.array([0, 0, .40]), np.abs(n)) * (1 - k) + tip * k if look["tail"] != "short" else base(p * np.array([1, 1, 0]) + np.array([0, 0, .40]), np.abs(n))
    def tail_w(co):
        out = {}
        for i in range(3):
            a, b = Vector(t[i]), Vector(t[i + 1]); q = max(0, min(1, (co - a).dot(b - a) / (b - a).length_squared)); out["Tail%d" % (i + 1)] = 1 / ((co - a - (b - a) * q).length + .01) ** 4
        if co.y < .245: out["Body"] = 1e6 * (.245 - co.y)
        s = sum(out.values()); return {k: v / s for k, v in out.items()}
    x.clay("tail", c, tail_paint, ratio=.28, weight=tail_w)
    # face: tall oval eyes like the people, nose, brow dots, a small smile
    m = look.get("muzzle", 1.0); ny = -.390 - .085 * m - .044
    def ball(nm, c0, r, col, seg=10):
        k = ecokit.Kit(1); t2 = bmesh.new(); bmesh.ops.create_uvsphere(t2, u_segments=seg, v_segments=max(5, seg // 2 + 1), radius=1)
        v = [(c0[0] + p.co.x * r[0], c0[1] + p.co.y * r[1], c0[2] + p.co.z * r[2]) for p in t2.verts]; f = [[q.index for q in g.verts] for g in t2.faces]; t2.free(); k.bm.free()
        x.add(nm, v, f, flat_paint(col, 0), "Head")
    for s in (-1, 1):
        ball("eye%d" % s, (s * .050, -.420, .560), (.0145, .011, .023), "17181C")
        ball("glint%d" % s, (s * .050 - .004, -.4305, .568), (.0042, .003, .0055), "FFFFFF", 6)
        ball("brow%d" % s, (s * .049, -.404, .594), (.014, .008, .0055), look.get("brow", look["light"]), 8)
    ball("nose", (0, ny + .004, .508), (.021, .015, .016), "1E1B1C")
    x.tube("mouth", [(-.030, ny + .032, .464), (-.013, ny + .014, .458), (0, ny + .007, .470), (.013, ny + .014, .458), (.030, ny + .032, .464)], [.0035] * 5, flat_paint("3A2524", 0), weight="Head", sides=5)
    # collar with a ring for the leash
    a, b = Vector((0, -.185, .375)), Vector((0, -.290, .490)); d = (b - a).normalized(); mid = a.lerp(b, .47); u = Vector((1, 0, 0)); v = d.cross(u)
    x.tube("collar", [tuple(mid + u * math.cos(q) * .0705 + v * math.sin(q) * .0705) for q in [2 * math.pi * i / 18 for i in range(18)]], [(.015, .008)] * 18, flat_paint(look["collar"], .02), weight="Neck", sides=6, closed=True)
    tag = mid + v * (.080 if v.y < 0 else -.080)
    ball("tag", tuple(tag + Vector((0, -.004, -.014))), (.013, .004, .015), "E2B24A", 8)

    # texture
    folder_t = os.path.join(folder, "Textures"); os.makedirs(folder_t, exist_ok=True)
    old = people.N; people.N = TEX
    try:
        people.unwrap([o for o, _, _ in x.obs], (.01, .01, .99, .99))
        img, tg = np.zeros((TEX, TEX, 3)), np.full((TEX, TEX), -1)
        for o, paint, _ in x.obs:
            me = o.data; me.calc_loop_triangles()
            uv = np.array([[me.uv_layers.active.data[l].uv[:] for l in q.loops] for q in me.loop_triangles])
            at = np.array([[list(me.vertices[w].co) + list(me.vertices[w].normal) for w in q.vertices] for q in me.loop_triangles])
            buf, t3 = np.zeros((TEX, TEX, 6)), np.full((TEX, TEX), -1)
            raster(uv, at, TEX, buf, t3, [0] * len(uv)); mk = t3 >= 0
            nn = buf[..., 3:] / (np.linalg.norm(buf[..., 3:], axis=-1, keepdims=True) + 1e-9)
            img[mk] = paint(buf[..., :3], nn)[mk]; tg[mk] = 0
        dilate(img, tg, 8)
        people.save_png(name + "_Diffuse", img, os.path.join(folder_t, "T_%s_Diffuse.png" % name))
    finally:
        people.N = old

    # rig
    ad = bpy.data.armatures.new(name + "_Rig"); arm = bpy.data.objects.new(name + "_Rig", ad); bpy.context.scene.collection.objects.link(arm)
    size = look.get("size", 1.0)
    bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode="EDIT")
    all_b = dict(BONES); nape = mid - (tag - mid) * .95; all_b["Leash"] = (tuple(nape), tuple(nape + Vector((0, 0, .04))), "Neck")      # leash clips on behind the head
    for side, sx in (("L", 1), ("R", -1)):                                  # ground contact points, used to measure the gait
        for tag2, leg in (("F", F), ("H", H)):
            q = (sx * leg["x"], *leg["P"]); all_b[tag2 + side + "_Toe"] = (q, (q[0], q[1] - .03, q[2]), tag2 + side + "_Paw")
    for n, (p, q, par) in all_b.items():
        e = ad.edit_bones.new(n); e.head, e.tail = Vector(p) * size, Vector(q) * size
        if par: e.parent = ad.edit_bones[par]
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    for o, _, _ in x.obs: o.select_set(True)
    ob = x.obs[0][0]; bpy.context.view_layer.objects.active = ob; bpy.ops.object.join(); ob.name = name
    for w in ob.data.vertices: w.co = w.co * size
    people.limit_weights(ob)
    ob.data.materials.clear(); ob.data.materials.append(material(name))
    ob.parent = arm
    far = ob.copy(); far.data = ob.data.copy(); far.name = name + "_LOD1"; bpy.context.scene.collection.objects.link(far)      # light version for distance
    m = far.modifiers.new("d", "DECIMATE"); m.ratio = .24
    people.apply_mods(far); people.limit_weights(far); far.hide_render = True
    for o in (ob, far): o.modifiers.new("Armature", "ARMATURE").object = arm
    return ob, arm


def export(name, folder):
    """One FBX per dog with all its clips. The rig gets a common name so every dog has the same bone paths."""
    ob, arm = bpy.data.objects[name], bpy.data.objects[name + "_Rig"]
    keep, arm.name, arm.data.name, loc = arm.name, "DogRig", "DogRig", arm.location.copy()
    arm.location = (0, 0, 0); bpy.context.scene.render.fps = FPS
    try:
        far = bpy.data.objects[name + "_LOD1"]; far.hide_render = False; ob.name = name + "_LOD0"
        return ecokit.export([arm, ob, far], os.path.join(folder, name + ".fbx"), armature=True, animations=True)
    finally:
        ob.name = name; far.hide_render = True; arm.name, arm.location = keep, loc


def material(name):
    m = bpy.data.materials.get("M_" + name)
    if m: bpy.data.materials.remove(m)
    m = bpy.data.materials.new("M_" + name); m.use_nodes = True; nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"); b.inputs["Roughness"].default_value = .75
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images[name + "_Diffuse"]; nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    return m


# ------------------------------------------------------------------ animation

def ang(a, b):
    """Direction of a side-view segment."""
    return math.atan2(b[1] - a[1], b[0] - a[0])


def two_bone(s, w, l1, l2, bend):
    d = math.hypot(w[0] - s[0], w[1] - s[1]); reach = (l1 + l2) * .998
    over = max(0, d - reach); d = min(d, reach)
    base = ang(s, w); k = math.acos(max(-1, min(1, (l1 * l1 + d * d - l2 * l2) / (2 * l1 * d))))
    a1 = base + bend * k
    e = (s[0] + l1 * math.cos(a1), s[1] + l1 * math.sin(a1))
    return a1, ang(e, w), over


def leg_pose(leg, front, dy, dz, roll, root):
    """Bone turns (about the side axis) that put the paw at rest + (dy, dz). roll tips the paw over its toes."""
    S, E, W, P0 = leg["S"], leg["E"], leg["W"], leg["P"]
    l1, l2 = math.hypot(E[0] - S[0], E[1] - S[1]), math.hypot(W[0] - E[0], W[1] - E[1])
    toe = (P0[0] - .030, .010)                                    # the paw rolls around its toes
    ox, oz = W[0] - toe[0], W[1] - toe[1]; c, s = math.cos(roll), math.sin(roll)
    wrist = (toe[0] + dy + ox * c - oz * s, toe[1] + dz + ox * s + oz * c)
    a1, a2, over = two_bone((S[0] + root[0], S[1] + root[1]), wrist, l1, l2, 1 if front else -1)
    return a1 - ang(S, E), a2 - ang(E, W), roll, over


def smooth(t): return t * t * (3 - 2 * t)


def gait_foot(p, g):
    """Paw path in the body frame: straight back at constant speed on the ground, an arc forward in the air."""
    A, d = g["A"], g["duty"]
    if p < d:
        t = p / d
        return -A + 2 * A * t, 0.0, math.radians(42) * smooth(max(0, (t - .55) / .45)) - math.radians(8) * (1 - min(1, t / .18))
    t = (p - d) / (1 - d)
    roll = math.radians(42) * (1 - smooth(min(1, t / .6))) + math.radians(34) * math.sin(math.pi * min(1, t * 1.15)) - math.radians(8) * smooth(max(0, (t - .7) / .3))
    return A - 2 * A * smooth(t), g["lift"] * math.sin(math.pi * t) ** .9, roll


def key_pose(arm, frame, turns, body=(0, 0, 0)):
    """turns: bone -> (x, y, z) rotation in degrees about the armature axes, on top of its parent."""
    for pb in arm.pose.bones:
        rx, ry, rz = turns.get(pb.name, (0, 0, 0))
        R = pb.bone.matrix_local.to_3x3()
        q = Quaternion((0, 0, 1), math.radians(rz)) @ Quaternion((0, 1, 0), math.radians(ry)) @ Quaternion((1, 0, 0), math.radians(rx))
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (R.inverted() @ q.to_matrix() @ R).to_quaternion()
        pb.keyframe_insert("rotation_quaternion", frame=frame, group=pb.name)
        if pb.name == "Body":
            pb.location = R.inverted() @ Vector(body); pb.keyframe_insert("location", frame=frame, group=pb.name)


def turn(p, a):
    c, q = math.cos(a), math.sin(a)
    return p[0] * c - p[1] * q, p[0] * q + p[1] * c


def legs(turns, targets, body=(0, 0)):
    """Solve every leg so its paw sits at rest + (dy, dz), wherever the body and chest have moved to.
    targets: name -> (dy, dz, roll). Returns the largest distance a leg fell short, in metres."""
    worst = 0
    pb, pc = (.130, .345), (-.010, .350)                              # pivots of Body and Chest
    tb = math.radians(turns.get("Body", (0, 0, 0))[0]); tc = tb + math.radians(turns.get("Chest", (0, 0, 0))[0])
    c = turn((pc[0] - pb[0], pc[1] - pb[1]), tb); c = (pb[0] + body[0] + c[0], pb[1] + body[1] + c[1])
    wrap = lambda a: math.degrees((a + math.pi) % (2 * math.pi) - math.pi)
    for n, (dy, dz, roll) in targets.items():
        front = n[0] == "F"; leg = F if front else H; S = leg["S"]
        if front: q = turn((S[0] - pc[0], S[1] - pc[1]), tc); now, par = (c[0] + q[0], c[1] + q[1]), tc
        else: q = turn((S[0] - pb[0], S[1] - pb[1]), tb); now, par = (pb[0] + body[0] + q[0], pb[1] + body[1] + q[1]), tb
        t1, t2, t3, over = leg_pose(leg, front, dy, dz, roll, (now[0] - S[0], now[1] - S[1]))
        # side-view angles grow from +Y to +Z, which is a positive turn about +X; each bone is relative to its parent
        turns[n + "_Upper"] = (wrap(t1 - par), 0, 0); turns[n + "_Lower"] = (wrap(t2 - t1), 0, 0); turns[n + "_Paw"] = (wrap(t3 - t2), 0, 0)
        worst = max(worst, over)
    return worst


def animate(arm, size=1.0):
    """Walk, Trot, Idle, Sniff and Sit, all looping."""
    arm.animation_data_create(); report = {}
    def action(name):
        old = bpy.data.actions.get(name)
        if old: bpy.data.actions.remove(old)
        a = bpy.data.actions.new(name); a.use_fake_user = True; arm.animation_data.action = a
        return a
    tau = 2 * math.pi
    for name, g in GAITS.items():
        action(name); n = g["n"]; worst = 0
        for f in range(n + 1):
            u = f / n
            beat = 2 * u
            bz = -g["drop"] + g["bob"] * math.cos(tau * (beat - .30))
            T = {}
            tr = name == "Trot"
            sway = math.sin(tau * u)
            T["Body"] = (0, 0, 2.2 * sway); T["Chest"] = (0, 0, -4.0 * sway)
            T["Neck"] = ((3 if tr else 5) * math.sin(tau * (beat - .1)) - 2, 0, 1.8 * sway); T["Head"] = (-(2 if tr else 4) * math.sin(tau * (beat - .1)) + 1, 0, 1.0 * sway)
            for i in range(3): T["Tail%d" % (i + 1)] = (3 * math.sin(tau * beat - i * .7), 0, (15 + 5 * i) * math.sin(tau * u * (1 if tr else 2) - i * .75))
            for s, e in ((1, "EarL"), (-1, "EarR")): T[e] = (0, s * (9 if tr else 4) * math.sin(tau * (beat - .45)), 0)
            tg = {}
            for leg, ph in zip(("HL", "FL", "HR", "FR"), g["ph"]): tg[leg] = gait_foot((u + ph) % 1, g)
            worst = max(worst, legs(T, tg, (0, bz)))
            key_pose(arm, f, T, (0, 0, bz * size))
        report[name] = round(worst * 1000, 1)
    still = {k: (0, 0, 0) for k in ("HL", "FL", "HR", "FR")}
    action("Idle"); n = 96
    for f in range(0, n + 1, 2):
        u = f / n; br = math.sin(tau * u * 3); T = {}
        T["Neck"] = (br * .8 + 5 * math.sin(tau * u), 0, 14 * math.sin(tau * u)); T["Head"] = (-4 * math.sin(tau * u), 7 * math.sin(tau * u + .4), 10 * math.sin(tau * u + .2)); T["Chest"] = (br * .7, 0, 0)
        for i in range(3): T["Tail%d" % (i + 1)] = (0, 0, (17 + 5 * i) * math.sin(tau * u * 8 - i * .7) * (.65 + .35 * math.sin(tau * u)))
        T["EarL"] = (0, 4 * max(0, math.sin(tau * u * 2)), 0); T["EarR"] = (0, -4 * max(0, math.sin(tau * u * 2 + 1)), 0)
        bz = -.004 + .0025 * br; legs(T, still, (0, bz)); key_pose(arm, f, T, (0, 0, bz * size))
    action("Sniff"); n = 80
    for f in range(0, n + 1, 2):
        u = f / n; T = {}; q = math.sin(tau * u * 10)
        T["Chest"] = (7, 0, 0); T["Neck"] = (84 + 3 * math.sin(tau * u * 2), 0, 15 * math.sin(tau * u)); T["Head"] = (-27 + 2.2 * q, 0, 9 * math.sin(tau * u + .5))
        for i in range(3): T["Tail%d" % (i + 1)] = (6, 0, (20 + 6 * i) * math.sin(tau * u * 5 - i * .7))
        T["EarL"] = (12, 0, 0); T["EarR"] = (12, 0, 0)
        report["Sniff"] = round(1000 * legs(T, still, (0, -.018)), 1)
        key_pose(arm, f, T, (0, 0, -.018 * size))
    action("Sit"); n = 96
    for f in range(0, n + 1, 2):
        u = f / n; br = math.sin(tau * u * 3); T = {}
        T["Body"] = (-34, 0, 0); T["Chest"] = (-8 + br * .6, 0, 0); T["Neck"] = (22 + 3 * math.sin(tau * u), 0, 16 * math.sin(tau * u)); T["Head"] = (18 - 3 * math.sin(tau * u), 6 * math.sin(tau * u + .5), 9 * math.sin(tau * u + .3))
        off = (.030, -.172)
        report["Sit"] = round(1000 * legs(T, {"FL": (.045, 0, 0), "FR": (.045, 0, 0), "HL": (-.055, 0, 0), "HR": (-.055, 0, 0)}, off), 1)
        for i in range(3): T["Tail%d" % (i + 1)] = (26 if i == 0 else 8, 0, (16 + 5 * i) * math.sin(tau * u * 6 - i * .7))
        key_pose(arm, f, T, (0, off[0] * size, off[1] * size))
    for a in bpy.data.actions: a.use_cyclic = True
    return report


LOOKS = {
    "Dog_Honey": dict(coat="D9A05A", light="F4DDB4", dark="B87A3A", ears="floppy", tail="plume", collar="D8362F", socks=.05, size=1.12),
    "Dog_Patch": dict(coat="F3EDE2", light="FFFDF7", dark="8A5230", patches=True, ears="folded", tail="short", collar="1FA79B", muzzle=.8, socks=.06, brow="8A5230", size=.90),
    "Dog_Shadow": dict(coat="3A3A42", light="F2EEE6", dark="25252B", saddle=True, blaze=True, ears="pointed", tail="curl", collar="F2B61E", socks=.115, muzzle=1.1, slim=.95, size=1.02),
}

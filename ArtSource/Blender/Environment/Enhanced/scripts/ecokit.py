"""Shared modelling kit for the EcoClean environment upgrade.

Faceted low-poly parts, one shared palette texture (128 colour families x 8 shades) and FBX export.
Blender: Z up, models face -Y. In Unity that becomes Y up, facing +Z.
"""
import bpy, bmesh, math, os, random, colorsys, io, contextlib
from mathutils import Vector, Matrix, Euler, noise

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
ART = os.path.join(ROOT, "ArtSource", "Blender", "Environment", "Enhanced")
UNITY = os.path.join(ROOT, "Assets", "EnvironmentEnhanced")
PALETTE_PNG = os.path.join(UNITY, "Shared", "Textures", "T_Env_Palette.png")

# Append only: a colour's position is baked into every exported UV.
FAMILIES = [
    # nature
    ("leaf_oak", "6B9E2A"), ("leaf_lime", "8FB534"), ("leaf_deep", "3C7A20"), ("leaf_blue", "2F7A4A"),
    ("bark", "6E4A34"), ("bark_red", "8A5740"), ("bark_pale", "D9D2C0"), ("grass", "4F8C1E"),
    ("soil", "5A3A22"), ("stone", "A7A498"), ("stone_warm", "C6B99C"), ("stone_dark", "6D6E70"),
    ("sand", "E3B75A"), ("path", "CDA66B"), ("water", "3AA8D8"), ("foam", "EAF6F8"),
    # built
    ("timber", "8E6040"), ("timber_light", "BE9364"), ("timber_dark", "553625"), ("timber_grey", "B9B2A4"),
    ("iron", "2B3238"), ("iron_green", "1F4F3E"), ("steel", "8E9AA3"), ("brass", "D9A441"),
    ("white", "F1EEE2"), ("cream", "EFE0B8"), ("black", "1C1E22"), ("concrete", "BDB8AC"),
    ("brick", "B5533A"), ("roof_red", "C23B2E"), ("glass", "7FC4DE"), ("rubber", "26282B"),
    # signal and brand colours
    ("bin_blue", "1F7FD1"), ("bin_yellow", "F2B61E"), ("bin_green", "3FA447"), ("red", "D8362F"),
    ("orange", "F08A24"), ("yellow", "F7CF3A"), ("teal", "1FA79B"), ("purple", "7E57B5"),
    ("pink", "EC7FA6"), ("navy", "24406E"), ("sky", "5FB4E8"), ("mint", "8FD3A8"),
    # people
    ("skin_1", "F2BBA6"), ("skin_2", "DDA085"), ("skin_3", "B87C60"), ("skin_4", "86563F"), ("skin_5", "5C3B2D"),
    ("blush", "E98F7C"), ("hair_black", "2A2422"), ("hair_brown", "5C3620"), ("hair_auburn", "84452F"),
    ("hair_blond", "DDB256"), ("hair_grey", "B7B4AE"), ("denim", "3F6596"), ("khaki", "B59B6A"),
    ("cloth_red", "C9483C"), ("cloth_mustard", "E0A52E"), ("cloth_green", "4F8F5B"), ("cloth_teal", "2F8C8C"),
    ("cloth_plum", "7B4468"), ("cloth_coral", "EF7F61"), ("cloth_grey", "8C9299"), ("cloth_charcoal", "3B4048"),
    ("leather", "7B4A2A"),
]
IDX = {n: i for i, (n, _) in enumerate(FAMILIES)}
VALUE = [0.46, 0.60, 0.74, 0.88, 1.0, 1.10, 1.20, 1.30]


def shade_rgb(hexa, s):
    r, g, b = (int(hexa[i:i + 2], 16) / 255 for i in (0, 2, 4))
    h, sat, v = colorsys.rgb_to_hsv(r, g, b)
    t = s - 4
    if 0.12 < h < 0.45:                      # greens: warmer in light, cooler in shade
        h -= 0.012 * t if t > 0 else 0.008 * t
    v2 = v * VALUE[s]
    if v2 > 1:                               # out of range: lighten by losing saturation
        sat /= v2; v2 = 1
    return colorsys.hsv_to_rgb(h % 1, min(1, sat), v2)


def write_palette():
    """256 x 256 px, 32 x 32 cells of 8 px. Family f, shade s -> column (f % 4) * 8 + s, row f // 4."""
    n = 256
    px = [0.5, 0.5, 0.5, 1.0] * (n * n)
    for f, (_, hexa) in enumerate(FAMILIES):
        for s in range(8):
            r, g, b = shade_rgb(hexa, s)
            cx, cy = ((f % 4) * 8 + s) * 8, (f // 4) * 8
            for y in range(cy, cy + 8):
                for x in range(cx, cx + 8):
                    i = (y * n + x) * 4
                    px[i:i + 4] = (r, g, b, 1.0)
    img = bpy.data.images.get("T_Env_Palette") or bpy.data.images.new("T_Env_Palette", n, n)
    img.pixels[:] = px
    os.makedirs(os.path.dirname(PALETTE_PNG), exist_ok=True)
    img.filepath_raw = PALETTE_PNG
    img.file_format = "PNG"
    img.save()
    return img


def cell_uv(name, s):
    f = IDX[name]
    s = max(0, min(7, int(round(s))))
    return (((f % 4) * 8 + s + 0.5) / 32, (f // 4 + 0.5) / 32)


def palette_material():
    m = bpy.data.materials.get("M_Env_Palette")
    if m:
        return m
    img = bpy.data.images.get("T_Env_Palette") or bpy.data.images.load(PALETTE_PNG)
    m = bpy.data.materials.new("M_Env_Palette")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9
    return m


class Kit:
    """Collects coloured parts into one mesh. Every part takes a palette family, a shade (0-7) and a jitter."""

    def __init__(self, seed=1):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.dl = self.bm.verts.layers.deform.verify()
        self.rng = random.Random(seed)
        self.groups = []
        self.M = Matrix.Identity(4)          # current part transform

    # ---- colour and weights
    def paint(self, face, col, shade=4, jitter=0.0):
        u, v = cell_uv(col, shade + self.rng.uniform(-jitter, jitter))
        for l in face.loops:
            l[self.uv].uv = (u, v)

    def weigh(self, vert, w, co=None):
        if w is None:
            return
        if callable(w):
            w = w(co if co is not None else vert.co)
        if isinstance(w, str):
            w = {w: 1.0}
        tot = sum(w.values()) or 1
        for g, x in w.items():
            if x <= 1e-4:
                continue
            if g not in self.groups:
                self.groups.append(g)
            vert[self.dl][self.groups.index(g)] = x / tot

    # ---- raw geometry
    smooth = False                           # faces and hands use soft normals, everything else is faceted

    def add(self, pts, faces, col, shade=4, jitter=0.0, w=None, M=None):
        T = self.M @ M if M is not None else self.M
        flip = T.determinant() < 0
        vs = []
        for p in pts:
            co = T @ Vector(p)
            v = self.bm.verts.new(co)
            self.weigh(v, w, co)
            vs.append(v)
        out = []
        for i, f in enumerate(faces):
            idx = [k for n, k in enumerate(f) if k not in f[:n]]
            if len(idx) < 3:
                continue
            if flip:
                idx = idx[::-1]
            try:
                face = self.bm.faces.new([vs[k] for k in idx])
            except ValueError:                   # back side of a thin part: needs its own corners
                back = [self.bm.verts.new(vs[k].co) for k in idx]
                for v in back: self.weigh(v, w)
                face = self.bm.faces.new(back)
            c, s = (col(face, i) if callable(col) else (col, shade))
            face.normal_update()
            self.paint(face, c, s, jitter)
            face.smooth = self.smooth
            out.append(face)
        return out

    def add_bm(self, tmp, col, shade=4, jitter=0.0, w=None, M=None):
        tmp.verts.index_update()
        pts = [v.co.copy() for v in tmp.verts]
        faces = [[v.index for v in f.verts] for f in tmp.faces]
        tmp.free()
        return self.add(pts, faces, col, shade, jitter, w, M)

    # ---- parts
    def box(self, c, size, col, shade=4, rot=(0, 0, 0), bevel=0.0, jitter=0.25, taper=(1, 1), w=None):
        """taper scales the top face in x and y."""
        t = bmesh.new()
        bmesh.ops.create_cube(t, size=1)
        for v in t.verts:
            if v.co.z > 0:
                v.co.x *= taper[0]; v.co.y *= taper[1]
            v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        if bevel > 0:
            bmesh.ops.bevel(t, geom=list(t.edges), offset=min(bevel, min(size) * 0.45), segments=1, affect="EDGES", profile=0.5)
        return self.add_bm(t, col, shade, jitter, w, Matrix.Translation(c) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4())

    def loft(self, rings, col, shade=4, jitter=0.0, caps=(True, True), w=None, closed=True):
        """rings: lists of points with equal counts, ordered so that the outside faces out."""
        n = len(rings[0])
        pts = [p for r in rings for p in r]
        faces = []
        for a in range(len(rings) - 1):
            for i in range(n if closed else n - 1):
                j = (i + 1) % n
                faces.append([a * n + i, a * n + j, (a + 1) * n + j, (a + 1) * n + i])
        if caps[0]:
            faces.append([i for i in range(n)][::-1])
        if caps[1]:
            faces.append([(len(rings) - 1) * n + i for i in range(n)])
        return self.add(pts, faces, col, shade, jitter, w)

    def tube(self, path, radii, col, shade=4, sides=8, jitter=0.25, caps=(True, True), w=None, spin=0.0, up=(0, 0, 1), mod=None):
        """Loft circles (or (rx, ry) ellipses) along a path. mod(k, angle) scales the radius."""
        path = [Vector(p) for p in path]
        rings = []
        x = None
        for k, p in enumerate(path):
            d = (path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]).normalized()
            if x is None:
                ref = Vector(up)
                if abs(d.dot(ref)) > 0.9:
                    ref = Vector((0, -1, 0))
                x = ref.cross(d).normalized()
            else:                            # carry the frame along, so rings never twist
                x = (x - d * x.dot(d)).normalized()
            y = d.cross(x)
            r = radii[k]
            rx, ry = r if isinstance(r, (tuple, list)) else (r, r)
            ring = []
            for i in range(sides):
                a = spin + 2 * math.pi * i / sides
                m = mod(k, a) if mod else 1
                ring.append(p + x * math.cos(a) * rx * m + y * math.sin(a) * ry * m)
            rings.append(ring)
        return self.loft(rings, col, shade, jitter, caps, w)

    def blob(self, c, r, col, shade=4, subdiv=2, amp=0.12, freq=1.6, seed=0, flat=None, ratio=None, jitter=0.35, light=1.2, keep=None, w=None):
        """Faceted lump. flat squashes the underside, light tints by facing, keep(point) culls hidden faces."""
        c = Vector(c)
        r = Vector(r if isinstance(r, (tuple, list)) else (r, r, r))
        t = bmesh.new()
        bmesh.ops.create_icosphere(t, subdivisions=subdiv, radius=1)
        rot = Euler((seed * 1.3, seed * 2.1, seed * 0.7)).to_matrix()
        for v in t.verts:
            n = rot @ v.co
            d = 1 + amp * noise.noise(n * freq + Vector((seed * 7.1, seed * 3.7, 0))) * 2
            p = Vector((n.x * r.x, n.y * r.y, n.z * r.z)) * d
            if flat is not None and p.z < 0:
                p.z *= flat
            v.co = p
        if ratio:
            t = decimated(t, ratio)
        if keep:
            dead = [f for f in t.faces if not any(keep(c + p) for p in [f.calc_center_median()] + [v.co for v in f.verts])]
            bmesh.ops.delete(t, geom=dead, context="FACES")
        def tint(face, i):
            return (col, shade + light * face.normal.z)
        for v in t.verts:
            v.co += c
        faces = self.add_bm(t, col, shade, 0, w)
        for f in faces:
            f.normal_update()
            self.paint(f, col, shade + light * f.normal.z, jitter)
        return faces

    # ---- output
    def finish(self, name, collection=None, triangulate=True, fix_normals=False):
        bm = self.bm
        if fix_normals:
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if triangulate:
            bmesh.ops.triangulate(bm, faces=bm.faces, quad_method="BEAUTY", ngon_method="BEAUTY")
        old = bpy.data.objects.get(name)
        if old:
            bpy.data.objects.remove(old, do_unlink=True)
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        me.materials.append(palette_material())
        ob = bpy.data.objects.new(name, me)
        for g in self.groups:
            ob.vertex_groups.new(name=g)
        (collection or bpy.context.scene.collection).objects.link(ob)
        return ob


def decimated(bm, ratio):
    me = bpy.data.meshes.new("tmp")
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("tmp", me)
    bpy.context.scene.collection.objects.link(ob)
    m = ob.modifiers.new("d", "DECIMATE")
    m.ratio = ratio
    dg = bpy.context.evaluated_depsgraph_get()
    out = bmesh.new()
    out.from_mesh(ob.evaluated_get(dg).to_mesh())
    bpy.data.objects.remove(ob, do_unlink=True)
    bpy.data.meshes.remove(me)
    return out


def lod(ob, ratio, suffix="_LOD1"):
    """Lighter copy for distance. Every face takes the colour of the nearest original face, so palette cells never mix."""
    from mathutils.bvhtree import BVHTree
    bm = bmesh.new(); bm.from_mesh(ob.data)
    tree = BVHTree.FromBMesh(bm); uv = bm.loops.layers.uv.active; bm.faces.ensure_lookup_table()
    cols = [f.loops[0][uv].uv.copy() for f in bm.faces]
    low = decimated(bm.copy(), ratio); uv2 = low.loops.layers.uv.active
    bmesh.ops.triangulate(low, faces=low.faces)
    for f in low.faces:
        f.smooth = False
        hit = tree.find_nearest(f.calc_center_median())
        for l in f.loops: l[uv2].uv = cols[hit[2]]
    base = ob.name.replace("_LOD0", "")
    old = bpy.data.objects.get(base + suffix)
    if old: bpy.data.objects.remove(old, do_unlink=True)
    me = bpy.data.meshes.new(base + suffix); low.to_mesh(me); low.free(); bm.free()
    for m in ob.data.materials: me.materials.append(m)
    o = bpy.data.objects.new(base + suffix, me); bpy.context.scene.collection.objects.link(o)
    return o


def stats(ob):
    ob.data.calc_loop_triangles()
    d = ob.dimensions
    return {"tris": len(ob.data.loop_triangles), "size": [round(x, 3) for x in d],
            "min": [round(min(v.co[i] for v in ob.data.vertices), 3) for i in range(3)]}


def new_file(blend_name):
    """Empty scene saved under the art source folder, without backup copies."""
    bpy.context.preferences.filepaths.save_version = 0
    for col in (bpy.data.objects, bpy.data.meshes, bpy.data.armatures, bpy.data.materials, bpy.data.images, bpy.data.actions, bpy.data.cameras, bpy.data.lights):
        for x in list(col):
            col.remove(x)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ART, blend_name))


def save():
    bpy.ops.wm.save_mainfile()


def export(obs, rel_path, armature=False, animations=False):
    """FBX for Unity: metres, applied transforms, facing +Z."""
    path = os.path.join(UNITY, rel_path)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    with contextlib.redirect_stdout(io.StringIO()):
      bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=not armature,
                             object_types={"MESH", "ARMATURE", "EMPTY"}, colors_type="LINEAR", use_mesh_modifiers=not armature, mesh_smooth_type="FACE",
                             add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
                             bake_anim=animations, bake_anim_use_all_actions=animations, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
    return path


def studio(target=(0, 0, 1), dist=6, yaw=35, pitch=12, lens=60, size=(900, 900), out=None, ground=True):
    """Preview render lit like the game."""
    sc = bpy.context.scene
    col = bpy.data.collections.get("Studio") or bpy.data.collections.new("Studio")
    if col.name not in sc.collection.children:
        sc.collection.children.link(col)
    def ob(name, data):
        o = bpy.data.objects.get(name)
        if not o:
            o = bpy.data.objects.new(name, data()); col.objects.link(o)
        return o
    cam = ob("StudioCam", lambda: bpy.data.cameras.new("StudioCam"))
    sun = ob("StudioSun", lambda: bpy.data.lights.new("StudioSun", "SUN"))
    sun.data.energy = 3.4; sun.data.color = (1, .95, .86); sun.data.angle = .02
    sun.rotation_euler = Euler((math.radians(48), 0, math.radians(38)))
    if ground:
        def plane():
            me = bpy.data.meshes.new("StudioGround"); s = 60
            me.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)])
            m = bpy.data.materials.new("StudioGround"); m.use_nodes = True
            b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); b.inputs["Base Color"].default_value = (.17, .33, .05, 1); b.inputs["Roughness"].default_value = 1
            me.materials.append(m); return me
        ob("StudioGround", plane)
    w = sc.world or bpy.data.worlds.new("World"); sc.world = w; w.use_nodes = True
    bg = next((n for n in w.node_tree.nodes if n.type == "BACKGROUND"), None)
    if bg: bg.inputs[0].default_value = (.42, .62, .9, 1); bg.inputs[1].default_value = .75
    t = Vector(target); y, p = math.radians(yaw), math.radians(pitch)
    cam.location = t + Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))) * dist
    cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens; sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = size; sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "JPEG" if out and out.endswith("jpg") else "PNG"
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    return out

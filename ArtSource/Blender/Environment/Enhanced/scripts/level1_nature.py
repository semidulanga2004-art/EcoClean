"""Builds every plant, rock and cloud of the park. run() makes the file, sheets() renders previews."""
import bpy, math
import ecokit, nature as N

REL = r"Level1_Park\Models"


def run():
    ecokit.new_file("L1_Nature.blend"); ecokit.write_palette()
    out = {}
    def put(ob, ratio=None):
        """Trees come with a light version for distance."""
        obs = [ob]
        if ratio:
            base = ob.name; ob.name = base + "_LOD0"; obs.append(ecokit.lod(ob, ratio)); ecokit.export(obs, REL + "\\" + base + ".fbx"); out[base] = [ecokit.stats(o)["tris"] for o in obs]
        else:
            ecokit.export(obs, REL + "\\" + ob.name + ".fbx"); out[ob.name] = ecokit.stats(ob)["tris"]
    for v, s, sp in (("A", 4, 1.0), ("B", 7, 1.04), ("C", 12, .97)):
        put(N.oak("L1_Tree_Oak_" + v, s, spread=sp, stub=v != "B", bark="bark" if v == "C" else "bark_red"), .24)
    for v, s, l in (("A", 3, ("leaf_lime", "leaf_oak")), ("B", 8, ("leaf_oak", "leaf_lime")), ("C", 14, ("leaf_lime", "leaf_lime"))):
        put(N.maple("L1_Tree_Maple_" + v, s, l), .26)
    for v, s, l, b in (("A", 2, ("leaf_deep", "leaf_oak"), None), ("B", 6, ("leaf_oak", "leaf_deep"), None), ("C", 11, ("leaf_oak", "leaf_lime"), "pink")):
        put(N.linden("L1_Tree_Linden_" + v, s, l, blossom=b), .26)
    for v, s, l, b in (("A", 1, ("leaf_oak", "leaf_lime"), None), ("B", 5, ("leaf_deep", "leaf_oak"), None), ("C", 9, ("leaf_oak", "leaf_deep"), "white"), ("D", 13, ("leaf_lime", "leaf_oak"), None), ("E", 17, ("leaf_deep", "leaf_deep"), "pink")):
        put(N.bush("L1_Bush_" + v, s, l, b), .30)
    for v, s in (("A", 1), ("B", 2), ("C", 3)): put(N.hedge("L1_Hedge_" + v, s))
    for kind, v in (("daisy", "A"), ("tulip", "A"), ("poppy", "A"), ("lavender", "A"), ("bluebell", "A")): put(N.flower("L1_Flower_%s" % kind.capitalize(), kind, 3), .30)
    for v, s, b, h in (("A", 1, 9, .24), ("B", 2, 12, .30), ("C", 3, 7, .19)): put(N.grass("L1_Grass_" + v, s, b, h))
    for v, s, z, c in (("A", 3, (1, .85, .78), "stone"), ("B", 8, (1, .72, .58), "stone_warm"), ("C", 14, (.8, .74, .95), "stone"), ("D", 21, (1.1, .95, .5), "stone_dark")): put(N.rock("L1_Rock_" + v, s, z, c))
    for v in "ABC": put(N.cloud("L1_Cloud_" + v, ord(v)))
    put(N.lily("L1_Lily_A", 1, "pink")); put(N.lily("L1_Lily_B", 4, "white")); put(N.reeds("L1_Reeds_A", 2)); put(N.reeds("L1_Reeds_B", 6))
    put(N.crops("L1_Garden_Crops")); put(N.hills("L1_Hills"))
    ecokit.save()
    return out


def sheet(names, out, gap=5.0, dist=16, size=(1800, 700), z=2.2, pitch=8, yaw=0):
    for o in bpy.data.objects: o.hide_render = not (o.name in names or o.name.startswith("Studio"))
    for i, n in enumerate(names): bpy.data.objects[n].location = ((i - (len(names) - 1) / 2) * gap, 0, 0)
    ecokit.studio((0, 0, z), dist, yaw, pitch, 60, size, out)
    for n in names: bpy.data.objects[n].location = (0, 0, 0)

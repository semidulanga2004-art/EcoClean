import bpy
import ecokit, furniture as F1, furniture2 as F
REL = r"Level1_Park\Models"


def glow_material():
    m = bpy.data.materials.get("M_Env_Glow") or bpy.data.materials.new("M_Env_Glow")
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (1, .85, .5, 1); b.inputs["Emission Color"].default_value = (1, .78, .4, 1); b.inputs["Emission Strength"].default_value = 1.2
    return m


def run():
    ecokit.new_file("L1_Furniture.blend"); ecokit.write_palette(); out = {}
    def put(ob, extra=(), ratio=None):
        """ratio adds a light version for distance."""
        if ratio:
            base = ob.name; ob.name = base + "_LOD0"; extra = list(extra) + [ecokit.lod(ob, ratio)]
            ecokit.export([ob] + extra, REL + "\\" + base + ".fbx"); out[base] = ecokit.stats(ob); return
        ecokit.export([ob] + list(extra), REL + "\\" + ob.name + ".fbx"); out[ob.name] = ecokit.stats(ob)
    put(F1.park_bench("L1_Bench_Park_A"), ratio=.25); put(F.picnic_table("L1_Table_Picnic_A"), ratio=.25)
    l, g = F.lamp("L1_Lamp_Park_A"); g.data.materials.clear(); g.data.materials.append(glow_material()); put(l, [g])
    put(F.fence("L1_Fence_A"), ratio=.35); put(F.fence("L1_Fence_End", True), ratio=.35); put(F.planting_bed("L1_Bed_Small")); put(F.garden_frame("L1_Bed_Large"))
    put(F.park_sign("L1_Sign_Park")); put(F.garden_sign("L1_Sign_Garden")); put(F.noticeboard("L1_Sign_Map"))
    put(F.recycle_bin("L1_Bin_Plastic", "bin_blue", "bottle"), ratio=.3); put(F.recycle_bin("L1_Bin_Paper", "bin_yellow", "paper"), ratio=.3); put(F.recycle_bin("L1_Bin_Organic", "bin_green", "apple"), ratio=.3)
    put(F.shelter_small("L1_Shelter_Small")); put(F.pavilion("L1_Shelter_Pavilion"))
    put(F.gate_frame("L1_Gate_Frame")); put(F.gate_leaf("L1_Gate_Leaf")); put(F.bridge("L1_Bridge"))
    put(F.swing_frame("L1_Swing_Frame")); put(F.swing_seat("L1_Swing_Seat")); put(F.ball("L1_Ball")); put(F.cup("L1_Cup_Coffee"))
    ecokit.save()
    return {k: (v["tris"], v["size"]) for k, v in out.items()}

"""Builds the beach furniture, shops, boats, signs and plants. run() makes the file and exports it."""
import bpy, math
import ecokit, beach as B, nature as N
REL = r"Level2_Beach\Models"

MENUS = {"kottu": [("Chicken Kottu", ""), ("Cheese Kottu", ""), ("Egg Kottu", ""), ("Veg Kottu", ""), ("Hoppers", "")], "coconut": [("King Coconut", ""), ("Mango Juice", ""), ("Papaya Juice", ""), ("Fruit Salad", ""), ("Lime Soda", "")],
         "ice": [("Strawberry", ""), ("Vanilla", ""), ("Chocolate", ""), ("Mint", ""), ("Mango", "")]}


def models():
    """name -> (builder, light version ratio or None)"""
    M = {}
    def add(name, fn, ratio=None): M[name] = (fn, ratio)
    for v, s, h, lean, bow, fr, ln, fruit, th in (("A", 3, 6.6, .85, .25, 11, 2.7, "coconut", 1.0), ("B", 8, 5.2, 1.35, -.35, 10, 2.6, "coconut", 1.05), ("C", 14, 7.4, .45, .30, 12, 2.55, "coconut", .95), ("D", 21, 4.2, .35, .10, 11, 2.4, "thambili", .92)):
        def mk(n, s=s, h=h, lean=lean, bow=bow, fr=fr, ln=ln, fruit=fruit, th=th): o = B.palm(n, s, h, lean, bow, fr, ln, fruit, th); return B.palm_sway(o, o["top"])
        add("L2_Palm_" + v, mk, .30)
    for v, s, f in (("A", 1, None), ("B", 2, "pink"), ("C", 3, "yellow"), ("D", 4, None)): add("L2_Shrub_" + v, lambda n, s=s, f=f: B.beach_shrub(n, s, f), .30)
    for v, s in (("A", 1), ("B", 5)): add("L2_Vine_" + v, lambda n, s=s: B.beach_vine(n, s))
    for v, s, sz, c in (("A", 3, (1, .86, .60), "stone_warm"), ("B", 9, (1, .70, .46), "stone"), ("C", 15, (.92, 1, .72), "sand_wet"), ("D", 22, (1, .92, .55), "stone_dark"), ("E", 31, (1, .78, .66), "stone_warm"), ("F", 44, (.9, 1, .50), "stone_dark")): add("L2_Rock_" + v, lambda n, s=s, sz=sz, c=c: N.rock(n, s, sz, c, False))
    for v, s, sz, c in (("A", 5, (1, .9, .62), "stone_warm"), ("B", 12, (1, .82, .50), "stone_dark"), ("C", 27, (.94, 1, .56), "stone")): add("L2_Boulder_" + v, lambda n, s=s, sz=sz, c=c: B.boulder(n, s, sz, c))
    for v, a, b in (("A", "canvas_blue", "white"), ("B", "canvas_red", "white"), ("C", "canvas_yellow", "canvas_orange"), ("D", "canvas_teal", "white"), ("E", "canvas_green", "canvas_yellow")): add("L2_Umbrella_" + v, lambda n, a=a, b=b: B.umbrella(n, a, b), .25)
    for v, a in (("A", "canvas_blue"), ("B", "canvas_red"), ("C", "canvas_teal"), ("D", "canvas_yellow")):
        add("L2_Lounger_" + v, lambda n, a=a: B.lounger(n, a), .25); add("L2_DeckChair_" + v, lambda n, a=a: B.deck_chair(n, a), .30); add("L2_Cooler_" + v, lambda n, a=a: B.cooler(n, a))
        add("L2_Bag_" + v, lambda n, a=a: B.beach_bag(n, a))
    for i, (v, a, b) in enumerate((("A", "canvas_yellow", "white"), ("B", "canvas_red", "white"), ("C", "canvas_teal", "canvas_yellow"), ("D", "coral_pink", "white"))): add("L2_Towel_" + v, lambda n, a=a, b=b, i=i: B.towel(n, a, b, i + 1))
    add("L2_Ball_Beach", lambda n: B.beach_ball(n)); add("L2_Ball_Volley", lambda n: B.volleyball(n)); add("L2_Sandcastle_A", lambda n: B.sandcastle(n, 1)); add("L2_Sandcastle_B", lambda n: B.sandcastle(n, 6))
    for v, a, b, st in (("A", "canvas_teal", "white", 0), ("B", "canvas_orange", "canvas_yellow", 1), ("C", "canvas_green", "white", 2), ("D", "canvas_red", "cream", 0)): add("L2_Surfboard_" + v, lambda n, a=a, b=b, st=st: B.surfboard(n, a, b, st))
    add("L2_Net_Volleyball", lambda n: B.volleyball_net(n), None); add("L2_Court_Lines", lambda n: B.court_lines(n)); add("L2_Lifeguard_Tower", lambda n: B.lifeguard(n), .25); add("L2_Bench", lambda n: B.bench(n), .30)
    add("L2_Cafe_Table", lambda n: B.cafe_table(n)); add("L2_Stool_A", lambda n: B.stool(n, "canvas_blue")); add("L2_Stool_B", lambda n: B.stool(n, "canvas_red"))
    for v, s in (("A", 1), ("B", 2), ("C", 3)): add("L2_Boardwalk_" + v, lambda n, s=s: B.boardwalk(n, s), .30)
    add("L2_Deck_Entrance", lambda n: B.entrance_deck(n))
    for v, s in (("A", 1), ("B", 2)): add("L2_Pier_" + v, lambda n, s=s: B.pier_section(n, s), .30)
    add("L2_Pier_End", lambda n: B.pier_end(n)); add("L2_Pier_Ramp", lambda n: B.pier_ramp(n))
    add("L2_Shop_Kottu", lambda n: B.shop(n, "KOTTU KADE", MENUS["kottu"], "canvas_yellow", "canvas_red", "canvas_red", "white", "kottu")); add("L2_Shop_Coconut", lambda n: B.shop(n, "THAMBILI HUT", MENUS["coconut"], "mint", "leaf_deep", "canvas_green", "cream", "coconut"))
    add("L2_Shop_Ice", lambda n: B.shop(n, "COOL SCOOPS", MENUS["ice"], "sky", "navy", "coral_pink", "white", "ice"))
    for kd in ("coconut", "icecream", "kottu"): add("L2_Food_" + kd.capitalize(), lambda n, kd=kd: B.food(n, kd))
    add("L2_Sign_Open", lambda n: B.shop_sign(n, ["COME ON IN", "FRESH FOOD", "COLD DRINKS"], None)); add("L2_Sign_Safety", lambda n: B.beach_sign(n, "SWIM SAFELY", ["Swim near the tower", "Ask the lifeguard", "Watch the waves"])); add("L2_Sign_Clean", lambda n: B.beach_sign(n, "KEEP IT CLEAN", ["Take litter to a bin", "Leave shells here", "Protect the reef"], "canvas_green"))
    for lab, c, ic in (("PLASTIC", "bin_blue", "bottle"), ("PAPER", "bin_yellow", "paper"), ("ORGANIC", "bin_green", "apple")): add("L2_Bin_" + lab.capitalize(), lambda n, lab=lab, c=c, ic=ic: B.beach_bin(n, c, lab, ic), .30)
    add("L2_Sign_Zone", lambda n: B.score_sign(n, 2.70, .92, "canvas_green", 2.05)); add("L2_Sign_Helper", lambda n: B.score_sign(n, 1.30, .60, "canvas_green", 1.45, True))
    add("L2_Boat_Player", lambda n: B.player_boat(n)); add("L2_Boat_Fishing_A", lambda n: B.fishing_boat(n), .30); add("L2_Boat_Fishing_B", lambda n: B.fishing_boat(n, "canvas_red", "white", "MUTHU"), .30); add("L2_Boat_Oruwa", lambda n: B.oruwa(n), .35)
    add("L2_Boat_Sail_A", lambda n: B.sailboat(n), .35); add("L2_Boat_Sail_B", lambda n: B.sailboat(n, "white", "canvas_orange"), .35); add("L2_Boat_Row", lambda n: B.rowboat(n), .35); add("L2_Buoy_A", lambda n: B.buoy(n)); add("L2_Buoy_B", lambda n: B.buoy(n, "canvas_yellow"))
    add("L2_Kite_Diamond", lambda n: B.kite(n, "canvas_red", "canvas_yellow", "diamond")); add("L2_Kite_Bird", lambda n: B.kite(n, "canvas_blue", "canvas_teal", "bird")); add("L2_Kite_Star", lambda n: B.kite(n, "canvas_orange", "purple", "star"))
    for p in ("Body", "Left", "Right"): add("L2_Gull_" + p, lambda n, p=p: B.gull_part(n, p.lower()))
    return M


def run(only=None, fresh=True):
    """only: name starts to export again; the file keeps everything."""
    if fresh: ecokit.new_file("L2_Beach.blend"); ecokit.write_palette()
    out = {}
    for name, (fn, ratio) in models().items():
        if only and not any(name.startswith(o) for o in only): continue
        ob = fn(name); obs = [ob]
        for c in list(ob.data.materials): c.use_backface_culling = True
        if ratio:
            top = ob.get("top"); ob.name = name + "_LOD0"; low = ecokit.lod(ob, ratio)
            if top: B.palm_sway(low, top)
            obs.append(low); low.hide_render = True
        ecokit.export(obs, REL + "\\" + name + ".fbx"); out[name] = [ecokit.stats(o)["tris"] for o in obs] + [ecokit.stats(ob)["size"]]
    ecokit.save(); return out


def sheet(names, path, gap=3.0, dist=14, size=(1800, 640), z=1.4, pitch=10, yaw=-20, turn=0):
    for o in bpy.data.objects:
        if o.type == "MESH" and not o.name.startswith("Studio"): o.hide_render = True
    obs = [bpy.data.objects.get(n + "_LOD0") or bpy.data.objects[n] for n in names]
    for i, o in enumerate(obs): o.hide_render = False; o.location = ((i - (len(obs) - 1) / 2) * gap, 0, 0); o.rotation_euler = (0, 0, math.radians(turn))
    ecokit.studio((0, 0, z), dist, yaw, pitch, 55, size, path)
    for o in obs: o.location = (0, 0, 0); o.rotation_euler = (0, 0, 0)

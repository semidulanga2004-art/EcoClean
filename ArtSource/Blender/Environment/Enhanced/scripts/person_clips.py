"""Animation clips for the people, made on the player's skeleton so they fit everyone.

Poses are written as world directions in a T-pose rig facing -Y. Character left is +X.
"""
import bpy, math, os
from mathutils import Vector, Quaternion, Matrix
import ecokit, people

P = people.P
TAU = 2 * math.pi
FPS = 30
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
CHAIN = ["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head"]


def rx(a): return Quaternion(X, math.radians(a))
def ry(a): return Quaternion(Y, math.radians(a))
def rz(a): return Quaternion(Z, math.radians(a))
def ease(t): t = max(0., min(1., t)); return t * t * (3 - 2 * t)
def ramp(u, a, b, c, d): return ease((u - a) / (b - a)) * (1 - ease((u - c) / (d - c)))        # up between a and b, down between c and d


class Rig:
    def __init__(self):
        _, self.arm = people.load_source()
        self.bones = {b.name.replace(P, ""): b for b in self.arm.data.bones}
        self.rest = {n: b.matrix_local.to_3x3().to_quaternion() for n, b in self.bones.items()}
        self.head = {n: b.head_local.copy() for n, b in self.bones.items()}
        self.arm.animation_data_create()
        self.reset()

    def reset(self):
        self.W = {}; self.move = Vector((0, 0, 0))

    def parent(self, n):
        p = self.bones[n].parent
        return p.name.replace(P, "") if p else None

    def world(self, n):
        """Turn of a bone from its rest pose, in armature space. Unset bones follow their parent."""
        if n is None: return Quaternion()
        return self.W.get(n) or self.world(self.parent(n))

    def turn(self, n, q):
        """Add q on top of whatever the parent does."""
        self.W[n] = self.world(self.parent(n)) @ q if n not in self.W else self.W[n] @ q

    def pos(self, n):
        """Joint position after the turns set so far."""
        p = self.parent(n)
        if p is None: return self.head[n] + self.move
        return self.pos(p) + self.world(p) @ (self.head[n] - self.head[p])

    def aim(self, n, child, d, twist=None):
        """Point a bone along d. twist = (rest direction, wanted direction) sets its roll."""
        r = (self.head[child] - self.head[n]).normalized(); d = Vector(d).normalized()
        base = self.world(self.parent(n)); now = base @ r
        q = now.rotation_difference(d) @ base
        if twist:
            a = q @ Vector(twist[0]); b = Vector(twist[1]); a = (a - d * a.dot(d)); b = (b - d * b.dot(d))
            if a.length > 1e-4 and b.length > 1e-4:
                a.normalize(); b.normalize(); ang = math.atan2(a.cross(b).dot(d), a.dot(b)); q = Quaternion(d, ang) @ q
        self.W[n] = q

    def reach(self, side, target, elbow, palm_up=None, thumb=None):
        """Two-bone arm: put the wrist on target with the elbow pushed towards the elbow direction."""
        u, l, h = side + "Arm", side + "ForeArm", side + "Hand"
        s, t = self.pos(u), Vector(target); a, b = (self.head[l] - self.head[u]).length, (self.head[h] - self.head[l]).length
        v = t - s; d = max(abs(a - b) + .005, min(v.length, (a + b) * .995)); v.normalize()
        k = math.acos(max(-1, min(1, (a * a + d * d - b * b) / (2 * a * d))))
        e = Vector(elbow); e = (e - v * e.dot(v)).normalized()
        ud = v * math.cos(k) + e * math.sin(k)
        roll = ((0, -1, 0), thumb) if thumb is not None else None      # Unity has no wrist roll, so the forearm carries it
        self.aim(u, l, ud); self.aim(l, h, (s + v * d) - (s + ud * a), roll)
        f = self.head[side + "HandMiddle1"] - self.head[h]
        if thumb is not None:                                    # fingers keep the forearm's line, thumb points where asked
            fd = self.world(l) @ f.normalized()
            self.aim(h, side + "HandMiddle1", fd if palm_up is None else palm_up, ((0, -1, 0), thumb))

    def legs(self, side, thigh, knee, foot=0, out=0):
        """Angles in the side view: thigh forward, knee bend, foot toe-up."""
        s = 1 if side == "Left" else -1
        self.turn(side + "UpLeg", rz(s * out) @ rx(-thigh)); self.turn(side + "Leg", rx(knee)); self.turn(side + "Foot", rx(-foot))

    def grip(self, side, k, thumb=1.0):
        s = 1 if side == "Left" else -1
        for f, m in (("Index", .95), ("Middle", 1.0), ("Ring", 1.05), ("Pinky", 1.1)):
            for j, a in ((1, 42), (2, 52), (3, 34)):
                n = side + "Hand" + f + str(j)
                if n in self.bones: self.turn(n, ry(s * a * k * m))
        if side + "HandThumb1" in self.bones: self.turn(side + "HandThumb1", rz(s * 18 * k * thumb)); self.turn(side + "HandThumb2", rz(s * 16 * k * thumb))

    def key(self, frame):
        for n, b in self.bones.items():
            pb = self.arm.pose.bones[b.name]; p = self.parent(n)
            q = self.world(p).inverted() @ self.world(n); R = self.rest[n]
            pb.rotation_mode = "QUATERNION"; pb.rotation_quaternion = R.inverted() @ q @ R
            pb.keyframe_insert("rotation_quaternion", frame=frame, group=n)      # every bone, or it keeps the pose of the clip made before
            if n == "Hips": pb.location = R.inverted() @ self.move; pb.keyframe_insert("location", frame=frame, group=n)
        self.reset()


def relaxed_arm(r, side, swing=0, out=12, bend=16):
    s = 1 if side == "Left" else -1
    r.turn(side + "Arm", rx(-swing) @ ry(s * (90 - out))); r.turn(side + "ForeArm", rz(-s * bend)); r.grip(side, .30)


def spine(r, lean=0, twist=0, side=0):
    for n in ("Spine", "Spine1", "Spine2"): r.turn(n, rz(twist / 3) @ ry(side / 3) @ rx(lean / 3))


SEAT = dict(thigh=68, knee=66)                                     # thighs slope a little, shins hang straight


def sit_base(r, u, br):
    r.move = Vector((0, 0, -.105)); r.W["Hips"] = rx(-3)
    spine(r, 3 + 1.0 * br, 0, 0)
    for s in ("Left", "Right"): r.legs(s, SEAT["thigh"] + 3, SEAT["knee"], 2, 7)


def lap(r, side, br):
    s = 1 if side == "Left" else -1
    hip = r.pos(side + "UpLeg"); knee = r.pos(side + "Leg")
    r.reach(side, hip.lerp(knee, .62) + Vector((s * .018, -.01, .095 + .002 * br)), (s * 1, .55, -.3), Vector((-s * .35, -1, -.28)), (-s * 1, -.2, .35)); r.grip(side, .25)


CUP_REST = (-.045, -.215)                                          # where the cup waits: in front of the chest


def cup_hand(r, lift, br):
    """Right hand with the cup. lift 0 = resting in front of the chest, 1 = at the lips."""
    c = r.pos("Spine2"); h = r.pos("Head"); hw = r.world("Head")
    rest = c + Vector((-.070, -.225, -.055 + .003 * br)); lips = h + hw @ Vector((-.078, -.375, .052))
    t = rest.lerp(lips, lift) + Vector((0, -.045, 0)) * math.sin(math.pi * lift) * .5
    tilt = 34 * max(0, (lift - .8) / .2)                               # tip the cup towards the face
    r.reach("Right", t, (-1, .15, -.75), Vector((.86, -.50, -.05)), Vector((0, math.sin(math.radians(tilt)) * 1, math.cos(math.radians(tilt))))); r.grip("Right", .62)


def clip(r, name, frames, fn, step=2):
    old = bpy.data.actions.get(name)
    if old: bpy.data.actions.remove(old)
    a = bpy.data.actions.new(name); a.use_fake_user = True; r.arm.animation_data.action = a
    f = 0
    while f <= frames:
        r.reset(); fn(r, f / frames); r.key(f); f += step
    a.use_cyclic = True


def build():
    r = Rig()
    osc = lambda u, n, ph=0: math.sin(TAU * (u * n + ph))

    def sit_idle(r, u):
        br = osc(u, 2); sit_base(r, u, br); r.turn("Neck", rx(3 * osc(u, 1, .2))); r.turn("Head", rz(20 * osc(u, 1)) @ rx(-3 + 3 * osc(u, 2, .3)) @ ry(4 * osc(u, 1, .4))); lap(r, "Left", br); lap(r, "Right", br)
    clip(r, "SitIdle", 180, sit_idle, 3)

    def sit_cup(r, u):
        br = osc(u, 2); sit_base(r, u, br); r.turn("Head", rz(22 * osc(u, 1, .1)) @ rx(-2 + 3 * osc(u, 2))); lap(r, "Left", br); cup_hand(r, 0, br)
    clip(r, "SitCup", 150, sit_cup, 3)

    def sit_sip(r, u):
        k = ramp(u, .06, .34, .66, .94); br = osc(u, 1); sit_base(r, u, br); r.turn("Head", rx(-9 * ramp(u, .30, .42, .58, .72) + 3 * k)); lap(r, "Left", br); cup_hand(r, k, br)
    clip(r, "SitSip", 96, sit_sip)

    def sit_talk(r, u):
        br = osc(u, 3); sit_base(r, u, br); g = .5 + .5 * osc(u, 3); r.turn("Head", rz(24 + 6 * osc(u, 2)) @ rx(5 * osc(u, 4)) @ ry(5 * osc(u, 1))); lap(r, "Right", br)
        c = r.pos("Spine2"); r.reach("Left", c + Vector((.17 + .04 * osc(u, 2), -.20 - .04 * g, -.02 + .08 * g)), (1, .2, -.8), Vector((.25, -.8, .45)), Vector((.8, .1, .6))); r.grip("Left", .12)
    clip(r, "SitTalk", 120, sit_talk)

    def stand(r, u, shift=1.0):
        k = shift * osc(u, 1); r.move = Vector((.016 * k, 0, -.006 - .003 * abs(k))); r.W["Hips"] = ry(1.6 * k)
        for s, q in (("Left", 1), ("Right", -1)): r.legs(s, 2 + 2.5 * max(0, -q * k), 4 + 5 * max(0, -q * k), 0, 6)
        spine(r, 1 + .8 * osc(u, 2), 3 * k, -2.5 * k)

    def talk_a(r, u):
        stand(r, u); g = max(0, osc(u, 2, -.1)); h = max(0, osc(u, 3, .2)); r.turn("Head", rx(5 * osc(u, 4)) @ rz(8 * osc(u, 1, .2)) @ ry(4 * osc(u, 2)))
        c = r.pos("Spine2"); r.reach("Right", c + Vector((-.19 - .05 * g, -.19 - .05 * h, -.10 + .13 * g)), (-1, .3, -.8), Vector((-.35, -.8, .35 + .3 * g)), Vector((-.8, .1, .6))); r.grip("Right", .12); relaxed_arm(r, "Left", 4 * osc(u, 1), 12, 26)
    clip(r, "TalkA", 135, talk_a, 3)

    def talk_b(r, u):
        stand(r, u, -.8); g = .5 + .5 * osc(u, 2); r.turn("Head", rx(-3 + 5 * osc(u, 3)) @ rz(10 * osc(u, 1)) @ ry(-5 * osc(u, 2, .2))); c = r.pos("Spine2")
        for s, q in (("Left", 1), ("Right", -1)):
            r.reach(s, c + Vector((q * (.13 + .12 * g), -.23 + .02 * osc(u, 4), -.05 + .05 * g)), (q, .3, -.8), Vector((q * (.1 + .5 * g), -.85, .25)), Vector((q * .75, 0, .7))); r.grip(s, .10)
    clip(r, "TalkB", 120, talk_b, 3)

    def listen(r, u):
        stand(r, u, .7); nod = max(0, osc(u, 6)) * ramp(u, .15, .22, .42, .50) + max(0, osc(u, 6)) * ramp(u, .66, .72, .88, .95)
        r.turn("Head", rx(-2 + 11 * nod) @ ry(6 * osc(u, 1, .15)) @ rz(6 * osc(u, 1))); relaxed_arm(r, "Left", 2, 11, 20); relaxed_arm(r, "Right", 2, 11, 20)
    clip(r, "Listen", 150, listen, 3)

    def laugh(r, u):
        stand(r, u, .3); j = abs(osc(u, 5)); k = ramp(u, .05, .2, .75, .95); spine(r, -7 * k + 3 * j * k); r.turn("Head", rx(-13 * k + 4 * j * k) @ ry(5 * k)); c = r.pos("Spine2")
        r.reach("Left", c + Vector((.09, -.13, -.13)), (1, .5, -.5), Vector((-.8, -.5, .1)), Vector((0, -.2, 1))) if k > .02 else relaxed_arm(r, "Left", 2, 11, 20); relaxed_arm(r, "Right", 4, 13, 22)
    clip(r, "Laugh", 75, laugh)

    def run(r, u):
        for s, ph in (("Left", 0), ("Right", .5)):
            v = (u + ph) % 1; a = math.sin(TAU * v); r_ = math.sin(TAU * (v - .28))
            pass
        b = abs(math.sin(TAU * u)); r.move = Vector((0, 0, -.022 + .045 * b)); r.W["Hips"] = rz(8 * osc(u, 1)) @ rx(7); spine(r, 6, -16 * osc(u, 1), 0); r.turn("Head", rx(-9) @ rz(8 * osc(u, 1)))
        for s, ph in (("Left", 0), ("Right", .5)):
            v = TAU * (u + ph); swing = math.sin(v); lift = max(0, math.sin(v - 1.9 + math.pi / 2 - 1.2 + math.pi))
            r.legs(s, 8 + 44 * swing, 20 + 74 * max(0, math.cos(v + .35)), 8 * swing - 10, 2)
            q = 1 if s == "Left" else -1
            r.turn(s + "Arm", rx(-(-46 * swing + 4)) @ ry(q * 74)); r.turn(s + "ForeArm", rz(-q * 84)); r.grip(s, .7)
    clip(r, "Run", 16, run, 1)

    def kick(r, u):
        w = ramp(u, .05, .30, .36, .46); h = ramp(u, .36, .47, .56, .82); r.move = Vector((-.02, 0, -.012)); r.W["Hips"] = rz(-10 * w + 14 * h) @ rx(-6 * h); spine(r, 6 * w - 10 * h, 14 * w - 20 * h, 0); r.turn("Head", rx(14 - 6 * h))
        r.legs("Left", 6 + 6 * w, 14 + 8 * h, 0, 4); r.legs("Right", -34 * w + 62 * h, 58 * w + 10 * h, -20 * h, 4)
        r.turn("LeftArm", rx(24 * w - 40 * h) @ ry(56)); r.turn("LeftForeArm", rz(-28)); r.turn("RightArm", rx(-28 * w + 34 * h) @ ry(-54)); r.turn("RightForeArm", rz(28)); r.grip("Left", .3); r.grip("Right", .3)
    clip(r, "Kick", 36, kick, 1)

    def ready(r, u):
        k = osc(u, 2); r.move = Vector((.02 * osc(u, 1), 0, -.030 - .010 * k)); r.W["Hips"] = rx(5); spine(r, 5, 4 * osc(u, 1)); r.turn("Head", rx(-8))
        for s in ("Left", "Right"): r.legs(s, 20 + 3 * k, 30 + 5 * k, 6, 9)
        for s, q in (("Left", 1), ("Right", -1)): r.turn(s + "Arm", rx(-24 - 4 * k) @ ry(q * 62)); r.turn(s + "ForeArm", rz(-q * 62)); r.grip(s, .15)
    clip(r, "Ready", 40, ready)

    def cheer(r, u):
        j = max(0, math.sin(TAU * u * 2)) ; c = max(0, -math.sin(TAU * u * 2)); r.move = Vector((0, 0, .11 * j - .045 * c)); spine(r, -4 + 6 * c); r.turn("Head", rx(-10 * j))
        for s, q in (("Left", 1), ("Right", -1)):
            r.legs(s, 24 * c + 8 * j, 46 * c + 26 * j, -26 * j, 6); r.turn(s + "Arm", ry(-q * (52 + 12 * j)) @ rx(-10)); r.turn(s + "ForeArm", ry(-q * 16)); r.grip(s, .8)
    clip(r, "Cheer", 32, cheer, 1)

    def swing(r, u):
        """One full swing. 0 = furthest back, 0.5 = furthest forward. The seat itself is turned in Unity."""
        f = -math.cos(TAU * u); r.move = Vector((0, 0, -.105)); r.W["Hips"] = rx(-5 * f); spine(r, -9 * f, 0, 0); r.turn("Head", rx(8 * f))
        for s, q in (("Left", 1), ("Right", -1)):
            r.legs(s, 84 + 6 * f, 46 - 40 * f, 12 * f, 3); h = r.pos("Hips"); r.reach(s, Vector((q * .400, h.y - .09, h.z + .40)), (q * .3, .7, -.8), Vector((-q * .2, -.5, .85)), Vector((-q * .9, .2, .3))); r.grip(s, .95)
    clip(r, "Swing", 60, swing)
    return r


def export():
    r = build(); arm = r.arm; ob = bpy.data.objects["src"]
    keep, arm.name = arm.name, "PeopleRig"; bpy.context.scene.render.fps = FPS
    ob.hide_render = False
    try: return ecokit.export([arm], r"Shared\Animations\People\PeopleClips.fbx", armature=True, animations=True)
    finally: arm.name = keep

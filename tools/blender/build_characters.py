"""Bima and Nadia: two bodies generated with Rodin (tools/blender/generated), one method for both.

The body is thinned out, laid out with extra room for the face, and baked into two textures:

person_<kind>.png       rgb = how much lighter or darker than the player's colour a place is (half = the same),
                        or its own colour where nobody chooses one. a = trim on clothes, iris in the eyes.
person_<kind>_mask.png  which chosen colour lies there: r skin, g top, b shorts, a hair.

Eyes, brows and mouth are painted here: the generator gets them nearly right, and nearly right is
what makes a face look wrong. The figures stand in a T-pose; the game poses them at run time, so a
rider reacts to the wave instead of playing a clip.
"""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import iww_common as c
import iww_skins as skins

# Heights and half widths in metres. Both are athletes; neither is faster.
BUILDS = {
    "male": dict(
        height=1.76, shoulder=.190, chest=(.172, .112), waist=(.138, .092), hip=(.158, .108), thigh=.082, calf=.056,
        arm=.047, neck=.056, head=(.076, .096, .118), jaw=.90, bust=0.0, hair="short"),
    "female": dict(
        height=1.66, shoulder=.166, chest=(.150, .102), waist=(.118, .082), hip=(.166, .112), thigh=.082, calf=.052,
        arm=.040, neck=.046, head=(.072, .092, .113), jaw=.80, bust=.018, hair="long"),
}

DOWN = (0, 0, -1)
UP = (0, 0, 1)


def helmet(b, k):
    """A river helmet: a deep shell, a rolled rim and two rows of vents."""
    m = c.Mesh(c.CINDEX)
    hx, hy, _ = b["head"]
    z = 1.645 * k
    center, size = Vector((0, .010 * k, z + .022 * k)), Vector((hx * 1.24 * k, hy * 1.24 * k, .128 * k))
    shell = m.blob(center, 1.0, "helmet", 3, squash=tuple(size))
    # Pull the rim to one line instead of cutting the triangles into teeth.
    rim = lambda y: z + (.036 * k if y < -.015 * k else (.036 - .92 * min(max(y / k + .015, 0), .085)) * k)
    gone = [f for f in shell if all(v.co.z < rim(v.co.y) for v in f.verts)]
    c.bmesh.ops.delete(m.bm, geom=gone, context="FACES")
    edge = [v for v in m.bm.verts if any(e.is_boundary for e in v.link_edges)]
    for v in edge:
        v.co.z = rim(v.co.y)
        flat = Vector(((v.co.x - center.x) / size.x, (v.co.y - center.y) / size.y))
        height = min(.98, abs(v.co.z - center.z) / size.z)
        flat = flat.normalized() * math.sqrt(1 - height * height) * 1.03
        v.co.x, v.co.y = center.x + flat.x * size.x, center.y + flat.y * size.y

    def vent(around, up, width, height):
        n = Vector((math.sin(around) * math.cos(up), -math.cos(around) * math.cos(up), math.sin(up)))
        p = center + Vector((n.x * size.x, n.y * size.y, n.z * size.z))
        out = Vector((n.x / size.x, n.y / size.y, n.z / size.z)).normalized()
        side = Vector((0, 0, 1)).cross(out).normalized()
        rise = out.cross(side)
        ring = [p + out * .0016 * k + (side * math.cos(t) * width + rise * math.sin(t) * height) * k for t in (math.tau * i / 10 for i in range(10))]
        m.add([p + out * .0010 * k] + ring, [(0, i + 1, (i + 1) % 10 + 1) for i in range(10)], "buckle")

    for x in (-1, 1):
        for around, up, w, h in ((.30, .62, .0075, .0062), (.95, .60, .0085, .0062), (1.65, .58, .0085, .0062), (2.35, .55, .0080, .0062), (.62, 1.02, .0070, .0055), (1.9, 1.02, .0070, .0055), (2.75, .20, .0075, .0060)):
            vent(x * around, up, w, h)
        m.tube([(x * hx * 1.13 * k, -.004 * k, z + .012 * k), (x * hx * 1.04 * k, -.012 * k, z - .045 * k), (x * hx * .86 * k, -.034 * k, z - .090 * k), (0, -.048 * k, z - .122 * k)], .0052 * k, "vest_strap", 5)
        m.tube([(x * hx * 1.10 * k, .050 * k, z - .008 * k), (x * hx * 1.04 * k, -.012 * k, z - .045 * k)], .0042 * k, "vest_strap", 5)
    m.box((.022 * k, .010 * k, .014 * k), (0, -.050 * k, z - .122 * k), "buckle", bevel=.002)
    return m


def vest(b, k):
    """A river vest: padded panels, three belts with buckles, a zip and a whistle."""
    m = c.Mesh(c.CINDEX)
    cx, cy = b["chest"]
    wx, wy = b["waist"]
    bust = b["bust"]
    # One row of numbers makes the shell, and the belts lie on it wherever they are put.
    rows = [(1.040, -.002, wx * 1.24, wy * 1.40), (1.060, -.002, wx * 1.33, wy * 1.56), (1.16, -.004, (wx + cx) * .5 * 1.25, (wy + cy) * .5 * 1.52 + bust * .4), (1.25, -.006, cx * 1.16, cy * 1.43 + bust),
            (1.33, -.004, cx * 1.09, cy * 1.38 + bust * .6), (1.385, .002, cx * .90, cy * 1.24), (1.415, .006, cx * .70, cy * 1.10)]
    m.loft([((0, y * k, z * k), UP, rx * k, ry * k, (0, -1, 0)) for z, y, rx, ry in rows], "vest", 28, cap=False, squash=.72)

    def around(z, angle, out=0.0):
        for (z0, y0, x0, d0), (z1, y1, x1, d1) in zip(rows, rows[1:]):
            if z <= z1:
                break
        t = min(1, max(0, (z - z0) / (z1 - z0)))
        y, rx, ry = y0 + (y1 - y0) * t, x0 + (x1 - x0) * t + out, d0 + (d1 - d0) * t + out
        ca, sa = math.cos(angle), math.sin(angle)
        return Vector((math.copysign(abs(ca) ** .72, ca) * rx, y + math.copysign(abs(sa) ** .72, sa) * ry, z)) * k

    def belt(z, half, color):
        loops = []
        for dz, out in ((-half, .001), (-half, .006), (half, .006), (half, .001)):
            loops.append([around(z + dz, math.tau * i / 32, out) for i in range(32)])
        verts = [v for loop in loops for v in loop]
        faces = [(r * 32 + i, r * 32 + (i + 1) % 32, (r + 1) * 32 + (i + 1) % 32, (r + 1) * 32 + i) for r in range(3) for i in range(32)]
        m.add(verts, faces, color)

    front = -math.pi / 2
    for z in (1.095, 1.180, 1.290):
        belt(z, .0125, "webbing")
        at = around(z, front, .010)
        m.box((.046 * k, .013 * k, .030 * k), tuple(at), "buckle", bevel=.003)
        for x in (-1, 1):
            m.box((.012 * k, .012 * k, .034 * k), tuple(around(z, front + x * .95, .006)), "buckle", bevel=.002)
    zip_ = [around(z, front, .004) for z in (1.045, 1.10, 1.17, 1.25, 1.33, 1.385, 1.412)]
    m.tube(zip_, .0050 * k, "vest_strap", 5)
    for x in (-1, 1):
        strap = [(x * .088 * k, -(cy * 1.24 + bust * .5) * k, 1.372 * k), (x * .094 * k, -(cy * .86) * k, 1.436 * k), (x * .094 * k, -.030 * k, 1.470 * k), (x * .094 * k, .040 * k, 1.470 * k), (x * .090 * k, cy * .92 * k, 1.430 * k), (x * .085 * k, cy * 1.20 * k, 1.372 * k)]
        m.tube(strap, .023 * k, "vest", 8)
        for low, high, color in ((0, 2, "webbing"),):
            for a, e in zip(strap[low:high + 1], strap[low + 1:high + 1]):
                a, e = Vector(a), Vector(e)
                way = (e - a).normalized()
                lift = Vector((1, 0, 0)).cross(way)
                lift = (lift if lift.z > 0 or lift.y < 0 else -lift).normalized() * .0245 * k
                w = Vector((.013 * k, 0, 0))
                m.add([a - w + lift, a + w + lift, e + w + lift, e - w + lift], [(0, 1, 2, 3)], color)
        at = Vector(strap[1]) + Vector((0, -.020, .012)) * k
        m.box((.034 * k, .014 * k, .024 * k), tuple(at), "buckle", rot=(-.7, 0, 0), bevel=.003)
    # The whistle hangs from the left shoulder, where either hand finds it.
    hook = around(1.345, front + .62, .012)
    m.tube([hook + Vector((0, .004, .020)) * k, hook], .0022 * k, "whistle", 4)
    m.box((.016 * k, .013 * k, .036 * k), tuple(hook - Vector((0, 0, .020 * k))), "whistle", bevel=.003)
    return m


BONES = [
    ("Hips", None, "Spine"), ("Spine", "Hips", "Chest"), ("Chest", "Spine", "Neck"), ("Neck", "Chest", "Head"), ("Head", "Neck", "HeadEnd"),
]
for _s in ("L", "R"):
    BONES += [
        ("Clavicle." + _s, "Chest", "UpperArm." + _s), ("UpperArm." + _s, "Clavicle." + _s, "LowerArm." + _s), ("LowerArm." + _s, "UpperArm." + _s, "Hand." + _s),
        ("Hand." + _s, "LowerArm." + _s, "HandEnd." + _s), ("UpperLeg." + _s, "Hips", "LowerLeg." + _s), ("LowerLeg." + _s, "UpperLeg." + _s, "Foot." + _s),
        ("Foot." + _s, "LowerLeg." + _s, "Toe." + _s), ("Toe." + _s, "Foot." + _s, "ToeEnd." + _s),
    ]


def skeleton(name, j):
    data = bpy.data.armatures.new(name)
    rig = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for bone, parent, end in BONES:
        e = data.edit_bones.new(bone)
        e.head, e.tail = j[bone], j[end]
        if parent:
            e.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def attach(obj, rig, bone):
    """Rigid parts ride one bone and need no skinning."""
    group = obj.vertex_groups.new(name=bone)
    group.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    obj.parent = rig
    modifier = obj.modifiers.new("rig", "ARMATURE")
    modifier.object = rig


SIZE = 1024

# Where things are on the generated figures, in their own metres above the soles: the height of the
# eyes, brows and mouth, half the distance between the eyes, half the mouth, the hems.
FEATURES = {
    "male": dict(eye=1.5835, brow=1.6085, mouth=1.5225, apart=.0425, smile=.034, lid=(.0158, .0082), thick=.0064, arch=.0030,
                 lips=((.90, .66, .62), (.92, .70, .66)), full=(.0050, .0072), collar=1.440, knee=.52, lash=.0017, hairline=1.655, ear=.094, ankle=.212),
    "female": dict(eye=1.6040, brow=1.6290, mouth=1.5425, apart=.0420, smile=.027, lid=(.0168, .0096), thick=.0048, arch=.0050,
                   lips=((1.02, .50, .52), (1.06, .56, .57)), full=(.0062, .0088), collar=1.470, knee=.62, lash=.0028, hairline=1.680, ear=.086, ankle=.138),
}


def measure(points, height):
    """Joints of a figure in a T-pose, from slices through it."""
    k = height / 1.76

    def slice_(z, side=0, half=.012, reach=9.0):
        p = points[abs(points[:, 2] - z * height) < half]
        p = p[abs(p[:, 0]) < reach]
        return p[p[:, 0] * side > .004] if side else p

    def middle(p):
        return (p.min(0) + p.max(0)) / 2

    j = {}
    for name, z in (("Hips", .555), ("Spine", .615), ("Chest", .700), ("Neck", .838), ("Head", .872), ("HeadEnd", 1.0)):
        y = middle(slice_(min(z, .96), reach=.15 * k))[1]
        j[name] = Vector((0, y, z * height))
    for side, x in (("L", 1), ("R", -1)):
        arm = points[(points[:, 0] * x > 0) & (points[:, 2] > .66 * height)]
        across = lambda at: middle(arm[abs(arm[:, 0] * x - at) < .014])
        tip = (arm[:, 0] * x).max()
        shoulder, wrist = .172 * k, tip - .182 * k
        elbow = shoulder + (wrist - shoulder) * .515
        at = lambda d, lift=0.0: Vector((x * d, across(d)[1], across(d)[2] + lift))
        j["UpperArm." + side] = Vector((x * shoulder, across(.215 * k)[1], across(.215 * k)[2] + .012 * k))
        j["Clavicle." + side] = Vector((x * .03 * k, j["Neck"].y, j["UpperArm." + side].z + .012 * k))
        j["LowerArm." + side], j["Hand." + side], j["HandEnd." + side] = at(elbow), at(wrist), at(tip - .075 * k)
        leg = lambda z: middle(slice_(z, x))
        hip, knee, ankle = leg(.44), leg(.285), leg(.055)
        j["UpperLeg." + side] = Vector((x * .092 * k, j["Hips"].y, .525 * height))
        j["LowerLeg." + side] = Vector((knee[0], knee[1] - .010 * k, .285 * height))
        j["Foot." + side] = Vector((ankle[0], ankle[1], .050 * height))
        sole = points[(points[:, 0] * x > 0) & (points[:, 2] < .03 * height)]
        front = sole[sole[:, 1] < sole[:, 1].min() + .03 * k].mean(0)
        heel = j["Foot." + side]
        j["Toe." + side] = Vector((heel.x + (front[0] - heel.x) * .62, heel.y + (front[1] - heel.y) * .62, .018 * height))
        j["ToeEnd." + side] = Vector((front[0], front[1], .014 * height))
    return j, k


def cloud(x, y):
    """Megamendung, the rain clouds of Cirebon: puffs of a cloud in one outline, repeated inwards in
    ever lighter bands. Returns the band, 0 for the sky between and 1 for the heart, and its rim."""
    row = np.floor(y)
    qx, qy = (x + row * .5) % 1 - .5, y % 1 - .5
    px, py = qx * np.where(row % 2 < .5, 1, -1), qy
    d = np.hypot(px * .86 + .02, py + .05) - .23
    for cx, cy, r in ((-.22, .05, .15), (.21, .03, .17), (.05, -.23, .14), (.33, .17, .08), (-.05, .19, .12)):
        d = np.minimum(d, np.hypot(px - cx, py - cy) - r)
    bands = np.clip(-d / .052, 0, 4)
    return np.ceil(bands) * .25, abs(bands % 1 - .5) * 2


class Paint:
    """The two textures while they are being painted: colour, trim and the four masks per texel."""

    def __init__(self, count):
        self.rgb = np.full((count, 3), .5)
        self.trim = np.zeros((count, 1))
        self.mask = np.zeros((count, 4))

    def lay(self, weight, rgb, mask=(0, 0, 0, 0), trim=0.0):
        w = np.clip(weight, 0, 1)[:, None]
        self.rgb = self.rgb * (1 - w) + np.asarray(rgb) * w
        self.mask = self.mask * (1 - w) + np.asarray(mask) * w
        self.trim = self.trim * (1 - w) + trim * w


SKIN, TOP, SHORTS, HAIR = (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)


def paint_face(paint, sheet, normal, f, k, scale, clean):
    """Eyes, brows and a closed smile, drawn from the front."""
    x, z = sheet.position[:, 0] / scale, sheet.position[:, 2] / scale
    front = skins.smooth(.05, .30, -normal[:, 1]) * (sheet.position[:, 1] < 0)
    soft = .0005
    step = lambda d: skins.smooth(-soft, soft, d)

    # The mouth, the brows and the eyes the generator painted go under plain skin first.
    near = np.maximum.reduce([
        1 - skins.smooth(.75, 1.25, np.hypot((abs(x) - f["apart"]) / .034, (z - f["eye"] - .006) / .032)),
        1 - skins.smooth(.75, 1.25, np.hypot(x / (f["smile"] + .016), (z - f["mouth"]) / .020)),
    ]) * front
    paint.lay(near, clean * .5, SKIN)

    w, h = f["lid"]
    u, v = (abs(x) - f["apart"]) / w, z - f["eye"]
    tilt = u * .0011
    dome = np.sqrt(np.clip(1 - u * u, 0, 1))
    upper, lower = h * dome ** .85 * (1 - .12 * u) + tilt, -h * .74 * dome ** 1.1 + tilt
    span = step((1 - abs(u)) * w)
    inside = np.minimum(step(upper - v), step(v - lower)) * span * front
    # A shaded lid above, the fold over it, then the eye itself.
    fold = np.exp(-((v - upper - h * .42) / .0010) ** 2) * skins.smooth(1.05, .6, abs(u)) * front
    paint.lay(fold * .45, clean * .20, SKIN)
    paint.lay(np.exp(-((v - lower + .0012) / .0014) ** 2) * span * front * .22, clean * .26, SKIN)
    white = np.array([.62, .58, .54]) * (.62 + .38 * skins.smooth(h * .9, -h * .3, v))[:, None]
    paint.lay(inside, white)
    dx, dy = abs(x) - f["apart"] + .0006, v - .0006
    r = np.hypot(dx, dy)
    radius = h * 1.06
    ring = .34 + .30 * skins.smooth(radius, radius * .5, r)
    paint.lay(step(radius - r) * inside, np.repeat(ring[:, None], 3, 1), trim=1.0)
    paint.lay(step(radius * .47 - r) * inside, (.004, .003, .003))
    paint.lay(np.exp(-((r - radius) / .0006) ** 2) * inside * .75, (.010, .008, .008))
    paint.lay(skins.smooth(upper - .0030, upper, v) * inside * .55, (.02, .015, .012))
    glint = step(.0016 - np.hypot(x - np.sign(x) * f["apart"] - .0026, v - .0032))
    paint.lay(glint * inside, (.95, .95, .95))
    flick = np.clip(u, 0, 1.25) ** 3 * f["lash"] * 1.1
    line = np.exp(-((v - upper - .0002 - flick * .5) / (f["lash"] * (.55 + .5 * np.clip(u + .4, 0, 1)))) ** 2) * skins.smooth(1.12, .96, abs(u))
    paint.lay(line * front, (.008, .006, .005))
    paint.lay(np.exp(-((v - lower) / .0006) ** 2) * span * front * .5, (.05, .03, .025))

    # Brows: full towards the nose, thin towards the temple.
    t = (abs(x) - f["apart"] + .0205) / .0430
    at = f["brow"] + f["arch"] * np.sin(np.clip(t, 0, 1) * 2.5) - .0030 * np.clip(t, 0, 1) ** 2
    half = f["thick"] * .5 * np.clip(1.05 - .75 * np.clip(t, 0, 1) ** 1.6, .2, 1) * skins.smooth(-.02, .14, t)
    brow = skins.smooth(half + .0009, half - .0007, abs(z - at)) * skins.smooth(-.02, .06, t) * skins.smooth(1.02, .88, t) * front
    grain = .82 + .18 * np.sin((x * .8 + z * np.sign(x)) * 5200)
    paint.lay(brow * .94 * grain, (.32, .32, .32), HAIR)

    # Lips and the line between them, a little higher at the corners.
    s = x / f["smile"]
    line_z = f["mouth"] + .0042 * s * s + .0006 * np.exp(-(x / .004) ** 2)
    body = np.sqrt(np.clip(1 - s * s, 0, 1))
    top_ = f["full"][0] * body ** 1.1 * (1 - .28 * np.exp(-(x / .0038) ** 2) + .16 * np.exp(-((abs(x) - .0068) / .0045) ** 2))
    low = f["full"][1] * body ** .8
    d = z - line_z
    soft = .0008
    paint.lay(step(top_ - d) * step(d) * step(f["smile"] - abs(x)) * front * .85, np.array(f["lips"][0]) * .5 * .88, SKIN)
    paint.lay(step(d + low) * step(-d) * step(f["smile"] - abs(x)) * front * .85, np.array(f["lips"][1]) * .5 * (1 + .22 * np.exp(-((d + low * .45) / .0022) ** 2) * np.exp(-(s / .5) ** 2))[:, None], SKIN)
    reach = skins.smooth(1.10, .92, abs(s))
    paint.lay(np.exp(-(d / .00085) ** 2) * reach * front * .9, (.10, .045, .04), SKIN)
    paint.lay(np.exp(-np.hypot((abs(x) - f["smile"] * 1.03) / .0024, (d - .0002) / .0022) ** 2) * front * .45, (.22, .16, .15), SKIN)
    paint.lay(np.exp(-((d + low + .0022) / .0022) ** 2) * np.exp(-(s / .55) ** 2) * front * .28, clean * .30, SKIN)


def paint_body(kind, source, sheet, j, k, scale):
    """Sorts every texel by what it shows, and keeps only the light and dark of its colour."""
    f = FEATURES[kind]
    index, part = source.nearest(sheet.position)
    color, normal = source.color(index, part), source.normal(index, part)
    p = sheet.position / scale
    x, y, z = p.T
    r, g, b = color.T
    light = color @ (.3, .55, .15)
    blue, green = b > 1.35 * np.maximum(r, g), g > 1.5 * np.maximum(r, b)
    wrist = abs(j["Hand.L"].x) / scale
    head = z > f["collar"] - .012
    arm = (abs(x) > .20) & (z > 1.0)
    face = (np.hypot(x / .074, (z - f["eye"] + .02) / (f["hairline"] - f["eye"] + .02)) < 1) & (normal[:, 1] < -.15)
    # The part in the hair is a bright line that makes a crown look split.
    crown = head & (z > f["hairline"] + .012)

    kinds = np.full(len(z), 4)
    # Shadows are painted into the source, so dark is only hair where hair can grow: not on ears or throat.
    ear = (abs(x) > f["ear"]) & (abs(z - f["eye"] + .022) < .042)
    grows = ((z > f["eye"] + .002) | ((y > .035) & (z > f["mouth"] - .012))) & ~ear
    kinds[head] = np.where(z[head] < f["collar"], 1, np.where((light[head] < .055) & grows[head], 3, 0))
    kinds[head & face] = 0
    kinds[crown] = 3
    kinds[arm] = np.where(blue[arm] | (abs(x[arm]) < wrist - .02), 1, 0)
    torso = ~head & ~arm & (z > .72)
    kinds[torso] = np.where(green[torso], 2, 1)
    legs = ~head & ~arm & (z <= .72)
    kinds[legs] = np.where(green[legs] | (z[legs] > f["knee"] + .03), 2, np.where(z[legs] > f["ankle"], 4, 0))
    hot = soften_kinds(sheet, kinds)

    paint = Paint(len(z))
    paint.mask = hot[:, :4].copy()
    tone = np.empty_like(color)
    for i, keep in ((0, .55), (1, .40), (2, .45), (3, .60), (4, .40)):
        mine = kinds == i
        if not mine.any():
            continue
        if i == 0:
            usual = np.median(color[mine], 0)
            tone[mine] = np.clip(color[mine] / usual, .55, 1.7) ** keep
        else:
            usual = max(np.median(light[mine]), 1e-3)
            tone[mine] = (np.clip(light[mine] / usual, .55, 1.6) ** keep)[:, None]
    # Bare feet and hands are lit less than a face in the source; level them.
    paint.rgb = tone * .5
    # Leggings are the shorts' colour, a good deal darker.
    paint.rgb = paint.rgb * (1 - .72 * hot[:, 4:5])
    paint.mask[:, 2] += hot[:, 4]

    # Batik on the sleeves: three clouds round the arm, five down its length.
    shoulder = abs(j["UpperArm.L"].x) / scale
    axis = np.interp(abs(p[:, 0]), [abs(j[n + ".L"].x) / scale for n in ("UpperArm", "LowerArm", "Hand")], range(3))
    joints_ = np.array([[j[n + ".L"].y, j[n + ".L"].z] for n in ("UpperArm", "LowerArm", "Hand")]) / scale
    cy, cz = (np.interp(axis, range(3), joints_[:, i]) for i in (0, 1))
    turn = np.arctan2(z - cz, y - cy) / math.tau
    along = (abs(x) - shoulder) / (wrist - shoulder)
    band, rim = cloud(turn * 3, along * 4.8)
    sleeve = hot[:, 1] * (z > 1.15) * (along > 0) * (along < .955)
    cover = np.where(band > .1, .10 + band * .62, 0) * sleeve
    cover = skins.soften(sheet, cover[:, None], 1)[:, 0]
    paint.mask[:, 1] *= 1 - cover
    paint.rgb = np.where((cover > 0)[:, None], paint.rgb * (1 - cover[:, None]) + np.array([.66, .78, .82]) * cover[:, None], paint.rgb)
    line = skins.smooth(.62, .95, rim) * (band > .1) * sleeve * .5
    paint.lay(line, (.84, .90, .92))

    # Trim: collar, cuffs, a stripe down the side of shirt and shorts.
    trim = np.zeros(len(z))
    trim = np.maximum(trim, hot[:, 1] * skins.smooth(f["collar"] - .022, f["collar"] - .019, z) * (abs(x) < .12))
    trim = np.maximum(trim, hot[:, 1] * arm * skins.smooth(.958, .962, along))
    side = abs(y - np.interp(z, [.5, .9, 1.2], [.02, .015, .015]))
    trim = np.maximum(trim, hot[:, 1] * torso * (z < 1.21) * (abs(x) > .10) * skins.smooth(.0195, .0165, side))
    trim = np.maximum(trim, hot[:, 2] * (z > f["knee"]) * (abs(x) > .13) * skins.smooth(.0150, .0120, side))
    paint.trim = trim[:, None]

    # The clean colour of the face: a gentle curve through the good parts of the generated one.
    good = face & (kinds == 0) & (light > np.median(light[face]) * .6)
    basis = lambda q: np.stack([np.ones(len(q)), q[:, 0] ** 2 * 100, (q[:, 2] - f["eye"]) * 10, (q[:, 2] - f["eye"]) ** 2 * 100], 1)
    fit = np.linalg.lstsq(basis(p[good]), tone[good], rcond=None)[0]
    clean = np.clip(basis(p) @ fit, .75, 1.15)
    edge = np.hypot(x / .080, (z - f["eye"] + .02) / (f["hairline"] - f["eye"] + .03))
    calm = skins.smooth(1.05, .70, edge) * skins.smooth(.0, .45, -normal[:, 1]) * .80
    paint.rgb = np.where((hot[:, 0] > .5)[:, None], paint.rgb * (1 - calm[:, None]) + clean * .5 * calm[:, None], paint.rgb)
    # Warm cheeks and nose; nobody who spends the day on the water is one colour.
    blush = np.exp(-((abs(x) - .052) / .020) ** 2 - ((z - f["eye"] + .034) / .017) ** 2) + .6 * np.exp(-(x / .013) ** 2 - ((z - f["eye"] + .036) / .012) ** 2)
    paint.rgb *= 1 + (blush * face * (hot[:, 0] > .5))[:, None] * np.array([.10, -.07, -.06])
    paint_face(paint, sheet, normal, f, k, scale, clean)

    open_ = (.50 + .50 * sheet.shade)[:, None]
    paint.rgb *= open_
    return paint


def soften_kinds(sheet, kinds):
    return skins.soften(sheet, np.eye(5)[kinds], 1)


def hair_piece(style, b, k, tree, top):
    """What a hairstyle adds to the short, tight hair everybody has on the body itself."""
    m = c.Mesh(c.CINDEX)
    hit = tree.ray_cast(Vector((0, 1, top - .052 * k)), Vector((0, -1, 0)))[0]
    if style == "long":
        # A high ponytail: nothing in the eyes when the lip comes down.
        base = hit + Vector((0, .004, 0)) * k
        m.torus(tuple(base + Vector((0, .004, 0)) * k), .020 * k, .009 * k, "top_accent", "Y", 14, 7)
        m.loft([(base - Vector((0, .012, 0)) * k, (0, 1, .3), .018 * k, .018 * k), (base + Vector((0, .010, .002)) * k, (0, 1, .1), .021 * k, .020 * k), (base + Vector((0, .042, .000)) * k, (0, 1, -.6), .034 * k, .030 * k),
                (base + Vector((0, .066, -.050)) * k, (0, .3, -1), .039 * k, .031 * k), (base + Vector((0, .066, -.120)) * k, (0, -.05, -1), .036 * k, .027 * k),
                (base + Vector((0, .054, -.190)) * k, (0, -.2, -1), .024 * k, .017 * k), (base + Vector((0, .040, -.245)) * k, (0, -.25, -1), .005 * k, .004 * k)], "hair", 14)
    elif style == "bun":
        base = hit + Vector((0, .016, .004)) * k
        m.blob(tuple(base), .040 * k, "hair", 3, rough=.10, scale=3, seed=9, squash=(1.05, .85, 1.0))
        m.torus(tuple(hit + Vector((0, .002, 0)) * k), .028 * k, .008 * k, "top_accent", "Y", 14, 6)
    elif style == "hijab":
        # A sport hijab: close at the face, a band around it in the second colour.
        hx, hy, _ = b["head"]
        size = Vector((hx * 1.17, hy * 1.17, .124)) * k
        middle = Vector((0, .014, 1.657)) * k
        around, deep = 36, 11
        rings = []
        for r in range(deep + 1):
            ring = []
            for i in range(around):
                a = math.tau * i / around
                u, w = .061 * k * math.cos(a) / size.x, (.075 * k * math.sin(a) - .028 * k) / size.z
                edge, turn = math.asin(min(math.hypot(u, w), .97)), math.atan2(w, u)
                way = 0 if r == 0 else .10 if r == 1 else .10 + (r - 1) / (deep - 1) * (math.pi - .14 - edge - .10)
                p = edge + way
                ring.append(m.bm.verts.new(middle + Vector((math.sin(p) * math.cos(turn) * size.x, -math.cos(p) * size.y, math.sin(p) * math.sin(turn) * size.z))))
            rings.append(ring)
        for r, (one, two) in enumerate(zip(rings, rings[1:])):
            m._tag([m.bm.faces.new((one[i], one[(i + 1) % around], two[(i + 1) % around], two[i])) for i in range(around)], "top_accent" if r == 0 else "top")
        m._tag([m.bm.faces.new(rings[-1])], "top")
    return m


def scarf(low, chin, neck, tree, k):
    """The part of a hijab around the neck. It turns with the neck, inside the part on the head."""
    m = c.Mesh(c.CINDEX)
    levels = [low - .016 * k, low + .004 * k, (low + chin) / 2, chin, chin + .035 * k]
    m.loft([((0, neck.y, z), (0, 0, 1), .046 * k, .046 * k, (0, -1, 0)) for z in levels], "top", 28, cap=False)
    o = m.finish("hair_hijab_neck", sharp=70, rays=12)
    push(o, tree, Vector((0, neck.y, 0)), .006, flat=True, limit=.05)
    skins.relax(o)
    push(o, tree, Vector((0, neck.y, 0)), .005, flat=True, limit=.05)
    return o


def bring(obj, frame):
    """Moves a part from the head it was drawn for to the head it is worn on."""
    for v in obj.data.vertices:
        v.co = frame(v.co)
    obj.data.update()


def push(obj, tree, center, clearance, flat=False, limit=.06):
    """Keeps a worn thing outside the body."""
    for v in obj.data.vertices:
        heart = Vector((0, center.y, v.co.z)) if flat else center
        out = v.co - heart
        size = out.length
        if size < 1e-4:
            continue
        way = out / size
        hit = tree.ray_cast(heart + way * .6, -way, .6)[0]
        if hit is not None:
            want = (hit - heart).length + clearance
            if size < want < size + limit:
                v.co = heart + way * want
    obj.data.update()


def tree_of(*objects, keep=None):
    points, faces = [], []
    for o in objects:
        base = len(points)
        points += [v.co.copy() for v in o.data.vertices]
        faces += [[base + i for i in p.vertices] for p in o.data.polygons if keep is None or keep(p.center)]
    return BVHTree.FromPolygons(points, faces)


def bind(obj, rig):
    """Heat weights: the generated bodies are one closed skin, which is what they need."""
    skins.only(obj)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    skins.only(obj)
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    bare = sum(1 for v in obj.data.vertices if not v.groups)
    if bare:
        raise RuntimeError(f"{obj.name}: {bare} vertices have no bone")


def character(kind, out, pictures):
    b = BUILDS[kind]
    height = b["height"]
    scales = []

    def stand(points):
        points = points.copy()
        points[:, 2] -= points[:, 2].min()
        scales.append(height / points[:, 2].max())
        points *= scales[0]
        points[:, 0] -= (points[:, 0].max() + points[:, 0].min()) / 2
        return points

    source = skins.Source(kind, stand)
    scale = scales[0]
    f = FEATURES[kind]
    j, k = measure(source.points, height)
    whole = source.thinned("body", 9600)
    points = skins.vertices(whole.data)
    middle = points[skins.triangles(whole.data)].mean(1) / scale
    normal = np.empty(len(whole.data.polygons) * 3)
    whole.data.polygons.foreach_get("normal", normal)
    normal = normal.reshape(-1, 3)
    face = (normal[:, 1] < -.25) & (abs(middle[:, 0]) < .083) & (middle[:, 2] > f["mouth"] - .055) & (middle[:, 2] < f["hairline"] + .01) & (middle[:, 1] < 0)
    skins.unwrap(whole, face, boost=2.7)
    sheet = skins.Sheet(whole.data, SIZE, c.occlusion(whole.data, 20, .20 * k))
    paint = paint_body(kind, source, sheet, j, k, scale)
    skins.write_png(os.path.join(pictures, f"person_{kind}.png"), sheet.image(np.concatenate([skins.srgb(paint.rgb), paint.trim], 1)))
    skins.write_png(os.path.join(pictures, f"person_{kind}_mask.png"), sheet.image(paint.mask))
    skins.shade_like(whole, source)

    rig = skeleton("rig", j)
    bind(whole, rig)

    # The head the hats were drawn for, and the one they go on.
    tree = tree_of(whole)
    skull = source.points[(abs(source.points[:, 2] - .945 * height) < .012)]
    chin, top = (f["mouth"] - .058) * scale, height
    wide, deep = np.percentile(abs(skull[:, 0]), 97), (skull[:, 1].min(), skull[:, 1].max())
    hx, hy, _ = b["head"]
    old_low, old_high = (1.645 - .108) * k, (1.645 + .108) * k
    to = lambda p: Vector((p.x * wide / (hx * k), deep[0] + (p.y + hy * k) / (2 * hy * k) * (deep[1] - deep[0]), chin + (p.z - old_low) / (old_high - old_low) * (top - chin)))
    heart = Vector((0, sum(deep) / 2, chin + (top - chin) * .55))

    extras = []
    for style in ("long", "bun", "hijab"):
        o = hair_piece(style, b, k, tree, top).finish("hair_" + style, sharp=70, rays=12)
        if style == "hijab":
            bring(o, to)
            # Only the head counts: the shoulders would draw the cloth under the chin down in spikes.
            head = tree_of(whole, keep=lambda p: p.z > chin - .004 * k)
            for clearance in (.007, .006):
                push(o, head, heart, clearance)
                skins.relax(o)
            push(o, head, heart, .005)
            veil = o
            extras.append((scarf(f["collar"] * scale, chin, j["Neck"], tree, k), "Neck"))
        extras.append((o, "Head"))
    hat = helmet(b, k).finish("helmet", sharp=40, rays=12)
    bring(hat, to)
    push(hat, tree_of(whole, veil), heart, .008)
    extras.append((hat, "Head"))
    jacket = vest(b, k).finish("vest", sharp=50, rays=12)
    push(jacket, tree_of(whole, keep=lambda p: abs(p.x) < .185 * k and p.z < 1.47 * k), Vector((0, j["Chest"].y, 0)), .014, flat=True, limit=.09)
    extras.append((jacket, "Chest"))
    for o, bone in extras:
        attach(o, rig, bone)
    objects = [rig, whole] + [o for o, _ in extras]
    gear, skin = c.material("palette_character", c.CHARACTER), bpy.data.materials.get("person") or bpy.data.materials.new("person")
    for o in objects[1:]:
        o.data.materials.clear()
        o.data.materials.append(skin if o is whole else gear)
    c.export(objects, os.path.join(out, f"char_{kind}.glb"), skins=True)

    # The same person for crews, rivals and villagers, at a third of the triangles.
    light = whole.copy()
    light.data = whole.data.copy()
    bpy.context.scene.collection.objects.link(light)
    light.modifiers.clear()
    skins.thin(light, 3000)
    skins.shade_like(light, source)
    armature = light.modifiers.new("rig", "ARMATURE")
    armature.object = rig
    whole.name, light.name = "body_full", "body"
    c.export([rig, light] + objects[2:], os.path.join(out, f"char_{kind}_lite.glb"), skins=True)
    light.name, whole.name = "body_light", "body"
    count = c.triangles(light)
    bpy.data.objects.remove(light, do_unlink=True)
    return objects, f"lite:{count} " + " ".join(f"{o.name}:{c.triangles(o)}" for o in objects[1:])


def build(out, pictures):
    c.clear_scene()
    report = []
    for i, kind in enumerate(BUILDS):
        objects, line = character(kind, out, pictures)
        report.append(f"{kind} -> {line}")
        for o in objects:
            o.name = f"{kind}_{o.name}"
        objects[0].location = (i * 1.8, 0, 0)
        for o in objects[1:]:
            style = o.name.split("_", 1)[1].split(".")[0]
            o.hide_viewport = o.hide_render = style.startswith("hair_") and style != "hair_" + BUILDS[kind]["hair"] or style in ("helmet",) or (style == "vest")
    c.write_palette(out)
    return " | ".join(report)

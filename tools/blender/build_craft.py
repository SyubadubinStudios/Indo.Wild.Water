"""Boards, boats and paddles. +Y is forward in the game (Blender -Y), origin at the waterline."""
import math
import os

from mathutils import Matrix, Vector

import iww_common as c

FORWARD = Vector((0, -1, 0))


def board(name, length, width, thickness, nose=0.35, tail=0.6, rocker=0.12, fins=3, swallow=0.0, square=0.0,
          stripes=True, pad=True, sections=22, across=10):
    """nose and tail are the width kept at 8% from each end, as a share of the widest point."""
    m = c.Mesh()
    top, bottom = [], []
    for i in range(sections + 1):
        t = i / sections              # 0 tail, 1 nose
        y = length * (0.5 - t)        # nose towards -Y
        if t > 0.5:
            k = (t - 0.5) / 0.5
            w = (1 - k ** (2.0 + nose * 2.6)) ** (0.9 - nose * 0.35)
        else:
            k = (0.5 - t) / 0.5
            w = max((1 - k ** (2.4 + tail * 3.0)) ** 0.75, square * 0.9 if t > 0 else square)
        w = max(w, 0.02) * width / 2
        lift = rocker * (max(0, t - 0.55) / 0.45) ** 2.2 + rocker * 0.32 * (max(0, 0.3 - t) / 0.3) ** 2
        thick = thickness * (0.35 + 0.65 * math.sin(math.pi * min(max(t * 0.92 + 0.05, 0), 1)) ** 0.6)
        row_t, row_b = [], []
        for j in range(across + 1):
            s = j / across * 2 - 1
            x = w * math.sin(s * math.pi / 2)
            dome = math.cos(s * math.pi / 2)
            cut = 0.0
            if swallow and t < 0.12:
                cut = -swallow * (1 - abs(s)) * (0.12 - t) / 0.12
            row_t.append((x, y + cut, lift + thick * (0.42 + 0.58 * dome ** 0.55) - thickness * 0.35))
            row_b.append((x, y + cut, lift + thick * 0.42 * (1 - dome ** 0.4) - thickness * 0.35))
        top.append(row_t)
        bottom.append(row_b)

    def sheet(rows, flip, color_at):
        n = across + 1
        for i in range(sections):
            for j in range(across):
                a, b = i * n + j, (i + 1) * n + j
                face = (a, b, b + 1, a + 1) if not flip else (a, a + 1, b + 1, b)
                verts = [v for row in rows for v in row]
                yield face, color_at(i / sections, abs((j + 0.5) / across * 2 - 1)), verts

    def top_color(t, s):
        if pad and t < 0.24 and s < 0.8:
            return "craft_deck"
        if stripes and s < 0.12:
            return "craft_accent"
        if stripes and 0.60 < t < 0.72:
            return "craft_primary"
        return "craft_secondary"

    def bottom_color(t, s):
        return "craft_primary" if s > 0.35 or t > 0.8 else "craft_accent"

    for rows, flip, color in ((top, False, top_color), (bottom, True, bottom_color)):
        by_color = {}
        verts = None
        for face, name_, verts in sheet(rows, flip, color):
            by_color.setdefault(name_, []).append(face)
        for name_, faces in by_color.items():
            used = sorted({i for f in faces for i in f})
            remap = {old: new for new, old in enumerate(used)}
            m.add([verts[i] for i in used], [tuple(remap[i] for i in f) for f in faces], name_)

    c.bmesh.ops.remove_doubles(m.bm, verts=m.bm.verts, dist=0.0008)
    if fins:
        spread = width * 0.30
        spots = {1: [(0, 0.10, 0.20)], 2: [(-spread, 0.14, 0.12), (spread, 0.14, 0.12)],
                 3: [(0, 0.06, 0.115), (-spread, 0.16, 0.115), (spread, 0.16, 0.115)]}[fins]
        for x, t, size in spots:
            y = length * (0.5 - t)
            z = -thickness * 0.33
            verts = [(x - .004, y, z), (x - .004, y - size, z), (x, y + size * .35, z - size), (x + .004, y, z), (x + .004, y - size, z)]
            m.add(verts, [(0, 2, 1), (3, 4, 2), (0, 3, 2), (1, 2, 4)], "craft_deck")
    return m.finish(name, sharp=50, ground=False)


def raft(name, length, width, tube, thwarts, color="craft_primary", rescue=False):
    m = c.Mesh()
    # Outer tube: straight sides with upturned bow and stern.
    path, n = [], 40
    for i in range(n):
        a = math.tau * i / n
        ca, sa = math.cos(a), math.sin(a)
        x = math.copysign(abs(ca) ** 0.62, ca) * (width / 2 - tube)
        y = math.copysign(abs(sa) ** 0.78, sa) * (length / 2 - tube)
        lift = 0.34 * max(0, (abs(y) / (length / 2) - 0.55) / 0.45) ** 1.7
        path.append(Vector((x, y, tube * 0.72 + lift)))
    sides = 10
    verts, faces, trim = [], [], []
    for i, p in enumerate(path):
        d = (path[(i + 1) % n] - path[i - 1]).normalized()
        side = d.cross(Vector((0, 0, 1))).normalized()
        up = side.cross(d)
        for j in range(sides):
            b = math.tau * j / sides
            verts.append(p + side * math.cos(b) * tube + up * math.sin(b) * tube)
    for i in range(n):
        for j in range(sides):
            k, l = (i + 1) % n, (j + 1) % sides
            face = (i * sides + j, k * sides + j, k * sides + l, i * sides + l)
            (trim if j in (0, 9) else faces).append(face)
    m.add(verts, faces, color)
    m.add(verts, trim, "craft_accent")
    # Floor, thwarts, rope.
    m.box((width - tube * 2.6, length - tube * 3.4, 0.10), (0, 0, tube * 0.42), "craft_deck", bevel=0.03)
    for y in thwarts:
        m.loft([((-width / 2 + tube * 1.2, y, tube * .95), (1, 0, 0), tube * .66, tube * .66),
                ((width / 2 - tube * 1.2, y, tube * .95), (1, 0, 0), tube * .66, tube * .66)], "craft_secondary", 10)
    rope = []
    for i in range(0, n + 1, 1):
        p = path[i % n]
        out = Vector((p.x, p.y, 0)).normalized()
        sag = 0.045 * math.sin(i * math.pi / 2.5) ** 2
        rope.append(p + out * (tube * 0.98) + Vector((0, 0, tube * 0.30 - sag)))
    m.tube(rope, 0.014, "white", 4, cap=False)
    if rescue:
        m.box((width * .5, .5, .30), (0, length * .30, tube + .22), "metal_dark", bevel=.04)
        m.box((.34, .30, .50), (0, length / 2 + .10, tube + .16), "black", bevel=.05)
        m.cylinder((0, length / 2 + .12, tube - .5), (0, length / 2 + .12, tube + .0), .05, .05, "metal_dark", 8)
        m.torus((0, length * .10, tube + .42), .28, .07, "white", "Y", 18, 8)
    return m.finish(name, sharp=60, ground=False)


def hull(name, length, width, height, rocker, bow=1.7, stern=1.7, cockpit=(0.30, 0.42), color="craft_primary",
         open_top=False, chine=0.75, sections=22, around=14):
    """A kayak or canoe: superellipse sections shrinking to both ends."""
    m = c.Mesh()
    rows = []
    for i in range(sections + 1):
        t = i / sections * 2 - 1            # -1 stern .. 1 bow
        k = abs(t)
        w = max((1 - k ** (bow if t > 0 else stern)), 0.0) ** 0.62 * width / 2 + 0.012
        h = height * (0.42 + 0.58 * (1 - k ** 3))
        lift = rocker * k ** 2.6
        y = -t * length / 2
        row = []
        for j in range(around):
            a = math.tau * j / around
            ca, sa = math.cos(a), math.sin(a)
            x = math.copysign(abs(ca) ** chine, ca) * w
            z = math.copysign(abs(sa) ** (0.9 if sa > 0 else 0.7), sa) * h / 2
            if sa > 0:
                z *= 0.8 if open_top else 0.95
            row.append(Vector((x, y, z + lift + height * 0.18)))
        rows.append(row)
    top_faces, low_faces, stripe = [], [], []
    verts = [v for row in rows for v in row]
    for i in range(sections):
        for j in range(around):
            l = (j + 1) % around
            face = (i * around + j, i * around + l, (i + 1) * around + l, (i + 1) * around + j)
            mid = (j + 0.5) / around * math.tau
            t = (i + .5) / sections * 2 - 1
            if open_top and math.sin(mid) > 0.35 and abs(t) < 0.86:
                continue
            if math.sin(mid) < -0.05:
                low_faces.append(face)
            elif math.sin(mid) < 0.40:
                stripe.append(face)
            else:
                top_faces.append(face)
    m.add(verts, low_faces, "craft_secondary" if not open_top else "wood_dark")
    m.add(verts, stripe, "craft_accent" if not open_top else color)
    m.add(verts, top_faces, color)
    c.bmesh.ops.remove_doubles(m.bm, verts=m.bm.verts, dist=0.0008)
    deck = height * 0.18 + height * 0.46
    if not open_top:
        # Cockpit rim, a dark well behind it, and a spray deck over the well.
        m.torus((0, 0.06, deck * 1.02), 1.0, 0.035 / cockpit[0] * 0.5, "craft_deck", "Z", 22, 6)
        for v in m.bm.verts[-22 * 6:]:
            v.co.x *= cockpit[0]
            v.co.y = 0.06 + (v.co.y - 0.06) * cockpit[1]
            v.co.z = deck + (v.co.z - deck * 1.02) * 0.6
        m.blob((0, 0.06, deck - .02), 1.0, "strap", 2, squash=(cockpit[0] * .94, cockpit[1] * .94, .07))
        for y in (-length * .36, length * .36):
            m.torus((0, y, height * .5 + rocker * .42 + .03), .05, .012, "craft_deck", "X", 10, 5)
    else:
        for y in (-length * .22, length * .18):
            m.box((width * .82, .20, .03), (0, y, height * .42), "wood_light", bevel=.008)
        for s in (-1, 1):
            rail = []
            for i in range(2, sections - 1):
                t = i / sections * 2 - 1
                k = abs(t)
                w = max((1 - k ** bow), 0) ** .62 * width / 2 + .012
                rail.append((s * w * .97, -t * length / 2, height * .18 + rocker * k ** 2.6 + height * .28))
            m.tube(rail, .018, "wood_light", 5)
    return m.finish(name, sharp=45, ground=False)


def paddle(name, length, double):
    m = c.Mesh()
    m.cylinder((0, 0, -length / 2 + .2), (0, 0, length / 2 - (.2 if double else 0)), .015, .015, "shaft", 8)
    ends = (-1, 1) if double else (-1,)
    for s in ends:
        z0 = s * (length / 2 - .46)
        rings = []
        for t, w, th in ((0, .016, .015), (.18, .055, .012), (.45, .088, .008), (.8, .092, .006), (1, .060, .004)):
            rings.append(((0, 0.012 * math.sin(t * 3), z0 + s * t * .46), (0, 0, s), w, th, (0, 1, 0)))
        m.loft(rings, "blade", 10)
    if not double:
        m.loft([((-.055, 0, length / 2), (1, 0, 0), .016, .014), ((.055, 0, length / 2), (1, 0, 0), .016, .014)], "blade", 8)
    return m.finish(name, sharp=45, ground=False)


def tube_ring(name):
    m = c.Mesh()
    m.torus((0, 0, .10), .44, .20, "rubber", "Z", 26, 12)
    for a in range(0, 360, 60):
        r = math.radians(a)
        m.torus((math.cos(r) * .44, math.sin(r) * .44, .10), .208, .013, "craft_primary", "X" if a % 180 else "Y", 16, 5)
    return m.finish(name, sharp=60, ground=False)


def riverboard(name):
    m = c.Mesh()
    m.loft([((0, .62, .05), (0, -1, 0), .20, .05), ((0, .50, .05), (0, -1, 0), .27, .075), ((0, -.20, .06), (0, -1, 0), .30, .085),
            ((0, -.52, .11), (0, -1, 0), .26, .08), ((0, -.68, .17), (0, -1, 0), .14, .05)], "craft_primary", 14, squash=.7)
    m.box((.40, .60, .02), (0, .12, .145), "craft_deck", bevel=.006)
    for s in (-1, 1):
        m.torus((s * .20, -.36, .16), .07, .018, "strap", "X", 12, 6)
        m.box((.02, .22, .10), (s * .20, .50, -.05), "craft_accent", bevel=.006)
    return m.finish(name, sharp=45, ground=False)


def jukung(name):
    """The outrigger that lines every beach in Bali: hull, two arms, two floats, painted eyes."""
    m = c.Mesh()
    rings = []
    for t, w, h, lift in ((-1, .03, .16, .42), (-.8, .16, .26, .16), (-.4, .27, .34, .02), (0, .29, .36, 0), (.4, .26, .34, .03), (.8, .14, .26, .22), (1, .03, .15, .62)):
        rings.append(((0, -t * 2.5, .16 + lift), (0, -1, 0), w, h))
    m.loft(rings, "white", 14, squash=.85)
    m.box((.34, 3.0, .06), (0, 0, .50), "wood_dark", bevel=.01)
    m.loft([((0, 2.0, .30), (0, -1, 0), .285, .05), ((0, -2.0, .36), (0, -1, 0), .26, .05)], "craft_primary", 12)
    for y in (-1.1, 1.2):
        arc = [(x, y, .62 - .42 * (abs(x) / 1.5) ** 2.2) for x in (-1.5, -1.1, -.6, 0, .6, 1.1, 1.5)]
        m.tube(arc, .035, "craft_accent", 6)
    for s in (-1, 1):
        m.tube([(s * 1.5, 1.9, .16), (s * 1.5, 0, .12), (s * 1.5, -1.9, .20), (s * 1.5, -2.2, .30)], .06, "bamboo", 8)
        m.blob((s * .16, -2.05, .46), .06, "white", 2)
        m.blob((s * .185, -2.07, .46), .03, "black", 1)
    return m.finish(name, sharp=45, ground=False)


def build(out):
    c.clear_scene()
    made = [
        board("shortboard", 1.88, .48, .062, nose=.18, tail=.55, rocker=.13, swallow=.03),
        board("longboard", 2.80, .58, .075, nose=.75, tail=.62, rocker=.10, fins=1),
        board("fish", 1.70, .54, .066, nose=.38, tail=.75, rocker=.08, fins=2, swallow=.14),
        board("gun", 2.45, .48, .072, nose=.02, tail=.12, rocker=.20),
        board("softboard", 2.35, .56, .085, nose=.70, tail=.7, rocker=.10, pad=False),
        board("riverboard_surf", 1.62, .52, .070, nose=.45, tail=.8, rocker=.10, square=.45),
        board("urbanboard", 1.55, .50, .058, nose=.6, tail=.85, rocker=.09, fins=2, square=.6),
        board("fantasyboard", 2.05, .50, .070, nose=.05, tail=.35, rocker=.24, swallow=.24),
        board("bodyboard", 1.08, .56, .068, nose=.9, tail=.95, rocker=.06, fins=0, square=.8, pad=False),
        board("sup", 3.15, .78, .13, nose=.62, tail=.6, rocker=.13, fins=1),
        raft("raft", 4.1, 2.0, .26, (-.75, .15, 1.05)),
        raft("rescueraft", 4.4, 2.05, .27, (-.9, .1), rescue=True),
        hull("kayak_whitewater", 2.55, .66, .38, .26),
        hull("kayak_river", 3.9, .60, .34, .14, bow=1.45, stern=1.45, cockpit=(.27, .46)),
        hull("canoe", 4.9, .86, .52, .22, bow=1.9, stern=1.9, open_top=True, color="wood"),
        riverboard("riverboard"),
        tube_ring("tube"),
        jukung("jukung"),
        paddle("paddle_double", 2.0, True),
        paddle("paddle_single", 1.45, False),
    ]
    report = []
    for obj in made:
        c.export([obj], os.path.join(out, obj.name + ".glb"))
        report.append(f"{obj.name}:{c.triangles(obj)}")
    for i, obj in enumerate(made):
        obj.location = ((i % 7) * 3.2, (i // 7) * 6, 0)
    c.write_palette(out)
    return " ".join(report)

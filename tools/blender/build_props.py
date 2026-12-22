"""Everything along the water: trees, rocks, houses, boats, animals and rubbish. Origin on the ground."""
import math
import os
import random

from mathutils import Matrix, Vector

import iww_common as c

Z = Vector((0, 0, 1))


# ------------------------------------------------------------------ plants

def palm(name, height, lean, seed, fronds=11):
    rng = random.Random(seed)
    m = c.Mesh()
    points, radii = [], []
    for i in range(8):
        t = i / 7
        points.append(Vector((lean * height * t ** 1.8, .08 * math.sin(t * 3 + seed), height * t)))
        radii.append(.20 * (1 - t) ** 1.6 + .115 + (.05 if i == 0 else 0))
    m.tube(points, radii, "palm_trunk", 7)
    top = points[-1]
    for i in range(fronds):
        a = math.tau * i / fronds + rng.uniform(-.2, .2)
        rise = rng.uniform(.05, .75) if i % 3 else rng.uniform(.8, 1.2)
        d = Vector((math.cos(a), math.sin(a), rise)).normalized()
        length = rng.uniform(2.7, 3.5) * height / 8.5
        # A frond is a rib with leaflets, not one paddle.
        side = d.cross(Z).normalized()
        p, rib = top.copy(), []
        n = 8
        for s in range(n + 1):
            t = s / n
            rib.append(p.copy())
            p = p + (d + Vector((0, 0, -1.9 * t * t))).normalized() * (length / n)
        for s in range(1, n + 1):
            t = s / n
            w = length * .23 * math.sin(math.pi * min(.18 + t * .80, 1)) ** .7
            along = (rib[s] - rib[s - 1])
            for sgn in (-1, 1):
                tip = rib[s] + side * sgn * w + along * .9 + Vector((0, 0, -w * .42))
                m.add([rib[s - 1], rib[s], tip], [(0, 1, 2)], "palm_leaf" if (s + i) % 4 else "leaf_light")
    for i in range(5):
        a = math.tau * i / 5
        m.blob(top + Vector((math.cos(a) * .20, math.sin(a) * .20, -.22)), .13, "leaf_light" if i % 2 else "wood_light", 1)
    return m.finish(name, sharp=60, rays=12)


def leaf_cloud(m, center, radius, count, size, colors, rng, squash=.72, core=.74, rough=.35, sprites=(0, 0, 1)):
    """A canopy: a dark core so nothing shows through, and sprays of leaves standing off it."""
    m.blob(center, radius * core * .94, "leaf_dark", 1, rough=rough, scale=1.8, seed=rng.random() * 10, squash=(1, 1, squash), flat=False)
    count = int(count * .37) + 5
    size = max(size * 2.2, radius * .92)
    for i in range(count):
        # Evenly round the crown, a little more on top, where it is seen against the sky.
        z = 1 - 1.62 * (i + .5) / count
        a = i * 2.399963 + rng.uniform(-.3, .3)
        r = math.sqrt(max(0, 1 - z * z))
        n = Vector((r * math.cos(a), r * math.sin(a), z))
        p = Vector(center) + Vector((n.x, n.y, n.z * squash)) * radius * rng.uniform(.78, .98)
        tilt = (n + Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-.5, .9))) * .62).normalized()
        s = size * rng.uniform(.82, 1.22)
        m.card(p, tilt, (rng.uniform(-.7, .7), rng.uniform(-.7, .7), 1), s, s, sprites[i % len(sprites)], colors[i % len(colors)])


def tree(name, height, spread, seed, clouds=5, leaves=62, buttress=False, colors=("leaf", "leaf", "leaf_light", "leaf_dark")):
    rng = random.Random(seed)
    m = c.Mesh()
    trunk = height * .58
    bend = Vector((rng.uniform(-.4, .4), rng.uniform(-.4, .4), 0))
    m.tube([(0, 0, -.3), (bend.x * .2, bend.y * .2, trunk * .35), (bend.x * .7, bend.y * .7, trunk * .75), (bend.x, bend.y, trunk)],
           [height * .040, height * .026, height * .021, height * .015], "trunk", 7)
    if buttress:
        for i in range(5):
            a = math.tau * i / 5 + .3
            d = Vector((math.cos(a), math.sin(a), 0))
            w = height * .010
            n = Vector((-d.y, d.x, 0)) * w
            base = height * .11
            m.add([d * height * .02 - n, d * base - n * .5 + Vector((0, 0, -.2)), d * height * .015 - n * .6 + Vector((0, 0, base * 1.4)),
                   d * height * .02 + n, d * base + n * .5 + Vector((0, 0, -.2)), d * height * .015 + n * .6 + Vector((0, 0, base * 1.4))],
                  [(0, 1, 2), (3, 5, 4), (1, 4, 5, 2), (0, 2, 5, 3)], "trunk")
    centers = []
    for i in range(clouds):
        a = math.tau * i / max(clouds - 1, 1) + rng.uniform(-.3, .3)
        r = 0 if i == 0 else spread * rng.uniform(.42, .60)
        center = Vector((bend.x + math.cos(a) * r, bend.y + math.sin(a) * r, height * (.86 if i == 0 else rng.uniform(.62, .78))))
        centers.append(tuple(center))
        if i:
            m.tube([(bend.x * .8, bend.y * .8, trunk * .82), tuple(center - Vector((0, 0, spread * .10)))], [height * .011, height * .005], "trunk", 5)
        leaf_cloud(m, center, spread * (.52 if i == 0 else rng.uniform(.36, .46)), leaves, spread * .17, colors, rng)
    return m.finish(name, sharp=70, rays=12, outward=centers)


def mangrove(name, seed):
    rng = random.Random(seed)
    m = c.Mesh()
    m.tube([(0, 0, 1.1), (.1, .05, 2.2), (-.05, .1, 3.4)], [.13, .10, .06], "trunk", 6)
    for i in range(9):
        a = math.tau * i / 9 + rng.uniform(-.2, .2)
        r = rng.uniform(.8, 1.5)
        d = Vector((math.cos(a), math.sin(a), 0))
        h = rng.uniform(.8, 1.5)
        m.tube([d * .05 + Vector((0, 0, h)), d * r * .45 + Vector((0, 0, h * .92)), d * r * .85 + Vector((0, 0, h * .35)), d * r + Vector((0, 0, -.7))], [.05, .045, .038, .03], "trunk", 5)
    centers = [(0, 0, 3.7), (.8, .3, 3.2), (-.7, .5, 3.3), (.1, -.8, 3.1)]
    for i, p in enumerate(centers):
        leaf_cloud(m, p, .95 if i == 0 else .75, 46, .30, ("leaf", "leaf_light", "leaf"), rng)
    return m.finish(name, sharp=70, rays=12, outward=centers)


def banana(name, seed):
    rng = random.Random(seed)
    m = c.Mesh()
    for n in range(3):
        base = Vector((rng.uniform(-.5, .5), rng.uniform(-.5, .5), 0))
        h = rng.uniform(1.5, 2.5)
        m.tube([base, base + Vector((0, 0, h))], [.13, .08], "leaf_light", 7)
        for i in range(6):
            a = math.tau * i / 6 + n
            m.blade(base + Vector((0, 0, h)), (math.cos(a), math.sin(a), rng.uniform(.7, 1.5)), rng.uniform(1.4, 2.0), .46, .75, "leaf" if i % 2 else "leaf_light", 5)
    return m.finish(name, sharp=70, rays=10)


def fern(name, seed, color="leaf"):
    rng = random.Random(seed)
    m = c.Mesh()
    for i in range(5):
        a = math.tau * i / 5 + rng.uniform(-.2, .2)
        d = Vector((math.cos(a), math.sin(a), 0))
        m.card(d * .32 + Vector((0, 0, .46)), d * .75 + Z * .8, Z + d * .4, 1.35, 1.2, 2, color if i % 2 else "leaf_light")
    m.card((0, 0, .72), (.2, .1, 1), (0, 1, 0), 1.5, 1.5, 2, "leaf_light")
    for i in range(6):
        a = math.tau * i / 6 + .4
        m.blade((0, 0, 0), (math.cos(a), math.sin(a), rng.uniform(.7, 1.6)), rng.uniform(.8, 1.2), .13, .9, color, 4)
    return m.finish(name, sharp=70, ao=False)


def bush(name, seed, colors=("leaf", "leaf_dark", "leaf_light")):
    """Undergrowth: three low clouds and a few long blades that break the outline."""
    rng = random.Random(seed)
    m = c.Mesh()
    centers = [(0, 0, .55), (.95, .25, .42), (-.85, -.2, .46)]
    for i, p in enumerate(centers):
        leaf_cloud(m, p, 1.0 if i == 0 else .78, 15, .36, colors, rng, .8, sprites=(0, 2, 1) if i else (2, 0, 2))
    for i in range(6):
        a = math.tau * i / 6 + rng.uniform(-.3, .3)
        m.blade((math.cos(a) * .4, math.sin(a) * .3, .6), (math.cos(a), math.sin(a), 1.1), rng.uniform(.8, 1.2), .16, .7, "leaf_light", 3)
    return m.finish(name, sharp=70, rays=10, outward=centers)


def jungle(name, seed, tall):
    """Sixteen metres of forest edge in one piece, to stand behind the trees a player can count."""
    rng = random.Random(seed)
    m = c.Mesh()
    centers = []

    def vines(p, length):
        for k in range(2):
            m.card(Vector(p) + Vector((rng.uniform(-1.4, 1.4), -.4 - .5 * k, -length * .5)), (rng.uniform(-.5, .5), -1, .1), Z, length * .62, length, 3, "leaf" if k else "leaf_light")

    def cloud(p, r, leaves, size, colors, squash):
        centers.append(p)
        leaf_cloud(m, p, r, leaves, size, colors, rng, squash, .82, .75)

    for i in range(6):
        x = -6.6 + i * 2.64 + rng.uniform(-.5, .5)
        h = tall * rng.uniform(.66, .92)
        m.tube([(x, -.6, -1.5), (x + rng.uniform(-.4, .4), .2, h * .8)], [.22, .13], "trunk", 5, cap=False)
        cloud((x, rng.uniform(0, 1.6), h), rng.uniform(2.6, 3.5), 26, 1.25, ("leaf", "leaf_dark", "leaf_light", "leaf"), .78)
    for i in range(5):
        x = -6.0 + i * 3.0 + rng.uniform(-.5, .5)
        cloud((x, rng.uniform(.4, 1.2), tall * rng.uniform(.40, .50)), rng.uniform(2.6, 3.2), 13, 1.2, ("leaf_dark", "leaf", "leaf_dark"), 1.05)
        cloud((x + 1.2, -1.2 + rng.uniform(-.5, .5), tall * rng.uniform(.10, .18)), rng.uniform(2.0, 2.6), 12, 1.05, ("leaf", "leaf_dark", "palm_leaf"), .9)
        vines((x, -2.2, tall * rng.uniform(.52, .66)), rng.uniform(3.2, 5.2))
    return m.finish(name, sharp=70, rays=10, outward=centers)


def reeds(name, seed):
    rng = random.Random(seed)
    m = c.Mesh()
    for i in range(24):
        p = Vector((rng.gauss(0, .35), rng.gauss(0, .35), -.3))
        m.blade(p, (rng.uniform(-.25, .25), rng.uniform(-.25, .25), 1), rng.uniform(1.1, 2.2), .06, .16, "leaf_light" if i % 3 else "leaf", 4, up=(rng.uniform(-1, 1), rng.uniform(-1, 1), .1))
    return m.finish(name, sharp=70, ao=False)


def bamboo(name, seed):
    rng = random.Random(seed)
    m = c.Mesh()
    for i in range(11):
        p = Vector((rng.gauss(0, .35), rng.gauss(0, .35), -.2))
        lean = Vector((rng.uniform(-1.6, 1.6), rng.uniform(-1.6, 1.6), 0))
        h = rng.uniform(5.5, 8.5)
        stem = [p, p + lean * .12 + Vector((0, 0, h * .5)), p + lean * .5 + Vector((0, 0, h * .85)), p + lean + Vector((0, 0, h))]
        m.tube(stem, [.05, .045, .032, .012], "bamboo" if i % 3 else "leaf_light", 5)
        for s in range(13):
            t = rng.uniform(.45, 1)
            q = p + lean * t ** 3 + Vector((0, 0, h * t))
            a = rng.uniform(0, math.tau)
            m.blade(q, (math.cos(a), math.sin(a), .25), rng.uniform(.5, .9), .13, 1.0, "leaf_light" if s % 2 else "leaf", 2)
    return m.finish(name, sharp=70, ao=False)


# ------------------------------------------------------------------- rocks

def rock(name, seed, color="rock", squash=(1.15, .9, .72), subdivisions=3):
    m = c.Mesh()
    faces = m.blob((0, 0, .18), 1.0, color, subdivisions, rough=.52, scale=1.15, seed=seed, squash=squash)
    m.bm.normal_update()
    # Water planes its rocks: flatten along a few random directions.
    rng = random.Random(seed)
    for _ in range(7):
        n = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-.2, 1))).normalized()
        d = rng.uniform(.62, .86)
        for v in m.bm.verts:
            over = v.co.dot(n) - d
            if over > 0:
                v.co -= n * over * .85
    # Moss, grain and the wet foot are the shader's: painted on faces they would show the mesh.
    return m.finish(name, sharp=48, rays=18)


def cliff(name, seed, color="limestone"):
    m = c.Mesh()
    rng = random.Random(seed)
    for i in range(7):
        w = rng.uniform(8, 12)
        h = rng.uniform(18, 27)
        m.loft([((i * 5.2 - 16, rng.uniform(-1, 1.5), -3), Z, w * .62, w * .60), ((i * 5.2 - 16 + rng.uniform(-1, 1), rng.uniform(-1, 1), h * .3), Z, w * .54, w * .50),
                ((i * 5.2 - 16 + rng.uniform(-1, 1), rng.uniform(-1.5, 1), h * .62), Z, w * .56, w * .52), ((i * 5.2 - 16, 0, h * .93), Z, w * .50, w * .50), ((i * 5.2 - 16, .5, h), Z, w * .42, w * .42)], color, 12, squash=.7)
    c.bmesh.ops.subdivide_edges(m.bm, edges=m.bm.edges[:], cuts=1, use_grid_fill=True)
    offset = Vector((seed * 3.7, 1.1, 5.3))
    m.bm.normal_update()
    for v in m.bm.verts:
        n = c.noise.noise(v.co * .22 + offset) * 1.5 + c.noise.noise(v.co * .7 + offset) * .55
        strata = math.sin(v.co.z * 1.3 + n) * .22
        v.co += Vector((v.normal.x, v.normal.y, 0)) * (n + strata)
    m.bm.normal_update()
    for f in m.bm.faces:
        p = f.calc_center_median()
        if f.normal.z > .6:
            f[m.column] = m.table["leaf"]
        elif p.z < 1.0:
            f[m.column] = m.table["rock_dark"]
    # Whatever finds a hold: scrub along the top, vines down the face (which looks towards -y).
    stone = [v.co.copy() for v in m.bm.verts]
    for i in range(34):
        x = rng.uniform(-18, 18)
        top = max((q for q in stone if abs(q.x - x) < 1.6), key=lambda q: q.z - abs(q.y + 2.5) * (.4 if i % 4 < 2 else 2.2))
        if i % 2:
            m.card(top + Vector((0, -.8, .5)), (rng.uniform(-.5, .5), -1, .7), Z, 4.2, 3.4, i % 3, "leaf" if i % 4 else "leaf_light")
        else:
            length = rng.uniform(4, 9)
            m.card(top + Vector((0, -1.3, .4 - length * .5)), (rng.uniform(-.3, .3), -1, .08), Z, length * .6, length, 3, "leaf")
    return m.finish(name, sharp=35, rays=14, reach=6)


# --------------------------------------------------------------- buildings

def gable(m, w, d, z, h, over, color, along="Y", thick=.10):
    """Two roof planes with an overhang, and the gable ends closed. The ridge runs along Y, or X."""
    turn = Matrix.Identity(4)
    if along == "X":
        w, d, turn = d, w, Matrix.Rotation(math.pi / 2, 4, "Z")
    hw, hd = w / 2 + over, d / 2 + over
    for s in (-1, 1):
        a = [(s * hw, -hd, z - over * h / (w / 2)), (s * hw, hd, z - over * h / (w / 2)), (0, hd, z + h), (0, -hd, z + h)]
        up = [Vector(p) + Vector((0, 0, thick)) for p in a]
        verts = [Vector(p) for p in a] + up
        faces = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (3, 2, 6, 7), (0, 3, 7, 4)]
        if s < 0:
            faces = [tuple(reversed(f)) for f in faces]
        m.add(verts, faces, color, turn)
    for y in (-d / 2, d / 2):
        m.add([(-w / 2, y, z), (w / 2, y, z), (0, y, z + h * .98)], [(0, 1, 2) if y < 0 else (0, 2, 1)], "wood_light", turn)


def window(m, x, y, z, w, h, facing, lit=False, frame="wood_dark"):
    axis = Vector(facing)
    size = (.06, w, h) if abs(axis.x) > .5 else (w, .06, h)
    m.box(tuple(s + (.14 if s > .07 else .02) for s in size), (x, y, z), frame)
    m.box(size, tuple(Vector((x, y, z)) + axis * .03), "glass_lit" if lit else "glass_dark")


def stilt_house(name, seed, wall="wood", roof="roof_zinc"):
    m = c.Mesh()
    w, d, f = 5.0, 6.4, 1.9
    for x in (-w / 2 + .2, 0, w / 2 - .2):
        for y in (-d / 2 - 1.0, -d / 2 + 1.4, .8, d / 2 - .2):
            m.cylinder((x, y, -2.6), (x, y, f), .10, .09, "wood_dark", 6)
    m.box((w + .5, d + 2.0, .14), (0, -.7, f), "wood")
    m.box((w - .3, d - 1.0, 2.5), (0, .4, f + 1.3), wall)
    for i in range(7):
        m.box((.05, d - 1.0, .03), (-(w - .3) / 2 - .02, .4, f + .35 + i * .34), "wood_dark")
        m.box((.05, d - 1.0, .03), ((w - .3) / 2 + .02, .4, f + .35 + i * .34), "wood_dark")
    gable(m, w - .2, d - .6, f + 2.55, 1.5, .55, roof)
    m.box((.95, .08, 1.95), (.4, -d / 2 + .88, f + 1.05), "wood_dark")
    window(m, -1.35, -d / 2 + .88, f + 1.4, .9, .9, (0, -1, 0), lit=seed % 2 == 0)
    for s in (-1, 1):
        window(m, s * ((w - .3) / 2 + .01), .9, f + 1.4, 1.1, .85, (s, 0, 0), lit=seed % 3 == 0)
    for x in (-w / 2, w / 2):
        m.tube([(x, -d / 2 - 1.6, f + .85), (x, -d / 2 + .8, f + .85)], .04, "wood_light", 5)
    m.tube([(-w / 2, -d / 2 - 1.6, f + .85), (w / 2, -d / 2 - 1.6, f + .85)], .04, "wood_light", 5)
    for i in range(6):
        m.box((1.1, .26, .06), (1.5, -d / 2 - 1.8 - i * .26, f - .2 - i * .36), "wood_light")
    return m.finish(name, sharp=30, rays=14, reach=2.5)


def kampung(name, seed, wall, storeys=2):
    rng = random.Random(seed)
    m = c.Mesh()
    w, d = rng.uniform(4.4, 5.6), rng.uniform(5.2, 6.8)
    h = 2.9 * storeys
    m.box((w, d, h + 1.5), (0, 0, (h - 1.5) / 2 + .0), wall)
    m.box((w + .06, d + .06, .9), (0, 0, .15), "concrete_dark")
    for s in range(storeys):
        z = 2.9 * s + 1.5
        for x in (-w * .27, w * .27):
            if s == 0 and x > 0:
                m.box((1.0, .08, 2.1), (x, -d / 2 - .02, 1.15), "wood_dark" if seed % 2 else "blue")
            else:
                window(m, x, -d / 2 - .01, z, 1.05, 1.1, (0, -1, 0), lit=rng.random() < .35, frame="white")
        window(m, w / 2 + .01, rng.uniform(-1, 1), z, 1.0, 1.0, (1, 0, 0), lit=rng.random() < .35, frame="white")
        window(m, -w / 2 - .01, rng.uniform(-1, 1), z, 1.0, 1.0, (-1, 0, 0), lit=rng.random() < .35, frame="white")
        if s:
            m.box((w, 1.0, .12), (0, -d / 2 - .5, 2.9 * s), "concrete")
            for i in range(9):
                m.box((.04, .04, .85), (-w / 2 + .1 + i * (w - .2) / 8, -d / 2 - .96, 2.9 * s + .45), "metal_dark")
            m.box((w, .06, .06), (0, -d / 2 - .96, 2.9 * s + .9), "metal_dark")
    m.box((w + .7, 1.5, .06), (0, -d / 2 - .6, 2.65), "roof_zinc" if seed % 2 else "rust", rot=(.16, 0, 0))
    if seed % 3 == 0:
        m.box((w + .3, d + .3, .22), (0, 0, h + .1), "concrete")
        m.cylinder((w * .25, d * .2, h + .2), (w * .25, d * .2, h + 1.5), .55, .55, "orange", 12)
        m.tube([(-w * .3, -d * .3, h), (-w * .3, -d * .3, h + 2.2)], .03, "metal", 4)
        for i in range(4):
            m.box((.9 - i * .15, .02, .02), (-w * .3, -d * .3, h + 1.4 + i * .22), "metal")
    else:
        gable(m, w, d, h, 1.35, .45, "roof_tile" if seed % 2 else "roof_zinc")
    # Washing on the balcony: somebody lives here.
    for i in range(4):
        m.box((.42, .03, .55), (-w * .36 + i * .56, -d / 2 - 1.02, h - 1.75), ("red", "white", "blue", "yellow")[(i + seed) % 4])
    return m.finish(name, sharp=30, rays=14, reach=2.5)


def ruko(name, seed, storeys, wall):
    """A shop house: shutter below, flats above, sign between."""
    rng = random.Random(seed)
    m = c.Mesh()
    w, d = 5.4, 9.0
    h = 3.3 * storeys
    m.box((w, d, h + 2), (0, 0, h / 2 - 1), wall)
    m.box((w * .82, .08, 2.7), (0, -d / 2 - .02, 1.35), "metal")
    for i in range(9):
        m.box((w * .82, .05, .035), (0, -d / 2 - .07, .2 + i * .30), "metal_dark")
    m.box((w, 1.3, .10), (0, -d / 2 - .6, 3.05), ("red", "green", "blue", "orange")[seed % 4], rot=(.12, 0, 0))
    for s in range(1, storeys):
        for x in (-w * .30, 0, w * .30):
            window(m, x, -d / 2 - .01, 3.3 * s + 1.75, 1.15, 1.45, (0, -1, 0), lit=rng.random() < .4, frame="concrete")
        m.box((w + .1, .35, .16), (0, -d / 2 - .1, 3.3 * s + .12), "concrete")
        m.box((.75, .32, .55), (w * .36, -d / 2 - .22, 3.3 * s + .75), "white")
    m.box((w + .2, d + .2, .5), (0, 0, h + .2), "concrete")
    return m.finish(name, sharp=30, rays=14, reach=3)


def tower(name, seed, storeys, color="concrete"):
    m = c.Mesh()
    w, d, f = 13, 13, 3.2
    m.box((w, d, storeys * f), (0, 0, storeys * f / 2), color)
    rng = random.Random(seed)
    for s in range(storeys):
        z = s * f + 1.8
        for facing, off in (((0, -1, 0), d / 2), ((0, 1, 0), d / 2), ((1, 0, 0), w / 2), ((-1, 0, 0), w / 2)):
            for i in range(4):
                u = (i - 1.5) * 2.9
                p = Vector(facing) * (off + .02) + Vector((facing[1] * u, facing[0] * u, z))
                size = (.08, 2.1, 1.5) if abs(facing[0]) > .5 else (2.1, .08, 1.5)
                m.box(size, tuple(p), "glass_lit" if rng.random() < .3 else "glass_dark")
    m.box((w * .5, d * .5, 3), (0, 0, storeys * f + 1.5), "concrete_dark")
    m.cylinder((0, 0, storeys * f + 3), (0, 0, storeys * f + 9), .12, .05, "red", 5)
    return m.finish(name, sharp=30, ao=False)


def future_tower(name, seed):
    m = c.Mesh()
    rng = random.Random(seed)
    rings, h = [], 46 + seed * 9
    for i in range(10):
        t = i / 9
        r = 6.4 * (1 - .45 * t) * (1 + .10 * math.sin(t * 7 + seed))
        a = t * 1.3
        rings.append(((0, 0, h * t), Z, r, r * .72, (math.sin(a), math.cos(a), 0)))
    m.loft(rings, "white", 18, squash=.8)
    for i in range(1, 15):
        t = i / 15
        r = 6.5 * (1 - .45 * t) * (1 + .10 * math.sin(t * 7 + seed))
        a = t * 1.3
        m.loft([((0, 0, h * t - .55), Z, r, r * .72, (math.sin(a), math.cos(a), 0)), ((0, 0, h * t + .55), Z, r, r * .72, (math.sin(a), math.cos(a), 0))], "glass_dark" if i % 4 else "neon_cyan", 18, cap=False, squash=.8)
    for i in range(12):
        a = math.tau * i / 12
        m.blob((math.cos(a) * 6.6, math.sin(a) * 4.9, .6), 1.4, "leaf", 1, rough=.3, seed=i)
    return m.finish(name, sharp=35, ao=False)


def warung(name):
    m = c.Mesh()
    m.box((3.2, 2.2, .12), (0, 0, .06), "concrete")
    for x in (-1.5, 1.5):
        for y in (-1, 1):
            m.cylinder((x, y, 0), (x, y, 2.35), .05, .05, "bamboo", 6)
    m.box((3.0, .06, 1.0), (0, 1.0, .6), "wood")
    m.box((3.0, .5, .9), (0, -.8, .5), "plaster_teal", bevel=.02)
    m.box((3.1, .7, .06), (0, -.8, .98), "wood_light")
    m.box((3.9, 3.1, .08), (0, -.1, 2.45), "roof_zinc", rot=(.14, 0, 0))
    for i in range(6):
        m.cylinder((-1.2 + i * .45, -.8, 1.0), (-1.2 + i * .45, -.8, 1.24), .07, .05, ("red", "yellow", "green", "white", "orange", "blue")[i], 7)
    m.box((3.0, .03, .5), (0, -1.45, 2.1), "red")
    m.box((1.5, .3, .06), (-.4, -1.7, .45), "wood_light")
    for x in (-1, .2):
        m.box((.06, .26, .44), (x, -1.7, .22), "wood_dark")
    return m.finish(name, sharp=30, rays=12)


def candi_bentar(name):
    """The split gate of a Balinese temple; also the start and finish of a run."""
    m = c.Mesh()
    for s in (-1, 1):
        for i in range(9):
            t = i / 8
            w = 2.7 * (1 - t) ** .8 + .42
            d = 1.7 * (1 - t) ** .7 + .5
            z = i * .74
            m.box((w, d, .76), (s * (1.7 + w / 2), 0, z + .38), "temple" if i % 2 else "brick")
            m.box((w + .22, d + .22, .13), (s * (1.7 + (w + .11) / 2), 0, z + .74), "rock_dark")
            if i < 8:
                m.blob((s * (1.7 + w + .02), -d / 2, z + .88), .14, "gold", 1)
        m.cylinder((s * 2.0, 0, 6.7), (s * 2.0, 0, 7.5), .16, .03, "gold", 6)
        # An umbrella and the black and white cloth.
        m.cylinder((s * 5.1, -1.1, 0), (s * 5.1, -1.1, 3.6), .04, .04, "gold", 6)
        m.cylinder((s * 5.1, -1.1, 3.1), (s * 5.1, -1.1, 3.75), .95, .04, "yellow" if s > 0 else "white", 14)
        m.box((1.5, .06, .9), (s * 3.0, -1.18, .9), "cloth_poleng")
    return m.finish(name, sharp=30, rays=12)


def meru(name, tiers):
    m = c.Mesh()
    m.box((5, 5, 1.4), (0, 0, .7), "brick")
    m.box((5.3, 5.3, .2), (0, 0, 1.45), "rock_dark")
    m.box((2.6, 2.6, 2.2), (0, 0, 2.6), "temple")
    z = 3.6
    for i in range(tiers):
        w = 4.6 * (1 - i / (tiers + 2.2))
        m.box((w, w, .72), (0, 0, z + .36), "thatch", taper=.42)
        m.box((w * .40, w * .40, .62), (0, 0, z + .95), "wood_dark")
        z += 1.22
    m.cylinder((0, 0, z - .2), (0, 0, z + .9), .14, .02, "gold", 6)
    return m.finish(name, sharp=30, rays=12)


def bridge(name, kind):
    m = c.Mesh()
    if kind == "hanging":
        n, span, h = 26, 34, 6.2
        sag = lambda x: h - 1.7 * (1 - (2 * x / span) ** 2)
        for i in range(n):
            x = (i + .5) / n * span - span / 2
            if i % 9 != 4:
                m.box((span / n * .78, 1.3, .06), (x, 0, sag(x)), "wood" if i % 3 else "wood_light")
        for y in (-.7, .7):
            m.tube([(x / 12 * span / 2, y, sag(x / 12 * span / 2) + 1.05) for x in range(-12, 13)], .035, "metal_dark", 5)
            for i in range(13):
                x = (i / 12 - .5) * span
                m.tube([(x, y, sag(x)), (x, y, sag(x) + 1.05)], .018, "metal_dark", 4)
            for s in (-1, 1):
                m.cylinder((s * span / 2, y * 1.3, 0), (s * span / 2, y * 1.3, h + 2.6), .20, .16, "wood_dark", 7)
    else:
        m.box((30, 4.4, .7), (0, 0, 6.3), "concrete")
        for y in (-2.1, 2.1):
            m.box((30, .22, .9), (0, y, 7.1), "concrete" if kind == "road" else "metal_dark")
        for x in (-9.2, 9.2):
            m.box((1.1, 4.0, 8), (x, 0, 2.2), "concrete_dark")
        for i in range(5):
            m.cylinder((-12 + i * 6, 2.0, 7.4), (-12 + i * 6, 2.0, 10.4), .06, .05, "metal_dark", 5)
            m.box((.7, .22, .10), (-12 + i * 6, 1.7, 10.4), "glass_lit")
    return m.finish(name, sharp=30, rays=10, reach=2)


# ------------------------------------------------------- things that float

def car(name, body, van=False):
    m = c.Mesh()
    h = .95 if not van else 1.25
    m.box((1.62, 3.9, .62), (0, 0, .62), body, bevel=.09)
    m.box((1.46, 2.1 if not van else 3.1, h * .62), (0, .15 if not van else .2, .95 + h * .29), "glass_dark", bevel=.06, taper=.84)
    m.box((1.28, 1.7 if not van else 2.8, .07), (0, .15 if not van else .2, .95 + h * .62), body, bevel=.02)
    for x in (-.78, .78):
        for y in (-1.22, 1.22):
            m.cylinder((x - .11, y, .34), (x + .11, y, .34), .33, .33, "rubber", 12)
            m.cylinder((x - .12, y, .34), (x + .12, y, .34), .17, .17, "metal", 8)
    for x in (-.55, .55):
        m.box((.34, .06, .16), (x, -1.96, .72), "glass_lit")
        m.box((.28, .06, .16), (x, 1.96, .72), "red")
    m.box((1.5, .10, .16), (0, -1.96, .45), "black")
    return m.finish(name, sharp=30, rays=12)


def bakso(name):
    """A gerobak bakso, adrift. The bowls are still on it."""
    m = c.Mesh()
    m.box((.85, 1.7, .75), (0, 0, .85), "blue", bevel=.02)
    m.box((.80, 1.1, .75), (0, .15, 1.60), "glass_dark", bevel=.01)
    m.box((1.1, 1.95, .08), (0, .05, 2.05), "white", bevel=.02)
    m.box((.9, 1.74, .16), (0, 0, .50), "yellow")
    for x in (-.5, .5):
        m.torus((x, .25, .38), .34, .045, "rubber", "X", 16, 6)
        for i in range(4):
            a = math.pi * i / 4
            d = Vector((0, math.cos(a), math.sin(a))) * .33
            m.tube([Vector((x, .25, .38)) - d, Vector((x, .25, .38)) + d], .012, "metal", 4)
    m.cylinder((0, -.55, 1.2), (0, -.55, 1.55), .24, .24, "metal", 12)
    for i in range(4):
        m.cylinder((-.26 + i * .17, .62, 1.23), (-.26 + i * .17, .62, 1.32), .05, .08, "white", 8)
    for x in (-.32, .32):
        m.tube([(x, -.85, .95), (x, -1.45, 1.0)], .03, "wood_light", 5)
    return m.finish(name, sharp=30, rays=12)


def motorbike(name):
    m = c.Mesh()
    for y in (-.62, .62):
        m.torus((0, y, .30), .25, .055, "rubber", "X", 16, 6)
    m.box((.24, .72, .34), (0, .05, .55), "red", bevel=.06)
    m.box((.26, .70, .12), (0, .30, .80), "black", bevel=.04)
    m.box((.30, .16, .52), (0, -.48, .66), "red", bevel=.05, rot=(-.3, 0, 0))
    m.tube([(-.34, -.46, 1.0), (0, -.52, .98), (.34, -.46, 1.0)], .02, "metal_dark", 5)
    m.blob((0, -.60, .90), .09, "glass_lit", 1)
    return m.finish(name, sharp=35, rays=10)


def small_things():
    out = []
    m = c.Mesh()
    m.cylinder((0, 0, -.44), (0, 0, .44), .29, .29, "blue", 14)
    for z in (-.15, .15):
        m.torus((0, 0, z), .29, .022, "blue", "Z", 14, 5)
    m.torus((0, 0, .44), .27, .022, "metal_dark", "Z", 14, 5)
    out.append(m.finish("drum", sharp=40, rays=10, ground=False))

    m = c.Mesh()
    m.torus((0, 0, 0), .26, .105, "rubber", "Z", 18, 8)
    out.append(m.finish("tyre", sharp=60, rays=10, ground=False))

    m = c.Mesh()
    m.cylinder((0, 0, -.13), (0, 0, .07), .045, .045, "plastic_clear", 9)
    m.cylinder((0, 0, .07), (0, 0, .13), .045, .016, "plastic_clear", 9)
    m.cylinder((0, 0, .13), (0, 0, .155), .019, .019, "blue", 8)
    m.cylinder((0, 0, -.05), (0, 0, .02), .047, .047, "red", 9)
    out.append(m.finish("bottle", sharp=40, ao=False))

    m = c.Mesh()
    m.blob((0, 0, 0), .24, "plastic_bag", 2, rough=.7, scale=2.4, seed=4, squash=(1, .9, .7))
    m.blade((0, 0, .1), (.3, 0, 1), .22, .14, .3, "plastic_bag", 3)
    out.append(m.finish("bag", sharp=40, rays=8, ground=False))

    m = c.Mesh()
    m.box((.30, 2.1, .05), (0, 0, 0), "wood_light", bevel=.008)
    m.box((.24, 1.5, .05), (.18, .1, .05), "wood", bevel=.008, rot=(0, 0, .25))
    out.append(m.finish("plank", sharp=30, rays=8, ground=False))

    m = c.Mesh()
    m.box((.85, 1.75, .20), (0, 0, 0), "plaster_cream", bevel=.05)
    for y in (-.55, 0, .55):
        m.box((.87, .10, .21), (0, y, 0), "blue", bevel=.05)
    out.append(m.finish("mattress", sharp=40, rays=8, ground=False))

    m = c.Mesh()
    m.box((.62, .62, .62), (0, 0, 0), "wood", bevel=.01)
    for s in (-1, 1):
        for a in (-1, 1):
            m.box((.66, .09, .09), (0, s * .29, a * .29), "wood_light")
            m.box((.09, .66, .09), (s * .29, 0, a * .29), "wood_light")
    out.append(m.finish("crate", sharp=30, rays=8, ground=False))

    m = c.Mesh()
    m.tube([(0, -2.3, 0), (.10, -.8, .05), (-.05, .9, 0), (.05, 2.4, .10)], [.20, .25, .27, .24], "trunk", 9)
    m.tube([(0, .4, .1), (.5, .8, .55), (.7, .9, .95)], [.09, .06, .02], "trunk", 5)
    m.tube([(0, -1.2, .1), (-.5, -1.4, .35)], [.08, .03], "trunk", 5)
    for y in (-2.32, 2.42):
        m.cylinder((0, y - .01, 0 if y < 0 else .10), (0, y + .01, 0 if y < 0 else .10), .19, .19, "wood_light", 9)
    out.append(m.finish("log", sharp=45, rays=10, ground=False))

    m = c.Mesh()
    m.cylinder((0, 0, -.35), (0, 0, .10), .30, .36, "craft_primary", 14)
    m.cylinder((0, 0, .10), (0, 0, 1.15), .34, .08, "craft_primary", 14)
    m.cylinder((0, 0, .45), (0, 0, .70), .255, .185, "white", 14)
    m.tube([(0, 0, 1.1), (0, 0, 1.75)], .02, "metal", 5)
    m.box((.42, .02, .28), (.22, 0, 1.60), "craft_accent")
    out.append(m.finish("buoy", sharp=40, rays=8, ground=False))

    # Umbul-umbul: the tall curved banners that go up along a road when something is celebrated.
    m = c.Mesh()
    path = [(0, 0, -.8), (0, 0, 2.2), (.06, 0, 4.2), (.32, 0, 5.3), (.80, 0, 5.75), (1.22, 0, 5.62)]
    m.tube(path, [.05, .045, .035, .028, .02, .012], "bamboo", 6)
    bands = ("red", "white", "red", "yellow", "red", "white", "red")
    for i, color in enumerate(bands):
        z0, z1 = 5.55 - i * .66, 5.55 - (i + 1) * .66
        def edge(z):
            k = (5.55 - z) / 4.62
            lean = max(0.0, (z - 4.2) / 1.35)
            return .05 + .55 * lean * lean, 1.18 - .72 * k * k + .06 * math.sin(k * 9), .10 * math.sin(k * 7)
        (l0, r0, y0), (l1, r1, y1) = edge(z0), edge(z1)
        m.add([(l0, y0 * .2, z0), (r0, y0, z0), (r1, y1, z1), (l1, y1 * .2, z1)], [(0, 1, 2, 3)], color)
        m.add([(l0, y0 * .2 + .012, z0), (r0, y0 + .012, z0), (r1, y1 + .012, z1), (l1, y1 * .2 + .012, z1)], [(3, 2, 1, 0)], color)
    out.append(m.finish("flagpost", sharp=40, rays=8))

    # The token: a small bronze gong, the prize for finding the other way round.
    m = c.Mesh()
    m.loft([((0, -.05, 0), (0, 1, 0), .30, .30), ((0, .05, 0), (0, 1, 0), .36, .36)], "gold", 22)
    m.loft([((0, -.11, 0), (0, 1, 0), .07, .07), ((0, -.05, 0), (0, 1, 0), .11, .11)], "gold", 14)
    m.torus((0, .0, 0), .36, .045, "gold", "Y", 24, 7)
    out.append(m.finish("token", sharp=40, ao=False))
    return out


# ----------------------------------------------------------------- animals

def hornbill(name):
    m = c.Mesh()
    f = lambda y, z, rx, rz: ((0, y, z), (0, -1, 0), rx, rz)
    m.loft([f(.42, .0, .02, .02), f(.25, .02, .09, .06), f(0, .03, .13, .12), f(-.22, .06, .09, .09), f(-.36, .11, .07, .075), f(-.46, .13, .05, .055)], "black", 10)
    m.loft([f(-.44, .13, .040, .045), f(-.60, .11, .028, .034), f(-.74, .06, .008, .012)], "beak", 8)
    m.loft([f(-.40, .20, .025, .03), f(-.52, .205, .024, .032), f(-.60, .19, .008, .012)], "orange", 7)
    m.box((.16, .34, .02), (0, .52, .0), "white")
    for x in (-1, 1):
        m.add([(x * .08, -.14, .07), (x * .62, -.22, .16), (x * 1.02, .02, .12), (x * .60, .16, .10), (x * .08, .20, .05)], [(0, 1, 2, 3, 4)] if x < 0 else [(4, 3, 2, 1, 0)], "black")
        m.blob((x * .055, -.40, .135), .014, "red", 1)
    return m.finish(name, sharp=50, ao=False)


def helicopter(name):
    m = c.Mesh()
    f = lambda y, z, rx, rz: ((0, y, z), (0, -1, 0), rx, rz)
    m.loft([f(5.6, 2.2, .10, .16), f(3.0, 1.9, .22, .30), f(1.6, 1.5, .85, .85), f(0, 1.35, 1.0, 1.0), f(-1.4, 1.25, .92, .90), f(-2.3, 1.0, .5, .5)], "orange", 14, squash=.85)
    m.loft([f(-1.35, 1.55, .86, .62), f(-2.1, 1.35, .58, .44), f(-2.35, 1.15, .3, .25)], "glass_dark", 12)
    m.box((2.06, 1.2, .5), (0, .3, 1.5), "white", bevel=.03)
    m.cylinder((0, .2, 2.2), (0, .2, 2.75), .14, .10, "metal_dark", 8)
    m.box((.10, 1.3, 1.1), (0, 5.5, 2.8), "orange", bevel=.02)
    for x in (-1, 1):
        m.tube([(x * .95, -1.9, .10), (x * .95, -1.6, .0), (x * .95, 1.7, .0)], .06, "metal_dark", 5)
        for y in (-.9, .9):
            m.tube([(x * .5, y, .7), (x * .95, y, .0)], .045, "metal_dark", 5)
    body = m.finish(name, sharp=35, rays=10, ground=False)
    r = c.Mesh()
    for i in range(4):
        r.box((.26, 5.2, .03), tuple(Matrix.Rotation(math.pi / 2 * i, 3, "Z") @ Vector((0, 2.7, 0))), "metal_dark", rot=(0, 0, math.pi / 2 * i))
    r.blob((0, 0, 0), .22, "metal_dark", 1)
    return body, r.finish("rotor", sharp=35, ao=False)


def lighthouse(name):
    m = c.Mesh()
    for i in range(6):
        m.cylinder((0, 0, i * 3), (0, 0, i * 3 + 3), 2.0 - i * .17, 1.83 - i * .17, "white" if i % 2 else "red", 16)
    m.cylinder((0, 0, 18), (0, 0, 18.3), 1.7, 1.7, "metal_dark", 16)
    m.cylinder((0, 0, 18.3), (0, 0, 20.2), .85, .85, "glass_lit", 12)
    m.cylinder((0, 0, 20.2), (0, 0, 21.4), 1.2, .1, "red", 14)
    return m.finish(name, sharp=35, rays=10)


def stage(name):
    """The judges' tower and its flags on the beach."""
    m = c.Mesh()
    for x in (-2, 2):
        for y in (-1.5, 1.5):
            m.cylinder((x, y, -1), (x, y, 5.6), .09, .08, "bamboo", 6)
    for z in (2.6,):
        m.box((4.6, 3.6, .14), (0, 0, z), "wood_light")
    m.box((4.6, .06, .9), (0, -1.75, 3.1), "craft_accent")
    m.box((5.4, 4.4, .12), (0, 0, 5.6), "thatch", taper=.9)
    m.box((3.4, 2.4, 1.0), (0, 0, 6.1), "thatch", taper=.25)
    for i, color in enumerate(("red", "white", "yellow", "green", "blue")):
        x = 3.8 + i * 1.1
        m.cylinder((x, 0, 0), (x, 0, 5.2 + (i % 2) * .5), .035, .02, "bamboo", 5)
        m.box((.05, .7, 2.6), (x, .38, 3.6 + (i % 2) * .5), color)
    return m.finish(name, sharp=35, rays=10)


def fish_body(m, rings, color, segments=14):
    """Rings along the body: (y, z, half width, half height). Nose towards -y."""
    m.loft([((0, y, z), (0, -1, 0), rx, rz) for y, z, rx, rz in rings], color, segments)


def fin(m, points, thick, color):
    """A thin, closed fin from an outline; thickness goes along its flattest axis."""
    pts = [Vector(p) for p in points]
    n = (pts[1] - pts[0]).cross(pts[2] - pts[0]).normalized() * thick / 2
    count = len(pts)
    verts = [p + n for p in pts] + [p - n for p in pts]
    faces = [tuple(range(count)), tuple(reversed(range(count, count * 2)))]
    faces += [(i, i + count, (i + 1) % count + count, (i + 1) % count) for i in range(count)]
    m.add(verts, faces, color)


def dolphin(name):
    m = c.Mesh()
    body = [(.98, .03, .03, .05), (.70, .03, .07, .10), (.30, .02, .16, .19), (-.12, .0, .20, .22), (-.50, .0, .175, .185), (-.74, .0, .12, .12), (-.84, -.02, .065, .055), (-1.02, -.035, .035, .028), (-1.06, -.035, .015, .012)]
    fish_body(m, body, "dolphin", 16)
    fish_body(m, [(y, z - .05, rx * .86, rz * .80) for y, z, rx, rz in body[2:6]], "foam_white", 14)
    fin(m, [(0, -.02, .17), (0, .24, .44), (0, .30, .42), (0, .27, .16)], .03, "dolphin")
    for x in (-1, 1):
        fin(m, [(x * .14, -.42, -.08), (x * .40, -.10, -.24), (x * .34, -.06, -.22), (x * .14, -.22, -.10)], .025, "dolphin")
        fin(m, [(x * .01, .92, .03), (x * .32, 1.14, .03), (x * .28, 1.18, .03), (x * .01, 1.08, .03)], .02, "dolphin")
        m.blob((x * .118, -.70, .02), .016, "black", 1)
    return m.finish(name, sharp=55, rays=8, ground=False)


def turtle(name):
    m = c.Mesh()
    m.blob((0, 0, .04), .46, "shell", 3, squash=(.84, 1.06, .36))
    m.blob((0, 0, -.02), .44, "leaf_light", 2, squash=(.80, 1.0, .22))
    for i, (x, y) in enumerate(((0, -.24), (0, 0), (0, .24), (-.20, -.12), (.20, -.12), (-.20, .13), (.20, .13))):
        m.blob((x, y, .165 - (x * x + y * y) * .55), .105, "shell_light", 1, squash=(1, 1, .28), flat=True)
    m.blob((0, -.60, .05), .115, "shell_light", 2, squash=(.85, 1.25, .8))
    for x in (-1, 1):
        fin(m, [(x * .28, -.34, .0), (x * .78, -.30, -.04), (x * .92, -.08, -.06), (x * .62, -.12, -.04), (x * .32, -.12, .0)], .04, "shell_light")
        fin(m, [(x * .24, .36, .0), (x * .42, .58, -.03), (x * .30, .64, -.03), (x * .14, .46, .0)], .035, "shell_light")
        m.blob((x * .075, -.68, .085), .018, "black", 1)
    return m.finish(name, sharp=45, rays=8, ground=False)


def jetski(name):
    m = c.Mesh()
    f = lambda y, z, rx, rz: ((0, y, z), (0, -1, 0), rx, rz)
    m.loft([f(1.45, .20, .44, .20), f(.9, .20, .54, .24), f(0, .22, .58, .27), f(-.7, .27, .52, .27), f(-1.25, .36, .30, .20), f(-1.62, .46, .06, .06)], "white", 14, squash=.7)
    m.loft([f(1.35, .44, .30, .10), f(.6, .50, .36, .16), f(-.1, .56, .38, .22), f(-.7, .60, .34, .22), f(-1.2, .50, .16, .12), f(-1.45, .48, .04, .04)], "craft_primary", 14, squash=.8)
    m.loft([f(1.15, .66, .13, .10), f(.6, .74, .17, .13), f(.1, .74, .16, .13), f(-.2, .72, .10, .08)], "rubber", 10)
    m.box((.30, .30, .34), (0, -.52, .86), "craft_accent", rot=(-.45, 0, 0), bevel=.05, taper=.7)
    m.tube([(-.38, -.36, 1.04), (-.12, -.44, 1.02), (.12, -.44, 1.02), (.38, -.36, 1.04)], .025, "metal_dark", 6)
    m.add([(-.20, -.66, 1.0), (.20, -.66, 1.0), (.15, -.60, 1.22), (-.15, -.60, 1.22)], [(0, 1, 2, 3)], "glass_dark")
    m.box((.80, .60, .10), (0, 1.62, .30), "red", bevel=.03)
    for x in (-1, 1):
        m.box((.03, 1.7, .08), (x * .575, 0, .27), "craft_accent")
    return m.finish(name, sharp=40, rays=12, ground=False)


def bamboo_raft(name):
    """The rakit: eleven poles, three ties, a bench and a push pole."""
    m = c.Mesh()
    for i in range(11):
        x = (i - 5) * .155
        lift = .30 - abs(i - 5) * .012
        m.tube([(x, 3.0 - (i % 3) * .10, .06), (x, 0, .05), (x, -2.4, .07), (x, -3.1 + (i % 2) * .14, .07 + lift)], [.076, .078, .072, .05], "bamboo", 8)
        for y in (-1.2, 1.2):
            m.cylinder((x, y + (i % 3) * .12, .055), (x, y + .03 + (i % 3) * .12, .055), .083, .083, "wood_light", 8)
    for y in (-1.9, .1, 2.1):
        m.tube([(-.86, y, .15), (.86, y, .15)], .045, "bamboo", 7)
        for i in range(6):
            m.box((.05, .13, .13), ((i - 2.5) * .31, y, .13), "thatch", bevel=.02)
    for x in (-.45, .45):
        for y in (.75, 1.25):
            m.cylinder((x, y, .1), (x, y, .46), .035, .035, "bamboo", 6)
    for i in range(5):
        m.tube([(-.55, .75 + i * .125, .49), (.55, .75 + i * .125, .49)], .04, "bamboo", 6)
    return m.finish(name, sharp=45, rays=12, ground=False)


def fishing_boat(name):
    """A north coast perahu: high painted bow, a little wheelhouse, nets and lamps."""
    m = c.Mesh()
    rings = []
    for t, w, h, lift in ((-1, .55, .55, .30), (-.75, .95, .72, .12), (-.3, 1.15, .82, 0), (.2, 1.12, .82, .02), (.62, .80, .78, .22), (.88, .36, .70, .62), (1, .06, .52, 1.10)):
        rings.append(((0, -t * 4.2, .28 + lift), (0, -1, 0), w, h))
    m.loft(rings, "craft_primary", 16, squash=.72)
    deck = [((0, -t * 4.2, z), (0, -1, 0), w, .05) for t, w, z in ((-.95, .50, 1.02), (-.3, 1.02, .98), (.2, 1.0, 1.0), (.62, .70, 1.12), (.86, .30, 1.42))]
    m.loft(deck, "wood_light", 12, squash=.6)
    for x in (-1, 1):
        rail = [(x * w, -t * 4.2, z) for t, w, z in ((-.98, .54, 1.12), (-.3, 1.10, 1.14), (.2, 1.07, 1.16), (.62, .76, 1.34), (.90, .30, 1.72), (1.02, .05, 2.05))]
        m.tube(rail, .06, "yellow", 6)
        m.tube([(p[0] * 1.03, p[1], p[2] - .26) for p in rail], .035, "white", 5)
        m.blob((x * .42, -3.42, 1.22), .13, "white", 2, squash=(.5, 1, 1))
        m.blob((x * .47, -3.46, 1.22), .06, "black", 1)
    m.cylinder((0, -4.15, 1.4), (0, -4.62, 2.75), .09, .04, "red", 7)
    m.box((1.35, 1.5, 1.25), (0, 1.9, 1.62), "plaster_teal", bevel=.03)
    m.box((1.75, 2.0, .10), (0, 1.8, 2.30), "roof_zinc", bevel=.02)
    for x in (-1, 1):
        m.box((.03, .62, .42), (x * .685, 1.75, 1.85), "glass_dark")
    m.box((.80, .03, .42), (0, 1.14, 1.85), "glass_dark")
    m.cylinder((0, .3, 1.0), (0, .3, 4.1), .06, .04, "bamboo", 7)
    m.tube([(0, .3, 4.0), (0, -4.4, 2.6)], .012, "rubber", 4)
    m.tube([(0, .3, 4.0), (0, 2.8, 2.35)], .012, "rubber", 4)
    for i in range(4):
        y = -.7 - i * .75
        m.blob((0, y, 3.62 - i * .24), .07, "glass_lit", 1)
        m.box((.05, .38, .22), (0, y - .36, 3.40 - i * .24), ("red", "white", "yellow", "blue")[i])
    for i in range(5):
        m.torus((-.35 + (i % 2) * .08, -.9 - (i % 3) * .09, 1.06 + i * .05), .30 - i * .03, .05, "plaster_teal", segments=14, sides=5)
    m.box((.55, .42, .34), (.45, -.4, 1.20), "foam_white", bevel=.03)
    m.box((.55, .42, .34), (.45, -.95, 1.20), "blue", bevel=.03)
    return m.finish(name, sharp=40, rays=12, ground=False)


def honai(name):
    """The round house of the Papuan highlands: plank wall, deep grass roof."""
    m = c.Mesh()
    for i in range(30):
        a = math.tau * i / 30
        if 0.35 < abs(a - math.pi * 1.5):
            m.box((.46, .10, 1.7), (2.1 * math.cos(a), 2.1 * math.sin(a), .80), "wood" if i % 3 else "wood_dark", rot=(0, 0, a + math.pi / 2))
    m.cylinder((0, 0, -.6), (0, 0, .06), 2.35, 2.25, "mud", 20)
    m.box((1.0, .06, 1.5), (0, -1.95, .75), "black")
    roof = [((0, 0, z), (0, 0, 1), r, r) for z, r in ((1.25, 2.95), (1.55, 2.90), (2.1, 2.45), (2.7, 1.75), (3.2, .95), (3.5, .30), (3.62, .05))]
    m.loft(roof, "thatch", 22)
    for i in range(72):
        a = math.tau * i / 72
        m.blade((2.78 * math.cos(a), 2.78 * math.sin(a), 1.62 - (i % 2) * .06), (math.cos(a) * .6, math.sin(a) * .6, -.9), .55 + (i % 3) * .07, .30, .15, "thatch", 2)
    return m.finish(name, sharp=40, rays=14)


def betang(name):
    """A stretch of Dayak longhouse on tall posts, with a carved ridge and a shared veranda."""
    m = c.Mesh()
    w, d, f = 13.0, 6.2, 2.7
    for i in range(6):
        for y in (-2.9, -.9, 1.1, 2.9):
            m.cylinder(((i - 2.5) * 2.45, y, -2.6), ((i - 2.5) * 2.45, y, f), .15, .13, "wood_dark", 7)
    m.box((w, d + .5, .16), (0, -.1, f), "wood")
    m.box((w - .4, 3.9, 2.3), (0, .95, f + 1.2), "wood")
    for i in range(6):
        x = (i - 2.5) * 2.1
        if i % 2:
            m.box((.95, .06, 1.8), (x, -1.03, f + 1.0), "wood_dark")
            m.box((.62, .05, .62), (x, -1.07, f + 1.35), "red")
            m.torus((x, -1.11, f + 1.35), .17, .035, "yellow", axis="Y", segments=12, sides=5)
        else:
            window(m, x, -1.01, f + 1.35, .9, .8, (0, -1, 0), lit=i == 2)
        m.cylinder(((i - 2.5) * 2.45, -2.8, f), ((i - 2.5) * 2.45, -2.8, f + 2.35), .09, .08, "wood_dark", 6)
    gable(m, w, d, f + 2.35, 2.3, .8, "thatch", along="X")
    for s in (-1, 1):
        m.tube([(s * 6.4, -.1, f + 4.6), (s * 7.3, -.1, f + 5.1), (s * 7.7, -.1, f + 5.9), (s * 7.3, -.1, f + 6.4)], [.14, .11, .08, .03], "wood_dark", 6)
    m.tube([(-w / 2, -3.2, f + .8), (w / 2, -3.2, f + .8)], .045, "wood_light", 5)
    m.tube([(.6, -5.0, -.6), (.6, -3.2, f + .05)], .20, "wood_dark", 7)
    for i in range(8):
        m.box((.44, .12, .10), (.6, -4.86 + i * .215, -.28 + i * .39), "wood_light")
    return m.finish(name, sharp=35, rays=12, reach=2.8)


def landing(name):
    """The jetty where a river village meets the water: planks, bunting, a mooring, a drum of tea."""
    m = c.Mesh()
    for i in range(18):
        m.box((.27, 2.4, .06), ((i - 8.5) * .30, 0, .62), "wood_light" if i % 4 else "wood", rot=(0, 0, ((i * 7) % 5 - 2) * .008))
    for x in (-2.5, 0, 2.5):
        for y in (-1.1, 1.1):
            m.cylinder((x, y, -2.8), (x, y, 1.0 if y > 0 else .7), .09, .08, "wood_dark", 6)
    for x in (-2.5, 2.5):
        m.cylinder((x, 1.1, .6), (x, 1.1, 3.1), .05, .035, "bamboo", 6)
    line = [(-2.5, 1.1, 3.0), (-1.2, 1.1, 2.68), (0, 1.1, 2.58), (1.2, 1.1, 2.68), (2.5, 1.1, 3.0)]
    m.tube(line, .012, "thatch", 4)
    for i in range(9):
        x = -2.2 + i * .55
        z = 2.58 + .42 * (x / 2.5) ** 2
        m.add([(x - .16, 1.1, z), (x + .16, 1.1, z), (x, 1.1, z - .34)], [(0, 1, 2)], ("red", "white", "yellow")[i % 3])
    m.box((1.0, .5, .42), (-1.6, .7, .86), "wood", bevel=.02)
    m.blob((-1.75, .68, 1.18), .13, "metal", 2, squash=(1, 1, .8))
    for i in range(3):
        m.cylinder((-1.45 + i * .14, .62, 1.07), (-1.45 + i * .14, .62, 1.15), .035, .045, "plaster_white", 7)
    m.torus((2.35, -.95, .78), .16, .05, "wood_light", segments=12, sides=5)
    m.box((.5, .42, .34), (1.7, .7, .82), "bamboo", bevel=.03, taper=1.2)
    for i in range(6):
        m.blob((1.56 + (i % 3) * .14, .62 + (i // 3) * .15, 1.02), .085, "orange" if i % 2 else "yellow", 1)
    return m.finish(name, sharp=35, rays=12, reach=1.2)


def badge(name):
    """The hidden badge: a gold disc with a wave on it."""
    m = c.Mesh()
    m.cylinder((0, .05, 0), (0, -.05, 0), .42, .42, "gold", 28)
    m.torus((0, 0, 0), .42, .055, "gold", axis="Y", segments=28, sides=8)
    for s in (-1, 1):
        for k in range(3):
            m.tube([(-.30 + i * .06, s * .062, -.13 + k * .13 + .05 * math.sin(i * 1.25)) for i in range(11)], .022, "craft_accent" if k == 1 else "white", 5)
    return m.finish(name, sharp=40, ao=False)


def build(out, only=None):
    c.clear_scene()
    made = [
        palm("palm_a", 8.5, .22, 1), palm("palm_b", 10.5, .34, 2, 12), palm("palm_c", 6.5, .10, 3, 10),
        tree("tree_a", 11, 6.0, 4, 5, 60, True), tree("tree_b", 15, 7.5, 5, 6, 62, True), tree("tree_c", 7, 4.4, 6, 4, 52), tree("tree_d", 9, 6.8, 8, 5, 56, colors=("leaf_light", "leaf", "leaf_light")),
        mangrove("mangrove_a", 1), mangrove("mangrove_b", 2), banana("banana", 3), fern("fern", 4), bush("bush_a", 7), bush("bush_b", 12, ("leaf_dark", "leaf", "palm_leaf")), jungle("jungle_a", 3, 11), jungle("jungle_b", 8, 14), reeds("reeds", 5), bamboo("bamboo", 6),
        rock("rock_a", 1), rock("rock_b", 2, squash=(.9, 1.2, .85)), rock("rock_c", 3, squash=(1.3, 1, .55)), rock("rock_d", 4, "rock_dark", (1, .9, 1.25)),
        rock("rock_lime", 5, "limestone", (1.2, 1, .8)), cliff("cliff", 2), cliff("cliff_dark", 5, "rock"),
        stilt_house("stilt_a", 2), stilt_house("stilt_b", 3, "plaster_teal", "rust"),
        kampung("house_a", 1, "plaster_pink"), kampung("house_b", 2, "plaster_teal"), kampung("house_c", 3, "plaster_yellow", 3), kampung("house_d", 4, "plaster_cream", 1), kampung("house_e", 9, "brick"),
        ruko("ruko_a", 1, 3, "plaster_cream"), ruko("ruko_b", 2, 4, "plaster_white"), tower("tower_a", 1, 12), tower("tower_b", 2, 17, "plaster_white"), future_tower("future_a", 0), future_tower("future_b", 2),
        warung("warung"), candi_bentar("candi_bentar"), meru("meru", 7), bridge("bridge_hanging", "hanging"), bridge("bridge_road", "road"),
        car("car_a", "white"), car("car_b", "red"), car("angkot", "blue", True), bakso("bakso"), motorbike("motorbike"),
        hornbill("hornbill"), lighthouse("lighthouse"), stage("stage"),
        *helicopter("helicopter"), *small_things(),
        dolphin("dolphin"), turtle("turtle"), jetski("jetski"), bamboo_raft("bambooraft"), fishing_boat("fishingboat"),
        honai("honai"), betang("betang"), landing("landing"), badge("badge"),
    ]
    report = []
    for obj in made:
        if only and obj.name not in only:
            continue
        c.export([obj], os.path.join(out, obj.name + ".glb"))
        report.append(f"{obj.name}:{c.triangles(obj)}")
    x = y = row = 0.0
    for obj in made:
        w, d = obj.dimensions.x + 1.5, obj.dimensions.y + 1.5
        if x + w > 150:
            x, y, row = 0.0, y + row, 0.0
        obj.location = (x + w / 2, y + d / 2, 0)
        x += w
        row = max(row, d)
    c.write_palette(out)
    return " ".join(report)

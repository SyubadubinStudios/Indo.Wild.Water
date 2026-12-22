"""Shared helpers for the Indo Wild Water asset scripts.

Every asset is one mesh with one material. Colour comes from a palette: u picks
a column, v is the baked ambient occlusion of the vertex (1 = open sky). The game
builds the palette texture at run time from palette.json, so a boat or an outfit
is recoloured by changing a column, and a whole forest is a single draw call.
"""
import json
import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector, noise
from mathutils.bvhtree import BVHTree

COLUMNS = 64

# name: (r, g, b) in sRGB 0-255, roughness, metallic
PALETTE = [
    ("wood_dark", (108, 78, 54), .85, 0), ("wood", (142, 100, 66), .8, 0), ("wood_light", (176, 132, 88), .75, 0),
    ("bamboo", (158, 146, 84), .6, 0), ("thatch", (150, 122, 74), .95, 0), ("leaf_dark", (40, 76, 34), .92, 0),
    ("leaf", (64, 108, 42), .88, 0), ("leaf_light", (98, 130, 54), .85, 0), ("palm_leaf", (78, 118, 46), .72, 0),
    ("trunk", (126, 102, 78), .95, 0), ("palm_trunk", (134, 114, 92), .95, 0), ("rock_dark", (62, 62, 60), .85, 0),
    ("rock", (112, 108, 100), .85, 0), ("limestone", (206, 192, 164), .9, 0), ("moss", (70, 88, 42), .95, 0),
    ("sand", (222, 200, 158), .95, 0), ("concrete", (150, 148, 142), .9, 0), ("concrete_dark", (96, 96, 94), .9, 0),
    ("plaster_white", (226, 222, 210), .85, 0), ("plaster_cream", (222, 200, 154), .85, 0),
    ("plaster_teal", (92, 156, 150), .85, 0), ("plaster_pink", (206, 138, 128), .85, 0),
    ("plaster_yellow", (222, 178, 78), .85, 0), ("roof_tile", (158, 78, 50), .8, 0), ("roof_zinc", (142, 150, 154), .5, .5),
    ("rust", (132, 74, 44), .85, .1), ("metal", (182, 186, 190), .35, .85), ("metal_dark", (66, 70, 76), .45, .7),
    ("rubber", (30, 30, 32), .9, 0), ("glass_dark", (28, 42, 52), .12, 0), ("glass_lit", (255, 214, 138), .3, 0),
    ("red", (190, 42, 36), .45, 0), ("orange", (236, 118, 30), .45, 0), ("yellow", (244, 188, 40), .45, 0),
    ("green", (40, 132, 78), .45, 0), ("blue", (34, 104, 178), .45, 0), ("navy", (22, 40, 76), .5, 0),
    ("white", (240, 240, 236), .45, 0), ("black", (26, 26, 28), .5, 0), ("croc", (92, 98, 62), .6, 0),
    ("fur_orange", (164, 82, 34), .95, 0), ("beak", (232, 158, 42), .45, 0), ("plastic_clear", (170, 204, 212), .2, 0),
    ("plastic_bag", (206, 60, 54), .35, 0), ("neon_cyan", (90, 232, 236), .3, 0), ("foam_white", (246, 250, 250), .8, 0),
    ("brick", (164, 88, 62), .9, 0), ("mud", (98, 74, 48), .9, 0),
    ("craft_primary", (236, 118, 30), .32, 0), ("craft_secondary", (240, 240, 236), .32, 0),
    ("craft_accent", (18, 96, 120), .32, 0), ("craft_deck", (52, 56, 62), .8, 0),
    ("shaft", (34, 36, 40), .35, 0), ("blade", (244, 188, 40), .4, 0), ("strap", (24, 26, 30), .8, 0),
    ("temple", (134, 92, 72), .9, 0), ("gold", (222, 172, 70), .3, .7), ("cloth_poleng", (52, 52, 54), .9, 0),
    ("skin", (168, 112, 78), .6, 0), ("skin_shade", (140, 82, 60), .5, 0),
    ("shark", (112, 124, 132), .35, 0),
    ("dolphin", (138, 160, 178), .25, 0), ("shell", (84, 66, 40), .5, 0), ("shell_light", (126, 124, 74), .55, 0),
]

# The character sheet reuses the same layout with its own columns.
CHARACTER = [
    ("skin", (176, 118, 82), .55, 0), ("lips", (150, 84, 72), .45, 0), ("hair", (24, 18, 16), .45, 0),
    ("eye_white", (236, 234, 228), .2, 0), ("iris", (52, 32, 22), .1, 0), ("brow", (28, 20, 18), .8, 0),
    ("top", (18, 128, 134), .6, 0), ("top_accent", (240, 168, 40), .6, 0), ("bottom", (30, 34, 42), .7, 0),
    ("bottom_accent", (240, 168, 40), .7, 0), ("vest", (230, 92, 34), .65, 0), ("vest_strap", (28, 30, 34), .7, 0),
    ("helmet", (240, 240, 236), .25, 0), ("helmet_accent", (18, 128, 134), .25, 0), ("shoe", (34, 36, 40), .8, 0),
    ("glove", (34, 36, 40), .8, 0), ("legging", (30, 32, 38), .6, 0), ("webbing", (20, 104, 118), .7, 0), ("buckle", (24, 25, 28), .35, 0),
    ("whistle", (250, 128, 24), .35, 0),
]

assert len(PALETTE) <= COLUMNS, "the palette texture is full"
INDEX = {name: i for i, (name, *_rest) in enumerate(PALETTE)}
CINDEX = {name: i for i, (name, *_rest) in enumerate(CHARACTER)}


def write_palette(folder):
    def rows(table):
        return [dict(name=n, r=c[0], g=c[1], b=c[2], roughness=r, metallic=m) for n, c, r, m in table]

    with open(os.path.join(folder, "palette.json"), "w", encoding="utf-8") as f:
        json.dump(dict(columns=COLUMNS, props=rows(PALETTE), character=rows(CHARACTER)), f, indent=1)


def use_scene(name="IndoWildWater"):
    """Works in a scene of its own, so whatever else is open is left alone."""
    scene = bpy.data.scenes.get(name) or bpy.data.scenes.new(name)
    bpy.context.window.scene = scene
    return scene


def clear_scene(name="IndoWildWater"):
    scene = use_scene(name)
    for obj in list(scene.objects):
        data = obj.data
        bpy.data.objects.remove(obj, do_unlink=True)
        if data is not None and getattr(data, "users", 1) == 0:
            if isinstance(data, bpy.types.Mesh):
                bpy.data.meshes.remove(data)
            elif isinstance(data, bpy.types.Armature):
                bpy.data.armatures.remove(data)
    return scene


class Mesh:
    """Collects parts, remembering a palette column for every face."""

    def __init__(self, table=INDEX):
        self.bm = bmesh.new()
        self.column = self.bm.faces.layers.int.new("column")
        self.sprite = self.bm.faces.layers.int.new("sprite")
        self.column = self.bm.faces.layers.int.get("column")
        self.table = table

    def _tag(self, faces, color):
        index = self.table[color]
        for face in faces:
            face[self.column] = index
            face.smooth = True

    def add(self, verts, faces, color, matrix=None):
        created = [self.bm.verts.new(matrix @ Vector(v) if matrix else Vector(v)) for v in verts]
        made = []
        for f in faces:
            try:
                made.append(self.bm.faces.new([created[i] for i in f]))
            except ValueError:
                pass
        self._tag(made, color)
        return made

    def box(self, size, at, color, rot=(0, 0, 0), bevel=0.0, taper=1.0):
        x, y, z = (s / 2 for s in size)
        t = taper
        verts = [(-x, -y, -z), (x, -y, -z), (x, y, -z), (-x, y, -z), (-x * t, -y * t, z), (x * t, -y * t, z), (x * t, y * t, z), (-x * t, y * t, z)]
        faces = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        matrix = Matrix.Translation(at) @ Matrix.Rotation(rot[2], 4, "Z") @ Matrix.Rotation(rot[1], 4, "Y") @ Matrix.Rotation(rot[0], 4, "X")
        made = self.add(verts, faces, color, matrix)
        if bevel > 0:
            edges = list({e for f in made for e in f.edges})
            out = bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, segments=1, affect="EDGES", profile=0.5)
            self._tag(out["faces"], color)
        return made

    def loft(self, rings, color, segments=10, cap=True, squash=1.0):
        """rings: (centre, direction, rx, ry[, up]) - an ellipse swept along a path."""
        loops = []
        for ring in rings:
            center, direction, rx, ry = Vector(ring[0]), Vector(ring[1]).normalized(), ring[2], ring[3]
            up = Vector(ring[4]) if len(ring) > 4 else (Vector((0, 0, 1)) if abs(direction.z) < 0.9 else Vector((0, -1, 0)))
            side = direction.cross(up).normalized()
            up = side.cross(direction).normalized()
            loop = []
            for i in range(segments):
                a = math.tau * i / segments
                c, s = math.cos(a), math.sin(a)
                if squash != 1.0:
                    c = math.copysign(abs(c) ** squash, c)
                    s = math.copysign(abs(s) ** squash, s)
                loop.append(self.bm.verts.new(center + side * (c * rx) + up * (s * ry)))
            loops.append(loop)
        made = []
        for a, b in zip(loops, loops[1:]):
            for i in range(segments):
                j = (i + 1) % segments
                made.append(self.bm.faces.new((a[i], a[j], b[j], b[i])))
        if cap:
            made.append(self.bm.faces.new(list(reversed(loops[0]))))
            made.append(self.bm.faces.new(loops[-1]))
        self._tag(made, color)
        return made

    def tube(self, points, radius, color, segments=6, cap=True):
        points = [Vector(p) for p in points]
        radii = radius if isinstance(radius, (list, tuple)) else [radius] * len(points)
        rings = []
        for i, p in enumerate(points):
            d = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)])
            rings.append((p, d, radii[i], radii[i]))
        return self.loft(rings, color, segments, cap)

    def cylinder(self, a, b, ra, rb, color, segments=10):
        return self.tube([a, b], [ra, rb], color, segments)

    def torus(self, center, major, minor, color, axis="Z", segments=20, sides=8, arc=math.tau):
        rot = {"Z": Matrix.Identity(4), "X": Matrix.Rotation(math.pi / 2, 4, "Y"), "Y": Matrix.Rotation(math.pi / 2, 4, "X")}[axis]
        verts, faces = [], []
        for i in range(segments):
            a = arc * i / segments
            for j in range(sides):
                b = math.tau * j / sides
                r = major + minor * math.cos(b)
                verts.append((r * math.cos(a), r * math.sin(a), minor * math.sin(b)))
        for i in range(segments):
            for j in range(sides):
                k, l = (i + 1) % segments, (j + 1) % sides
                faces.append((i * sides + j, k * sides + j, k * sides + l, i * sides + l))
        return self.add(verts, faces, color, Matrix.Translation(center) @ rot)

    def blob(self, center, radius, color, subdivisions=2, rough=0.0, scale=1.6, seed=0, squash=(1, 1, 1), flat=False):
        out = bmesh.ops.create_icosphere(self.bm, subdivisions=subdivisions, radius=1.0)
        offset = Vector((seed * 13.1, seed * 7.7, seed * 3.3))
        center = Vector(center)
        for v in out["verts"]:
            n = v.co.normalized()
            r = 1.0
            if rough:
                r += rough * noise.noise(n * scale + offset) + rough * 0.45 * noise.noise(n * scale * 2.7 + offset)
            v.co = center + Vector((n.x * squash[0], n.y * squash[1], n.z * squash[2])) * (radius * r)
        faces = list({f for v in out["verts"] for f in v.link_faces})
        self._tag(faces, color)
        if flat:
            for f in faces:
                f.smooth = False
        return faces

    def blade(self, root, direction, length, width, droop, color, segments=5, up=(0, 0, 1), fold=0.25):
        """A leaf: a folded strip that bends down under its own weight."""
        direction = Vector(direction).normalized()
        side = direction.cross(Vector(up)).normalized()
        point = Vector(root)
        rows = []
        for i in range(segments + 1):
            t = i / segments
            w = width * math.sin(math.pi * min(0.12 + t * 0.88, 1.0)) ** 0.8 * 0.5
            lift = Vector((0, 0, fold * w))
            rows.append((point - side * w + lift, point.copy(), point + side * w + lift))
            step = (direction + Vector((0, 0, -droop * t * 1.9))).normalized()
            point = point + step * (length / segments)
        verts = [v for row in rows for v in row]
        faces = []
        for i in range(segments):
            a, b = i * 3, i * 3 + 3
            faces += [(a, a + 1, b + 1, b), (a + 1, a + 2, b + 2, b + 1)]
        return self.add(verts, faces, color)

    def card(self, center, normal, up, width, height, sprite, color):
        """A picture of leaves on a quad. sprite: 0 broad leaves, 1 small ones, 2 ferns, 3 vines."""
        normal = Vector(normal).normalized()
        side = Vector(up).cross(normal)
        side = side.normalized() if side.length > 1e-3 else normal.orthogonal().normalized()
        up = normal.cross(side)
        c, x, y = Vector(center), side * width * .5, up * height * .5
        for f in self.add([c - x - y, c + x - y, c + x + y, c - x + y], [(0, 1, 2, 3)], color):
            f[self.sprite] = sprite + 1

    def finish(self, name, sharp=38, ao=True, rays=20, reach=None, ground=True, outward=None):
        """Turns the parts into an object with palette UVs and baked occlusion."""
        self.bm.normal_update()
        mesh = bpy.data.meshes.new(name)
        self.bm.to_mesh(mesh)
        columns = [f[self.column] for f in self.bm.faces]
        sprites = [f[self.sprite] for f in self.bm.faces]
        self.bm.free()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        mesh.set_sharp_from_angle(angle=math.radians(sharp))
        write_uvs(mesh, columns, occlusion(mesh, rays, reach, ground) if ao else None, sprites)
        if outward:
            # Leaves lit as one canopy instead of a thousand separate mirrors.
            normals = []
            for v in mesh.vertices:
                nearest = min(outward, key=lambda c: (Vector(c) - v.co).length_squared)
                n = (v.co - Vector(nearest))
                normals.append((n.normalized() * 0.75 + v.normal * 0.25 + Vector((0, 0, 0.2))).normalized())
            mesh.normals_split_custom_set_from_vertices(normals)
        return obj


def write_uvs(mesh, columns, shade, sprites=None):
    """u is the palette column and v the occlusion, both inside 0..1. A card of leaves lies above 1:
    v = 1 + sprite + 4 * occlusion in eighths + height on the card, and u runs across its column."""
    layer = mesh.uv_layers.get("UVMap") or mesh.uv_layers.new(name="UVMap")
    uv = layer.uv
    for poly in mesh.polygons:
        if sprites and sprites[poly.index]:
            light = sum(shade[v] for v in poly.vertices) / 4 if shade else .9
            level = min(7, int(light * 8))
            for li, (x, y) in zip(poly.loop_indices, ((0, 0), (1, 0), (1, 1), (0, 1))):
                uv[li].vector = ((columns[poly.index] + .06 + .88 * x) / COLUMNS, sprites[poly.index] + 4 * level + .04 + .92 * y)
            continue
        u = (columns[poly.index] + 0.5) / COLUMNS
        for li in poly.loop_indices:
            v = shade[mesh.loops[li].vertex_index] if shade else 0.9
            uv[li].vector = (u, 0.02 + 0.96 * v)


def occlusion(mesh, rays=20, reach=None, ground=True):
    """How much sky each vertex sees, by casting rays against the mesh itself."""
    if not mesh.vertices:
        return []
    size = max((max(v.co[i] for v in mesh.vertices) - min(v.co[i] for v in mesh.vertices)) for i in range(3))
    reach = reach or max(size * 0.35, 0.05)
    tree = BVHTree.FromPolygons([v.co for v in mesh.vertices], [p.vertices[:] for p in mesh.polygons])
    rng = random.Random(5)
    directions = []
    for i in range(rays):
        z = 1 - (i + 0.5) / rays
        r = math.sqrt(max(0, 1 - z * z))
        a = i * 2.399963
        directions.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    result = []
    epsilon = size * 0.002 + 0.0005
    for v in mesh.vertices:
        n = v.normal if v.normal.length > 0.1 else Vector((0, 0, 1))
        q = Vector((0, 0, 1)).rotation_difference(n)
        blocked = 0.0
        for d in directions:
            hit = tree.ray_cast(v.co + n * epsilon, q @ d, reach)
            if hit[0] is not None:
                blocked += 1.0 - 0.5 * hit[3] / reach
        open_sky = 1.0 - blocked / rays
        if ground:
            open_sky *= 0.80 + 0.20 * max(0.0, n.z * 0.5 + 0.5)
        result.append(max(0.0, min(1.0, open_sky)))
    del rng
    return result


def material(name="palette", table=None):
    """The palette as the game shades it, for looking at the models in Blender. Not exported."""
    table = table or PALETTE
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_backface_culling = False
    mat.use_nodes = True
    size = COLUMNS
    image = bpy.data.images.new(name, size, size)
    pixels = [0.0] * (size * size * 4)
    for x in range(size):
        color = table[x][1] if x < len(table) else (255, 0, 255)
        for y in range(size):
            light = 0.34 + 0.72 * (y / (size - 1))
            i = (y * size + x) * 4
            pixels[i:i + 4] = [min(1.0, channel / 255 * light) for channel in color] + [1.0]
    image.pixels = pixels
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = image
    node.interpolation = "Closest"
    shader = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    mat.node_tree.links.new(node.outputs["Color"], shader.inputs["Base Color"])
    shader.inputs["Roughness"].default_value = 0.6
    return mat


def export(objects, path, skins=False):
    """Writes the objects, and nothing else, to a .glb."""
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        if obj.type == "MESH" and not obj.data.materials:
            obj.data.materials.append(material())
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.gltf(
        filepath=path, export_format="GLB", use_selection=True, export_apply=not skins, export_yup=True,
        export_animations=False, export_skins=skins, export_morph=False, export_materials="EXPORT",
        export_image_format="NONE", export_tangents=False, export_cameras=False, export_lights=False,
        use_active_scene=True)


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def quiet(build, *args):
    """Runs a builder without the exporter's running commentary."""
    import contextlib
    import io
    import logging

    logging.disable(logging.INFO)
    try:
        with contextlib.redirect_stdout(io.StringIO()):
            return build(*args)
    finally:
        logging.disable(logging.NOTSET)


def light_for_preview():
    scene = bpy.context.scene
    if not any(o.type == "LIGHT" for o in scene.objects):
        data = bpy.data.lights.new("iww_sun", "SUN")
        data.energy = 3
        sun = bpy.data.objects.new("iww_sun", data)
        sun.rotation_euler = (0.7, 0.2, 0.4)
        scene.collection.objects.link(sun)
    if scene.world is None:
        scene.world = bpy.data.worlds.new("iww_world")
        scene.world.use_nodes = True
        node = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
        node.inputs[0].default_value = (.5, .6, .7, 1)

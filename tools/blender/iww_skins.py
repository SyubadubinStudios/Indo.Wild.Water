"""Turns a generated model (tools/blender/generated) into something a game can draw.

The sources have thirty thousand triangles and light painted into their colours. What comes out
has a few thousand, a layout of its own, and a texture baked from the source.
"""
import math
import os
import struct
import zlib

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))


def linear(c):
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def write_png(path, pixels):
    """pixels: rows from the top, 0..1, three or four channels."""
    data = (np.clip(pixels, 0, 1) * 255 + .5).astype(np.uint8)
    h, w, n = data.shape
    raw = np.empty((h, w * n + 1), np.uint8)
    flat = data.reshape(h, w * n)
    # The Paeth-free middle road: every row as the difference to the one above packs well enough.
    raw[:, 0] = 2
    raw[0, 1:] = flat[0]
    raw[1:, 1:] = flat[1:] - flat[:-1]

    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, {3: 2, 4: 6}[n], 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw.tobytes(), 9)) + chunk(b"IEND", b""))


class Source:
    """The generated model: its surface, its normals and its colours."""

    def __init__(self, name, change=None):
        """change: takes and returns the vertices, to bring them to the size and place the game wants."""
        before = set(bpy.data.objects)
        images = set(bpy.data.images)
        bpy.ops.import_scene.gltf(filepath=os.path.join(HERE, "generated", name + ".glb"))
        new = [o for o in bpy.data.objects if o not in before]
        obj = next(o for o in new if o.type == "MESH")
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bm.transform(obj.matrix_world)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.triangulate(bm, faces=bm.faces)
        self.mesh = bpy.data.meshes.new(name + "_source")
        hollow(bm)
        bm.to_mesh(self.mesh)
        bm.free()
        image = next(i for i in bpy.data.images if i not in images)
        w, h = image.size
        pixels = np.empty(w * h * 4, np.float32)
        image.pixels.foreach_get(pixels)
        self.pixels = linear(pixels.reshape(h, w, 4)[..., :3])
        for o in new:
            bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.images.remove(image)

        points = vertices(self.mesh)
        if change:
            points = change(points)
            self.mesh.vertices.foreach_set("co", points.ravel())
            self.mesh.update()
        self.points = points
        self.triangles = triangles(self.mesh)
        self.normals = np.empty(len(points) * 3)
        self.mesh.vertices.foreach_get("normal", self.normals)
        self.normals = self.normals.reshape(-1, 3)
        self.uv = corners(self.mesh)
        self.tree = BVHTree.FromPolygons(points.tolist(), self.triangles.tolist())

    def nearest(self, points):
        """Triangle and weights of the closest place on the surface."""
        find = self.tree.find_nearest
        hits = [find(p) for p in points.tolist()]
        index = np.array([h[2] for h in hits])
        at = np.array([h[0][:] for h in hits])
        a, b, c = (self.points[self.triangles[index, i]] for i in range(3))
        return index, weights(at, a, b, c)

    def color(self, index, part):
        uv = (self.uv[index] * part[..., None]).sum(1)
        h, w = self.pixels.shape[:2]
        x, y = np.clip(uv[:, 0] * w - .5, 0, w - 1.001), np.clip(uv[:, 1] * h - .5, 0, h - 1.001)
        i, j = x.astype(int), y.astype(int)
        fx, fy = (x - i)[:, None], (y - j)[:, None]
        p = self.pixels
        return (p[j, i] * (1 - fx) + p[j, i + 1] * fx) * (1 - fy) + (p[j + 1, i] * (1 - fx) + p[j + 1, i + 1] * fx) * fy

    def normal(self, index, part):
        n = (self.normals[self.triangles[index]] * part[..., None]).sum(1)
        return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)

    def thinned(self, name, count):
        """An object with about that many triangles and the source's shading."""
        obj = bpy.data.objects.new(name, self.mesh.copy())
        bpy.context.scene.collection.objects.link(obj)
        thin(obj, count)
        return obj


def hollow(bm, rays=40):
    """Removes what nobody can see. Generated models keep layers under their skin, and once thinned
    out these poke through it."""
    bm.normal_update()
    tree = BVHTree.FromBMesh(bm)
    ways = []
    for i in range(rays):
        z = 1 - (i + .5) / rays
        a, r = i * 2.399963, math.sqrt(1 - z * z)
        ways.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    inside = []
    for f in bm.faces:
        turn = Vector((0, 0, 1)).rotation_difference(f.normal)
        start = f.calc_center_median() + f.normal * 2e-4
        seen = sum(tree.ray_cast(start, turn @ w, 5.0)[0] is None for w in ways)
        if seen < 2:
            inside.append(f)
    bmesh.ops.delete(bm, geom=inside, context="FACES")
    return len(inside)


def relax(obj, amount=.5):
    """Evens out a worn shell. Its edges stay where they are."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.smooth_vert(bm, verts=[v for v in bm.verts if not v.is_boundary], factor=amount, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def vertices(mesh):
    out = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", out)
    return out.reshape(-1, 3)


def triangles(mesh):
    out = np.empty(len(mesh.polygons) * 3, np.int64)
    mesh.polygons.foreach_get("vertices", out)
    return out.reshape(-1, 3)


def corners(mesh):
    out = np.empty(len(mesh.loops) * 2)
    mesh.uv_layers.active.data.foreach_get("uv", out)
    return out.reshape(-1, 3, 2)


def weights(p, a, b, c):
    v0, v1, v2 = b - a, c - a, p - a
    d00, d01, d11 = (v0 * v0).sum(1), (v0 * v1).sum(1), (v1 * v1).sum(1)
    d20, d21 = (v2 * v0).sum(1), (v2 * v1).sum(1)
    d = np.maximum(d00 * d11 - d01 * d01, 1e-18)
    v, w = (d11 * d20 - d01 * d21) / d, (d00 * d21 - d01 * d20) / d
    return np.clip(np.stack([1 - v - w, v, w], 1), 0, 1)


def only(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def thin(obj, count):
    only(obj)
    cut = obj.modifiers.new("cut", "DECIMATE")
    cut.ratio = min(1.0, count / max(1, len(obj.data.polygons)))
    cut.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=cut.name)
    for p in obj.data.polygons:
        p.use_smooth = True


def shade_like(obj, source):
    """Normals of the full model on the thin one: folds and muscles stay visible."""
    index, part = source.nearest(vertices(obj.data))
    obj.data.normals_split_custom_set_from_vertices(source.normal(index, part).tolist())


def unwrap(obj, face=None, boost=1.0, margin=.003):
    """A layout of its own. face: polygons seen straight from the front, which get more room."""
    mesh = obj.data
    while len(mesh.uv_layers) > 1:
        mesh.uv_layers.remove(mesh.uv_layers[-1])
    mesh.uv_layers.active.name = "UVMap"
    only(obj)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0)
    bpy.ops.object.mode_set(mode="OBJECT")
    if face is not None:
        layer = mesh.uv_layers.active.data
        for i in np.flatnonzero(face):
            for li in mesh.polygons[i].loop_indices:
                p = mesh.vertices[mesh.loops[li].vertex_index].co
                layer[li].uv = (p.x + 5, p.z)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    if face is not None:
        layer = mesh.uv_layers.active.data
        loops = [li for i in np.flatnonzero(face) for li in mesh.polygons[i].loop_indices]
        middle = sum((layer[li].uv for li in loops), Vector((0, 0))) / len(loops)
        for li in loops:
            layer[li].uv = middle + (layer[li].uv - middle) * boost + Vector((9, 0))
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")


class Sheet:
    """Every texel of a layout that shows a piece of the surface, and where that piece is."""

    def __init__(self, mesh, size, shade=None):
        self.size = size
        uv = corners(mesh) * size - .5
        owner = np.full((size, size), -1, np.int64)
        part = np.zeros((size, size, 3))
        for i, t in enumerate(uv):
            lo = np.maximum(np.floor(t.min(0) - .6).astype(int), 0)
            hi = np.minimum(np.ceil(t.max(0) + .6).astype(int), size - 1)
            x, y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
            d = (t[1, 0] - t[0, 0]) * (t[2, 1] - t[0, 1]) - (t[2, 0] - t[0, 0]) * (t[1, 1] - t[0, 1])
            if abs(d) < 1e-9 or x.size == 0:
                continue
            b = ((x - t[0, 0]) * (t[2, 1] - t[0, 1]) - (t[2, 0] - t[0, 0]) * (y - t[0, 1])) / d
            c = ((t[1, 0] - t[0, 0]) * (y - t[0, 1]) - (x - t[0, 0]) * (t[1, 1] - t[0, 1])) / d
            w = np.stack([1 - b - c, b, c], -1)
            # A little past the edge, so that no crack of background shows between two islands.
            slack = .6 * np.sqrt(((t[[1, 2, 0]] - t) ** 2).sum(1)).max() / abs(d)
            inside = w.min(-1) >= -slack
            fresh = inside & ((owner[y, x] < 0) | (w.min(-1) >= 0))
            owner[y[fresh], x[fresh]] = i
            part[y[fresh], x[fresh]] = w[fresh]
        self.rows, self.columns = np.nonzero(owner >= 0)
        self.owner = owner[self.rows, self.columns]
        w = np.clip(part[self.rows, self.columns], 0, 1)
        self.part = w / w.sum(1, keepdims=True)
        self.polygons = triangles(mesh)[self.owner]
        self.position = (vertices(mesh)[self.polygons] * self.part[..., None]).sum(1)
        self.shade = None if shade is None else (np.asarray(shade)[self.polygons] * self.part).sum(1)

    def image(self, values, spread=10, base=0.0):
        """Texels to a picture, with the edges run on past the islands for the smaller copies."""
        n = values.shape[1]
        out = np.full((self.size, self.size, n), base, np.float64)
        known = np.zeros((self.size, self.size), bool)
        out[self.rows, self.columns] = values
        known[self.rows, self.columns] = True
        for _ in range(spread):
            total, count = np.zeros_like(out), np.zeros(known.shape)
            for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0), (1, 1), (-1, -1), (1, -1), (-1, 1)):
                near = np.roll(known, (dy, dx), (0, 1))
                total += np.roll(out, (dy, dx), (0, 1)) * near[..., None]
                count += near
            grow = ~known & (count > 0)
            out[grow] = total[grow] / count[grow][:, None]
            known |= grow
        # Row 0 of a picture is its top, v = 0 of a layout its bottom... in Blender. glTF turns v round.
        return out[::-1]


def soften(sheet, values, radius=1):
    """Takes the stairs out of a hard choice, inside the islands only."""
    n = values.shape[1]
    grid = np.zeros((sheet.size, sheet.size, n))
    known = np.zeros((sheet.size, sheet.size))
    grid[sheet.rows, sheet.columns] = values
    known[sheet.rows, sheet.columns] = 1
    for _ in range(radius):
        for axis in (0, 1):
            grid = grid * .5 + (np.roll(grid, 1, axis) + np.roll(grid, -1, axis)) * .25
            known = known * .5 + (np.roll(known, 1, axis) + np.roll(known, -1, axis)) * .25
    return grid[sheet.rows, sheet.columns] / np.maximum(known[sheet.rows, sheet.columns], 1e-6)[:, None]

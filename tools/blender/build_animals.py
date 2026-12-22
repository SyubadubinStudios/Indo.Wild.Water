"""The animals that were generated with Rodin (tools/blender/generated): thinned out, laid out anew and baked.

Heads look along -Y, which the game sees as forwards. The other animals are built in build_props.py.
"""
import os

import bpy
import bmesh
import numpy as np

import iww_common as c
import iww_skins as skins

# size is what the game expects along that axis: a length, a span or a height.
ANIMALS = {
    "crocodile": dict(axis=1, size=3.85, triangles=4600),
    "orangutan": dict(axis=2, size=1.24, triangles=5200),
    "shark": dict(axis=1, size=2.95, triangles=2800),
    "manta": dict(axis=0, size=3.40, triangles=2800),
}


def place(name, p):
    """Size, and where the origin lies: on the water line of a swimmer, under somebody who sits."""
    spec = ANIMALS[name]
    p = p * (spec["size"] / np.ptp(p[:, spec["axis"]]))
    front = p[p[:, 1] < np.median(p[:, 1])]
    p[:, 0] -= np.median(front[:, 0]) if name == "crocodile" else (p[:, 0].max() + p[:, 0].min()) / 2
    if name == "crocodile":
        # Only the back, the eyes and the nostrils show.
        p[:, 1] -= p[:, 1].min() + 1.85
        p[:, 2] -= np.percentile(p[:, 2], 99.7) - .24
    elif name == "shark":
        p[:, 1] -= p[:, 1].min() + 1.33
        p[:, 2] -= p[:, 2].max() - .62
    elif name == "manta":
        p[:, 1] -= p[:, 1].min() + 1.25
        p[:, 2] -= p[abs(p[:, 0]) > 1.2][:, 2].mean()
    else:
        p[:, 1] -= (p[:, 1].max() + p[:, 1].min()) / 2
        p[:, 2] -= p[:, 2].min()
    return p


def crumbs(mesh, share=.02):
    """Drops loose bits that belong to nothing."""
    bm = bmesh.new()
    bm.from_mesh(mesh)
    left = set(bm.faces)
    parts = []
    while left:
        stack, part = [left.pop()], []
        while stack:
            f = stack.pop()
            part.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g in left:
                        left.remove(g)
                        stack.append(g)
        parts.append(part)
    biggest = max(len(q) for q in parts)
    gone = [f for q in parts if len(q) < biggest * share for f in q]
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    bm.to_mesh(mesh)
    bm.free()
    return len(parts), len(gone)


def recolor(name, color, normal):
    """What the generator got wrong."""
    if name == "manta":
        # The pale belly had run over the head: seen from above a manta is dark all over.
        pale = skins.smooth(.035, .09, color.mean(1)) * skins.smooth(-.10, .20, normal[:, 2])
        back = np.array((.020, .025, .034)) * (.6 + .5 * color.mean(1, keepdims=True))
        return color * (1 - pale[:, None]) + back * pale[:, None]
    if name == "crocodile":
        # Bleached like a photograph from a zoo. In a brown river it is a dark log until it moves.
        return color * (.46, .47, .36)
    return color


def animal(name, out, pictures):
    spec = ANIMALS[name]
    source = skins.Source(name, lambda p: place(name, p.copy()))
    obj = bpy.data.objects.new(name, source.mesh.copy())
    bpy.context.scene.collection.objects.link(obj)
    parts, gone = crumbs(obj.data)
    skins.thin(obj, spec["triangles"])
    skins.unwrap(obj)
    size = 1024
    sheet = skins.Sheet(obj.data, size, c.occlusion(obj.data, 20, .25 * spec["size"] ** .5))
    index, part = source.nearest(sheet.position)
    color = recolor(name, source.color(index, part), source.normal(index, part))
    color = color * (1 - (1 - sheet.shade[:, None]) * .45)
    picture = skins.srgb(sheet.image(color))
    path = os.path.join(pictures, f"animal_{name}.png")
    skins.write_png(path, picture)
    skins.shade_like(obj, source)
    look = bpy.data.materials.get("animal") or bpy.data.materials.new("animal")
    obj.data.materials.clear()
    obj.data.materials.append(look)
    c.export([obj], os.path.join(out, name + ".glb"))
    p = skins.vertices(obj.data)
    return obj, f"{name}: {c.triangles(obj)} triangles, {parts} parts, {gone} crumbs, {np.round(p.min(0), 2)} {np.round(p.max(0), 2)}"


def build(out, pictures, only=None):
    c.clear_scene()
    report, x = [], 0
    for name in ANIMALS:
        if only and name not in only:
            continue
        obj, line = animal(name, out, pictures)
        obj.location.x = x
        x += 3.2
        report.append(line)
    return "\n".join(report)

"""MERIDIAN light court tram; use Blender's scripting workspace or headless Blender.

blender --background --factory-startup --python make_tram.py -- ./Meridian Tram.json ./MeridianTram.blend
Paths containing spaces must be quoted. The script does not reset or delete the current scene.
Its output collection is built from the same recipe used by the runtime MeridianMesh emitter.
"""
import json
import math
from pathlib import Path
import sys
import bpy


def surface(p):
    w, h, d = (p[k] for k in ("w", "h", "d"))
    cut = min(min(w, d) * .46, p["cut"])
    if cut <= 0:
        verts = [(x*w/2, y*h/2, z*d/2) for y in (-1, 1)
                 for x,z in ((-1,-1),(1,-1),(1,1),(-1,1))]
        return verts, [(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)]

    bevel = min(.045, h*.28, cut*.55)
    verts, faces = [], []
    for y, inset in ((-h/2,bevel),(-h/2+bevel,0),(h/2-bevel,0),(h/2,bevel)):
        x, z = w/2-inset, d/2-inset
        s = cut-inset*.55
        verts.extend((a,y,b) for a,b in (
            (-x+s,-z),(x-s,-z),(x,-z+s),(x,z-s),
            (x-s,z),(-x+s,z),(-x,z-s),(-x,-z+s)))
    for layer in (0,8,16):
        for i in range(8):
            j=(i+1)%8
            faces.append((layer+i,layer+8+i,layer+8+j,layer+j))
    for i in range(1,7):
        faces.extend(((0,i,i+1),(24,25+i,24+i)))
    return verts, faces


def material(p, cache):
    key = p["color"], p["emit"]
    if key in cache:
        return cache[key]
    raw = [(key[0] >> shift & 255) / 255 for shift in (16,8,0)]
    rgb = tuple(x/12.92 if x<.04045 else ((x+.055)/1.055)**2.4 for x in raw)
    m = bpy.data.materials.new(f"Meridian / {key[0]:06X}" + (" / lit" if key[1] else ""))
    m.diffuse_color = (*rgb,1)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb,1)
    b.inputs["Roughness"].default_value = .43
    if key[1]:
        name = "Emission Color" if "Emission Color" in b.inputs else "Emission"
        b.inputs[name].default_value = (*rgb,1)
        b.inputs["Emission Strength"].default_value = key[1]
    cache[key]=m
    return m


def create(parts):
    collection = bpy.data.collections.new("MERIDIAN / Light Court Tram")
    bpy.context.scene.collection.children.link(collection)
    mats = {}
    for car in range(2):
        carriage = bpy.data.objects.new(f"MR-06 / carriage {car+1}",None)
        carriage.location.y = (car-.5)*6.96
        collection.objects.link(carriage)
        for part in parts:
            points, faces = surface(part)
            # Blender Z up, runtime Unity Y up. Swapping axes reverses winding.
            mesh = bpy.data.meshes.new(part["name"])
            mesh.from_pydata([(x,z,y) for x,y,z in points], [], [tuple(reversed(f)) for f in faces])
            mesh.update()
            obj = bpy.data.objects.new(part["name"], mesh)
            collection.objects.link(obj)
            obj.parent=carriage
            obj.location=(part["x"],part["z"],part["y"])
            mesh.materials.append(material(part,mats))
    return collection


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
    if not args:
        raise SystemExit("Pass the recipe path after --; optional second argument is a new .blend output.")
    recipe = Path(args[0]).resolve(strict=True)
    target = Path(args[1]).resolve() if len(args)>1 else None
    if target is not None and (target.exists() or target.suffix.lower()!=".blend"):
        raise ValueError(f"Refusing to overwrite or use non-.blend output: {target}")
    asset=create(json.loads(recipe.read_text(encoding="utf-8-sig"))["parts"])
    assert len(asset.objects)>2
    if target is not None:
        bpy.data.libraries.write(str(target),{asset},fake_user=True,compress=True)

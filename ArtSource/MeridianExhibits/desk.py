"""Reversible Blender handoff for the MERIDIAN exhibits. Never run inside a live Blender UI.

  blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python desk.py -- make IN OUT.blend
  blender --background --factory-startup --disable-autoexec OUT.blend --python-exit-code 1 --python desk.py -- export NEW_DIR

The script accepts only a fresh output path. No rendering or expanding running scenes.
"""
import struct
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from exhibits import PALETTE, Q
from verify import FILES, read, room_guard

ROLES=("Fixed construction","Rotating ceramic race","Witness drive","Index shelves","Suspended fragments")
FORMAT='MXE2'

def handed(p):
    return (p[0],p[2],p[1])

def palette():
    out=[]
    for i,(label,color) in enumerate(PALETTE):
        # Review lighting only. The palette ID, not Blender's shading graph, is exported.
        srgb=[((color>>k)&255)/255. for k in (16,8,0)]
        rgb=tuple(t/12.92 if t<.04045 else ((t+.055)/1.055)**2.4 for t in srgb)+(1.,)
        mat=bpy.data.materials.new(f'MERIDIAN / {label}')
        mat['Slot']=i
        mat.diffuse_color=rgb
        mat.use_nodes=True
        bsdf=mat.node_tree.nodes.get('Principled BSDF')
        bronze=i in range(4,8)
        bsdf.inputs['Base Color'].default_value=rgb
        bsdf.inputs['Metallic'].default_value=.62 if bronze else .24 if i in (2,3) else .03
        bsdf.inputs['Roughness'].default_value=.33 if bronze else .73 if i in (13,14,15) else .44
        if i==18:
            bsdf.inputs['Emission Color'].default_value=rgb
            bsdf.inputs['Emission Strength'].default_value=.65
        out.append(mat)
    return out

def native(source,root,collection,mats):
    data=read(source.read_bytes())
    room_guard(data)
    for role,pivot,packed,indices in data:
        coords={}
        remap=[]
        for q in packed:
            p=handed(tuple(k/Q for k in q[:3]))
            remap.append(coords.setdefault(p,len(coords)))
        faces=[tuple(remap[j] for j in reversed(indices[i:i+3])) for i in range(0,len(indices),3)]
        mesh=bpy.data.meshes.new(source.stem+' / '+ROLES[role])
        mesh.from_pydata(list(coords),[],faces)
        mesh.update()
        for mat in mats:
            mesh.materials.append(mat)
        for j,face in enumerate(mesh.polygons):
            face.material_index=packed[indices[j*3]][-1]
            face.use_smooth=False
        obj=bpy.data.objects.new(mesh.name,mesh)
        obj['Role']=role
        obj.parent=root
        obj.location=handed(tuple(k/Q for k in pivot))
        collection.objects.link(obj)

def make(src,out):
    if out.exists() or out.suffix.lower()!='.blend':
        raise ValueError(f'Provide a new .blend path, not {out}')
    if bpy.data.filepath:
        raise ValueError('Use make only in a new background session.')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    scene.unit_settings.system='METRIC'
    mats=palette()
    for i,title in enumerate(FILES):
        group=bpy.data.collections.new(f'{i+1:02d} / {title}')
        scene.collection.children.link(group)
        root=bpy.data.objects.new(title,None)
        root['Exhibit']=title
        root.empty_display_size=.12
        root.empty_display_type='ARROWS'
        group.objects.link(root)
        root.location.x=(i-1)*4.25
        native(src/(title+'.bytes'),root,group,mats)

    studio=bpy.data.collections.new('04 / Review light only')
    scene.collection.children.link(studio)
    camera=bpy.data.cameras.new('Three works')
    camera.type='ORTHO'
    camera.ortho_scale=13.2
    shot=bpy.data.objects.new(camera.name,camera)
    studio.objects.link(shot)
    shot.location=(1.0,-19,5.2)
    shot.rotation_euler=(Vector((0,0,.14))-shot.location).to_track_quat('-Z','Y').to_euler()
    scene.camera=shot
    for name,position,power,size,tone in (
        ('Ceramic key',(-4,-5,8),3100,7,(1,.89,.71)),
        ('Blue bounce',(5,-4,5),1300,6,(.71,.86,1)),
        ('Upper sill',(0,4,7),3500,7,(.92,.90,.76)),
    ):
        l=bpy.data.lights.new(name=name,type='AREA')
        l.energy=power
        l.shape='DISK'
        l.size=size
        l.color=tone
        obj=bpy.data.objects.new(name,l)
        studio.objects.link(obj)
        obj.location=position
        obj.rotation_euler=(-obj.location).to_track_quat('-Z','Y').to_euler()
    world=bpy.data.worlds.new('Gallery grey')
    scene.world=world
    world.use_nodes=True
    bg=world.node_tree.nodes.get('Background')
    bg.inputs['Color'].default_value=(.17,.23,.27,1)
    bg.inputs['Strength'].default_value=.5
    scene.render.engine='CYCLES'
    scene.cycles.samples=9
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1440
    scene.render.resolution_y=720
    scene.render.resolution_percentage=100
    scene.render.threads_mode='FIXED'
    scene.render.threads=2
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                view=area.spaces.active
                view.region_3d.view_perspective='ORTHO'
                view.region_3d.view_rotation=shot.rotation_euler.to_quaternion()
                view.region_3d.view_distance=15
                view.region_3d.view_location=(0,0,.24)
                view.shading.type='SOLID'
                view.shading.color_type='MATERIAL'
                view.overlay.show_overlays=False
    out.parent.mkdir(exist_ok=True,parents=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(out.resolve()),compress=True)

def pack(root):
    deps=bpy.context.evaluated_depsgraph_get()
    inv=root.matrix_world.inverted()
    chunks=[]
    for child in root.children:
        if child.type!='MESH' or 'Role' not in child:
            continue
        role=int(child['Role'])
        obj=child.evaluated_get(deps)
        space=inv @ obj.matrix_world
        origin=space.translation
        normal_matrix=space.to_3x3().inverted().transposed()
        piv=tuple(round(t*Q) for t in handed(origin))
        data=obj.to_mesh()
        try:
            data.calc_loop_triangles()
            poly={}
            indices=[]
            for triangle in data.loop_triangles:
                shader_id=triangle.material_index
                if not 0 <= shader_id < len(data.materials) or data.materials[shader_id] is None or 'Slot' not in data.materials[shader_id]:
                    raise ValueError(f'{child.name}: bind an exhibit material to every face.')
                paint=int(data.materials[shader_id]['Slot'])
                normal=tuple(round(v*127) for v in handed((normal_matrix @ triangle.normal).normalized()))
                for vi in reversed(triangle.vertices):
                    pos=space @ data.vertices[vi].co-origin
                    key=tuple(round(v*Q) for v in handed(pos))+normal+(paint,)
                    indices.append(poly.setdefault(key,len(poly)))
            chunks.append((role,piv,tuple(poly),tuple(indices)))
        finally:
            obj.to_mesh_clear()
    room_guard(chunks)
    raw=bytearray(struct.pack('<4sB',FORMAT.encode('ascii'),len(chunks)))
    for role,piv,verts,indices in sorted(chunks):
        raw.extend(struct.pack('<BhhhII',role,*piv,len(verts),len(indices)))
        for v in verts:
            raw.extend(struct.pack('<hhhbbbB',*v))
        raw.extend(struct.pack(f'<{len(indices)}H',*indices))
    read(raw)
    return raw

def export(out):
    if out.exists() and any(out.iterdir()):
        raise ValueError(f'Fresh output directory required: {out}')
    bpy.context.view_layer.update()
    roots={}
    for obj in bpy.context.scene.objects:
        if obj.type=='EMPTY' and 'Exhibit' in obj:
            title=obj['Exhibit']
            if title in roots:
                raise ValueError(f'Duplicate exhibit identity {title}')
            roots[title]=obj
    if set(roots)!=set(FILES):
        raise ValueError('Keep the three original exhibit identities.')
    payload={title:pack(roots[title]) for title in FILES}
    out.mkdir(exist_ok=True,parents=True)
    for title,raw in payload.items():
        with (out/(title+'.bytes')).open('xb') as f:
            f.write(raw)
        print(f'Exported {title}, {len(raw):,} B; pose bounds validated.')

def main(args):
    if not bpy.app.background:
        raise RuntimeError('Only a background session may open or export a handoff.')
    if args[0]=='make' and len(args)==3:
        make(Path(args[1]),Path(args[2]))
    elif args[0]=='export' and len(args)==2:
        export(Path(args[1]))
    else:
        raise ValueError('Use make IN OUT.blend or export NEW_DIR.')

if __name__=="__main__":
    main(sys.argv[sys.argv.index('--')+1:])

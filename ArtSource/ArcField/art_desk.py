"""Blender 5.2 background authoring round trip for MERIDIAN field art.

    blender --background --factory-startup --python-exit-code 1 --python art_desk.py -- make <bytes folder> <new .blend>
    blender --background <edited .blend> --python-exit-code 1 --python art_desk.py -- export <new bytes folder>

Call only from a new headless process. Existing deliveries are never overwritten.
The view layout is excluded during export. Keep the Field ID / Role properties,
root empties and palette assignments when making a variant.
"""
from pathlib import Path
import struct
import sys
import bpy
from mathutils import Vector

if not bpy.app.background or '--' not in sys.argv:
    raise RuntimeError('Run in an isolated Blender background process.')

DATA={
    'Arc04':'Micromanagement', 'Arc06':'Restructuring', 'Arc07':'Chain of Command',
    'Arc09':'Severance', 'Arc13':'Overtime', 'Standard':'Open sight', 'Reflex':'Reflex sight',
    'Prism':'Prism sight','Scope':'Relay scope', 'Thermic':'Thermic', 'Stasis':'Stasis',
    'Arc':'Arc', 'Phase':'Phase','Echo':'Echo'
}
ROLES=('Ceramic shell','Response shutter','Light cell','Phase rotor','Chrono film')
PALETTE=[
    ('Void',0x101419),('Graphite',0x22272B),('Slate',0x333C44),('Steel',0x525E69),
    ('Satin',0x97A6AE),('Ceramic',0xE6E2DA),('Ivory',0xF5EFE1),('Index',0xEF6D23),
    ('Brass',0xFC963C),('Power',0xFF8124),('Cyan',0x69E9ED),('Induction',0x459FFE),
    ('Highlight',0xFFEAC1),('Payload',0xFFA534),('Glass',0x63D6E4),('Veil',0xFFAF4C),
    ('Corona',0x8BBFFF),('Echo',0xFFCF64),('Cool shadow',0xC8C5BE),('Rim',0xB3CED9),
]

def palette():
    result=[]
    for index,(name,rgb) in enumerate(PALETTE):
        color=tuple((((rgb>>k)&255)/255.)**2.2 for k in (16,8,0))+(1.,)
        mat=bpy.data.materials.new(name=f'Field / {name}')
        mat['Palette']=index
        mat.diffuse_color=color
        if not mat.node_tree:
            mat.use_nodes=True
        bsdf=mat.node_tree.nodes.get('Principled BSDF')
        bsdf.inputs['Base Color'].default_value=color
        bsdf.inputs['Metallic'].default_value=.79 if index in (3,4,19) else .055
        bsdf.inputs['Roughness'].default_value=.3 if index in (3,4,19) else .46
        if index in (14,15):
            bsdf.inputs['Alpha'].default_value=.09
            bsdf.inputs['Roughness'].default_value=.18
            mat.diffuse_color=(*color[:3],.09)
        elif index in range(9,18):
            bsdf.inputs['Emission Color'].default_value=color
            bsdf.inputs['Emission Strength'].default_value=2.3
        result.append(mat)
    return result

def unpack(source,root,collection,mats):
    with source.open('rb') as f:
        if f.read(4)!=b'MRD2':
            raise ValueError(f'Bad artwork header: {source}')
        for _ in range(f.read(1)[0]):
            role,nv,ni=struct.unpack('<BII',f.read(9))
            raw=tuple(struct.iter_unpack('<hhhbbbB',f.read(nv*10)))
            tri=struct.unpack(f'<{ni}H',f.read(ni*2))
            points={}
            remap=[]
            z_axis=.013 if source.stem=='Arc09' and role==3 else -.003 if source.stem=='Arc04' and role==3 else 0
            for x,y,z,*_ in raw:
                # Unity and Blender differ in handedness. Flip the depth axis and reverse each triangle.
                point=(x/32000,z/32000,y/32000-z_axis)
                remap.append(points.setdefault(point,len(points)))
            faces=[tuple(remap[k] for k in reversed(tri[i:i+3])) for i in range(0,ni,3)]
            mesh=bpy.data.meshes.new(source.stem+' / '+ROLES[role])
            mesh.from_pydata(list(points),[],faces)
            mesh.update()
            for mat in mats:
                mesh.materials.append(mat)
            for i,face in enumerate(mesh.polygons):
                face.material_index=raw[tri[i*3]][6]
                face.use_smooth=False
            obj=bpy.data.objects.new(mesh.name,mesh)
            obj['Role']=role
            obj.parent=root
            obj.location=(0,0,z_axis)
            collection.objects.link(obj)

def make(src,out):
    if out.exists():
        raise FileExistsError(out)
    if not src.is_dir() or out.suffix.lower()!='.blend':
        raise ValueError('Expected a source folder and a new .blend path.')
    if bpy.data.filepath:
        raise RuntimeError('Make requires --factory-startup, not an open file.')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    mats=palette()
    roots={}
    groups=[]
    for title in ('01 / Field equipment','02 / Optical projections','03 / Element inlays'):
        group=bpy.data.collections.new(title)
        groups.append(group)
        scene.collection.children.link(group)
    for i,(name,subtitle) in enumerate(DATA.items()):
        group=groups[0 if i<5 else 1 if i<9 else 2]
        collection=bpy.data.collections.new(name+' / '+subtitle)
        group.children.link(collection)
        root=bpy.data.objects.new(name+'   |   '+subtitle,None)
        root['Field ID']=name
        root.empty_display_size=.035
        root.empty_display_type='PLAIN_AXES'
        collection.objects.link(root)
        roots[name]=root
        if i<5:
            root.location=(0,-.235,.465*(4-i))
        elif i<9:
            root.location=(0,-.775,.418*(8-i)+.29)
            root.rotation_euler.z=-1.05
            root.scale=(1.34,)*3
        else:
            root.location=(0,-1.34,.425*(13-i)+.22)
            root.scale=(.39,)*3
        assembly=list(mats)
        hues={'Arc07':(0.42,0.82,1),'Thermic':(1,.61,.33),'Stasis':(.63,.81,1),
              'Arc':(.39,.94,.92),'Phase':(.68,.57,1),'Echo':(1,.67,.84)}
        if name in hues:
            tint=tuple(k**2.2 for k in hues[name])+(1.,)
            assembly[13]=mat=mats[13].copy()
            mat.name='Field / Payload / '+name
            mat.diffuse_color=tint
            bsdf=mat.node_tree.nodes.get('Principled BSDF')
            bsdf.inputs['Base Color'].default_value=tint
            bsdf.inputs['Emission Color'].default_value=tint
        unpack(src/(name+'.bytes'),root,collection,assembly)

    # A lit inspection desk. No photos, HDR files, linked textures or executable text blocks.
    studio=bpy.data.collections.new('04 / Softboxes and camera')
    scene.collection.children.link(studio)
    focus=Vector((0,-.48,.88))
    for title,position,strength,tone,size in (
        ('Porcelain key',(-2.2,-1.5,3.8),210,(1,.91,.83),2.5),
        ('Steel rim',(1.2,.7,3.4),225,(.67,.85,1),2.25),
        ('Cold card',(-2.3,1.8,.65),125,(.82,.91,1),2.6)):
        data=bpy.data.lights.new(title,'AREA')
        data.energy=strength
        data.color=tone
        data.shape='DISK'
        data.size=size
        ob=bpy.data.objects.new(title,data)
        studio.objects.link(ob)
        ob.location=position
        ob.rotation_euler=(focus-ob.location).to_track_quat('-Z','Y').to_euler()
        ob.hide_set(True)
    world=bpy.data.worlds.new('Slate studio')
    world.color=(.019,.025,.034)
    scene.world=world
    camera=bpy.data.cameras.new('Survey')
    camera.type='ORTHO'
    camera.ortho_scale=2.53
    cam=bpy.data.objects.new('Survey',camera)
    studio.objects.link(cam)
    cam.location=(-4.8,-1.18,1.45)
    cam.rotation_euler=(focus-cam.location).to_track_quat('-Z','Y').to_euler()
    scene.camera=cam
    cam.hide_set(True)
    scene.render.engine='CYCLES'
    scene.cycles.samples=10
    scene.render.resolution_x=1440
    scene.render.resolution_y=1440
    scene.render.resolution_percentage=100
    scene.render.threads_mode='FIXED'
    scene.render.threads=3
    for area in bpy.context.screen.areas if bpy.context.screen else ():
        if area.type=='VIEW_3D':
            v=area.spaces.active
            v.shading.color_type='MATERIAL'
            v.overlay.show_floor=False
            v.overlay.show_axis_x=False
            v.overlay.show_axis_y=False
            v.overlay.show_extras=False
            v.region_3d.view_distance=2.78
            v.region_3d.view_location=focus
            v.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
            v.region_3d.view_perspective='ORTHO'
    bpy.context.view_layer.update()
    bpy.ops.wm.save_as_mainfile(filepath=str(out),compress=True,check_existing=True)
    print(f'{len(roots)} editable assemblies saved.')

def export(out):
    if out.exists() and any(out.iterdir()):
        raise FileExistsError('Use an empty folder to protect earlier exports.')
    out.mkdir(exist_ok=True,parents=True)
    graph=bpy.context.evaluated_depsgraph_get()
    roots={obj['Field ID']:obj for obj in bpy.context.scene.objects if 'Field ID' in obj}
    if set(roots)!=set(DATA):
        raise ValueError('Expected the 14 field prototypes, optics and carrier assemblies.')
    for key,root in roots.items():
        sections={}
        for obj in root.children_recursive:
            if obj.type!='MESH' or 'Role' not in obj:
                continue
            role=int(obj['Role'])
            if role<0 or role>=len(ROLES):
                raise ValueError(f'Invalid role on {obj.name}')
            verts,indices=sections.setdefault(role,({},[]))
            ev=obj.evaluated_get(graph)
            mesh=ev.to_mesh()
            matrix=root.matrix_world.inverted() @ ev.matrix_world
            mesh.calc_loop_triangles()
            for t in mesh.loop_triangles:
                mat=mesh.materials[t.material_index]
                color=int(mat['Palette'])
                points=[matrix @ mesh.vertices[k].co for k in t.vertices]
                normal=(points[1]-points[0]).cross(points[2]-points[0])
                if normal.length_squared<1e-22:
                    raise ValueError(f'Degenerate face: {obj.name}')
                normal.normalize()
                n=tuple(round(k*127) for k in (normal.x,normal.z,normal.y))
                quant=[tuple(round(k*32000) for k in (p.x,p.z,p.y)) for p in reversed(points)]
                if len(set(quant))<3:
                    raise ValueError(f'Vertices collapsed after quantization: {obj.name}')
                for p in quant:
                    indices.append(verts.setdefault(p+n+(color,),len(verts)))
            ev.to_mesh_clear()
        if 0 not in sections or (key.startswith('Arc0') or key=='Arc13') and not {1,2,3}.issubset(sections):
            raise ValueError('Missing required animation roles for '+key)
        with (out/(key+'.bytes')).open('xb') as f:
            f.write(b'MRD2'+bytes([len(sections)]))
            for role,(verts,tri) in sorted(sections.items()):
                if len(verts)>65535 or not tri:
                    raise ValueError(f'Check face count for {key} {role}')
                f.write(struct.pack('<BII',role,len(verts),len(tri)))
                for pt in verts:
                    f.write(struct.pack('<hhhbbbB',*pt))
                f.write(struct.pack(f'<{len(tri)}H',*tri))
    print(f'Exported {len(roots)} game meshes.')

args=sys.argv[sys.argv.index('--')+1:]
if args[0]=='make' and len(args)==3:
    make(Path(args[1]).resolve(), Path(args[2]).resolve())
elif args[0]=='export' and len(args)==2:
    export(Path(args[1]).resolve())
else:
    raise ValueError(__doc__)

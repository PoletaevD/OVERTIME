"""Operations-floor fitout. Blender Y is -Unity Z; model fronts face Blender +Y."""
from pathlib import Path
from math import sin, cos, pi, atan2
import bpy
from mathutils import Vector

root=Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
parts=[]
palette={2:(.035,.053,.08),5:(.20,.26,.31),6:(.88,.94,1),16:(.40,.50,.61),
         18:(.25,.65,1),21:(.035,.065,.09),23:(.75,.81,.87),27:(.10,.33,.62),28:(.66,.72,.76)}
materials={}
for index,col in palette.items():
    material=bpy.data.materials.new(str(index));material.diffuse_color=(*col,1)
    materials[index]=material

def add(kind,at,size,mat,align=None):
    if kind=='cube': bpy.ops.mesh.primitive_cube_add(size=1,location=at)
    else: bpy.ops.mesh.primitive_cylinder_add(vertices=24,radius=.5,depth=1,location=at)
    o=bpy.context.object;o.scale=size
    if align:o.rotation_euler=Vector(align).to_track_quat('Z','Y').to_euler()
    o.data.materials.append(materials[mat]);pieces.append(o)
    return o

def box(x,y,z,w,d,h,k):return add('cube',(x,y,z),(w,d,h),k)
def bar(a,b,width,depth,k):
    av,bv=Vector(a),Vector(b)
    return add('cube',(av+bv)/2,(width,depth,(bv-av).length),k,bv-av)
def tube(a,b,r,k):
    av,bv=Vector(a),Vector(b)
    return add('pipe',(av+bv)/2,(2*r,2*r,(bv-av).length),k,bv-av)
def face(x,z,r,d,k,y=.125):return tube((x,y,z),(x,y+d,z),r,k)

def finish(name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in pieces:o.select_set(True)
    bpy.context.view_layer.objects.active=pieces[0]
    bpy.ops.object.join();o=bpy.context.object;o.name=name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    mesh=o.data;uv=mesh.uv_layers.active or mesh.uv_layers.new(name='SurfaceID')
    for face in mesh.polygons:
        index=int(o.material_slots[face.material_index].material.name)
        for corner in face.loop_indices:uv.data[corner].uv=((index+.5)/32,.5)
    # The procedural renderer batches submesh zero; all finish IDs live in the UV strip.
    mesh.materials.clear();mesh.materials.append(materials[2])
    for face in mesh.polygons:face.material_index=0
    o.asset_mark();parts.append(o);pieces.clear()

pieces=[]
# Wide dispatch board: a physical mimic diagram with illuminated junctions and a status bank.
box(0,0,0,3.8,.12,2.1,2);box(0,.064,0,3.68,.04,1.98,21)
for z in (-.96,.97):box(0,.095,z,3.59,.05,.028,16)
for j in range(3):
    zz=-.47+j*.40;box(-.30,.096,zz,2.47,.025,.025,23)
    for i in range(4):
        x=-1.38+i*.63;face(x,zz,.061,.018,18 if (i+j)%3==0 else 28,.115)
        if i%2==j%2:bar((x,.10,zz),(x+.19,.10,zz+.19),.035,.029,27)
for j in range(7):
    box(1.37,.11,-.72+.21*j,.49,.034,.10,5)
    box(1.21,.134,-.72+.21*j,.072,.022,.042,18)
finish('V04MimicBoard')

# Reel housing, pair of real raised flanges and alternating hubs; room-side wall plate.
box(0,0,0,2.62,.12,1.56,2);box(0,.074,0,2.49,.045,1.42,5)
for x in (-.64,.64):
    face(x,.085,.48,.06,2);face(x,.085,.425,.025,16,.186)
    for j in range(6):
        a=j*pi/3;face(x+.282*cos(a),.085+.282*sin(a),.085,.016,21,.214)
    face(x,.085,.124,.026,28,.212);face(x,.085,.052,.022,2,.240)
for x in (-.8,-.4,0,.4,.8):box(x,.118,-.53,.21,.045,.064,18 if x==0 else 2)
finish('V04TapeDeck')

# Flanged supply manifold mounted to the machine wall, valves above a catch tray.
for x in (-1.25,0,1.25):box(x,0,0,.22,.21,1.62,5)
for z,r in ((-.37,.19),(.24,.24)):
    tube((-1.84,.24,z),(1.84,.24,z),r,27 if z>0 else 5)
    for x in (-1.62,-.48,.61,1.59):tube((x-.037,.24,z),(x+.037,.24,z),r+.052,16)
for x in (-1.1,.37):
    tube((x,.23,.26),(x,.23,.66),.084,16);face(x,.65,.14,.065,23,.18)
box(0,.18,-.76,3.75,.46,.085,2)
finish('V04BusDuct')

# Half-height V-brace between receiver shoes bolted to a four-metre facade module.
for x in (-1.86,1.86):box(x,0,.5,.21,.11,1,16)
bar((-1.86,0,0),(0,0,.97),.13,.11,5);bar((0,0,.97),(1.86,0,0),.13,.11,5)
box(0,0,.975,3.9,.13,.052,16)
finish('V04TrussBay')

# Freestanding rotary converter in a 4 m service bay. The driven gearbox, tapered
# coupling and finned generator are separate solids on two bolted mounting feet.
box(0,0,.16,3.54,1.88,.32,5);box(0,0,.333,3.44,1.75,.035,21)
for x in (-1.20,.86):
    for y in (-.57,.57):
        box(x,y,.51,.42,.26,.33,16);box(x,y,.378,.65,.36,.078,2)
for y in (-.859,.859):box(0,y,.16,3.40,.035,.050,23)
zc=1.19
tube((-1.63,0,zc),(-.86,0,zc),.68,27)
tube((-.86,0,zc),(-.47,0,zc),.40,16)
tube((-.47,0,zc),(1.32,0,zc),.76,27)
for x in (-1.57,-1.34,-.88,-.46,.06,.58,1.30):
    r=.72 if x<-.5 else .80
    tube((x-.037,0,zc),(x+.037,0,zc),r,5)
for j in range(13):
    a=2*pi*j/13;yy=.77*cos(a);zz=zc+.77*sin(a)
    for x in (-1.58,-.46,1.30):
        r=.94 if x<-1 else 1
        tube((x-.051,yy*r,zc+(zz-zc)*r),(x+.051,yy*r,zc+(zz-zc)*r),.045,16)
for j in range(13):
    a=2*pi*j/13;tube((-.38,.747*cos(a),zc+.747*sin(a)),(1.23,.747*cos(a),zc+.747*sin(a)),.044,27)
tube((1.32,0,zc),(1.54,0,zc),.60,5)
tube((1.54,0,zc),(1.58,0,zc),.48,2)
for i in range(-3,4):
    radius=(.47**2-(i*.11)**2)**.5
    bar((1.605,-radius,zc+i*.11),(1.605,radius,zc+i*.11),.034,.036,16)
box(.51,0,2.025,.69,.52,.24,16)
box(.51,.008,2.163,.73,.60,.056,2)
tube((.40,.23,2.03),(.40,.64,2.03),.078,5)
tube((.40,.64,2.03),(.40,.64,1.59),.078,5)
box(.38,.763,1.22,.55,.050,.25,21)
for x in (.20,.30,.40,.50):box(x,.795,1.24,.043,.018,.063,18)
finish('V04RotaryConverter')


assert len(parts)==5 and all(len(o.data.uv_layers)>0 and len(o.data.polygons)>=30 for o in parts)
out=root/'Assets/Resources/MeridianOperationsKit.fbx'
bpy.ops.export_scene.fbx(filepath=str(out),object_types={'MESH'},axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',bake_anim=False,path_mode='STRIP')
for i,o in enumerate(parts):o.location=(4.5*i,0,0)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name('MeridianOperationsKit.blend')),compress=True)

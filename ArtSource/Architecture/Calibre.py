"""MERIDIAN Calibre M-60. Author in Blender, export one coloured mesh per moving assembly.
Run blender --background --factory-startup --python Calibre.py -- <project folder>.
This script refuses to run interactively or over an open .blend.
"""
import bpy
import math
import os
import pathlib
import struct
import sys
from mathutils import Vector

if not bpy.app.background or bpy.data.filepath:
    raise RuntimeError("Run from an empty background instance only")
root = pathlib.Path(sys.argv[sys.argv.index('--')+1]).resolve()
source = root / "ArtSource" / "Architecture"
target = root / "Assets" / "Resources" / "Meridian Works"
source.mkdir(parents=True, exist_ok=True)
target.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
PI = math.pi
TAU = 2*PI
MATS = {
    'Ceramic': (0xe6e2da,0),
    'Pearl': (0xfff8e8,0),
    'Cerulean': (0x8db8c0,0),
    'Platinum': (0x939fa1,0),
    'Titanium': (0x667882,0),
    'Gunmetal': (0x384551,0),
    'Graphite': (0x19232b,0),
    'Gap': (0x090f17,0),
    'Index': (0xfff8df,1.35),
    'Power': (0x69e9ed,1.72),
    'Reverse': (0xb39fef,1.25),
    'Outage': (0xff792b,1.55)
}
for name,(hexval,power) in MATS.items():
    c=[((hexval>>k)&255)/255 for k in (16,8,0)]
    m=bpy.data.materials.new(name)
    m.diffuse_color=(*(x**2.2 for x in c),1)
    m.metallic=.6 if name in ('Titanium','Gunmetal','Platinum') else .14
    m.roughness=.37

# Assembly space is measured in metres, looking along +Y.
class Part:
    def __init__(self, name, bevel=.008):
        self.name=name
        self.bevel=bevel
        self.verts=[]
        self.faces=[]
        self.indices=[]
    def face(self, v, mat):
        self.faces.append(v)
        self.indices.append(list(MATS).index(mat))
    def mesh(self,verts,faces,mat):
        base=len(self.verts)
        self.verts.extend(verts)
        for f in faces:
            self.face([base+i for i in f],mat)
    def arc(self, inside,outside,y,depth,a,b,mat,steps=0):
        n=steps or max(2,round((b-a)*.70))
        verts=[]
        faces=[]
        for i in range(n+1):
            t=math.radians(a+(b-a)*i/n)
            for rad,off in ((inside,-depth/2),(outside,-depth/2),(outside,depth/2),(inside,depth/2)):
                verts.append((math.sin(t)*rad,y+off,math.cos(t)*rad))
            if i:
                j=(i-1)*4
                for u,v in ((0,1),(1,2),(2,3),(3,0)):
                    faces.append((j+u,j+u+4,j+v+4,j+v))
        faces+=[(0,1,2,3),(n*4+3,n*4+2,n*4+1,n*4)]
        self.mesh(verts,faces,mat)
    def tile(self,angle,rad,y,across,depth,length,mat,tip=1):
        a=math.radians(angle)
        d=Vector((math.sin(a),0,math.cos(a)))
        w=Vector((math.cos(a),0,-math.sin(a)))
        v=[]
        for i in (-1,1):
            c=d*(rad+i*length/2)+Vector((0,y,0))
            for j,k in ((-1,-1),(1,-1),(1,1),(-1,1)):
                v.append(c+w*(j*(tip if i>0 else 1)*across/2)+Vector((0,k*depth/2,0)))
        self.mesh(v,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],mat)
    def finish(self):
        mesh=bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.verts,[],self.faces)
        mesh.update()
        for mat in MATS:
            mesh.materials.append(bpy.data.materials[mat])
        for p,index in zip(mesh.polygons,self.indices):
            p.material_index=index
        obj=bpy.data.objects.new(self.name,mesh)
        bpy.context.scene.collection.objects.link(obj)
        import bmesh
        bm=bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        if self.bevel:
            mod=obj.modifiers.new(name="Micro chamfer",type='BEVEL')
            mod.width=self.bevel
            mod.segments=2
            mod.limit_method='ANGLE'
            mod.angle_limit=math.radians(25)
            mod.harden_normals=True
            obj.modifiers.new(name="Normal pass",type='WEIGHTED_NORMAL')
        return obj

stator=Part('00 Stator')
stator.arc(.25,2.52,.38,.38,0,360,'Graphite',128)
stator.arc(2.42,2.66,.25,.49,0,360,'Gunmetal',144)
stator.arc(2.33,2.38,-.01,.04,0,360,'Platinum',144)
stator.arc(2.13,2.25,.04,.06,0,360,'Gap',128)
stator.arc(1.48,1.66,.03,.19,0,360,'Titanium',112)
stator.arc(1.37,1.49,-.03,.22,0,360,'Ceramic',104)
stator.arc(.28,1.35,.04,.18,0,360,'Gap',96)
stator.arc(.45,.92,-.06,.09,0,360,'Graphite',96)
for j in range(12):
    a=j*30
    stator.arc(2.42,2.88,.18,.44,a+1,a+29,'Ceramic' if j not in (2,7) else 'Cerulean',16)
    stator.arc(2.76,2.93,.22,.33,a+1.6,a+6.8,'Titanium',6)
    stator.arc(2.48,2.73,-.074,.12,a+3,a+5,'Graphite',3)
    stator.arc(2.48,2.73,-.074,.12,a+25,a+27,'Graphite',3)
    stator.arc(2.49,2.71,-.049,.066,a+7,a+23,'Pearl',9)
    stator.tile(a+15,2.592,-.096,.154,.034,.038,'Gunmetal')
    stator.tile(a+15,2.592,-.126,.052,.034,.038,'Power' if j in (0,3,6,9) else 'Platinum')
    stator.arc(1.05,1.323,-.023,.124,a+1.4,a+28.6,'Graphite' if j%3 else 'Gunmetal',14)
    stator.arc(.94,1.0,-.116,.02,a+2,a+23,'Power',12)
    stator.tile(a+15,1.688,-.12,.14,.08,.28,'Ceramic')
    stator.tile(a+15,1.71,-.166,.072,.032,.17,'Index')
for j in range(60):
    a=j*6+3
    stator.tile(a,1.877,-.04,.025,.095,.235 if j%5==2 else .105,'Platinum')
    stator.tile(a,2.285,-.058,.026,.13,.084,'Index' if j%5==2 else 'Titanium')
stator.finish()

rotor=Part('10 Dial train',.005)
for i in range(6):
    a=i*60 + .6
    rotor.arc(1.967,2.172,-.116,.158,a,a+58,'Ceramic' if i!=1 else 'Cerulean',27)
    rotor.arc(2.074,2.141,-.197,.038,a+4,a+51,'Graphite',24)
    rotor.arc(2.092,2.12,-.223,.022,a+7,a+(48 if i%2 else 29),'Power' if i!=1 else 'Outage',22)
    rotor.tile(a+56,2.066,-.22,.04,.05,.106,'Titanium')
for i in range(36):
    rotor.tile(i*10,1.99,-.222,.028,.052,.066,'Gunmetal')
rotor.finish()

gimbal=Part('20 Flywheel',.006)
for i in range(3):
    a=i*120
    gimbal.arc(2.977,3.126,.07,.217,a+2,a+114,'Platinum',60)
    gimbal.arc(3.043,3.104,-.055,.046,a+5,a+93,'Gunmetal',50)
    gimbal.arc(3.061,3.089,-.087,.028,a+8,a+86,'Power',45)
    gimbal.arc(2.918,3.192,.04,.353,a+97,a+109,'Ceramic',8)
    for k in range(6):
        gimbal.tile(a+98+1.84*k,3.044,-.15,.048,.045,.134,'Graphite')
gimbal.finish()

pinion=Part('30 Balance spring',.005)
for j in range(8):
    a=j*45+1
    pinion.arc(.52,.81,-.165,.17,a,a+42,'Platinum' if j%4 else 'Cerulean',24)
    pinion.arc(.63,.75,-.261,.079,a+4,a+38,'Graphite',14)
    pinion.tile(a+38,.50,-.17,.085,.134,.39,'Titanium')
    pinion.tile(a+38,.53,-.25,.041,.028,.265,'Index')
pinion.arc(.313,.37,-.13,.16,0,360,'Ceramic',56)
pinion.finish()

pointers=Part('40 Hours')
pointers.tile(305,.68,-.363,.16,.09,1.43,'Ceramic',.46)
pointers.tile(305,.74,-.415,.037,.023,1.22,'Titanium',.64)
pointers.tile(66,.868,-.361,.115,.084,1.825,'Ceramic',.38)
pointers.tile(66,.767,-.425,.036,.023,1.52,'Index',.54)
pointers.arc(.036,.278,-.38,.29,0,360,'Graphite',64)
pointers.finish()
sweep=Part('50 Second',.004)
sweep.tile(0,.847,-.547,.062,.047,2.47,'Outage',.64)
sweep.tile(180,.311,-.547,.209,.048,.27,'Outage')
sweep.arc(.12,.214,-.566,.139,0,360,'Ceramic',60)
sweep.arc(.022,.116,-.629,.061,0,360,'Outage',44)
sweep.finish()

# Consolidate colour slots into a vertex stream, avoiding dozens of materials per ring.
# Blender's -Y front becomes Unity's -Z; reverse the winding in this left-handed basis.
bpy.context.view_layer.update()
graph=bpy.context.evaluated_depsgraph_get()
scene=bpy.context.scene
objects=sorted((o for o in scene.objects if o.type=='MESH'),key=lambda x:x.name)
with (target/'Calibre.bytes').open('wb') as f:
    f.write(struct.pack('<II',0x314d564f,len(objects)))
    for obj in objects:
        final=obj.evaluated_get(graph)
        mesh=final.to_mesh()
        mesh.calc_loop_triangles()
        points=[]
        indices=[]
        table={}
        for tri in mesh.loop_triangles:
            name=mesh.materials[tri.material_index].name
            rgb,glow=MATS[name]
            for li in reversed(tri.loops):
                vi=mesh.loops[li].vertex_index
                n=mesh.corner_normals[li].vector
                p=mesh.vertices[vi].co
                key=(vi,tri.material_index,*[round(x,4) for x in n])
                if key not in table:
                    table[key]=len(points)
                    points.append(struct.pack('<6f4Bf',p.x,p.z,p.y,n.x,n.z,n.y,(rgb>>16)&255,(rgb>>8)&255,rgb&255,255,glow))
                indices.append(table[key])
        f.write(struct.pack('<II',len(points),len(indices)))
        for v in points: f.write(v)
        f.write(struct.pack('<%dI'%len(indices),*indices))
        print(obj.name,len(points),len(indices)//3,'triangles')
        final.to_mesh_clear()
bpy.ops.wm.save_as_mainfile(filepath=str(source/'Calibre.blend'),compress=True)


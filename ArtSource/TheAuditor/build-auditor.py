"""Build the articulated MERIDIAN inspection chassis. Blender 4.4: blender -b -P this_file."""
import bpy, math
from mathutils import Vector
from math import sin,cos,pi,radians as rad
from pathlib import Path
src=Path(__file__).resolve().parent
dst=src.parents[1]/"Assets/Art/The Auditor"
dst.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
def mat(n,c,m,r,power=0):
    a=bpy.data.materials.new(n); a.use_nodes=True; b=a.node_tree.nodes.get('Principled BSDF')
    a.diffuse_color=(*c,1); b.inputs['Base Color'].default_value=(*c,1)
    b.inputs['Metallic'].default_value=m;b.inputs['Roughness'].default_value=r
    if power: b.inputs['Emission Color'].default_value=(*c,1);b.inputs['Emission Strength'].default_value=power
    return a
materials=[mat('A01 Ceramic',(.66,.73,.81),.42,.28),mat('A01 Polar silver',(.37,.45,.53),.72,.24),mat('A01 Graphite',(.045,.065,.092),.7,.32),mat('A01 Black gasket',(.011,.018,.024),.12,.52),mat('A01 Copper',(.68,.21,.045),.67,.31),mat('A01 Cyan',(.025,.75,.93),.18,.2,2.1),mat('A01 Amber',(1,.34,.024),.12,.23,2.4),mat('A01 Ice',(.31,.9,1),.22,.19,1.35),mat('A01 Blue glass',(.016,.14,.19),.74,.19)]
root=bpy.data.objects.new('AUDITOR V2',None);bpy.context.collection.objects.link(root)
groups={}
def group(n,o):
    global verts,faces,slots,origin
    verts,faces,slots=[],[],[];origin=Vector(o);groups[n]=(origin,verts,faces,slots)
def geom(v,f,materials_):
    i=len(verts); verts.extend([tuple(Vector(p)-origin) for p in v]);faces.extend([tuple(i+j for j in q) for q in f])
    slots.extend(materials_ if isinstance(materials_,list) else [materials_]*len(f))
def rings(rows,m):
    n=len(rows[0]);f=[tuple(reversed(range(n))),tuple((len(rows)-1)*n+i for i in range(n))]
    f += [(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(len(rows)-1) for i in range(n)]
    geom(sum(rows,[]),f,m if isinstance(m,int) else [m[0],m[-1]]+m*(len(rows)-1))
def line(points,r,m,n=8):
    pts=[Vector(p) for p in points];rows=[]
    for i,p in enumerate(pts):
        d=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        a=d.cross(Vector((0,1,0)) if abs(d.y)<.96 else Vector((0,0,1))).normalized(); b=d.cross(a)
        rows.append([p+r*(a*cos(2*pi*k/n)+b*sin(2*pi*k/n)) for k in range(n)])
    rings(rows,m)
def angular(deg,r,y): a=rad(deg);return (r*cos(a),y,r*sin(a))
def arc(a,b,r,y,t,m):
    line([angular(a+(b-a)*i/32,r,y) for i in range(33)],t,m)
def sheet(poly,y,depth,m):
    rows=[[(x,y,z) for x,z in poly],[(x,y+depth,z) for x,z in poly]];rings(rows,m)
def pin(x,z,y,d,r,m,n=16):line([(x,y,z),(x,y+d,z)],r,m,n)
def band(degs,outer,inner,y,d,mats):
    # Polygon sections across radius and depth: bright ridge, sloped face, dark rebate.
    rows=[]
    for a,ro,ri in zip(degs,outer,inner):
        w=ro-ri
        rows.append([angular(a,ro-.12*w,y+.1),angular(a,ro,y+.24*d),angular(a,ro-.04*w,y+d),angular(a,ri+.12*w,y+d),angular(a,ri,y+.66*d),angular(a,ri+.12*w,y+.12),angular(a,ro-.46*w,y)])
    rings(rows,mats)
def radial_sheet(pol,y,d,m):sheet([(r*cos(rad(a)),r*sin(rad(a))) for a,r in pol],y,d,m)
# The rear is an active machine: spine, stacked inspection cartridge, bearing races and return buses.
group('01 - Phase chassis',(0,0,0))
for R,y,t,m in [(1.13,.14,.164,2),(.97,-.06,.08,1),(.89,-.14,.043,5),(.77,-.025,.18,2),(.65,-.19,.04,1)]:
    arc(0,360,R,y,t,m)
for i in range(20):
    a=i*18
    band([a-3,a+3],[1.22]*2,[.94]*2,.04,.27,[2,3,2,1,2,1,2])
for s in [-1,1]:
    sheet([(s*.30,1.59),(s*.48,1.28),(s*.38,-1.47),(s*.16,-1.78)],.12,.48,2)
    for k in range(2):
        line([(s*(.25+.095*k),.61,1.22),(s*(.64+.10*k),.67,.91),(s*(.91+.1*k),.68,.37),(s*(.91+.1*k),.66,-.41),(s*(.53+.10*k),.65,-1.09),(s*.31,.58,-1.35)],.038,4 if k else 3)
for i in range(16):
    z=-1.52+i*.185
    sheet([(-.24,z),(.23,z),(.26,z+.095),(-.26,z+.095)],.56,.095,5 if i%5==1 else 2)
for i in range(8):
    a=22.5+i*45
    line([angular(a,.51,-.08),angular(a,.9,-.08),angular(a,1.19,.09)],.072,2)
# Double-faceted non-spherical core with an ice-white tip. Kept discrete for animation.
group('02 - Audit prism',(0,-.35,0))
rows=[[(0,-.35,.67)]*8]
for z,r,y,ang in [(.22,.40,-.41,22.5),(-.09,.47,-.39,0),(-.37,.28,-.35,22.5)]:
    rows.append([(r*cos(rad(45*i+ang)),y+.81*r*sin(rad(45*i+ang)),z) for i in range(8)])
rows.append([(.015,-.36,-.68)]*8)
for j in range(len(rows)-1):
    for i in range(8):
        q=[rows[j][i],rows[j][(i+1)%8],rows[j+1][(i+1)%8],rows[j+1][i]]
        q=list(dict.fromkeys(q))
        geom(q,[tuple(range(len(q)))],[7,5,8,5,7,5,8,5][(i+j)%8])
for i in [3,5,6,7]:
    line([rows[0][i],rows[1][i],rows[2][i],rows[3][i],rows[4][i]],.009,7,5)
# Pointed central inspection mask: engraved axial split, narrow orange optic and off-axis fin crown.
group('03 - Optical mask',(0,.08,.92))
sheet([(-.51,1.49),(-.6,1.87),(-.23,2.28),(.11,2.36),(.44,2.07),(.45,1.52),(.08,.50),(-.10,.56)],-.07,.60,2)
def facet(v,m):rings([v,[(x,y+.025,z) for x,y,z in v]],m)
tip=(.025,-.55,.47);ridge=(.012,-.69,1.31)
for side in [-1,1]:
    e=(side*.53,-.18,1.69); high=(side*.29,-.16,2.05+(side<0)*.20); top=(side*.07,-.19,2.38+(side<0)*.16)
    facet([tip,ridge,e],2 if side<0 else 3);facet([e,ridge,high],2);facet([high,ridge,top],1 if side<0 else 2)
    line([(side*.05,-.65,1.29),(side*.43,-.29,1.48)],.018,6)
    sheet([(side*.11,1.7),(side*.30,1.94),(side*.31,2.32+(side<0)*.19),(side*.12,2.49+(side<0)*.17)],.0,.22,0)
for k in range(8):
    a=rad(14+8*k);w=.14-.009*k; x,z=.28+.034*k,1.58+.05*k
    sheet([(x,z),(x+w,z-.024),(x+.87*cos(a),z+.87*sin(a))],.30+.038*k,.07,4 if k%3==0 else 1)
# Four independent arcs. Each is built in world coordinates relative to its actual hinge.
for label,sign,up,rescale in [('Port crown',-1,1,1.04),('Starboard crown',1,1,.91),('Port keel',-1,-1,.87),('Starboard keel',1,-1,1.)]:
    def ang(a): b = a + (8 if up>0 else 4) + (5 if label=="Port crown" else 0); return (180-b if sign<0 else b)*up
    def point(a,r,y):return angular(ang(a),r*rescale,y)
    hx,hz=sign*1.14,up*.21
    group('Pivot - '+label,(hx,.05,hz))
    # Three nested pivot discs and through-fastener.
    for y,d,r,m in [(-.36,.63,.24,2),(-.40,.07,.217,1),(-.445,.1,.132,3),(-.46,.06,.073,1)]:
        pin(hx,hz,y,d,r,m)
    for delta in [0,.16]:
        line([(hx,-.04+delta,hz),(sign*1.53,.14+delta,up*.56),point(32,1.72,.09+delta),point(55,1.79,-.08+delta)],.105,2)
        line([(hx,.25+delta,hz),point(19,1.49,.37+delta),point(37,1.57,.4+delta),point(62,1.86,.24+delta)],.038,4 if delta else 3)
    for k in range(9):
        a=11+4.4*k; line([point(a,1.63,.02),point(a,1.82,.33)],.048,2)
    def plate(angles,outer,inner,y,d,ms):
        band([ang(a) for a in angles],[r*rescale for r in outer],[r*rescale for r in inner],y,d,ms)
    plate([-4,8,24,44,59,68],[2.12,2.19,2.23,2.25,2.29,2.30],[1.74,1.56,1.61,1.81,2.04,2.285],-.21,.65,[2,2,3,2,1,2,2])
    plate([-5,5,22,36,49,60,67],[2.05,2.255,2.38,2.47,2.38,2.32,2.31],[1.77,1.49,1.48,1.74,2.03,2.14,2.30],-.34,.48,[0,1,2,1,2,0,0])
    plate([8,15,28,41,49],[2.245,2.32,2.36,2.34,2.305],[2.045,2.01,2.03,2.16,2.28],-.372,.14,[1,0,1,2,2,1,0])
    # Offset pauldron and separate lower chin casting, like two interlocking ceramic scales.
    if label=="Port crown" or label=="Starboard keel":
        plate([12,23,36,49,60,67],[2.25,2.46,2.51,2.45,2.35,2.31],[1.89,1.78,1.92,2.16,2.26,2.305],-.45,.22,[0,1,1,2,2,0,0])
        radial_sheet([(ang(25),2.18*rescale),(ang(26),2.08*rescale),(ang(39),2.28*rescale),(ang(39.8),2.32*rescale)],-.465,.025,2)
    for a,b,r,m in [(16,33,2.13,5),(18,43,1.777,4)]:
        line([point(a+(b-a)*i/12,r+.04*i/12,-.38 if m==5 else -.27) for i in range(13)],.015,m)
    for k in range(5):
        a=3+k*4;line([point(a,1.86,.43),point(a+2,2.045,.43)],.031,1)
    for a,r in [(8,2.15),(34,2.2),(54,2.14)]:
        x,y,z=point(a,r,-.35);pin(x,z,y,.06,.027,3,8)
    # MERIDIAN double slash applied as shallow inlay, no floating text cards.
    for k in [0,1]:
        a=12+k*2.35;radial_sheet([(ang(a),1.86*rescale),(ang(a+.85),1.86*rescale),(ang(a+2.7),2.02*rescale),(ang(a+1.85),2.02*rescale)],-.363,.014,2)
for n,(o,v,f,m) in groups.items():
    mesh=bpy.data.meshes.new(n);mesh.from_pydata(v,[],f);mesh.materials.clear()
    [mesh.materials.append(a) for a in materials]
    for q,i in zip(mesh.polygons,m): q.material_index=i
    ob=bpy.data.objects.new(n,mesh);bpy.context.collection.objects.link(ob);ob.parent=root;ob.location=o
    # Ensure proper front/back orientation, including mirrored sectors.
    import bmesh
    bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
    bevel=ob.modifiers.new('Broken machined edges','BEVEL');bevel.width=.011;bevel.segments=2;bevel.limit_method='ANGLE';bevel.angle_limit=.54
    weight=ob.modifiers.new('Machined normals','WEIGHTED_NORMAL');weight.keep_sharp=True
bpy.context.scene.unit_settings.system='METRIC'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(src/'The Auditor V2.blend'),compress=True)
bpy.ops.export_scene.fbx(filepath=str(dst/'The Auditor V2.fbx'),object_types={'EMPTY','MESH'},add_leaf_bones=False,axis_forward='-Z',axis_up='Y',use_mesh_modifiers=True,bake_anim=False)
print('A01 completed:',len(groups),'articulated groups')
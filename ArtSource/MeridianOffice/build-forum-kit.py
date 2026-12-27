"""Author the Forum's demountable wall furniture, in Unity metres (Y up). Blender 4.4+."""
from pathlib import Path
import math
import bpy

ROOT = Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
PALETTE = {0:"cbd1d7", 2:"222b38", 5:"536373", 6:"f1f5ff", 13:"bbc4cd",
           16:"8495a4", 21:"182b41", 27:"295e94", 28:"dae0e5", 29:"243449", 10:"73844a", 11:"314b39", 12:"526d40"}
mat = bpy.data.materials.new("Forum / enamel · graphite · porcelain")
mat.use_nodes=True
vc=mat.node_tree.nodes.new('ShaderNodeVertexColor'); vc.layer_name='Finish'
mat.node_tree.links.new(vc.outputs['Color'],mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
parts=[]
def piece(name):
    global vertices, polys, ids, key
    vertices,polys,ids,key=[],[],[],name
def prism(ring,y1,y2,k):
    lo=len(vertices); n=len(ring)
    # Coordinates and handedness mirror the existing Resources office kit importer.
    vertices.extend([(x,-z,y) for y in (y1,y2) for x,z in ring])
    polys.extend([tuple(lo+i for i in range(n)),tuple(lo+n+i for i in reversed(range(n)))])
    for i in range(n):
        j=(i+1)%n
        polys.append((lo+i,lo+n+i,lo+n+j,lo+j))
    ids.extend([k]*(n+2))
def box(x,y,z,w,h,d,k,ch=0):
    a,b=w/2,d/2
    pts=[(-a,-b),(a,-b),(a,b),(-a,b)]
    if ch:
        r=min(ch,.49*w,.49*d)
        pts=[(-a+r,-b),(a-r,-b),(a,-b+r),(a,b-r),(a-r,b),(-a+r,b),(-a,b-r),(-a,-b+r)]
    prism([(x+u,z+v) for u,v in pts],y-h/2,y+h/2,k)
def finish():
    m=bpy.data.meshes.new(key);m.from_pydata(vertices,[],polys);m.materials.append(mat);m.update()
    colors=m.color_attributes.new(name='Finish',type='BYTE_COLOR',domain='CORNER')
    uv=m.uv_layers.new(name='SurfaceID')
    for f,k in zip(m.polygons,ids):
        sr=[int(PALETTE[k][i:i+2],16)/255 for i in (0,2,4)]
        lin=[((c+.055)/1.055)**2.4 for c in sr]+[1]
        for i in f.loop_indices: uv.data[i].uv=((k+.5)/32,.5); colors.data[i].color=lin
    o=bpy.data.objects.new(key,m);bpy.context.collection.objects.link(o);o.asset_mark();parts.append(o)

piece("ForumPortalPier")
# Breaks between enamel cassettes reveal a continuous darker folded steel core.
box(0,2,0,.81,4,.32,2,.05)
for low,high in ((.135,.91),(.935,1.08),(1.135,1.24),(1.29,2.77),(2.79,3.83)):
    box(0,(low+high)/2,-.038,.78,high-low,.32,28,.045)
for s in (-1,1):
    for j in range(3): box(s*(.29+j*.027),2.02,-.204,.012,1.38,.014,16)
box(0,.068,-.027,.83,.135,.355,21,.04)
box(0,3.922,-.034,.84,.14,.355,29,.045)
finish()

piece("ForumRibbon")
# A shadow-gap soffit and blue return, sized as one joinable four-metre bay.
box(0,-.23,-.047,4,.46,.294,2)
box(0,-.19,-.177,3.989,.319,.118,28)
box(0,-.422,-.197,4,.038,.113,27)
box(0,-.456,-.101,3.97,.016,.079,6)
finish()

piece("ForumWayfinding")
# Kept independent of the text so the same cassette can identify each department.
box(0,0,-.065,5.72,1.57,.125,29,.045)
box(0,.002,-.144,5.596,1.46,.047,28,.029)
box(-2.482,0,-.171,.59,1.46,.031,27)
for j in range(4):box(2.28+j*.077,.01,-.172,.019,.96,.027,16)
for s in (-1,1): box(s*2.821,-.385,-.125,.049,.156,.041,13)
finish()

piece("ForumSkyMullion")
# Snap to the intersection of full-height glazing and the transom, with twin pressure caps.
box(0,0,-.02,4,.103,.155,21)
box(0,.019,-.106,3.993,.028,.034,16)
for x in (-1.91,1.91):box(x,.006,-.107,.10,.079,.04,5,.008)
finish()

piece("ForumConciergeRaft")
# A continuous bevelled island suspended from the slab, with a folded blue fascia,
# paired opal tubes, recessed acoustic slats and corner expansion joints.
box(0,0,0,6.8,.29,8.2,29,.46)
box(0,.15,0,6.68,.105,8.08,13,.44)
box(0,-.17,0,6.61,.12,8.0,27,.42)
box(0,-.235,0,6.35,.055,7.77,2,.4)
for s in (-1,1):
    box(s*2.83,-.273,0,.129,.054,6.82,6,.035)
    box(0,-.273,s*3.48,5.51,.054,.129,6,.035)
for j in range(17):
    box((j-8)*.262,-.304,0,.08,.105,6.40,5)
finish()

piece("ForumGalleryFascia")
# A bolt-together terrace edge; glazed balustrades above remain the original physical rails.
box(0,-.234,0,4,.46,.39,29)
box(0,-.225,-.213,3.988,.330,.064,27)
box(0,-.052,-.217,4,.046,.09,13)
box(0,-.423,-.216,3.94,.027,.059,6)
for s in (-1,1):box(s*1.72,-.213,-.256,.026,.186,.018,16)
finish()

piece("ForumPalm")
# One grouped kentia silhouette: angled lanceolate leaflets with a raised midrib.
def face(points,k):
    lo=len(vertices);vertices.extend((x,-z,y) for x,y,z in points)
    polys.append(tuple(range(lo,lo+len(points))));ids.append(k)
def leaf(p,ang,span,width,k,dip):
    x,y,z=p;dx,dz=math.cos(ang),math.sin(ang)
    a=(x,y,z); l=(x+dx*span*.43-dz*width,y+.08,z+dz*span*.43+dx*width)
    r=(x+dx*span*.43+dz*width,y+.05,z+dz*span*.43-dx*width)
    mid=(x+dx*span*.41,y+.125,z+dz*span*.41)
    tip=(x+dx*span,y-dip,z+dz*span)
    for tri in [(a,l,mid),(mid,l,tip),(a,mid,r),(mid,tip,r)]:
        face(tri,k);face(tri[::-1],11)
for branch in range(12):
    a=branch*2.39996; dx,dz=math.cos(a),math.sin(a); reach=.66+.16*(branch%3); h=.83+.11*(branch%4)
    for j in range(9):
        t=j/9; u=(j+1)/9
        def stem(v):return (dx*reach*v,.09+v*h+math.sin(v*math.pi)*.57,dz*reach*v)
        x,y,z=stem(t);ex,ey,ez=stem(u); w=.018*(1-.55*t)
        face([(x-w*dz,y,z+w*dx),(x+w*dz,y,z-w*dx),(ex+w*dz,ey,ez-w*dx),(ex-w*dz,ey,ez+w*dx)],10)
        if j>=2:
            for s in (-1,1):leaf((x,y,z),a+s*(.75+.48*(1-t)),.12+.32*math.sin(math.pi*t),.046,10 if branch%3==0 else 12,.085+.14*t)
finish()

assert len(parts)==7 and all(len(o.data.polygons)>14 for o in parts)
out=ROOT/'Assets'/'Resources'/'MeridianForumKit.fbx'
bpy.ops.export_scene.fbx(filepath=str(out), object_types={'MESH'}, axis_forward='-Z',axis_up='Y',
                         add_leaf_bones=False,bake_anim=False,use_triangles=True,mesh_smooth_type='FACE',
                         colors_type='SRGB',path_mode='STRIP')
for i,o in enumerate(parts):o.location=(6*i,0,0)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name('MeridianForumKit.blend')),compress=True)

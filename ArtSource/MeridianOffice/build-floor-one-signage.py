"""Floor One wall fit-out. Unity positions/units, front faces local -Z.
Run: blender --background --python build-floor-one-signage.py
"""
from pathlib import Path
import math
import bpy

ROOT = Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
PALETTE = {2:"222b38", 5:"536373", 6:"f1f5ff", 13:"bbc4cd", 15:"b0bfc9",
           16:"8495a4", 18:"8ebfff", 21:"182b41", 24:"32455c", 27:"295e94",
           28:"dae0e5", 29:"243449"}
mat = bpy.data.materials.new("Floor one / enamel, felt, luminous panels")
mat.use_nodes=True
vc=mat.node_tree.nodes.new('ShaderNodeVertexColor'); vc.layer_name='Finish'
mat.node_tree.links.new(vc.outputs['Color'],mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
parts=[]

def piece(name):
    global vertices, polys, ids, key
    vertices,polys,ids,key=[],[],[],name

def prism(ring,y1,y2,k):
    lo=len(vertices); n=len(ring)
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

def front(points, z, k):
    lo=len(vertices)
    vertices.extend((x,-z,y) for x,y in points)
    # Shape follows counterclockwise XY order in Unity; outward is -Z.
    polys.append(tuple(reversed(range(lo,lo+len(points)))))
    ids.append(k)

def line(a,b,width,z,k):
    dx=b[0]-a[0];dy=b[1]-a[1]
    l=math.hypot(dx,dy)
    nx=-dy/l*width*.5;ny=dx/l*width*.5
    front([(a[0]-nx,a[1]-ny),(b[0]-nx,b[1]-ny),(b[0]+nx,b[1]+ny),(a[0]+nx,a[1]+ny)],z,k)

def disc(x,y,r,z,k,n=24):
    front([(x+r*math.cos(2*math.pi*i/n),y+r*math.sin(2*math.pi*i/n)) for i in range(n)],z,k)

def label(text,x,y,z,size,k,align='LEFT'):
    """Build the type into the model, so it remains legible in the shared UV shader."""
    txt=bpy.data.curves.new('Type','FONT')
    txt.body=text;txt.size=size;txt.align_x=align;txt.resolution_u=4
    obj=bpy.data.objects.new('Type',txt);bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.update()
    ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());m=ev.to_mesh()
    lo=len(vertices)
    vertices.extend((v.co.x+x,v.co.z-z,v.co.y+y) for v in m.vertices)
    for poly in m.polygons:
        polys.append(tuple(lo+i for i in reversed(poly.vertices)));ids.append(k)
    ev.to_mesh_clear();bpy.data.objects.remove(obj,do_unlink=True);bpy.data.curves.remove(txt)

def finish():
    # Facing the visitor (local -Z, Blender +Y): orient typography physically readably.
    # Unity's FBX handedness conversion preserves the viewed design.
    vertices_view=[(-x,y,z) for x,y,z in vertices]
    m=bpy.data.meshes.new(key);m.from_pydata(vertices_view,[],[tuple(reversed(p)) for p in polys]);m.materials.append(mat);m.update()
    colors=m.color_attributes.new(name='Finish',type='BYTE_COLOR',domain='CORNER')
    uv=m.uv_layers.new(name='SurfaceID')
    for f,k in zip(m.polygons,ids):
        sr=[int(PALETTE[k][i:i+2],16)/255 for i in (0,2,4)]
        lin=[((c+.055)/1.055)**2.4 for c in sr]+[1]
        for i in f.loop_indices:uv.data[i].uv=((k+.5)/32,.5);colors.data[i].color=lin
    o=bpy.data.objects.new(key,m);bpy.context.collection.objects.link(o);o.asset_mark();parts.append(o)

def frame():
    # Shadow-gap mounting cassette and a pair of steel trim lines.
    box(0,0,-.045,3.55,1.35,.09,2,.02)
    box(0,0,-.102,3.51,1.31,.033,29,.012)
    for y in (-.657,.657):
        box(0,y,-.132,3.53,.014,.026,16)
    for x in (-1.755,1.755):box(x,0,-.132,.014,1.30,.026,16)

piece("V03ProjectPinboard")
frame()
box(0,0,-.129,3.42,1.24,.028,24)
label("PROJECT ATLAS / DESIGN OFFICE", -1.60,.49,-.148,.105,28)
line((-1.60,.39),(1.60,.39),.015,-.149,27)
# Printed site plan, drawing callouts, milestones and a conspicuous pinned swatch.
for x,y,w,h in [(-1.09,-.09,.92,.78),(-.30,-.10,.50,.82),(.32,.08,.56,.48),(.96,-.13,.60,.85),(1.46,.06,.24,.56)]:
    box(x,y,-.153,w+.025,h+.025,.020,29)
    box(x,y,-.168,w,h,.014,28)
    for dx in (-1,1):
        disc(x+dx*(w*.5-.035),y+h*.5-.036,.018,-.179,16,12)
# floorplan, corridors, partition diagram
for x1,y1,x2,y2 in [(-1.46,-.32,-.72,-.32),(-1.46,.19,-.72,.19),(-1.46,-.32,-1.46,.19),(-.72,-.32,-.72,.19),(-1.46,.02,-.86,.02),(-1.12,-.32,-1.12,-.12),(-.94,.02,-.94,.19),(-.86,-.12,-.86,-.32)]:
    line((x1,y1),(x2,y2),.015,-.180,21)
label("A - 104", -1.45,.235,-.181,.065,21)
# Notes and printed lines; blue and dark lines contrast under the cold palette.
for x,y,w in [(-.30,.16,.37),(.32,.20,.42),(1.46,.19,.16)]:
    for j in range(5):line((x-w*.5,y-j*.066),(x+w*.5*(1 if j!=4 else .37),y-j*.066),.012,-.180,16)
for j,h in enumerate((.20,.31,.25,.42,.49)):
    box(.73+.093*j,-.39+h*.5,-.179,.060,h,.006,27)
label("MILESTONES", .70,.205,-.181,.067,21)
label("REV. 04", -0.5,-.43,-.181,.060,21)
# clipped blue swatch samples
for j,col in enumerate((27,21,24,16)):
    box(.10+.11*j,-.43,-.149,.092,.16,.020,col)
finish()

piece("V03CanteenMenu")
frame()
# Three inset luminous signage panels, independent service categories.
for x,name,items in [(-1.13,"HOUSE",("SOUP / 04","RICE / 06","PASTA / 08")),
                     (0,"GRILL",("TOAST / 05","PLATE / 10","VEG / 07")),
                     (1.13,"CAFE",("COFFEE / 03","TEA / 02","JUICE / 04"))]:
    box(x,0,-.141,1.09,1.215,.055,21)
    box(x,.405,-.178,1.02,.34,.026,27,.02)
    label(name,x,.37,-.194,.17,6,'CENTER')
    box(x,-.155,-.175,1.02,.72,.020,28)
    for j,item in enumerate(items):
        y=.10-j*.23
        label(item,x-.43,y-.03,-.190,.124,21)
        if j<2:line((x-.45,y-.12),(x+.45,y-.12),.009,-.191,16)
    box(x,-.55,-.176,1.02,.04,.018,18)
finish()

piece("V03ConferenceScreen")
frame()
# Architectural projection screen recessed inside a dark acoustic frame.
box(0,0,-.145,3.36,1.16,.031,28)
box(0,.419,-.168,3.30,.24,.015,21)
label("MERIDIAN", -1.53,.39,-.181,.139,6)
label("QUARTERLY REVIEW",1.48,.415,-.181,.104,6,'RIGHT')
label("DEPARTMENT OVERVIEW", -1.49,.18,-.181,.102,21)
# A restrained corporate dashboard is visually distinct from the paper pinboard.
for x,h in [(-1.31,.20),(-1.07,.31),(-.83,.24),(-.59,.41),(-.35,.36),(-.11,.47)]:
    box(x,-.40+h*.5,-.172,.145,h,.012,27)
line((-1.5,-.41),(.10,-.41),.012,-.184,16)
for j in range(3): line((-1.5,-.28+j*.15),(.10,-.28+j*.15),.009,-.167,16)
# Donut indicator geometrically authored, plus legend.
cx,cy=.62,-.13
for i in range(64):
    a=i*math.tau/64;b=(i+1)*math.tau/64
    front([(cx+.31*math.cos(a),cy+.31*math.sin(a)),(cx+.31*math.cos(b),cy+.31*math.sin(b)),
        (cx+.21*math.cos(b),cy+.21*math.sin(b)),(cx+.21*math.cos(a),cy+.21*math.sin(a))],-.185,27 if i<49 else 16)
label("76%",cx,-.18,-.185,.14,21,'CENTER')
for j,(name,k) in enumerate((("READY",27),("PENDING",16))):
    y=-.03-.23*j
    box(1.09,y,-.172,.10,.10,.012,k)
    label(name,1.19,y-.032,-.181,.086,21)
finish()

assert len(parts)==3
for o in parts:
    assert .08 < o.dimensions.y < .25 and 3.4 < o.dimensions.x < 3.7 and 1.25 < o.dimensions.z < 1.45,(o.name,o.dimensions)
    assert len(o.data.polygons)>100 and len(o.data.uv_layers)==1 and len(o.data.color_attributes)==1
    assert all(v.uv.x*32%1 > .49 and v.uv.x*32%1 < .51 for v in o.data.uv_layers[0].data)
    print(f"{o.name}: Blender XYZ {tuple(round(v,3) for v in o.dimensions)}, faces {len(o.data.polygons)}")
out=ROOT/'Assets'/'Resources'/'MeridianFloorOneKit.fbx'
bpy.ops.export_scene.fbx(filepath=str(out), object_types={'MESH'}, axis_forward='-Z',axis_up='Y',
                         add_leaf_bones=False,bake_anim=False,use_triangles=True,mesh_smooth_type='FACE',
                         colors_type='SRGB',path_mode='STRIP')
for i,o in enumerate(parts):o.location=(4.5*i,0,0)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name('MeridianFloorOneKit.blend')),compress=True)

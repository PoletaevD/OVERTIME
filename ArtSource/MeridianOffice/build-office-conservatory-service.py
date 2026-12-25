from pathlib import Path
here=Path(__file__).resolve().parent
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
src=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(src[:src.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# Conservatory preferred with two existing reserves only. The optional upper
# connection is a visually skinny service conduit, never a deck or latchable false shortcut.
greenhouse_nodes=[]
def gn(n): greenhouse_nodes.append(n);start(n)
def gh_panel(x,y,z,w,h,m):
    chamfer(x,y,z,w,h,.023,m,.018)
def gh_leaf(a,b,width,palette):
    a,b=Vector(a),Vector(b)
    v=b-a
    cross=Vector((-v.z,0,v.x)).normalized()*width if abs(v.x)+abs(v.z)>.001 else Vector((width,0,0))
    mid=a+v*.47
    l=mid-cross; r=mid+cross
    spine=mid+Vector((0,.027,0))
    faces=[(a,l,spine),(a,spine,r),(l,b,spine),(spine,b,r)]
    for i,f in enumerate(faces):
        poly(f,palette[0] if i in (0,3) else palette[1])
        poly(f[::-1],palette[1])
def gh_stems(x,y,z,n,depth):
    for i in range(n):
        pos=(x, y+.053, z)
        ang=i*2.39+depth*.7
        r=.20+.041*(i%4)
        top=(x+math.cos(ang)*r,y+.25+.051*(i%5),z+math.sin(ang)*r)
        rod(pos,top,.009,12,5)
        for j in range(2):
            t=.56+.25*j
            root=tuple(a+(b-a)*t for a,b in zip(pos,top))
            theta=ang+(j*.97-.45)
            end=(root[0]+math.cos(theta)*.14,root[1]+.057+.018*j,root[2]+math.sin(theta)*.14)
            gh_leaf(root,end,.029+depth*.004,(10,12 if i%2 else 11))
def gh_tray(x,y,z,w,d,k):
    chamfer(x,y+.046,z,w,.092,d,14,.063)
    chamfer(x,y+.088,z,w-.058,.022,d-.059,9,.044)
    for i in range(3):
        q=x+(i-1)*w*.28
        for j in range(2):
            gh_stems(q,y+.081,z+(j-.5)*d*.43,3,(i+j+k)%3)

gn('ConservatoryPottingBay')
# Cell (3,3), origin (-8, 0, 14), faithful to proven preferred arrangement.
chamfer(-.085,.505,-.86,3.07,1.01,.72,25,.073)
chamfer(-.085,.074,-.86,3.044,.143,.70,5,.057)
chamfer(-.085,.959,-.865,3.110,.099,.754,16,.059)
for x in (-1.006,-.076,.851):
    gh_panel(x,.581,-1.233,.866,.514,4)
    gh_panel(x,.68,-1.253,.703,.129,5)
    box(x,.735,-1.268,.372,.026,.021,16)
    for j in range(4):box(x,.414+j*.044,-1.265,.511,.014,.015,14)
for x in (-1.50,1.33):
    chamfer(x,1.93,-.861,.24,1.84,.72,16,.041)
    for s in (-1,1):
        gh_panel(x,1.918,-.861+s*.369,.164,1.578,5)
chamfer(-.085,2.945,-.915,3.07,.19,1.05,16,.059)
box(-.085,2.836,-.920,2.775,.021,.344,6)
for x in (-1.166,-.431,.341,.991):
    box(x,2.854,-.920,.029,.041,.506,5)
gh_tray(-.515,1.009,-.797,1.162,.491,0)
gh_tray(.650,1.009,-.799,.978,.496,1)
chamfer(-1.155,1.224,-.647,.36,.348,.291,5,.052)
gh_panel(-1.155,1.255,-.804,.259,.175,13)
for y in (1.216,1.261,1.309):box(-1.155,y,-.828,.192,.014,.017,16)
rod((-1.15,1.094,-.623),(-1.15,1.056,-.934),.019,16)
end()

gn('ConservatoryPropagationFront')
# Cell (4,4), origin (-4,0,18). This is an open frame with low real cover;
# no opaque block quietly pretending to be a transparent pane above.
chamfer(-.03,.575,.375,2.86,1.15,.65,5,.060)
chamfer(-.03,.069,.375,2.832,.132,.639,2,.044)
chamfer(-.03,1.110,.375,2.896,.086,.682,16,.057)
for j in range(5):
    x=-1.108+j*.542
    for s in (-1,1):
        z=.375+s*.333
        gh_panel(x,.591,z,.491,.691,4)
        gh_panel(x,.668,z+s*.017,.404,.281,14)
        box(x,.802,z+s*.032,.282,.030,.023,16)
# Slim rear steel angle on the original planter reserve. The wide/deep trial
# valance blocked four diagonal native upper-deck rays and one end post
# blocked another. The authored shape, not just its physics proxy, now opens them.
for x in (-1.35,1.29):
    chamfer(x,1.675,.55,.14,1.050,.18,16,.022)
    gh_panel(x,1.675,.642,.082,.936,5)
chamfer(-.03,2.25,.55,2.86,.10,.18,16,.025)
box(-.03,2.194,.539,2.516,.014,.074,6)
for cx,w in ((-.714,1.138),(.467,1.044)):
    gh_tray(cx,1.152,.361,w,.462,2)
box(-.030,1.591,.63,2.302,.041,.037,5)
box(-.030,1.908,.63,2.302,.041,.037,5)
for x in (-1.05,-.535,.504,1.03):
    rod((x,1.176,.63),(x,2.224,.63),.019,16)
end()

gn('ConservatoryServiceConduit')
# This is a pure visual bundle (not a platform/surface). Use measured length
# and support elevations, with the old upper deck and all routes independent.
chamfer(0,0,0,.224,.153,1.001,16,.04)
box(0,-.074,0,.142,.024,.986,5)
for x in (-.066,.066):
    box(x,-.090,0,.048,.021,.905,4)
    for s in (-1,1):
        box(x,-.106,s*.440,.036,.012,.056,18)
end()

assert len(parts)==len(greenhouse_nodes)==3
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'ConservatoryServiceArchitecture.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%4)*5.5,(i//4)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN horticulture work bays / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'ConservatoryServiceArchitecture.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

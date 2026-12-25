from pathlib import Path
here=Path(__file__).resolve().parent
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
src=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(src[:src.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# L1 Human Resources art. Three anchored purposes, no physical programme changes.
personnel_nodes=[]
def pn(n): personnel_nodes.append(n);start(n)
def pp(x,y,z,w,h,m):
    chamfer(x,y,z,w,h,.018,m,.011)
def inset_grain(x,y,z,w,n,s):
    for j in range(n):
        box(x,y+j*.058,z,w,.012,.014,s)

pn('PersonnelIntakePrivacy')
# Same 2.80 x 1.81 x .62 rigid baffle. Its smoked material is an opaque information
# cassette, not claimed see-through behind the inherited solid body.
chamfer(0,.907,0,2.800,1.810,.620,5,.068)
chamfer(0,.084,0,2.731,.151,.670,2,.047)
chamfer(0,1.777,0,2.845,.118,.700,16,.059)
for side in (-1,1):
    z=.343*side
    pp(0,.645,z,2.558,.904,23)
    pp(0,.666,z+.013*side,2.478,.830,4)
    for x in (-.81,0,.81):
        box(x,.677,z+.025*side,.026,.754,.015,16)
    pp(0,1.329,z,2.556,.424,2)
    if side<0:
        pp(-.51,1.325,-.363,1.38,.331,13)
        pp(.768,1.324,-.366,.541,.334,4)
        for i in range(5):box(.706,1.232+i*.043,-.386,.35-i*.036,.018,.009,26 if i==0 else 16)
        box(.987,1.43,-.389,.068,.064,.021,10)
    else:
        for i in range(3):
            x=-.77+i*.761
            pp(x,1.325,.364,.572,.300,14)
            inset_grain(x,1.248,.379,.457,3,16)
    box(0,.975,z+.037*side,2.51,.068,.023,16)
for x in (-1.332,1.332):
    chamfer(x,.970,0,.152,1.740,.705,16,.030)
    box(x,.338,-.365,.037,.322,.020,10)
end()

pn('PersonnelInterviewPrivacy')
chamfer(0,.907,0,2.800,1.810,.620,5,.068)
chamfer(0,.073,0,2.725,.147,.657,2,.052)
chamfer(0,1.790,0,2.869,.086,.693,16,.052)
for s in (-1,1):
    z=.331*s
    pp(0,.928,z,2.563,1.443,4)
    for i in range(9):
        x=-1.047+i*.263
        chamfer(x,1.006,z+.016*s,.128,1.106,.054,23 if i%4==0 else 14,.024)
    pp(0,1.499,z+.036*s,1.09,.213,2)
    box(-.41,1.50,z+.05*s,.043,.053,.009,10)
    for y in (.525,.576,.637):
        box(0,y,z+.04*s,2.31,.016,.027,16)
end()

pn('PersonnelCaseworkCredenza')
# Preserve the old lower credenza collision and role. A few densely authored
# actual mail/case slots sit on the counter; no adjacent filler props in the aisle.
chamfer(0,.509,0,2.80,1.018,.755,25,.069)
chamfer(0,.090,0,2.746,.164,.745,2,.054)
chamfer(0,.981,0,2.85,.077,.799,26,.050)
for x in (-.901,0,.901):
    pp(x,.564,-.383,.805,.693,4)
    for j in range(3):
        y=.361+j*.169
        pp(x,y,-.398,.738,.134,14 if j%2 else 16)
        box(x-.173,y+.013,-.421,.225,.033,.021,13)
    for j in range(4):box(x,.783-j*.037,-.418,.507,.015,.013,16)
chamfer(-.79,1.154,.113,.869,.270,.469,5,.043)
chamfer(-.79,1.271,.107,.812,.062,.449,16,.043)
pp(-.79,1.173,-.133,.756,.183,2)
box(-.97,1.165,-.148,.315,.058,.018,13)
for i in range(5):box(-.685+i*.037,1.173,-.150,.021,.024,.014,10 if i==0 else 16)
for i in range(3):
 x=.271+i*.265
 chamfer(x,1.074,.042,.223,.090,.384,14 if i!=1 else 23,.030)
 for j in range(2):box(x,1.128+j*.012,-.090,.156,.016,.066,13)
end()

pn('PersonnelPrivateSuiteFascia')
# One noticeably different superficial skin on an actual continuous inner core.
# No opening/door is represented.
chamfer(0,0,-.045,2.862,.958,.126,14,.061)
pp(0,.012,-.111,2.731,.863,5)
pp(-.405,.093,-.126,1.668,.523,4)
pp(.887,.128,-.129,.736,.448,13)
for i in range(4):
    box(-.381,.207-i*.104,-.143,1.431-i*.193,.025,.023,26 if i==0 else 16)
for x in (-1.249,1.245):
    box(x,-.143,-.143,.047,.508,.024,16)
for x in (-.304,.804):box(x,-.344,-.145,.634,.021,.028,10 if x<0 else 16)
end()

assert len(parts)==len(personnel_nodes)==4
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianPersonnelIdentity.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%4)*5.5,(i//4)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN employee check-in and confidential casework / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianPersonnelIdentity.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

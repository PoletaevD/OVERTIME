from pathlib import Path
here=Path(__file__).resolve().parent
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
source=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(source[:source.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# Front = -Z, dimensions in metres. Actual opaque bay offset +.05m. Model nearest -Z lip −.104m.
# Each profile is independently installed in one 4m stock bay. No face crosses its real Pier;
# geometry is intentionally symmetric in its absolute X envelope to survive the FBX handedness.
keys=[]
def begin(k):
    keys.append(k);start(k)
def lx(x,y,w,h,k,z=-.084,d=.018):
    box(x,y,z,w,h,d,k)
def mounting(x,y,w,h,body=5):
    chamfer(x,y,-.061,w,h,.043,2,.028)
    chamfer(x,y,-.0845,w-.073,h-.076,.020,body,.026)
def boss(x,y,dist=.032,shop=16):
    z=-.0988
    ring=[(x+dist*math.cos(j*math.tau/6),y+dist*math.sin(j*math.tau/6),z) for j in range(6)]
    poly(ring[::-1],shop)
    poly([(vx,vy,z-.0005) for vx,vy,_ in ring],shop)
def outline_bolts(x,y,w,h):
    for sx in (-1,1):
        for sy in (-1,1):boss(x+sx*(w*.5-.076),y+sy*(h*.5-.068))
def hood(x,y,w,with_scriber=True):
    # Short folded rain thrower, nests partly into existing wall; no thick unsupported cowl.
    chamfer(x,y,-.067,w,.108,.059,16,.028)
    lx(x,y+.017,w-.059,.018,26,-.097,.010)
    if with_scriber:
        for xx in (x-w*.42,x+w*.42):boss(xx,y-.011,.021,5)
def vent(x,y,w,h,n,vertical=True):
    mounting(x,y,w,h)
    lx(x,y,w-.20,h-.18,2,-.0962,.005)
    if vertical:
        for j in range(n):
            xx=x+(j/(n-1)-.5)*(w-.32)
            lx(xx,y,.036,h-.247,16 if j%3!=1 else 17,-.1002,.0064)
    else:
        for j in range(n):
            yy=y+(j/(n-1)-.5)*(h-.31)
            lx(x,yy,w-.296,.025,16 if j%3!=1 else 17,-.1002,.0064)
    for sx in (-1,1):
        lx(x+sx*(w*.5-.077),y,.055,h-.22,5,-.098,.009)
    outline_bolts(x,y,w,h)
def cable(x,lo,hi,k=16):
    lx(x,(lo+hi)*.5,.117,hi-lo,2,-.067,.041)
    lx(x,(lo+hi)*.5,.056,hi-lo,k,-.091,.021)
    for sy in (.14,.53,.90):
        lx(x,lo+(hi-lo)*sy,.148,.053,5,-.093,.018)
def term(x,y,w,h):
    mounting(x,y,w,h,24)
    lx(x,y,w-.106,h-.10,2,-.096,.007)
    for j in range(4):
        lx(x,y+(j-1.5)*(h-.15)/4,w-.183,.026,17,-.100,.006)
begin('LiftFittedControlBay')
mounting(-.14,2.944,2.46,.635,24)
lx(-.14,3.126,2.22,.136,16,-.099,.005)
for i in range(4):
    x=-1.012+i*.51
    lx(x,2.85,.342,.143,2,-.096,.008)
    lx(x-.115,2.853,.058,.037,13 if i!=1 else 26,-.101,.004)
    for dx in (.005,.105):
        lx(x+dx,2.853,.026,.031,21,-.101,.004)
outline_bolts(-.14,2.944,2.46,.635)
for i in range(2):cable(-.947+.258*i,1.43,2.502,16 if i==0 else 17)
term(.485,1.82,1.27,.55)
hood(.47,2.189,1.325,False)
end()
begin('LiftFittedLowerExhaust')
# A vertical primary assembly with floor below preserved and broad maintenance ID over exhaust.
mounting(.0,2.417,2.75,2.252,5)
vent(0,2.096,2.56,1.35,13,True)
hood(0,1.433,2.67,False)
mounting(0,3.10,2.60,.493,26)
lx(0,3.10,2.312,.353,25,-.097,.011)
outline_bolts(0,3.10,2.60,.493)
hood(0,3.626,2.77,False)
end()
begin('LiftFittedUpperExhaust')
# Separate upper wall module, weight registered on same axis as lower. No geometry over tier seam.
# Large enough from entrance to break 8m blind shell, not another small badge.
mounting(0,1.212,2.76,1.815,5)
vent(0,1.143,2.57,1.642,15,True)
hood(0,2.032,2.75,False)
lx(0,.363,2.63,.068,16,-.099,.008)
end()
begin('LiftFittedFeederBay')
mounting(-.52,2.388,1.53,1.921,5)
for j in range(4):
    yy=1.733+j*.395
    lx(-.52,yy,1.284,.247,2,-.097,.009)
    lx(-.52,yy+.051,1.248,.021,16,-.100,.005)
    lx(-.989,yy+.018,.070,.047,21,-.099,.007)
outline_bolts(-.52,2.388,1.53,1.921)
cable(.417,1.50,3.067);cable(.659,1.50,3.067,17)
vent(1.05,1.987,.46,.997,6,False)
hood(.491,3.421,1.575,False)
end()
begin('LiftFittedReturnBay')
mounting(-.03,3.184,2.59,.465,25)
outline_bolts(-.03,3.184,2.59,.465)
for x in (-1.133,-.876):cable(x,1.422,2.796)
vent(.326,2.015,1.82,1.10,7,False)
hood(.326,2.661,1.863,False)
end()
assert list(parts)==keys and len(keys)==5
stats={}
for k,o in parts.items():
    vertices=[v.co for v in o.data.vertices]
    dim=[[round(fn(p[i] for p in vertices),6) for i in range(3)] for fn in (min,max)]
    assert dim[0][0]>=-1.42 and dim[1][0]<=1.42 and dim[1][1]<=.104, (k,dim)
    assert dim[0][2]>=(.29 if k=='LiftFittedUpperExhaust' else 1.26),(k,dim)
    assert dim[1][2]<=(2.12 if k=='LiftFittedUpperExhaust' else 3.69),(k,dim)
    stats[k]={'verts':len(vertices),'min':dim[0],'max':dim[1]}
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianLiftCoreFittedTower.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
for i,(k,o) in enumerate(parts.items()):
    o.location=((i%3)*4.20,(i//3)*3.90,0)
    o.asset_mark();o.asset_data.description='MERIDIAN sealed lift service fit, '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianLiftCoreFittedTower.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODELS',len(parts))

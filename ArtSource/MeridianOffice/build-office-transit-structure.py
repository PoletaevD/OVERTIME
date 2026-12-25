from pathlib import Path
here=Path(__file__).resolve().parent
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
src=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(src[:src.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# Skybridge intervention. Render expresses the preflight solid envelopes at the
# one already occupied left planter cell and the actual opaque block noses.
# The terminal is an art cue only: no route/gate or upper access is implied.
sky_nodes=[]
def sn(n): sky_nodes.append(n);start(n)
def plate(x,y,z,w,h,m):
    chamfer(x,y,z,w,h,.023,m,.016)
def lit_tick(x,y,z,w):
    box(x,y,z,w,.024,.012,18)

sn('AnnexTransitStaffedBay')
# Published replacement boxes in own four-metre bay (cell x2,z3).
chamfer(-.005,.655,-.495,2.85,1.31,.87,5,.090)
chamfer(-.005,.077,-.495,2.815,.154,.805,2,.073)
chamfer(-.005,1.257,-.495,2.849,.105,.870,16,.077)
for s in (-1,1):
    for x in (-.90,0,.90):
        z=-.495+s*.445
        plate(x,.671,z,.824,.943,4)
        plate(x,.66,z+s*.018,.729,.799,14)
        box(x,.963,z+s*.033,.678,.047,.021,16)
        box(x,.956,z+s*.048,.532,.023,.013,2)
    box(0,.224,-.493+s*.453,2.635,.069,.024,16)
# Standing role: functional map and local inert panel; solid protected housing.
chamfer(-.005,1.845,-.785,2.85,1.07,.29,5,.060)
chamfer(0,2.324,-.783,2.72,.094,.291,16,.052)
plate(-.098,1.922,-.933,2.17,.704,2)
plate(-.098,1.922,-.948,2.10,.623,4)
# Branch strokes stop at opposite ends through the solid map, not a literal door.
a=(-.925,1.882,-.961);b=(-.449,1.882,-.961);c=(-.228,2.030,-.961);d=(.872,2.030,-.961)
for aa,bb in zip((a,b,c),(b,c,d)):rod(aa,bb,.018,26,6)
a=(-.449,1.882,-.963);b=(-.258,1.768,-.963);c=(.829,1.768,-.963)
for aa,bb in zip((a,b),(b,c)):rod(aa,bb,.014,15,6)
for i,(x,y) in enumerate(((-.924,1.883),(-.198,2.030),(.304,2.030),(.854,2.030),(.199,1.769),(.82,1.769))):
    plate(x,y,-.974,.124,.099,26 if i%2 else 15)
    for k in range(2):box(x,.925+y-.925+.072+k*.027,-.985,.139-.023*k,.011,.008,13)
plate(1.121,1.925,-.937,.226,.669,16)
for j in range(4):box(1.12,1.681+j*.123,-.957,.160,.071,.031,4)
lit_tick(1.121,2.238,-.965,.11)
for s in (-1,1):
    for x in (-.932,.916):
        plate(x,1.811,-.785+s*.155,.484,.194,16)
# Reverse case: a readable alternate view of the same transit map, not a featureless box.
plate(.018,1.942,-.615,2.058,.594,2)
plate(.018,1.938,-.600,1.938,.479,4)
for x in (-.413,.391):plate(x,1.967,-.583,.614,.251,5)
for s in (-1,1):
    for j in range(3):box(s*.403,1.886+j*.079,-.562,.443-j*.077,.026,.014,15 if j==1 else 26)
    for x in (-.811,.813):
        box(x,1.939+s*.183,-.553,.068,.042,.016,16)
box(0,1.940,-.550,.084,.173,.018,18)
chamfer(-1.26,1.10,.52,.340,2.20,1.160,5,.056)
for s in (-1,1):
    x=-1.26+s*.173
    for z in (.154,.474,.794):
        box(x,1.195,z,.027,1.740,.236,13 if (z==.474) else 4)
    for z in (.052,1.000):
        box(x,1.10,z,.026,1.99,.051,16)
chamfer(-1.261,2.172,.54,.31,.053,1.081,16,.044)
box(-1.261,2.119,.576,.147,.020,.935,18)
end()

sn('AnnexTransitAsymmetricFascia')
# Two differently weighted outer skins on the inner structural face. The
# central original solid backing is not removed or drawn as an opening.
for s in (-1,1):
    x=s*1.14; h=1.28 if s==1 else 1.53
    chamfer(x,h*.5,-.043,1.17,h,.129,5,.055)
    plate(x,h*.58,-.112,1.10,h*.76,4)
    for n in range(4):
        box(x,h*.30+n*.144,-.128,1.02,.024,.015,16)
    box(x+s*.411,.695,-.143,.053,.912,.023,16)
    plate(x,h-.16,-.144,.785,.132,13)
    y=h*.53
    tip=(x+.297*s,y,-.143)
    for d in (-1,1):
        rod((x-.210*s,y+d*.155,-.143),tip,.017,26,6)

end()

sn('AnnexTransitSolidSideTrim')
# Slim technical casing along the existing uninterrupted front of a side bay.
chamfer(0,1.09,-.038,2.47,1.86,.112,5,.047)
chamfer(0,.237,-.053,2.51,.153,.127,2,.048)
for x in (-.86,-.287,.286,.86):
    plate(x,1.11,-.110,.498,1.515,4)
    for i in range(3):box(x,.499+i*.07,-.126,.367,.017,.013,16)
box(0,1.563,-.134,2.12,.049,.026,16)
for j,x in enumerate((-.972,-.496,.512,.981)):
    lit_tick(x,1.791,-.135,.112 if j%2==0 else .073)
end()

assert len(parts)==len(sky_nodes)==3
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianTransitStructure.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%4)*5.5,(i//4)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN staffed transit and continuous structural frontage / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianTransitStructure.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

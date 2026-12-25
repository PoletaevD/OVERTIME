from pathlib import Path
here=Path(__file__).resolve().parent
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
src=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(src[:src.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# Annex assembly families (no extra fixture footprints).
annex_assembly=[]
def aasm_begin(n): annex_assembly.append(n);start(n)
def aasm_tag(x,y,z,w,h,k=13):
    chamfer(x,y,z,w,h,.018,k,.017)
def aasm_metal_box(x,y,z,w,h,d,m):
    chamfer(x,y,z,w,h,d,m,.046)
    for x1 in (-1,1):
        for z1 in (-1,1):
            box(x+x1*(w*.5-.035),y,z+z1*(d*.5-.002),.042,h-.08,.029,16)

def aasm_rack_frame():
    for xx in (-1.452,1.452):
        chamfer(xx,1.025,0,.086,2.050,1.040,16,.035)
        for z in (-.516,.516):
            box(xx,1.065,z,.078,1.85,.018,2)
            for i in range(7):
                box(xx,1.304+i*.089,z*1.019,.034,.023,.014,14)
    box(0,1.025,.488,2.850,2.050,.062,5)
    for y in (.08,.71667,1.35333,1.99):
        chamfer(0,y,0,2.99,.070,1.040,5,.05)
        for s in (-1,1):
            box(0,y+.004,s*.529,2.80,.054,.021,16)
    box(0,.134,-.462,2.78,.063,.078,2)

aasm_begin('AnnexReceivingCassetteRack')
aasm_rack_frame()
for bays,(y,z) in enumerate(((.110,-.074),(.755,.003),(1.390,.112))):
    for i in range((2,3,2)[bays]):
        x=(-.77+i*1.54) if bays!=1 else (-.94+i*.94)
        w=(1.34,.83,1.24)[bays]
        h=(.484,.407,.286)[bays]
        c=(14,4,13)[bays]
        aasm_metal_box(x,y+h*.5,z,w,h,.665,c)
        aasm_tag(x+.280,y+h*.60,z-.340,.267,.071,20)
        box(x-.230,y+h*.54,z-.355,.181,.052,.025,2)
        box(x,y+h*.238,z-.350,w-.219,.028,.021,5)
        for j in range(4):box(x-.25+j*.135,y+h*.72,z-.352,.028,.06,.021,16)
        for s in (-1,1):
            box(x+s*(w*.41),y+h+.012,z,.058,.022,.618,16)
end()

aasm_begin('AnnexReceivingReturnsRack')
aasm_rack_frame()
for i in range(4):
    x=-1.138+i*.76
    stripe=15 if i%2 else 4
    chamfer(x,.321,-.129,.66,.404,.657,stripe,.049)
    box(x,.342,.196,.48,.199,.034,2)
    aasm_tag(x-.151,.328,-.466,.206,.078,20)
    box(x,.421,-.470,.51,.027,.014,2)
for i,(y,z) in enumerate(((.755,.134),(1.387,-.062))):
    for x in (-.92,.1,1.0):
        k=0 if i else 23
        chamfer(x,y+.117,z,.727,.220,.665,k,.045)
        chamfer(x+.097,y+.253,z+.033,.489,.109,.58,14,.054)
        box(x,y+.178,z-.346,.269,.028,.026,16)
        aasm_tag(x-.085,y+.102,z-.351,.32,.067,20)
        if i==1:
            box(x+.21,y+.245,z-.281,.29,.041,.013,16)
end()

aasm_begin('AnnexReceivingRollingStillage')
# Exact existing dispatch raft and physical 1.70x.55x.74 enclosed freight body.
chamfer(0,.48,0,2.17,.169,.890,2,.079)
chamfer(0,.554,0,2.14,.064,.884,16,.05)
for x in (-.829,.829):
    for z in (-.303,.303):
        box(x,.305,z,.198,.201,.151,16)
        rod((x-.093,.133,z),(x+.093,.133,z),.107,5,12)
        rod((x-.095,.132,z),(x+.095,.132,z),.055,16,12)
for side in (-1,1):
    for x in (-.837,.837):
        chamfer(x,.701,side*.389,.075,1.305,.060,16,.028)
    for y in (1.275,1.334):
        box(0,y,side*.392,1.724,.043,.053,16)
    for j in range(4):
        x=-.602+j*.401
        box(x,1.120,side*.39,.029,.326,.027,16)
for x in (-.831,.831):
    box(x,1.305,0,.054,.064,.813,16)
aasm_metal_box(0,.771,0,1.700,.551,.740,23)
for side in (-1,1):
    z=.385*side
    box(-.561,.770,z,.087,.436,.034,16)
    box(.562,.770,z,.083,.438,.034,16)
    aasm_tag(.081,.813,z+side*.020,.614,.087,20)
    box(0,.621,z+side*.019,1.207,.035,.020,14)
for side in (-1,1):
    x=side*1.029
    rod((x,.772,-.347),(x,1.137,-.347),.030,16,7)
    rod((x,.773,.347),(x,1.137,.347),.030,16,7)
    rod((x,1.137,-.347),(x,1.137,.347),.028,16,7)
end()

def aasm_bench_shell():
    # Identical former PrototypingBench lower supports, side table and fixed vice footprints.
    chamfer(0,.904,0,3.310,.092,1.100,15,.063)
    for x in (-1.2247,1.2247):
        chamfer(x,.438,0,.470,.860,.920,5,.048)
        for s in (-1,1):
            aasm_tag(x,.513,s*.471,.335,.245,4)
            box(x,.550,s*.485,.270,.033,.026,16)
    for x in (-.94,.18):
        chamfer(x,1.059,0,.63,.212,.48,5,.037)
        box(x,.994,-.254,.517,.028,.021,16)

aasm_begin('AnnexPrototypeInspectionBench')
aasm_bench_shell()
# An open measuring gantry over the old vice bodies, not a closed fake wall.
# No weapon content; this is a fictional sterile component-inspection jig.
for x in (-1.237,.625):
    z=.248
    chamfer(x,1.033,z,.278,.175,.273,16,.046)
    chamfer(x,1.444,z,.100,.753,.105,16,.027)
    box(x,1.446,z-.073,.047,.653,.031,4)
chamfer(-.306,1.853,.245,1.946,.169,.239,4,.063)
box(-.306,1.806,.097,1.673,.040,.026,16)
box(-.462,1.774,.130,.632,.021,.047,18)
chamfer(-.352,1.691,.235,.412,.186,.265,2,.049)
rod((-.352,1.596,.252),(-.352,1.448,.252),.029,16,10)
cylinder(-.352,1.468,.252,.089,.059,16,12)
for s in (-1,1):
    rod((-.480,1.45,.251),(-.480,1.308+s*.009,.197),.024,14,7)
    rod((-.233,1.45,.250),(-.233,1.312+s*.009,.206),.022,16,7)
chamfer(-.352,1.143,.158,.702,.120,.451,16,.072)
for j in range(5):box(-.60+j*.126,1.207,.158,.037,.026,.354,2)
chamfer(1.007,1.142,-.175,.795,.177,.559,4,.061)
chamfer(1.007,1.278,-.052,.724,.184,.302,4,.041)
aasm_tag(1.003,1.311,-.212,.56,.117,2)
for i in range(7):
    h=.010+.011*((i*3)%4)
    box(.794+i*.074,1.281+h*.5,-.227,.039,h,.008,18 if i%4==0 else 16)
aasm_tag(1.004,1.084,-.472,.507,.061,13)
end()

aasm_begin('AnnexPrototypePartsBench')
aasm_bench_shell()
for i,(x,y,z) in enumerate(((-.93,1.239,.104),(.18,1.240,.124))):
    chamfer(x,y,z,.606,.142,.378,4 if i else 13,.047)
    chamfer(x,y+.116,z,.493,.130,.285,5,.047)
    aasm_tag(x-.108,y+.076,z-.203,.333,.055,20)
    for j in range(3):box(x-.151+j*.149,y+.154,z-.145,.031,.023,.206,16)
for j in range(4):
    x=.814+(j%2)*.322
    z=-.158+int(j/2)*.298
    chamfer(x,1.049,z,.261,.195,.227,14 if j%2 else 5,.059)
    box(x,1.129,z-.108,.161,.021,.029,16)
    aasm_tag(x,1.078,z-.127,.143,.044,20)
for s in (-1,1):
    box(-.329,1.284,.37+s*.083,1.552,.037,.055,16)
    for x in (-1.081,.408):
        rod((x,.966,.37+s*.083),(x,1.315,.37+s*.083),.019,16,7)
end()

assert len(parts)==len(annex_assembly)==5
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianAnnexAssembly.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%4)*5.5,(i//4)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN Receiving and Prototype / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianAnnexAssembly.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

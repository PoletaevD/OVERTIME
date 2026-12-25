from pathlib import Path
here=Path(__file__).resolve().parent
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
original=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(original[:original.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# Scoped Power Hall assets. Keep the two original lower opaque AABBs;
# the open insulator rig replaces existing non-cover detailing above them.
power_nodes=[]
def pr(n): power_nodes.append(n);start(n)
def ppwr(x,y,z,w,h,m):
    chamfer(x,y,z,w,h,.026,m,.016)
def pwr_tie(a,b,rad,m=16):rod(a,b,rad,m,8)
def pwr_base(kind):
    chamfer(0,.199,0,2.63,.39,1.21,5,.078)
    chamfer(0,.944,0,2.44,1.20,.99,4,.083)
    chamfer(0,.128,0,2.56,.209,1.177,2,.073)
    chamfer(0,1.518,0,2.52,.087,1.029,16,.061)
    for sign in (-1,1):
        for i in range(3):
            x=(i-1)*.753;z=.508*sign
            ppwr(x,.982,z,.699,.987,5 if i==kind else 2)
            for k in range(6):
                xx=x+(k-2.5)*.084
                box(xx,.837,z+sign*.026,.058,.479,.029,16 if i==kind else 4)
            ppwr(x,1.302,z+sign*.028,.561,.123,4)
            box(x-.074,1.298,z+sign*.052,.246,.024,.014,13)
            box(x+.197,1.296,z+sign*.053,.034,.024,.013,10)
    for x in (-1.213,1.213):
        for sign in (-1,1):
            box(x,.939,sign*.354,.04,1.188,.087,16)
    for x in (-.88,.88):
        cylinder(x,.443,.008,.072,.089,5,8)
def insulator(x,y,z,h,k):
    cylinder(x,y+h*.49,z,.037,h*.99,16,8)
    for m in range(5):
        yd=y+.08+.14*m
        cylinder(x,yd,z,.137+(.020 if m%2 else 0),.044,k,10)
    cylinder(x,y+h,z,.086,.055,16,10)
def coilguard(name,terminal):
    pr(name);pwr_base(terminal)
    for i,x in enumerate((-.814,0,.814)):
        z=.038 if i==0 else .015
        cylinder(x,1.605,z,.204,.172,5,12)
        insulator(x,1.674,z,.773 if i==terminal else .703,17 if terminal else 13)
        pwr_tie((x,2.387 if i==terminal else 2.327,z),(x,2.43,.284),.026,16)
    # Thin dead-front safety rails leave the interior completely readable. A gap
    # between ceramic posts deliberately has no physical equivalent or blocker.
    for sign in (-1,1):
        x=sign*1.078
        pwr_tie((x,1.565,.408),(x,2.49,.408),.028,16)
        pwr_tie((x,2.49,.408),(x,2.49,-.426),.028,16)
        pwr_tie((x,2.49,-.426),(x,1.565,-.426),.028,16)
    pwr_tie((-1.078,2.49,.409),(1.078,2.49,.409),.031,16)
    pwr_tie((-1.078,2.49,-.426),(1.078,2.49,-.426),.031,16)
    pwr_tie((-1.078,1.91,.413),(1.078,1.91,.413),.021,5)
    for i in range(3):
        x=(i-1)*.733
        ppwr(x+.073,1.364,-.563,.259,.095,14)
        box(x+.09,1.37,-.586,.10,.018,.012,13)
    end()
coilguard('PowerHallPrimaryInductionBank',0)

pr('PowerHallSwitchingDeck')
pwr_base(2)
# Different rear station has a visible fan stack and three arched bus loops, not
# a second tile colour of the lead insulator. Still exclusive to one old body.
for x in (-.812,0,.812):
    chamfer(x,1.674,.031,.525,.240,.654,2,.068)
    for j in range(6):
        box(x,1.687,-.306+j*.092,.442,.017,.041,16)
    for d,kind in [(-.190,5),(.137,16)]:
        path=[(x-.169,1.76,d),(x-.169,2.158,d),(x-.11,2.278,d),(x+.11,2.278,d),(x+.169,2.158,d),(x+.169,1.76,d)]
        for a,b in zip(path,path[1:]):pwr_tie(a,b,.022,kind)
    for sgn in (-1,1):
        cylinder(x,1.842,sgn*.216,.089,.057,13 if sgn==-1 else 17,10)
for x in (-1.05,1.05):
    pwr_tie((x,1.62,.29),(x,2.367,.29),.032,16)
    pwr_tie((x,2.367,.29),(x,2.367,-.328),.032,16)
pwr_tie((-1.05,2.367,-.328),(1.05,2.367,-.328),.033,16)
pwr_tie((-1.05,2.367,.29),(1.05,2.367,.29),.033,16)
end()
assert len(parts)==len(power_nodes)==2
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianPowerServiceBank.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%4)*5.5,(i//4)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN scoped dedicated industrial furnishings / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianPowerServiceBank.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

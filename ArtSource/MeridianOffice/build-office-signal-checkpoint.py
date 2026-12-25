from pathlib import Path
here=Path(__file__).resolve().parent
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
src=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(src[:src.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# Existing footprints, two facilities with separate functional silhouettes.
civic_signal=[]
def ms_begin(n):
    civic_signal.append(n)
    start(n)

def faceplate(x,y,z,w,h,m):
    chamfer(x,y,z,w,h,.018,m,.007)

def ventstrip(x,y,z,w,s,count=4):
    for i in range(count):
        box(x,y+i*.053,z,w,.017,.024,s)

def profile_slab(x,y,z,w,d,rise,t,k):
    lo,hi=x-w*.5,x+w*.5
    near,far=z-d*.5,z+d*.5
    pp=[(lo,y,near),(hi,y,near),(hi,y+rise,far),(lo,y+rise,far)]
    pp2=[(a,b-t,c) for a,b,c in pp]
    poly(pp,k)
    poly(pp2[::-1],k)
    for i in range(4):
        j=(i+1)%4
        poly([pp2[i],pp2[j],pp[j],pp[i]],k)

def signal_window(y, band):
    # Not a doorway: layers deliberately frame a smoked opaque equipment window.
    chamfer(0,y,-.294,2.50,.759,.093,2,.07)
    faceplate(0,y,-.35,2.28,.616,5)
    faceplate(0,y,-.365,2.17,.54,4)
    for x in (-.77,0,.77):
        faceplate(x,y-.04,-.377,.59,.22,2)
        for j in range(5):
            yy=.053+.030*((j*7+band)%4)
            box(x-.17+j*.087,y-.087+yy*.5,-.390,.051,yy,.006,16 if j%3 else 15)
        box(x+.216,y+.054,-.394,.038,.061,.009,18 if band==0 else 13)
    for x in (-1.10,1.10):box(x,y,-.388,.026,.55,.027,16)
    box(0,y+.282,-.383,2.17,.044,.023,16)
    box(0,y-.282,-.387,2.17,.024,.022,2)

def patch_field(y, band):
    chamfer(0,y,.294,2.49,.747,.098,2,.041)
    for i in range(3):
        x=-.78+i*.78
        faceplate(x,y,.350,.720,.628,16)
        faceplate(x,y,.370,.631,.544,5)
        for j in range(5):
            yy=y-.173+j*.078
            for n in range(3):
                box(x-.212+n*.192,yy,.383,.060,.036,.014,14 if (n+j+i+band)%5 else 18)
        for j in range(4):
            box(x,y+.22-j*.020,.388,.458,.007,.015,2)
    for x in (-.506,.512):
        yz=[(x,y+.16,.401),(x-.014,y-.122,.442),(x+.16,y-.221,.421),(x+.248,y-.227,.399),(x+.321,y-.12,.389)]
        for a,b in zip(yz,yz[1:]):rod(a,b,.012,23,6)

def broadcast_wall(n,lead):
    ms_begin(n)
    # The opaque lower structure inherits exactly the old 2.80 x 1.81 x .62 collider.
    chamfer(0,.907,0,2.80,1.81,.620,5,.068)
    chamfer(0,.088,0,2.76,.165,.660,2,.059)
    for x in (-1.30,1.30):
        chamfer(x,.984,0,.224,1.969,.706,23 if lead else 5,.052)
        box(x,.802,-.367,.044,1.295,.025,16)
    chamfer(0,1.839,0,2.865,.118,.716,2,.05)
    box(0,1.897,-.302,2.78,.044,.126,15)
    for s in (-1,1):
        for x in (-.772,0,.772):
            faceplate(x,.466,s*.326,.736,.526,23)
            box(x,.48,s*.345,.634,.012,.018,14)
            box(x,.408,s*.346,.635,.019,.016,5)
        box(0,.716,s*.341,2.365,.037,.039,16)
    signal_window(1.158,0 if lead else 1)
    patch_field(1.158,0 if lead else 1)
    cap_y=1.945 if lead else 1.916
    box(0,cap_y,-.288,2.096,.092,.098,2)
    box(-.854,cap_y,-.339,.13,.051,.011,18 if lead else 13)
    box(.854,cap_y,-.339,.13,.051,.011,18 if lead else 13)
    end()

broadcast_wall('BroadcastStudioA',True)
broadcast_wall('BroadcastStudioB',False)

ms_begin('BroadcastReturnBaffle')
chamfer(0,.907,0,2.8,1.81,.62,5,.079)
chamfer(0,.069,0,2.75,.120,.641,2,.052)
chamfer(0,1.816,0,2.870,.071,.686,16,.049)
for s in (-1,1):
    faceplate(0,1.085,s*.322,2.57,1.127,14)
    for i in range(11):
        x=-1.145+i*.229
        chamfer(x,1.074,s*.357,.139,1.052,.085,23 if i%4!=3 else 5,.033)
    box(0,.498,s*.358,2.49,.054,.041,16)
    for x in (-.945,.941):
        faceplate(x,.385,s*.359,.441,.139,2)
        ventstrip(x,.354,s*.371,.34,4,2)
end()

ms_begin('BroadcastMixDesk')
# RelayConsole exact cover dimensions. Readable sloped face, not three loose PC monitors.
chamfer(0,.734,0,3.012,1.467,.883,5,.085)
chamfer(0,.057,0,2.954,.106,.867,2,.058)
chamfer(0,1.435,0,3.049,.079,.967,14,.084)
for x in (-1.358,1.358):
    for s in (-1,1):
        faceplate(x,.797,s*.461,.195,.964,23)
        box(x,.98,s*.476,.058,.452,.015,16)
for i in range(3):
    x=-.914+i*.914
    for s in (-1,1):
        faceplate(x,.784,s*.454,.808,.991,2)
        faceplate(x,1.059,s*.468,.721,.233,4)
        ventstrip(x,.42,s*.475,.57,16,6)
        faceplate(x,.783,s*.471,.653,.103,13 if i==1 else 5)
    profile_slab(x,1.484,-.035,.788,.678,.319,.100,2)
    profile_slab(x,1.494,-.055,.702,.608,.295,.018,16)
    for j in range(5):
        cx=x-.222+j*.111
        dz=(-.02+.025*((i+j)%3))
        yy=1.504+.295*(.313+dz)/.608
        box(cx,yy,dz,.026,.027,.221,5)
        box(cx,yy+.023,dz+.049*((i+j)%3-1),.072,.035,.038,13 if j%4 else 18)
    profile_slab(x,1.75,.249,.656,.137,.121,.053,5)
    for j in range(7):
        h=.024+.014*((i*3+j)%5)
        box(x-.243+j*.079,1.802+h*.5,.191,.043,h,.026,15 if j%3 else 18)
for dx in (-.46,.46):box(dx,1.445,-.512,.021,.037,.011,18)
chamfer(0,1.895,.288,2.663,.051,.114,23,.027)
end()

def checkpoint_shell(n,primary):
    ms_begin(n)
    # Draw real material around the existing five historical SecurityBooth volumes.
    # A guest can see through the old canopy, and navigate around both side aisles.
    chamfer(0,.533,.49,2.75,1.07,.57,5,.067)
    chamfer(-1.106,.533,-.405,.55,1.07,1.21,5,.056)
    box(0,.101,.49,2.72,.167,.592,2)
    chamfer(0,1.09,.49,2.83,.07,.63,15,.054)
    chamfer(-1.106,1.09,-.405,.567,.07,1.24,15,.038)
    for x,z in ((-1.29,.70),(1.29,.70),(-1.29,-.94)):
        box(x,1.65,z,.066,1.27,.065,16)
        chamfer(x,1.173,z,.117,.127,.106,2,.028)
    chamfer(0,2.29,.458,2.813,.115,.705,2,.056)
    chamfer(-1.11,2.29,-.405,.576,.116,1.220,2,.056)
    box(0,2.232,.373,2.51,.017,.047,18)
    box(-1.11,2.232,-.409,.049,.018,1.076,18)
    for s in (-1,1):
        z=.49+s*.295
        faceplate(.044,.543,z,2.48,.698,14)
        faceplate(.044,.596,z+s*.014,2.302,.492,4)
        box(-.837,.58,z+s*.025,.263,.165,.026,2)
        box(-.837,.586,z+s*.038,.165,.094,.023,13)
        box(0,.839,z+s*.027,2.35,.034,.015,16)
    # Real block, slots and pass-reading area; offline status fixtures only.
    if primary:
        chamfer(.845,1.191,.305,.593,.132,.352,2,.045)
        chamfer(.845,1.266,.319,.525,.049,.275,4,.037)
        box(.845,1.292,.311,.273,.018,.112,16)
        box(.845,1.305,.318,.118,.008,.055,18)
        chamfer(-.421,1.406,.522,.656,.458,.125,2,.041)
        faceplate(-.421,1.424,.451,.538,.342,4)
        for i in range(5):
            faceplate(-.547,1.328+i*.039,.431,.216,.013,16)
        faceplate(-.232,1.471,.431,.064,.125,18)
        box(-.421,1.169,.522,.102,.127,.097,5)
    else:
        chamfer(.412,1.277,.485,.816,.311,.322,5,.047)
        for j in range(4):box(.413,1.205+.042*j,.316,.644,.023,.020,13)
        faceplate(.746,1.324,.306,.054,.091,18)
        chamber=-.45
        chamfer(chamber,1.197,.49,.468,.145,.403,14,.033)
        faceplate(chamber,1.207,.276,.389,.072,2)
    end()

checkpoint_shell('CheckpointPassDesk',True)
checkpoint_shell('CheckpointControlDesk',False)

ms_begin('CheckpointLaneMarker')
chamfer(0,.907,0,2.8,1.81,.62,5,.057)
chamfer(0,.07,0,2.76,.124,.662,2,.058)
chamfer(0,1.79,0,2.85,.117,.695,14,.050)
for s in (-1,1):
    faceplate(0,.899,s*.324,2.60,1.483,2)
    faceplate(0,.919,s*.346,2.414,1.303,4)
    faceplate(0,1.314,s*.370,1.782,.456,5)
    for x in (-1.115,1.115):
        box(x,.895,s*.384,.043,1.281,.036,16)
        box(x,1.31,s*.409,.052,.247,.020,18)
    box(0,.564,s*.371,1.825,.046,.023,15)
    box(0,.367,s*.371,1.825,.046,.023,15)
    for i in range(6):
        x=-.627+i*.249
        box(x,.736,s*.378,.168,.023,.021,5)
end()

assert len(parts)==len(civic_signal)==7
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianSignalCheckpoint.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%4)*5.5,(i//4)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN Signal/Checkpoint / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianSignalCheckpoint.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

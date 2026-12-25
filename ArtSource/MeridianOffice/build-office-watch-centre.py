from pathlib import Path
here=Path(__file__).resolve().parent
base=here
original=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(original[:original.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# Record surveillance: real counters replacing old 3.19m opaque bodies.
# Everything above old counter top is slim screen/fins, no fake new cover.
surveillance_nodes=[]
def sr(n):surveillance_nodes.append(n);start(n)
def splate(x,y,z,w,h,m):
    chamfer(x,y,z,w,h,.025,m,.014)
def sbank(x,y,z,w,h,direction,content):
    # Three mostly-dark display panels, a crop/status grid not live camera
    # imagery. Physical per-panel pitch evokes a staffed room rather than desks.
    at=len(V)
    chamfer(x,y,z,w,h,.081,2,.022)
    box(x,y,z-.048,w-.066,h-.057,.019,5)
    box(x,y,z-.060,w-.095,h-.077,.008,19)
    for k in range(3):
        q=x+(k-1)*w*.276
        splate(q,y+.014,z-.069,w*.23,h*.415,21 if k!=content else 16)
        box(q,y-.093,z-.081,w*.197,.009,.009,13 if k==content else 16)
        for j in range(3):box(q+(j-1)*w*.062,y+.016,z-.086,w*.037,.010,.009,16 if j%2==0 else 23)
    box(x-w*.315,y+h*.415,z-.061,w*.225,.015,.013,16)
    box(x+w*.317,y+h*.415,z-.061,.028,.018,.012,10)
    # Rotate only this assembly about its fixed mount, preserving source axis.
    c=math.cos(direction);s=math.sin(direction)
    for k in range(at,len(V)):
        qx,qy,qz=V[k];wx,wz=qx-x,-qy-z
        V[k]=(x+wx*c+wz*s,-(z-wx*s+wz*c),qz)
def sv_body(kind):
    chamfer(0,.576,0,3.19,1.15,.84,5,.090)
    chamfer(0,.093,0,3.15,.176,.808,2,.064)
    chamfer(0,1.164,0,3.29,.073,.928,16,.077)
    for sign in (-1,1):
        for i in range(3):
            x=(i-1)*.996;z=sign*.427
            splate(x,.622,z,.928,.663,4 if i==kind else 2)
            splate(x,.788,z+sign*.018,.813,.235,5)
            if sign<0:
                box(x-.074,.568,z-.020,.270,.033,.026,16)
            else:
                for j in range(4):box(x,.543+j*.061,z+.022,.634,.019,.016,16 if i==kind else 5)
    for x in (-1.52,1.52):
        box(x,.552,0,.053,.843,.814,16)
        for z in (-.311,.312):box(x,.863,z,.039,.037,.025,23)
def station(name,twin):
    sr(name);sv_body(twin)
    for i,(x,theta) in enumerate(((-1.033,.237),(0,0),(1.033,-.237))):
        y=1.521+(.11 if i==1 else 0)
        z=.157 if i==1 else .131
        chamfer(x,1.245,z,.163,.161,.163,2,.035)
        rod((x,1.237,z),(x,y-.15,z),.035,16,6)
        sbank(x,y,z,.861 if i!=1 else 1.064,.466 if i!=1 else .547,theta,(i+twin)%3)
        keys(x,1.201,-.244)
    chamfer(-1.414 if twin==0 else 1.418,1.24,.167,.172,.12,.19,4,.041)
    # Narrow rear loom, clipped to monitor bodies, not another gap obstruction.
    rod((-1.082,1.292,.228),(1.080,1.292,.228),.024,14,6)
    for x in (-.91,0,.91):box(x,1.28,.222,.056,.091,.065,16)
    end()
station('WatchCentreWestConsole',0)
station('WatchCentreEastConsole',2)

sr('WatchCentreIncidentConsole')
sv_body(1)
sbank(-.606,1.552,.140,1.135,.542,.10,1)
sbank(.606,1.552,.140,1.135,.542,-.10,2)
for x in (-.606,.606):
    chamfer(x,1.228,.163,.364,.152,.231,5,.045)
    keys(x,1.202,-.24)
for i in range(4):
    x=-.25+i*.163;box(x,1.223,-.228,.101,.031,.067,16)
    box(x,1.241,-.226,.044,.020,.029,10 if i in (0,3) else 13)
end()

sr('WatchCentreStatusWall')
# Flush view-only data tile on an actual non-opening shell panel.
chamfer(0,0,-.041,2.846,1.184,.101,2,.055)
splate(0,-.011,-.095,2.731,1.068,5)
for i in range(4):
    x=(i-1.5)*.615
    splate(x,.025,-.119,.545,.532,2)
    splate(x,.024,-.133,.481,.467,21 if i!=2 else 16)
    for j in range(3):
        p=x+(j-1)*.139
        box(p,.013,-.150,.098,.133,.011,4 if i!=2 else 23)
        box(p,-.162,-.153,.080,.012,.008,16)
    box(x+.163,.220,-.151,.029,.016,.008,10)
    box(x-.139,-.308,-.108,.240,.023,.011,14)
box(-.939,.448,-.112,.470,.047,.015,16)
box(.981,.427,-.116,.061,.038,.016,10)
end()

assert len(parts)==len(surveillance_nodes)==4
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianWatchCentre.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%4)*5.5,(i//4)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN Watch Centre furnishings / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianWatchCentre.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

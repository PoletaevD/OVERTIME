from pathlib import Path
here=Path(__file__).resolve().parent
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
original=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(original[:original.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# Staff Garden: one mature specimen in existing 2.83 by 1.13 by .81 planter.
# Existing hard stone cover before & after, no collider for narrow top branches.
# The planted edge should be identifiable from normal eye height, not only in a detail shot.
garden_nodes=[]
def sg(n):garden_nodes.append(n);start(n)
def sgleaf(a,b,width,bend,light,shade,roll=0):
    a,b=Vector(a),Vector(b)
    axis=(b-a).normalized()
    sideways=Vector((-axis.z,0,axis.x))
    if sideways.length<.05:sideways=Vector((0,0,1))
    sideways=sideways.normalized()
    # Slight roll varies in space; the eye should see stems and articulated leaf faces.
    cross=(sideways*math.cos(roll)+Vector((0,1,0))*math.sin(roll)).normalized()
    outline=[(.00,0),(.23,.72),(.49,1),(.72,.76),(.91,.34),(1.00,0)]
    R=[]
    for t,lo in outline:
        center=a.lerp(b,t)+Vector((0,bend*math.sin(math.pi*t),0))
        w=width*lo
        rib=center+Vector((0,.027*lo,0))
        R.append((center-cross*w,rib,center+cross*w))
    for j in range(len(R)-1):
        a0,a1,a2=R[j];b0,b1,b2=R[j+1]
        if j==0:
            left=(a1,b0,b1);right=(a1,b1,b2)
        elif j==len(R)-2:
            left=(a0,b1,a1);right=(a1,b1,a2)
        else:
            left=(a0,b0,b1,a1);right=(a1,b1,b2,a2)
        poly(left,light);poly(right,shade)
        poly(left[::-1],shade);poly(right[::-1],shade)
def sgstem(points,radius,k):
    for i,(a,b) in enumerate(zip(points,points[1:])):
        rod(a,b,radius*(1-.15*i),k,8 if radius>.025 else 6)
def sgspray(point, direction, size, nonce):
    o=Vector(point);d=Vector(direction)
    r=Vector((-d.z,0,d.x)).normalized()
    sgstem((o-d*.125,o,o+d*.281*size),.0095,12)
    for i in range(7):
        t=i/7
        side=-1 if i%2 else 1
        stem=o+d*(.022+t*.32)*size+Vector((0,t*.044,0))
        length=(.17+.059*((i+nonce)%4))*size
        end=stem+d*length*(.38+.09*(i%3))+r*side*length*.68
        end.y+= .048*math.sin(i*1.58+nonce)-.038*t
        sgleaf(stem,end,length*.243,.029,10 if (nonce+i)%4 else 12,12 if i%2 else 11,
               side*(.12+.09*((i+nonce)%3)))
def sgunder(x,z,bloom,i):
    # A mix of taller upright ground leaves and visibly broader ground cover.
    root=Vector((x,.816,z))
    for n in range(6+bloom):
        theta=n*2.381+i*.67
        r=.125+.032*((n+i)%4)
        endpoint=root+Vector((math.cos(theta)*r,.16+.038*((i+n)%4),math.sin(theta)*r))
        rod(root,endpoint,.0065,11,5)
        v=Vector((math.cos(theta)*.224,.073-.038*(n%2),math.sin(theta)*.224))
        tip=endpoint+v
        sgleaf(endpoint,tip,.059+.007*((n+i)%3),.038,10 if n%3 else 12,11 if n%2 else 12,.12+.03*n)

sg('StaffGardenSpecimenIsland')
# Body remains within exactly the old blocking envelope. Dark soil stays
# visibly lower than the rim, not a dark rectangular mesh screen in the middle.
chamfer(0,.387,0,2.830,.774,1.130,25,.086)
chamfer(0,.057,0,2.708,.113,1.030,5,.068)
chamfer(0,.756,0,2.830,.108,1.130,16,.061)
chamfer(0,.797,0,2.711,.022,1.016,9,.071)
for s in (-1,1):
    for x in (-.96,.97):box(x,.443,.565*s,.006,.56,.005,16)
    box(-1.032,.659,.566*s,.276,.091,.010,5)
    box(-1.032,.657,.574*s,.168,.021,.009,16)
    box(-.941,.657,.576*s,.026,.023,.009,10)
# Shared softly forked ficus trunk. Diameter above the visible base stays small,
# no rigid canopy volume and no horizontal 'platform' suggested.
sgstem(((-.355,.802,.077),(-.352,1.058,.061),(-.246,1.331,.034),(-.169,1.604,.030)),.061,23)
sgstem(((-.169,1.604,.030),(-.074,1.831,.021),(0.023,2.035,-.009),(.109,2.211,-.096)),.041,23)
sgstem(((-.107,1.721,.028),(-.349,1.892,.102),(-.604,2.009,.193),(-.855,2.064,.214)),.034,14)
sgstem(((-.018,1.952,.004),(.302,2.067,.056),(.568,2.102,.158),(.863,2.101,.249)),.028,23)
sgstem(((-.241,1.395,.018),(-.467,1.645,-.106),(-.696,1.789,-.225),(-.897,1.869,-.268)),.026,14)
sgstem(((.041,2.069,-.021),(.239,2.182,-.185),(.447,2.204,-.273),(.613,2.177,-.319)),.024,14)
sgstem(((-.196,1.554,.027),(.053,1.717,-.121),(.321,1.814,-.253),(.566,1.885,-.349)),.022,23)
sgstem(((-.335,.849,.076),(-.403,.836,-.08),(-.541,.827,-.147)),.021,14)
sgstem(((-.335,.847,.079),(-.227,.831,.174),(-.114,.824,.255)),.019,23)
sprays=[
    ((-.854,2.064,.214),(-.95,0,.24),.83),
    ((-.743,2.082,.182),(-.50,0,.74),.78),
    ((-.573,2.029,.155),(-.67,0,-.17),.90),
    ((-.882,1.860,-.267),(-.91,0,.22),.78),
    ((-.728,1.808,-.217),(-.60,0,-.55),.81),
    ((-.641,1.819,-.197),(-.84,0,.37),.72),
    ((-.392,1.887,.160),(-.28,0,.82),.79),
    ((-.291,1.955,.118),(-.15,0,-.83),.73),
    ((-.044,2.144,-.056),(-.54,0,-.38),.83),
    ((.101,2.227,-.102),(-.18,0,.70),.87),
    ((.191,2.257,-.132),(.51,0,-.30),.89),
    ((.411,2.269,-.205),(.73,0,-.16),.80),
    ((.499,2.231,-.294),(-.10,0,-.83),.78),
    ((.610,2.187,-.319),(.75,0,-.39),.72),
    ((.489,2.106,.054),(.40,0,.79),.88),
    ((.611,2.126,.165),(.42,0,-.58),.80),
    ((.815,2.111,.235),(.82,0,.26),.84),
    ((.543,1.895,-.334),(.86,0,-.24),.76),
    ((.315,1.831,-.247),(.50,0,.58),.72),
    ((.220,1.792,-.203),(.74,0,-.46),.75),
    ((.103,1.886,.235),(.36,0,.78),.81),
]
for i,(o,d,r) in enumerate(sprays):sgspray(o,d,r,i)
for i,(x,z,d) in enumerate(((-1.038,-.16,2),(-.864,.251,1),(-.642,-.302,1),(-.04,-.296,0),(.23,.238,1),(.404,-.286,0),(.740,.252,2),(1.051,-.079,1))):
    sgunder(x,z,d,i)
end()
assert len(parts)==len(garden_nodes)==1
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianStaffGardenSpecimen.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%4)*5.5,(i//4)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN staff garden mature specimen / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianStaffGardenSpecimen.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

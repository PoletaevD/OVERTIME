import bpy, math, random, json, pathlib, sys
from mathutils import Vector
Q=pathlib.Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else pathlib.Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
random.seed(37)
# palette: authored sRGB chips, surface code UV, real mesh parts not billboards
pal=['a69e90','343538','27282a','3a3937','77726a','53504a','e6d0ac','776048','a77545','443d33','799050','313e27','595b47','898779','51463b','988475','727070','49403b','e9b875','272725','c9b894','363938','27282a']
def col(h):
 return tuple(((int(h[i:i+2],16)/255+.055)/1.055)**2.4 for i in (0,2,4))+(1,)
mat=bpy.data.materials.new('MERIDIAN finish library');mat.use_nodes=True
p=mat.node_tree.nodes.get('Principled BSDF');a=mat.node_tree.nodes.new('ShaderNodeVertexColor');a.layer_name='Finish';mat.node_tree.links.new(a.outputs['Color'],p.inputs['Base Color'])
parts={}; V=[];F=[];K=[];A=[];current=''
def start(n):
 global current,V,F,K,A
 current=n;V=[];F=[];K=[];A=[]
def poly(v,k,attr=None):
 off=len(V);V.extend([(x,-z,y) for x,y,z in v]);F.append(tuple(range(off,len(V))));K.append(k);A.append(attr)
def box(x,y,z,w,h,d,k):
 lo=(x-w/2,y-h/2,z-d/2);hi=(x+w/2,y+h/2,z+d/2)
 pts=[(hi[0] if j&1 else lo[0],hi[1] if j&2 else lo[1],hi[2] if j&4 else lo[2]) for j in range(8)]
 for q in [(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)]:poly([pts[i] for i in q],k)
def rod(a,b,r,k,s=6):
 a,b=Vector(a),Vector(b); t=(b-a).normalized();u=t.cross(Vector((1,0,0)) if abs(t.x)<.8 else Vector((0,0,1))).normalized()*r;v=t.cross(u); rings=[[pt+u*math.cos(i*math.tau/s)+v*math.sin(i*math.tau/s) for i in range(s)] for pt in (a,b)]
 for i in range(s):poly([rings[0][i],rings[0][(i+1)%s],rings[1][(i+1)%s],rings[1][i]],k)
def chamfer(x,y,z,w,h,d,k,b=.025):
 # cross section bores an actual chamfer into the four vertical corners
 dx=w/2;dz=d/2;b=max(.001,min(b,dx*.32,dz*.32))
 ring=[(-dx+b,-dz),(dx-b,-dz),(dx,-dz+b),(dx,dz-b),(dx-b,dz),(-dx+b,dz),(-dx,dz-b),(-dx,-dz+b)]
 lo=[(x+a,y-h/2,z+c) for a,c in ring];hi=[(x+a,y+h/2,z+c) for a,c in ring]
 poly(hi[::-1],k);poly(lo,k)
 for j in range(8):
  l=(j+1)%8;poly([lo[j],hi[j],hi[l],lo[l]],k)
def end():
 me=bpy.data.meshes.new(current);me.from_pydata(V,[],F);me.materials.append(mat);me.update()
 uv=me.uv_layers.new(name='SurfaceID');c=me.color_attributes.new(name='Finish',type='BYTE_COLOR',domain='CORNER')
 for face,k,attribute in zip(me.polygons,K,A):
  for j,i in enumerate(face.loop_indices):
   t,x=attribute[j] if attribute else (.5,0)
   uv.data[i].uv=((k+.5+x*.34)/32,t);c.data[i].color=col(pal[k])
 o=bpy.data.objects.new(current,me);bpy.context.collection.objects.link(o);parts[current]=o
# Wall face looks towards -Z, everything above floor
start('WallBay')
box(0,2,.065,4,4,.10,1)
for x in (-1,1):
 for y,h in ((.1,.19),(1.035,1.66),(2.925,2.1)):box(x,y,-.002,1.987,h,.105,2 if y<.15 else 0)
 # The natural-size source carries these paint bands in Blender too. In game the shader fixes the datum across warped bays.
 for y,h in ((1.07,.037),(1.144,.056)):box(x,y,-.0551,1.984,h,.001,22)
end()
start('Pier')
box(0,1.98,.0,.58,3.96,.41,0);box(0,.085,0,.60,.17,.43,2)
for y,h in ((1.07,.037),(1.144,.056)):box(0,y,-.0004,.5807,h,.4108,22)
for y,h in ((2.44,.012),(3.91,.145)):box(0,y,-.003,.586,h,.416,1 if y<3 else 2)
end()
start('WindowBay') # recessed diorama beyond blind; actual office contents, no flat emissive slab
box(0,2,1.74,4,4,.09,7);
box(0,3.54,.99,4,.037,1.56,13)
for xx in (-1.10,.71):
 box(xx,3.505,.93,.68,.032,.88,6);box(xx,.85,1.05,.08,1.65,.085,9)
box(0,.71,1.02,4,.075,1.42,14)
for xx in (-1.2,.72):
 chamfer(xx,1.36,1.13,1.27,.065,.63,14)
 for leg in (-.46,.46):box(xx+leg,1.037,1.12,.048,.62,.48,5)
 chamfer(xx,1.49,1.12,.40,.22,.21,4)
 box(xx,1.51,.999,.30,.15,.025,9)
for xx in (-1.88,1.88):box(xx,2,1.32,.08,4,.89,7)

for i in range(-2,3):box(i*.75,2.4,1.683,.021,2.85,.024,9)
for i in range(5):box(-1.6+i*.77,3.50,1.58,.64,.035,.15,6 if i%2==0 else 13)
box(-1.44,1.76,1.55,.70,1.7,.16,9)
for j in range(5):
 for i in range(6):
  colid=(5,15,14,9,13,4)[(i+j)%6];box(-1.71+i*.102,.99+j*.289,1.432,.085,.23-(i%3)*.035,.13,colid)
box(0,3.86,.90,4,.08,1.80,13);box(0,.80,.90,4,.06,1.80,9)
for x in (-1.88,1.88):box(x,2,.47,.08,4,.89,7)
for x in (-.99,.99):
 box(x,.397,0,1.972,.79,.085,0);box(x,.068,-.014,1.972,.136,.11,2)
for x in (-1.98,0,1.98):box(x,2.33,-.058,.046,3.15,.095,2)
for y in (.806,3.75,3.954):box(0,y,-.052,4,.056,.112,2)
# amber side-illumination over desk shelves + tilted real horizontal slats
box(-.47,1.37,.52,2.6,.062,.76,9);box(-.51,1.604,.43,.70,.46,.24,15);box(-.51,1.604,.302,.52,.33,.016,2)
rod((.79,1.4,.49),(.79,1.91,.49),.012,2);box(.79,1.915,.49,.5,.036,.32,6)
for s in range(24):
 y=.955+s*.116
 front=[(-1.965,y+.021,-.078),(1.965,y+.021,-.078),(1.965,y-.025,.02),(-1.965,y-.025,.02)]
 poly(front,17);poly(front[::-1],5)
 box(0,y+.016,-.075,3.932,.015,.011,17)
for x in (-1.55,-.48,.53,1.55):box(x,2.3,.018,.009,2.88,.01,7)
end()
start('FloorTile');box(0,-.005,0,4,.008,4,3);box(0,-.020,0,3.994,.022,3.994,5);box(0,-.035,0,3.986,.01,3.986,4);end()
start('CeilingTile');box(0,.026,0,4,.05,4,4);end()
start('Louver')
box(0,-.028,0,1.27,.065,1.87,2);box(0,-.067,0,1.19,.014,1.79,6)
for i in range(8):box((i/7-.5)*1.19,-.092,0,.013,.054,1.80,13)
for i in range(12):box(0,-.093,(i/11-.5)*1.79,1.195,.056,.014,13)
end()
start('DoorPair') # sits flush with actual moving game panel. Authored width 2.4, height 2.6.
for side in (-1,1):
 x=side*.603;box(x,1.295,0,1.19,2.59,.092,2);box(x,1.295,-.055,1.165,2.55,.026,21)
 xx=side*.247;box(xx,1.58,-.079,.229,1.02,.024,1);box(xx,1.58,-.096,.18,.94,.018,18)
 box(side*.114,1.05,-.094,.056,.405,.071,16);box(side*.114,1.05,-.137,.034,.45,.022,13)
end()
start('DoorFrame')
for x in (-1.23,1.23):box(x,1.34,.0,.074,2.68,.17,1)
box(0,2.65,0,2.53,.1,.17,1);end()
start('Planter')
chamfer(0,.335,0,.72,.67,.67,0,.025);chamfer(0,.024,0,.66,.048,.61,2);box(0,.665,0,.68,.018,.62,9)
for j in range(20):
 ang=j*2.39996+random.uniform(-.15,.15);u=Vector((math.cos(ang),0,math.sin(ang)));v=Vector((-u.z,0,u.x))
 h=random.uniform(.38,.91);rad=random.uniform(.08,.27);a=Vector((0,.67,0))+u*.055
 b=a+Vector((0,h,0))+u*rad;rod(a,b,.0067,12,6)
 leng=random.uniform(.37,.59);w=random.uniform(.076,.124);twist=random.uniform(-.65,.65);bend=random.uniform(.08,.17);curl=random.uniform(.13,.25)
 def vertex(t,q):
  profile=math.sin(math.pi*(t**.87))**.79
  center=b+u*(leng*t)+v*(.048*math.sin(math.pi*t)*twist)+Vector((0,bend*math.sin(t*math.pi)-curl*t*t,0))
  edge=w*profile*q; return center+v*edge+Vector((0,profile*(.018*(1-abs(q))-.046*abs(q)**1.37+twist*q*.054*t),0))
 n=15;xs=[-1,-.60,-.24,0,.24,.60,1]
 for ti in range(n):
  t0=ti/n;t1=(ti+1)/n
  for x0,x1 in zip(xs,xs[1:]):
   coords=[(t0,x0),(t1,x0),(t1,x1),(t0,x1)];face=[vertex(t,x) for t,x in coords]
   k=10 if j%4==0 else (12 if j%3==0 else 11)
   poly(face,k,coords);poly(face[::-1],k,coords[::-1])

end()
start('Workdesk')
chamfer(0,1.050,0,2.8,.066,1.14,15,.07);chamfer(0,1.005,0,2.76,.052,1.10,1,.065);box(0,.52,.36,2.55,.88,.13,0)
for x in (-1.04,1.04):
 chamfer(x,.51,0,.45,.96,.96,5)
 for j in range(3):
  box(x,.22+j*.28,-.483,.388,.253,.03,4);box(x,.275+j*.28,-.508,.19,.018,.034,1)
box(-.48,1.105,.18,.28,.05,.22,1);box(-.48,1.146,.21,.068,.12,.068,1)
box(-.45,1.411,.012,.39,.016,.013,8)
for i in range(3):box(-.55,1.36-i*.031,.012,.17-i*.019,.009,.012,8)
chamfer(-.38,1.095,-.315,.67,.027,.206,1)
for j in range(3):box(-.38,1.111,-.379+j*.053,.57,.008,.016,13)
rod((.93,1.085,.27),(.93,1.62,.27),.017,1)
chamfer(.85,1.601,.21,.38,.07,.29,5);box(.85,1.56,.21,.304,.015,.218,6)
box(-.48,1.29,.17,.61,.41,.29,15);box(-.48,1.29,.016,.48,.29,.012,2)
box(-.48,1.54,.18,.48,.03,.20,15);box(.63,1.085,-.05,.43,.035,.23,5)
end()
start('MeetingTable')
chamfer(0,1.04,0,3.08,.11,1.42,14,.18)
for v in (-.82,0,.82):
 box(v,1.098,.13,.29,.012,.18,20)
 box(v+.055,1.112,.105,.17,.011,.085,5)
chamfer(0,1.106,-.32,.62,.041,.14,1)
for side in (-1,1):box(side*.88,.51,0,.19,.95,.90,1)
for x in (-.9,.9):
 for z in (-.91,.91):
  box(x,.57,z,.52,.10,.46,15);box(x,.79,z*1.22,.53,.44,.078,9);rod((x,.03,z),(x,.55,z),.065,1);box(x,.035,z,.45,.055,.34,1)
end()
start('Records')
box(0,1.02,.01,2.42,2.04,.89,1)
for i in range(3):
 for j in range(4):
  x=(i-1)*.774;y=(j+.5)*.49;box(x,y,-.462,.751,.461,.043,5 if i%2 else 4);box(x,y+.073,-.492,.19,.025,.033,13);box(x+.19,y+.132,-.49,.14,.059,.015,20)
end()
start('DoorSconce')
box(0,0,0,.12,.58,.085,2);box(0,0,-.052,.069,.51,.025,18);end()
bpy.context.preferences.filepaths.save_version=0
# FBX retains individual named mesh assets at common origin for instancing.
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianOfficeKit.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
# useful Blender source arranged as non-overlapping asset library, each object is also an Asset
for i,(k,o) in enumerate(parts.items()):
 o.location=((i%4)*5.5,(i//4)*5.5,0);o.asset_mark();o.asset_data.description='MERIDIAN architectural kit / '+k;o.asset_data.tags.new('Meridian Office')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianOfficeKit.blend'))
print('OFFICE_GEOMETRY',[(k,len(o.data.polygons)) for k,o in parts.items()])

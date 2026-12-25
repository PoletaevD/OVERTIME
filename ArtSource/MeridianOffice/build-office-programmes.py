from pathlib import Path
src=(Path(__file__).parent/'build-office-furniture.py').read_text(encoding='utf-8-sig')
exec(compile(src[:src.index("start('PairedDesks')")],str(Path(__file__).parent/'build-office-furniture.py'),'exec'))
# Program-specific 1:1 authored objects. 'solid' records an actual opaque volume for C#;
# delicate furnishings and plants never acquire a guessed full bounding collider.
bounds={}
def solid(x,y,z,w,h,d):bounds.setdefault(current,[]).append([x,y,z,w,h,d])
def mass(x,y,z,w,h,d,k,b=.04):chamfer(x,y,z,w,h,d,k,b);solid(x,y,z,w,h,d)
def handle(x,y,z):box(x,y,z,.17,.025,.048,16)
def vents(x,y,z,w,n):
 for j in range(n):box(x,y+j*.056,z,w,.021,.014,1)
def shelves(w,h,d,n,k=14):
 for xx in (-w/2+.043,w/2-.043):mass(xx,h/2,0,.086,h,d,k)
 mass(0,h/2,d/2-.032,w-.14,h,.062,5)
 for j in range(n+1):mass(0,.08+(h-.14)*j/n,0,w,.070,d,k)
def cylinder(x,y,z,rad,ht,k,steps=20): # vertical circular top+bottom
 r=[(x+rad*math.cos(j*math.tau/steps),z+rad*math.sin(j*math.tau/steps)) for j in range(steps)]
 poly([(a,y+ht/2,b) for a,b in r][::-1],k);poly([(a,y-ht/2,b) for a,b in r],k)
 for j in range(steps):
  a,b=r[j];c,d=r[(j+1)%steps];poly([(a,y-ht/2,b),(a,y+ht/2,b),(c,y+ht/2,d),(c,y-ht/2,d)],k)
def pot(x,y,z): # display only, not a collider
 cylinder(x,y+.10,z,.10,.20,9,10)
 for j in range(6):
  a=j*2.4;d=Vector((math.cos(a),0,math.sin(a)));side=Vector((-d.z,0,d.x));root=Vector((x,y+.18,z));top=root+d*.21+Vector((0,.19+.035*(j%3),0))
  ring=[root,root*.55+top*.45+side*.046+Vector((0,.045,0)),top,root*.55+top*.45-side*.046+Vector((0,.045,0))]
  poly(ring,11 if j&1 else 10);poly(ring[::-1],12)
def workbench(w=2.98,z=0):
 mass(0,.904,z,w,.092,1.10,15)
 for x in (-w*.37,w*.37):mass(x,.438,z,.47,.86,.92,5)
def label(x,y,z,w=.16):box(x,y,z,w,.041,.013,20)
def legs(w=.78,h=.42,d=.58):
 for s in (-1,1):
  for t in (-1,1):mass(s*w*.42,h*.50,t*d*.42,.056,h,.056,16)
def binders(x,y,z,n):
 for i in range(n):
  high=.23+((i*13)%6)*.022;box(x+i*.112,y+high*.5,z,.098,high,.28,(14,9,13,15,5,4)[i%6]);label(x+i*.112,y+.09,z-.146,.042)
start('PersonnelFile')
for i in (-1,0,1):
 x=i*.87;mass(x,1.045,0,.84,2.08,.72,5)
 for n in range(5):drawer(x,.257+n*.385,-.378,.781);label(x-.23,.278+n*.385,-.407)
mass(0,2.106,0,2.64,.065,.75,14);end()
start('SecurityBooth')
mass(0,.533,.49,2.75,1.07,.57,0);mass(-1.106,.533,-.405,.55,1.07,1.21,0)
for x,z in ((-1.29,.70),(1.29,.70),(-1.29,-.94)):mass(x,1.65,z,.066,1.27,.065,1)
chamfer(0,2.29,.49,2.76,.10,.58,5)
chamfer(-1.11,2.29,-.405,.56,.10,1.21,5)
chamfer(0,1.09,.49,2.83,.07,.63,15);monitor(-.62,1.125,.43);lamp(.81,1.125,.51);papers(.21,1.125,.57);end()
start('LectureBank')
for i in (-1,0,1):
 x=i*.94;chamfer(x,.476,.32,.72,.126,.59,15,.07);chamfer(x,.789,.57,.70,.46,.085,14,.026)
 mass(x,.712,-.387,.84,.064,.412,14);mass(x,.46,.33,.72,.12,.58,15);mass(x,.792,.572,.71,.448,.075,14);papers(x,.749,-.40)
mass(0,.31,.30,2.71,.075,.34,5)
for x in (-1,1):mass(x,.339,-.01,.077,.635,.86,5)
end()
start('CanteenLine')
mass(0,.525,0,3.2,1.05,.96,13);mass(0,1.074,0,3.31,.10,1.11,16)
for side in (-1,1):
 for j in range(7):
  cylinder(side*1.23,1.161+j*.022,.31,.16,.017,26,20)
for j in range(4):
 x=-1.16+j*.774;chamfer(x,1.146,0,.60,.075,.43,1);chamfer(x,1.163,0,.50,.056,.335,14)
for x in (-1.48,1.48):rod((x,1.13,0),(x,1.73,0),.019,16)
chamfer(0,1.762,0,3.19,.084,.45,4);box(0,1.71,0,2.93,.017,.32,6)
rod((-1.55,.912,-.73),(1.55,.912,-.73),.023,16)
for x in (-1.31,1.31):rod((x,.90,-.46),(x,.91,-.73),.018,16)
end()
start('BreakStation')
mass(0,.494,0,2.49,.98,.79,5);mass(0,1.01,0,2.57,.076,.86,15)
for x in (-.87,-.25,.84):drawer(x,.72,-.409,.52);vents(x,.19,-.409,.35,5)
chamfer(-.67,1.32,.08,.42,.53,.42,2);box(-.67,1.42,-.141,.288,.13,.021,13);cylinder(-.67,1.106,-.16,.071,.11,20,12)
for i in range(4):cylinder(.19+i*.16,1.105,.06,.065,.108,20,12)
cylinder(.79,1.19,.08,.157,.29,16);pot(.98,1.05,-.10);end()
start('ClinicCouch')
mass(0,.672,0,2.39,.24,.89,13,.11);mass(.87,.833,0,.59,.185,.84,20,.075)
for x in (-.88,.88):mass(x,.309,0,.13,.59,.62,16)
chamfer(-.1,.51,0,1.96,.07,.77,5);box(-.73,.802,0,.18,.019,.68,20);end()
start('CopyStation')
for x in (-.72,.72):
 mass(x,.60,0,1.10,1.19,.83,4,.087);mass(x+.095,1.235,.07,.84,.18,.69,5)
 chamfer(x+.095,1.359,.08,.79,.087,.60,2);box(x+.095,1.421,.079,.64,.043,.44,13);chamfer(x-.18,1.263,-.422,.24,.074,.214,9)
 for j in range(3):drawer(x,.27+j*.231,-.43,.97)
 for j in range(4):box(x+.33,1.02+j*.028,-.428,.21,.012,.02,1)
end()
start('MailSorter')
shelves(2.94,1.69,.75,4,14)
for i in range(5):
 for z in range(4):box(-1.02+i*.50,.304+z*.382,-.03,.026,.29,.57,15)
for i in range(6):
 for z in range(3):papers(-1.19+i*.469,.134+z*.387,-.10)
mass(0,.14,.01,2.90,.26,.73,5);end()
start('CollectionCase')
mass(0,.466,0,2.4,.93,.84,14,.08);mass(0,.951,0,2.46,.06,.91,13)
for x in (-1.15,1.15):
 for z in (-.376,.376):rod((x,.98,z),(x,1.54,z),.014,16)
chamfer(0,1.56,0,2.40,.065,.82,13);box(0,1.52,0,2.18,.009,.60,6)
for i in (-1,0,1):chamfer(i*.63,1.027,0,.40,.099,.41,9);cylinder(i*.63,1.18,0,.119,.23 if i else .32,(5,15,4)[i+1],12);label(i*.63,.75,-.428,.31)
end()
start('LibraryBay')
shelves(3.02,1.98,.82,4,14)
for j in range(4):
 for g in range(3):binders(-1.27+g*.86,.127+j*.459,-.10,5+((g+j)%2))
end()
start('CoatLockers')
mass(0,1.055,0,3.03,2.11,.75,4,.038)
for j in range(6):
 x=-1.263+j*.506;chamfer(x,1.064,-.388,.478,1.98,.038,5,.018);label(x,1.79,-.415,.19)
 handle(x+.121,1.04,-.423);vents(x,.28,-.413,.31,4);vents(x,1.57,-.413,.31,3)
end()
start('SupplyRack')
shelves(2.99,2.05,1.04,3,5)
for j in range(3):
 for i in range(4):
  x=-1.08+i*.72;z=(-.14 if (i+j)%2 else .025)
  chamfer(x,.305+j*.652,z,.63,.36,.52,15 if i%2 else 13);label(x,.334+j*.652,z-.269,.15)
end()
start('GardenIsland')
mass(0,.405,0,2.83,.81,1.13,0,.19);chamfer(0,.826,0,2.72,.054,1.03,9,.17)
for j in range(11):
 x=-1.04+j*.204;z=.22*math.sin(j*2.4);pot(x,.842,z)
end()
start('SurveillanceConsole')
mass(0,.576,0,3.19,1.15,.84,5,.12);chamfer(0,1.17,0,3.28,.071,.95,15,.12)
for j in range(4):monitor(-1.18+j*.783,1.205,.09);keys(-1.18+j*.783,1.205,-.25)
box(0,1.62,.221,3.05,.09,.07,1);end()
start('ServerBlade')
mass(0,1.113,0,2.8,2.22,1.07,2,.07)
for j in range(3):
 x=-.93+j*.93
 for i in range(11):
  y=.17+i*.177;box(x,y,-.55,.82,.133,.035,5);vents(x+.091,y-.022,-.579,.39,2);box(x-.289,y+.013,-.578,.037,.019,.01,8 if (j+i)%3 else 13)
 handle(x,2.087,-.571)
end()
start('LabIsland')
workbench();mass(0,.479,.03,1.63,.69,.66,4)
for x in (-.81,.81):
 rod((x,.954,.28),(x,1.33,.28),.018,16);rod((x,1.33,.28),(x,1.33,.057),.018,16)
 for i in range(3):cylinder(x-.053+i*.12,1.06,-.18,.039,.219,16 if i%2 else 20,10)
chamfer(0,.959,0,.58,.02,.53,5);lamp(1.17,.958,-.18);end()
start('TransformerBank')
mass(0,.199,0,2.63,.39,1.21,5);mass(0,.944,0,2.44,1.20,.99,4,.12)
for j in range(12):chamfer(-1.13+j*.205,.96,-.452,.068,.95,.25,5)
for x in (-.83,0,.83):
 cylinder(x,1.642,0,.114,.211,9,14)
 for j in range(3):cylinder(x,1.62+j*.058,0,.164,.035,13,14)
 rod((x,1.73,0),(x,1.88,0),.019,16)
end()
start('ServicePod')
mass(0,.563,0,2.52,1.12,1.05,4);mass(.81,1.355,.146,.65,.49,.59,5)
for j in range(3):drawer(-.81+j*.79,.61,-.549,.72);label(-.81+j*.79,.84,-.544)
for j in range(3):box(.73+j*.085,1.38,-.16,.047,.075,.02,8 if j==0 else 13)
chamfer(0,1.14,0,2.59,.046,1.11,13);end()
start('RadioTreated')
mass(0,.907,0,2.8,1.81,.62,5)
for j in range(14):chamfer(-1.3+j*.201,.98,-.327,.104,1.45,.111,14)
chamfer(0,1.822,0,2.87,.058,.7,13);label(1.08,1.64,-.393,.29);end()
start('PrototypingBench')
workbench(3.31)
for x in (-.94,.18):mass(x,1.059,0,.63,.212,.48,5);cylinder(x,1.234,.09,.102,.268,16,14);rod((x,1.36,.09),(x+.18,1.43,-.07),.022,1)
lamp(1.27,.965,.23);papers(.73,.965,-.12);end()
start('ConferenceSlab')
mass(0,.965,0,3.54,.12,1.66,23,.18);box(0,1.030,0,3.17,.012,.09,13)
for x in (-1.11,1.11):mass(x,.458,0,.42,.90,.96,5,.06)
for x in (-.94,.39):papers(x,1.030,.43);papers(-x,1.030,-.43)
box(0,1.066,0,.31,.061,.16,2)
end()
start('ChairOne')
chair(0,0,1);solid(0,.477,0,.51,.119,.5);solid(0,.788,.252,.49,.376,.061);end()
start('ConferenceJoint')
# scalable length/width millwork only; neither printed papers nor chairs are rescaled
mass(0,.965,0,1,.115,1,23,.005);end()
start('StraightDesk')
mass(0,.543,0,3.64,1.08,.76,0);mass(0,1.104,0,3.73,.079,.87,15)
for yy in (.16,.204):box(0,yy,-.386,3.55,.017,.024,1)
papers(.78,1.148,-.13);lamp(-1.16,1.148,.09);end()
start('PendantCanopy')
# Human-scale suspended island light; true metre-scale profile, screen back and baffle.
chamfer(0,0,0,2.52,.13,.61,5,.075);chamfer(0,-.076,0,2.38,.022,.49,18,.065)
for j in range(19):box(-1.125+j*.125,-.099,0,.012,.026,.478,13)
for z in (-.243,.243):box(0,-.09,z,2.4,.039,.025,16)
end()
start('PendantWire');rod((0,0,0),(0,1,0),.012,5,6);end()
start('CanteenHutch')
# Native food-service details: a tilted menu board, ceramic plates, pot and soup bowls.
chamfer(0,.149,.01,1.18,.298,.36,23);box(0,.289,.019,1.19,.045,.42,15)
for x in (-.36,0,.36):
 for j in range(5):cylinder(x,.327+.018*j,-.012,.133,.018,26,20)
for x in (-.50,.50):rod((x,.30,.15),(x,.91,.15),.015,16)
chamfer(0,.752,.15,1.11,.41,.054,14);box(0,.76,.116,1.014,.316,.012,9)
for i in range(4):
 for j in range(2):box(-.26+.53*j,.85-i*.059,.103,.33-.029*((j+i)%3),.015,.007,26)
end()
start('ArchiveReader')
chamfer(0,.057,0,.68,.11,.44,5);chamfer(.064,.239,.04,.48,.28,.27,13)
box(.064,.253,-.104,.391,.198,.024,9);box(.064,.25,-.119,.32,.11,.005,7)
for x in (-.22,.19):cylinder(x,.135,-.107,.11,.038,16,20)
papers(-.40,0,.10);end()
start('ShelfClassTab')
chamfer(0,0,0,.48,.216,.043,15,.020)
for s in (-1,1):
 for i in range(3):box(-.137+i*.129,.018,s*.026,.062,.078,.01,14)
end()
start('WalkwayDeck')
# Nominal local 1 m x 1 m top at Y=0, scaled only in plan. X trim & fins are steel not floating tape.
box(0,-.071,0,1,.142,1,13);box(0,.003,0,.918,.013,.996,4)
for j in (-1,1):box(j*.456,.014,0,.023,.009,.994,16)
end()
start('WalkwayRail')
# local length 1, horizontal forward +Z; thin metal cap with two deterministic posts.
for z in (-.47,.47):
 box(0,.49,z,.037,.98,.036,16);box(0,.024,z,.09,.048,.077,5)
box(0,.975,0,.064,.043,1,14);box(0,.466,0,.021,.025,1,16);end()
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianProgrammeProps.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
for i,(k,o) in enumerate(parts.items()):
 o.location=((i%5)*5.5,(i//5)*5.5,0);o.asset_mark();o.asset_data.description='MERIDIAN program kit / '+k;o.asset_data.tags.new('Meridian workplace')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianProgrammeProps.blend'))
(Q/'programme-props-bounds.json').write_text(json.dumps(bounds,separators=(',',':')))
print('MODULES',len(parts),'COLLISIONS',sum(map(len,bounds.values())))

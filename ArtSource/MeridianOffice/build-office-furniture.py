from pathlib import Path
src=(Path(__file__).parent/'build-office-kit.py').read_text(encoding='utf-8-sig')
exec(compile(src[:src.index('# Wall face looks towards')],str(Path(__file__).parent/'build-office-kit.py'),'exec'))
pal+=["95694a","967b6c","ab9e8d","d7d0bc"]
# Worktops in laminate, solid painted bases and four-legged contract furniture. 1 Blender unit = 1 m.
def monitor(x,y,z,sgn=1,active=1):
 chamfer(x,y+.017,z,.27,.034,.174,1);box(x,y+.115,z,.054,.178,.065,5)
 chamfer(x,y+.354,z,.48,.322,.07,2);box(x,y+.356,z-sgn*.039,.433,.266,.012,9)
 if active:
  for i in range(3):box(x-.036,y+.398-i*.035,z-sgn*.047,.275-i*.046,.01,.004,8)
 box(x+.167,y+.212,z-sgn*.047,.020,.008,.004,6)
def keys(x,y,z):
 chamfer(x,y+.011,z,.48,.022,.15,1)
 for rz in range(3):box(x,y+.026,z+rz*.039-.042,.425,.006,.02,16)
def papers(x,y,z):
 box(x,y+.018,z,.26,.034,.197,20);box(x+.086,y+.039,z-.018,.086,.01,.115,15)
def chair(x,z,sign=1,back=.97):
 chamfer(x,.479,z,.51,.112,.50,24,.064);chamfer(x,back-.18,z+sign*.252,.49,.376,.061,24,.026)
 rod((x,.073,z),(x,.458,z),.045,1,8)
 for j in range(5):
  ang=j*math.tau/5;ex=x+math.cos(ang)*.235;ez=z+math.sin(ang)*.235
  rod((x,.10,z),(ex,.06,ez),.017,16,5);chamfer(ex,.041,ez,.073,.064,.057,2)
 for xx in (x-.263,x+.263):
  rod((xx,.47,z+.05*sign),(xx,.69,z+.07*sign),.013,1);chamfer(xx,.705,z,.061,.027,.29,5)
def drawer(x,y,z,w,sgn=-1):
 chamfer(x,y,z,w,.225,.033,4,.013);box(x,y+.037,z+sgn*.027,w*.31,.018,.036,16)
def drawer_bank(x,z,w,d,h):
 chamfer(x,h*.5,z,w,h,d,5,.032)
 for n in range(max(1,int((h-.07)/.25))):drawer(x,.18+n*.247,z-d*.5-.017,w-.055)
def lamp(x,y,z):
 chamfer(x,y+.016,z,.24,.032,.17,5);rod((x,y+.025,z),(x,y+.385,z+.04),.011,1)
 rod((x,y+.38,z+.04),(x-.075,y+.429,z-.034),.013,16);chamfer(x-.102,y+.418,z-.035,.267,.049,.169,5);box(x-.11,y+.389,z-.036,.211,.009,.120,6)
start('PairedDesks')
for s in (-1,1):
 chamfer(0,.792,s*.458,3.35,.067,.878,15,.07);chamfer(0,.750,s*.458,3.25,.04,.84,1)
 for x in (-.68,.68):
  monitor(x,.826,s*.183,-s);keys(x,.826,s*.53);chair(x,s*1.14,s)
 papers(.23,.826,s*.67)
chamfer(0,.49,0,3.18,.89,.152,4)
for x in (-1.53,1.53):
 drawer_bank(x,0,.33,1.69,1.18);chamfer(x,1.197,0,.365,.036,1.74,15)
 for z in (-.64,-.42,-.19,.04,.27,.51,.68):box(x+(.172 if x>0 else -.172),.88,z,.015,.11,.015,2)
end()
start('ReceptionCounter')
chamfer(0,.535,.57,3.57,1.07,.75,0,.045);chamfer(-1.395,.535,-.504,.78,1.07,1.44,0,.045)
for yy in (.162,.211):
 box(0,yy,.950,3.48,.022,.019,1);box(-1.793,yy,-.501,.018,.022,1.35,1)
chamfer(0,1.100,.568,3.67,.072,.85,15,.066);chamfer(-1.393,1.100,-.500,.87,.072,1.51,15,.060)
monitor(-.37,1.14,.49,1);keys(-.35,1.14,.28);papers(.57,1.14,.71);lamp(-1.39,1.14,-.96)
for j in range(8):box(.73+j*.085,.651,.95,.040,.089,.017,13)
end()
start('WaitBench')
for x in (-.9,0,.9):
 chamfer(x,.516,0,.79,.144,.65,24,.10);chamfer(x,.835,.293,.8,.54,.11,24,.045)
 for x1 in (-.39,.39):chamfer(x+x1,.71,.011,.04,.045,.58,16)
chamfer(0,.355,0,2.65,.094,.405,5);chamfer(-.93,.185,0,.11,.32,.49,16);chamfer(.93,.185,0,.11,.32,.49,16)
chamfer(1.48,.402,-.07,.335,.04,.49,15);box(1.48,.201,-.069,.18,.38,.16,5);papers(1.48,.428,-.07)
end()
start('BoardTable')
chamfer(0,.952,0,3.55,.10,1.43,23,.262);chamfer(0,.906,0,3.42,.045,1.32,1,.20)
for x in (-.93,.93):
 chamfer(x,.453,0,.43,.88,.90,5,.074)
 for s in (-1,1):chair(x,s*1.065,s)
for x in (-1.48,-.64,.24,1.03):papers(x,1.006,.41 if x>0 else -.42)
for x in (-.70,.57):
 chamfer(x,1.03,0,.29,.05,.22,1);rod((x,1.05,0),(x-.04,1.19,.03),.009,5)
box(0,1.008,0,.14,.012,.80,1)
end()
start('Credenza')
drawer_bank(0,0,2.79,.73,.96);chamfer(0,.99,0,2.84,.069,.78,14)
for x in (-1.00,-.5,0,.5,1):
 for z in range(3):box(x,.74+z*.046,-.39,.33,.017,.026,1)
monitor(-.73,1.027,-.03);lamp(1.05,1.027,-.04);papers(.49,1.027,-.16)
end()
start('GlassScreen')
chamfer(0,.52,0,3.46,1.04,.36,0,.038);chamfer(0,1.057,0,3.46,.04,.38,16)
for x in (-1.68,0,1.68):box(x,1.594,0,.033,1.04,.104,1)
box(0,2.128,0,3.45,.04,.104,1)
for sign in (-1,1):
 for yy in (.70,.75):box(0,yy,sign*.185,3.36,.018,.015,1)
end()
start('GlassInfills')
for x in (-.844,.844):box(x,1.593,0,1.63,1.016,.013,16)
end()
start('RecordsBank')
def reel(x,y,z,r):
 ring=24
 # Embossed discs are true circles in XY and not mapped to elongated drawer rectangles.
 for i in range(ring):
  a=i*math.tau/ring;b=(i+1)*math.tau/ring;pts=[(x+r*math.cos(a),y+r*math.sin(a),z),(x+r*math.cos(b),y+r*math.sin(b),z)]
  poly([(x,y,z),*pts][::-1],15)
  poly([pts[0],pts[1],(x+.78*r*math.cos(b),y+.78*r*math.sin(b),z-.006),(x+.78*r*math.cos(a),y+.78*r*math.sin(a),z-.006)],16)
 for j in range(3):
  a=j*math.tau/3+.28;xx=x+.46*r*math.cos(a);yy=y+.46*r*math.sin(a);rs=r*.235
  poly([(xx+rs*math.cos(-i*math.tau/10),yy+rs*math.sin(-i*math.tau/10),z-.012) for i in range(10)],2)
for s in (-1,1):
 for x in (-1.32,-.79,-.26,.27,.80,1.33):
  for j in range(4):
   yy=.358+j*.52
   if s==-1:reel(x,yy,-.352,.198)
   else:
    if (j+int((x+1.32)*1.89+.01))%4!=0:
     i0=len(V);f0=len(F);reel(x,yy,-.352,.198)
     for n in range(i0,len(V)):
      xx,zz,height=V[n];V[n]=(xx,-zz,height)
     for n in range(f0,len(F)):F[n]=tuple(reversed(F[n]))
    else:box(x,yy,.354,.444,.443,.022,4);box(x,yy+.072,.376,.111,.022,.029,1)
 for j in range(5):box(0,.083+j*.52,s*.265,3.14,.05,.21,5)
for x in (-1.59,1.59):box(x,1.115,0,.062,2.22,.72,1)
box(0,1.11,0,3.14,2.17,.103,9)
for i in range(7):box(-1.59+i*.53,1.115,-.306,.023,2.19,.108,5)
box(0,2.218,0,3.24,.054,.74,4);end()
start('RelayConsole')
chamfer(0,.707,0,2.96,1.4,.84,5,.06);chamfer(0,1.44,0,3.04,.081,.95,13)
for x in (-.98,0,.98):
 monitor(x,1.48,0);keys(x,1.48,-.32)
 for z in range(4):box(x,.36+z*.102,-.43,.68,.028,.025,1)
end()
start('DispatchCart')
chamfer(0,.415,0,2.17,.173,.89,5)
for x in (-.83,.83):
 for z in (-.30,.3):chamfer(x,.18,z,.22,.33,.16,2)
for x in (-.60,0,.60):
 chamfer(x,.77,0,.47,.54,.74,13);box(x,.76,-.382,.17,.082,.026,20)
for z in (-.37,.37):rod((1,.50,z),(1,1.22,z),.023,1)
rod((1,1.22,-.37),(1,1.22,.37),.023,1);end()
start('PlantAsCoverBase')
chamfer(0,.39,0,1.32,.78,.62,0,.031);box(0,.783,0,1.24,.015,.55,9);end()
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianOfficeFurniture.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
for i,(k,o) in enumerate(parts.items()):
 o.location=((i%4)*5.5,(i//4)*5.5,0);o.asset_mark();o.asset_data.description='MERIDIAN workplace / '+k;o.asset_data.tags.new('Office Furniture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianOfficeFurniture.blend'))
print('FURNITURE',[(k,len(o.data.polygons)) for k,o in parts.items()])

import bpy,bmesh,json,sys
from pathlib import Path
from mathutils import Vector
Q=Path(sys.argv[sys.argv.index('--')+1]);ROOT=Path(r'D:\UnityProjects\OVERTIME'); dest=Q/'stage'
ships=[ROOT/'Assets/Art/Weapons/MERIDIAN ARC-01/MERIDIAN ARC-01.fbx',ROOT/'Assets/Art/Weapons/MERIDIAN ARC-02/ARC02 Termination.fbx',ROOT/'Assets/Art/Weapons/Deadline/ARC-03 Deadline Model.fbx']
ids=['Compliance','Termination','Deadline']
anchors=[['ADS Rear','ADS Front','Muzzle_Point'],['ADS_Rear_Unity','ADS_Front_Unity','Emitter_Origin_Unity'],['Optic_View_Point','Optic_Front_Point','Emitter_Point']]
by=[(.130,-.270),(.095,-.480),(.155,-.50)]
for idx,ship in enumerate(ships):
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(ship));sc=bpy.context.scene
 part=bpy.data.collections.new('MERIDIAN - Stock '+ids[idx]);sc.collection.children.link(part); made=[]
 def link(o):part.objects.link(o);made.append(o);return o
 def anchor(name,p):o=link(bpy.data.objects.new(name,None));o.empty_display_size=.012;o.location=p;return o
 def mat(n,rgb,metal,glow=0):
  m=bpy.data.materials.new(n);m.diffuse_color=(*rgb,1);m.use_nodes=True;bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*rgb,1);bs.inputs['Metallic'].default_value=metal;bs.inputs['Roughness'].default_value=.31
  if glow:bs.inputs['Emission Color'].default_value=(*rgb,1);bs.inputs['Emission Strength'].default_value=glow
  return m
 shell=mat('Stock graphite',(.095,.105,.122),.62); edge=mat('Stock dark brushed edging',(.21,.23,.25),.68);hot=mat('Stock front signal',[(.22,.93,.85),(.19,.81,1),(.94,.49,.09)][idx],.10,.7)
 def mesh(name,verts,faces,material,bevel=0):
  me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();o=link(bpy.data.objects.new(name,me));me.materials.append(material)
  if bevel:
   mod=o.modifiers.new('Stamped edge highlights','BEVEL');mod.width=bevel;mod.segments=2
  return o
 for k,n in enumerate(anchors[idx]):anchor('StockDock'+str(k),bpy.data.objects[n].matrix_world.translation.copy())
 chassis=bpy.data.objects.get('Chassis_Unity')
 if chassis:
  # Select only the six disjoint cosmetic islands belonging to the old display surround.
  # The underlying rail, receiver, action and cell are not included in this set.
  me=chassis.data; par=list(range(len(me.vertices)))
  def rt(i):
   while par[i]!=i:par[i]=par[par[i]];i=par[i]
   return i
  def join(a,b):x,y=rt(a),rt(b);par[y]=x
  for ed in me.edges:join(*ed.vertices)
  seen={};coords=[]
  for v in me.vertices:
   p=tuple(round(x,5) for x in chassis.matrix_world@v.co);coords.append(p)
   if p in seen:join(seen[p],v.index)
   seen[p]=v.index
  groups={}
  for k,p in enumerate(coords):groups.setdefault(rt(k),[]).append(p)
  keys={key for key,ps in groups.items() if min(p[2] for p in ps)>.513 and max(p[2] for p in ps)>.56 and min(p[1] for p in ps)>-.334 and max(p[1] for p in ps)<-.222}
  assert len(keys)==6,keys
  alt=link(chassis.copy());alt.name='StockChassis';alt.data=me.copy();alt.parent=None;alt.matrix_world=chassis.matrix_world.copy()
  bm=bmesh.new();bm.from_mesh(alt.data);bm.verts.ensure_lookup_table()
  bmesh.ops.delete(bm,geom=[v for v in bm.verts if rt(v.index) in keys],context='VERTS');bm.to_mesh(alt.data);bm.free()
  print('Shotgun chassis kept',len(alt.data.polygons),'of',len(me.polygons),'faces; removed islands',len(keys),flush=True)
 # Locate the actual top of the opaque shipping body; sample the visible lane with excluded optic only.
 source=[o for o in bpy.data.objects if o.type=='MESH' and o not in made and o!=chassis and not o.name.startswith(('Display','Optic '))]
 if chassis:source.append(alt)
 deps=bpy.context.evaluated_depsgraph_get();cache=[]
 for o in source:
  ob=o.evaluated_get(deps);mx=o.matrix_world.copy();cache.append((ob,mx,mx.inverted_safe()))
 def roof(y):
  highs=[]
  for xx in (-.009,0,.009):
   for ob,mx,inv in cache:
    l=inv@Vector((xx,y,2));d=(inv.to_3x3()@Vector((0,0,-1))).normalized()
    ok,loc,*_=ob.ray_cast(l,d)
    if ok:highs.append((mx@loc).z)
  return max(highs) if highs else 0
 yr,yf=by[idx]; r=roof(yr);f=roof(yf);crest=max(roof(yr+(yf-yr)*i/30) for i in range(31))
 top=max(r,f,crest)+(.030 if idx==0 else .025 if idx==1 else .029)
 print(ids[idx],'rear roof',r,'front roof',f,'top',top,flush=True)
 anchor('StockLineRear',(0,yr,top));anchor('StockLineFront',(0,yf,top));anchor('StockLineUp',(0,yr,top+.04))
 def cuboid(name,xc,yc,zc,w,d,h,material,bevel):
  vs=[(xc+sx*w/2,yc+sy*d/2,zc+sz*h/2) for sx,sy,sz in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
  return mesh(name,vs,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],material,bevel)
 if idx<2:
  blend=ROOT/'ArtSource'/(['ARC-01 Viewmodel.blend','ARC-02 Termination Viewmodel.blend'][idx])
  names=(['Front Sight','Sight Emitter'] if idx==0 else ['Front Sight Alloy','Sight Insert Cyan'])+['Left sight ear','Right sight ear','Sight base']
  with bpy.data.libraries.load(str(blend),link=False) as (src,res):res.objects=names
  original=res.objects
  for which,os in [('Front',original[:2]),('Rear',original[2:])]:
   pts=[(ob.matrix_world@v.co) for ob in os for v in ob.data.vertices];low=min(v.z for v in pts); hi=max(v.z for v in pts); center=(min(v.y for v in pts)+max(v.y for v in pts))/2
   dy=yf if which=='Front' else yr; ground=f if which=='Front' else r
   # Artist's cast crown and rear ears: rebase their vertices to the shipping receiver, keep silhouette.
   zscale=1. if which=='Front' else .94; sz=(top-ground)*zscale/(hi-low); sz=min(sz,1.35)
   for j,ob in enumerate(os):
    points=[ob.matrix_world@v.co for v in ob.data.vertices]
    verts=[(-v.x*(.72 if which=='Rear' else .76),dy-(v.y-center)*.80,top-(hi-v.z)*sz) for v in points]
    material=hot if which=='Front' and j==1 else edge if which=='Rear' and j!=2 else shell
    mesh('Stock-'+which+'-'+ob.name,verts,[tuple(p.vertices) for p in ob.data.polygons],material)
   # A foot joins the source geometry to the actual rail rather than allowing a floating assembly.
   base=top-(hi-low)*sz
   if base>ground+.001: cuboid('Stock-'+which+'-Foot',0,dy,(ground+base)/2,.027 if which=='Front' else .047,.033,base-ground+.003,shell,.002)
  # A visible glint on the tip, not a dot on the screen. The aperture has no glass.
  cuboid('Stock-Signal-Front',0,yf+.013,top-.004,.007,.006,.007,hot,.0009)
 else:
  # Original DEADLINE receiver-specific die-cut sight: two angled graphite facets separated by an open notch.
  def wedge(name,x,y,base,h,w,d,mat,lean):
   poly=[(-.5,0),(.5,0),(.37, .82),(.16,1),(-.21,1),(-.40,.75)]
   vs=[(x+u*w+lean*v,y+side*d*.5,base+v*h) for side in (-1,1) for u,v in poly];n=len(poly)
   return mesh(name,vs,[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)],mat,.0013)
  cuboid('Stock-Rear-Bridge',0,yr,r+.006,.085,.043,.015,shell,.003)
  for sign in (-1,1):wedge('Stock-Rear-Facet-'+str(sign),sign*.030,yr,r+.008,top-r-.008,.025,.038,edge,sign*.001)
  cuboid('Stock-Front-Riser',0,yf,f+.006,.031,.047,.016,shell,.003)
  wedge('Stock-Front-SplitFin',0,yf,f+.011,top-f-.011,.021,.036,edge,0)
  cuboid('Stock-Signal-Front',0,yf+.019,top-.0034,.009,.005,.0064,hot,.001)
 target=dest/'Assets/Resources/Stock Sights';target.mkdir(parents=True,exist_ok=True)
 art=dest/'ArtSource/Stock Sights';art.mkdir(parents=True,exist_ok=True)
 for ob in list(sc.objects):
  if ob not in made:bpy.data.objects.remove(ob,do_unlink=True)
 bpy.ops.object.select_all(action='SELECT');bpy.context.preferences.filepaths.save_version=0
 bpy.ops.wm.save_as_mainfile(filepath=str(art/(ids[idx]+' Stock.blend')),compress=True)
 bpy.ops.export_scene.fbx(filepath=str(target/(ids[idx]+'.fbx')),use_selection=True,object_types={'EMPTY','MESH'},bake_anim=False,apply_unit_scale=True,axis_forward='-Z',axis_up='Y',add_leaf_bones=False)


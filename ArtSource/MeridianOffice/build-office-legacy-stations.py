from pathlib import Path
src=(Path(__file__).parent/'build-office-kit.py').read_text(encoding='utf-8-sig')
exec(compile(src[:src.index('# Wall face looks towards')],str(Path(__file__).parent/'build-office-kit.py'),'exec'))
# Keep the stock SRGB / SurfaceID ABI. Blender 4.x may invalidate a saved RNA layer handle
# when allocating its vertex color layer; resolve both by name for repeatable round-trips.
def end():
 me=bpy.data.meshes.new(current);me.from_pydata(V,[],F);me.materials.append(mat);me.update()
 me.uv_layers.new(name='SurfaceID')
 me.color_attributes.new(name='Finish',type='BYTE_COLOR',domain='CORNER')
 uv=me.uv_layers['SurfaceID'];c=me.color_attributes['Finish']
 for face,k,attribute in zip(me.polygons,K,A):
  for j,i in enumerate(face.loop_indices):
   t,x=attribute[j] if attribute else (.5,0)
   uv.data[i].uv=((k+.5+x*.34)/32,t);c.data[i].color=col(pal[k])
 o=bpy.data.objects.new(current,me);bpy.context.collection.objects.link(o);parts[current]=o

def strip(x,y,z,w,channel=13):
 box(x,y,z,w,.012,.014,channel)

def panel(x,y,z,w,h,body,face,sign=-1):
 chamfer(x,y,z,w,h,.025,body,.028)
 if sign<0:
  chamfer(x,y,z-.012,w-.043,h-.044,.014,face,.014)
 else:
  chamfer(x,y,z+.012,w-.043,h-.044,.014,face,.014)

def vents(xx,yy,zz,w,h,count,sign=1):
 for j in range(count):
  y=yy-h/2+h*(j+.5)/count
  box(xx,y,zz,w,.012,.011,2)
  strip(xx,y+.008,zz+sign*.003,w-.018,4)

def station_body(w,h,d,lid):
 box(0,.039,0,w,.078,d,2)
 # Main flush metal body matches physical old outer planes; only corner bevels are
 # within 30mm, so no apparently empty under-desk occlusion.
 top=h-lid
 chamfer(0,(top+.061)*.5,0,w-.017,top-.061,d-.055,5,.027)

# Authored widths repeat the three real fixed source fixture depths exactly.
start('MeridianCredentialGate')
w,h,d=1.72,1.0,.62
station_body(w,h,d,.237)
chamfer(0,.875,0,w,.245,d,13,.057)
for sign in (-1,1):
 z=sign*(d*.5-.025)
 panel(0,.404,z,1.50,.50,1,5,sign)
 for j in range(3):strip(-.24,.42-.09*j,z+sign*.009,.787,2)
 for xx in (-.60,.60):box(xx,.51,z+sign*.006,.105,.535,.017,4)
 # embedded reader slot, not a toy scaled computer or a fake bright cue
 panel(.42,.855,z,.44,.144,1,9,sign)
 strip(.40,.870,z+sign*.015,.224,8)
for x in (-.51,.51):
 chamfer(x,.991,-.040,.210,.014,.310,2,.023)
 box(x,.999,-.018,.132,.003,.119,14)
 box(x-.044,.999,.077,.025,.003,.026,8)
end()

start('MeridianScreeningStation')
w,h,d=2.60,1.42,1.15
station_body(w,h,d,.136)
chamfer(0,1.347,0,w,.146,d,13,.031)
chamfer(0,.154,0,w-.006,.121,d-.012,1,.022)
for sign in (-1,1):
 z=sign*(d*.5-.025)
 for x in (-.840,0,.840):
  panel(x,.655,z,.788,.796,4,5,sign)
  chamfer(x,.939,z+sign*.013,.237,.039,.013,16,.010)
  vents(x,.484,z+sign*.013,.443,.245,6,sign)
 panel(.69,1.239,z,.70,.099,1,9,sign)
 strip(.67,1.243,z+sign*.012,.47,8)
# Three datum panels flush into the cast worktop: no floating gear above stock cover.
for x in (-.85,.13,.78):
 box(x,1.423,0,.37,.004,.391,2)
 for j in range(5):box(x,1.426,-.126+j*.041,.282,.002,.013,4)
end()

start('MeridianAuditorDais')
w,h,d=4.60,1.44,3.50
station_body(w,h,d,.104)
chamfer(0,1.381,0,w,.114,d,13,.035)
chamfer(0,.118,0,w-.006,.178,d-.012,1,.026)
for sign in (-1,1):
 z=sign*(d*.5-.016)
 for j in range(4):
  x=(j-1.5)*1.107
  panel(x,.681,z,1.025,.829,1,5,sign)
  vents(x,.562,z+sign*.012,.727,.307,7,sign)
  if j in (0,3):box(x,.965,z+sign*.007,.124,.045,.009,14)
 for j in range(3):
  box(sign*(w*.5-.012),.651,(j-1)*1.08,.020,.704,1.017,4)
 # flat datum rails / retain unobstructed Auditor play area above existing top
 box(sign*2.186,1.439,0,.048,.002,3.278,1)
for z in (-1.634,1.634):box(0,1.439,z,4.412,.002,.049,1)
end()

# The remaining legacy covers are structural enclosures, not distorted tables. These
# assemblies never carry accessories. Runtime dimensions are explicit from the prefab;
# scale only the blank casings/spans, while face/cover details below retain fixed dimensions.
start('MeridianLegacyCaseShell')
chamfer(0,0,0,1,1,1,5,.012)
end()
start('MeridianLegacyCaseCap')
chamfer(0,0,0,1,.063,1,13,.019)
end()
start('MeridianLegacyCasePanel')
panel(0,0,0,.724,.405,1,4)
strip(0,-.045,-.023,.431,2)
strip(0,.004,-.023,.431,2)
strip(0,.053,-.023,.431,2)
chamfer(.204,.135,-.025,.170,.042,.007,16,.009)
end()

data={}
for key,o in parts.items():
 me=o.data;me.calc_loop_triangles()
 vv=[tuple(v.co) for v in me.vertices]
 mins=[min(v[i] for v in vv) for i in [0,2,1]]
 maxs=[max(v[i] for v in vv) for i in [0,2,1]]
 assert len(me.materials)==1 and me.uv_layers['SurfaceID'] and me.color_attributes['Finish']
 data[key]=dict(min=[mins[0],mins[1],-maxs[2]],max=[maxs[0],maxs[1],-mins[2]],tris=len(me.loop_triangles))
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianLegacyStations.fbx'),use_selection=False,object_types={'MESH'},
 use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',
 use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
for i,(k,o) in enumerate(parts.items()):
 o.location=((i%3)*6.25,(i//3)*4.5,0);o.asset_mark();o.asset_data.description='MERIDIAN physical-fit office station / '+k
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianLegacyStations.blend'))
(Q/'legacy-station-source-bounds.json').write_text(json.dumps(data,indent=2))
print('MERIDIAN_LEGACY_STATION_MESHES',len(data))

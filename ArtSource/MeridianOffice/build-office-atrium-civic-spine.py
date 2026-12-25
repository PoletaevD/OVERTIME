from pathlib import Path
here=Path(__file__).resolve().parent
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
# On Blender 4.x, the palette attribute write can invalidate the UV RNA handle.
# Reacquire by name; never change the original office kit file on disk.
kit=base/'build-office-kit.py'
kitSource=kit.read_text(encoding='utf-8-sig')
kitSource=kitSource[:kitSource.index('# Wall face looks towards')]
kitSource=kitSource.replace("c=me.color_attributes.new(name='Finish',type='BYTE_COLOR',domain='CORNER')","c=me.color_attributes.new(name='Finish',type='BYTE_COLOR',domain='CORNER');uv=me.uv_layers['SurfaceID']")
__file__=str(kit)
exec(compile(kitSource,__file__,'exec'))
furn=base/'build-office-furniture.py'
fs=furn.read_text(encoding='utf-8-sig')
__file__=str(furn)
exec(compile(fs[fs.index('pal+=') : fs.index("start('PairedDesks')")],__file__,'exec'))
prog=base/'build-office-programmes.py'
ps=prog.read_text(encoding='utf-8-sig')
__file__=str(prog)
exec(compile(ps[ps.index('# Program-specific') : ps.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# Authored three connected finish pieces, no colliders, FRONT -Z; dimensions are Unity metres.
# Keep the true doors, known upper deck and entire suspended ceilings. Rails lie immediately
# below the EXISTING ceiling surface, get a positive terminal connection, and never cross a fixture.
spine_nodes=[]
def ast(n):spine_nodes.append(n);start(n)
ast("AtriumCeilingSpine")
for side in (-1,1):
 x=side*2.087
 box(x,-.041,-.015,.826,.082,35.970,24)
 box(x+side*.320,-.095,-.015,.135,.099,35.970,2)
 box(x-side*.250,-.087,-.015,.109,.055,35.970,25)
 box(x-side*.300,-.120,-.015,.021,.022,35.970,16)
 box(x+side*.063,-.096,-.015,.366,.022,35.970,20)
 for n in range(8):
  z=-13.6+4.25*n
  box(x,-.114,z,.482,.017,.024,5)
 # Mechanically closed cap at the near start, not a row of dangling strips.
 chamfer(x,-.074,-17.953,.826,.139,.054,25,.022)
 # A softly bright segmented service channel along the side, without an unmotivated area light.
 for z in (-12.7,-5.3,1.9,9.1,14.4):
  box(x-side*.354,-.116,z,.067,.017,1.18,26)
end()
ast("AtriumSpinePortalAtlas")
# Entire facade lies in the existing north end wall, above real frame and lintel.
# Height measured from y=6.22 to the exact roof datum. Connect ceiling channels at x+=2.087.
box(0,1.663,-.020,15.92,3.326,.054,5)
for side in (-1,1):
 box(side*5.96,1.194,-.037,3.94,1.862,.045,25)
 box(side*5.99,.366,-.069,3.87,.112,.037,14)
 box(side*6.66,-.118,-.055,2.38,.882,.042,24)
 box(side*7.755,-.272,-.084,.352,1.93,.041,25)
 box(side*7.654,-.253,-.104,.038,1.89,.025,16)
 box(side*6.955,1.658,-.070,1.73,.147,.024,16)
 for i in range(4):box(side*(5.075+i*.267),1.457,-.079,.054,.906,.022,5)
box(0,1.013,-.064,8.94,1.924,.042,25)
box(0,1.939,-.091,8.95,.088,.023,16)
box(0,.110,-.080,9.42,.082,.026,14)
box(0,.615,-.096,8.48,.526,.025,26)
for side in (-1,1):
 for j in range(4):
  x=side*(2.84+j*.385)
  box(x,1.034,-.088,.355,1.778,.017,25 if j in (0,3) else 5)
  box(x-side*.183,1.024,-.097,.017,1.796,.018,2)
 x=side*2.087
 box(x,2.664,-.073,.826,1.324,.11,24)
 box(x+side*.320,2.659,-.123,.133,1.335,.063,2)
 box(x-side*.250,2.660,-.122,.107,1.331,.059,25)
 box(x-side*.300,2.662,-.139,.021,1.324,.022,16)
 box(x+side*.064,2.661,-.131,.366,1.338,.030,20)
 # End boxes visibly attach to the same ceiling lines instead of overhanging the gallery.
 box(x,1.914,-.071,.81,.162,.116,14)
end()
ast("AtriumQuietServiceReveal")
# Upper bay hangs only on a real opaque perimeter. Original 4m frontage, not a new break/opening.
box(0,1.45,-.045,3.63,2.90,.080,5)
box(0,.084,-.093,3.72,.131,.045,14)
box(0,2.828,-.088,3.68,.112,.053,16)
for k in range(6):
 x=(k-2.5)*.531
 box(x,1.46,-.104,.506,2.56,.024,25 if k in (0,5) else 20)
 box(x+.250,1.46,-.116,.016,2.56,.017,5)
box(0,.816,-.126,2.957,.079,.025,16)
box(.89,.516,-.138,.56,.151,.021,13)
end()
assert len(parts)==len(spine_nodes)==3
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianAtriumCivicSpine.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%4)*5.5,(i//4)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN Operations Atrium continuous fitted architecture / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianAtriumCivicSpine.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

from pathlib import Path
here=Path(__file__).resolve().parent
Q=here
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
original=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(original[:original.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# Front = -Z. The actual existing body is 3.030 x 2.110 x .750 including shell,
# and the visual reveal never crosses this. Depth is machined into the pressed doors,
# not a second mesh laid over a closed cupboard. Structural cover remains stock opaque.
start('MeridianStaffVentLockers')
mass(0,1.055,.029,3.03,2.11,.692,5,.029)
chamfer(0,2.078,0,3.03,.064,.75,24,.024)
chamfer(0,.068,.008,3.03,.136,.734,2,.022)
box(0,1.998,-.352,2.932,.110,.041,13)
box(0,2.035,-.372,2.932,.021,.005,16)
for xx in (-1.481,1.481):
    box(xx,1.074,-.346,.050,1.842,.057,16)
# 3D shallow pressed doors with genuinely open ventilation cuts against the old sealed body.
def front(x0,x1,y0,y1,z,k):
    poly([(x0,y0,z),(x0,y1,z),(x1,y1,z),(x1,y0,z)],k)
def niche(bx,by,hole,reference,finish=16):
    x0,x1,y0,y1=hole
    # Inset chamfer -> dark carefully backed recess. Entire opening is above the toe.
    flat=-.373;deep=-.346;dx=.007;dy=.005
    A=[(x0,y0,flat),(x0,y1,flat),(x1,y1,flat),(x1,y0,flat)]
    B=[(x0+dx,y0+dy,deep),(x0+dx,y1-dy,deep),(x1-dx,y1-dy,deep),(x1-dx,y0+dy,deep)]
    for j in range(4):poly([A[j],B[j],B[(j+1)%4],A[(j+1)%4]],finish if j in (0,1) else 5)
    poly(B,2)
    if reference=="grip":
      # Small hand pull recessed into the pocket edge; no handle projects past door.
      lx=.013
      box(x0+lx,(y0+y1)*.5,-.3585,.018,y1-y0-.036,.016,24)
    else:
      front(x0+.013,x1-.013,y0+.006,y0+.014,-.360,17)
def door(cx,lo,hi,with_vents,k,j,w=.469):
    x0=cx-w*.5;x1=cx+w*.5
    cuts=[]
    if with_vents:
      for i in range(3):
        y=hi-.170-i*.057
        cuts.append((cx-.148,cx+.148,y-.020,y+.020,"vent"))
    y=lo+(hi-lo)*(.52 if hi-lo>1.3 else .46)
    cuts.append((cx+.102,cx+.191,y-.104,y+.075,"grip"))
    ys=sorted({lo,hi,*[v for c in cuts for v in c[2:4]]})
    for a,b in zip(ys,ys[1:]):
      spans=sorted((c[0],c[1]) for c in cuts if c[2]<(a+b)*.5<c[3])
      u=x0
      for l,r in spans:
        if l>u:front(u,l,a,b,-.373,k)
        u=r
      if x1>u:front(u,x1,a,b,-.373,k)
    for c in cuts:niche(cx,lo,c[:4],c[-1])
    # Small matte employee ID, not responsive, no content panel.
    if hi-lo>1.25 or hi>1.8:
      ly=hi-.429 if with_vents else hi-.121
      box(cx-.076,ly,-.3731,.118,.053,.003,1)
      front(cx-.121,cx-.034,ly-.013,ly+.013,-.3749,26)
      if j%2==0:front(cx-.119,cx-.099,ly-.010,ly+.009,-.375,16)
    # Door outside thickness line, shallow and within the face of the frame.
    for sx in (-1,1):
      edge=cx+sx*w*.5
      poly([(edge,lo,-.373),(edge,lo,-.324),(edge,hi,-.324),(edge,hi,-.373)],5 if sx<0 else 16)
for j in range(6):
    x=-1.2275+j*.491
    if j in (0,5):
      # Split accessories/common issue slots at the end of one family; not another wardrobe style.
      door(x,.156,.737,False,24,j);door(x,.756,1.919,True,25,j)
    else:
      door(x,.156,1.919,True,25 if j in (1,3) else 13,j)
# End caps are shallow folded return with rack index slash, not a second interactable door.
for side in (-1,1):
    xx=side*1.501
    box(xx,1.774,.011,.024,.154,.453,24)
    box(side*1.514,1.774,-.039,.002,.081,.204,16)
    for zz in (-.244,.236):
      box(side*1.5145,1.782,zz,.0001,.027,.027,13)
end()
bpy.context.preferences.filepaths.save_version=0
o=parts['MeridianStaffVentLockers'];me=o.data;me.calc_loop_triangles()
coords=[v.co for v in me.vertices]
mn=[round(min(p[i] for p in coords),6) for i in range(3)]
mx=[round(max(p[i] for p in coords),6) for i in range(3)]
assert mn==[-1.515,-.375,0.] and mx==[1.515,.375,2.11],(mn,mx)
assert len(me.loop_triangles)<1250
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianStaffVentLockers.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
o.asset_mark();o.asset_data.description='MERIDIAN staff lockers with shallow pressed vents and recessed manual pulls. No interaction.';o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianStaffVentLockers.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps({o.name:{'verts':len(coords),'min':mn,'max':mx}},indent=2))
print('MODELS',len(parts),'triangles',len(me.loop_triangles))

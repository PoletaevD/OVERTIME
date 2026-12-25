from pathlib import Path
here=Path(__file__).resolve().parent
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
original=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(original[:original.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
# Document Vault: sealed record cassettes in the exact existing PersonnelFile
# boxes, not an interactable door or another open ammo/office rack.
vault_nodes=[]
def vr(n):vault_nodes.append(n);start(n)
def vp(x,y,z,w,h,m):
    chamfer(x,y,z,w,h,.027,m,.016)
def lock_box(x,y,z,side,hi):
    vp(x,y,z,.218,.153,2)
    box(x,y,z+side*.022,.173,.108,.023,16)
    box(x-.026,y+.014,z+side*.039,.048,.045,.010,13 if hi else 16)
    box(x+.051,y-.017,z+side*.041,.031,.019,.010,10 if hi else 5)
def unit(name,transfer):
    vr(name)
    for i,x in enumerate((-.87,0,.87)):
        # Exactly the existing three connected files plus existing thin top.
        chamfer(x,1.045,0,.84,2.08,.72,5,.052)
        for side in (-1,1):
            z=side*.366
            vp(x,1.061,z,.794,1.958,4 if i==1 else 2)
            for k in range(4):
                y=.367+k*.418
                vp(x,y,z+side*.015,.702,.374,16 if i==1 else 5)
                vp(x,y-.064,z+side*.031,.659,.201,4 if i==1 else 2)
                box(x-.137,y+.059,z+side*.059,.247,.040,.051,16)
                box(x-.139,y+.060,z+side*.087,.157,.010,.008,2)
                box(x+.165,y+.046,z+side*.054,.147,.036,.012,13 if k in (0,3) else 16)
                if i==1 or (i==2 and k%2==0):
                    lock_box(x+.225,y-.09,z+side*.050,side,k==3)
            for sx in (-1,1):
                box(x+sx*.387,1.054,z+side*.025,.036,1.928,.036,16)
            for xx in (-.287,.284):
                box(x+xx,1.909,z+side*.037,.082,.038,.052,5)
    chamfer(0,2.106,0,2.640,.065,.75,16,.049)
    for side in (-1,1):
        z=.381*side
        vp(0,1.998,z,2.471,.130,2)
        box(0,1.995,z+side*.024,2.171,.030,.025,16)
        if transfer:
            for x in (-.968,.968):
                box(x,1.994,z+side*.040,.129,.041,.013,10)
            vp(0,1.988,z+side*.046,1.103,.106,4)
        else:
            for i in range(11):
                x=(i-5)*.136
                box(x,1.997,z+side*.040,.060,.038,.015,13 if i in (0,5,10) else 16)
    end()
unit('VaultSealedSecurityFiles',True)
unit('VaultCustodyRack',False)
assert len(parts)==len(vault_nodes)==2
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianDocumentVault.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%4)*5.5,(i//4)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN scoped dedicated industrial furnishings / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianDocumentVault.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

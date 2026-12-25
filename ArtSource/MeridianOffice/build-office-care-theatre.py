from pathlib import Path
here=Path(__file__).resolve().parent
base=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
src=(base/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(base/'build-office-programmes.py')
exec(compile(src[:src.index("start('PersonnelFile')")],__file__,'exec'))
Q=here

# Two practical public-facing service functions. Hero modules replace the old
# fixture in its own occupied cell; every group is a real one-submesh mesh.
care_theatre=[]
def mt_begin(n):care_theatre.append(n);start(n)
def mt_plate(x,y,z,w,h,m):
    chamfer(x,y,z,w,h,.018,m,.009)
def mt_display(x,y,z,w,h):
    chamfer(x,y,z,w,h,.121,2,.042)
    mt_plate(x,y,z-.064,w-.116,h-.084,5)
    mt_plate(x,y,z-.078,w-.190,h-.138,4)

mt_begin('TheatrePresentationBay')
chamfer(0,.044,-.026,3.271,.085,1.173,2,.107)
chamfer(0,.493,-.026,3.217,.813,1.022,14,.061)
chamfer(0,.937,-.026,3.285,.092,1.151,23,.053)
for x in (-1.005,0,1.005):
    box(x,.502,-.55,.954,.632,.026,5)
    box(x,.614,-.565,.211,.024,.021,16)
    box(x,.313,-.572,.745,.017,.013,14)
for side in (-1,1):
    x=side*1.436
    chamfer(x,1.984,.320,.288,2.019,.318,14,.055)
    box(x,2.0,.141,.205,1.862,.027,25)
    for i in range(8):
        box(x,1.275+i*.171,.122,.138,.016,.010,2)
    box(x,2.097,.114,.072,.191,.011,4)
chamfer(0,2.327,.300,2.839,1.391,.137,2,.041)
mt_plate(0,2.325,.226,2.733,1.282,26)
# Viewport presentation screen: neutral matte, no offensive/emissive effects.
mt_plate(0,2.757,.214,2.617,.247,13)
mt_plate(-.823,2.331,.214,.847,.430,9)
mt_plate(.518,2.486,.214,1.057,.042,14)
for i,w in enumerate((.992,.792,.932,.54,.694)):
    mt_plate(.024+w*.5,2.399-i*.076,.214,w,.021,15 if i else 5)
for i in range(6):
    mt_plate(-1.155+i*.134,2.095,.211,.085,.044+.019*(i%3),16)
for x in (-.95,0,.95):box(x,2.973,.199,.602,.025,.018,18)
chamfer(0,3.027,.301,3.057,.133,.261,14,.035)
end()

mt_begin('TheatreWorkSeat')
# Steel aisle seats aligned to the historic room's rigid stepped base members.
for cx in (-.94,0,.94):
    chamfer(cx,.460,.330,.720,.120,.580,24,.055)
    chamfer(cx,.793,.570,.705,.450,.083,23,.028)
    chamfer(cx,.789,.517,.637,.385,.066,24,.031)
    chamfer(cx,.713,-.388,.841,.067,.412,14,.040)
    for off in (-.346,.346):
        rod((cx+off,.305,.114),(cx+off,.670,.126),.031,16,6)
        rod((cx+off,.654,.119),(cx+off,.646,.526),.029,16,6)
    box(cx,.744,-.445,.332,.016,.102,20)
for side in (-1,1):
    box(side*1.0,.342,-.011,.078,.630,.856,5)
box(0,.308,.300,2.694,.072,.336,5)
end()

mt_begin('ClinicExamSeat')
chamfer(0,.669,0,2.387,.224,.888,25,.100)
chamfer(-.285,.792,.012,1.590,.135,.814,26,.093)
chamfer(.875,.829,0,.577,.183,.828,26,.087)
for x in (-.879,.880):
    chamfer(x,.310,0,.128,.586,.620,16,.059)
    box(x,.044,0,.083,.073,.572,5)
chamfer(-.105,.516,0,1.963,.067,.761,5,.057)
for x in (-.897,.899):
    rod((x,.710,-.380),(x,.819,-.444),.023,16,8)
    rod((x,.810,-.436),(x+.189,.810,-.433),.024,16,8)
for i in range(5):box(-.758+i*.313,.724,-.429,.019,.046,.017,14)
mt_plate(-.492,.818,-.423,.339,.078,13)
end()

mt_begin('ClinicRecoverySeat')
chamfer(0,.667,0,2.390,.225,.889,16,.107)
chamfer(-.169,.793,-.005,1.903,.138,.819,13,.092)
chamfer(.870,.837,0,.589,.182,.842,26,.089)
for x in (-.884,.887):
    chamfer(x,.310,0,.126,.582,.618,16,.035)
    box(x,.044,0,.078,.076,.577,5)
chamfer(-.101,.512,0,1.959,.071,.767,5,.054)
for side in (-1,1):
    rod((-.938,.728,side*.389),(-.938,.932,side*.389),.022,16,8)
    rod((-.938,.930,side*.389),(.462,.930,side*.389),.021,16,8)
    rod((.462,.930,side*.389),(.462,.800,side*.389),.019,16,8)
for x in (-.629,.039):box(x,.656,-.452,.271,.075,.015,25)
end()

mt_begin('ClinicIntakeStation')
chamfer(0,.563,0,2.518,1.120,1.049,25,.097)
chamfer(0,1.140,-.007,2.562,.075,1.071,26,.063)
box(0,.081,.017,2.311,.121,.916,5)
for x in (-.765,0.,.765):
    chamfer(x,.678,-.527,.644,.398,.039,4,.023)
    box(x,.752,-.554,.261,.029,.022,16)
    box(x,.596,-.557,.294,.063,.015,20)
for x in (-1.088,1.088):
    box(x,.221,-.533,.202,.089,.015,14)
    box(x,.225,-.541,.041,.013,.008,18)
mt_display(.812,1.359,.151,.647,.482)
for j,w in enumerate((.391,.325,.431)):mt_plate(.814,1.458-j*.091,.058,w,.036,16 if j%2 else 13)
chamfer(-.552,1.208,-.139,.769,.071,.425,5,.034)
for x in (-.938,-.689,-.420):box(x,1.253,-.126,.081,.051,.172,26)
end()


mt_begin('ClinicPrivacyScreen')
chamfer(0,.900,0,2.788,1.799,.617,25,.069)
chamfer(0,.066,.002,2.712,.110,.589,5,.059)
chamfer(0,1.763,.017,2.735,.081,.590,16,.026)
for x in (-1.30,1.30):
    chamfer(x,.919,-.275,.114,1.663,.073,16,.029)
for side in (-1,1):
    mt_plate(0,.575,side*.312,2.477,.892,4)
    for x in (-.98,-.53,.61,1.03):box(x,.561,side*.330,.049,.838,.013,25)
# Pleated privacy cloth visibly sits in front of the solid exam partition.
# This is not a cloth-only bullet barrier and does not change provided cover.
for n in range(13):
    x=-1.108+n*.103
    d=.017+(.022 if n%2 else .009)
    bot=1.023+math.sin(n*.755)*.018
    box(x,(bot+1.692)*.5,-.333-d,.104,1.692-bot,.027+d,26 if n%3==0 else 13)
rod((-1.193,1.708,-.385),(.270,1.708,-.385),.022,16,9)
for i in range(6):
    x=-1.079+i*.208;rod((x,1.723,-.383),(x,1.667,-.416),.018,16,7)
for x in (.484,.990):box(x,1.470,-.337,.303,.17,.022,5)
for x in (.485,.984):box(x,1.492,-.353,.197,.052,.011,20)
end()

mt_begin('ClinicDutyBoard')
chamfer(0,.593,0,2.331,1.184,.114,14,.077)
chamfer(0,.602,-.057,2.197,1.051,.023,26,.046)
box(0,1.018,-.073,2.023,.170,.016,5)
for x in (-.653,.004,.660):
    box(x,.642,-.073,.589,.382,.015,13)
    for i,w in enumerate((.428,.335,.411)):box(x-.080,.721-i*.075,-.084,w,.018,.012,20 if i else 16)
for x in (-.874,-.261,.323,.876):box(x,.315,-.074,.304,.065,.016,16)
for x in (-1.056,1.056):box(x,1.027,-.091,.056,.046,.010,18)
end()

assert len(parts)==len(care_theatre)==7
bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianCareTheatre.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%5)*5.5,(i//5)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN care and training room fixtures / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianCareTheatre.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

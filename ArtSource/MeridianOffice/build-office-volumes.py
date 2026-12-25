from pathlib import Path
here=Path(__file__).parent
basedir=here if (here/'build-office-programmes.py').exists() else Path('D:/UnityProjects/OVERTIME/ArtSource/MeridianOffice')
src=(basedir/'build-office-programmes.py').read_text(encoding='utf-8-sig')
__file__=str(basedir/'build-office-programmes.py')
exec(compile(src[:src.index("start('PersonnelFile')")],__file__,'exec'))
Q=here
WARM,METAL,DARK,STONE,VINYL,WOOD,WHITE=18,16,5,25,24,23,26
# These are metre-scale drop-in forms. All lower elevations are physical enclosure faces
# or high-clearance baffles. Small accessories do not acquire a guess-box collider.
def soffit(name,finish=0,w=3.40,d=2.82,thick=.30):
    start(name)
    chamfer(0,0,0,w,thick,d,finish,.11)
    chamfer(0,-thick/2,0,w-.05,.067,d-.05,DARK,.08)
def underside(x,z,w,d,m=WARM):
    chamfer(x,-.219,z,w+.10,.049,d+.10,DARK,.045)
    chamfer(x,-.247,z,w,.021,d,m,.027)
def louver(x,z,w,d,n=7,m=WARM):
    underside(x,z,w,d,m)
    for i in range(n):
        xx=x+(i-(n-1)/2)*w/n
        box(xx,-.260,z,.010,.02,d-.018,METAL)
def fascia(d,y,w,col=METAL):
    for s in (-1,1):
        box(0,y,s*d/2,w,.021,.022,col)

soffit('WorkBaffle',0,3.54,2.77,.28)
for z in (-.90,.90):louver(0,z,2.64,.35,17)
fascia(2.77,.041,3.35);end()
soffit('CanteenHood',25,3.72,2.76,.46)
fascia(2.76,.008,3.51);fascia(2.76,-.034,3.51,DARK)
louver(0,.66,3.42,.84,19)
for x in (-1.13,0,1.13):
    cylinder(x,-.241,-.79,.141,.032,DARK,16);cylinder(x,-.262,-.79,.117,.020,WARM,16)
for s in (-1,1):
    for i in range(13):box(-1.35+i*.219,.103,s*1.387,.131,.035,.017,DARK)
end()
soffit('ClinicalRaft',26,3.39,3.07,.23)
for x in (-1.13,0,1.13):louver(x,0,.68,1.88,5,6)
for s in (-1,1):box(s*1.62,-.095,0,.054,.045,2.87,16)
end()
soffit('RecordsLintel',14,3.70,2.27,.33)
louver(0,-.55,3.07,.51,17)
for z in (-1.13,1.13):
    box(0,-.031,z*.99,3.59,.135,.041,WOOD)
    for i in range(6):box(-1.34+.536*i,-.028,z, .365,.024,.021,DARK)
end()
soffit('BoardCoffer',25,3.52,2.95,.28)
louver(0,0,1.43,1.56,13)
for x in (-1.37,1.37):
    underside(x,0,.101,1.86)
    for z in (-.97,.97):cylinder(x,-.241,z,.096,.030,WARM,14)
for s in (-1,1):box(0,-.219,s*1.25,3.14,.073,.22,14)
end()
soffit('OperationsGrid',4,3.61,2.32,.37)
for s in (-1,1):
    roofz=.72*s
    louver(0,roofz,2.92,.427,17,6)
    box(0,.064,1.17*s,3.49,.045,.02,16)
for i in range(7):
    box((i-3)*.455,-.215,0,.22,.018,.48,1)
end()
soffit('TheatreHeader',14,3.66,2.84,.49)
fascia(2.84,-.023,3.49,WOOD)
for x in (-1.34,-.67,0,.67,1.34):
    cylinder(x,-.264,-1.02,.16,.052,DARK,18);cylinder(x,-.299,-1.02,.112,.028,WARM,18)
for z in (-.48,.0,.48,.96):box(0,-.274,z,3.45,.077,.081,WOOD)
end()
start('GroveTrellis')
for x in (-1.59,1.59):
    chamfer(x,0,0,.19,.25,3.37,14,.034)
    chamfer(x,-.151,0,.071,.037,2.95,WARM,.027)
for z in (-1.54,1.54):
    chamfer(0,0,z,3.25,.25,.19,14,.050)
for z in (-1.20,-.77,-.34,.09,.52,.95,1.38):box(0,-.076,z,3.09,.111,.075,WOOD)
for x in (-1.20,1.20):
    for z in (-1.30,1.30):cylinder(x,-.145,z,.106,.037,WARM,16)
end()
start('ExhibitRing')
for side in (-1,1):
    chamfer(0,0,side*1.35,3.46,.31,.415,STONE,.111)
    chamfer(side*1.46,0,0,.415,.31,2.52,STONE,.110)
    chamfer(0,-.178,side*1.35,2.38,.043,.22,WARM,.025)
    chamfer(side*1.46,-.178,0,.22,.043,1.79,WARM,.025)
    for z in (-1.19,1.19):cylinder(side*1.34,-.177,z,.106,.034,WARM,16)
    box(0,.035,side*1.562,3.19,.031,.026,WOOD)
end()
soffit('UtilityRaceway',14,3.70,2.95,.34)
for s in (-1,1):
    box(0,-.224,s*1.30,3.60,.14,.12,16);louver(.175,s*.86,2.15,.36,9,6)
    for x in (-1.24,1.24): box(x,-.269,s*1.29,.19,.021,.15,WARM)
end()
start('AcousticFin');chamfer(0,.5,0,.26,1,.43,14,.034)
for sx in (-1,1):box(sx*.132,.538,0,.022,.921,.350,WOOD)
for y in (.16,.67,.91):box(0,y,-.217,.171,.035,.011,METAL)
end()
start('OfficeStanchion');chamfer(0,.5,0,.30,1,.38,STONE,.023)
for z in (-.194,.194):
    for y in (.21,.28):box(0,y,z,.292,.034,.014,DARK)
for y in (.04,.96):box(0,y,0,.31,.043,.388,METAL)
end()
start('CeilingHangers')
# A structural pair, not a forest of four repetitive steel strings.
for x in (-1.12,1.12):
    box(x,.5,0,.063,1,.072,5)
    box(x,.016,0,.147,.033,.143,16);box(x,.968,0,.25,.064,.186,14)
end()
start('ReadingLampPair')
for x in (-.43,.43):
    cylinder(x,.023,0,.173,.043,METAL,18);rod((x,0,0),(x,.42,.02),.023,DARK)
    chamfer(x,.448,-.07,.38,.112,.25,WOOD,.053);box(x,.384,-.07,.309,.026,.188,WARM)
end()
start('CoffeePlaceSettings')
for i in (-1,0,1):
    x=i*.52;z=.14*(i%2);cylinder(x,.015,z,.156,.016,WHITE,20)
    cylinder(x+.04,.072,z-.026,.078,.099,26,16)
    box(x-.167,.013,z+.072,.034,.01,.183,METAL)
    box(x+.142,.012,z+.046,.067,.012,.131,VINYL)
end()
start('ArchiveIndexInstrument')
chamfer(0,.161,0,1.36,.31,.78,DARK,.053)
chamfer(0,.294,0,1.30,.062,.76,WOOD,.04)
for x in (-.42,.02,.46):
    box(x,.323,.124,.34,.033,.30,16)
    for j in range(5):box(x-.109+.052*j,.353,.128,.027,.014,.219,(20 if j%3==0 else 13))
rod((.45,.34,-.18),(.45,.58,-.18),.022,METAL);box(.45,.573,-.18,.261,.063,.17,WARM)
end()
start('LaboratoryMetrology')
for s in (-1,1):
    x=s*.48;chamfer(x,.069,0,.66,.129,.72,26,.046)
    rod((x-.19,.11,.16),(x-.19,.86,.16),.037,METAL,12)
    rod((x-.19,.855,.16),(x+.18,.855,-.20),.034,DARK,12)
    chamfer(x+.10,.693,-.18,.32,.294,.29,4,.038)
    cylinder(x+.1,.51,-.18,.084,.093,16,16);cylinder(x+.10,.47,-.18,.05,.082,DARK,12)
    box(x+.105,.767,-.337,.203,.125,.02,9)
    box(x+.098,.774,-.351,.15,.057,.006,8)
    box(x+.02,.158,-.21,.29,.041,.33,1);cylinder(x+.03,.184,-.21,.095,.019,WARM,18)
end()
start('PrototypeSolderRig')
for x in (-.53,.39):
    chamfer(x,.067,0,.61,.12,.65,WOOD,.042)
    rod((x-.243,.10,.23),(x-.243,.69,.19),.019,16)
    rod((x-.243,.66,.19),(x+.22,.72,-.03),.023,16)
    box(x+.162,.706,-.045,.23,.069,.17,4);box(x+.162,.663,-.045,.186,.018,.12,WARM)
    box(x+.088,.135,-.12,.314,.03,.254,13)
    for j in range(4):box(x+.009+j*.046,.16,-.15,.026,.026,.09,1)
end()
start('TrainingProjection')
# face is -Z; projector screen has black lateral baffles, warm framed faux display
chamfer(0,1.16,.0,2.76,1.54,.17,14,.059)
chamfer(0,1.16,-.091,2.62,1.40,.029,1,.03)
chamfer(0,1.16,-.112,2.47,1.28,.012,26,.025)
for z in (-1,1):
    rod((z*1.20,.04,.06),(z*1.20,.52,.06),.039,1);box(z*1.20,.022,.074,.25,.043,.31,5)
for i in range(5):
    box(-.13,.91+.13*i,-.123,1.21-.083*((i+2)%3),.027,.007,13)
box(-.71,1.47,-.125,.61,.106,.007,16)
end()
start('ArchiveRollingLadder')
for s in (-1,1):
    rod((s*.24,.09,-.322),(s*.24,1.83,.12),.026,16,10)
    cylinder(s*.24,.044,-.32,.053,.041,DARK,12)
for i in range(7):box(0,.23+i*.226,-.297+i*.054,.49,.032,.069,23)
end()
start('AtriumRaisedHorticulture')
# not a second fake planter shell: tiered foliage visual wholly inside existing stone group
for j in range(8):
    a=j*2.39;rad=.29+.13*(j%3);x=math.cos(a)*rad;z=math.sin(a)*rad
    y=.37+.102*(j%4);pot(x,y,z)
for side in (-1,1):
    rod((side*.22,0,-.09),(side*.37,1.00,.04),.028,23,8)
    for q in range(5):
        a=q*1.16+side;direction=Vector((math.cos(a),0,math.sin(a)))
        ortho=Vector((-direction.z,0,direction.x))
        r=Vector((side*.36,.92,-.03));tip=r+direction*(.32+.068*(q%3))+Vector((0,.24+.035*q,0))
        mid=r*.52+tip*.48+Vector((0,.092,0))
        vertices=[r,mid+ortho*.107,tip,mid-ortho*.107]
        poly(vertices,11 if q%2 else 10);poly(vertices[::-1],12)
end()
start('SoftWallAcoustic')
for i in range(12):
    x=-1.42+.258*i
    chamfer(x,.945,0,.111,1.87,.094,WOOD if i%4==0 else 14,.024)
for y in (.11,1.79):box(0,y,.003,3.00,.053,.120,16)
end()
start('ServiceJunction')
chamfer(0,.28,0,.99,.56,.27,14,.043)
chamfer(0,.296,-.156,.88,.422,.045,4,.029)
for i in range(7):box(-.3+i*.10,.285,-.177,.049,.10,.011,13 if i%2 else 16)
for x in (-.26,.25):box(x,.140,-.180,.22,.044,.013,WARM)
end()

start('IslandCounterJoint')
chamfer(0,.499,0,1.00,.998,1.00,13,.045)
for s in (-1,1):
    for y in (.16,.233):box(0,y,s*.501,.93,.018,.02,DARK)
chamfer(0,.975,0,1.034,.073,1.04,WOOD,.053)
end()
start('RecordsSeriesJoint')
chamfer(0,.499,0,1,1,1,5,.035)
for z in (-.505,.505):
    for y in (.16,.44,.72):
        box(0,y,z,.94,.198,.018,14)
        box(0,y+.021,z+(.012 if z>0 else -.012),.21,.035,.012,16)
        box(-.31,y+.021,z+(.012 if z>0 else -.012),.085,.073,.012,20)
end()
start('RaisedPlantingJoint')
chamfer(0,.5,0,1,1,1,25,.049)
chamfer(0,.982,0,.94,.070,.94,9,.056)
for j in range(5):pot(-.31+.156*j,1.00,(-1 if j&1 else 1)*.178)
end()

start('ArchiveFaceInfill')
# The exact original reel bay stays physically intact. Add a thin industrial
# removable front on alternate faces: drawers, cassette sleeves, handwritten tabs.
chamfer(0,1.112,0,3.187,2.201,.036,14,.017)
for i in range(4):
    y=.32+.502*i
    box(0,y,-.021,3.17,.064,.027,16)
    for n in range(8):
        x=-1.38+n*.376
        k=(5,13,14,9,23)[(i*2+n)%5]
        box(x,y+.167,-.027,.294,.259,.023,k)
        box(x-.022,y+.145,-.043,.164,.035,.012,20)
for s in (-1,1):
    box(s*1.564,1.101,-.035,.037,2.175,.028,5)
end()
start('CanteenCanopySplice')
chamfer(0,-.033,0,1,.225,1,25,.045)
box(0,-.148,0,.963,.027,.964,5)
for s in (-1,1):
    box(s*.470,-.173,0,.051,.035,.93,16)
    box(s*.394,-.169,0,.023,.013,.87,18)
end()


start('LabVacuumStand')
# One legged C-frame and a visible gap around the workpiece.
chamfer(0,.063,0,1.26,.126,.747,14,.077)
chamfer(0,.145,0,1.17,.071,.656,26,.046)
chamfer(-.443,.561,.083,.237,.784,.379,26,.071)
chamfer(-.128,1.044,.067,.878,.207,.406,26,.071)
chamfer(.285,.949,-.002,.269,.298,.301,4,.065)
cylinder(.274,.743,-.017,.083,.109,16,16)
cylinder(.274,.682,-.017,.046,.110,5,16)
box(.265,.205,-.085,.408,.051,.372,5)
cylinder(.267,.251,-.085,.098,.021,18,16)
box(-.442,.662,-.112,.15,.348,.022,14)
for i in range(3):box(-.433,.788-i*.057,-.132,.063,.029,.018,8 if i==0 else 20)
end()


# Theme-specific profiles. Faces use the same wall coordinate convention: looking down local -Z.
start('InteriorBayPilaster')
chamfer(0,2,.017,.33,3.985,.157,0,.027)
box(0,2,-.067,.292,3.84,.025,14)
for x in (-.135,.135):box(x,2,-.089,.014,3.71,.011,16)
for y,h,k in ((.108,.163,2),(1.073,.028,22),(1.142,.044,22),(3.837,.131,2)):
    box(0,y,-.089,.331,h,.023,k)
end()
start('TheatreAcousticBoard')
chamfer(0,2.77,-.026,3.34,2.20,.096,2,.037)
for j in range(6):
    x=-1.38+j*.553
    chamfer(x,2.77,-.080,.522,2.11,.069,14 if j in (0,5) else 5,.024)
    for k in range(4):box(x-.153+.102*k,2.78,-.118,.017,1.98,.011,23)
box(0,1.68,-.128,3.33,.038,.024,16)
end()
start('RecordsServiceAlcove')
chamfer(0,2.00,-.034,3.26,3.45,.111,14,.034)
chamfer(0,2.00,-.093,3.06,3.26,.051,5,.026)
for x in (-.998,0,.998):
    chamfer(x,1.897,-.126,.925,2.789,.049,4,.015)
    for y in (.70,1.19,1.68,2.17,2.66):
        box(x,y,-.153,.829,.063,.029,1)
        box(x-.204,y+.123,-.161,.221,.030,.023,20)
for x in (-1.481,1.481):box(x,2.03,-.159,.030,3.28,.031,16)
box(0,3.43,-.151,2.993,.221,.049,2)
box(0,3.40,-.182,2.848,.031,.011,18)
end()
start('AtriumOfficeOutline')
for x in (-1.68,1.68):
    chamfer(x,2.10,-.183,.092,2.99,.148,14,.018)
    box(x,2.09,-.266,.030,2.86,.016,16)
for y in (.62,3.58):
    chamfer(0,y,-.18,3.43,.123,.16,14,.022)
    box(0,y-.029,-.266,3.30,.025,.013,16)
box(0,3.497,-.275,3.21,.026,.008,18)
# Architrave and central bars alone: the old lit window diorama remains visible.
for x in (-.56,.56):box(x,2.093,-.126,.051,2.84,.102,2)
end()
start('CanopyDuctRiser')
for x in (-1.24,1.24):
    chamfer(x,.5,0,.198,1.0,.246,14,.037)
    for y in (.09,.91):
        chamfer(x,y,0,.285,.081,.345,2,.027)
        box(x,y,-.190,.062,.025,.030,16)
    box(x,.49,-.126,.037,.77,.011,16)
box(0,.965,0,2.66,.07,.224,2)
end()
start('ArchiveRackCrown')
chamfer(0,2.207,0,3.216,.066,.725,14,.015)
for z in (-.353,.353):
    box(0,2.160,z,3.126,.075,.025,5)
    box(0,2.163,z+(-.014 if z<0 else .014),2.889,.014,.011,18)
    for x in (-1.433,1.433):
        box(x,2.153,z+(-.018 if z<0 else .018),.202,.042,.016,20)
end()
start('ArchiveIntakeControl')
# Display/partition fits wholly over an existing DispatchCart body.
chamfer(0,.051,.056,1.182,.096,.597,14,.051)
chamfer(-.197,.176,.152,.664,.169,.349,26,.039)
box(-.196,.177,-.031,.528,.084,.024,5)
for j in range(8):box(-.400+j*.058,.178,-.049,.030,.019,.014,20 if j%3==0 else 8)
chamfer(.36,.097,.06,.304,.094,.323,2,.024)
box(.365,.148,.061,.220,.008,.179,23)
for x in (-.421,.421):box(x,.096,.259,.056,.073,.261,16)
end()


# Meridian interior props: insert after contract helpers and before the FBX export.
# Each asset is joined by legacy start()/end(); 1m, X right/Y up/Z depth, facing -Z.
# This layer creates no solid boxes, material overrides, new shaders or integration.
oi_new=[]
def oi_begin(n): oi_new.append(n);start(n)
def oi_rbox(x,y,z,w,h,d,k,r=.025):
    dr=max(.0006,min(r,w*.22,d*.22,h*.36))
    def ring(shift,yy):
        dx=w/2-shift;dz=d/2-shift; rr=min(dr,dx*.42,dz*.42)
        out=[]
        for cx,cz,a in ((dx-rr,dz-rr,0),(-dx+rr,dz-rr,90),(-dx+rr,-dz+rr,180),(dx-rr,-dz+rr,270)):
            for j in range(5):
                t=math.radians(a+j*22.5)
                out.append((x+cx+math.cos(t)*rr,yy,z+cz+math.sin(t)*rr))
        return out
    b=min(h*.19,dr*.52)
    layers=[ring(b,y-h/2),ring(0,y-h/2+b),ring(0,y+h/2-b),ring(b,y+h/2)]
    poly(layers[0],k);poly(layers[-1][::-1],k)
    for u,v in zip(layers,layers[1:]):
        for j in range(len(u)):
            n=(j+1)%len(u);poly((u[j],v[j],v[n],u[n]),k)

def oi_lathe(x,y,z,profile,m,steps=24):
    layers=[[(x+r*math.cos(j*math.tau/steps),y+h,z+r*math.sin(j*math.tau/steps)) for j in range(steps)] for h,r in profile]
    for i,(a,b) in enumerate(zip(layers,layers[1:])):
        for j in range(steps):
            n=(j+1)%steps
            if profile[i][1]==0: poly((a[j],b[j],b[n]),m)
            elif profile[i+1][1]==0: poly((a[j],b[j],a[n]),m)
            else: poly((a[j],b[j],b[n],a[n]),m)

def oi_tube(points,r,m,n=10):
    pts=[Vector(p) for p in points]
    rings=[]
    for i,p in enumerate(pts):
        tangent=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        u=tangent.cross(Vector((0,0,1)))
        if u.length_squared<.003: u=tangent.cross(Vector((1,0,0)))
        u=u.normalized()*r
        v=tangent.cross(u)
        rings.append([p+u*math.cos(i*math.tau/n)+v*math.sin(i*math.tau/n) for i in range(n)])
    poly(rings[0][::-1],m);poly(rings[-1],m)
    for a,b in zip(rings,rings[1:]):
        for i in range(n):
            j=(i+1)%n;poly((a[i],a[j],b[j],b[i]),m)

def oi_cup(x,y,z,s=1,m=26,side=1):
    oi_lathe(x,y,z,[(a*s,b*s) for a,b in [(0,0),(.001,.036),(.012,.046),(.063,.060),(.092,.062),(.101,.060),(.100,.054),(.088,.054),(.020,.039),(.015,0)]],m,24)
    pts=[]
    for j in range(11):
        a=math.radians(-106+j*21.2)
        pts.append((x+side*s*(.064+.026*math.cos(a)),y+s*(.063+.031*math.sin(a)),z))
    oi_tube(pts,.008*s,m,8)

def oi_dish(x,y,z,r,m):
    oi_lathe(x,y,z,[(0,0),(.002,r*.64),(.010,r*.91),(.018,r),(.025,r*.985),(.022,r*.92),(.011,r*.72),(.011,0)],m)
def oi_tray(x,y,z,w,d,m):
    oi_rbox(x,y+.008,z,w,.016,d,m,.036)
    for sz in (-1,1):
        oi_rbox(x,y+.022,z+sz*(d/2-.012),w-.029,.022,.021,m,.009)
        oi_rbox(x+sz*(w/2-.012),y+.022,z,.022,.022,d-.027,m,.009)
def oi_pull(x,y,z,w=.20):
    oi_tube([(x-w/2,y,z+.016),(x-w/2,y,z-.013),(x-w/2+.014,y,z-.032),(x+w/2-.014,y,z-.032),(x+w/2,y,z-.013),(x+w/2,y,z+.016)],.009,16,8)
def oi_switch(x,y,z,r,m):
    # true circular machined button axis Z, drawn as solid disc and raised bezel
    def hoop(zz,rad):
        return [(x+rad*math.cos(j*math.tau/20),y+rad*math.sin(j*math.tau/20),zz) for j in range(20)]
    a,b,c=hoop(z+.009,r),hoop(z-.006,r),hoop(z-.012,r*.76)
    poly(a,16);poly(c[::-1],m)
    for i in range(20):
        j=(i+1)%20;poly((a[i],b[i],b[j],a[j]),16);poly((b[i],c[i],c[j],b[j]),m)
def oi_leaf(root,angle,length,width,sag,m):
    x,y,z=root;u=Vector((math.cos(angle),0,math.sin(angle)));v=Vector((-u.z,0,u.x))
    def vtx(t,s):
        curl=math.sin(math.pi*t)**.82
        return Vector((x,y,z))+u*(length*t)+v*(curl*width*s)+Vector((0,.11*math.sin(math.pi*t)-sag*t*t-.024*abs(s)*curl,0))
    for j in range(7):
        a=j/7;b=(j+1)/7
        for l,h in [(-1,-.28),(-.28,0),(0,.31),(.31,1)]:
            uv=[(a,l),(b,l),(b,h),(a,h)]
            verts=[vtx(t,s) for t,s in uv];poly(verts,m,uv);poly(verts[::-1],m,uv[::-1])
    oi_tube([vtx(t/6,0)+Vector((0,.003,0)) for t in range(7)],.0024,12,5)
def oi_plant(x,y,z,reach=.38,height=.57,seed=0):
    for i in range(8):
        a=(i*2.39996+seed*.59);length=reach*(.54+.053*(i%6));tip=length*.30
        h=height*(.45+.072*(i%7))
        r=(x+math.cos(a)*tip,y+h,z+math.sin(a)*tip)
        mid=(x+math.cos(a)*tip*.26,y+h*.63,z+math.sin(a)*tip*.26)
        oi_tube([(x,y,z),mid,r],.004,12,5)
        oi_leaf(r,a,length,length*.245,length*.23,[11,12,10,11][(i+seed)%4])
def oi_page(x,y,z,w,d,m=20):
    oi_rbox(x,y+.009,z,w,.017,d,m,.014)
    for i in range(4):box(x-.02,y+.019,z-.052+i*.024,w*(.66-.08*(i%2)),.002,.003,14)
def oi_espresso(x,y,z):
    # Open group bay: separate side cheeks + rear + rain lip, not a chamfered solid.
    oi_rbox(x,y+.057,z-.051,.88,.102,.492,5,.055)
    oi_rbox(x,y+.113,z-.087,.784,.033,.405,16,.037)
    oi_rbox(x,y+.128,z-.102,.707,.008,.342,2,.028)
    for i in range(16):
        box(x-.322+i*.043,y+.134,z-.096,.019,.009,.328,16)
    for sx in (-1,1):
        xx=x+sx*.371
        oi_rbox(xx,y+.340,z+.040,.129,.428,.442,26,.046)
        oi_rbox(xx+sx*.061,y+.329,z+.028,.021,.315,.342,16,.012)
        for rz in range(5):box(xx+sx*.073,y+.388+rz*.026,z+.133,.005,.009,.107,5)
    oi_rbox(x,y+.33,z+.210,.655,.410,.120,16,.032)
    oi_rbox(x,y+.373,z+.142,.615,.300,.019,5,.014)
    oi_rbox(x,y+.530,z-.008,.880,.202,.537,26,.065)
    oi_rbox(x,y+.584,z+.009,.811,.083,.450,16,.046)
    for j in range(11):box(x-.333+j*.066,y+.627,z+.012,.018,.008,.291,5)
    oi_rbox(x,y+.517,z-.278,.779,.106,.019,16,.010)
    oi_rbox(x-.197,y+.518,z-.294,.212,.064,.012,2,.010)
    for xx,w in [(-.238,.073),(-.153,.048)]:box(x+xx,y+.527,z-.302,w,.008,.003,18)
    for i,m in enumerate((20,5,20,18)):oi_switch(x-.021+i*.092,y+.518,z-.298,.028,m)
    oi_rbox(x,y+.445,z+.011,.524,.021,.214,5,.012)
    box(x,y+.429,z-.058,.447,.011,.018,18)
    for sx in (-1,1):
        xx=x+sx*.175
        oi_lathe(xx,y+.350,z-.082,[(0,0),(0,.071),(.035,.078),(.053,.081),(.080,.061),(.080,0)],16,24)
        oi_lathe(xx,y+.331,z-.080,[(0,0),(0,.044),(.023,.055),(.034,.052),(.034,0)],5,22)
        oi_tube([(xx,y+.356,z-.126),(xx+sx*.033,y+.357,z-.199),(xx+sx*.076,y+.361,z-.268)],.018,16)
        oi_tube([(xx+sx*.066,y+.36,z-.247),(xx+sx*.108,y+.369,z-.330)],.025,5)
        oi_dish(xx,y+.145,z-.086,.112,20)
        oi_cup(xx,y+.166,z-.086,.91,26 if sx<0 else 20,side=sx)
    oi_tube([(x+.322,y+.431,z+.026),(x+.293,y+.363,z-.017),(x+.312,y+.296,z-.033),(x+.306,y+.245,z-.096)],.010,16)
    oi_tube([(x+.306,y+.245,z-.096),(x+.301,y+.234,z-.105)],.014,5,8)
    for i in range(3):oi_cup(x-.261+i*.162,y+.626,z+.115,.82,26)

# Core replacements: retain brewed counter/upper surface, no new collision emission.
oi_begin('BreakStationUpgrade')
oi_rbox(0,.485,0,2.489,.962,.785,5,.038)
oi_rbox(0,.069,.009,2.359,.130,.711,2,.026)
oi_rbox(0,1.010,0,2.570,.076,.860,25,.040)
box(0,.965,-.407,2.460,.017,.025,16)
for i,x in enumerate((-.882,-.294,.294,.882)):
    oi_rbox(x,.551,-.398,.552,.687,.032,14 if i in (0,3) else 4,.022)
    box(x,.823,-.416,.511,.014,.006,16)
    oi_pull(x,.744,-.387,.183)
    for j in range(4):box(x,.258+j*.021,-.418,.235,.007,.004,2)
oi_espresso(-.622,1.049,.021)
oi_tray(.342,1.049,-.041,.51,.352,23)
for i in range(4):oi_dish(.414,1.076+i*.014,.035,.119,26)
oi_cup(.213,1.077,-.078,.94,20)
for xx,k in ((.837,14),(1.016,25),(1.159,16)):
    oi_rbox(xx,1.16,.128,.116,.215,.131,k,.022)
    oi_rbox(xx,1.278,.129,.122,.035,.136,16,.013)
    box(xx,1.180,.058,.068,.060,.005,20)
end()

oi_begin('CanteenLineUpgrade')
oi_rbox(0,.518,0,3.200,1.035,.967,25,.051)
oi_rbox(0,.074,.026,3.067,.133,.846,5,.040)
oi_rbox(0,1.075,0,3.310,.098,1.110,16,.050)
for double in (.265,.326):box(0,double,-.483,3.114,.022,.015,5)
for x in (-1.404,-.945,-.472,0,.472,.945,1.404):
    box(x,.619,-.486,.009,.414,.008,13)
for x in (-.766,-.001,.763):
    oi_rbox(x,1.134,.063,.713,.021,.523,2,.024)
    oi_rbox(x,1.151,.063,.655,.023,.467,16,.029)
    oi_rbox(x,1.165,.063,.587,.021,.397,5,.022)
    for j in range(3):
        oi_rbox(x-.186+.181*j,1.194,.062,.157,.047,.306,14 if j%2 else 13,.014)
    oi_pull(x,1.198,-.104,.126)
for x in (-1.479,1.479):
    oi_tube([(x,1.124,.225),(x,1.640,.242),(x,1.748,.081)],.026,16)
    for i in range(6):oi_dish(x,1.124+i*.021,-.099,.123,26)
oi_rbox(0,1.761,.012,3.045,.098,.492,25,.040)
box(0,1.702,.002,2.798,.019,.273,18)
for j in range(14):box(-1.273+j*.194,1.691,.004,.018,.020,.275,5)
oi_tube([(-1.47,1.613,-.370),(0,1.613,-.370),(1.47,1.613,-.370)],.021,16)
end()

oi_begin('CanteenDishHutch')
for sx in (-1,1):oi_rbox(sx*.69,1.039,0,.097,2.078,.57,23,.031)
oi_rbox(0,1.055,.248,1.32,2.11,.059,5,.019)
for y in (.16,.65,1.076,1.478,1.92):oi_rbox(0,y,0,1.474,.062,.60,25,.028)
for i in range(2):
    x=(i-.5)*.696;oi_rbox(x,.417,-.275,.654,.457,.038,14,.021);oi_pull(x,.537,-.294,.182)
for x,y,n in ((-.42,.687,9),(.013,.687,6),(.390,.687,8),(-.355,1.111,5),(.08,1.512,5)):
    for i in range(n):oi_dish(x+.004*math.sin(i),y+i*.026,-.036,.138 if i<4 else .129,26)
for x in (-.46,-.27,.37,.53):
    oi_cup(x,1.11 if x>0 else 1.510,-.065,.87,20)
box(0,1.880,.071,1.115,.016,.018,18);end()

oi_begin('CanteenTrayReturn')
oi_rbox(0,.502,.207,1.088,1.004,.145,5,.041)
for x in (-.48,.48):oi_rbox(x,.552,0,.138,1.095,.531,25,.038)
oi_rbox(0,.234,-.025,.889,.424,.442,5,.048);oi_pull(0,.376,-.274,.183)
oi_rbox(0,1.082,.031,1.119,.10,.553,25,.055);box(0,1.034,-.228,.830,.011,.014,18)
for y,n in ((.505,4),(.745,2)):
    for x in (-.379,.379):oi_tube([(x,y,-.235),(x,y,.185),(x*.95,y+.05,.222)],.017,16)
    for j in range(n):oi_tray(.007*math.sin(j),y+.021*j,-.015,.731,.441,14 if j%2 else 5)
oi_rbox(0,.917,-.226,.391,.063,.017,16,.014)
for i in range(3):box(-.123+i*.092,.919,-.237,.046,.017,.004,20)
end()

oi_begin('CafeteriaWindowRail')
oi_rbox(0,1.065,0,2.82,.094,.701,23,.047)
oi_rbox(0,1.001,0,2.725,.055,.612,5,.027)
for x in (-1.245,0,1.245):
    oi_tube([(x,.034,.22),(x,.762,.22),(x,1.04,-.09)],.032,16)
    oi_rbox(x,.030,.175,.209,.052,.222,5,.026)
oi_tube([(-1.325,.239,-.143),(-1.147,.239,-.196),(1.147,.239,-.196),(1.325,.239,-.143)],.018,16)
for i,x in enumerate((-.989,.133,1.038)):
    oi_dish(x,1.118,-.031,.109,26);oi_cup(x+.022,1.141,-.031,.97,20)
    oi_page(x+.171,1.115,.091,.153,.127,14)
end()

oi_begin('CafeteriaBoothSeat')
# Compact alternative seat, floor pivot; front -Z.
oi_rbox(0,.26,.059,1.796,.503,.631,5,.071)
oi_rbox(0,.505,-.019,1.706,.145,.635,24,.073)
oi_rbox(0,.809,.238,1.822,.587,.176,24,.073)
for x in (-.895,.895):
    oi_rbox(x,.585,.026,.097,.823,.630,23,.041)
    box(x,.842,-.188,.076,.038,.228,16)
for x in (-.568,0,.568):box(x,.811,.145,.009,.471,.009,14)
box(0,.308,-.266,1.720,.020,.011,16)
end()

oi_begin('CanteenTrayStacks')
for i in range(6):oi_tray(.007*math.cos(i),.021*i,.002*math.sin(i),.493,.35,14 if i<3 else 5)
oi_dish(-.051,.131,-.016,.138,26);oi_cup(.048,.154,-.016,.86,20)
oi_tube([(.175,.145,-.097),(.163,.146,-.025),(.157,.156,.021),(.167,.165,.056)],.0055,16,7)
end()

oi_begin('CanteenPorcelainGroup')
for i in range(7):oi_dish(-.193,.018*i,.048,.155,26)
for i,(x,z) in enumerate(((.121,-.086),(.229,.071),(.295,-.062))):
    oi_dish(x,.002,z,.104,20);oi_cup(x,.024,z,.82+(i%2)*.1,26 if i==0 else 20)
oi_page(-.044,.003,-.128,.111,.117,23);end()

oi_begin('CanteenCondimentCrate')
oi_tray(0,.003,0,.589,.346,23)
for i,(x,k) in enumerate(((-.181,25),(-.058,26),(.068,14),(.199,26))):
    hh=.139+(.046 if i%2 else 0)
    oi_lathe(x,.029,.017,[(0,0),(0,.044),(.034,.053),(hh-.034,.049),(hh,.031),(hh,0)],k,20)
    oi_lathe(x,.029+hh,.017,[(0,0),(0,.029),(.037,.031),(.039,0)],16,20)
    box(x,.086,-.035,.055,.032,.006,20 if i%2 else 14)
for j in range(7):oi_page(-.20+j*.018,.028,-.102,.015,.11,20)
end()

oi_begin('CanteenThermosService')
oi_tray(0,.001,0,.713,.417,5)
for i,x in enumerate((-.228,.025)):
    y=.032;z=.032
    oi_lathe(x,y,z,[(0,0),(0,.105),(.041,.108),(.283,.099),(.341,.084),(.364,.073),(.371,.069),(.371,0)],16)
    oi_lathe(x,y,z,[(.033,.106),(.139,.103)],14,24)
    oi_lathe(x,y+.37,z,[(0,0),(0,.076),(.046,.070),(.059,.051),(.059,0)],5)
    oi_tube([(x-.077,y+.266,z+.063),(x-.142,y+.253,z+.078),(x-.155,y+.163,z+.076),(x-.085,y+.136,z+.06)],.015,5)
    oi_tube([(x+.059,y+.314,z-.017),(x+.115,y+.344,z-.031),(x+.126,y+.349,z-.041)],.018,16)
oi_dish(.237,.029,-.021,.096,20);oi_cup(.236,.052,-.030,.81,26)
end()

oi_begin('CafeteriaServeEnd')
oi_rbox(0,.493,0,.894,.939,.685,5,.048)
oi_rbox(0,.977,0,.935,.083,.741,25,.042)
oi_rbox(0,.559,-.348,.766,.203,.031,14,.022);oi_pull(0,.582,-.364,.247)
oi_rbox(0,.285,-.349,.759,.291,.031,4,.022)
for i in range(5):box(0,.196+.039*i,-.368,.473,.012,.007,2)
for i in range(4):oi_tray(.009*math.cos(i),1.020+i*.022,.023,.626,.470,14 if i%2 else 5)
end()

# Atrium roles are deliberate alternative layouts, not replicated background clutter.
oi_begin('AtriumIslandSeat')
oi_rbox(0,.419,0,2.830,.780,1.130,25,.111)
oi_rbox(0,.032,.015,2.694,.064,1.007,5,.104)
oi_rbox(0,.794,0,2.798,.038,1.098,0,.096)
oi_rbox(0,.817,.161,2.657,.032,.611,9,.096)
# Wooden perch on existing base; full-height original base remains visibly matched.
for i in range(7):oi_rbox(0,.825,-.480+i*.027,2.531,.030,.018,23,.007)
for xx in (-.972,.972):oi_rbox(xx,.854,-.383,.057,.091,.230,16,.015)
for j,(x,z) in enumerate(((-.96,.14),(-.61,.20),(-.28,.19),(.04,.21),(.371,.20),(.689,.19),(.99,.16))):
    oi_plant(x,.829,z,.30 if j in (0,6) else .367,.46+.081*(j%3),j)
for xx in (-1.325,1.325):box(xx,.365,-.550,.085,.033,.023,18)
end()

oi_begin('AtriumLoungeSpan')
# 3-seat shell + integrated end table, designed to replace WaitBench width.
for x in (-1.088,1.088):
    oi_tube([(x,.008,-.247),(x,.309,-.247),(x,.402,-.189),(x,.391,.232),(x,.008,.268)],.026,16)
oi_rbox(0,.408,-.003,2.447,.101,.560,5,.048)
for x in (-.80,0,.80):
    oi_rbox(x,.505,-.013,.758,.126,.575,24,.064)
    oi_rbox(x,.792,.221,.754,.419,.152,24,.061)
    for xx in (x-.323,x+.323):box(xx,.824,.141,.007,.292,.010,14)
oi_rbox(1.397,.507,-.013,.402,.055,.531,23,.043)
oi_rbox(1.401,.260,-.014,.221,.493,.314,5,.037)
oi_page(1.397,.537,.033,.244,.191,20)
for x in (-1.209,1.192):
    oi_rbox(x,.668,-.040,.041,.046,.492,23,.016)
    oi_tube([(x,.427,.155),(x,.641,.155)],.015,16)
end()

oi_begin('AtriumConciergeStation')
# Asymmetric counter and index tower, narrower footprint than the old WaitBench.
oi_rbox(0,.475,0,3.034,.945,.610,25,.076)
oi_rbox(0,.084,.013,2.875,.156,.544,5,.038)
oi_rbox(0,.967,0,3.195,.089,.670,23,.059)
for y,m in ((.20,5),(.259,16)):
    box(0,y,-.311,2.914,.033,.018,m)
oi_rbox(-.831,1.153,-.019,.611,.321,.104,5,.034)
oi_rbox(-.831,1.161,-.079,.551,.246,.019,2,.012)
for i,w in enumerate((.33,.266,.21,.157)):
    box(-.885-w*.14,1.226-i*.047,-.093,w,.011,.005,13 if i else 18)
oi_rbox(-.831,1.026,-.007,.191,.054,.157,16,.032)
oi_page(.274,1.012,-.097,.277,.239,20)
for x in (1.20,1.326):
    oi_rbox(x,1.090,.051,.098,.144,.146,14,.018)
    box(x,1.116,-.024,.059,.046,.005,20)
end()

oi_begin('AtriumDirectoryConsole')
oi_rbox(0,.048,0,.764,.096,.536,25,.049)
oi_rbox(0,.631,.087,.241,1.145,.256,5,.037)
oi_rbox(0,.122,.087,.189,.075,.165,16,.021)
# A true slanted reading surface and inset channel guides, not a vertical vending-shaped cube.
def oi_angle(y,z):
    return z+.28*(y-1.10)
for x in (-.360,.360):oi_tube([(x,.996,-.194),(x,1.579,.015)],.037,16)
def oi_directoryface(w,y0,y1,z,m):
    poly([(-w/2,y0,oi_angle(y0,z)),(w/2,y0,oi_angle(y0,z)),(w/2,y1,oi_angle(y1,z)),(-w/2,y1,oi_angle(y1,z))][::-1],m)
    poly([(-w/2,y0,oi_angle(y0,z)),(w/2,y0,oi_angle(y0,z)),(w/2,y1,oi_angle(y1,z)),(-w/2,y1,oi_angle(y1,z))],m)
oi_directoryface(.765,.992,1.582,-.171,14)
oi_directoryface(.685,1.039,1.520,-.184,2)
for i in range(5):
    yy=1.111+i*.066
    box(-.079,yy,oi_angle(yy,-.193),.403-.043*(i%3),.015,.019,20 if i%3 else 18)
    oi_switch(.247,yy,oi_angle(yy,-.210),.014,26 if i==0 else 16)
for y in (1.004,1.572):box(0,y,oi_angle(y,-.166),.747,.045,.049,16)
end()

oi_begin('AtriumLowTable')
oi_rbox(0,.466,0,1.545,.092,.744,23,.087)
oi_rbox(0,.401,0,1.481,.042,.685,5,.061)
oi_rbox(0,.184,.021,1.311,.038,.523,14,.048)
for x in (-.615,.615):
    oi_tube([(x,.015,.271),(x,.017,-.266),(x,.360,-.270),(x,.408,-.226),(x,.411,.219),(x,.359,.271),(x,.015,.271)],.022,16)
oi_page(-.337,.514,.017,.319,.242,20);oi_page(-.302,.537,.006,.267,.199,14)
oi_tray(.388,.516,.064,.370,.298,25)
end()

oi_begin('AtriumMediaCredenza')
oi_rbox(0,.470,0,2.782,.930,.724,5,.049)
oi_rbox(0,.086,.016,2.624,.149,.622,2,.033)
oi_rbox(0,.989,0,2.838,.069,.777,25,.047)
for x in (-.902,-.302,.302,.902):
    oi_rbox(x,.539,-.346,.559,.533,.036,14,.027)
    oi_pull(x,.739,-.348,.169)
    for i in range(7):box(x-.173+i*.058,.347,-.369,.010,.123,.009,5)
oi_rbox(-.672,1.109,.035,.543,.141,.231,5,.038)
for j in range(9):box(-.863+.045*j,1.12,-.088,.017,.050,.008,16 if j%2 else 13)
oi_page(.226,1.026,-.021,.291,.210,20);lamp(1.077,1.026,.028)
end()

oi_begin('AtriumAcousticPanel')
# Self-contained surface accessory. Use a wall or existing divider, never free-standing in a lane.
oi_rbox(0,.957,0,1.998,1.914,.175,5,.041)
oi_rbox(0,1.018,-.095,1.902,1.688,.049,14,.034)
for i in range(20):
    x=-.877+i*.0923
    k=23 if i%6==0 else 14
    oi_rbox(x,1.020,-.134,.034,1.489-.108*(i%4),.065,k,.013)
    for yy in (.27,1.773):box(x,yy,-.175,.028,.026,.010,16)
for x in (-.972,.972):
    oi_rbox(x,.958,-.111,.044,1.790,.045,25,.014)
box(0,.191,-.164,1.773,.019,.032,18)
end()

oi_begin('AtriumColumnGarden')
oi_rbox(0,.402,0,.821,.802,.696,25,.073)
oi_rbox(0,.055,.013,.745,.104,.615,5,.041)
oi_rbox(0,.792,0,.770,.044,.649,0,.067)
oi_rbox(0,.817,.012,.688,.022,.527,9,.055)
oi_plant(0,.815,.029,.401,.752,3)
for xx,zz in ((-.247,-.115),(.197,-.101),(-.194,.174),(.219,.185)):oi_plant(xx,.813,zz,.214,.393,5)
box(0,.279,-.347,.345,.033,.014,16)
end()

oi_begin('OfficeServiceCart')
oi_rbox(0,.204,0,.922,.049,.515,5,.051)
oi_rbox(0,.620,0,.931,.055,.558,23,.054)
for x in (-.381,.381):
    for z in (-.193,.193):
        oi_tube([(x,.095,z),(x,.596,z)],.023,16)
        oi_switch(x,.065,z-.034,.056,5)
    oi_tube([(x,.672,-.177),(x,.840,-.177),(x,.885,-.137),(x,.885,.136),(x,.839,.177),(x,.672,.177)],.018,16)
for x,k in ((-.206,14),(.087,25),(.284,20)):
    oi_rbox(x,.740,.042,.177,.189,.269,k,.019);box(x,.758,-.095,.089,.044,.007,20 if k!=20 else 14)
end()

oi_begin('OfficePaperOrganizer')
for i in range(4):
    y=.025+i*.080;z=i*.036
    oi_tray(0,y,z,.369,.305,5 if i%2==0 else 16)
    oi_page(.039*math.cos(i),y+.032,z,.264,.217,20)
for x in (-.176,.176):
    oi_tube([(x,.009,-.092),(x,.120,-.086),(x,.287,.062)],.011,16)
end()

oi_begin('OfficeDeskTelephone')
oi_rbox(0,.045,0,.326,.081,.235,5,.029)
oi_rbox(.053,.092,-.002,.178,.068,.169,14,.025)
for iy in range(4):
    for ix in range(3):oi_rbox(-.002+ix*.047,.13,-.057+iy*.033,.027,.014,.022,20,.005)
oi_tube([(-.128,.104,-.098),(-.112,.144,-.080),(-.102,.150,0),(-.117,.140,.079),(-.151,.104,.103)],.029,2)
pts=[]
for j in range(84):
    t=j/83;ang=t*math.tau*6
    pts.append((-.152-.132*t,.038+.015*math.cos(ang),.102+.014*math.sin(ang)))
oi_tube(pts,.0045,5,6)
end()

oi_begin('OfficeWallClock')
# Wall face -Z. 3D shallow round rim, indented clock face, marks/hands not branded glyphs.
def oi_xy(r,d):
    return [(math.cos(i*math.tau/48)*r,math.sin(i*math.tau/48)*r,d) for i in range(48)]
rings=[oi_xy(.208,.039),oi_xy(.211,.018),oi_xy(.207,-.037),oi_xy(.180,-.046),oi_xy(.173,-.030)]
poly(rings[0],5);poly(rings[-1][::-1],26)
for a,b in zip(rings,rings[1:]):
    for i in range(48):
        j=(i+1)%48;poly((a[i],b[i],b[j],a[j]),16 if a is rings[2] else 5)
for j in range(12):
    a=j*math.tau/12
    oi_tube([(math.cos(a)*.141,math.sin(a)*.141,-.034),(math.cos(a)*.162,math.sin(a)*.162,-.034)],.0030,5,6)
oi_tube([(0,0,-.038),(-.060,.047,-.038)],.006,5,7)
oi_tube([(0,0,-.049),(.099,.086,-.049)],.0045,2,7)
oi_tube([(0,-.016,-.057),(.024,-.116,-.057)],.0026,14,7)
oi_switch(0,0,-.058,.011,16);end()


# Annex hero pass: same physical envelopes for server/dispatch and greenhouse plinth.
# Keep noninteractive façade trim on existing wall; no fake open doors or traversable decks.
start('AnnexServerStack')
oi_rbox(0,1.11,0,2.788,2.208,1.066,5,.066)
for side in (-1,1):
    for x in (-1.213,1.213):
        box(x,1.119,side*.530,.113,2.143,.030,16)
    for y in (.129,2.083):
        box(0,y,side*.529,2.644,.071,.036,16)
    for columnCode in (-1,0,1):
        cx=columnCode*.827
        for row in range(8):
            y=.293+row*.220
            box(cx,y,side*.532,.774,.194,.028,2 if row%3 else 4)
            for slat in range(4):
                box(cx+.11,y-.055+slat*.028,side*.550,.397,.010,.009,1)
            box(cx+.321,y,side*.552,.043,.082,.016,16)
            box(cx-.226,y+.034,side*.553,.044,.018,.009,20 if (row+columnCode)%3 else 18)
            box(cx-.226,y-.023,side*.553,.026,.008,.009,9 if (row+columnCode)%3 else 13)
for side in (-1,1):
    box(side*1.392,1.134,0,.029,1.969,.916,14)
    for z in (-.319,.319):
        box(side*1.412,1.130,z,.012,1.913,.016,16)
    for i in range(8):
        y=.364+i*.202
        box(side*1.417,y,0,.018,.116,.506,5)
        for k in range(3): box(side*1.431,y-.035+k*.031,.037,.009,.012,.396,1)
    box(side*1.438,1.908,-.057,.011,.085,.305,20)
end()


start('AnnexDispatchConsole')
oi_rbox(0,.710,0,2.958,1.420,.833,5,.076)
oi_rbox(0,.094,.009,2.738,.174,.755,2,.054)
oi_rbox(0,1.431,0,3.012,.079,.890,13,.058)
# Front and back both face inhabited circulation, with distinct readable service sides.
for cx in (-.933,0,.933):
    oi_rbox(cx,1.552,-.210,.822,.154,.177,5,.025)
    oi_rbox(cx,1.756,-.122,.731,.395,.137,2,.053)
    oi_rbox(cx,1.758,-.192,.681,.335,.014,4,.028)
    box(cx,1.762,-.203,.629,.280,.007,5)
    for row in range(4):
        for j in range(4):
            box(cx-.230+j*.151,1.857-row*.054,-.209,.101,.027,.009,13 if (row+j)%4 else 20)
    oi_rbox(cx,.891,.431,.748,.841,.048,14,.037)
    oi_rbox(cx,.829,.458,.683,.665,.017,5,.018)
    for h in range(5):box(cx,.673+h*.067,.473,.522,.028,.010,16 if h==4 else 2)
    box(cx,.952,.482,.328,.017,.007,18)
    oi_rbox(cx,1.499,.277,.51,.074,.061,16,.011)
    for z in (-.348,.351):box(cx,1.439,z,.733,.025,.048,23)
for side in (-1,1):
    oi_rbox(side*1.470,.823,-.029,.064,.874,.717,25,.038)
    oi_rbox(side*1.520,1.025,-.034,.021,.259,.589,14,.012)
    box(side*1.535,1.043,-.050,.010,.027,.388,18)
end()

start('AnnexGreenhouseClump')
oi_rbox(0,.408,0,2.830,.808,1.130,25,.129)
oi_rbox(0,.041,.013,2.664,.073,1.026,5,.081)
oi_rbox(0,.807,0,2.760,.030,1.073,0,.121)
oi_rbox(0,.828,-.02,2.592,.024,.944,9,.087)
# Indoor Ficus anatomy: bifurcating thin stems and compound canopies, not shrub pyramids.
for t,(ox,oz,height) in enumerate(((-.69,.13,1.74),(.69,-.12,1.36))):
    base=.823
    oi_tube([(ox,base,oz),(ox-.05,base+.49,oz+.032),(ox+.073,base+height*.81,oz-.072),(ox+.10,base+height,oz-.095)],.039 if t==0 else .031,23,9)
    for branch in range(5):
        a=branch*2.399963+t*.5; h=base+height*(.45+.112*branch)
        x=ox+.05*math.cos(a); z=oz+.04*math.sin(a); reach=.35+(branch%3)*.035
        ex=x+math.cos(a)*reach; ez=z+math.sin(a)*reach
        oi_tube([(x,h,z),((x+ex)*.5,h+.13,(z+ez)*.5),(ex,h+.30,ez)],.012+(4-branch)*.0019,23,7)
        oi_plant(ex,h+.20,ez,.295 if t==0 else .247,.441 if t==0 else .369,3+branch+t)
for i,x in enumerate((-.98,-.32,.27,.87)):
    oi_plant(x,.829,-.20+(i%2)*.22,.304,.339+i*.031,7+i)
end()

start('AnnexGreenhouseWindowCrown')
for x in (-1.719,1.719):
    oi_rbox(x,2.06,-.105,.194,3.41,.183,14,.032)
    box(x,2.056,-.210,.059,3.30,.017,16)
oi_rbox(0,.352,-.071,3.54,.339,.230,14,.047)
oi_rbox(0,3.723,-.049,3.54,.267,.233,14,.036)
oi_rbox(0,3.645,-.172,3.312,.044,.021,18,.014)
for x in (-1.08,-.32,.43,1.18):
    oi_tube([(x,3.644,-.113),(x,3.310,-.040),(x,3.117,.085)],.023,16,7)
end()

start('AnnexTransitApron')
oi_rbox(0,2.339,-.051,3.863,2.41,.124,14,.054)
for x in (-1.698,1.698):
    oi_rbox(x,2.340,-.135,.391,2.37,.169,25,.048)
    box(x,2.351,-.226,.044,2.145,.014,16)
oi_rbox(0,2.367,-.140,2.910,1.163,.057,5,.038)
oi_rbox(0,2.365,-.172,2.796,1.039,.016,2,.025)
for side in (-1,1):
    box(side*.701,2.173,-.187,1.24,.037,.017,18)
    box(side*.701,2.558,-.186,1.24,.022,.011,14)
    oi_rbox(side*1.161,2.373,-.183,.272,.261,.017,16,.026)
    points=[(side*1.25,2.375,-.197),(side*1.145,2.289,-.197),(side*1.145,2.342,-.197),(side*1.061,2.342,-.197),(side*1.061,2.409,-.197),(side*1.145,2.409,-.197),(side*1.145,2.461,-.197)]
    poly(points if side>0 else points[::-1],20)
for x in (-.954,0,.954):
    oi_rbox(x,3.267,-.150,.789,.016,.107,18,.014)
end()

start('AnnexTransitSideBay')
oi_rbox(0,2.640,-.048,3.71,2.420,.081,14,.045)
for x in (-1.60,1.60):
    oi_rbox(x,2.637,-.109,.348,2.361,.116,0,.025)
    box(x,2.63,-.173,.045,2.280,.014,16)
for j in range(3):
    bx=(j-1)*.924
    oi_rbox(bx,2.667,-.106,.868,2.032,.077,5,.023)
    for y in (1.829,2.963,3.51):box(bx,y,-.149,.823,.019,.012,16)
    for k in range(7):
        y=2.008+k*.192
        oi_rbox(bx,y,-.119,.815,.140,.041,14,.024)
    box(bx,3.564,-.170,.664,.026,.012,18)
end()

start('AnnexAtriumPavilion')
oi_rbox(0,.471,-.176,3.08,.929,.707,25,.077)
oi_rbox(0,.949,-.176,3.224,.089,.820,23,.049)
oi_rbox(0,.103,-.164,2.975,.165,.652,5,.048)
for x in (-1.444,1.444):
    oi_rbox(x,1.21,.490,.207,2.42,.270,14,.041)
    box(x,1.266,.343,.066,2.192,.020,16)
oi_rbox(0,2.447,.099,3.28,.267,1.231,14,.079)
oi_rbox(0,2.419,-.533,3.143,.186,.060,25,.021)
box(0,2.376,-.571,2.969,.036,.012,18)
for x in (-.963,0,.963):oi_rbox(x,2.270,-.16,.629,.022,.173,6,.019)
oi_rbox(-.815,1.122,-.132,.648,.335,.150,5,.042)
oi_rbox(-.817,1.126,-.214,.602,.273,.023,4,.022)
for i in range(4):box(-.850,1.222-i*.052,-.228,.351,.023,.009,13 if i else 18)
oi_page(.316,.999,-.196,.288,.242,20)
for i in range(3):oi_rbox(.667+i*.171,.077*i+.997,.220,.140,.155,.190,14 if i%2 else 26,.025)
end()

start('AnnexAtriumGalleryTrim')
for x in (-.478,.478):
    box(x,-.073,0,.043,.123,1.000,14)
    box(x,-.113,0,.050,.037,.980,25)
    for j in range(5):
        z=-.412+j*.206
        box(x,-.075,z,.049,.048,.095,16)
for z in (-.492,.492):box(0,-.116,z,.985,.034,.023,2)
end()



bpy.context.preferences.filepaths.save_version=0
bpy.ops.export_scene.fbx(filepath=str(Q/'MeridianOfficeVolumes.fbx'),use_selection=False,object_types={'MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='FACE',colors_type='SRGB',path_mode='STRIP')
stats={}
for i,(k,o) in enumerate(parts.items()):
    coords=[p.co for p in o.data.vertices]
    stats[k]={'verts':len(coords),'min':[round(min(p[j] for p in coords),4) for j in range(3)],'max':[round(max(p[j] for p in coords),4) for j in range(3)]}
    o.location=((i%5)*5.5,(i//5)*5.5,0)
    o.asset_mark();o.asset_data.description='MERIDIAN authored interior volumes / '+k;o.asset_data.tags.new('Meridian Architecture')
bpy.ops.wm.save_as_mainfile(filepath=str(Q/'MeridianOfficeVolumes.blend'))
(Q/'office-volumes-bounds.json').write_text(json.dumps(stats,indent=2))
print('MODULES',len(parts))

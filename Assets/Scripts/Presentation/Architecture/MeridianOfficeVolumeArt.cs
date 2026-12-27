using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private readonly HashSet<int> volumeCanopies = new();
        private int volumeRaised;
        private int volumeFinDetail;
        private int volumeModules;
        private bool archiveIntakeStyled;
        internal int VolumeArchitectureUnits => volumeModules;
        internal int VolumeDressingUnits => volumeFinDetail;
        internal int VolumeJoinedStations => volumeRaised;

        // A room is distinguished by its architectural function, not a random
        // material pick. Height in metres, all dimensions below are human-scale.
        private readonly struct Atmosphere
        {
            internal readonly string Hood, Anchors, Identifier;
            internal readonly float Drop;
            internal readonly int Max;
            internal Atmosphere(string hood, string anchors, string id, float drop, int max)
            { Hood=hood; Anchors=anchors; Identifier=id; Drop=drop; Max=max; }
        }

        private static readonly Atmosphere[] s_roomStyles =
        {
            new("WorkBaffle","db","01 / RECEPTION",3.42f,6),
            new("WorkBaffle","df","02 / WORKFLOOR",3.52f,8),
            new("BoardCoffer","dwf","03 / PEOPLE SERVICES",3.49f,6),
            new("OperationsGrid","kw","04 / SCREENING",3.23f,6),
            new("TheatreHeader","tb","05 / TRAINING THEATRE",3.27f,6),
            new("CanteenHood","dkt","06 / STAFF CANTEEN",3.40f,9),
            new("CanteenHood","dt","07 / BREAK ROOM",3.56f,5),
            new("ClinicalRaft","bkw","08 / CLINICAL BAY",3.48f,7),
            new("UtilityRaceway","kb","09 / PRINT WORKS",3.37f,7),
            new("WorkBaffle","ftk","10 / MAIL SORTING",3.47f,7),
            new("BoardCoffer","dfw","11 / COUNSEL OFFICES",3.48f,6),
            new("ExhibitRing","bwt","12 / PERMANENT COLLECTION",3.60f,6),
            new("RecordsLintel","fb","13 / TECHNICAL LIBRARY",3.66f,8),
            new("UtilityRaceway","fb","14 / STAFF LOCKERS",3.49f,7),
            new("UtilityRaceway","fk","15 / FACILITIES SUPPLY",3.73f,8),
            new("GroveTrellis","pb","16 / OFFICE GARDEN",3.91f,6),
            new("BoardCoffer","tbw","01 / EXECUTIVE BOARDROOM",3.54f,8),
            new("GroveTrellis","pb","02 / OPERATIONS ATRIUM",4.56f,7),
            new("OperationsGrid","db","03 / LATE DISPATCH",3.80f,7),
            new("BoardCoffer","dw","04 / SURVEILLANCE",3.46f,8),
            new("RecordsLintel","fb","05 / TAPE ARCHIVE",3.64f,8),
            new("OperationsGrid","fk","06 / SERVER SUITE",3.59f,8),
            new("ClinicalRaft","tk","07 / VALIDATION LAB",3.66f,9),
            new("UtilityRaceway","kb","08 / POWER HALL",4.42f,8),
            new("ExhibitRing","tp","09 / EXECUTIVE COUNCIL",3.61f,8),
            new("WorkBaffle","p","10 / SKYBRIDGE",4.04f,4),
            new("UtilityRaceway","kb","11 / RECEIVING BAY",4.26f,7),
            new("OperationsGrid","kb","12 / SERVICE LIFTS",3.91f,6),
            new("RecordsLintel","wdb","13 / BROADCAST",3.47f,7),
            new("ClinicalRaft","tk","14 / PROTOTYPE WORKSHOP",3.92f,7),
            new("TheatreHeader","wbf","15 / DOCUMENT VAULT",3.52f,8),
            new("GroveTrellis","pb","16 / WINTER CONSERVATORY",4.27f,8),
        };

        // Geometry only in already assigned 4m workstation cells or directly
        // over existing opaque partitions. Nothing crosses guest entry rows,
        // upper paths, reserve sockets, boss chambers or old authored layouts.
        internal void ProgrammeArchitecture(DepartmentPlan plan, Transform solids)
        {
            if(MeridianHall.IsForum(plan)){DressForum(plan,solids);return;}
            DressFirstFloor(plan);
            DressOperationalFloor(plan,solids);
            if(plan.Program is { IsWing:true })IdentifyLargeWing(plan);
            DressCivicAtrium(plan);
            DressConservatoryServiceConduit(plan);
            if (plan.Program is not { } style || !catalog.ContainsKey("CeilingHangers")) return;
            var atmosphere=s_roomStyles[(style.Deck-1)*16+style.Number-1];
            char Tag(int c) => style.PropAt(c%plan.Columns,c/plan.Columns);
            Vector3 Center(int c) => new(plan.X(c),0,plan.Z(c));
            bool ClearAbove(int cell)
            {
                if (cell/plan.Columns<2 || cell/plan.Columns>=plan.Rows-2) return false;
                foreach(var n in plan.VerticalStations)
                    if ((Center(cell)-Center(n)).sqrMagnitude<35f) return false;
                return true;
            }

            // Pick the first leg from the entry and group nearby work bays.
            // Alternating districts by side avoids a repeated Pinterest grid.
            bool openOffice=style.Deck==1 && style.Number==2;
            bool training=style.Deck==1 && style.Number==5;
            bool atrium=style.Deck==2 && style.Number==2;
            bool lab=style.Deck==2 && style.Number==7;
            var laneLeft=-1;var laneRight=-1;
            if(openOffice)
            {
                var frequencies=new int[plan.Columns];
                foreach(var prop in plan.Props)
                    if(Tag(prop.Cell)=='d' && ClearAbove(prop.Cell)) frequencies[prop.Cell%plan.Columns]++;
                for(int i=0;i<plan.Columns;i++)
                {
                    if(i<plan.Columns/2&&(laneLeft<0||frequencies[i]>frequencies[laneLeft]))laneLeft=i;
                    if(i>plan.Columns/2&&(laneRight<0||frequencies[i]>frequencies[laneRight]))laneRight=i;
                }
            }
            var candidates=new List<DepartmentProp>();
            foreach(var p in plan.Props)
                if (ClearAbove(p.Cell) && atmosphere.Anchors.Contains(Tag(p.Cell)))
                {
                    var x=p.Cell%plan.Columns;var z=p.Cell/plan.Columns;
                    if(openOffice&&(Tag(p.Cell)!='d'||x!=laneLeft&&x!=laneRight))continue;
                    if(training&&Tag(p.Cell)!='t'&&z<plan.Rows*.60f)continue;
                    if(atrium&&(Tag(p.Cell)!='p'||x!=plan.Columns/2||z<plan.Rows*.44f))continue;
                    if(lab&&Tag(p.Cell)!='t')continue;
                    candidates.Add(p);
                }
            float Weight(DepartmentProp p)
            {
                var cell=Center(p.Cell);
                var anchor=training?.76f:atrium?.55f:lab?.41f:.34f;
                return Mathf.Abs(cell.z-plan.Length*anchor)*.71f+Mathf.Abs(cell.x)*.12f+
                    atmosphere.Anchors.IndexOf(Tag(p.Cell))*.90f;
            }
            candidates.Sort((a,b)=>{int i=Weight(a).CompareTo(Weight(b));return i!=0?i:a.Cell.CompareTo(b.Cell);});
            bool isCanteen=style.Deck==1 && style.Number==6;
            bool lowWork=style.Deck==1 && style.Number is 6 or 7;
            bool archives=style.Deck==2 && style.Number==5;
            bool planted=(style.Deck==2 && style.Number is 2 or 16) || (style.Deck==1 && style.Number==16);
            int left=0,right=0;
            int ceilingBudget=atrium?1:lab?2:training?3:openOffice?6:atmosphere.Max;
            int sideBudget=atrium?1:lab?1:Mathf.Max(1,ceilingBudget-2);
            foreach(var p in candidates)
            {
                if (volumeCanopies.Count>=ceilingBudget) break;
                var cell=Center(p.Cell);
                if (cell.x<-.5f && left>=sideBudget || cell.x>.5f && right>=sideBudget) continue;
                if (!volumeCanopies.Add(p.Cell)) continue;
                var yaw=p.Quarter*90f;
                // The long ordering of the counter, shelving and paired tables
                // is used as the architectural seam, not an arbitrary facing.
                if (archives || openOffice) yaw=90;
                if (isCanteen && Tag(p.Cell)=='d') yaw=0;
                if (training) yaw=0;
                var q=Quaternion.Euler(0,yaw,0);
                if (cell.x<-.5f)left++;else if(cell.x>.5f)right++;
                var w=lowWork && Tag(p.Cell)=='t'?"BoardCoffer":atmosphere.Hood;
                var bound=catalog[w].box;
                var minimum=Mathf.Max(3.24f,3.015f-bound.min.y);
                var h=Mathf.Clamp(atmosphere.Drop+(Tag(p.Cell)=='t'?.17f:0f),minimum,plan.Height-.48f);
                var pos=cell+Vector3.up*h;
                Place(w,pos,yaw,Vector3.one);
                if (style.Deck==1 && style.Number==3 && p.Cell%plan.Columns==5 && p.Cell/plan.Columns==2 &&
                    w=="BoardCoffer")
                    DressPersonnelEntranceAwning(pos,yaw);
                var hangerY=h+.081f;
                bool continuousDuct=(openOffice||isCanteen&&Tag(p.Cell)=='d'||archives||lab) && catalog.ContainsKey("CanopyDuctRiser");
                Place(continuousDuct?"CanopyDuctRiser":"CeilingHangers",cell+Vector3.up*hangerY,yaw,new Vector3(1,Mathf.Max(.12f,plan.Height-hangerY),1));
                var hood=Group(solids,"Architectural overhead / "+w,pos,q);
                // Actual solid body is a fitted asset bounds slightly inset to
                // its chamfer. The hanging rods are visual thin trim only.
                var span=bound.size-new Vector3(.052f,.085f,.052f);
                if (span.x>3.86f || span.z>3.86f || bound.min.y+h<2.94f)
                    throw new InvalidOperationException("Meridian soffit violates reserved station "+style.Id);
                if(w=="GroveTrellis")
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        BoundsBox(hood,new Vector3(side*1.59f,0,0),new Vector3(.186f,.246f,3.32f));
                        BoundsBox(hood,new Vector3(0,0,side*1.54f),new Vector3(3.21f,.246f,.186f));
                    }
                    for(int rail=0;rail<7;rail++)
                        BoundsBox(hood,new Vector3(0,-.076f,-1.2f+.43f*rail),new Vector3(3.08f,.110f,.073f));
                }
                else if(w=="ExhibitRing")
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        BoundsBox(hood,new Vector3(0,0,side*1.35f),new Vector3(3.42f,.306f,.409f));
                        BoundsBox(hood,new Vector3(side*1.46f,0,0),new Vector3(.409f,.306f,2.48f));
                    }
                }
                else BoundsBox(hood,bound.center+Vector3.up*.016f,span);
                volumeModules++;
                if(atrium)
                {
                    var pillarHeight=h-.14f;
                    var pedestal=cell+Vector3.up*(pillarHeight*.5f);
                    Fit("OfficeStanchion",pedestal,0,new Vector3(1.11f,pillarHeight,1.08f));
                    var support=Group(solids,"Atrium island monolith",pedestal,Quaternion.identity);
                    BoundsBox(support,Vector3.zero,new Vector3(1.08f,pillarHeight,1.05f));
                }
                if(training&&Tag(p.Cell)=='t')
                {
                    // The rear projection panel sits above its presentation bench;
                    // retain physical cover inside the same reserved presentation bay.
                    var theater=Group(solids,"Training screen chassis",cell,Quaternion.Euler(0,p.Quarter*90,0));
                    if(CareTheatreArtReady())BoundsBox(theater,new Vector3(0,2.327f,.300f),new Vector3(2.791f,1.357f,.126f));
                    else BoundsBox(theater,new Vector3(0,2.03f,.17f),new Vector3(2.74f,1.32f,.11f));
                }
                if (taskLights.Count<8)
                {
                    float reach=planted?5.8f:w=="ClinicalRaft"?5.6f:6.25f;
                    if(atrium)
                    {
                        // Keep one calibrated pool, following the warm edge nearest the
                        // approach. A second full-power pool would saturate nearby leaves.
                        var light=pos+q*new Vector3(-1.18f,-.195f,0f);
                        taskLights.Add(new Vector4(light.x,light.y,light.z,5.74f));
                    }
                    else taskLights.Add(new Vector4(pos.x,h-.255f,pos.z,reach));
                }
                if (volumeModules==1)
                    Sign(pos+q*new Vector3(0,.01f,-bound.size.z*.5f-.024f),
                         yaw,"<size=58%>"+atmosphere.Identifier+"</size>",2.8f);
            }

            if(openOffice) foreach(var c in volumeCanopies)
            {
                int n=plan.Neighbor(c,0);
                if(!volumeCanopies.Contains(n)||!plan.IsOpen(c,n))continue;
                // The raised cap only bridges the two reserved desk bays, never a cross aisle.
                var mid=(Center(c)+Center(n))*.5f+Vector3.up*atmosphere.Drop;
                var bridgeSize=new Vector3(1.15f,1f,.49f);
                Place("CanteenCanopySplice",mid,0,bridgeSize);
                var strip=Group(solids,"Office longitudinal canopy seam",mid,Quaternion.identity);
                BoundsBox(strip,new Vector3(0,-.033f,0),new Vector3(1.12f,.187f,.466f));
            }

            // Intentionally connect like furniture, never fill walkable cells.
            if (isCanteen || archives || planted)
            {
                var want=isCanteen?'d':archives?'f':'p';
                for(int c=0;c<plan.Floor.Length && volumeRaised<9;c++)
                {
                    if(!plan.Inside(c)||Tag(c)!=want||!ClearAbove(c))continue;
                    for(int d=0;d<2;d++)
                    {
                        var n=plan.Neighbor(c,d);
                        if(!plan.Inside(n)||Tag(n)!=want||!ClearAbove(n)||!plan.IsOpen(c,n))continue;
                        var along=DepartmentRoom.Direction(d);
                        var end=Center(c)+along*2f;
                        var key=isCanteen?"IslandCounterJoint":archives?"RecordsSeriesJoint":"RaisedPlantingJoint";
                        // Custom joining modules underneath belong to existing
                        // prop footprints. Upper continuous caps supply the silhouette.
                        var y=isCanteen?.526f:archives?.79f:.27f;
                        var length=d==0?2.99f:.87f;
                        var width=(isCanteen?1.00f:archives?.58f:1.04f);
                        var body=new Vector3(d==0?width:length,y*2,d==0?length:width);
                        var pos=end+Vector3.up*y;
                        // No long joining floor panel unless both existing forms
                        // are deep on that axis; the visible bridge is only in the reserved joint.
                        if (planted && d==0) body.z = .92f;
                        Fit(key,pos,0,body);
                        var joint=Group(solids,"Integrated fit-out seam",pos,Quaternion.identity);
                        BoundsBox(joint,Vector3.zero,body-new Vector3(.03f,0,.03f));
                        volumeRaised++;
                        if (isCanteen && volumeCanopies.Contains(c) && volumeCanopies.Contains(n))
                        {
                            var head=end+Vector3.up*atmosphere.Drop;
                            var size=d==0?new Vector3(1.92f,1f,1.26f):new Vector3(.30f,1f,1.66f);
                            Place("CanteenCanopySplice",head,0,size);
                            var lid=Group(solids,"Continuous canteen hood",head,Quaternion.identity);
                            BoundsBox(lid,new Vector3(0,-.032f,0),new Vector3(size.x-.023f,.188f,size.z-.024f));
                        }
                    }
                }
            }

            // Template doors / corridors keep their original art; chamber identity
            // now comes from tiered fronts and distinct camera silhouettes.
            if(style.Deck==2 && style.Number==5) RefineDividerEdges(plan,solids,"OfficeStanchion",true);
            else if((style.Deck==1 && style.Number is 3 or 8 or 11) || (style.Deck==2 && style.Number is 1 or 13 or 15))
                RefineDividerEdges(plan,solids,(style.Deck==2 && style.Number is 13 or 15)?"AcousticFin":"OfficeStanchion",false);
        }

        private void RefineDividerEdges(DepartmentPlan plan,Transform solids,string form,bool compact)
        {
            var limit=compact?5:7;
            for(int c=0;c<plan.Floor.Length&&limit>0;c++)
            {
                if(!plan.Inside(c) || c/plan.Columns<2 || c/plan.Columns>=plan.Rows-2)continue;
                for(int d=0;d<2&&limit>0;d++)
                {
                    var n=plan.Neighbor(c,d);
                    if(!plan.Inside(n)||!plan.Closed(c,n))continue;
                    var dir=DepartmentRoom.Direction(d);
                    var center=new Vector3(plan.X(c),0,plan.Z(c))+dir*2;
                    var side=Vector3.Cross(Vector3.up,dir);
                    float height=compact?2.90f:3.72f;
                    for(int edge=-1;edge<=1;edge+=2)
                    {
                        var at=center+side*(1.55f*edge);
                        var yaw=d==0?0:90;
                        var body=Quaternion.Euler(0,yaw,0);
                        var skin=Group(solids,"Divider pier / existing closure",at,body);
                        Place(form,at,yaw,new Vector3(.90f,height,.67f));
                        BoundsBox(skin,Vector3.up*(height*.50f),new Vector3(.234f,height,.224f));
                        volumeModules++;
                    }
                    limit--;
                }
            }
        }

        private void DressVolumeStation(DepartmentPlan plan,DepartmentProp prop,string key,Vector3 at,Quaternion rot)
        {
            var style=plan.Program;
            if(style==null || !catalog.ContainsKey("LaboratoryMetrology"))return;
            var yaw=rot.eulerAngles.y;
            static bool Odd(int x)=>(x&1)!=0;
            void Set(string asset,Vector3 shift,Vector3? scale=null)
            {
                Place(asset,at+rot*shift,yaw,scale??Vector3.one);
                volumeFinDetail++;
            }
            if (style.Deck==1)
            {
                switch(style.Number)
                {
                    case 1 when key is "ReceptionCounter" or "StraightDesk":
                        Set("ReadingLampPair",new Vector3(.23f,1.15f,-.04f),new Vector3(.68f,.78f,.68f)); break;
                    case 5 when key=="PrototypingBench"&&!CareTheatreArtReady():
                        Set("TrainingProjection",new Vector3(0,.97f,.17f),new Vector3(1.02f,.91f,1f));break;
                    case 6 or 7 when key=="BoardTable"&&!catalog.ContainsKey("BreakStationUpgrade"):
                        Set("CoffeePlaceSettings",new Vector3(0,1.009f,0),null);break;
                    case 6 when key=="BreakStation"&&!catalog.ContainsKey("BreakStationUpgrade"):
                        Set("CoffeePlaceSettings",new Vector3(.25f,1.064f,-.15f),new Vector3(.62f,.70f,.67f));break;
                    case 13 when key=="LibraryBay" && !Odd(prop.Cell):
                        Set("ReadingLampPair",new Vector3(-.72f,2.025f,-.04f),new Vector3(.82f,.83f,.73f));break;
                    case 16 when key=="GardenIsland":
                        Set("AtriumRaisedHorticulture",new Vector3(0,.62f,.03f),new Vector3(.93f,1.06f,.92f));break;
                }
            }
            else
            {
                switch(style.Number)
                {
                    case 1 or 9 when key=="ConferenceSlab" && !Odd(prop.Cell):
                        Set("ReadingLampPair",new Vector3(.31f,1.025f,0),new Vector3(.90f,.83f,.85f));break;
                    case 2 when key=="GardenIsland"&&FitoutVisual(plan,prop,key)==key:
                        int row=prop.Cell/plan.Columns, col=prop.Cell%plan.Columns;
                        if(row>=plan.Rows*.44f && row<plan.Rows*.64f && Math.Abs(col-plan.Columns/2)<=1)
                        {
                            var s=volumeCanopies.Contains(prop.Cell)?.84f:1.04f;
                            Set("AtriumRaisedHorticulture",new Vector3(col<plan.Columns/2?-.21f:.20f,.67f,0),new Vector3(s,1.18f,s));
                        }
                        break;
                    case 16 when key=="GardenIsland"&&FitoutVisual(plan,prop,key)==key:
                        Set("AtriumRaisedHorticulture",new Vector3(0,.67f,0),new Vector3(1.14f,1.42f,1.11f));break;
                    case 5 when key=="RecordsBank":
                        if(catalog.ContainsKey("ArchiveRackCrown") && (prop.Cell%plan.Columns+1)%3 != 0)
                            Set("ArchiveRackCrown",Vector3.zero,Vector3.one);
                        // Removable furniture is returned before this stage. Reel faces stay on
                        // the fixed rack, not in mid-air above a rewound or destroyed cart.
                        if(catalog.ContainsKey("V04TapeDeck")){
                            for(int side=-1;side<=1;side+=2)
                                Place("V04TapeDeck",at+rot*new Vector3(0,1.30f,side*.389f),
                                    yaw+(side==1?180f:0f),new Vector3(1.13f,.91f,.6f));
                        }else if(!Odd(prop.Cell))
                            Set("ArchiveRollingLadder",new Vector3(.90f,.003f,-.27f),new Vector3(.86f,.91f,.85f));
                        break;
                    case 5 when key is "DispatchCart" or "Credenza":
                        if(!archiveIntakeStyled && catalog.ContainsKey("ArchiveIntakeControl")){
                            archiveIntakeStyled=true;
                            Set("ArchiveIntakeControl",new Vector3(0,key=="DispatchCart"?1.045f:1.028f,0),Vector3.one);
                        }else Set("ArchiveIndexInstrument",new Vector3(0,key=="DispatchCart"?1.045f:1.028f,0),new Vector3(.87f,.88f,.86f));
                        break;
                    case 7 when key=="LabIsland":
                        if(volumeCanopies.Contains(prop.Cell))
                            Set("LabVacuumStand",new Vector3(.03f,.975f,.00f),Vector3.one);
                        else if(prop.Cell%3==1)
                            Set("LaboratoryMetrology",new Vector3(0,.975f,0),new Vector3(.84f,.90f,.86f));
                        break;
                    case 12 when key=="ServicePod":
                        Set("ServiceJunction",new Vector3(.26f,1.17f,.12f),new Vector3(.90f,.87f,.93f));break;
                    case 14 when key=="PrototypingBench"&&FitoutVisual(plan,prop,key)==key:
                        Set("PrototypeSolderRig",new Vector3(.19f,.963f,.04f),Vector3.one);break;
                }
            }
        }



        private bool AnnexFacadeIdentity(DepartmentPlan plan,MeridianRoomVariant style,int face,int x,int z,int tier,Vector3 bottom,float yaw,float height,RoomKitPiece piece)
        {
            if(style.Deck!=2 || !catalog.ContainsKey("AnnexTransitApron"))return false;
            var scale=new Vector3(1,height/4f,1);
            if(style.Number==10)
            {
                if(tier==0&&face==0&&x==plan.Columns/2&&z>=2&&z<=plan.Rows/2 && piece==RoomKitPiece.WallA)
                {
                    // First visible face of the solid central mass. Everything behind
                    // this is still the exact old shell; signed arrows lead around it.
                    Place("AnnexTransitApron",bottom,yaw,scale);
                    var rot=Quaternion.Euler(0,yaw,0);
                    Sign(bottom+rot*new Vector3(-.69f,2.38f*scale.y,-.204f),yaw,"<size=58%>WEST / RECORDS</size>",.86f);
                    Sign(bottom+rot*new Vector3(.69f,2.38f*scale.y,-.204f),yaw,"<size=58%>EAST / OPERATIONS</size>",.86f);
                    return true;
                }
                if(tier>0&&z>=2&&z<plan.Rows-2&&piece==RoomKitPiece.WallA &&
                    (((face&1)!=0&&(z+x)%4==2) || face==0&&x==plan.Columns/2&&z<=plan.Rows/2))
                {
                    Place("AnnexTransitSideBay",bottom,yaw,scale);
                    return true;
                }
            }
            else if(style.Number==16&&(face&1)!=0&&tier>0&&piece==RoomKitPiece.WallB && z>=2&&z<plan.Rows-2&&z%3!=1)
            {
                // Make a single recognizable greenhouse edge with visibly joined
                // frames only where window bays already exist. Never cover opaque exits.
                Place("AnnexGreenhouseWindowCrown",bottom,yaw,scale);
                return true;
            }
            return false;
        }


        private static void RegisterOptionalOfficeLibrary(GameObject library)
        {
            if(!library)return;
            foreach(var f in library.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!f.sharedMesh||!f.sharedMesh.isReadable||f.sharedMesh.subMeshCount!=1)continue;
                var m=Axes*Matrix4x4.TRS(library.transform.localPosition,library.transform.localRotation,library.transform.localScale)
                      *library.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
                var raw=f.sharedMesh.bounds;var b=new Bounds(m.MultiplyPoint3x4(raw.center),Vector3.zero);
                for(int i=0;i<8;i++)
                    b.Encapsulate(m.MultiplyPoint3x4(raw.center+Vector3.Scale(raw.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
                if(!catalog.ContainsKey(f.name))catalog.Add(f.name,new Part{mesh=f.sharedMesh,toKit=m,box=b});
            }
        }

        private static bool ServiceArtReady()
        {
            if(catalog.ContainsKey("CopyStationUpgrade"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianServiceProps"));
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianServiceLOD"));
            return catalog.ContainsKey("CopyStationUpgrade");
        }

        private string ServiceArtVisual(DepartmentPlan plan,DepartmentProp prop,string baseKey,string visual)
        {
            if(plan.Program is not { Deck: 1 } style || style.Number is not (9 or 10 or 15) || !ServiceArtReady())return visual;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns,mid=plan.Columns/2;
            return style.Number switch
            {
                9 => baseKey switch
                {
                    "CopyStation" when z==3&&x<mid&&catalog.ContainsKey("CopyStationUpgradeLow")=>"CopyStationUpgradeLow",
                    "CopyStation" when (z is 2 or 3)&&x<mid=>"CopyStationUpgrade",
                    "CopyStation" when z is 2 or 3=>"PrintBindStation",
                    "DispatchCart"=>"PrintPaperCart",
                    _=>visual
                },
                10 => baseKey switch
                {
                    "MailSorter" when z==2&&x==1=>"MailSorterWallUpgrade",
                    "MailSorter"=>"MailParcelLocker",
                    "PrototypingBench" when z==4=>"MailPackingBench",
                    "DispatchCart"=>"MailRouteCart",
                    _=>visual
                },
                15 => baseKey switch
                {
                    "SupplyRack" when z==2&&x==4 =>"SupplyPalletRackUpgrade",
                    "SupplyRack" when z==2&&x==6 =>"SupplyGearRack",
                    "SupplyRack" when z==3&&x==4&&catalog.ContainsKey("SupplyPalletRackUpgradeLow") =>"SupplyPalletRackUpgradeLow",
                    "SupplyRack" when z==3&&x==6&&catalog.ContainsKey("SupplyGearRackLow") =>"SupplyGearRackLow",
                    "DispatchCart"=>"SupplyCageCart",
                    _=>visual
                },
                _=>visual
            };
        }

        private void DressService(DepartmentPlan plan,DepartmentProp prop,string key,string visual,Vector3 at,Quaternion rot)
        {
            if(plan.Program is not { Deck: 1 } style || style.Number is not (9 or 10 or 15)||!ServiceArtReady())return;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns;
            var yaw=rot.eulerAngles.y;
            if(visual=="MailPackingBench"&&((x+z)&1)==0&&catalog.ContainsKey("MailParcelTotes"))
            {
                Place("MailParcelTotes",at+rot*new Vector3(.77f,.953f,-.21f),yaw,new Vector3(.81f,.82f,.86f));
                volumeFinDetail++;
            }
            else if(style.Number==15&&key=="SupplyRack"&&z==3&&x is 4 or 6&&catalog.ContainsKey("SupplyIssueBoard"))
            {
                // A flush issue board is attached to one otherwise blank rear face;
                // old rack body remains cover, no collider for the wall trim.
                Place("SupplyIssueBoard",at+rot*new Vector3(0,.419f,.546f),yaw+180,new Vector3(.84f,.80f,.23f));
                volumeFinDetail++;
            }
            else if(visual=="SupplyGearRack"||visual=="SupplyPalletRackUpgrade"&&z==2)
            {
                Sign(at+rot*new Vector3(0,1.980f,-.541f),yaw,"<size=55%>ISSUE BAY / "+x.ToString("00")+"</size>",.98f);
                volumeFinDetail++;
            }
        }

        private bool ServiceWallIdentity(MeridianRoomVariant style,int face,int z,int tier,Vector3 bottom,float yaw,float h,RoomKitPiece piece)
        {
            if(style.Deck!=1||style.Number!=15||tier!=0||
               (face!=1||z!=2)&&(face!=3||z!=7)||piece!=RoomKitPiece.WallA||!ServiceArtReady()||!catalog.ContainsKey("SupplyIssueBoard"))return false;
            var rot=Quaternion.Euler(0,yaw,0);
            Place("SupplyIssueBoard",bottom+rot*new Vector3(-.25f,Mathf.Min(.99f,h*.24f),-.022f),yaw,Vector3.one);
            return true;
        }


        private static bool CareTheatreArtReady()
        {
            if(catalog.ContainsKey("TheatrePresentationBay"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianCareTheatre"));
            return catalog.ContainsKey("TheatrePresentationBay");
        }

        private string CareTheatreVisual(DepartmentPlan plan,DepartmentProp prop,string key,string existing)
        {
            if(plan.Program is not { Deck: 1 } style || style.Number is not (5 or 8) || !CareTheatreArtReady())return existing;
            int x=prop.Cell%plan.Columns;
            if(style.Number==5)return key switch
            {
                "PrototypingBench"=>"TheatrePresentationBay","LectureBank"=>"TheatreWorkSeat",_=>existing
            };
            return key switch
            {
                "ClinicCouch"=>x<plan.Columns/2?"ClinicExamSeat":"ClinicRecoverySeat",
                "ServicePod"=>"ClinicIntakeStation",
                "RadioTreated"=>"ClinicPrivacyScreen",
                _=>existing
            };
        }

        private void CareTheatreDesk(DepartmentPlan plan,DepartmentProp prop,string visual,Vector3 at,Quaternion rot)
        {
            var yaw=rot.eulerAngles.y;
            if(visual=="TheatrePresentationBay")
            {
                // Screen and two speakers are on the existing presentation island.
                // Keep projection matte and help the front guest see actual function.
                Sign(at+rot*new Vector3(0,2.758f,.198f),yaw,"<size=58%>MERIDIAN / INDUCTION</size>",1.68f);
                volumeFinDetail++;
            }
            else if(visual=="ClinicIntakeStation")
            {
                Sign(at+rot*new Vector3(0,.700f,-.591f),yaw,"<size=50%>OCCUPATIONAL HEALTH</size>",1.52f);
                volumeFinDetail++;
            }
        }

        private bool CareTheatreWallIdentity(MeridianRoomVariant style,int face,int z,int tier,Vector3 bottom,float yaw,float h,RoomKitPiece piece)
        {
            if(style.Deck!=1||style.Number!=8||tier!=0||(face&1)==0||z!=3||piece!=RoomKitPiece.WallA||
               !CareTheatreArtReady()||!catalog.ContainsKey("ClinicDutyBoard"))return false;
            var rot=Quaternion.Euler(0,yaw,0);
            var pos=bottom+rot*new Vector3(.28f,Mathf.Min(1.13f,h*.48f),-.060f);
            Place("ClinicDutyBoard",pos,yaw,Vector3.one);
            Sign(pos+rot*new Vector3(0,1.016f,-.102f),yaw,"<size=52%>EXAMINATION / INTAKE</size>",1.84f);
            return true;
        }

        // Existing shell backing is unchanged. Trim only projects a few cm past the existing
        // skin, is never considered low cover, and is omitted around the endwall aperture.
        internal void ProgrammeReveal(DepartmentPlan plan,int face,int x,int z,int tier,Vector3 bottom,float yaw,float height,RoomKitPiece piece)
        {
            if (plan.Program is not { } style || !catalog.ContainsKey("InteriorBayPilaster")) return;
            if (CivicAtriumReveal(plan,face,z,tier,bottom,yaw,height,piece)) return;
            if (LiftFittedTowerReveal(plan,face,x,z,tier,bottom,yaw,height,piece)) return;
            if (TransitStructureTrim(style,face,x,z,tier,bottom,yaw,piece)) return;
            if (AnnexFacadeIdentity(plan,style,face,x,z,tier,bottom,yaw,height,piece)) return;
            if (ServiceWallIdentity(style,face,z,tier,bottom,yaw,height,piece)) return;
            if (CareTheatreWallIdentity(style,face,z,tier,bottom,yaw,height,piece)) return;
            if (ProgrammeWallUtility(style,face,x,z,tier,bottom,yaw,height,piece)) return;
            if (PersonnelIdentityWall(style,face,x,z,tier,bottom,yaw,height,piece)) return;
            if (WatchCentreWall(style,face,x,z,tier,bottom,yaw,height,piece)) return;
            if ((face & 1)==0 || z<2 || z>=plan.Rows-2) return;
            bool upper=tier>0;
            bool opaque=piece==RoomKitPiece.WallA;
            var scale=new Vector3(1,height/4f,1);
            if(style.Deck==2 && style.Number==2 && upper && !opaque && ((z+face)&1)==0)
            {
                Place("AtriumOfficeOutline",bottom,yaw,scale);
                return;
            }
            if(!opaque)return;
            if(style.Deck==1 && style.Number==5 && (upper && z%3!=0 || !upper && face==3 && z%3==1))
            {
                Place("TheatreAcousticBoard",bottom,yaw,scale);
                return;
            }
            if(style.Deck==2 && style.Number==5 && (z%4==2 || upper && z%5==1))
            {
                // Inset cassette ends and thin rail read as the head of the actual
                // archive bank. No fake room/mannequin or alternate spawn behind it.
                Place("RecordsServiceAlcove",bottom,yaw,scale);
                return;
            }
            var want = style.Deck==1 && style.Number is 1 or 2 or 5 or 6 or 13 ||
                       style.Deck==2 && style.Number is 2 or 5 or 7 or 10;
            if(!want || (z+2*face)%4!=2)return;
            var q=Quaternion.Euler(0,yaw,0);
            Place("InteriorBayPilaster",bottom+q*new Vector3(.94f,0,0),yaw,scale);
        }


        private string FitoutVisual(DepartmentPlan plan,DepartmentProp prop,string baseKey)
        {
            if(plan.Program is not { } style || !catalog.ContainsKey("BreakStationUpgrade")) return baseKey;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns;
            var replacement=baseKey;
            if(style.Deck==1 && style.Number==6)
            {
                replacement=baseKey switch
                {
                    "BreakStation" when z==4 => "BreakStationUpgrade",
                    "BreakStation" when z==5 => "CanteenDishHutch",
                    "BreakStation" => "CafeteriaServeEnd",
                    "CanteenLine" when z is 2 or 3 or 5 => "CanteenLineUpgrade",
                    "WaitBench" when z==2 => "CafeteriaWindowRail",
                    "WaitBench" when x>plan.Columns/2 => "CanteenTrayReturn",
                    "WaitBench" => "CafeteriaBoothSeat",
                    _=>baseKey
                };
            }
            else if(style.Deck==1 && style.Number==7 && baseKey=="BreakStation")
            {
                replacement=z<=2?"BreakStationUpgrade":z==3?"CafeteriaServeEnd":"CanteenDishHutch";
            }
            else if(style.Deck==2 && style.Number==2)
            {
                if(baseKey=="GardenIsland") replacement=z==2?"AtriumColumnGarden":z is 5 or 6 && x!=plan.Columns/2?"AtriumIslandSeat":baseKey;
                else if(baseKey=="WaitBench")
                    replacement=z==2?(x<plan.Columns/2?"AtriumConciergeStation":"AtriumDirectoryConsole"):
                        z<=4?(x<plan.Columns/2?"AtriumLoungeSpan":"AtriumConciergeStation"):
                        x<plan.Columns/2?"AtriumLoungeSpan":"AtriumMediaCredenza";
            }
            if(style.Deck==2 && catalog.ContainsKey("AnnexServerStack"))
            {
                if(style.Number==2&&replacement=="AtriumConciergeStation"&&z>=4&&x>plan.Columns/2)
                    replacement="AnnexAtriumPavilion";
                else if(style.Number==3&&baseKey=="RelayConsole")
                    replacement="AnnexDispatchConsole";
                else if(style.Number==6&&baseKey=="ServerBlade")
                    replacement="AnnexServerStack";
                else if(style.Number==16&&baseKey=="GardenIsland"&&((x+z)%3!=0))
                    replacement="AnnexGreenhouseClump";
            }
            replacement=ServiceArtVisual(plan,prop,baseKey,replacement);
            replacement=CareTheatreVisual(plan,prop,baseKey,replacement);
            replacement=SignalCheckpointVisual(plan,prop,baseKey,replacement);
            replacement=AssemblyVisual(plan,prop,baseKey,replacement);
            replacement=TransitStructureVisual(plan,prop,baseKey,replacement);
            replacement=ConservatoryServiceVisual(plan,prop,baseKey,replacement);
            replacement=PersonnelIdentityVisual(plan,prop,baseKey,replacement);
            replacement=DocumentCustodyVisual(plan,prop,baseKey,replacement);
            replacement=StaffGardenSpecimenVisual(plan,prop,baseKey,replacement);
            replacement=PowerServiceBankVisual(plan,prop,baseKey,replacement);
            replacement=WatchCentreVisual(plan,prop,baseKey,replacement);
            return catalog.ContainsKey(replacement)?replacement:baseKey;
        }

        private bool FitoutOpaqueBoxes(string visual,Transform marker)
        {
            if(visual=="V04RotaryConverter"){
                BoundsBox(marker,new Vector3(0,.165f,0),new Vector3(3.54f,.33f,1.88f));
                BoundsBox(marker,new Vector3(-1.22f,1.19f,0),new Vector3(.80f,1.30f,1.25f));
                BoundsBox(marker,new Vector3(-.69f,1.19f,0),new Vector3(.43f,.78f,.76f));
                BoundsBox(marker,new Vector3(.49f,1.19f,0),new Vector3(1.95f,1.48f,1.44f));
                BoundsBox(marker,new Vector3(.51f,2.025f,0),new Vector3(.71f,.27f,.54f));return true;
            }
            if(TransitStructureOpaqueBoxes(visual,marker))return true;
            if(ConservatoryServiceBoxes(visual,marker))return true;
            void B(float x,float y,float z,float w,float h,float d)=>BoundsBox(marker,new Vector3(x,y,z),new Vector3(w,h,d));
            // Replacement parts with a new geometry envelope use their authored
            // plinths/backs/rails. Hollow shelving and plants are not filled boxes.
            switch(visual)
            {
                case "TheatrePresentationBay":
                    B(0,.493f,-.026f,3.151f,.791f,.958f);
                    B(0,.937f,-.026f,3.242f,.080f,1.103f);
                    foreach(float x in new[]{-1.436f,1.436f})B(x,1.984f,.320f,.259f,1.970f,.282f);
                    return true;  // high presentation screen is registered by ProgrammeArchitecture
                case "ClinicIntakeStation":
                    B(0,.563f,0,2.476f,1.098f,1.002f);
                    B(.812f,1.359f,.151f,.612f,.439f,.107f);
                    return true;
                case "CafeteriaBoothSeat":
                    B(0,.255f,.058f,1.745f,.482f,.581f);
                    B(0,.505f,-.020f,1.676f,.130f,.601f);
                    B(0,.809f,.238f,1.792f,.575f,.154f);return true;
                case "CafeteriaWindowRail":
                    B(0,1.065f,0,2.77f,.087f,.665f);
                    foreach(float x in new[]{-1.245f,0f,1.245f})B(x,.396f,.218f,.058f,.735f,.057f);
                    return true;
                case "CafeteriaServeEnd":
                    B(0,.493f,0,.852f,.916f,.645f);
                    B(0,.978f,0,.901f,.076f,.706f);return true;
                case "CanteenDishHutch":
                    B(0,1.052f,.248f,1.292f,2.07f,.054f);
                    foreach(float x in new[]{-.69f,.69f})B(x,1.039f,0,.085f,2.050f,.529f);
                    foreach(float y in new[]{.16f,.65f,1.076f,1.478f,1.92f})B(0,y,0,1.438f,.058f,.568f);
                    return true;
                case "CanteenTrayReturn":
                    B(0,.502f,.207f,1.038f,.978f,.116f);
                    B(0,.234f,-.025f,.85f,.392f,.410f);
                    foreach(float x in new[]{-.48f,.48f})B(x,.552f,0,.126f,1.070f,.501f);
                    B(0,1.082f,.031f,1.081f,.094f,.524f);return true;
                case "AtriumLoungeSpan":
                    foreach(float x in new[]{-.80f,0f,.80f}){
                        B(x,.505f,-.013f,.742f,.117f,.541f);
                        B(x,.792f,.221f,.736f,.406f,.135f);
                    }
                    B(1.397f,.507f,-.013f,.380f,.049f,.507f);
                    B(1.401f,.260f,-.014f,.203f,.476f,.282f);
                    return true;
                case "AtriumConciergeStation":
                    B(0,.475f,0,2.993f,.928f,.568f);
                    B(0,.967f,0,3.151f,.081f,.628f);return true;
                case "AnnexAtriumPavilion":
                    B(0,.471f,-.176f,3.027f,.910f,.657f);
                    B(0,.949f,-.176f,3.177f,.082f,.775f);
                    foreach(float x in new[]{-1.444f,1.444f})B(x,1.21f,.490f,.190f,2.386f,.244f);
                    B(0,2.447f,.099f,3.225f,.244f,1.178f);
                    return true;
                case "AtriumDirectoryConsole":
                    B(0,.048f,0,.719f,.088f,.494f);B(0,.631f,.087f,.219f,1.114f,.225f);
                    for(int i=0;i<5;i++)B(0,1.06f+i*.116f,-.194f+i*.0418f,.704f,.119f,.088f);
                    return true;
                case "AtriumMediaCredenza":
                    B(0,.470f,0,2.747f,.916f,.688f);
                    B(0,.989f,0,2.803f,.064f,.741f);return true;
                case "AtriumColumnGarden":
                    B(0,.402f,0,.783f,.790f,.653f);return true;
            }
            return false; // CanteenLine/BreakStation upgrades, island: keep their identical base solids.
        }

        private void DressFitout(DepartmentPlan plan,DepartmentProp prop,string baseKey,string visual,Vector3 at,Quaternion rot)
        {
            if(plan.Program is not { } style || !catalog.ContainsKey("BreakStationUpgrade"))return;
            int z=prop.Cell/plan.Columns,x=prop.Cell%plan.Columns;
            float yaw=rot.eulerAngles.y;
            DressService(plan,prop,baseKey,visual,at,rot);
            CareTheatreDesk(plan,prop,visual,at,rot);
            DressSignalCheckpoint(plan,prop,visual,at,rot);
            DressAssembly(plan,prop,visual,at,rot);
            DressTransitStructure(visual,at,rot);
            DressConservatoryService(visual,at,rot);
            DressPersonnelIdentity(visual,at,rot);
            DressDocumentCustody(visual,at,rot);
            DressPowerServiceBank(visual,at,rot);
            DressWatchCentreStation(visual,at,rot);
            if(visual=="AnnexAtriumPavilion")
            {
                Sign(at+rot*new Vector3(0,2.468f,-.581f),yaw,"<size=58%>MERIDIAN / VISITOR SERVICES</size>",2.80f);
                if(taskLights.Count<8){
                    var lamp=at+rot*new Vector3(0,2.229f,-.11f);
                    taskLights.Add(new Vector4(lamp.x,lamp.y,lamp.z,3.48f));
                }
                volumeFinDetail++;
            }
            else if(visual=="AnnexDispatchConsole"&&(x+z)%3==1)
            {
                Sign(at+rot*new Vector3(0,1.30f,.464f),yaw+180,"<size=58%>DISPATCH  /  "+(x+z).ToString("00")+"</size>",.98f);
                volumeFinDetail++;
            }
            else if(visual=="AnnexServerStack"&&(x+z)%3==1)
            {
                Sign(at+rot*new Vector3(0,2.106f,.561f),yaw+180,"<size=48%>RELAY  •  "+(x+z).ToString("00")+"</size>",.92f);
                volumeFinDetail++;
            }
            else if(style.Deck==1 && style.Number is 6 or 7 && baseKey=="BoardTable")
            {
                var asset=((x+z)%3) switch {0=>"CanteenPorcelainGroup",1=>"CanteenCondimentCrate",_=>"CanteenThermosService"};
                Place(asset,at+rot*new Vector3(x%2==0?-.63f:.45f,1.009f,-.17f),yaw,Vector3.one);
                volumeFinDetail++;
            }
            else if(style.Deck==1&&style.Number==6&&visual=="CanteenLineUpgrade"&&z==3)
            {
                Place("CanteenTrayStacks",at+rot*new Vector3(.74f,1.129f,-.369f),yaw,Vector3.one);volumeFinDetail++;
            }
            else if(style.Deck==1 && style.Number is 1 or 2 or 3 && baseKey is "ReceptionCounter" or "PairedDesks" && x%3==1 && z%2==0)
            {
                var atTop=baseKey=="ReceptionCounter"?1.141f:.838f;
                Place("OfficeDeskTelephone",at+rot*new Vector3(-.84f,atTop,-.25f),yaw,Vector3.one);volumeFinDetail++;
            }
        }



        // Perimeter is a second art layer. A room with records should not expose
        // the same two storeys of identical blinds as a public dining room.
        internal RoomKitPiece ProgrammeFacade(DepartmentPlan plan,int face,int x,int z,int tier,RoomKitPiece baseline)
        {
            if(plan.Program is not { } v || !catalog.ContainsKey("CeilingHangers")) return baseline;
            bool longitudinal=(face&1)!=0;
            bool east=face==1;
            var along=longitudinal?z:x;
            var lower=tier==0;
            var count=longitudinal?plan.Rows:plan.Columns;
            if(along==0||along==count-1)return RoomKitPiece.WallA;
            bool window;
            if(v.Deck==1)
            {
                window=v.Number switch
                {
                    1 => lower&&longitudinal&&(along>1&&along<count-2)&&(along%5!=4),
                    2 => lower&&longitudinal&&(east?along%6!=4:along%5 is 1 or 2),
                    3 or 11 => lower&&longitudinal&&along%5 is 1 or 2,
                    4 => lower&&longitudinal&&along%6==2,
                    5 => lower&&east&&longitudinal&&along>2&&along<count-2&&along%4 is 1 or 2,
                    6 or 7 => lower&&longitudinal&&(east?along%5!=4:along%4==1),
                    8 => lower&&longitudinal&&along%5==2,
                    9 or 10 or 14 or 15 => lower&&longitudinal&&along%5==1,
                    12 => lower&&longitudinal&&along%4 is 1 or 2,
                    13 => lower&&longitudinal&&(east?along%5 is 1 or 2:along%5==4),
                    16 => longitudinal&&(lower?along%5!=4:along%4==1),
                    _=>baseline==RoomKitPiece.WallB
                };
            }
            else
            {
                window=v.Number switch
                {
                    1 or 9 => lower&&longitudinal&&(east?along%5 is 1 or 2 or 3:along%5==2),
                    2 => longitudinal&&(lower?along%4 is 1 or 2:along%6!=0),
                    3 or 14 => longitudinal&&(lower?along%5 is 1 or 2:along%4 is 1 or 2),
                    4 or 5 or 6 or 15 => lower&&longitudinal&&along%6==1,
                    7 => lower&&longitudinal&&along%5 is 1 or 2,
                    8 or 11 => longitudinal&&(lower?along%6==3:along%5 is 1 or 2),
                    10 or 16 => longitudinal&&(lower?along%6!=4:along%5!=4),
                    12 => lower&&longitudinal&&along%6==2,
                    13 => lower&&longitudinal&&along%5 is 1 or 2 or 3,
                    _=>baseline==RoomKitPiece.WallB
                };
            }
            // Fewer glass rows also leaves room for working local daylight,
            // instead of filling the scene with uniform fake emissive windows.
            return window?RoomKitPiece.WallB:RoomKitPiece.WallA;
        }

    }
}

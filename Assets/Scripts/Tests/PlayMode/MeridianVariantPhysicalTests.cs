using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Obj=UnityEngine.Object;
namespace Overtime.Tests
{
    // Tests built physical program geometry using actual encounter prefabs, never a hand-built test floor.
    public sealed class MeridianVariantPhysicalTests
    {
        [TestCase(1,4,102,83)]
        [TestCase(2,2,95,85)]
        public void LargeWingUsesRealAreaAndForcesATurn(int deck,int index,int previousFloor,int previousWalkable)
        {
            var v=MeridianVariantCatalog.Get(deck,index);
            var cells=Enumerable.Range(0,v.CellCount);
            Assert.That(cells.Count(c=>v.FloorAt(c%v.Columns,c/v.Columns)),Is.InRange(previousFloor*2,previousFloor*3));
            Assert.That(cells.Count(v.IsFree),Is.InRange(previousWalkable*2,previousWalkable*3));
            Assert.That(Enumerable.Range(2,v.Rows-4).Any(z=>!v.FloorAt(v.Columns/2,z)),Is.True,"No straight box route");
            Assert.That(v.TwoRoutes(),Is.True,"At least two independent routes");
            if(deck==2)Assert.That(v.Upper.Kind,Is.Not.EqualTo(MeridianUpperKind.None));
        }
        [UnityTest] public IEnumerator LargeWingPhysicalTheatre()=>Run(1,4,5,99173);
        [UnityTest] public IEnumerator LargeWingPhysicalDispatch()=>Run(2,2,3,99173);
        [UnityTest] public IEnumerator LargeWingLiveTheatre()=>LiveWing(1,4,82741);
        [UnityTest] public IEnumerator LargeWingLiveDispatch()=>LiveWing(2,2,82741);
        private IEnumerator LiveWing(int deck,int index,int seed)
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);yield return null;
            var route=Obj.FindAnyObjectByType<SectorRoute>();var director=Obj.FindAnyObjectByType<TemporalDirector>();
            var player=director.ControlledPlayer;player.enabled=false;director.ExecutorTestInvulnerable=true;
            Assert.That(route.DebugTravelProgramme(deck,index,seed),Is.True);
            float limit=Time.realtimeSinceStartup+30f;
            while(route.Transferring && Time.realtimeSinceStartup<limit){director.Advance(.05d,default);yield return null;}
            Assert.That(route.Transferring,Is.False);
            var room=route.ActiveRoom;var p=room.GetComponent<DepartmentRoom>().Plan;
            Assert.That(p.Program,Is.SameAs(MeridianVariantCatalog.Get(deck,index)));
            player.PlaceAt(room.transform.TransformPoint(0,.89f,4.15f),room.transform.rotation);
            Physics.SyncTransforms();director.Advance(0d,default);
            Assert.That(route.Current.State,Is.EqualTo(EncounterState.Active));
            Assert.That(route.Current.ActiveEnemies,Is.GreaterThan(0));
            if(!System.IO.File.Exists("Temp/LargeWingCapture.flag"))yield break;
            IEnumerator Photo(string title,Vector3 where,Vector3 heading)
            {
                player.PlaceAt(room.transform.TransformPoint(where),Quaternion.LookRotation(room.transform.TransformDirection(heading),room.transform.up));
                Physics.SyncTransforms();
                for(int i=0;i<4;i++){director.Advance(.015d,default);yield return null;}
                yield return new WaitForEndOfFrame();
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                try{System.IO.Directory.CreateDirectory("Builds/Forum-QA/V02");
                    System.IO.File.WriteAllBytes("Builds/Forum-QA/V02/"+title+".png",shot.EncodeToPNG());}
                finally{Obj.Destroy(shot);}
            }
            if(deck==1){
                yield return Photo("theatre-promenade",new Vector3(-21f,.9f,15f),new Vector3(.06f,.02f,1));
                yield return Photo("theatre-auditorium",new Vector3(-2f,.9f,64.5f),new Vector3(.39f,.08f,-1f));
            }else{
                yield return Photo("dispatch-court",new Vector3(8f,.9f,7f),new Vector3(.49f,.07f,1));
                yield return Photo("dispatch-balcony",new Vector3(20f,3.7f,30f),new Vector3(.04f,-.14f,-1));
            }
        }
        [UnityTest] public IEnumerator FloorOnePhysicalWorkfloor()=>Run(1,1,2,82741);
        [UnityTest] public IEnumerator FloorOnePhysicalCanteen()=>Run(1,5,6,99173);
        [UnityTest] public IEnumerator FloorOnePhysicalCommons()=>Run(1,6,7,82741);
        [UnityTest] public IEnumerator FloorOneRouteSequence()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);yield return null;
            var route=Obj.FindAnyObjectByType<SectorRoute>();var n=route.Plan.At(0)[0];
            Assert.That(n.Room.Id,Is.EqualTo("checkpoint"));
            Assert.That(n.Interior?.Program?.Number,Is.EqualTo(1),"Start in the actual reception forum");
            Assert.That(n.AllowsEnemyShields,Is.False);
            Assert.That(n.Room.Variants[n.Variant].Markers.Length,Is.InRange(3,4));
            for(int d=1;d<=6;d++) foreach(var node in route.Plan.At(d)){
                if(node.Interior?.Program==null) continue; // Authored gates / quiet encounters are not swapped.
                int number=node.Interior.Program.Number;
                Assert.That(d<=3?new[]{2,3,9,10,11,13}.Contains(number):
                    d<=5?new[]{6,7}.Contains(number):new[]{2,5,12,16}.Contains(number),Is.True,node.Title+" at "+d);
            }
        }
        [Category("MeridianBaseLook")] [UnityTest] public IEnumerator FloorOneLiveGroups()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);yield return null;
            var route=Obj.FindAnyObjectByType<SectorRoute>();var director=Obj.FindAnyObjectByType<TemporalDirector>();
            var player=director.ControlledPlayer;player.enabled=false;director.ExecutorTestInvulnerable=true;
            foreach(var index in new[]{0,1,5,6,4}){
                if(index!=0) Assert.That(route.DebugTravelProgramme(1,index,82741),Is.True);
                float limit=Time.realtimeSinceStartup+30f;
                while(route.Transferring&&Time.realtimeSinceStartup<limit){director.Advance(.05d,default);yield return null;}
                var room=route.ActiveRoom;var p=room.GetComponent<DepartmentRoom>().Plan;
                Assert.That(p.Program.Number,Is.EqualTo(index+1));
                var art=room.GetComponentInChildren<MeridianOfficeInterior>();
                string key=index switch {0=>"ForumConciergeRaft",1=>"V03ProjectPinboard",4=>"V03ConferenceScreen",_=>"V03CanteenMenu"};
                Assert.That(art.Modules(key),Is.Positive,p.Program.Title+" missing imported identity");
                bool lookGate=System.IO.File.Exists("Temp/MeridianLookCapture.flag");
                if(!lookGate && !System.IO.File.Exists("Temp/FloorOneCapture.flag"))continue;
                var photoDir=lookGate?"Builds/Forum-QA/V05/after":"Builds/Forum-QA/V03";
                // Walkable first-person camera positions; HUD, lighting and in-world enemies remain visible.
                Vector3 where=index switch {1=>new Vector3(-3,.89f,8),5=>new Vector3(-3,.89f,9),
                    6=>new Vector3(-3,.89f,7),4=>new Vector3(-2,.89f,64.5f),_=>new Vector3(-3,.89f,5)};
                Vector3 look=index switch {1=>new Vector3(-.43f,.04f,1),5=>new Vector3(.65f,.06f,1),
                    6=>new Vector3(.31f,.035f,1),4=>new Vector3(.36f,.06f,-1),_=>new Vector3(.2f,.055f,1)};
                IEnumerator Photograph(string suffix,Vector3 position,Vector3 direction){
                    player.PlaceAt(room.transform.TransformPoint(position),Quaternion.LookRotation(room.transform.TransformDirection(direction),room.transform.up));
                    Physics.SyncTransforms();
                    for(int i=0;i<5;i++){director.Advance(.015d,default);yield return null;}
                    yield return new WaitForEndOfFrame();var pic=ScreenCapture.CaptureScreenshotAsTexture();
                    try{System.IO.Directory.CreateDirectory(photoDir);
                        System.IO.File.WriteAllBytes(photoDir+"/"+p.Program.Id+suffix+".png",pic.EncodeToPNG());}
                    finally{Obj.Destroy(pic);}
                }
                yield return Photograph("",where,look);
                if(index==1)yield return Photograph("-workstations",new Vector3(-18.7f,.89f,23),new Vector3(-.44f,.025f,1));
                if(index==5)yield return Photograph("-dining-court",new Vector3(15.5f,.89f,62),new Vector3(-.93f,.025f,-.5f));
            }
        }
        [UnityTest] public IEnumerator DiningBoothBreaksAndRewinds()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);yield return null;
            var route=Obj.FindAnyObjectByType<SectorRoute>();var director=Obj.FindAnyObjectByType<TemporalDirector>();
            director.ControlledPlayer.enabled=false;director.ExecutorTestInvulnerable=true;
            Assert.That(route.DebugTravelProgramme(1,5,82741),Is.True);
            float limit=Time.realtimeSinceStartup+30f;
            while(route.Transferring && Time.realtimeSinceStartup<limit){director.Advance(.05d,default);yield return null;}
            Assert.That(route.Transferring,Is.False);
            var room=route.ActiveRoom;var damage=room.GetComponentInChildren<TemporalDestructionRoom>();
            var booth=room.GetComponentsInChildren<TemporalBreakable>().First(b=>b.OptionalProp && b.name.EndsWith("WaitBench") &&
                b.Parts[0].Visuals[0].GetComponent<MeshFilter>()?.sharedMesh?.name.EndsWith("CafeteriaBoothSeat")==true);
            var part=booth.Parts[0];var hit=part.Receivers[0];
            for(int i=0;i<30;i++)director.Advance(.02d,default);
            damage.Capture(2);
            Assert.That(TemporalDestructionRoom.Impact(director,hit,hit.bounds.center,Vector3.up,Vector3.down,100),Is.True);
            Assert.That(hit.enabled||part.Visuals[0].enabled,Is.False);
            damage.Restore(2);damage.Present(director.WorldTimeline,TemporalMode.Normal,false);
            Assert.That(hit.enabled&&part.Visuals[0].enabled,Is.True);
        }
        [UnityTest] public IEnumerator Admin01()=>Run(1,0,1,82741);
        [UnityTest] public IEnumerator Admin01ForumVisitorFurnitureBreaksAndRewinds()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route=Obj.FindAnyObjectByType<SectorRoute>();
            var director=Obj.FindAnyObjectByType<TemporalDirector>();
            var player=director.ControlledPlayer;
            player.enabled=false;
            director.ExecutorTestInvulnerable=true;
            Assert.That(route.DebugTravelForum(),Is.True);
            float limit=Time.realtimeSinceStartup+15f;
            while(route.Transferring && Time.realtimeSinceStartup<limit){director.Advance(.05d,default);yield return null;}
            Assert.That(route.Transferring,Is.False);
            var room=route.ActiveRoom;
            Assert.That(room.GetComponent<DepartmentRoom>().Plan.Program.Id,Is.EqualTo("office-1-reception"));
            var benches=room.GetComponentsInChildren<TemporalBreakable>().Where(x=>x.OptionalProp && x.name.EndsWith("WaitBench")).ToArray();
            Assert.That(benches.Length,Is.GreaterThanOrEqualTo(5));
            var part=benches[0].Parts[0];var chair=part.Receivers[0];
            var fracture=room.GetComponentInChildren<TemporalDestructionRoom>();
            for(int i=0;i<30;i++)director.Advance(.02d,default);
            fracture.Capture(2);
            Assert.That(TemporalDestructionRoom.Impact(director,chair,chair.bounds.center,Vector3.up,Vector3.down,100),Is.True);
            Assert.That(chair.enabled || part.Visuals[0].enabled,Is.False);
            fracture.Restore(2);
            fracture.Present(director.WorldTimeline,TemporalMode.Normal,false);
            Assert.That(chair.enabled && part.Visuals[0].enabled,Is.True);

            if(!System.IO.File.Exists("Temp/ForumCapture.flag"))yield break;
            var dir="Builds/Forum-QA/V01b";
            System.IO.Directory.CreateDirectory(dir);
            IEnumerator Photo(string title,Vector3 where,Vector3 heading)
            {
                player.PlaceAt(room.transform.TransformPoint(where),Quaternion.LookRotation(room.transform.TransformDirection(heading),room.transform.up));
                Physics.SyncTransforms();
                for(int i=0;i<5;i++){director.Advance(.015d,default);yield return null;}
                yield return new WaitForEndOfFrame();
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                try{System.IO.File.WriteAllBytes(dir+"/forum-"+title+".png",shot.EncodeToPNG());}
                finally{Obj.Destroy(shot);}
            }
            yield return Photo("entry",new Vector3(0,.91f,2),new Vector3(-.25f,0,1));
            yield return Photo("gallery",new Vector3(7,3.62f,34),new Vector3(-.49f,-.08f,-1));
            yield return Photo("lounge",new Vector3(19,.91f,43),new Vector3(-.47f,0,-1));
        }
        [UnityTest] public IEnumerator Admin02()=>Run(1,1,2,99173);
        [UnityTest] public IEnumerator Admin03()=>Run(1,2,3,82741);
        [UnityTest] public IEnumerator Admin04()=>Run(1,3,4,99173);
        [UnityTest] public IEnumerator Admin05()=>Run(1,4,5,82741);
        [UnityTest] public IEnumerator Admin06()=>Run(1,5,6,99173);
        [UnityTest] public IEnumerator Admin07()=>Run(1,6,7,82741);
        [UnityTest] public IEnumerator Admin08()=>Run(1,7,8,99173);
        [UnityTest] public IEnumerator Admin09()=>Run(1,8,9,82741);
        [UnityTest] public IEnumerator Admin10()=>Run(1,9,10,99173);
        [UnityTest] public IEnumerator Admin11()=>Run(1,10,11,82741);
        [UnityTest] public IEnumerator Admin12()=>Run(1,11,12,99173);
        [UnityTest] public IEnumerator Admin13()=>Run(1,12,13,82741);
        [UnityTest] public IEnumerator Admin14()=>Run(1,13,14,99173);
        [UnityTest] public IEnumerator Admin15()=>Run(1,14,15,82741);
        [UnityTest] public IEnumerator Admin16()=>Run(1,15,16,99173);
        [UnityTest] public IEnumerator Operations01()=>Run(2,0,1,82741);
        [UnityTest] public IEnumerator Operations02()=>Run(2,1,2,99173);
        [UnityTest] public IEnumerator Operations03()=>Run(2,2,3,82741);
        [UnityTest,Category("MeridianOperationsFloor")] public IEnumerator Operations04()=>Run(2,3,4,99173);
        [UnityTest,Category("MeridianOperationsFloor")] public IEnumerator Operations05()=>Run(2,4,5,82741);
        [UnityTest] public IEnumerator Operations06()=>Run(2,5,6,99173);
        [UnityTest] public IEnumerator Operations07()=>Run(2,6,7,82741);
        [UnityTest,Category("MeridianOperationsFloor")] public IEnumerator Operations08()=>Run(2,7,8,99173);
        [UnityTest] public IEnumerator Operations09()=>Run(2,8,9,82741);
        [UnityTest,Category("MeridianOperationsFloor")] public IEnumerator Operations10()=>Run(2,9,10,99173);
        [UnityTest] public IEnumerator Operations11()=>Run(2,10,11,82741);
        [UnityTest] public IEnumerator Operations12()=>Run(2,11,12,99173);
        [UnityTest] public IEnumerator Operations13()=>Run(2,12,13,82741);
        [UnityTest] public IEnumerator Operations14()=>Run(2,13,14,99173);
        [UnityTest] public IEnumerator Operations15()=>Run(2,14,15,82741);
        [UnityTest] public IEnumerator Operations16()=>Run(2,15,16,99173);
        private IEnumerator Run(int deck,int first,int end,int seed)
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);yield return null;
            var route=Obj.FindAnyObjectByType<SectorRoute>();var director=Obj.FindAnyObjectByType<TemporalDirector>();
            var templates=deck==1?new[]{"cargo","tactical","inspection-maze","power","junction","transit"}:
                      new[]{"annex-index","annex-audit","annex-vault","annex-cold","annex-dispatch"};
            // Deck 2 definitions are composed for this live campaign, not stored in the serialized source library.
            var all=route.DebugLibrary.Concat(Enumerable.Range(0,route.Plan.Count).SelectMany(i=>route.Plan.At(i)).Select(x=>x.Room));
            var available=all.Where(x=>templates.Contains(x.Id)).GroupBy(x=>x.Id).Select(x=>x.First()).ToArray();Assert.That(available.Length,Is.GreaterThanOrEqualTo(2));
            for(int idx=first;idx<end;idx++){
                var v=MeridianVariantCatalog.Get(deck,idx);var label=v.Id;v.Validate();
                var def=available[idx%available.Length];var n=new RouteNode(88+idx,4,def,0,RoomReward.AmmunitionCache,deck);
                n.Interior=new DepartmentRecipe(v,RoomRandom.Mix(seed,idx,777*deck));
                var room=Obj.Instantiate(def.Prefab,new Vector3(179,12,375),Quaternion.Euler(0,90,0));
                try{
                    MeridianHall.Fit(room,n,seed,director,deck==1?-1f:.73f);
                    room.Encounter.Gate.SetOpen(true,true);room.SetArrivalSeal(false);
                    Physics.SyncTransforms();yield return null;
                    var dep=room.GetComponent<DepartmentRoom>();var p=n.Interior.Plan;var basis=room.transform;
                    var art=room.GetComponentInChildren<MeridianOfficeInterior>();
                    Assert.That(dep!=null&&art!=null&&p.Program==v,Is.True,label+" binding");
                    Assert.That(art.Groups,Is.GreaterThanOrEqualTo(p.Props.Count),label+" station count");
                    Assert.That(art.CoverBoxes,Is.GreaterThanOrEqualTo(p.Props.Count),label+" physical fixtures");
                    Assert.That(art.Modules("FloorTile"),Is.GreaterThanOrEqualTo(p.CoreCount),label);
                    Assert.That(art.Modules("WindowBay")>0&&art.Modules("Louver")>0,Is.True,label+" office materials");
                    if(v.IsWing){
                        Assert.That(art.Modules(deck==2?"ForumGalleryFascia":idx==4?"ForumWayfinding":idx==1?"V03ProjectPinboard":"V03CanteenMenu"),Is.GreaterThan(0),label+" wing landmark");
                        // The re-entrant face is actual structure, not an impassable prop or a visual-only plane.
                        int mid=v.Columns/2;int row=Enumerable.Range(2,v.Rows-4).First(z=>!v.FloorAt(mid,z));
                        var face=basis.TransformPoint(new Vector3(p.X(mid),2f,row*DepartmentPlan.Pitch-1.6f));
                        Assert.That(Physics.Raycast(face,basis.forward,out var wall,2f,1,QueryTriggerInteraction.Ignore) &&
                            DepartmentRoom.IsRoomWall(wall,basis,p),Is.True,label+" structural re-entrant wall");
                        Assert.That(Physics.Raycast(face,basis.up,out var ceiling,p.Height,1,QueryTriggerInteraction.Ignore) &&
                            Vector3.Dot(ceiling.normal,-basis.up)>.99f,Is.True,label+" solid ceiling");
                    }
                    if(deck==1 && idx==0){
                        Assert.That(p.CoreCount,Is.GreaterThanOrEqualTo(145),"Reception must have a real return wing");
                        Assert.That(p.Floor.Any(cell=>!cell),Is.True,"Not a rectangular box");
                        Assert.That(p.VerticalStations.Count,Is.GreaterThanOrEqualTo(4),"Traversable upper gallery");
                        Assert.That(art.Modules("ForumPortalPier"),Is.GreaterThan(1),"Imported kit used on the live shell");
                        Assert.That(art.Modules("SecurityBooth"),Is.GreaterThanOrEqualTo(2),"Staffed check-in, not empty hall");
                        Assert.That(art.Modules("PairedDesks"),Is.GreaterThanOrEqualTo(2),"Work island has opposing seated stations");
                        Assert.That(art.Modules("WaitBench"),Is.GreaterThanOrEqualTo(5),"Several waiting groups");
                        Assert.That(art.Modules("ForumConciergeRaft"),Is.GreaterThanOrEqualTo(3),"Legible subspaces from eye height");
                        Assert.That(art.Modules("ForumWayfinding"),Is.EqualTo(1),"One identity wall");
                    }
                    Vector3 C(int c)=>basis.TransformPoint(new Vector3(p.X(c),0,p.Z(c)));
                    foreach(float z in new[]{.72f,p.Length-.72f}){
                        var pos=basis.TransformPoint(new Vector3(0,0,z));var dir=z<2?-basis.forward:basis.forward;
                        Assert.That(Physics.CapsuleCast(pos+basis.up*.50f,pos+basis.up*1.52f,.34f,dir,1.5f,1,QueryTriggerInteraction.Ignore),Is.False,label+" threshold");
                    }
                    var topo=new List<int>[p.Floor.Length];for(int c=0;c<topo.Length;c++)topo[c]=new List<int>(4);
                    for(int c=0;c<topo.Length;c++){
                        if(!p.Inside(c)||p.Occupied.Contains(c)||dep.MachineSeats.Contains(c))continue;
                        var pos=C(c);
                        // Ground filter rejects height-changing ramp surfaces for the independent lower route test.
                        if(!Physics.Raycast(pos+basis.up*.72f,-basis.up,out var h,.9f,1,QueryTriggerInteraction.Ignore)
                          || Mathf.Abs(Vector3.Dot(h.point-pos,basis.up))>.05f)continue;
                        if(Physics.CheckCapsule(pos+basis.up*.40f,pos+basis.up*1.55f,.31f,1,QueryTriggerInteraction.Ignore))continue;
                        for(int d=0;d<4;d++){
                            int j=p.Neighbor(c,d);if(!p.IsOpen(c,j)||p.Occupied.Contains(j)||dep.MachineSeats.Contains(j))continue;
                            if(!Physics.CapsuleCast(pos+basis.up*.42f,pos+basis.up*1.55f,.31f,basis.TransformDirection(DepartmentRoom.Direction(d)),4f,1,QueryTriggerInteraction.Ignore))topo[c].Add(j);
                        }
                    }
                    int[] Walk(int avoid){
                        var pred=Enumerable.Repeat(-2,topo.Length).ToArray();var q=new Queue<int>();q.Enqueue(p.Entrance);pred[p.Entrance]=-1;
                        while(q.Count>0){var c=q.Dequeue();foreach(int j in topo[c])if(j!=avoid&&pred[j]==-2&&topo[j].Contains(c)){pred[j]=c;q.Enqueue(j);}}
                        return pred;
                    }
                    var parent=Walk(-1);Assert.That(parent[p.Exit],Is.GreaterThanOrEqualTo(0),label+" genuine lower circulation from open gate");
                    for(int c=parent[p.Exit];c!=p.Entrance&&c>=0;c=parent[c])
                        Assert.That(Walk(c)[p.Exit],Is.GreaterThanOrEqualTo(0),label+" choke at physical bay "+c);
                    foreach(var wp in dep.AlternateSockets){
                        var l=basis.InverseTransformPoint(wp);int c=p.At(l.x,l.z);
                        Assert.That(!p.VerticalStations.Contains(c)&&parent[c]!=-2,Is.True,label+" unreachable alternate spawn "+c);
                    }
                    foreach(var marker in room.Markers){
                        if(marker?.Point==null)continue;var pp=basis.InverseTransformPoint(marker.Point.position);int c=p.At(pp.x,pp.z);
                        if(p.VerticalStations.Contains(c)){
                            Assert.That(v.IsWing && marker.Enemy.Kind==SecurityEnemyKind.Guard,Is.True,label+" only the authored upper sentry may use the deck");
                            Assert.That(Physics.Raycast(marker.Point.position,-basis.up,out var ground,1.65f,1,QueryTriggerInteraction.Ignore),Is.True);
                            Assert.That(basis.InverseTransformPoint(ground.point).y,Is.EqualTo(v.Upper.Height).Within(.12f));
                            foreach(var patrol in marker.Patrol??Array.Empty<Transform>())if(patrol!=null)
                                Assert.That(Physics.Raycast(patrol.position,-basis.up,1.65f,1,QueryTriggerInteraction.Ignore),Is.True,label+" upper patrol support");
                        }else Assert.That(c>=0&&!p.Occupied.Contains(c)&&parent[c]!=-2,Is.True,label+" illegal ground marker "+c);
                    }
                    foreach(var pad in room.AmmoSockets){if(!pad)continue;var pp=basis.InverseTransformPoint(pad.position);Assert.That(parent[p.At(pp.x,pp.z)],Is.Not.EqualTo(-2),label+" ammo");}
                    var groups=room.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Office station / ")).ToArray();
                    var upper=groups.Where(g=>g.name.Contains("Upper / ")).ToArray();
                    if(v.Upper.Kind==MeridianUpperKind.None)Assert.That(upper,Is.Empty,label);
                    else{
                        Assert.That(upper.Length,Is.EqualTo(3),label+" physical ramp–deck–ramp");
                        var u=v.Upper;
                        Vector3 P(int x,int z)=>new Vector3(p.X(z*p.Columns+x),0,p.Z(z*p.Columns+x));
                        var s=P(u.StartX,u.StartZ);var e=P(u.EndX,u.EndZ);var ax=(e-s).normalized;
                        var pts=new[]{P(u.AccessX,u.AccessZ)-ax*.68f,s+ax*.68f+Vector3.up*u.Height,e-ax*.68f+Vector3.up*u.Height,P(u.AccessX2,u.AccessZ2)+ax*.68f};
                        for(int seg=0;seg<3;seg++){
                            int samples=Mathf.CeilToInt(Vector3.Distance(pts[seg],pts[seg+1])/.30f);
                            for(int j=1;j<samples;j++){
                                var local=Vector3.Lerp(pts[seg],pts[seg+1],(float)j/samples);var at=basis.TransformPoint(local);
                                Assert.That(Physics.Raycast(at+basis.up*.21f,-basis.up,out var hit,.36f,1,QueryTriggerInteraction.Ignore),Is.True,label+" no upper support "+seg+":"+j);
                                Assert.That(Mathf.Abs(Vector3.Dot(hit.point-at,basis.up)),Is.LessThan(.06f),label+" mismatch mesh and support");
                                Assert.That(Vector3.Dot(hit.normal,basis.up),Is.GreaterThan(.82f),label+" slope beyond ~35°");
                                Assert.That(Physics.CheckCapsule(at+basis.up*.66f,at+basis.up*1.60f,.30f,1,QueryTriggerInteraction.Ignore),Is.False,label+" no upper headroom");
                            }
                        }
                    }
                    if(deck==1 && idx==0){
                        var player=director.ControlledPlayer;
                        var heading=-basis.right;
                        player.PlaceAt(basis.TransformPoint(new Vector3(-p.Width*.5f+1.15f,.89f,6f)),Quaternion.LookRotation(heading,basis.up));
                        Physics.SyncTransforms();
                        for(int tick=0;tick<150 && Vector3.Dot(player.Motor.Up,basis.right)<.9f;tick++)
                            player.Motor.Step(Vector2.up,heading,true,1f/90f);
                        Assert.That(Vector3.Dot(player.Motor.Up,basis.right),Is.GreaterThan(.9f),"Live gravity can attach to the panorama");
                    }
                    Debug.Log("[Office32] "+label+" / "+def.Id+" / physical lower alternates / furniture="+p.Props.Count+" clear spawn seats="+dep.AlternateSockets.Count+" upper="+upper.Length);
                } finally{Obj.Destroy(room.gameObject);}
                yield return null;
                if((idx&3)==3)yield return Resources.UnloadUnusedAssets();
            }
        }
    }
}

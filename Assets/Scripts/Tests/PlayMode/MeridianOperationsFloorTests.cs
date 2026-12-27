using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    [Category("MeridianOperationsFloor")]
    public sealed class MeridianOperationsFloorTests
    {
        [TestCase(4,87)] [TestCase(5,110)] [TestCase(8,110)] [TestCase(10,89)]
        public void OperationalWingsHaveTwoRealRoutes(int number,int oldArea)
        {
            var v=MeridianVariantCatalog.Get(2,number-1);v.Validate();
            int floor=Enumerable.Range(0,v.CellCount).Count(i=>v.FloorAt(i%v.Columns,i/v.Columns));
            Assert.That(floor,Is.InRange(oldArea*2,oldArea*3),v.Title);
            Assert.That(v.TwoRoutes() && v.IsWing && v.Upper.Kind!=MeridianUpperKind.None,Is.True);
            Assert.That(Enumerable.Range(2,v.Rows-4).Any(z=>!v.FloorAt(v.Columns/2,z)),Is.True);
        }

        [Category("MeridianBaseLook")] [UnityTest] public IEnumerator OperationsSequenceAndLiveCombat()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);yield return null;
            var route=Object.FindAnyObjectByType<SectorRoute>();var sim=Object.FindAnyObjectByType<TemporalDirector>();
            var player=sim.ControlledPlayer;player.enabled=false;sim.ExecutorTestInvulnerable=true;
            foreach(var pair in new[]{(10,4),(12,5),(13,8),(15,10)}){
                var node=route.Plan.At(pair.Item1).First(n=>n.Interior?.Program!=null);
                Assert.That(node.Interior.Program.Number,Is.EqualTo(pair.Item2),"Campaign stop "+pair.Item1);
            }
            foreach(var n in new[]{4,5,8,10,3}){
                int step=n switch {4=>10,5=>12,8=>13,10=>15,_=>15};
                int branch=route.Plan.At(step).ToList().FindIndex(option=>option.Interior?.Program?.Number==n);
                if(branch<0){Assert.That(n,Is.EqualTo(3));Assert.That(route.DebugTravelProgramme(2,n-1,82741),Is.True);}
                else Assert.That(route.DebugTravelCampaign(step,branch),Is.True);
                float limit=Time.realtimeSinceStartup+30f;
                while(route.Transferring && Time.realtimeSinceStartup<limit){sim.Advance(.05d,default);yield return null;}
                Assert.That(route.Transferring,Is.False);
                var room=route.ActiveRoom;var plan=room.GetComponent<DepartmentRoom>().Plan;
                var art=room.GetComponentInChildren<MeridianOfficeInterior>();
                Assert.That(plan.Program.Number,Is.EqualTo(n));
                if(branch>=0)Assert.That(route.CurrentNode,Is.SameAs(route.Plan.At(step)[branch]));
                if(n==8)Assert.That(art.Modules("V04RotaryConverter"),Is.GreaterThanOrEqualTo(4));
                Assert.That(art.Modules("ForumGalleryFascia"),Is.Positive);
                string identity=n switch {4=>"V04MimicBoard",5=>"V04TapeDeck",8=>"V04BusDuct",10=>"V04TrussBay",_=>"ForumGalleryFascia"};
                Assert.That(art.Modules(identity),Is.Positive);
                player.PlaceAt(room.transform.TransformPoint(0,.89f,4.15f),room.transform.rotation);
                Physics.SyncTransforms();sim.Advance(0d,default);
                Assert.That(route.Current.State,Is.EqualTo(EncounterState.Active));
                Assert.That(route.Current.ActiveEnemies,Is.Positive);
                if(n==5){
                    var cart=room.GetComponentsInChildren<TemporalBreakable>().First(b=>b.OptionalProp && b.name.EndsWith("DispatchCart"));
                    var d=room.GetComponentInChildren<TemporalDestructionRoom>();var part=cart.Parts[0];var hit=part.Receivers[0];
                    for(int i=0;i<30;i++)sim.Advance(.02d,default);
                    d.Capture(2);
                    Assert.That(TemporalDestructionRoom.Impact(sim,hit,hit.bounds.center,Vector3.up,Vector3.down,100),Is.True);
                    Assert.That(hit.enabled||part.Visuals[0].enabled,Is.False);d.Restore(2);d.Present(sim.WorldTimeline,TemporalMode.Normal,false);
                    Assert.That(hit.enabled&&part.Visuals[0].enabled,Is.True);
                }
                bool lookGate=System.IO.File.Exists("Temp/MeridianLookCapture.flag");
                if(!lookGate && !System.IO.File.Exists("Temp/FloorTwoCapture.flag"))continue;
                var photoDir=lookGate?"Builds/Forum-QA/V05/after":"Builds/Forum-QA/V04";
                IEnumerator Photo(string suffix,int x,int z,float h,Vector3 heading){
                    player.PlaceAt(room.transform.TransformPoint(plan.X(x),h,plan.Z(z*plan.Columns)),
                        Quaternion.LookRotation(room.transform.TransformDirection(heading),room.transform.up));
                    Physics.SyncTransforms();
                    // Newly encountered local shader variants can display the Editor's cyan placeholder
                    // before async compilation finishes. Do not present that frame as game art.
                    for(int i=0;i<18;i++){sim.Advance(.015d,default);yield return null;}
#if UNITY_EDITOR
                    float warmLimit=Time.realtimeSinceStartup+30f;
                    while(UnityEditor.ShaderUtil.anythingCompiling && Time.realtimeSinceStartup<warmLimit)yield return null;
#endif
                    yield return new WaitForEndOfFrame();var pic=ScreenCapture.CaptureScreenshotAsTexture();
                    try{Directory.CreateDirectory(photoDir);File.WriteAllBytes(photoDir+"/"+plan.Program.Id+suffix+".png",pic.EncodeToPNG());}
                    finally{Object.Destroy(pic);}
                }
                if(n==4){
                    yield return Photo("",6,2,.92f,new Vector3(.55f,.13f,1));
                    yield return Photo("-overlook",13,7,3.54f,new Vector3(-.51f,-.09f,-1));
                }else if(n==5){
                    yield return Photo("",4,3,.92f,new Vector3(-.47f,.04f,1));
                    yield return Photo("-aisles",10,13,3.56f,new Vector3(-.49f,-.07f,-1));
                }else if(n==8){
                    yield return Photo("",9,3,.92f,new Vector3(.55f,.065f,1));
                    yield return Photo("-plant",4,7,.92f,new Vector3(-.65f,.035f,1));
                }else if(n==10){
                    yield return Photo("",11,7,.92f,new Vector3(.20f,.08f,1));
                    yield return Photo("-crossing",8,13,3.62f,new Vector3(.94f,-.05f,-.65f));
                }else yield return Photo("",10,2,.92f,new Vector3(.65f,.05f,1));
            }
        }
    }
}

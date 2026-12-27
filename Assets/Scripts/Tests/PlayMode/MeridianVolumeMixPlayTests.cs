
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Obj=UnityEngine.Object;

namespace Overtime.Tests
{
    internal sealed class MeridianVolumeMixPlayTests
    {
        private const string Security="01 SECURITY Post Process";
        private const string Annex="02 RECORDS ANNEX Post Process";
        private const string Executor="EX-01 EXECUTOR Post Process";
        private const string Air="DEAD AIR Post Process";
        private const string Registrar="REGISTRAR Post Process";
        private SectorRoute _route;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private const BindingFlags Public=BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

        [UnitySetUp]
        public IEnumerator StartCampaign()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _route=Obj.FindAnyObjectByType<SectorRoute>();_player=Obj.FindAnyObjectByType<PlaygroundPlayer>();
            _director=Obj.FindAnyObjectByType<TemporalDirector>();_player.enabled=false;
            _director.ExecutorTestInvulnerable=true; // fixture only, no boss health tampering
        }

        [UnityTest, Category("MeridianBaseLook")]
        public IEnumerator ActualRouteBlendsLevelsAndBossWithUnchangedProductionStackOutsideTheFight()
        {
            bool oldReduced=ShiftSettings.ReduceMotion;
            float oldScale=Time.timeScale;
            try
            {
                ShiftSettings.ReduceMotion=false;
                var baselineTexture=Property(Volume("PP"),"sharedProfile");
                var prefab=Resources.Load("DeadAir/DEAD AIR Post Process");
                Assert.That(Property(Volume(Air),"sharedProfile"),Is.SameAs(prefab));
                Assert.That(Weight(Security),Is.GreaterThan(.96f));
                Capture("start-security");

                Assert.That(_route.DebugTravelCampaign(MeridianCampaign.SecurityLength-1,0),Is.True);
                while(_route.Transferring)yield return null;
                var ex=_route.Current;
                Assert.That(ex.Boss,Is.Not.Null);
                Assert.That(Weight(Executor),Is.LessThan(.05f),"Pre-entry waiting is still the floor's grade.");
                var world=ex.CombatZone.transform.TransformPoint(ex.CombatZone.center);
                _player.PlaceAt(world,_route.ActiveRoom.transform.rotation);
                _director.Advance(TemporalTimeline.TickDuration,default);
                Assert.That(ex.State,Is.EqualTo(EncounterState.Active));
                yield return TraceWeight("executor-entry",Executor,true,.92f);
                Capture("executor-before-release");
                // Release via the real encounter room state. Does not certify combat.
                ex.UnlockExit(_player);
                yield return TraceWeight("executor-exit",Executor,false,.020f);
                Capture("executor-after-release");

                Assert.That(_route.DebugTravelCampaign(MeridianCampaign.SecurityLength,0),Is.True);
                yield return TraceWeight("security-to-annex",Annex,true,.95f);
                while(_route.Transferring)yield return null;
                Capture("records-annex");
                Assert.That(_route.DebugTravelCampaign(_route.RoomCount-1,0),Is.True);
                while(_route.Transferring)yield return null;
                var fight=_route.Current.DeadAir;
                Assert.That(fight.Active,Is.False);
                Assert.That(Weight(Air),Is.LessThan(.01f));
                Capture("dead-air-approach");
                DeadAirWalkIn.FromRoomEntry(_director,_route,_player);
                Assert.That(fight.OwnsArenaLook,Is.True);
                float mid=Weight(Air);
                Assert.That(mid,Is.LessThan(.96f));
                yield return TraceWeight("dead-air-entry",Air,true,.89f,holdAtMidpoint:true);
                Capture("dead-air-on-sphere");
                ShiftSettings.ReduceMotion=true;
                yield return null;
                yield return null;
                Capture("dead-air-reduced");
                float preRelease=Weight(Air);
                fight.enabled=false; // actual disable/lease cleanup path (aborted run)
                Assert.That(fight.OwnsArenaLook,Is.False);
                Assert.That(Weight(Air),Is.EqualTo(preRelease).Within(.00001f));
                yield return TraceWeight("dead-air-exit",Air,false,.020f);
                Assert.That(Weight(Air),Is.LessThan(.022f));
                Capture("dead-air-release-to-annex");
                Assert.That(Property(Volume("PP"),"sharedProfile"),Is.SameAs(baselineTexture),"Never replace the source PP asset.");

                // Existing developer-playable route, not a new campaign room.
                Assert.That(_route.DebugTravelRegistrar(),Is.True);
                while(_route.Transferring)yield return null;
                var register=_route.Current;
                Assert.That(register.Registrar,Is.Not.Null);
                Assert.That(Weight(Registrar),Is.LessThan(.05f));
                _player.PlaceAt(register.CombatZone.transform.TransformPoint(register.CombatZone.center),_route.ActiveRoom.transform.rotation);
                _director.Advance(TemporalTimeline.TickDuration,default);
                Assert.That(register.State,Is.EqualTo(EncounterState.Active));
                yield return TraceWeight("registrar-entry",Registrar,true,.92f);
                register.UnlockExit(_player);
                yield return TraceWeight("registrar-exit",Registrar,false,.020f);

            }
            finally
            {
                Time.timeScale=oldScale;
                ShiftSettings.ReduceMotion=oldReduced;
            }
        }

        private IEnumerator TraceWeight(string label,string name,bool rising,float edge,bool holdAtMidpoint=false)
        {
            float end=Time.realtimeSinceStartup+4.0f;
            float previous=Weight(name),value=previous,maximumStep=0f;
            bool mid=false;
            // Opt-in captures from the real encounter, after URP has presented the frame.
            bool capture=label=="executor-entry" && System.IO.File.Exists("Temp/MeridianLookCapture.flag");
            int next=0;
            while((rising?value<edge:value>edge) && Time.realtimeSinceStartup<end)
            {
                yield return null;
                value=Weight(name);
                maximumStep=Mathf.Max(maximumStep,Mathf.Abs(value-previous));
                previous=value;
                if(capture && next<4 && value>=next*.24f){
                    yield return new WaitForEndOfFrame();
                    var pic=ScreenCapture.CaptureScreenshotAsTexture();
                    try{
                        const string dir="Builds/Forum-QA/V05/transition";
                        System.IO.Directory.CreateDirectory(dir);
                        var weight=Weight(name).ToString("F4",System.Globalization.CultureInfo.InvariantCulture);
                        System.IO.File.WriteAllBytes($"{dir}/{next}-{Time.frameCount}-{weight}.png",pic.EncodeToPNG());
                        next++;
                    }finally{Obj.Destroy(pic);}
                }
                if(mid || value<=.20f || value>=.80f)continue;
                mid=true;
                Debug.Log($"MERIDIAN_PROFILE_MID {label} frame={Time.frameCount} weight={value:F5} route={_route.RoomIndex}");
                Capture(label+"-mid");
                if(!holdAtMidpoint)continue;
                float scale=Time.timeScale;
                Time.timeScale=0f;
                for(int i=0;i<7;i++)yield return null;
                var held=Weight(name);
                Time.timeScale=scale;
                Assert.That(held,Is.EqualTo(value).Within(.00001f),"An intermediate blend froze without snapping.");
            }
            Assert.That(mid,Is.True,label+" missed a real between-profile frame.");
            Assert.That(maximumStep,Is.LessThan(.42f),label+" snapped one rendered frame.");
            if(rising)Assert.That(value,Is.GreaterThanOrEqualTo(edge),label);
            else Assert.That(value,Is.LessThanOrEqualTo(edge),label);
            Debug.Log($"MERIDIAN_PROFILE_END {label} frame={Time.frameCount} weight={value:F5} maxMeasuredStep={maximumStep:F5}");
        }
        private Component Volume(string name)
        {
            var t=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("UnityEngine.Rendering.Volume",false)).First(x=>x!=null);
            return Resources.FindObjectsOfTypeAll(t).OfType<Component>().Single(a=>a.name==name &&
                a.gameObject.scene==_route.gameObject.scene && a.gameObject.activeInHierarchy);
        }
        private static object Property(object o,string label)
        {
            if(o==null)throw new InvalidOperationException("Unity volume receipt object is missing for "+label);
            var member=o.GetType();
            var property=member.GetProperty(label,Public);
            if(property!=null)return property.GetValue(o);
            var field=member.GetField(label,Public);
            if(field!=null)return field.GetValue(o);
            throw new MissingMemberException(member.FullName,label);
        }
        private float Weight(string name)=>(float)Property(Volume(name),"weight");


        private void Capture(string label)
        {
            var b=Volume("PP");
            var managerType=b.GetType().Assembly.GetType("UnityEngine.Rendering.VolumeManager",true);
            var manager=managerType.GetProperty("instance",Public).GetValue(null);
            var stackManager=manager as object;
            if(!(bool)Property(stackManager,"isInitialized"))
            {
                Debug.Log($"MERIDIAN_PROFILE {label} S={Weight(Security):F4} A={Weight(Annex):F4} E={Weight(Executor):F4} DJ={Weight(Air):F4} URP not initialized for this batch renderer");
                return;
            }
            var stack=managerType.GetMethod("CreateStack",Public).Invoke(manager,null);
            try
            {
                var update=managerType.GetMethods(Public).Single(m=>m.Name=="Update" && m.GetParameters().Length==3);
                LayerMask mask=1<<b.gameObject.layer;
                update.Invoke(manager,new object[]{stack,_player.transform,mask});
                var u=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("UnityEngine.Rendering.Universal.Bloom",false)).First(t=>t!=null);
                var lookup=stack.GetType().GetMethod("GetComponent",new[]{typeof(Type)});
                var bloom=lookup.Invoke(stack,new object[]{u});
                float intensity=(float)Property(u.GetField("intensity").GetValue(bloom),"value");
                float threshold=(float)Property(u.GetField("threshold").GetValue(bloom),"value");
                var gradeType=u.Assembly.GetType("UnityEngine.Rendering.Universal.ColorAdjustments",true);
                var grade=lookup.Invoke(stack,new object[]{gradeType});
                float exposure=(float)Property(gradeType.GetField("postExposure").GetValue(grade),"value");
                Debug.Log($"MERIDIAN_PROFILE {label} S={Weight(Security):F4} A={Weight(Annex):F4} E={Weight(Executor):F4} DJ={Weight(Air):F4} intensity={intensity:F4} threshold={threshold:F4} exposure={exposure:F4}");
                if(label is "records-annex" or "dead-air-approach")Assert.That(intensity,Is.EqualTo(.30f).Within(.012f));
                if(label=="dead-air-on-sphere")
                {
                    Assert.That(intensity,Is.InRange(.392f,.426f));
                    Assert.That(exposure,Is.EqualTo(.11f).Within(.006f));
                }
                if(label=="dead-air-reduced")Assert.That(intensity,Is.InRange(.310f,.348f));
                if(label=="dead-air-release-to-annex")Assert.That(intensity,Is.EqualTo(.30f*.81f).Within(.011f));
            }
            finally{managerType.GetMethod("DestroyStack",Public).Invoke(manager,new[]{stack});}
        }
    }
}
#endif


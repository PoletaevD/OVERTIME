#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    internal sealed class GlyphRenderFramePlayTests
    {
        private const BindingFlags Private = BindingFlags.Instance|BindingFlags.NonPublic;
        private static readonly MethodInfo Refresh = typeof(WeaponPresentation).GetMethod("RefreshGlyphForRender",Private);
        private static readonly MethodInfo Seal = typeof(WeaponPresentation).GetMethod("SealGlyphFrame",Private);

        [Test]
        public void ProjectionAndSimulationUseTheSameFrameEvenWhenTheEyeAndImageHaveDifferentPositions()
        {
            var eye=new Ray(new Vector3(3.1f,2.7f,9f),new Vector3(.21f,.31f,1f));
            var up=Vector3.up;
            var frame=Quaternion.LookRotation(eye.direction,up);
            var camera=eye.origin+frame*new Vector3(.060f,-.044f,.017f);
            var aperture=camera+frame*new Vector3(-.07f,-.05f,.64f);
            var forward=frame*new Vector3(-.15f,-.04f,1f);
            var legacyStart=eye.origin+(aperture-camera);
            Assert.That(Vector3.Distance(legacyStart,aperture),Is.GreaterThan(.07f));
            Assert.That(GlyphShotFrame.Capture(eye,up,aperture,forward,out var cached),Is.True);
            cached.Along(eye,up,out var aim,out var start);
            Assert.That(Vector3.Distance(start,aperture),Is.LessThan(.00002f));
            Assert.That(Vector3.Angle(aim.direction,forward),Is.LessThan(.041f));
            Assert.That(Mathf.Abs(Vector3.Dot(aim.origin-eye.origin,eye.direction)),Is.LessThan(.00003f));
            Assert.That(Vector3.Cross(start-aim.origin,aim.direction).magnitude,Is.LessThan(.00002f));
            var moved=new Ray(eye.origin+new Vector3(.16f,1.3f,-.11f),new Vector3(-.43f,.15f,1f));
            cached.Along(moved,Vector3.right,out var next,out var muzzle);
            Assert.That(Vector3.Cross(muzzle-next.origin,next.direction).magnitude,Is.LessThan(.00003f));
        }

        [UnityTest]
        public IEnumerator RegularGlyphHasNoViewportSlippageWhenTheLateImageMovesDuringWalkAimAndReload()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B",LoadSceneMode.Single);
            yield return null;
            var player=Object.FindAnyObjectByType<PlaygroundPlayer>();
            var route=Object.FindAnyObjectByType<SectorRoute>();
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            player.enabled=false;
            var gun=route.Weapon;
            gun.DebugEquipInstance(new WeaponInstance(-19384,gun.ActiveDefinition,WeaponRarity.Rare,true));
            var range=new Vector3(184f,86f,-194f);
            player.PlaceAt(range,Quaternion.identity);
            var wall=new GameObject("GLYPH actual contact board",typeof(BoxCollider));
            try
            {
                wall.transform.position=range+new Vector3(0f,2f,9f);
                wall.GetComponent<BoxCollider>().size=new Vector3(35f,28f,.12f);
                Physics.SyncTransforms();
                yield return null;
                var baseline=gun.Capture();
                var lastDot=Vector3.zero;
                float averageBias=0f;
                for(int f=0;f<18;f++)
                {
                    if(f>=5 && f<9)
                        director.Advance(TemporalTimeline.TickDuration,new TemporalInput(default,new Vector2(.64f,-.31f),
                            false,false,false,default,false,true,false,false,false,WeaponSlotInput.None,false,false,true));
                    if(f>=9)
                    {
                        var handling=baseline;
                        var left=.78d-f*.031d;
                        if(gun.ActiveSlot==0){handling.Primary.ReloadDuration=1.30f;handling.Primary.ReloadRemaining=left;}
                        else{handling.Secondary.ReloadDuration=1.30f;handling.Secondary.ReloadRemaining=left;}
                        gun.Restore(handling);
                    }
                    player.Simulate(new Vector2(.62f,.35f),new Vector2(.34f,-.17f),false,false,.0167f);
                    if(f==14){wall.transform.position+=Vector3.forward*3.2f;Physics.SyncTransforms();}
                    yield return null;
                    var contact=CheckProjectedFrame(player,director,gun,null,f,out var oldBias);
                    averageBias+=oldBias;
                    if(f==14)Assert.That(Vector3.Distance(lastDot,contact),Is.GreaterThan(2.6f),
                        "A new physical depth takes effect immediately, not a smoothed point between surfaces.");
                    lastDot=contact;
                }
                Assert.That(averageBias/18f,Is.GreaterThan(.020f));
            }
            finally{Object.Destroy(wall);}
        }

        [UnityTest]
        public IEnumerator LoanedPhaseRailUsesTheSameRenderedApertureAndActualArenaTrace()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            var route=Object.FindAnyObjectByType<SectorRoute>();
            var player=Object.FindAnyObjectByType<PlaygroundPlayer>();
            player.enabled=false;
            director.ExecutorTestInvulnerable=true;
            Assert.That(route.DebugTravelCampaign(route.RoomCount-1,0),Is.True);
            while(route.Transferring)yield return null;
            DeadAirWalkIn.FromRoomEntry(director,route,player);
            var fight=route.Current.DeadAir;
            fight.SampleQaClock(0d);
            Assert.That(fight.Active && route.Weapon.HasBeatGun,Is.True);
            // Fixture samples score deliberately; it does not claim an
            // unfocused or time-rewritten musical pass as gameplay evidence.
            for(int f=0;f<8;f++)
            {
                if(f==3)player.CameraRig.PhaseRailShot();
                fight.SampleQaClock(f*.056d);
                yield return null;
                CheckProjectedFrame(player,director,route.Weapon,fight,f,out _);
            }
        }

        private static Vector3 CheckProjectedFrame(PlaygroundPlayer player,TemporalDirector director,
            CombatWeapon gun,DeadAirEncounter fight,int frame,out float oldBias)
        {
            var view=player.WeaponView;
            var overlay=view.GetComponentInParent<Camera>();
            var cam=overlay.transform.parent.GetComponentInParent<Camera>();
            var authored=view.GetComponentsInChildren<Transform>(true).Single(x=>x.name=="GLYPH_Origin");
            var before=cam.transform.position; var heading=cam.transform.rotation;
            // UnityTest continuations can resume before that frame's actual
            // LateUpdate. Use its production seal after the last real model pose.
            Seal.Invoke(view,new object[]{gun.Instance(gun.ActiveSlot)});
            try
            {
                // A real late render-camera pose independent of the current
                // logical eye (the failure mode of the previous mixed origin).
                // Use the ordinary renderer's callback, with no second weapon pose.
                cam.transform.SetPositionAndRotation(before+cam.transform.right*(frame%2==0?.028f:-.028f)+cam.transform.up*.013f,
                    Quaternion.AngleAxis(frame%2==0?.55f:-.55f,cam.transform.forward)*heading);
                Refresh.Invoke(view,new object[]{default(ScriptableRenderContext),cam});
                var eye=player.AimRay;
                var projected=cam.ViewportToWorldPoint(overlay.WorldToViewportPoint(authored.position));
                oldBias=(cam.transform.position-eye.origin).magnitude;
                Assert.That(view.TrySampleGlyph(eye,player.AimUp,out var ray,out var muzzle),Is.True);
                Assert.That((projected-muzzle).magnitude,Is.LessThan(.002f));
                var beam=player.transform.Find("GLYPH World Trace/Translucent shaft").GetComponent<LineRenderer>();
                Assert.That(beam.enabled,Is.True);
                Assert.That((beam.GetPosition(0)-projected).magnitude,Is.LessThan(.002f));
                Vector3 contact;
                var actual=fight==null?gun.TraceHeldGlyph(director.PlayerProjectiles,ray,out contact):fight.TraceBeatGlyph(ray,out contact);
                Assert.That(actual,Is.True);
                Assert.That((beam.GetPosition(1)-contact).magnitude,Is.LessThan(.002f));
                var muzzleLine=Vector3.Cross(muzzle-ray.origin,ray.direction).magnitude;
                Assert.That(muzzleLine,Is.LessThan(.001f));
                return contact;
            }
            finally{cam.transform.SetPositionAndRotation(before,heading);}
        }
    }
}
#endif

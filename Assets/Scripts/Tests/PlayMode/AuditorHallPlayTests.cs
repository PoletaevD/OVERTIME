#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    internal sealed class AuditorHallPlayTests
    {
        private TemporalDirector director;
        [UnitySetUp] public IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/A01 - Audit Hall.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            director=Object.FindAnyObjectByType<TemporalDirector>();
            Assert.That(director.ControlledPlayer,Is.Not.Null);
            director.ControlledPlayer.enabled=false;
            Physics.SyncTransforms();
        }
        [Test] public void OrdinaryRifleFiresAndPlayerMovesThroughLowerHall()
        {
            var p=director.ControlledPlayer;float z=p.transform.position.z;int magazine=p.Combat.Weapon.Magazine;
            for(int i=0;i<100;i++)director.Advance(TemporalTimeline.TickDuration,new TemporalInput(Vector2.up,default,false,false,i==35,default(TemporalSelection),fireHeld:i==35));
            Assert.That(p.transform.position.z,Is.GreaterThan(z+1));
            Assert.That(p.Combat.Weapon.Magazine,Is.LessThan(magazine));
            Assert.That(Object.FindAnyObjectByType<CombatHud>(),Is.Not.Null);
        }
        [Test] public void BothInclinesReachGalleryAndExitHeadroomIsClear()
        {
            foreach(var r in new[]{new Vector3(-13.68f,-9.6f,0),new Vector3(13.45f,-.45f,9.2f)})
            {
                for(int i=1;i<=9;i++)
                {
                    float t=i/10f; var start=new Vector3(r.x,4*t+1,Mathf.Lerp(r.y,r.z,t));
                    Assert.That(Physics.Raycast(start,Vector3.down,out var hit,2f),Is.True);
                    Assert.That(hit.collider.name,Is.EqualTo("Gallery incline"));Assert.That(hit.point.y,Is.EqualTo(4*t).Within(.12f));
                }
            }
            var entry = new Ray(new Vector3(0,5.25f,10.8f),Vector3.forward);
            var boss = director.WorldActors.OfType<AuditorEncounter>().Single();
            Assert.That(Physics.Raycast(entry,out var barrier,4),Is.True);
            Assert.That(barrier.collider.transform,Is.EqualTo(boss.ExitSeal));
            director.DamageTarget(boss,boss.Core,boss.Health.Maximum*2,out _);
            for (int i=0;i<90;i++) director.Advance(TemporalTimeline.TickDuration,default);
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(entry,4),Is.False,"The walkable lift vestibule opens after victory.");
            Assert.That(Physics.Raycast(new Vector3(14,6,0),Vector3.right,out var pane,4),Is.True);
            Assert.That(pane.collider.name,Is.EqualTo("East structural glass"));
        }
        [Test] public void FourIndependentShellsFrameVisiblePlayerFacingPrism()
        {
            var renderers=Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            var petals=renderers.Where(r=>r.name.StartsWith("Pivot - ")).ToArray();
            Assert.That(petals.Length,Is.EqualTo(4));
            var bounds=petals[0].bounds;foreach(var r in petals)bounds.Encapsulate(r.bounds);
            Assert.That(bounds.size.x,Is.InRange(3.6f,5.3f));Assert.That(bounds.size.y,Is.InRange(3.3f,5.3f));
            var prism=renderers.Single(r=>r.name.Contains("Audit prism"));
            Assert.That(prism.transform.position.z,Is.LessThan(petals.Average(r=>r.transform.position.z)));
            Assert.That(prism.sharedMaterials.Any(m=>m.IsKeywordEnabled("_EMISSION")),Is.True);
        }
    }
}
#endif
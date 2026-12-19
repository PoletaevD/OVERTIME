using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class MeridianFractureTests
    {
        [UnityTest]
        public IEnumerator AnnexEnamelRebuildsAfterResetAndReusesWarmPieces()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route=Object.FindAnyObjectByType<SectorRoute>();
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            var owner=Object.FindAnyObjectByType<PlaygroundPlayer>();
            owner.enabled=false;
            Assert.That(route.DebugTravelCampaign(10,1),Is.True);
            float limit=Time.realtimeSinceStartup+9f;
            while(route.Transferring && Time.realtimeSinceStartup<limit)
            {
                director.Advance(.05d,default);
                yield return null;
            }
            Assert.That(route.Transferring,Is.False);
            Assert.That(route.CurrentNode.Deck,Is.EqualTo(2));
            var cell=route.ActiveRoom.GetComponentsInChildren<MeridianFracture>().Single(t=>t.name.Contains("enamel"));
            var skin=cell.GetComponentInChildren<BoxCollider>();
            var shards=cell.transform.Find("Tracked fragment set");
            var ids=shards.Cast<Transform>().Select(x=>x.GetInstanceID()).ToArray();
            for(int i=0;i<110;i++)director.Advance(.02d,default);
            Assert.That(director.CanDamageWorld,Is.True);
            director.DamageTarget(cell,skin,22f,out _);
            for(int i=0;i<30;i++)director.Advance(.02d,default);
            Assert.That(cell.State.Broken,Is.True);
            var held=new TemporalSelection();
            held.Press(TemporalMode.Reset);
            for(int i=0;i<50;i++)
                director.Advance(.02d,new TemporalInput(default,default,false,false,false,held));
            Assert.That(cell.State.Broken,Is.False);
            Assert.That(skin.gameObject.activeSelf,Is.True);
            for(int i=0;i<10;i++)director.Advance(.02d,default);
            director.DamageTarget(cell,skin,30f,out _);
            for(int i=0;i<15;i++)director.Advance(.02d,default);
            Assert.That(cell.State.Broken,Is.True);
            Assert.That(shards.Cast<Transform>().Select(x=>x.GetInstanceID()).ToArray(),Is.EqualTo(ids));
        }

        [UnityTest]
        public IEnumerator LiveShardsIgnoreRecallAndReturnUnderWorldOverride()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            Object.FindAnyObjectByType<PlaygroundPlayer>().enabled=false;
            var cells = route.ActiveRoom.GetComponentsInChildren<MeridianFracture>();
            Assert.That(cells.Length, Is.EqualTo(2));
            var cell = cells.First(c => c.name.Contains("Optical"));
            var hitbox = cell.GetComponentInChildren<BoxCollider>();
            var pieces = cell.transform.Find("Tracked fragment set");
            Assert.That(pieces.childCount, Is.EqualTo(10));
            void Step(int count, TemporalMode mode=TemporalMode.Normal)
            {
                if(mode!=TemporalMode.Normal)director.Energy.Recharge();
                var held=new TemporalSelection();
                if (mode!=TemporalMode.Normal) held.Press(mode);
                var input=new TemporalInput(default,default,false,false,false,held);
                for(int i=0;i<count;i++)director.Advance(.02d,input);
            }
            Step(120);
            director.DamageTarget(cell,hitbox,50f,out _);
            Step(12);
            Assert.That(cell.State.Broken, Is.True);
            Assert.That(hitbox.gameObject.activeSelf, Is.False);
            float ordinaryAge=cell.State.Age;
            Step(16,TemporalMode.Recall);
            Assert.That(cell.State.Broken, Is.True);
            Assert.That(cell.State.Age, Is.GreaterThan(ordinaryAge));
            Step(3);
            float atSlow=cell.State.Age;
            Step(14,TemporalMode.BulletTime);
            Assert.That(cell.State.Age-atSlow, Is.InRange(.015f,.18f));
            Step(90,TemporalMode.Override);
            Assert.That(cell.State.Broken, Is.False);
            Assert.That(hitbox.gameObject.activeSelf, Is.True);
            Step(3);
            director.DamageTarget(cell,hitbox,50f,out _);
            Step(8);
            Assert.That(cell.State.Broken, Is.True);
            Assert.That(pieces.childCount, Is.EqualTo(10));
            bool saved=ShiftSettings.ReduceMotion;
            try
            {
                ShiftSettings.ReduceMotion=true;
                cell.Present(director.WorldTimeline,TemporalMode.Normal,false);
                Assert.That(pieces.Cast<Transform>().Count(x=>x.gameObject.activeInHierarchy),Is.InRange(1,5));
            }
            finally
            {
                ShiftSettings.ReduceMotion=saved;
            }
        }
    }
}

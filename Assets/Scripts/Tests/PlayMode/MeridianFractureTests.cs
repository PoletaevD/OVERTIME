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
        public IEnumerator GeneratedDeckOneHasNoFloatingOpticalActorOrColliderBeforeItsSolidWall()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route=Object.FindAnyObjectByType<SectorRoute>();
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            director.ControlledPlayer.enabled=false;
            director.ExecutorTestInvulnerable=true;

            // Choose two distinct authored programmes from the actual current run, not a QA-built room.
            var choices=Enumerable.Range(0,route.Plan.Count)
                .SelectMany(index=>route.Plan.At(index).Select((node,branch)=>(Index:index,Branch:branch,Node:node)))
                .Where(x=>x.Node.Deck==1 && x.Node.Interior?.Plan.Program!=null)
                .GroupBy(x=>x.Node.Interior.Plan.Program.Number)
                .Select(g=>g.First()).Take(2).ToArray();
            Assert.That(choices,Has.Length.EqualTo(2));
            foreach(var choice in choices)
            {
                Assert.That(route.DebugTravelCampaign(choice.Index,choice.Branch),Is.True);
                float limit=Time.realtimeSinceStartup+9f;
                while(route.Transferring && Time.realtimeSinceStartup<limit)
                {
                    director.Advance(.05d,default);
                    yield return null;
                }
                Assert.That(route.Transferring,Is.False);
                var room=route.ActiveRoom;
                var plan=room.GetComponent<DepartmentRoom>().Plan;
                Assert.That(route.CurrentNode,Is.SameAs(choice.Node));
                Assert.That(plan.Program,Is.SameAs(choice.Node.Interior.Plan.Program));
                var actors=room.GetComponentsInChildren<MeridianFracture>(true);
                Assert.That(actors.Select(a=>a.name),Is.EqualTo(new[]{"Sacrificial wall enamel"}),
                    "No optical GameObject, disabled fallback collider or glass shard actor should be created.");
                Assert.That(room.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Optical service screen"),Is.False);
                var office=room.GetComponentInChildren<MeridianOfficeInterior>();
                Assert.That(office.Modules("WindowBay"),Is.GreaterThan(0),"The actual office windows stay.");
                Assert.That(room.GetComponentInChildren<TemporalDestructionRoom>(),Is.Not.Null,
                    "The independent temporal destruction for room surfaces and furniture still binds.");

                // Old foil was at edge-.74m, 2.02m above ground. A ray crossing that exact
                // former lane must meet the real perimeter, not the former inboard hitbox.
                var side=(route.CurrentNode.Id&1)==0?1:-1;
                var edge=DepartmentRoom.SideBay(plan,side,.38f);
                var from=room.transform.TransformPoint(new Vector3(side*(edge.x-1.10f),2.02f,edge.y));
                Physics.SyncTransforms();
                var hits=Physics.RaycastAll(from,room.transform.right*side,1.42f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                Assert.That(hits.Any(h=>h.collider.GetComponentInParent<MeridianFracture>()!=null),Is.False,
                    "No old collider had to be hidden from the renderer or ignored by weapons.");
                Assert.That(hits.Any(h=>h.collider.name=="Solid department envelope" && h.distance>.98f && h.distance<1.22f),Is.True,
                    "The physical wall behind the removed ghost must remain in the old ray lane.");
            }
        }

        [UnityTest]
        public IEnumerator LiveShardsIgnoreRecallAndReturnUnderWorldOverride()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            Object.FindAnyObjectByType<PlaygroundPlayer>().enabled=false;
            var cell = route.ActiveRoom.GetComponentsInChildren<MeridianFracture>().Single();
            Assert.That(cell.name, Is.EqualTo("Sacrificial wall enamel"));
            Assert.That(cell.IsServicePane, Is.False);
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

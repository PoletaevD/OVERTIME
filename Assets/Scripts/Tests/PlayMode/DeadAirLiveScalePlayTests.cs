#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DeadAirLiveScalePlayTests
    {
        [UnityTest]
        public IEnumerator EnlargedActualPivotsStayInsideTheBowlAndOwnTheirShootableGeometry()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            player.enabled = false;
            director.ExecutorTestInvulnerable = true;
            Assert.That(route.DebugTravelCampaign(route.RoomCount - 1, 0), Is.True);
            while (route.Transferring) yield return null;
            DeadAirWalkIn.FromRoomEntry(director, route, player);
            var arena = route.ActiveRoom.GetComponent<DeadAirArena>();
            var fight = route.Current.DeadAir;
            fight.SampleQaClock(0d);
            var portrait = Find(arena.transform, "DEAD AIR / observer-facing presentation");
            var artGlass = Find(portrait, "BeatTarget");
            Assert.That(portrait.lossyScale.x, Is.EqualTo(2f).Within(.0001f));
            Assert.That(Vector3.Distance(artGlass.position, arena.TargetPoint), Is.LessThan(.0005f));
            var mesh = portrait.GetComponentsInChildren<MeshFilter>();
            Assert.That(mesh.Length, Is.GreaterThan(15), "Check the imported DJ, not backup geometry.");
            foreach (var direction in new[] {Vector3.down,Vector3.up,Vector3.right,Vector3.forward})
            {
                var observer = arena.Center + direction * 17.4f;
                var sight = (arena.TargetPoint - observer).normalized;
                var up = DeadAirPortrait.StableUp(sight,-direction,Vector3.right);
                foreach (var phase in new[] {DeadAirPhase.Carrier,DeadAirPhase.Blackout,DeadAirPhase.Reprise})
                {
                    foreach (var reduced in new[] {false,true})
                    {
                        for (var beat=0; beat<16; ++beat)
                        {
                            var now = beat * 2.131d + .185d;
                            arena.Signal(observer,up,sight,phase,now,.29f,true,false,2,reduced,.78f);
                            Assert.That(Vector3.Distance(artGlass.position, arena.TargetPoint), Is.LessThan(.0005f));
                            foreach (var piece in mesh) Inside(piece,arena.Center,arena.Radius);
                        }
                    }
                    yield return null;
                }
            }

            // Resume the encounter's real orientation/orbit logic for actual pods.
            fight.SampleQaClock(3.61d);
            Assert.That(fight.StageMoves.OrbitMask,Is.EqualTo(3));
            for (int lane = 0; lane < 2; ++lane)
            {
                var actual = Find(arena.transform,"Feedback amplifier " + (lane + 1));
                Assert.That(actual.gameObject.activeInHierarchy, Is.True);
                Assert.That(actual.lossyScale.x, Is.EqualTo(2f).Within(.0001f));
                var at = fight.StageMoves.OrbitPosition(lane);
                Assert.That(Vector3.Distance(at,actual.position),Is.LessThan(.0001f),
                    "Shoots at the moving housing the user actually sees.");
                foreach (var part in actual.GetComponentsInChildren<MeshFilter>()) Inside(part,arena.Center,arena.Radius);
                var outwards = (at-arena.TargetPoint).normalized;
                var ray = new Ray(arena.TargetPoint,outwards);
                Assert.That(fight.StageMoves.FindAmp(ray,out var registered,out var depth),Is.True);
                Assert.That(registered,Is.EqualTo(lane));
                Assert.That(depth,Is.EqualTo(Vector3.Distance(at,arena.TargetPoint)-1.28f).Within(.0003f));
                Assert.That(Vector3.Distance(at,arena.TargetPoint),Is.GreaterThan(7.79f));
            }
        }

        private static void Inside(MeshFilter piece,Vector3 center,float radius)
        {
            if (piece.sharedMesh == null || !piece.gameObject.activeInHierarchy) return;
            // Check transformed local mesh bounds, not the inflated world-space AABB.
            var bounds = piece.sharedMesh.bounds;
            var ext = bounds.extents;
            float far = 0f;
            for (var signs = 0; signs < 8; ++signs)
            {
                var p = bounds.center + new Vector3((signs&1)!=0?ext.x:-ext.x,
                    (signs&2)!=0?ext.y:-ext.y,(signs&4)!=0?ext.z:-ext.z);
                far = Mathf.Max(far,Vector3.Distance(piece.transform.TransformPoint(p),center));
            }
            Assert.That(far,Is.LessThan(radius-.10f),piece.name);
        }

        private static Transform Find(Transform root,string name)
        {
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
                if (node.name == name) return node;
            Assert.Fail("Missing " + name);
            return null;
        }
    }
}
#endif

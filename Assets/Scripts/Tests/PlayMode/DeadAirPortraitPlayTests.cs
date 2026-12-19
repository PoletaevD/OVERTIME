#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DeadAirPortraitPlayTests
    {
        [UnityTest]
        public IEnumerator LiveTheatreBeamsRespectTheShellAndKeepFocusOnTheAuthoritativeCore()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            player.enabled = false;
            Assert.That(route.DebugTravelCampaign(route.RoomCount - 1, 0), Is.True);
            while (route.Transferring) yield return null;
            var arena = route.ActiveRoom.GetComponent<DeadAirArena>();
            var strip = Find(arena.transform, "Batched optical projections");
            var view = strip.GetComponent<MeshRenderer>();
            var slot = strip.GetComponent<MeshFilter>();
            var film = view.sharedMaterial;
            var mesh = slot.sharedMesh;
            Assert.That(film.HasProperty("_StagePortrait"), Is.True);
            Assert.That(film.GetVector("_StagePortrait").w, Is.Zero, "No pre-show attenuation.");

            DeadAirWalkIn.FromRoomEntry(director, route, player);
            route.Current.DeadAir.SampleQaClock(1.77d);
            VerifyFocus();
            var firstTarget = arena.TargetPoint;
            route.Current.DeadAir.SampleQaClock(3.8d);
            Assert.That(Vector3.Distance(firstTarget,arena.TargetPoint),Is.GreaterThan(1f));
            VerifyFocus();

            var movingGalleries = false;
            foreach (var t in arena.GetComponentsInChildren<Transform>(true))
                movingGalleries |= t.name == "DEAD AIR / stepped acoustic gallery and stage rakers";
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var colours = new List<Color>();
            var shapes = new List<Vector4>();
            var eye = player.AimRay.origin;
            var up = player.AimUp;
            var heading = player.CameraRig.Heading;

            foreach (var phase in new[] {DeadAirPhase.Carrier,DeadAirPhase.Blackout,DeadAirPhase.Reprise})
            {
                var early = Sample(phase,1.42d,false);
                var later = Sample(phase,3.8d,false);
                var quiet = Sample(phase,1.42d,true);
                var quietLater = Sample(phase,3.8d,true);
                for (var i = 0; i < quiet.Length; ++i)
                    Assert.That(Vector3.Distance(quiet[i],quietLater[i]),Is.LessThan(.006f),
                        "Same-phase Reduced Motion fixtures must be parked.");
                if (movingGalleries)
                {
                    var lead = phase == DeadAirPhase.Carrier ? 0 : phase == DeadAirPhase.Blackout ? 2 : 1;
                    Assert.That(Vector3.Angle(early[lead],later[lead]),Is.GreaterThan(2.5f),
                        "The primary spot must sweep between drops at this real wall.");
                }
            }

            Vector3[] Sample(DeadAirPhase phase,double seconds,bool reduced)
            {
                arena.Signal(eye,up,heading,phase,seconds,.18f,false,false,0,reduced,0f);
                VerifyFocus();
                Assert.That(slot.sharedMesh,Is.SameAs(mesh),"The dynamic beam vertices must reuse the same mesh.");
                Assert.That(view.sharedMaterial,Is.SameAs(film),"Do not instance a per-frame optic material.");
                Assert.That(view.enabled,Is.True);
                mesh.GetUVs(0,shapes);
                mesh.GetVertices(positions);
                mesh.GetNormals(normals);
                mesh.GetColors(colours);
                // The selected club set has four directed stage heads. The two
                // mirrored emitters and their busy field of flecks are no longer lit.
                const int trianglesPerCone = 12 * 6;
                Assert.That(mesh.GetIndexCount(0),Is.EqualTo(4u * trianglesPerCone));
                var endpoints = new Vector3[4];
                var brightest = 0f;
                for (var j=0;j<endpoints.Length;++j)
                {
                    var first=j*trianglesPerCone;
                    var start=positions[first]-normals[first]*shapes[first].y;
                    var end=positions[first+2]-normals[first+2]*shapes[first+2].y;
                    endpoints[j]=end;
                    Assert.That(start.magnitude,Is.LessThan(arena.Radius-.2f));
                    Assert.That(end.magnitude,Is.EqualTo(arena.Radius-.012f).Within(.00035f),
                        "The projection belongs to the analytical sphere, not the camera plane.");
                    Assert.That(shapes[first].y,Is.EqualTo(movingGalleries ? .08f : .06f).Within(.00001f));
                    Assert.That(shapes[first+2].y,Is.InRange(movingGalleries?1.39f:.70f,movingGalleries?3.001f:1.421f));
                    var tint=colours[first];
                    Assert.That(tint.maxColorComponent,Is.GreaterThan(.0004f),"Dim secondary light is still connected.");
                    brightest=Mathf.Max(brightest,tint.maxColorComponent);
                    for(var k=first;k<first+trianglesPerCone;++k)
                    {
                        Assert.That(shapes[k].z,Is.EqualTo(1f),"Reflection flecks must not creep back into the set.");
                        Assert.That(Vector3.Distance(positions[k]-normals[k]*shapes[k].y,
                            shapes[k].x==0f?start:end),Is.LessThan(.00015f));
                        Assert.That(colours[k],Is.EqualTo(tint));
                    }
                }
                Assert.That(brightest,Is.GreaterThan(movingGalleries ? .049f : .010f),
                    "There is a real luminous primary spot in every phase and accessibility mode.");
                return endpoints;
            }

            void VerifyFocus()
            {
                var focus=film.GetVector("_StagePortrait");
                Assert.That(Vector3.Distance((Vector3)focus,arena.TargetPoint),Is.LessThan(.0002f));
                Assert.That(focus.w,Is.EqualTo(4.6f).Within(.0001f),
                    "The deliberate wide exclusion covers the live CRT flank monitors and does not mask the stage.");
            }
        }

        [UnityTest]
        public IEnumerator LiveBossTurnsTheActualGlassAndDeckWhileTheLegacyScoringCoreDoesNotMove()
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

            var fight = route.Current.DeadAir;
            var arena = route.ActiveRoom.GetComponent<DeadAirArena>();
            Assert.That(arena, Is.Not.Null);
            fight.Attacks.ScoreSeed = DeadAirClubQaSeed.Find(false);
            fight.SampleQaClock(0d);
            var flight = Find(arena.transform, "Station engineer / flight root");
            var display = Find(flight, "DEAD AIR / observer-facing presentation");
            var visualCore = Find(display, "BeatTarget");
            var front = Find(display, "FrontAnchor");
            var deck = Find(display, "Deck_L");
            var body = Find(display, "BodyRoot");
            Assert.That(visualCore.IsChildOf(body), Is.True);
            Assert.That(deck.IsChildOf(body), Is.True);

            var camOrigin = player.AimRay.origin;
            var camLook = player.AimRay.direction;
            var camUp = player.AimUp;
            var avatar = player.transform.position;
            GameObject legacy = null;
            try
            {
                // Real production FBX and same animation, independently under the old
                // yaw-only parent, validates the world position used by aim and attacks.
                var art = Resources.Load<GameObject>("DeadAir/DeadAirBoss");
                Assert.That(art, Is.Not.Null);
                legacy = new GameObject("QA: original yaw-only pivot");
                var original = Object.Instantiate(art, legacy.transform, false);
                var oldCore = Find(original.transform, "BeatTarget");
                var motion = original.AddComponent<DeadAirMotion>();
                motion.Bind(original.transform);

                const double seconds = 4.12d;
                const float beat = .38f, impulse = .16f;
                arena.Signal(camOrigin, camUp, player.CameraRig.Heading, DeadAirPhase.Carrier, seconds, beat,
                    false, false, 0, false, impulse);
                var viewOrigin = arena.TargetPoint;
                foreach (var direction in new[] { Vector3.down, Vector3.up, Vector3.right, Vector3.back })
                {
                    var eye = viewOrigin + direction * 13f;
                    var up = -direction;
                    var heading = DeadAirPortrait.StableUp(direction, Vector3.up, Vector3.right);
                    var actualCameraUp = Vector3.Cross(-direction, Vector3.Cross(up, heading)).normalized;
                    var stop = Time.realtimeSinceStartupAsDouble + 4d;
                    for (;;)
                    {
                        arena.Signal(eye, up, heading, DeadAirPhase.Carrier, seconds, beat, false, false, 0, false, impulse);
                        legacy.transform.SetPositionAndRotation(flight.position, flight.rotation);
                        motion.Present(DeadAirPhase.Carrier, seconds, beat, false, false, 0, eye, false, impulse);
                        Assert.That(Vector3.Distance(oldCore.position, arena.TargetPoint), Is.LessThan(.0003f),
                            "Pitch/roll must never change the legacy target motion.");
                        Assert.That(Vector3.Distance(visualCore.position, arena.TargetPoint), Is.LessThan(.0003f),
                            "The visible glass tracks the same point used for hit and boss launch origins.");
                        Assert.That(Vector3.Dot(flight.up, arena.transform.up), Is.GreaterThan(.99994f));
                        var face = (front.position - visualCore.position).normalized;
                        var wants = (eye - arena.TargetPoint).normalized;
                        if (Vector3.Dot(face, wants) > .9992f &&
                            Vector3.Dot(display.up, actualCameraUp) > .85f)
                            break;
                        Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(stop),
                            $"Model cannot acquire the complete orientation at observer {direction}.");
                        yield return null;
                    }
                    var shot = new Ray(eye, (arena.TargetPoint - eye).normalized);
                    Assert.That(arena.TestCore(shot), Is.True);
                    Assert.That(Vector3.Distance(player.AimRay.origin, camOrigin), Is.LessThan(.0001f));
                    Assert.That(Vector3.Dot(player.AimRay.direction, camLook), Is.GreaterThan(.99999f));
                    Assert.That(Vector3.Dot(player.AimUp, camUp), Is.GreaterThan(.99999f));
                    Assert.That(Vector3.Distance(player.transform.position, avatar), Is.LessThan(.0001f));
                }

                // Rejoin the real stationary player eye after the synthetic observer
                // positions. Then trigger the normal DSP warning and world launch.
                var settleBy = Time.realtimeSinceStartupAsDouble + 1.4d;
                do
                {
                    fight.SampleQaClock(1.831d);
                    yield return null;
                }
                while (Time.realtimeSinceStartupAsDouble < settleBy);
                AssertAligned();
                fight.SampleQaClock(3.14d); // actual Needle charge, applies ThreatTell AFTER PaintAt.
                AssertAligned();
                fight.SampleQaClock(5.401d);
                director.Advance(TemporalTimeline.TickDuration, default);
                director.Advance(TemporalTimeline.TickDuration, default);
                Assert.That(fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.NeedleSweep));
                fight.SampleQaClock(5.447d); // first world flight sample carries the recoil tell.
                AssertAligned();

                void AssertAligned()
                {
                    var eye = player.AimRay.origin;
                    var aim = (eye - fight.Target).normalized;
                    Assert.That(Vector3.Distance(visualCore.position, fight.Target), Is.LessThan(.0003f),
                        "Threat tells must not move the visible CRT off the authoritative center.");
                    Assert.That(Vector3.Dot((front.position - visualCore.position).normalized, aim), Is.GreaterThan(.985f));
                }
            }
            finally
            {
                if (legacy != null) Object.DestroyImmediate(legacy);
            }
        }

        private static Transform Find(Transform root, string name)
        {
            Assert.That(root, Is.Not.Null);
            foreach (var item in root.GetComponentsInChildren<Transform>(true))
                if (item.name == name) return item;
            Assert.Fail("Missing real imported node: " + name);
            return null;
        }
    }
}
#endif

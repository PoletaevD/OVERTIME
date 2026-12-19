#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class AnnexNightPlayTests
    {
        [UnityTest]
        public IEnumerator LiveActsAndAlternateAnnexRoomsReachTheSameGradeWithOneAuthoredFacade()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = director.ControlledPlayer;
            player.enabled = false;
            director.ExecutorTestInvulnerable = true;
            const int entry = MeridianCampaign.SecurityLength;
            Assert.That(route.CurrentNode.Deck, Is.EqualTo(1));
            Assert.That(route.ActiveRoom.GetComponent<AnnexNightLighting>(), Is.Null);
            Assert.That(GradeInArchitecture(route.ActiveRoom), Is.Zero);

            yield return Travel(route, entry, 0);
            var first = Night(route);
            Assert.That(first.Mood, Is.InRange(.03f, .20f));
            var firstMood = first.Mood;
            Assert.That(first.Skull, Is.Null, "Not a live exit before the lock is opened.");
            yield return Travel(route, entry + 3, 0);
            var a = Night(route);
            Assert.That(a.Mood, Is.GreaterThan(firstMood));
            var mid = a.Mood;
            var id = route.CurrentNode.Room.Id;
            yield return Travel(route, entry + 3, 1);
            Assert.That(route.CurrentNode.Room.Id, Is.Not.EqualTo(id), "The alternate branch is an actual different room.");
            Assert.That(Night(route).Mood, Is.EqualTo(mid).Within(1e-5f));
            yield return Travel(route, route.RoomCount - 2, 0);
            var late = Night(route);
            Assert.That(route.CurrentNode.Room.Id, Is.EqualTo("annex-seal"), "The last quiet gateway remains authored.");
            Assert.That(route.ActiveRoom.GetComponent<DepartmentRoom>(), Is.Null);
            var activeParts = route.ActiveRoom.GetComponentsInChildren<MeshRenderer>();
            var ratchet = activeParts.Single(r => r.name == "Chronometer / ratchet");
            var second = activeParts.Single(r => r.name == "Chronometer / second");
            Assert.That(ratchet.enabled && second.enabled, Is.True, "Both real clock meshes must be drawn.");
            Assert.That(ratchet.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(30));
            Assert.That(second.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(12));
            Assert.That(late.Mood, Is.GreaterThan(mid + .33f));
            var key = route.ActiveRoom.GetComponentsInChildren<Light>(true).Single(l => l.name == "Overhead work lamp");
            Assert.That(key.intensity, Is.GreaterThan(15f), "Enemy task illumination is retained independently of the shell.");

            var room = route.ActiveRoom;
            player.CameraRig.ReducedMotion = true;
            var point = room.transform.TransformPoint(new Vector3(0f, .89f, 4.15f));
            player.PlaceAt(point, Quaternion.identity);
            Physics.SyncTransforms();
            director.Advance(0d, default);
            Assert.That(route.Current.State, Is.EqualTo(EncounterState.Active));
            Assert.That(late.Skull, Is.Null);
            Assert.That(route.DebugClearRoom(), Is.True);
            Assert.That(route.Passage, Is.Not.Null);
            Assert.That(late.Skull, Is.Not.Null);
            Assert.That(late.Skull.enabled, Is.False, "Opening cannot flash the sign on.");
            var skull = late.Skull;
            var source = Resources.Load<GameObject>(DeadAirAfterlife.Asset).GetComponentsInChildren<MeshFilter>(true)
                .Single(mesh => mesh.name == "AfterlifeSkull");
            Assert.That(skull.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(source.sharedMesh));
            Assert.That(skull.GetComponentInChildren<Collider>(), Is.Null);
            var extent = room.transform.InverseTransformPoint(skull.transform.position).y - skull.localBounds.extents.y;
            Assert.That(extent, Is.GreaterThan(room.SocketOpening.y + .40f));
            Assert.That(skull.transform.parent, Is.SameAs(room.transform));
            var position = room.transform.InverseTransformPoint(skull.transform.position);
            var opening = room.SocketOpening;
            Assert.That(position.x - skull.localBounds.extents.x, Is.GreaterThan(opening.x * .5f - 1f),
                "The full authored skull sits in the upper corner, out from under the clock crown.");
            Assert.That(position.x + skull.localBounds.extents.x, Is.LessThan(opening.x * .5f));
            var roof = room.transform.Find("Architecture/Room Ceiling").localPosition.y - .35f;
            var x = (position.x - skull.localBounds.extents.x) * .93f - .16f;
            var radius = Mathf.Min((roof - 4.1f) * .49f, 2.3f);
            var dial = room.transform.InverseTransformPoint(ratchet.transform.position);
            var hand = room.transform.InverseTransformPoint(second.transform.position);
            var exit = room.transform.InverseTransformPoint(room.Exit.position);
            Assert.That(dial.y, Is.EqualTo(roof * .5f + 1.93f).Within(.025f), "Dial centre is measured on the live mesh transform.");
            Assert.That(dial.x, Is.EqualTo(exit.x).Within(.08f));
            Assert.That(Mathf.Abs(dial.z - exit.z), Is.LessThan(1.7f), "Clock belongs to the exit, not the room entry.");
            Assert.That(Vector2.Distance(new Vector2(hand.x,hand.y), new Vector2(dial.x,dial.y)), Is.LessThan(.03f));
            var clockBottom = dial.y - Mathf.Sqrt(Mathf.Max(0f, radius * radius - x * x));
            Assert.That(position.y + skull.localBounds.extents.y, Is.LessThan(clockBottom - .07f),
                "Uppermost headset trace clears the existing clock even with a perspective allowance.");
            // Retrigger the existing presentation notification; no new renderer, deferred
            // object, or restart of the smooth fade is allowed.
            late.OpenPassage(route.Passage);
            yield return new WaitForSecondsRealtime(.32f);
            Assert.That(late.Opacity, Is.Positive.And.LessThan(.60f));
            Assert.That(skull.enabled, Is.True);
            var justOpened = late.Opacity;
            late.OpenPassage(route.Passage);
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(late.Opacity, Is.GreaterThan(justOpened));
            Assert.That(room.GetComponentsInChildren<MeshRenderer>(true).Count(r => r.name == AnnexNightLighting.LintelName), Is.EqualTo(1));
            Assert.That(route.Passage.GetComponentsInChildren<Canvas>(true).Any(c => c.name == "Reward Sign"), Is.True);
            Assert.That(route.Passage.Crossing(route.Passage.CrossingPoint(0)), Is.Zero);
        }

        private static AnnexNightLighting Night(SectorRoute route)
        {
            var room = route.ActiveRoom;
            var light = room.GetComponent<AnnexNightLighting>();
            Assert.That(light, Is.Not.Null, route.CurrentNode.Room.Id);
            Assert.That(GradeInArchitecture(room), Is.EqualTo(light.Mood).Within(1e-5f));
            return light;
        }

        private static float GradeInArchitecture(RoomRuntime room)
        {
            var department = room.GetComponent<DepartmentRoom>();
            string expectedShell = department == null ? "Architectural shell" : "Department threshold steel";
            var shell = room.GetComponentsInChildren<Renderer>(true).Single(r => r.name == expectedShell);
            Assert.That(shell.enabled && shell.gameObject.activeInHierarchy, Is.True);
            float grade = shell.sharedMaterial.GetFloat("_AnnexNight");
            if (department != null && department.Plan.IsAnnex)
                AssertActualAtlasGrade(room, department.Plan, grade);
            return grade;
        }

        // Compare native materials in the real URP render groups to an ungraded control of
        // exactly the same family/seed; the source atlas has no _AnnexNight shader property.
        private static void AssertActualAtlasGrade(RoomRuntime room, DepartmentPlan plan, float grade)
        {
            var live = room.GetComponentInChildren<DepartmentKit>();
            Assert.That(live, Is.Not.Null);
            Assert.That(live.RenderedSurfaces.Count, Is.Positive);
            var controlRoot = new GameObject("Inactive material control");

            try
            {
                var control = controlRoot.AddComponent<DepartmentKit>();
                control.enabled = false;  // A control must never submit draws to the scene.
                control.Begin(controlRoot.transform, plan, 0f);
                control.Place(plan.Family, RoomKitPiece.Floor, Vector3.zero, Quaternion.identity, Vector3.one);
                Assert.That(control.RenderedSurfaces.Count, Is.Positive);
                var expected = Color.Lerp(Color.white, new Color(.43f,.57f,.74f), grade);
                foreach(var pair in control.RenderedSurfaces)
                {
                    Assert.That(live.RenderedSurfaces.TryGetValue(pair.Key, out var actual), Is.True);
                    Assert.That(actual, Is.Not.SameAs(pair.Key), "Do not tint the imported material across rooms.");
                    int id = Shader.PropertyToID(pair.Value.HasProperty("_BaseColor") ? "_BaseColor" : "_Color");
                    var neutral = pair.Value.GetColor(id);
                    var current = actual.GetColor(id);
                    Assert.That(neutral.r + neutral.g + neutral.b, Is.GreaterThan(.1f));
                    Assert.That(current.r, Is.EqualTo(neutral.r * expected.r).Within(.003f));
                    Assert.That(current.g, Is.EqualTo(neutral.g * expected.g).Within(.003f));
                    Assert.That(current.b, Is.EqualTo(neutral.b * expected.b).Within(.003f));
                }
            }
            finally
            {
                Object.Destroy(controlRoot);
            }
        }

        private static IEnumerator Travel(SectorRoute route, int depth, int branch)
        {
            Assert.That(route.DebugTravelCampaign(depth, branch), Is.True);
            var until = Time.realtimeSinceStartupAsDouble + 5d;
            while (route.Transferring && Time.realtimeSinceStartupAsDouble < until) yield return null;
            Assert.That(route.Transferring, Is.False);
            Assert.That(route.RoomIndex, Is.EqualTo(depth));
            yield return null;
        }
    }
}
#endif

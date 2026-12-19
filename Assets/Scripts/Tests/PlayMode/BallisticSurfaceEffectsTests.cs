#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class BallisticSurfaceEffectsTests
    {
        private const float Step = (float)TemporalTimeline.TickDuration;
        private static readonly Vector3 s_origin = new(129f, 90f, -106f);
        private static readonly Ray s_view = new(s_origin, Vector3.forward);

        [UnityTest]
        public IEnumerator FastPlayerImpactKeepsArrivalAndScarsInTheWorldTimeline()
        {
            yield return SceneManager.LoadSceneAsync("Security Sector", LoadSceneMode.Single);
            yield return null;
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var pool = director.PlayerProjectiles;
            var effects = pool.SurfaceEffects;
            var wall = NewWall("Clean concrete", s_origin + Vector3.forward * 3f);
            try
            {
                director.SetRewardSelection(false);
                pool.Capture(2);
                var shot = new ProjectileBallistics(WeaponId.Deadline, 1, 0, .74f, 1f, 0f, 0f, 0f, 0f);
                Assert.That(pool.TryLaunchVolley(s_view, Vector3.up, Vector3.right * .24f, 94f, .9f,
                    50f, .055f, 20f, Physics.DefaultRaycastLayers, false, false, shot, 1, 0f, 0f, 0f), Is.True);
                for (var t = 0; t < 5; t++)
                {
                    pool.Simulate(Step);
                    pool.SimulateArc(Step);
                }
                Assert.That(pool.ActiveCount, Is.Zero);
                pool.Capture(3);
                effects.Present(s_view, false, false, false, 0f);
                Assert.That(effects.ActiveMarks, Is.EqualTo(1));
                Assert.That(effects.RenderedChipVertices, Is.Positive);
                Assert.That(effects.RenderedWakeCount, Is.EqualTo(1), "Too fast for a live frame still has a visible terminal leg.");
                var debris = pool.GetComponentsInChildren<MeshFilter>(true).Single(mesh => mesh.name == "World chips / cosmetic only").sharedMesh;
                var flight = pool.GetComponentsInChildren<LineRenderer>().Single(line => line.enabled && line.name.Contains("terminal wake"));
                var before = debris.vertices;
                var head = flight.GetPosition(0);
                Assert.That(flight.GetPosition(flight.positionCount - 1).z, Is.LessThan(head.z - .5f));
                effects.Present(s_view, false, false, true, 0f);
                Assert.That(debris.vertices, Is.EqualTo(before), "Switching visual clock mode without advancing ticks must not move chips.");
                effects.Advance(.06f);
                effects.Present(s_view, false, false, true, 0f);
                Assert.That(debris.vertices, Is.Not.EqualTo(before));
                effects.Advance(3f);
                effects.Present(s_view, false, false, false, 0f);
                Assert.That(effects.ActiveMarks, Is.EqualTo(1), "Scorch outlives sparks, smoke and flight.");
                Assert.That(effects.RenderedWakeCount, Is.Zero);
                Assert.That(effects.RenderedChipVertices, Is.Zero);

                pool.Restore(3);
                effects.Present(s_view, false, true, false, 0f);
                Assert.That(debris.vertices, Is.EqualTo(before));
                Assert.That(flight.GetPosition(0), Is.EqualTo(head));
                pool.Restore(2);
                effects.Present(s_view, false, true, false, 0f);
                Assert.That(effects.ActiveMarks, Is.Zero);
                Assert.That(effects.RenderedChipVertices, Is.Zero);
                Assert.That(effects.RenderedWakeCount, Is.Zero, "A discarded future cannot leave a frozen bullet wake.");
            }
            finally
            {
                Object.Destroy(wall.gameObject);
            }
        }

        [Test]
        public void ReceiversAreBoundedAndDoNotCreateHolesOrTreatAlloyLikeStone()
        {
            var root = new GameObject("Material test");
            var wall = NewWall("Alloy plate", s_origin + Vector3.forward * 3f, 28f);
            var optical = NewWall("Optical service screen", s_origin + Vector3.forward * 4f, 1f);
            using var batch = new BallisticSurfaceEffects(root.transform,
                Resources.Load<Material>("Projectile Forms/Flight Tracer"), 5);
            try
            {
                for (var i = 0; i < BallisticSurfaceEffects.MarkLimit + 6; i++)
                {
                    var p = wall.bounds.center + Vector3.right * ((i - 35) * .30f) - Vector3.forward * .12f;
                    batch.Record(wall, p, Vector3.back, Vector3.forward,
                        ProjectileFlightVisual.Form.Directive, WeaponPayload.None, ImpactSurface.Alloy, true, false, 3f, Vector3.zero, 0f);
                }
                batch.Record(optical, optical.bounds.center - Vector3.forward * .12f, Vector3.back, Vector3.forward,
                    ProjectileFlightVisual.Form.Slug, WeaponPayload.None, ImpactSurface.Optical, true, true, 3f, Vector3.zero, 0f);
                batch.Present(s_view, false, false, false, 0f);
                Assert.That(batch.ActiveMarks, Is.EqualTo(BallisticSurfaceEffects.MarkLimit));
                Assert.That(batch.RenderedWakeCount, Is.LessThanOrEqualTo(BallisticSurfaceEffects.BurstLimit));
                Assert.That(batch.RenderedChipVertices, Is.Zero, "Neither structural alloy nor an authored pane throws fake masonry.");
                Assert.That(root.GetComponentsInChildren<Collider>().Length, Is.Zero);
                Assert.That(wall.enabled && optical.enabled, Is.True);
                Assert.That(root.GetComponentsInChildren<MeshRenderer>().Length, Is.EqualTo(3), "Three pooled material batches regardless of shot count.");
                var scar = root.GetComponentsInChildren<MeshRenderer>(true).Single(draw => draw.name == "World decals / contact scars");
                Assert.That(scar.enabled && scar.sharedMaterial.shader.isSupported, Is.True);
                wall.enabled = false;
                Assert.That(batch.ActiveMarks, Is.Zero, "No floating mark left after its receiver is disabled.");
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(wall.gameObject);
                Object.Destroy(optical.gameObject);
            }
        }

        [Test]
        public void EdgeStampClipsAndReducedMotionDisablesTheTravelWake()
        {
            var root = new GameObject("Edge test");
            var wall = NewWall("Concrete edge", s_origin + Vector3.forward * 3f, .44f);
            using var batch = new BallisticSurfaceEffects(root.transform,
                Resources.Load<Material>("Projectile Forms/Flight Tracer"), 2);
            try
            {
                var point = wall.bounds.center - Vector3.forward * .12f + Vector3.right * .19f;
                batch.Record(wall,point,Vector3.back,Vector3.forward,ProjectileFlightVisual.Form.Deadline, WeaponPayload.Cryo,
                    ImpactSurface.Ceramic,true,false,3f,Vector3.zero,0f);
                batch.Present(s_view,true,false,false,0f);
                Assert.That(batch.ActiveMarks, Is.EqualTo(1));
                Assert.That(batch.RenderedChipVertices, Is.InRange(12,24));
                Assert.That(batch.RenderedWakeCount, Is.Zero);
                var mesh = root.GetComponentsInChildren<MeshFilter>(true).Single(filter => filter.name == "World decals / contact scars").sharedMesh;
                Assert.That(mesh.vertices.Max(p => p.x), Is.LessThanOrEqualTo(wall.bounds.max.x + .002f));
                Assert.That(mesh.vertices.All(p => p.z < wall.bounds.min.z && p.z > wall.bounds.min.z - .012f), Is.True);
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(wall.gameObject);
            }
        }

        [Test]
        public void PrimaryWeaponsUseNineReadableOpticalFamiliesAndHostileStillOwnsSeven()
        {
            var forms = new [] {
                ProjectileFlightVisual.Form.Directive, ProjectileFlightVisual.Form.Compliance, ProjectileFlightVisual.Form.Pellet,
                ProjectileFlightVisual.Form.Deadline, ProjectileFlightVisual.Form.MicroPulse, ProjectileFlightVisual.Form.ReformCharge,
                ProjectileFlightVisual.Form.CommandPulse, ProjectileFlightVisual.Form.Disk, ProjectileFlightVisual.Form.OvertimePulse
            };
            Assert.That(forms.Select(f => ProjectileFlightVisual.Lens(f, true)).Distinct().Count(), Is.EqualTo(forms.Length));
            Assert.That(forms.Select(ProjectileFlightVisual.PlayerTrace).Distinct().Count(), Is.EqualTo(forms.Length));
            Assert.That(forms.All(f => ProjectileFlightVisual.PlayerTrace(f).length >= 1.5f), Is.True);
            Assert.That(forms.All(f => ProjectileFlightVisual.Lens(f, false) == 7), Is.True);
        }

        private static BoxCollider NewWall(string name, Vector3 center, float width = 8f)
        {
            var wall = new GameObject(name).AddComponent<BoxCollider>();
            wall.transform.position = center;
            wall.size = new Vector3(width, 5f, .24f);
            Physics.SyncTransforms();
            return wall;
        }
    }
}
#endif

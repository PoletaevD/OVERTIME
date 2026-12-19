using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class WingTests
    {
        [Test]
        public void DirectionStencilsPickTheWideAisleOnBothSwitchbacks()
        {
            foreach (var (x, span, halfRoom) in new[] { (2.65f, 10.3f, 8.5f), (-2.65f, 10.3f, 8.5f), (-8f, 12.9f, 14.5f), (8.2f, 12.6f, 14.5f) })
            {
                var sign = MeridianHall.Millwork.Aisle(x);
                var gap = halfRoom - sign * x - span * .5f;
                var other = halfRoom + sign * x - span * .5f;
                Assert.That(gap, Is.GreaterThan(other));
                Assert.That(gap, Is.GreaterThan(4f));
            }
            Assert.That(MeridianHall.Millwork.Aisle(0), Is.Zero);
        }

        [Test]
        public void InlaidFixturesStayInsideTheirPhysicalBoundsOnBothShifts()
        {
            var samples = new[]
            {
                ("Credential Turnstile", new Vector3(1.72f, 1, .62f)),
                ("Generator Foundation", new Vector3(7.6f, 1.12f, 8.6f)),
                ("Checkpoint Island", new Vector3(4.6f, 2.8f, 3.1f)),
                ("Inspection Partition", new Vector3(10.3f, 3.8f, .70f)),
                ("West Security Partition", new Vector3(12.9f, 5.4f, .95f)),
                ("Freight Container", new Vector3(4.1f, 2.9f, 5.6f)),
                ("Inspection Stack", new Vector3(3.053f, 1.64f, 4.2735f)),
                ("Track Divider", new Vector3(1.8f, 3.2f, 15)),
                ("Production Spine", new Vector3(2.6f, 2, 12))
            };
            for (var layout = 0; layout < 4; layout++)
            foreach (var (label, size) in samples)
            {
                var center = new Vector3(layout < 2 ? -2.65f : 2.65f, size.y * .5f, 18.8f);
                var first = Shape(false);
                var second = Shape(true);
                Assert.That(first, Is.Not.EqualTo(second), label + " should not be just a recolor");

                int Shape(bool records)
                {
                    var mesh = new MeridianMesh();
                    var skin = new MeridianHall.Millwork(mesh, records, layout);
                    Assert.That(skin.Fit(label, center, size), Is.True, label);
                    Assert.That(mesh.TriangleCount, Is.InRange(1, 2500), label);
                    CheckEnvelope(mesh, new Bounds(center, size), label);
                    return mesh.TriangleCount;
                }
            }
        }

        [Test]
        public void TraysStayAboveTheUndersideAndUnknownFixturesFallThrough()
        {
            foreach (var size in new[] { new Vector3(2.45f, .45f, 14), new Vector3(22.6f, .56f, 3.2f) })
            {
                var mesh = new MeridianMesh();
                var skin = new MeridianHall.Millwork(mesh, true, 1);
                var center = new Vector3(5, 6, 12);
                Assert.That(skin.Fit("Unmapped", center, Vector3.one * 3f), Is.False);
                Assert.That(mesh.TriangleCount, Is.Zero);
                skin.Soffit(center, size);
                Assert.That(mesh.TriangleCount, Is.InRange(1, 56));
                CheckEnvelope(mesh, new Bounds(center, size), "Gallery underside");
            }
        }

        private static void CheckEnvelope(MeridianMesh source, Bounds authored, string label)
        {
            // Bake into a disabled, isolated hierarchy: read the actual mesh bounds, not a second
            // copy of the placement math. No active renderer or delayed destruction in Edit Mode.
            var group = new GameObject(label);
            group.SetActive(false);
            try
            {
                var baked = source.Bake(group.transform, label, null);
                var owner = baked.GetComponent<MeridianGeometryOwner>();
                var rendered = owner.Mesh.bounds;
                Object.DestroyImmediate(owner.Mesh);
                owner.Mesh = null;
                authored.Expand(.0002f);
                Assert.That(authored.Contains(rendered.min) && authored.Contains(rendered.max), Is.True, label + ": " + rendered);
            }
            finally { Object.DestroyImmediate(group); }
        }

        [Test]
        public void FloorStampCoordinatesAreInsideTheDrawnInkAndSplitHasAnHonestSafeCentre()
        {
            Assert.That(ClockPunch.Contains(PunchDie.Ledger,new Vector3(4.34f,0f,1.30f)),Is.True);
            Assert.That(ClockPunch.Contains(PunchDie.Ledger,new Vector3(-4.36f,0f,0f)),Is.False);
            Assert.That(ClockPunch.Contains(PunchDie.Ledger,new Vector3(0f,0f,-1.32f)),Is.False);
            Assert.That(ClockPunch.Contains(PunchDie.Seal,new Vector3(1.50f,0f,1.50f)),Is.True);
            Assert.That(ClockPunch.Contains(PunchDie.Seal,new Vector3(1.54f,0f,1.54f)),Is.False);
            Assert.That(ClockPunch.Contains(PunchDie.Split,new Vector3(1.25f,0f,0f)),Is.False);
            Assert.That(ClockPunch.Contains(PunchDie.Split,new Vector3(1.27f,0f,0f)),Is.True);
            Assert.That(ClockPunch.Contains(PunchDie.Split,new Vector3(-3.81f,0f,0f)),Is.False);
            Assert.That(ClockPunch.Telegraph,Is.GreaterThanOrEqualTo(1.20f));
        }

        [Test]
        public void ArchitectureDoesNotSpendTheGamesRandomStream()
        {
            var state = Random.state;
            try
            {
                Random.InitState(412);
                var expected = Random.value;
                Random.InitState(412);
                var seed = MeridianHall.Seed(804,"atrium",1);
                Assert.That(seed, Is.EqualTo(MeridianHall.Seed(804,"atrium",1)));
                Assert.That(seed, Is.Not.EqualTo(MeridianHall.Seed(804,"atrium",2)));
                Assert.That(seed, Is.Not.EqualTo(MeridianHall.Seed(804,"shaft",1)));
                Assert.That(expected, Is.EqualTo(Random.value));
            }
            finally { Random.state = state; }
        }
    }
}

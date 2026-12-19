using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirPulseSweepTests
    {
        [Test]
        public void ACoreFartherThanThisTickWillNotBeHitUntilTheNextSegmentReachesIt()
        {
            var target = new Vector3(0f, 0f, 12f);
            var first = DeadAirEncounter.BeatCoreTravel(new Ray(Vector3.zero, Vector3.forward), 8f, target, target, 1.55f);
            var next = DeadAirEncounter.BeatCoreTravel(new Ray(new Vector3(0f, 0f, 8f), Vector3.forward), 4f, target, target, 1.55f);
            Assert.That(first, Is.EqualTo(float.PositiveInfinity));
            Assert.That(next, Is.EqualTo(2.45f).Within(.0001f));
        }

        [Test]
        public void CrossingCoreHitsOnlyIfItIntersectsAtTheSameFractionOfTheTick()
        {
            var ray = new Ray(Vector3.zero, Vector3.forward);
            var previous = new Vector3(-3f, 0f, 4f);
            var current = new Vector3(3f, 0f, 4f);
            var travel = DeadAirEncounter.BeatCoreTravel(ray, 8f, previous, current, .35f);
            var misses = DeadAirEncounter.BeatCoreTravel(ray, 17f, previous, current, .35f);
            Assert.That(travel, Is.InRange(3.6f, 4f));
            Assert.That(misses, Is.EqualTo(float.PositiveInfinity), "A target crossing before or after passage does not count.");
        }

        [Test]
        public void GlyphDrawIsStableAndEveryWeaponMountIsUniqueIncludingTheImportedModel()
        {
            var count = 0;
            var namedSockets = new HashSet<Vector3>();
            for (var instance = 1; instance <= 1000; instance++)
            {
                var a = WeaponLootRoll.RollGlyph(173, instance);
                Assert.That(a, Is.EqualTo(WeaponLootRoll.RollGlyph(173, instance)));
                if (a) count++;
            }
            Assert.That(count, Is.InRange(190, 290));
            foreach (WeaponId id in Enum.GetValues(typeof(WeaponId)))
            {
                if (id != WeaponId.SeveranceMkII)
                    Assert.That(namedSockets.Add(GlyphModule.Socket(id, false).Center), Is.True);
            }

            var host = new GameObject("MK II imported GLYPH socket");
            try
            {
                var art = SeveranceMkIIArt.BuildView(host.transform);
                Assert.That(art, Is.Not.Null, "The new mount must come from the imported FBX.");
                var socket = SeveranceMkIIArt.Find(art.View.transform, "Glyph_Socket");
                Assert.That(socket, Is.Not.Null);
                Assert.That(Vector3.Dot(socket.forward, host.transform.forward), Is.GreaterThan(.999f));
                Assert.That(namedSockets.Add(host.transform.InverseTransformPoint(socket.position)), Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }

            Assert.That(namedSockets.Count, Is.EqualTo(Enum.GetValues(typeof(WeaponId)).Length));
            Assert.That(namedSockets.Add(GlyphModule.Socket(WeaponId.Compliance, true).Center), Is.True);
        }
    }
}


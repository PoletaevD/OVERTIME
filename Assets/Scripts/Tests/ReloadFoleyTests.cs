using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Overtime
{
    internal sealed class ReloadFoleyTests
    {
        private static readonly string[] s_shots = { "Unlock", "Eject", "Return", "Seat" };

        [Test]
        public void EveryArsenalAndLoanedCassetteOwnFourNonsharedShortMechanicalVoices()
        {
            var names = System.Enum.GetNames(typeof(WeaponId)).Concat(new[] { "PhaseRail" });
            var all = names.SelectMany(id => s_shots.Select(s =>
                Resources.Load<AudioClip>("Meridian Audio/Reload Foley/" + id + " " + s))).ToArray();
            Assert.That(all.Length, Is.EqualTo(44));
            Assert.That(all.All(a => a && a.channels == 1 && a.frequency == 48000 && a.length is > .07f and < .21f));
            Assert.That(all.Distinct().Count(), Is.EqualTo(44));
        }

        [Test]
        public void CuesCrossExactlyOnceInOrderWhileTimeOnlyRunsForward()
        {
            foreach (WeaponId id in System.Enum.GetValues(typeof(WeaponId)))
            foreach (var beat in new[] { false, true })
            foreach (var rate in new[] { .006f, .013f, .042f })
            {
                float p = 0f;
                int next = 0;
                for (var t = rate; t <= 1f; t += rate)
                {
                    var n = ReloadFoley.Crossing(id, beat, p, t);
                    if (n >= 0) Assert.That(n, Is.EqualTo(next++), $"{id}, beat={beat}, t={t}");
                    p = t;
                }
                Assert.That(next, Is.EqualTo(4));
                Assert.That(ReloadFoley.Crossing(id, beat, .92f, .08f), Is.EqualTo(-1));
                Assert.That(ReloadFoley.Crossing(id, beat, .8f, .8f), Is.EqualTo(-1));
                Assert.That(ReloadFoley.Crossing(id, beat, .0f, .995f), Is.Not.InRange(0, 2));
            }
        }
    }
}

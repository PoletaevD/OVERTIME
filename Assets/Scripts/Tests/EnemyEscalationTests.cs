#if UNITY_INCLUDE_TESTS
using NUnit.Framework;

namespace Overtime.Tests
{
    internal sealed class EnemyEscalationTests
    {
        [Test]
        public void CombatRollIsStableAndDoesNotCouplePersonalShieldAndMagnetism()
        {
            const uint shield = 0xD6E8FEB9u;
            const uint wall = 0xA0761D65u;
            var shielded = 0;
            var magnetic = 0;
            var both = 0;
            for (var run = -500; run < 500; run++)
            {
                var a = SecurityEnemy.RollEscalation(run, 400, 4000217, shield);
                var b = SecurityEnemy.RollEscalation(run, 400, 4000217, wall);
                Assert.That(SecurityEnemy.RollEscalation(run, 400, 4000217, shield), Is.EqualTo(a));
                Assert.That(a, Is.InRange(0f, 1f));
                Assert.That(b, Is.InRange(0f, 1f));
                shielded += a < .19f ? 1 : 0;
                magnetic += b < .24f ? 1 : 0;
                both += a < .19f && b < .24f ? 1 : 0;
            }

            Assert.That(shielded, Is.InRange(145, 245));
            Assert.That(magnetic, Is.InRange(180, 300));
            Assert.That(both, Is.InRange(20, 85));
        }

        [TestCase(0, SecurityEnemyKind.Guard, AnnexDuty.None, false)]
        [TestCase(1, SecurityEnemyKind.Guard, AnnexDuty.None, true)]
        [TestCase(2, SecurityEnemyKind.Guard, AnnexDuty.None, true)]
        [TestCase(3, SecurityEnemyKind.Guard, AnnexDuty.None, true)]
        [TestCase(1, SecurityEnemyKind.Enforcer, AnnexDuty.None, true)]
        [TestCase(2, SecurityEnemyKind.Enforcer, AnnexDuty.None, true)]
        [TestCase(2, SecurityEnemyKind.Enforcer, AnnexDuty.Ward, false)]
        [TestCase(2, SecurityEnemyKind.Drone, AnnexDuty.None, false)]
        [TestCase(2, SecurityEnemyKind.WallCrawler, AnnexDuty.None, false)]
        [TestCase(2, SecurityEnemyKind.Guard, AnnexDuty.Ward, false)]
        [TestCase(2, SecurityEnemyKind.Guard, AnnexDuty.Reclaim, false)]
        public void MagnetismMayBeGrantedToOrdinaryGroundSecurityStartingOnActOne(int deck, SecurityEnemyKind kind, AnnexDuty duty, bool granted)
        {
            Assert.That(SecurityEnemy.CanGrantMagnetic(deck, kind, duty), Is.EqualTo(granted));
        }
    }
}
#endif

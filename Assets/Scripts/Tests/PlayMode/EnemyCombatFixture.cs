#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;

namespace Overtime.Tests
{
    internal static class EnemyCombatFixture
    {
        // Used only by room-flow fixtures that arrange a real encounter's
        // deaths before testing rewards, doors, or the next reinforcement wave.
        internal static void DefeatReadyEnemies(TemporalDirector director, EncounterController room)
        {
            foreach (var enemy in room.Enemies.Where(enemy => enemy.EncounterReady && enemy.Health.Alive)
                         .OrderBy(enemy => enemy.Duty == AnnexDuty.Surety ? 0 : 1))
            {
                var message = $"{room.RoomName} / {enemy.Kind} / {enemy.Duty} / {director.Mode}";
                if (enemy.ProjectedShield > 0f || enemy.EscalationShield > 0f)
                {
                    var before = enemy.Health.Current;
                    var first = director.DamageTarget(enemy, enemy.Body, (enemy.ProjectedShield + enemy.EscalationShield) / director.EnemyShieldDamageScale, out _);
                    Assert.That(first.Absorbed, Is.True, message);
                    Assert.That(enemy.ProjectedShield, Is.Zero, message);
                    Assert.That(enemy.EscalationShield, Is.Zero, message);
                    Assert.That(enemy.Health.Current, Is.EqualTo(before), message);
                }

                Assert.That(director.DamageTarget(enemy, enemy.Body, 10000f, out _).Killed, Is.True, message);
            }
        }
    }
}
#endif

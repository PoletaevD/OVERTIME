using System.Linq;
using NUnit.Framework;

namespace Overtime.Tests
{
    public sealed class ShiftRuleScheduleTests
    {
        private const ShiftRule Pool = ShiftRule.NightShift | ShiftRule.FireCode | ShiftRule.SecurityIsolation;

        [Test]
        public void SeedsExerciseBothDurationsGapsAndDirectChanges()
        {
            var depths = Enumerable.Repeat(true, 18).ToArray();
            var length2 = false;
            var length3 = false;
            var directChange = false;
            var gap = false;
            for (var seed = -100; seed <= 100; seed++)
            {
                var prev = default(ShiftRuleSlice);
                for (var i = 0; i < depths.Length; i++)
                {
                    var value = ShiftRuleSchedule.At(seed, i, depths, Pool);
                    var replay = ShiftRuleSchedule.At(seed, i, depths, Pool);
                    Assert.That(replay.Rule, Is.EqualTo(value.Rule));
                    Assert.That(replay.Remaining, Is.EqualTo(value.Remaining));
                    if (value.Rule != ShiftRule.None)
                    {
                        Assert.That(value.Remaining, Is.InRange(1, value.Length));
                        Assert.That(value.Length, Is.InRange(2, 3));
                        Assert.That(value.StartIndex + value.Length - i, Is.EqualTo(value.Remaining));
                        Assert.That((value.Rule & Pool), Is.EqualTo(value.Rule));
                        length2 |= value.Length == 2;
                        length3 |= value.Length == 3;
                    }

                    if (prev.Remaining > 1) Assert.That(value.Rule, Is.EqualTo(prev.Rule));
                    if (prev.Remaining == 1)
                    {
                        gap |= value.Rule == ShiftRule.None;
                        directChange |= value.Rule != ShiftRule.None;
                        Assert.That(value.Rule, Is.Not.EqualTo(prev.Rule));
                    }

                    prev = value;
                }
            }

            Assert.That(length2 && length3 && directChange && gap, Is.True);
        }

        [Test]
        public void ProtectedDepthCannotChangeIntoOrBridgeRule()
        {
            var eligible = new[] { false, true, true, true, false, true, true, false, true };
            for (var seed = 0; seed < 100; seed++)
            {
                for (var i = 0; i < eligible.Length; i++)
                {
                    var value = ShiftRuleSchedule.At(seed, i, eligible, ShiftRule.NightShift);
                    if (!eligible[i] || i == 8) Assert.That(value.Rule, Is.EqualTo(ShiftRule.None));
                    if (value.Rule != ShiftRule.NightShift) continue;
                    Assert.That(Enumerable.Range(value.StartIndex, value.Length).All(k => eligible[k]), Is.True);
                    if (value.Remaining == 1 && i + 1 < eligible.Length)
                        Assert.That(ShiftRuleSchedule.At(seed, i + 1, eligible, ShiftRule.NightShift).Rule, Is.EqualTo(ShiftRule.None));
                }
            }
        }

        [Test]
        public void DisabledUnsupportedAndOutOfRangeNeverRoll()
        {
            var eligible = new[] { true, true, true };
            Assert.That(ShiftRuleSchedule.At(9, 0, eligible, ShiftRule.None).Rule, Is.EqualTo(ShiftRule.None));
            Assert.That(ShiftRuleSchedule.At(9, 0, eligible, (ShiftRule)65536).Rule, Is.EqualTo(ShiftRule.None));
            Assert.That(ShiftRuleSchedule.At(9, -1, eligible, Pool).Rule, Is.EqualTo(ShiftRule.None));
            Assert.That(ShiftRuleSchedule.At(9, 3, eligible, Pool).Rule, Is.EqualTo(ShiftRule.None));
        }
    }
}

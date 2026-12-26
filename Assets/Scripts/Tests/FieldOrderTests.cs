using NUnit.Framework;

namespace Overtime.Tests
{
    public sealed class FieldOrderTests
    {
        [TestCase(1, 80)]
        [TestCase(2, 320)]
        public void CommanderRoomChanceScalesByDeck(int deck, int expected)
        {
            int rolls = 0;
            for (int seed = 0; seed < 1000; seed++)
            {
                int slot = FieldOrders.PickCommander(seed, 200, deck, 7);
                Assert.That(slot, Is.InRange(-1, 6));
                if (slot >= 0) rolls++;
            }
            Assert.That(rolls, Is.EqualTo(expected).Within(35));
            Assert.That(FieldOrders.PickCommander(7, 200, deck, 0), Is.EqualTo(-1));
        }

        [TestCase(1, 270)]
        [TestCase(2, 420)]
        public void ADeckSeedsAtMostOneModifierPerRoomAndAllowsBothOrders(int deck, int expected)
        {
            int count = 0, armored = 0, rapid = 0;
            var random = UnityEngine.Random.state;
            for (var seed = 0; seed < 1000; seed++)
            {
                int slot = FieldOrders.Pick(seed, 15, deck, 4, out var order);
                Assert.That(FieldOrders.Pick(seed, 15, deck, 4, out var repeated), Is.EqualTo(slot));
                Assert.That(repeated, Is.EqualTo(order));
                if (slot < 0)
                    Assert.That(order, Is.EqualTo(FieldOrder.Standard));
                else
                {
                    Assert.That(slot, Is.InRange(0, 3));
                    count++;
                    if (order == FieldOrder.Armored) armored++;
                    if (order == FieldOrder.Rapid) rapid++;
                }
            }
            Assert.That(count, Is.EqualTo(expected).Within(50));
            Assert.That(armored, Is.GreaterThan(85));
            Assert.That(rapid, Is.GreaterThan(85));
            Assert.That(armored + rapid, Is.EqualTo(count));
            Assert.That(UnityEngine.Random.state, Is.EqualTo(random));
        }

        [Test]
        public void AModifierPreservesCounterplayAndNeverStacks()
        {
            for (var deck = 1; deck <= 2; deck++)
                Assert.That(FieldOrders.Pick(13, 8, deck, 1, out _), Is.EqualTo(-1));
            Assert.That(FieldOrders.Pick(13, 8, 0, 4, out _), Is.EqualTo(-1));
            Assert.That(FieldOrders.Eligible(SecurityEnemyKind.Guard), Is.True);
            Assert.That(FieldOrders.Eligible(SecurityEnemyKind.Drone), Is.True);
            Assert.That(FieldOrders.Eligible(SecurityEnemyKind.Enforcer), Is.False);
            Assert.That(FieldOrders.DamageScale(FieldOrder.Armored, false), Is.EqualTo(.68f));
            Assert.That(FieldOrders.DamageScale(FieldOrder.Armored, true), Is.EqualTo(1f));
            Assert.That(FieldOrders.CooldownScale(FieldOrder.Armored), Is.EqualTo(1f));
            Assert.That(FieldOrders.DamageScale(FieldOrder.Rapid, false), Is.EqualTo(1f));
            Assert.That(FieldOrders.CooldownScale(FieldOrder.Rapid), Is.EqualTo(.77f));
        }
    }
}
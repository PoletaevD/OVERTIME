using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class LegendaryBehaviorTests
    {
        [Test]
        public void HeldOrderHoldsFullChargeIndefinitelyAndRequestsOnlyOneRelease()
        {
            WeaponState state = default;
            Assert.That(CombatWeapon.AdvanceHeldOrder(ref state, WeaponSignature.HeldOrder, true, true,
                true, true, .5f, .51d), Is.EqualTo(CombatWeapon.HeldOrderDecision.Wait));
            Assert.That(state.HeldOrder, Is.EqualTo(HeldOrderState.Armed));
            for (var index = 0; index < 300; index++)
                Assert.That(CombatWeapon.AdvanceHeldOrder(ref state, WeaponSignature.HeldOrder, true, true,
                    true, true, .5f, 1d), Is.EqualTo(CombatWeapon.HeldOrderDecision.Wait));
            Assert.That(state.ChargeElapsed, Is.EqualTo(.5d));
            Assert.That(CombatWeapon.AdvanceHeldOrder(ref state, WeaponSignature.HeldOrder, false, false,
                true, false, .5f, .2d), Is.EqualTo(CombatWeapon.HeldOrderDecision.Wait));
            Assert.That(state.HeldOrder, Is.EqualTo(HeldOrderState.ReleasePending));
            Assert.That(CombatWeapon.AdvanceHeldOrder(ref state, WeaponSignature.HeldOrder, false, false,
                true, true, .5f, .2d), Is.EqualTo(CombatWeapon.HeldOrderDecision.Fire));
        }

        [Test]
        public void PartialChargeAndLockoutCannotCreateAGhostShot()
        {
            var state = default(WeaponState);
            CombatWeapon.AdvanceHeldOrder(ref state, WeaponSignature.HeldOrder, true, true, true, true, .7f, .2d);
            Assert.That(state.ChargeElapsed, Is.EqualTo(.2d));
            Assert.That(CombatWeapon.AdvanceHeldOrder(ref state, WeaponSignature.HeldOrder, false, true,
                true, true, .7f, .3d), Is.EqualTo(CombatWeapon.HeldOrderDecision.Wait));
            Assert.That(state.HeldOrder, Is.EqualTo(HeldOrderState.LockedUntilRelease));
            Assert.That(CombatWeapon.AdvanceHeldOrder(ref state, WeaponSignature.HeldOrder, true, true,
                true, true, .7f, 2d), Is.EqualTo(CombatWeapon.HeldOrderDecision.Wait));
            Assert.That(state.ChargeElapsed, Is.Zero);
            CombatWeapon.AdvanceHeldOrder(ref state, WeaponSignature.HeldOrder, true, false, true, true, .7f, 0d);
            Assert.That(state.HeldOrder, Is.EqualTo(HeldOrderState.Idle));
            Assert.That(CombatWeapon.AdvanceHeldOrder(ref state, WeaponSignature.None, true, true,
                true, true, .7f, 1d), Is.EqualTo(CombatWeapon.HeldOrderDecision.Ordinary));
        }

        [Test]
        public void FloorManagerRotatesItsEqualFanIntoLocalVerticalOnlyInAds()
        {
            var frame = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            var centre = TemporalProjectileEmitter.FloorManagerDirection(frame, 0, 4.7f, true);
            var left = TemporalProjectileEmitter.FloorManagerDirection(frame, 1, 4.7f, false);
            var right = TemporalProjectileEmitter.FloorManagerDirection(frame, 2, 4.7f, false);
            var up = TemporalProjectileEmitter.FloorManagerDirection(frame, 1, 4.7f, true);
            var down = TemporalProjectileEmitter.FloorManagerDirection(frame, 2, 4.7f, true);
            Assert.That(centre, Is.EqualTo(Vector3.forward));
            Assert.That(left.y, Is.Zero.Within(.0001f));
            Assert.That(up.x, Is.Zero.Within(.0001f));
            Assert.That(left.x, Is.EqualTo(-right.x).Within(.0001f));
            Assert.That(up.y, Is.EqualTo(-down.y).Within(.0001f));
            Assert.That(Vector3.Angle(left, centre), Is.EqualTo(Vector3.Angle(up, centre)).Within(.01f));
        }

        [Test]
        public void CompoundReleaseCostsMoreAfterLongBurstsButTapCanNeverBankAnOldMultiplier()
        {
            var tap = new WeaponState { CompoundHeldSeconds = .12d, CompoundAcceptedSeconds = .10d };
            var stream = new WeaponState { CompoundHeldSeconds = 2.4d, CompoundAcceptedSeconds = 2.1d };
            Assert.That(CombatWeapon.CompoundDamageMultiplier(2.1d), Is.GreaterThan(CombatWeapon.CompoundDamageMultiplier(.1d)));
            Assert.That(CombatWeapon.CompoundDamageMultiplier(200d), Is.EqualTo(1.45f));
            CombatWeapon.FinishCompoundHold(ref tap);
            CombatWeapon.FinishCompoundHold(ref stream);
            Assert.That(stream.Cooldown, Is.GreaterThan(tap.Cooldown));
            Assert.That(stream.CompoundAcceptedSeconds, Is.Zero);
            Assert.That(stream.CompoundHeldSeconds, Is.Zero);
            Assert.That(CombatWeapon.CompoundDamageMultiplier(stream.CompoundAcceptedSeconds), Is.EqualTo(1f));
            var dry = new WeaponState { CompoundHeldSeconds = 2.4d, Cooldown = .08d };
            CombatWeapon.FinishCompoundHold(ref dry);
            Assert.That(dry.Cooldown, Is.EqualTo(.08d));
        }

        [Test]
        public void CarryoverEchoIsFasterAndItsFollowUpIsWeakerThanTheOrdinaryPrimary()
        {
            Assert.That(TemporalProjectileEmitter.EchoLaunchDelay(WeaponSignature.Carryover), Is.LessThan(ArcProfile.EchoDelay));
            Assert.That(TemporalProjectileEmitter.EchoLaunchDelay(WeaponSignature.None), Is.EqualTo(ArcProfile.EchoDelay));
            Assert.That(ArcProfile.EchoSecondary * TemporalProjectileEmitter.CarryoverRetention, Is.LessThan(ArcProfile.EchoPrimary));
        }
    }
}

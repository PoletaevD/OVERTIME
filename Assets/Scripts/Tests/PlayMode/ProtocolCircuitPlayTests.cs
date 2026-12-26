#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class ProtocolCircuitPlayTests
    {
        private SectorRoute _route;
        private PlaygroundPlayer _player;
        private TemporalDirector _director;
        private CombatWeapon _weapon;
        private RunUpgradeState _build;
        private PlayerUpgradeEffects _effects;
        private TemporalProjectileEmitter Pool => _director.PlayerProjectiles;
        private Ray Aim => new Ray(new Vector3(0, 100, 0), Vector3.forward);

        [UnitySetUp]
        public IEnumerator OpenScene()
        {
            yield return SceneManager.LoadSceneAsync("Security Sector", LoadSceneMode.Single);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _weapon = _player.Combat.Weapon;
            _player.enabled = false;
            Assert.That(_route.ConfirmSecondary(0), Is.True);
        }

        [TearDown]
        public void Detach()
        {
            _effects?.Unbind();
            _effects = null;
        }

        [UnityTest]
        public IEnumerator CardsFitEveryAuthoredProtocolAndArrowEnterCommitsOnlyOnce()
        {
            yield return null;
            yield return null;
            var cards = Object.FindObjectsByType<ProtocolCard>(FindObjectsSortMode.None);
            Assert.That(cards.Length, Is.EqualTo(3));
            var card = cards[0];
            foreach (var definition in _route.Progression.DebugDefinitions)
            {
                card.Present(definition, _route.Progression.Build, 0, 1, true);
                foreach (var text in card.GetComponentsInChildren<TMP_Text>())
                {
                    if (string.IsNullOrEmpty(text.text)) continue;
                    text.ForceMeshUpdate();
                    var bounds = text.textBounds.size;
                    Assert.That(bounds.x, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 3f), definition.Title + ": " + text.name);
                    Assert.That(bounds.y, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 3f), definition.Title + ": " + text.name);
                }
            }

            var chosen = _route.Progression.Selection.Offer(0);
            using (var keyboard = new SyntheticKeyboard())
            {
                InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState(Key.RightArrow));
                yield return null;
                InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState(Key.Enter));
                yield return null;
                yield return null;
            }
            Assert.That(_route.Progression.Build.Level(chosen.Id), Is.EqualTo(1));
            Assert.That(_route.Progression.Build.Revision, Is.EqualTo(1));
            Assert.That(_director.RewardSelection, Is.False);
        }

        [Test]
        public void CornerOfficeBonusNeedsAdsAndARealWallRebound()
        {
            Equip(UpgradeId.Ricochet);
            var ballistics = _weapon.BallisticsFor(_weapon.ActiveSlot, true);
            Assert.That(ballistics.CornerOffice, Is.False);
            Assert.That(ballistics.PerkRicochets, Is.EqualTo(1));
            Assert.That(ballistics.AdsPiercings, Is.Zero);

            Grant(UpgradeId.AdsPierce);
            Assert.That(_weapon.BallisticsFor(_weapon.ActiveSlot, false).CornerOffice, Is.False);
            Assert.That(_weapon.BallisticsFor(_weapon.ActiveSlot, false).AdsPiercings, Is.Zero);
            _weapon.AdvanceAim(.25f, true, false);
            var active = _weapon.BallisticsFor(_weapon.ActiveSlot, true);
            Assert.That(active.CornerOffice, Is.True);
            Assert.That(active.AdsPiercings, Is.EqualTo(1));
            Assert.That(active.PerkRicochets, Is.EqualTo(1));

            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = Aim.origin + 2.4f * Aim.direction;
            wall.transform.localScale = new Vector3(3f, 3f, .2f);
            Physics.SyncTransforms();
            try
            {
                Fire(TemporalMode.Normal);
                Assert.That(Pool.TryReadProjectile(0, out var beforePasses, out var beforeBounces, out _, out _), Is.True);
                Assert.That(beforeBounces, Is.EqualTo(1));
                for (var i = 0; i < 15; ++i) Pool.Simulate(1f / 120f);
                Assert.That(Pool.TryReadProjectile(0, out var afterPasses, out var afterBounces, out _, out _), Is.True);
                Assert.That(afterBounces, Is.Zero);
                Assert.That(afterPasses, Is.EqualTo(beforePasses + 1));
                Assert.That(Pool.TryReadFlight(0, out var ray, out _, out _), Is.True);
                Assert.That(Vector3.Dot(ray.direction, Aim.direction), Is.LessThan(-.9f), "A wall rebounds the bolt, never lets it through.");
                for (var i = 0; i < 7; ++i) Pool.Simulate(1f / 120f);
                Assert.That(Pool.TryReadProjectile(0, out var samePasses, out _, out _, out _), Is.True);
                Assert.That(samePasses, Is.EqualTo(afterPasses));
            }
            finally
            {
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void ClosingArgumentAwardsExtraDamageOnlyToThePrimedFinalRound()
        {
            Equip(UpgradeId.KnifePrimer, UpgradeId.LastRound);
            var last = _weapon.Capture();
            last.Primary.Magazine = 1;
            var baseDamage = _weapon.EffectiveDamage;
            _weapon.Restore(last);
            _effects.ConfirmDirectKnifeContact(4101, _player.Combat.Health);
            var primed = _effects.State;
            Assert.That(primed.KnifePrimerProc, Is.Positive);
            Fire(TemporalMode.Normal);
            Assert.That(Pool.TryReadProjectile(0, out _, out _, out var damage, out _), Is.True);
            Assert.That(damage, Is.EqualTo(baseDamage * 1.55f).Within(.0001f));
            Assert.That(_effects.State.KnifePrimerProc, Is.Zero);

            // Restoring an already-spent pose cannot replay the same one-shot bonus.
            Pool.ClearProjectiles();
            _weapon.Restore(last);
            _effects.Restore(primed);
            Fire(TemporalMode.Normal);
            Assert.That(Pool.TryReadProjectile(0, out _, out _, out damage, out _), Is.True);
            Assert.That(damage, Is.EqualTo(baseDamage * 1.30f).Within(.0001f));

            Pool.ClearProjectiles();
            last.Primary.Magazine = 2;
            _weapon.Restore(last);
            _effects.ConfirmDirectKnifeContact(4102, _player.Combat.Health);
            Fire(TemporalMode.Normal);
            Assert.That(Pool.TryReadProjectile(0, out _, out _, out damage, out _), Is.True);
            Assert.That(damage, Is.EqualTo(baseDamage * 1.10f).Within(.0001f));
        }

        [Test]
        public void ProtectedReturnOnlyAcceleratesTheFirstRefillAfterAValidRevive()
        {
            Equip(UpgradeId.RechargeShield, UpgradeId.LastResort);
            var combat = _player.Combat;
            combat.ApplyPerk(UpgradeId.RechargeShield);
            Assert.That(combat.ShieldMaximum, Is.EqualTo(10));
            Assert.That(combat.TakeDamage(999), Is.True);
            Assert.That(combat.Alive, Is.False);
            Assert.That(combat.TryLastResort(false), Is.False);
            Assert.That(_build.LastResortAvailable, Is.True);
            Assert.That(combat.TryLastResort(true), Is.True);
            Assert.That(combat.Health.Current, Is.EqualTo(Mathf.CeilToInt(.5f * combat.Health.Maximum)));
            Assert.That(combat.ShieldCurrent, Is.EqualTo(60));
            Assert.That(_build.LastResortAvailable, Is.False);

            Assert.That(combat.TakeDamage(55), Is.True);
            Assert.That(combat.ShieldCurrent, Is.EqualTo(5));
            combat.SimulateShield(8.99f);
            Assert.That(combat.ShieldRechargePending, Is.True);
            combat.SimulateShield(.20f);
            Assert.That(combat.ShieldCurrent, Is.EqualTo(5));
            Assert.That(combat.Capture().ShieldFraction, Is.EqualTo(.285f).Within(.0001f));
            combat.SimulateShield(4f);
            Assert.That(combat.ShieldCurrent, Is.EqualTo(10));
            Assert.That(combat.TakeDamage(5), Is.True);
            combat.SimulateShield(9.50f);
            Assert.That(combat.ShieldRechargePending, Is.True);
            Assert.That(combat.ShieldCurrent, Is.EqualTo(5));
            combat.SimulateShield(2.00f);
            Assert.That(combat.ShieldCurrent, Is.EqualTo(7));
            Assert.That(combat.TakeDamage(999), Is.True);
            Assert.That(combat.TryLastResort(true), Is.False, "No second revive.");
        }

        [Test]
        public void CashflowAwardsOneBonusPerkAndMarksOnlyTheFirstUniqueCoinInEachRoom()
        {
            Equip(UpgradeId.CoinChance);
            var link = System.Array.Find(ProtocolCircuits.Links, x => x.Circuit == Circuit.Cashflow);
            Assert.That(_build.WouldComplete(UpgradeId.CoinValue, link), Is.True);
            Assert.That(_build.BonusPerks, Is.Empty);

            var awarded = 0;
            _build.BonusPerkGranted += perk =>
            {
                Assert.That(perk, Is.SameAs(link));
                awarded++;
            };
            Grant(UpgradeId.CoinValue);
            Assert.That(_build.BonusPerks, Has.Count.EqualTo(1));
            Assert.That(awarded, Is.EqualTo(1));
            Assert.That(_build.LinkActive(link), Is.True);
            Assert.That(_build.WouldComplete(UpgradeId.CoinValue, link), Is.False);
            Grant(UpgradeId.CoinValue);
            Assert.That(awarded, Is.EqualTo(1), "Rank ups cannot mint another bonus perk.");

            const long first = ((long)11 << 32) | 2;
            const long next = ((long)11 << 32) | 3;
            const long otherRoom = ((long)12 << 32) | 0;
            Assert.That(_build.CreditCoinOnce(first, 1, out var heals), Is.True);
            Assert.That(heals, Is.True);
            Assert.That(_build.CreditCoinOnce(first, 1, out heals), Is.False);
            Assert.That(heals, Is.False);
            Assert.That(_build.CreditCoinOnce(next, 1, out heals), Is.True);
            Assert.That(heals, Is.False);
            Assert.That(_build.CreditCoinOnce(otherRoom, 1, out heals), Is.True);
            Assert.That(heals, Is.True);
            Assert.That(_build.Coins, Is.EqualTo(4), "Three +50% pickups pay 4 whole credits; healing creates no coins.");
        }

        private void Equip(params UpgradeId[] ids)
        {
            Assert.That(_route.ConfirmUpgrade(0), Is.True);
            _build = new RunUpgradeState();
            _effects = new PlayerUpgradeEffects(_build, _player.Motor, _weapon);
            _player.Combat.BindUpgrades(_build, _effects);
            Grant(ids);
            _director.SealHistory();
        }

        private void Grant(params UpgradeId[] ids)
        {
            foreach (var id in ids)
            {
                Assert.That(_build.Acquire(System.Array.Find(_route.Progression.DebugDefinitions, definition => definition.Id == id)), Is.True);
            }
        }

        private void Fire(TemporalMode mode)
        {
            _weapon.Simulate(TemporalTimeline.TickDuration, true, false, true, Aim, Vector3.up, Pool, mode);
        }
    }
}
#endif

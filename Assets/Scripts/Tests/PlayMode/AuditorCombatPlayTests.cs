#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    internal sealed class AuditorCombatPlayTests
    {
        private TemporalDirector director;
        [UnitySetUp] public IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/A01 - Audit Hall.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            director = Object.FindAnyObjectByType<TemporalDirector>();
            director.ControlledPlayer.enabled = false;
        }

        private AuditorEncounter Boss => director.WorldActors.OfType<AuditorEncounter>().Single();
        private void Step(TemporalSelection mode = default, bool fire = false) =>
            director.Advance(TemporalTimeline.TickDuration, new TemporalInput(default,default,false,false,fire,mode,fireHeld:fire));

        [Test] public void OrdinaryWeaponCanFindALivingAuditorAndHostilePool()
        {
            Assert.That(director.WorldActors.OfType<ICombatDamageable>().Any(t => t.Health.Alive), Is.True, "Audit Hall is still only an art stage.");
            Assert.That(director.WorldActors.OfType<TemporalProjectileEmitter>().Any(p => p.IsHostileCombatPool(director)), Is.True);
            var player = director.ControlledPlayer;
            Assert.That(player.Combat.Weapon.HasBeatGun, Is.False);
            float hp = Boss.Health.PreciseCurrent;
            int ammo = player.Combat.Weapon.Magazine;
            for (int i=0; i<100 && Boss.Health.PreciseCurrent >= hp; i++)
            {
                player.CameraRig.ResetView(Quaternion.LookRotation(Boss.Core.bounds.center - player.AimRay.origin));
                Step(fire: true);
            }
            Assert.That(player.Combat.Weapon.Magazine, Is.LessThan(ammo));
            Assert.That(Boss.Health.PreciseCurrent, Is.LessThan(hp), "A normal physical shot must damage the actual boss.");
        }

        [Test] public void TimeDomainsAndPearlsCanRewindAndRefireWithoutDoubling()
        {
            var a = Boss; var pool = a.Pearls; var start = a.transform.position;
            for (int i=0; i<250 && pool.Generation==0; i++) Step();
            var issued = pool.Generation;
            Assert.That(issued, Is.InRange(12u,24u));
            Assert.That(pool.ActiveCount, Is.GreaterThan(8));
            Assert.That(Vector3.Distance(start,a.transform.position),Is.GreaterThan(.3f));
            var slow = new TemporalSelection(); slow.Press(TemporalMode.BulletTime);
            int world = a.State.Tick;
            for(int i=0;i<32;i++) Step(slow);
            Assert.That(a.State.Tick-world,Is.InRange(3,14));
            var reverse = new TemporalSelection(); reverse.Press(TemporalMode.Override);
            for (int i=0; i<100 && pool.Generation>0; i++) Step(reverse);
            Assert.That(pool.Generation, Is.Zero); Assert.That(pool.ActiveCount, Is.Zero);
            for(int i=0;i<160 && pool.Generation==0;i++) Step();
            Assert.That(pool.Generation,Is.EqualTo(issued));
            int beforeRecall=a.State.Tick; var self=new TemporalSelection(); self.Press(TemporalMode.Recall);
            for(int i=0;i<14;i++) Step(self);
            Assert.That(a.State.Tick, Is.GreaterThan(beforeRecall), "A player-only rewind must not rewind the boss.");
        }

        [Test] public void DamagePhasesGateVictoryAndRewindPaymentAreReal()
        {
            var a=Boss;
            Assert.That(a.ExitSeal.gameObject.activeSelf,Is.True);
            var petals = a.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Pivot")).ToArray();
            float Span() => Vector3.Distance(petals[0].transform.position,petals.Last().transform.position);
            float closed=Span();
            director.DamageTarget(a,a.Core, a.Health.Maximum*.28f,out bool weak);
            Assert.That(weak,Is.True); Assert.That(a.State.Phase,Is.EqualTo(2));
            Assert.That(a.CurrentPattern,Is.EqualTo(AuditorEncounter.Pattern.Ledger));
            for(int i=0;i<135;i++)Step();
            Assert.That(a.Pearls.ActiveCount,Is.GreaterThan(15));
            director.DamageTarget(a,a.Core, a.Health.Maximum*.28f,out _);
            Assert.That(a.State.Phase,Is.EqualTo(3)); Assert.That(a.CurrentPattern,Is.EqualTo(AuditorEncounter.Pattern.Rosette));
            for(int i=0;i<144;i++)Step();
            Assert.That(Span(),Is.GreaterThan(closed+.9f)); Assert.That(a.Pearls.ActiveCount,Is.GreaterThan(24));
            director.Energy.Spend(40f);
            var before=director.Energy.Current;
            director.DamageTarget(a,a.Core, a.Health.Maximum*2,out _);
            for(int i=0;i<90;i++)Step();
            Assert.That(a.VictoryReady,Is.True); Assert.That(a.ExitSeal.gameObject.activeSelf,Is.False);
            Assert.That(a.Pearls.ActiveCount,Is.Zero);
            Assert.That(director.Energy.Current,Is.GreaterThan(before+10f));
            var reset=new TemporalSelection();reset.Press(TemporalMode.Reset);
            for(int i=0;i<115 && !a.Health.Alive;i++)Step(reset);
            Assert.That(a.Health.Alive,Is.True); Assert.That(a.ExitSeal.gameObject.activeSelf,Is.True);
            Step();
            var prior=director.Energy.Current;
            director.DamageTarget(a,a.Core, a.Health.Maximum*2,out _);
            Assert.That(director.Energy.Current,Is.EqualTo(prior).Within(.02f),"Kill credit is paid once, not again after rewind.");
        }

        [Test] public void StartingRifleCanFinishAllThreePhasesWithoutSyntheticDamage()
        {
            var a = Boss; var p = director.ControlledPlayer; int phases = 0;
            int[] arrangements = new int[4];
            for (int i = 0; i < 5400 && !a.VictoryReady; i++)
            {
                phases |= 1 << a.State.Phase;
                if(a.State.Phase<4 && a.State.Age>=AuditorEncounter.Tell)
                    arrangements[a.State.Phase] = Mathf.Max(arrangements[a.State.Phase],a.State.Cycle+1);
                p.CameraRig.ResetView(Quaternion.LookRotation(a.Core.bounds.center - p.AimRay.origin));
                bool reload = p.Combat.Weapon.Magazine == 0;
                var input = new TemporalInput(new Vector2(Mathf.Sin(i*.024f)*.7f,0), default, false, false, !reload, default,
                    fireHeld: !reload, reloadPressed: reload, aimHeld: true);
                director.Advance(TemporalTimeline.TickDuration, input);
            }
            Assert.That(phases & 14,Is.EqualTo(14));
            Assert.That(a.VictoryReady,Is.True, "An ordinary starting loadout must actually be able to finish the encounter.");
            Assert.That(p.Combat.Health.Current,Is.GreaterThan(0));
            Assert.That(arrangements.Skip(1).Min(),Is.GreaterThanOrEqualTo(2),"Even accurate starter fire should see multiple attacks in every phase.");
        }

        [Test] public void LedgerLeavesAPlayerWidthOpeningAndARealRecoveryBeat()
        {
            var a = Boss;
            director.DamageTarget(a, a.Core, a.Health.Maximum*.28f, out _);
            while (a.State.Age < AuditorEncounter.Tell - 1) Step();
            Assert.That(a.Pearls.ActiveCount,Is.Zero);
            Step();
            var along = Vector3.Cross(Vector3.up, a.State.Axis).normalized;
            var center = a.Core.bounds.center;
            var slots = Enumerable.Range(0, a.Pearls.PoolCapacity)
                .Select(i => a.Pearls.TryReadFlight(i,out Ray r,out _,out _) ? (float?)Vector3.Dot(r.origin - center,along) : null)
                .Where(x=>x.HasValue).Select(x=>x.Value).ToArray();
            Assert.That(slots.Length,Is.EqualTo(30));
            float gap = -2f*1.06f;
            Assert.That(slots.Min(x=>Mathf.Abs(x-gap)),Is.GreaterThan(director.PlayerCapsule.radius + .14f));
            Assert.That(slots.Any(x=>x>gap+1f) && slots.Any(x=>x<gap-1f),Is.True);
            while(a.State.Age < AuditorEncounter.Release) Step();
            var count=a.Pearls.Generation;
            for(int i=0;i<90;i++) Step();
            Assert.That(a.Pearls.Generation,Is.EqualTo(count),"No new shots during the core opening.");
        }

        [Test] public void PhysicalPearlActuallyHurtsThePlayer()
        {
            var a=Boss; var capsule=director.PlayerCapsule;
            Vector3 center=capsule.transform.TransformPoint(capsule.center);
            var hp=director.ControlledPlayer.Combat.Health.Current;
            Assert.That(a.Pearls.TryLaunchAudit(center+Vector3.forward*1.6f,Vector3.back,5.65f,3,a.transform),Is.True);
            for(int i=0;i<48;i++)Step();
            Assert.That(director.ControlledPlayer.Combat.Health.Current,Is.LessThan(hp));
        }
    }
}
#endif

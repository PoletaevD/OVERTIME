#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class ShiftEconomyPlayTests
    {
        private TemporalDirector _director;
        private SectorRoute _route;
        private PlaygroundPlayer _player;

        [UnitySetUp]
        public IEnumerator StartShift()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.TitleScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            Assert.That(shell.Selection, Is.Zero);
            shell.Accept();
            var timeout = Time.realtimeSinceStartup + 25f;
            while (shell != null && Time.realtimeSinceStartup < timeout) yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(MeridianShell.RunScene));
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
            Assert.That(_route.Orientation, Is.Null);
            Assert.That(_route.Current.Enemies.Length, Is.Positive);
            Assert.That(_route.RoomIndex, Is.Zero);
            Assert.That(_route.Weapon.InfiniteReserve, Is.True);
        }

        [UnityTest]
        public IEnumerator OnlyExitOffersDraftAndAReleaseIsNotAClick()
        {
            Grant(UpgradeId.EnergyCapacity);
            _director.Energy.Spend(110);
            Place(_route.ActiveRoom.transform.TransformPoint(new Vector3(0f, .89f, 4.15f)));
            var earnedOnClear = _route.Current.Enemies.Where(enemy => enemy.Health.Alive)
                .Sum(enemy => _route.KillEnergy(enemy.Kind));
            var selectedCache = _route.CurrentNode.Reward == RoomReward.ChronoCache ? 35f : 0f;
            var expectedCharge = _director.Energy.Current + earnedOnClear + selectedCache;
            Assert.That(expectedCharge, Is.LessThan(_director.Energy.Maximum), "Fixture must distinguish earned credits from a free refill.");
            Assert.That(_route.DebugClearRoom(), Is.True);
            Assert.That(_director.Energy.Current, Is.EqualTo(expectedCharge));
            Assert.That(_route.Passage, Is.Not.Null);
            Assert.That(_director.RewardSelection, Is.False);
            Assert.That(_route.Progression.Selection.Count, Is.Zero);
            // These transform-only prefab sockets are reused to position health and chrono drops.
            // No renderer, collider or behaviour may turn this old marker group into an ammo pickup.
            var ammoMarkers = _route.ActiveRoom.transform.Find("Ammunition Sockets");
            if (ammoMarkers != null)
                Assert.That(ammoMarkers.GetComponentsInChildren<Component>(true).All(component => component is Transform), Is.True);
            Assert.That(_route.ActiveRoom.GetComponentsInChildren<Transform>(true).Count(t =>
                t.name.StartsWith("Ammunition") && t != ammoMarkers && (ammoMarkers == null || !t.IsChildOf(ammoMarkers))), Is.Zero);
            Place(_route.Passage.transform.TransformPoint(new Vector3(0f, .89f, 1f)));
            Assert.That(_director.RewardSelection, Is.True);
            Assert.That(_route.Progression.Selection.Count, Is.EqualTo(3));
            yield return null;
            var hud = Object.FindAnyObjectByType<UpgradeRewardHud>();
            var button = Object.FindObjectsByType<ProtocolCard>(FindObjectsSortMode.None)[0].Button;
            var open = Time.unscaledTime;
            var prior = Mouse.current;
            var mouse = InputSystem.AddDevice<Mouse>();
            var idleMouse = InputSystem.AddDevice<Mouse>();
            try
            {
                Assert.That(button.IsInteractable(), Is.False);
                hud.TickPointerGate(open, () => false);
                Assert.That(button.IsInteractable(), Is.False, "Opening cooldown applies even to a neutral pointer.");

                // Run the two-device hardware adapter check without yielding: an Editor focus
                // change between frames is allowed to reset this synthetic device.
                var point = new Vector2(Screen.width * .5f, Screen.height * .5f);
                var held = new MouseState { position = point }.WithButton(MouseButton.Left);
                InputSystem.QueueStateEvent(mouse, held);
                InputSystem.Update();
                Assert.That(mouse.leftButton.isPressed, Is.True, "The synthetic fire button must be held for the adapter check.");
                idleMouse.MakeCurrent();
                hud.TickPointerGate(open + .75f);
                Assert.That(button.IsInteractable(), Is.False, "Another device becoming current does not release the firing mouse.");
                var pressed = true;
                var releasing = false;
                bool Busy() => pressed || releasing;
                hud.TickPointerGate(open + .8f, Busy);
                Assert.That(button.IsInteractable(), Is.False);
                pressed = false;
                releasing = true;
                hud.TickPointerGate(open + .9f, Busy);
                Assert.That(button.IsInteractable(), Is.False, "The release frame must not arm the overlay.");
                button.onClick.Invoke();
                Assert.That(_route.Progression.Build.Revision, Is.EqualTo(1));
                Assert.That(_director.RewardSelection, Is.True);
                releasing = false;
                hud.TickPointerGate(open + 1f, Busy);
                Assert.That(button.IsInteractable(), Is.True);
                button.onClick.Invoke();
                Assert.That(_route.Progression.Build.Revision, Is.EqualTo(2));
                Assert.That(_director.RewardSelection, Is.False);
                _director.Advance(0d, default);
                Assert.That(_route.Progression.Selection.Count, Is.Zero);
                Assert.That(_route.ConfirmUpgrade(0), Is.False);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(idleMouse);
                if (prior != null) prior.MakeCurrent();
            }
        }

        [UnityTest]
        public IEnumerator CorridorWayfindingNeverPointsBackAtTheClearedRoom()
        {
            Place(_route.ActiveRoom.transform.TransformPoint(new Vector3(0f, .89f, 4.15f)));
            Assert.That(_route.DebugClearRoom(), Is.True);
            yield return null;
            var arrow = _player.GetComponentInChildren<PlaygroundHud>().transform.Find("Exit Direction").gameObject;
            Assert.That(arrow.activeInHierarchy, Is.True);
            var passage = _route.Passage.transform;
            Place(passage.TransformPoint(new Vector3(0f, .89f, 1f)));
            Assert.That(_route.ConfirmUpgrade(0), Is.True);
            yield return null;
            Assert.That(arrow.activeInHierarchy, Is.False);
            Place(passage.TransformPoint(new Vector3(0f, .89f, -1.2f)));
            yield return null;
            Assert.That(arrow.activeInHierarchy, Is.True);
            Place(passage.TransformPoint(new Vector3(0f, .89f, 2f)));
            yield return null;
            Assert.That(arrow.activeInHierarchy || _director.RewardSelection, Is.False);
        }

        [Test]
        public void HealingCapsAndUnusedDropsWaitForMissingResources()
        {
            var health = _player.Combat.Health;
            var kit = Spawn(false);
            PlaceAtDrop(kit);
            Assert.That(kit.gameObject.activeSelf, Is.True);
            health.Restore(health.Maximum - 11);
            _director.Advance(0d, default);
            Assert.That(health.Current, Is.EqualTo(health.Maximum));
            Assert.That(kit.gameObject.activeSelf, Is.False);
            health.Restore(42);
            _director.Advance(0d, default);
            Assert.That(health.Current, Is.EqualTo(42));
        }

        [TestCase(.125d, 0d, "Chrono Orb")]
        [TestCase(.375d, 0d, null)]
        [TestCase(.75d, .99d, "Medkit")]
        public void EnemyKillThinsOnlyChronoDrops(double chanceFraction, double kind, string expectedDrop)
        {
            Place(_route.ActiveRoom.transform.TransformPoint(new Vector3(0f, .89f, 4.15f)));
            _route.Current.DebugReleaseAll();
            var enemy = _route.Current.Enemies.First(e => e.EncounterReady && e.Health.Alive);
            var loot = _route.ActiveRoom.GetComponent<EncounterLoot>();
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var supplies = (IEnumerable)typeof(EncounterLoot).GetField("_supplies", fields).GetValue(loot);
            var supply = supplies.Cast<object>().Single(s =>
                ReferenceEquals(s.GetType().GetField("Source", fields).GetValue(s), enemy) &&
                !(bool)s.GetType().GetField("Coin", fields).GetValue(s));
            // Fix only the two pre-rolled values; the real kill still drives the loot pipeline.
            var baseChance = enemy.Kind is SecurityEnemyKind.Auditor or SecurityEnemyKind.Enforcer ? .30d : .17d;
            supply.GetType().GetField("ChanceDraw", fields).SetValue(supply, baseChance * chanceFraction);
            supply.GetType().GetField("KindDraw", fields).SetValue(supply, kind);

            var prior = RecoveryObjects();
            var hit = _director.DamageTarget(enemy, enemy.Body, 1000f, out _);
            if (hit.Absorbed && enemy.EscalationShield <= 0f)
                _director.DamageTarget(enemy, enemy.Body, 1000f, out _);
            Assert.That(enemy.Health.Alive, Is.False);
            _director.Advance(0d, default);
            Assert.That(RecoveryObjects().Except(prior).Select(t => t.name),
                Is.EquivalentTo(expectedDrop == null ? System.Array.Empty<string>() : new[] { expectedDrop }));
        }

        [UnityTest]
        public IEnumerator DefeatedEnemyThrowsMedkitAndCredit() => CombatDropArcs(false);

        [UnityTest]
        public IEnumerator DefeatedEnemyThrowsChronoAndCredit() => CombatDropArcs(true);

        private IEnumerator CombatDropArcs(bool chrono)
        {
            Place(_route.ActiveRoom.transform.TransformPoint(new Vector3(0f,.89f,4.15f)));
            _route.Current.DebugReleaseAll();
            var enemy = _route.Current.Enemies.First(e => e.EncounterReady && e.Health.Alive);
            var loot = _route.ActiveRoom.GetComponent<EncounterLoot>();
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var rows = (IEnumerable)typeof(EncounterLoot).GetField("_supplies",fields).GetValue(loot);
            foreach (var row in rows.Cast<object>().Where(s=>ReferenceEquals(s.GetType().GetField("Source",fields).GetValue(s),enemy)))
            {
                row.GetType().GetField("ChanceDraw",fields).SetValue(row,0d);
                row.GetType().GetField("KindDraw",fields).SetValue(row,chrono ? 0d : .99d);
            }
            bool proof = System.IO.File.Exists("Temp/L01-proof.flag");
            if (proof)
            {
                var toward = Vector3.ProjectOnPlane(enemy.transform.position-_player.transform.position,loot.transform.up).normalized;
                var upAxis=loot.transform.up;
                var eye=enemy.transform.position-toward*4.5f+upAxis*1.6f;
                if (Physics.Raycast(eye,-upAxis,out var floor,4f,1,QueryTriggerInteraction.Ignore) &&
                    !Physics.Linecast(floor.point+upAxis*1.55f,enemy.Body.bounds.center,1,QueryTriggerInteraction.Ignore))
                    _player.PlaceAt(floor.point+upAxis*.89f,Quaternion.LookRotation(toward,upAxis));
                else _player.PlaceAt(_player.transform.position,Quaternion.LookRotation(toward,upAxis));
            }
            for(int i=0;i<16;i++) _director.Advance(TemporalTimeline.TickDuration,default);
            var before = loot.transform.Cast<Transform>().ToArray();
            _director.DamageTarget(enemy,enemy.Body,10000f,out _);
            if (enemy.Health.Alive) _director.DamageTarget(enemy,enemy.Body,10000f,out _);
            _director.Advance(0d,default);
            var drops = loot.transform.Cast<Transform>().Except(before).Where(t=>t.name is "Meridian credit" or "Medkit" or "Chrono Orb").ToArray();
            Assert.That(drops.Select(t=>t.name),Is.EquivalentTo(new[]{"Meridian credit",chrono ? "Chrono Orb" : "Medkit"}));
            var start = drops.Select(t=>t.position).ToArray();
            var birth=_director.WorldTimeline.Cursor;
            foreach (var t in drops)
            {
                Assert.That(t.GetComponent<TrailRenderer>(),Is.Not.Null,"Actual combat drop needs a readable flight trail.");
                var audio = t.GetComponent<AudioSource>();
                Assert.That(audio?.clip,Is.Not.Null);
                Assert.That(audio.loop,Is.False);
                Assert.That(audio.spatialBlend,Is.GreaterThan(.5f));
            }
            float audioPeak=0f;
            var samples=proof ? new float[512] : null;
            for (int i=0;i<30;i++)
            {
                _director.Advance(TemporalTimeline.TickDuration,default);
                if (proof && i%4==0)
                {
                    yield return null;
                    foreach(var drop in drops)
                    {
                        drop.GetComponent<AudioSource>().GetOutputData(samples,0);
                        foreach(var sample in samples) audioPeak=Mathf.Max(audioPeak,Mathf.Abs(sample));
                    }
                }
            }
            if (proof)
            {
                System.IO.File.WriteAllText("Temp/L01-"+(chrono?"chrono":"medkit")+"-voice.txt",audioPeak.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
                yield return new WaitForEndOfFrame();
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                try { System.IO.File.WriteAllBytes("Temp/L01-"+(chrono?"chrono":"medkit")+".png",shot.EncodeToPNG()); }
                finally { Object.Destroy(shot); }
            }
            var mid = drops.Select(t=>t.position).ToArray();
            var up = loot.transform.up;
            for (int i=0;i<2;i++)
            {
                Assert.That(Vector3.Dot(mid[i]-start[i],up),Is.GreaterThan(.22f));
                Assert.That(Vector3.ProjectOnPlane(mid[i]-start[i],up).magnitude,Is.GreaterThan(.22f));
            }
            Assert.That(Vector3.Distance(mid[0]-start[0],mid[1]-start[1]),Is.GreaterThan(.45f));
            for (int i=0;i<75;i++) _director.Advance(TemporalTimeline.TickDuration,default);
            foreach (var t in drops)
            {
                Assert.That(t.GetComponent<TrailRenderer>().emitting,Is.False);
                Assert.That(Physics.Raycast(t.position,-up,1.3f,1,QueryTriggerInteraction.Ignore),Is.True);
            }
            // Rewind the same kill, not a second spawn. It must retrace and then disappear.
            var reverse=new TemporalSelection();
            reverse.Press(TemporalMode.Reset);
            var input=new TemporalInput(default,default,false,false,false,reverse);
            for (int i=0;i<160 && _director.WorldTimeline.Cursor>birth+32;i++)
                _director.Advance(TemporalTimeline.TickDuration,input);
            Assert.That(_director.WorldTimeline.Cursor,Is.InRange(birth+26,birth+32));
            for(int i=0;i<drops.Length;i++)
                Assert.That(Vector3.Distance(drops[i].position,mid[i]),Is.LessThan(.18f));
            for (int i=0;i<50 && _director.WorldTimeline.Cursor>=birth;i++)
                _director.Advance(TemporalTimeline.TickDuration,input);
            Assert.That(enemy.Health.Alive,Is.True);
            Assert.That(drops.All(t=>!t.gameObject.activeSelf),Is.True);
            _director.Advance(TemporalTimeline.TickDuration,default);
            _director.DamageTarget(enemy,enemy.Body,10000f,out _);
            if (enemy.Health.Alive) _director.DamageTarget(enemy,enemy.Body,10000f,out _);
            _director.Advance(0d,default);
            Assert.That(drops.All(t=>t.gameObject.activeSelf),Is.True);
            Assert.That(loot.transform.Cast<Transform>().Except(before).Count(t=>t.name is "Meridian credit" or "Medkit" or "Chrono Orb"),Is.EqualTo(2));
            Assert.That(drops.All(t=>!t.GetComponent<AudioSource>().isPlaying),Is.True,"Replaying a kill must not restart its spawn cue.");
        }

        [TestCase(0, 15f)]
        [TestCase(1, 15f)]
        [TestCase(3, 15f)]
        public void OrbYieldIsIndependentOfTheDropChancePerk(int ranks, float expected)
        {
            for (var i = 0; i < ranks; ++i) Grant(UpgradeId.EnergyOrbChance);
            _director.Energy.Spend(_director.Energy.Maximum);
            PlaceAtDrop(Spawn(true));
            Assert.That(_director.Energy.Current, Is.EqualTo(expected));
        }

        [UnityTest]
        public IEnumerator BothFightsShareOneNamedHealthArc()
        {
            var hud = Object.FindAnyObjectByType<ExecutorBossHud>();
            Assert.That(_route.DebugTravelToExecutor(), Is.True);
            while (_route.Transferring) yield return null;
            var boss = _route.Current.Boss;
            boss.DebugPhase(ExecutorPhase.Lockdown);
            yield return null;
            var path = hud.Panel.transform.parent.Find("Phase health");
            Assert.That(path.gameObject.activeInHierarchy, Is.True);
            Assert.That(path.GetComponentsInChildren<TMPro.TMP_Text>().Select(text => text.text), Is.EqualTo(new[] { "MERIDIAN EXECUTOR / EX-01" }));
            Assert.That(hud.Segments.All(segment => !segment.gameObject.activeInHierarchy), Is.True);
            var title = path.GetComponentInChildren<TMPro.TMP_Text>();
            title.ForceMeshUpdate();
            Assert.That(title.textInfo.lineCount, Is.EqualTo(1), "The EX-01 designation must not wrap.");
            var arc = path.GetComponent<BossHealthArc>();
            Assert.That(arc.Fraction, Is.EqualTo(1f).Within(.0001f));
            Assert.That(hud.HitType.isActiveAndEnabled || hud.Protocol.isActiveAndEnabled ||
                hud.Transition.isActiveAndEnabled, Is.False);
            Assert.That(hud.Panel.transform.Find("EX-01 / cast"), Is.Null);
            boss.DebugHealth((1f + boss.Tuning.PursuitThreshold) * .5f * boss.Health.Maximum);
            yield return null;
            Assert.That(arc.Fraction, Is.EqualTo(.5f).Within(.001f));
            boss.DebugPhase(ExecutorPhase.Pursuit);
            yield return null;
            Assert.That(arc.Fraction, Is.Zero, "Outgoing phase must visibly empty before refill.");
            yield return new WaitForSeconds(.47f);
            Assert.That(arc.Fraction, Is.EqualTo(1f).Within(.0001f));
            Assert.That(_route.DebugTravelCampaign(_route.RoomCount-1, 0), Is.True);
            while (_route.Transferring) yield return null;
            DeadAirWalkIn.FromRoomEntry(_director, _route, _player);
            yield return null;
            Assert.That(hud.Panel.transform.parent.Find("Phase health"), Is.SameAs(path));
            Assert.That(path.gameObject.activeInHierarchy, Is.True);
            Assert.That(path.GetComponentInChildren<TMPro.TMP_Text>().text, Is.EqualTo("DEAD AIR"));
            Assert.That(arc.Fraction, Is.EqualTo(1f).Within(.0001f));
            var air = _route.Current.DeadAir;
            // Step through the real entrance curtain before checking the second HUD.
            for (float elapsed = 0f; elapsed < .4f; elapsed += Time.unscaledDeltaTime)
            {
                air.SampleQaClock(0d);
                yield return null;
            }
            Assert.That(air.SampleQaClock(0d, shoot: true), Is.True);
            DeadAirPulseQa.WaitForImpact(air, 0d);
            yield return null;
            Assert.That(arc.Fraction, Is.EqualTo(air.PhaseHealth01).Within(.0001f).And.LessThan(1f));
            Assert.That(_route.DebugTravelCampaign(0, 0), Is.True);
            while (_route.Transferring) yield return null;
            yield return null;
            Assert.That(path.gameObject.activeInHierarchy, Is.False);
        }

        [TestCase(1, 1f / 3f)]
        [TestCase(2, .5f)]
        [TestCase(3, 1f)]
        public void OrbRefillsByActualMagazineCapacityAndPaysOnlyOnce(int ranks, float fraction)
        {
            for (var i = 0; i < ranks; ++i) Grant(UpgradeId.OrbMagazine);
            var gun = _route.Weapon;
            var state = gun.Capture();
            state.Primary.Magazine = 1;
            gun.Restore(state);
            _player.Combat.Health.Restore(44);
            _director.Energy.Spend(_director.Energy.Maximum);
            var orb = Spawn(true);
            PlaceAtDrop(orb);
            var expected = Mathf.Min(gun.MagazineCapacity, 1 + Mathf.CeilToInt(gun.MagazineCapacity * fraction));
            Assert.That(_director.Energy.Current, Is.EqualTo(15f).Within(.0001f));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(44), "An orb is not a medkit.");
            Assert.That(gun.Magazine, Is.EqualTo(expected));
            Assert.That(orb.gameObject.activeSelf, Is.False);
            _director.Advance(0d, default);
            Assert.That(_director.Energy.Current, Is.EqualTo(15f).Within(.0001f));
            Assert.That(gun.Magazine, Is.EqualTo(expected));
        }

        [UnityTest]
        public IEnumerator BothBossLedgersSurviveHealthRestoration()
        {
            Assert.That(_route.DebugTravelToExecutor(), Is.True);
            while (_route.Transferring) yield return null;
            var boss = _route.Current.Boss;
            Assert.That(boss.Health.Maximum, Is.EqualTo(4888));
            var budget = boss.Tuning.NominalPhaseHealth(ExecutorPhase.Lockdown, boss.Health.Maximum) +
                boss.Tuning.NominalPhaseHealth(ExecutorPhase.Pursuit, boss.Health.Maximum) +
                boss.Tuning.NominalPhaseHealth(ExecutorPhase.Overdrive, boss.Health.Maximum);
            ExerciseDrops(boss.Health, budget, 2);
            _director.Energy.Spend(45);
            var phaseCharge = _director.Energy.Current;
            boss.DebugPhase(ExecutorPhase.Pursuit);
            Assert.That(_director.Energy.Current, Is.EqualTo(phaseCharge));
            _director.Energy.Spend(30);
            boss.DebugPhase(ExecutorPhase.Pursuit);
            Assert.That(_director.Energy.Current, Is.EqualTo(phaseCharge - 30f));
            boss.DebugPhase(ExecutorPhase.Overdrive);
            Assert.That(_director.Energy.Current, Is.EqualTo(phaseCharge - 30f));
            Assert.That(_route.DebugTravelRegistrar(), Is.True);
            while (_route.Transferring) yield return null;
            var registrar = _route.Current.Registrar;
            _director.Energy.Spend(45);
            var beforeThreshold = _director.Energy.Current;
            ExerciseDrops(registrar.Health);
            Assert.That(_director.Energy.Current, Is.EqualTo(beforeThreshold));
            _director.Energy.Spend(30);
            var afterSpend = _director.Energy.Current;
            registrar.Health.ApplyFractionalDamage(25f);
            Assert.That(_director.Energy.Current, Is.EqualTo(afterSpend));
        }

        [UnityTest]
        public IEnumerator ExecutorPlateSpawnsOnePickupAndRepeatedColliderHitDoesNotDuplicate()
        {
            Assert.That(_route.DebugTravelToExecutor(), Is.True);
            while (_route.Transferring) yield return null;
            var boss = _route.Current.Boss;
            boss.DebugPhase(ExecutorPhase.Lockdown);
            boss.DebugForce(ExecutorAttack.LaserSweep);
            var plate = boss.BreakableArmor.Panels[0];
            var prior = RecoveryObjects();
            _director.DamageTarget(boss, plate.Hitbox, boss.Tuning.ArmorPlateHealth - 1f, out _);
            Assert.That(RecoveryObjects(), Is.EquivalentTo(prior));
            _director.Advance(.05d, default);
            _director.DamageTarget(boss, plate.Hitbox, 1f, out _);
            var drop = RecoveryObjects().Except(prior).Single();
            Assert.That(drop.gameObject.activeSelf, Is.True);
            _director.DamageTarget(boss, plate.Hitbox, 10f, out _);
            Assert.That(RecoveryObjects().Except(prior).Single(), Is.SameAs(drop));
            Assert.That(boss.IsPlateBroken(0), Is.True);
        }

        private Transform[] RecoveryObjects() => _route.ActiveRoom.transform.Cast<Transform>()
            .Where(t => t.name is "Chrono Orb" or "Medkit").ToArray();

        private void ExerciseDrops(CombatHealth health, float executorBudget = 0f, int executorOrbsAt45 = 0)
        {
            var initial = health.PreciseCurrent;
            Assert.That(initial, Is.EqualTo(health.Maximum));
            var amount = executorBudget > 0f ? executorBudget : initial;
            var initialDamage = executorBudget > 0f ? .1f : .20f;
            var firstGate = executorBudget > 0f ? .19f : .30f;
            var compare = executorBudget > 0f ? .39f : .45f;
            health.ApplyFractionalDamage(amount * initialDamage);
            Assert.That(ActiveOrbs(), Is.Zero, "A fresh boss must take meaningful damage before the first orb.");
            health.ApplyFractionalDamage(amount * (firstGate - initialDamage));
            Assert.That(ActiveOrbs(), Is.EqualTo(1));
            health.ApplyFractionalDamage(amount * (compare - firstGate));
            var count = ActiveOrbs();
            if (executorOrbsAt45 > 0) Assert.That(count, Is.EqualTo(executorOrbsAt45));
            else Assert.That(count, Is.InRange(1, 2));
            health.RestorePrecise(initial);
            _director.Advance(0d, default);
            Assert.That(ActiveOrbs(), Is.Zero);
            health.ApplyFractionalDamage(amount * compare);
            _director.Advance(0d, default);
            Assert.That(ActiveOrbs(), Is.EqualTo(count));
        }

        private int ActiveOrbs() => _route.ActiveRoom.transform.Cast<Transform>().Count(t => t.name == "Chrono Orb" && t.gameObject.activeSelf);

        private Transform Spawn(bool chrono)
        {
            Assert.That(_route.DebugLootRecovery(chrono), Is.True);
            return _route.ActiveRoom.transform.Cast<Transform>().Last(t => t.name == (chrono ? "Chrono Orb" : "Medkit"));
        }

        private void Grant(UpgradeId id)
        {
            Assert.That(_route.Progression.DebugGrant(System.Array.Find(_route.Progression.DebugDefinitions, definition => definition.Id == id)), Is.True);
        }

        private void PlaceAtDrop(Transform drop)
        {
            var p = drop.position;
            Place(new Vector3(p.x, .89f, p.z));
        }

        private void Place(Vector3 position)
        {
            _player.PlaceAt(position, Quaternion.identity);
            Physics.SyncTransforms();
            _director.Advance(0d, default);
        }
    }
}
#endif

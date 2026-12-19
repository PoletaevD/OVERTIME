#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DeadAirIntegrationTests
    {
        private TemporalDirector _director;
        private SectorRoute _route;
        private PlaygroundPlayer _player;
        private CombatWeapon _gun;
        private WeaponInstance _original;
        private CombatWeapon.Snapshot _stored;

        [UnitySetUp]
        public IEnumerator ApproachBroadcast()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
            _director.ExecutorTestInvulnerable = true;
            Assert.That(_route.Plan.At(_route.RoomCount - 1)[0].Room.Id, Is.EqualTo(DeadAirArena.RoomId));
            Assert.That(_route.DebugTravelCampaign(_route.RoomCount - 1, 0), Is.True);
            while (_route.Transferring) yield return null;

            _gun = _route.Weapon;
            _original = _gun.Instance(_gun.ActiveSlot);
            var shot = _gun.Capture();
            shot.Primary.Magazine = 3;
            _gun.Restore(shot);
            _stored = _gun.Capture();
            DeadAirWalkIn.FromRoomEntry(_director, _route, _player);
            Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Active));
            Assert.That(_route.Current.DeadAir.Active, Is.True);
            // Own deterministic transport in the creation frame, before the runner can let real focus pause it.
            _route.Current.DeadAir.SampleQaClock(0d);
            Assert.That(_gun.HasBeatGun, Is.True);
            Assert.That(_gun.HasSecondary, Is.False);
            Assert.That(_gun.Instance(_gun.ActiveSlot).HasGlyph, Is.True, "The loaned rhythm weapon always has the world-space GLYPH.");
            Assert.That(_player.Motor.SurfaceLock, Is.Not.Null);
            Assert.That(_route.DebugLootWeapon(WeaponId.Deadline, WeaponRarity.Epic, 0, 666, true), Is.False);
            _gun.DebugActivate(1);
            Assert.That(_gun.ActiveSlot, Is.Zero);
        }

        [Test]
        public void ThreeNativeTempoStagesRestoreTheBuildWithoutRefillingChronoEnergy()
        {
            var fight = _route.Current.DeadAir;
            DeadAirSettings.Assist = false;
            DeadAirSettings.LatencyMilliseconds = 0;
            var firstBridgeBar = DeadAirPulseQa.PlayPhase(fight, _player, DeadAirPhase.Carrier, 0d);
            var p2 = firstBridgeBar + DeadAirBeatGrid.BridgeSeconds;
            _director.Energy.Spend(40f);
            Assert.That(fight.SampleQaClock(firstBridgeBar, true), Is.False);
            Assert.That(fight.InBridge, Is.True);
            Assert.That(fight.Phase, Is.EqualTo(DeadAirPhase.Carrier));
            Assert.That(fight.Hits, Is.InRange(12, 20));
            Assert.That(fight.PhaseDamage, Is.EqualTo(fight.PhaseBudget));
            Assert.That(fight.PhaseHealth01, Is.Zero);
            Assert.That(_director.Energy.Current, Is.EqualTo(_director.Energy.Maximum - 40f));
            Assert.That(fight.SampleQaClock(p2 - .002d, true), Is.False);
            fight.SampleQaClock(p2);
            Assert.That(fight.InBridge, Is.False);
            Assert.That(fight.Phase, Is.EqualTo(DeadAirPhase.Blackout));
            Assert.That(fight.PhaseHealth01, Is.EqualTo(1f));
            Assert.That(_director.Energy.Current, Is.EqualTo(_director.Energy.Maximum - 40f));
            _director.Energy.Spend(15f);
            fight.SampleQaClock(p2);
            Assert.That(_director.Energy.Current, Is.EqualTo(_director.Energy.Maximum - 55f));

            var secondBridgeBar = DeadAirPulseQa.PlayPhase(fight, _player, DeadAirPhase.Blackout, p2, requiredSilent: 2);
            var p3 = secondBridgeBar + DeadAirBeatGrid.BridgeSeconds;
            Assert.That(fight.SampleQaClock(secondBridgeBar, true), Is.False);
            Assert.That(fight.PhaseHealth01, Is.Zero);
            Assert.That(fight.InBridge, Is.True);
            Assert.That(fight.SampleQaClock(p3 - .001d, true), Is.False);
            Assert.That(fight.Phase, Is.EqualTo(DeadAirPhase.Blackout));
            fight.SampleQaClock(p3);
            Assert.That(fight.Phase, Is.EqualTo(DeadAirPhase.Reprise));
            Assert.That(fight.PhaseHealth01, Is.EqualTo(1f));
            Assert.That(_director.Energy.Current, Is.EqualTo(_director.Energy.Maximum - 55f));
            Assert.That(fight.StemCount, Is.Zero);

            var lastStems = 0;
            var ending = DeadAirPulseQa.PlayPhase(fight, _player, DeadAirPhase.Reprise, p3, afterHit: song =>
            {
                fight.SampleQaClock(song + DeadAirBeatGrid.SecondsPerBeat(DeadAirPhase.Reprise));
                Assert.That(fight.StemCount, Is.GreaterThanOrEqualTo(lastStems));
                lastStems = fight.StemCount;
            });
            Assert.That(lastStems, Is.EqualTo(3));
            Assert.That(_gun.HasBeatGun, Is.True);
            fight.SampleQaClock(ending);
            var coda = DeadAirBeatGrid.Time(8, DeadAirPhase.Reprise);
            fight.SampleQaClock(ending + coda - .29d);
            CheckRestored();
            fight.SampleQaClock(ending + coda + .08d);
            Assert.That(fight.VictoryReady, Is.True);
            _director.Advance(0d, default);
            Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Cleared));
            Place(_route.Current.ExitZone.bounds.center);
            _director.Advance(0d, default);
            Assert.That(_route.Finished, Is.True);
        }

        [UnityTest]
        public IEnumerator QueuedReticleAndActualGunMirrorTheClosestBeatWithoutText()
        {
            // Own the deterministic playback before a rendered frame can pause the real focus-gated clock.
            var fight = _route.Current.DeadAir;
            fight.SampleQaClock(0d);
            yield return null;
            yield return null;
            DeadAirSettings.Assist = false;
            DeadAirSettings.LatencyMilliseconds = 0;
            var hud = _player.GetComponentInChildren<DeadAirHud>(true);
            var crt = _player.GetComponentInChildren<DeadAirBeatGunDisplay>(true);
            Assert.That(hud, Is.Not.Null);
            Assert.That(crt, Is.Not.Null);
            Assert.That(crt.HasScreen, Is.True);
            Assert.That(hud.GetComponentsInChildren<TMPro.TMP_Text>(true), Is.Empty);
            hud.Dark(0f);
            var pair = hud.GetComponentsInChildren<UnityEngine.UI.Image>(true).Where(mark => mark.name == "Approaching cue").ToArray();
            Assert.That(pair, Has.Length.EqualTo(2));
            var forecast = hud.GetComponentsInChildren<UnityEngine.UI.Image>(true).Where(mark => mark.name == "Queued beat 2 / blade").ToArray();
            Assert.That(forecast, Has.Length.EqualTo(2));
            var targets = hud.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                .Where(mark => mark.name.StartsWith("Timing target /")).ToArray();
            Assert.That(targets, Has.Length.EqualTo(4));
            var latched = targets.Select(mark => mark.rectTransform.anchoredPosition).ToArray();
            Assert.That(latched.All(point => Mathf.Abs(point.x) == 19.75f && Mathf.Abs(point.y)==7.3f), Is.True);
            for (var cue = 1; cue <= 3; cue++)
            {
                var hitAt = DeadAirBeatGrid.Time(cue * 2, DeadAirPhase.Carrier);
                fight.SampleQaClock(hitAt - .35d);
                Assert.That(hud.LastFrame.Active && hud.LastFrame.HasGuide, Is.True);
                Assert.That(hud.LastFrame.Convergence, Is.EqualTo(crt.LastFrame.Convergence));
                Assert.That(hud.LastFrame.Token, Is.EqualTo(crt.LastFrame.Token));
                Assert.That(hud.LastFrame.Open || crt.LastFrame.Open, Is.False);
                var wide = InnerGuideEdge(pair[1]);
                Assert.That(wide, Is.EqualTo(44.2443f).Within(.035f));
                Assert.That(pair[1].rectTransform.sizeDelta, Is.EqualTo(new Vector2(5.55f, 38f)));
                Assert.That(targets.All(mark => mark.enabled && mark.gameObject.activeInHierarchy), Is.True);
                Assert.That(targets.All(mark => mark.color.a > .4f && mark.color.a < .68f), Is.True);
                Assert.That(targets.All(mark => InnerGuideEdge(mark) > DeadAirHud.AimInset), Is.True);
                Assert.That(targets.Select(mark => mark.rectTransform.anchoredPosition), Is.EqualTo(latched));
                Assert.That(pair.All(mark => mark.enabled && mark.gameObject.activeInHierarchy), Is.True);
                Assert.That(hud.LastFrame.Guides.Count, Is.InRange(2, 3));
                Assert.That(hud.LastFrame.Guides[0].Token, Is.EqualTo(hud.LastFrame.Token));
                Assert.That(hud.LastFrame.Guides[1].Token, Is.EqualTo(hud.LastFrame.Token + 2));
                Assert.That(forecast.All(mark => mark.enabled && mark.gameObject.activeInHierarchy), Is.True);
                Assert.That(InnerGuideEdge(forecast[1]), Is.EqualTo(137.4068f).Within(.04f));
                fight.SampleQaClock(hitAt - .20d);
                Assert.That(InnerGuideEdge(pair[1]), Is.EqualTo(30.5192f).Within(.025f));
                fight.SampleQaClock(hitAt - .01d);
                Assert.That(hud.LastFrame.Open && crt.LastFrame.Open, Is.True);
                var locked = InnerGuideEdge(pair[1]);
                Assert.That(locked, Is.EqualTo(12.4705f).Within(.025f));
                Assert.That(pair[1].rectTransform.sizeDelta, Is.EqualTo(new Vector2(5.55f, 43f)));
                Assert.That(pair[1].GetComponent<UnityEngine.UI.Outline>().effectDistance.x, Is.EqualTo(2.75f).Within(.0001f));
                Assert.That(wide - locked, Is.GreaterThan(31f));
                Assert.That(InnerGuideEdge(pair[0]), Is.EqualTo(locked).Within(.0001f));
                fight.SampleQaClock(hitAt);
                Assert.That(InnerGuideEdge(pair[1]), Is.EqualTo(11.5f).Within(.002f));
                Assert.That(pair[1].rectTransform.anchoredPosition.x, Is.EqualTo(19.75f).Within(.002f));
                Assert.That(targets.Select(mark => mark.rectTransform.anchoredPosition), Is.EqualTo(latched));
                Assert.That((InnerGuideEdge(pair[1]) - 9.15f) * (720f / 1080f), Is.GreaterThan(1.5f),
                    "The cue must leave the central aim aperture clear at 720p.");
                Assert.That(fight.SampleQaAim(hitAt, DeadAirPulseQa.Lead(fight, _player, hitAt)), Is.True);
                DeadAirPulseQa.WaitForImpact(fight, hitAt);
            }
            Assert.That(hud.LastFrame.ShapeCode, Is.EqualTo(1));
            Assert.That(crt.LastFrame.ShapeCode, Is.EqualTo(1));
            Assert.That(hud.LastFrame.FeedbackStrength, Is.EqualTo(crt.LastFrame.FeedbackStrength));
            var punch = hud.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                .Where(mark => mark.name == "Beat response" && mark.enabled).ToArray();
            Assert.That(punch, Has.Length.EqualTo(2));
            Assert.That(punch.All(mark => mark.rectTransform.sizeDelta.y > 50f && mark.color.g > mark.color.r), Is.True);
            Assert.That(punch.All(mark => InnerGuideEdge(mark) >= 11.5f), Is.True);

            for (var cue = 4; cue <= 12; cue++)
                Assert.That(DeadAirPulseQa.HitCore(fight, _player, DeadAirBeatGrid.Time(cue * 2, DeadAirPhase.Carrier)), Is.True);
            var blackout = DeadAirBeatGrid.Time(28, DeadAirPhase.Carrier) + DeadAirBeatGrid.BridgeSeconds;
            // Deliberately sample both sides of the protected bridge before firing.
            fight.SampleQaClock(blackout - DeadAirBeatGrid.BridgeSeconds);
            Assert.That(targets.All(mark => !mark.enabled && !mark.gameObject.activeInHierarchy), Is.True);
            fight.SampleQaClock(blackout);
            var silentAt = blackout + DeadAirBeatGrid.Time(15, DeadAirPhase.Blackout);
            fight.SampleQaClock(silentAt);
            Assert.That(hud.LastFrame.Silent && hud.LastFrame.Open && crt.LastFrame.Silent, Is.True);
            var silent = hud.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                .Where(mark => mark.name == "Silent split").ToArray();
            Assert.That(silent, Has.Length.EqualTo(2));
            foreach (var mark in pair.Concat(silent))
            {
                Assert.That(mark.enabled, Is.True);
                Assert.That(mark.rectTransform.sizeDelta, Is.EqualTo(new Vector2(5.75f, 21.3f)));
                Assert.That(Mathf.Abs(mark.rectTransform.anchoredPosition.x), Is.EqualTo(19.75f).Within(.002f));
                Assert.That(mark.GetComponent<UnityEngine.UI.Outline>().effectDistance.x, Is.EqualTo(2.75f).Within(.0001f));
                Assert.That(InnerGuideEdge(mark), Is.EqualTo(11.5f).Within(.002f));
            }
            Assert.That(targets.Select(mark => mark.rectTransform.anchoredPosition), Is.EqualTo(latched));
            var current = hud.LastFrame;
            hud.Present(current,true);
            Assert.That(targets.All(mark => !mark.enabled), Is.True, "No target beneath the return cut.");
            hud.Present(current,false);
            Assert.That(targets.All(mark => mark.enabled), Is.True);
            hud.SetVisible(false);
            Assert.That(targets.All(mark => !mark.enabled && !mark.gameObject.activeInHierarchy), Is.True, "Pause hides the complete neutral socket.");
        }

        [Test]
        public void TimingReceiverAddsStillBracketsAndOnlyChangesShapeInValidWindow()
        {
            var fight = _route.Current.DeadAir;
            DeadAirSettings.Assist = false;
            DeadAirSettings.LatencyMilliseconds = 0;
            var hud = _player.GetComponentInChildren<DeadAirHud>(true);
            hud.Dark(0f);
            var marks = hud.GetComponentsInChildren<UnityEngine.UI.Image>(true);
            var bracket = marks.Where(m => m.name == "Timing receiver / paired bracket").ToArray();
            var jaw = marks.Where(m => m.name == "Timing receiver / open jaw").ToArray();
            Assert.That(bracket, Has.Length.EqualTo(2));
            Assert.That(jaw, Has.Length.EqualTo(4));

            var t = DeadAirBeatGrid.Time(2, DeadAirPhase.Carrier);
            fight.SampleQaClock(t - .20d);
            Assert.That(bracket.All(m => m.enabled && m.color.a > .65f), Is.True);
            Assert.That(jaw.All(m => !m.enabled), Is.True);
            var rest = bracket[0].rectTransform.sizeDelta;
            _player.CameraRig.ReducedMotion = false;
            fight.SampleQaClock(t - .070d);
            Assert.That(jaw.All(m => m.enabled && m.color.a > .8f), Is.True);
            Assert.That(bracket[0].rectTransform.sizeDelta.y, Is.GreaterThan(rest.y * 1.65f));
            Assert.That(bracket.Concat(jaw).All(m => InnerGuideEdge(m) > DeadAirHud.AimInset), Is.True);
            var guide = DeadAirHud.GuideShape(silent: false, open: true);
            var angle = guide.Angle * Mathf.Deg2Rad;
            var bladeEnd = Mathf.Cos(angle) * (guide.Size.y * .5f + DeadAirHud.GuideStroke)
                + Mathf.Sin(angle) * (guide.Size.x * .5f + DeadAirHud.GuideStroke);
            Assert.That(jaw.All(m => m.rectTransform.sizeDelta.x >= 13f &&
                Mathf.Abs(m.rectTransform.anchoredPosition.y) -
                    DeadAirHud.HalfWidth(m.rectTransform.sizeDelta, 84f, DeadAirHud.LockStroke) > bladeEnd + .7f),
                Is.True, "The contrasting shoulders read separately above and below the existing moving blades.");
            fight.SampleQaClock(t + .109d, true);
            Assert.That(hud.LastFrame.Feedback, Is.EqualTo(DeadAirFeedback.Late));
            Assert.That(jaw.All(m => !m.enabled), Is.True);
            Assert.That(hud.LastFrame.Guides.Count, Is.Zero);
            // The empty lane is real: cues 4 and 6 were already travelling.
            var next = DeadAirBeatGrid.Time(8, DeadAirPhase.Carrier);
            _player.CameraRig.ReducedMotion = true;
            fight.SampleQaClock(next - .09d);
            var still = bracket[0].rectTransform.sizeDelta;
            var sockets = jaw.Select(m => m.rectTransform.anchoredPosition).ToArray();
            fight.SampleQaClock(next + .05d);
            Assert.That(bracket[0].rectTransform.sizeDelta, Is.EqualTo(still));
            Assert.That(jaw.Select(m => m.rectTransform.anchoredPosition), Is.EqualTo(sockets));
            var startHits = fight.Hits;
            Assert.That(fight.SampleQaAim(next + .06d, DeadAirPulseQa.Lead(fight, _player, next + .06d)), Is.True);
            Assert.That(fight.Hits, Is.EqualTo(startHits), "Launch only consumes the beat; collision confirms a hit.");
            Assert.That(jaw.All(m => !m.enabled), Is.True, "The same beat is consumed by the launch.");
            DeadAirPulseQa.WaitForImpact(fight, next + .06d);
            Assert.That(hud.LastFrame.Feedback, Is.EqualTo(DeadAirFeedback.Perfect));
            Assert.That(marks.Count(m => m.name == "Beat response" && m.enabled), Is.EqualTo(2));
            fight.SampleQaClock(next + .36d, reload: true);
            Assert.That(bracket.Concat(jaw).All(m => !m.enabled), Is.True);
        }

        [UnityTest]
        public IEnumerator WrongTimingClearsTravellingMarksUntilFreshOnesNaturallyEnter()
        {
            yield return null;
            yield return null;
            CheckTimingClear(false);
        }

        [UnityTest]
        public IEnumerator WrongTimingClearsTravellingMarksInAdsAndReducedMotion()
        {
            yield return null;
            yield return null;
            var aimed = _gun.Capture();
            aimed.Aiming = true;
            aimed.AimBlend = 1f;
            _gun.Restore(aimed);
            CheckTimingClear(true);
        }

        private void CheckTimingClear(bool reduced)
        {
            var fight = _route.Current.DeadAir;
            _player.CameraRig.ReducedMotion = reduced;
            DeadAirSettings.Assist = false;
            DeadAirSettings.LatencyMilliseconds = 0;
            var hud = _player.GetComponentInChildren<DeadAirHud>(true);
            var crt = _player.GetComponentInChildren<DeadAirBeatGunDisplay>(true);
            hud.Dark(0f);
            var blades = hud.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                .Where(m => m.name is "Approaching cue" or "Silent split" ||
                    m.name.StartsWith("Queued beat")).ToArray();

            var bridge = DeadAirPulseQa.PlayPhase(fight, _player, DeadAirPhase.Carrier, 0d);
            Assert.That(fight.SampleQaClock(bridge, true), Is.False);
            Assert.That(hud.LastFrame.Transition, Is.True);
            var start = bridge + DeadAirBeatGrid.BridgeSeconds;
            fight.SampleQaClock(start);
            Assert.That(hud.LastFrame.Phase, Is.EqualTo(DeadAirPhase.Blackout));
            var missAt = start + 8.88d; // early for silent cue 15; 16 and 18 are also travelling
            fight.SampleQaClock(missAt - .012d);
            Assert.That(hud.LastFrame.Guides.Count, Is.EqualTo(3));
            var previous = Enumerable.Range(0, 3).Select(i => hud.LastFrame.Guides[i].Token).ToArray();
            Assert.That(blades.Count(b => b.enabled && b.gameObject.activeInHierarchy), Is.GreaterThanOrEqualTo(6));
            fight.SampleQaClock(missAt);
            Assert.That(hud.LastFrame.Guides.Count, Is.EqualTo(3), "Passive time cannot erase the moving forecast.");
            var ammo = fight.Pulses;
            Assert.That(fight.SampleQaClock(missAt, true), Is.False);
            Assert.That(fight.QaFeedback, Is.EqualTo(DeadAirFeedback.Early));
            Assert.That(hud.LastFrame.GuideResult, Is.EqualTo(DeadAirGuideResult.Timing));
            Assert.That(hud.LastFrame.Guides.Count, Is.Zero);
            Assert.That(crt.LastFrame.Guides.Count, Is.Zero);
            Assert.That(hud.LastFrame.Open || crt.LastFrame.Open, Is.False);
            Assert.That(blades.Any(b => b.enabled && b.gameObject.activeInHierarchy), Is.False);
            Assert.That(fight.Pulses, Is.EqualTo(ammo));

            // A redraw and a player-history advance cannot resurrect retired beat tokens.
            fight.SampleQaClock(missAt + .015d);
            Assert.That(hud.LastFrame.Guides.Count, Is.Zero);
            fight.SampleQaClock(start + 9d, shoot: true);
            Assert.That(fight.QaFeedback, Is.EqualTo(DeadAirFeedback.Locked));
            Assert.That(fight.Pulses, Is.EqualTo(ammo));
            Assert.That(!hud.LastFrame.Open && !crt.LastFrame.Open, Is.True);
            fight.SampleQaClock(start + 9.79d);
            Assert.That(hud.LastFrame.Guides.Count, Is.Positive);
            Assert.That(crt.LastFrame.Open, Is.False);
            Assert.That(Enumerable.Range(0, hud.LastFrame.Guides.Count)
                .All(i => hud.LastFrame.Guides[i].Token > previous[2]), Is.True);
            Assert.That(hud.LastFrame.Guides[0].Token, Is.EqualTo(previous[2] + 2L));
            var next = start + 12d;
            fight.SampleQaClock(next);
            Assert.That(hud.LastFrame.Open && crt.LastFrame.Open, Is.True);
            Assert.That(fight.SampleQaClock(next, true), Is.True, "The first newly arriving cue is playable.");
            Assert.That(fight.Pulses, Is.EqualTo(ammo - 1));
            DeadAirPulseQa.WaitForImpact(fight, next);

            fight.SampleQaClock(next + .31d, reload: true);
            Assert.That(fight.Reloading, Is.True);
            fight.SampleQaClock(next + .59d);
            var queued = hud.LastFrame.Guides[0].Token;
            Assert.That(fight.SampleQaClock(next + .59d, true), Is.False);
            Assert.That(hud.LastFrame.Guides[0].Token, Is.EqualTo(queued), "Clicks blocked by service are not judged attempts.");
        }

        private static float InnerGuideEdge(UnityEngine.UI.Image mark)
        {
            var rect = mark.rectTransform;
            var stroke = mark.GetComponent<UnityEngine.UI.Outline>().effectDistance;
            var radius = rect.sizeDelta * .5f + stroke;
            var horizontal = rect.localRotation * (Vector3.right * radius.x);
            var vertical = rect.localRotation * (Vector3.up * radius.y);
            return Mathf.Abs(rect.anchoredPosition.x) - Mathf.Abs(horizontal.x) - Mathf.Abs(vertical.x);
        }

        [UnityTest]
        public IEnumerator CassetteReloadsOnTheNativeClockAndSameBeatRepeatOrEarlyFireNeverSpends()
        {
            var fight = _route.Current.DeadAir;
            fight.SampleQaClock(0d);
            yield return null;
            yield return null;
            DeadAirSettings.Assist = false;
            DeadAirSettings.LatencyMilliseconds = 0;
            var crt = _player.GetComponentInChildren<DeadAirBeatGunDisplay>(true);
            Assert.That(crt, Is.Not.Null);
            var earlyCue = DeadAirBeatGrid.Time(2, DeadAirPhase.Carrier);
            var aimMissCue = DeadAirBeatGrid.Time(6, DeadAirPhase.Carrier);
            Assert.That(fight.Pulses, Is.EqualTo(6));
            Assert.That(fight.SampleQaClock(0d, true), Is.True);
            Assert.That(fight.Hits, Is.Zero, "A launched pulse does not score instantly.");
            Assert.That(fight.SampleQaClock(0d, true), Is.False);
            DeadAirPulseQa.WaitForImpact(fight, 0d);
            Assert.That(fight.SampleQaClock(earlyCue - .12d, true), Is.False);
            Assert.That(fight.Pulses, Is.EqualTo(5));

            Assert.That(fight.SampleQaClock(aimMissCue, true, miss: true), Is.True);
            DeadAirPulseQa.WaitForImpact(fight, aimMissCue);
            Assert.That(fight.QaFeedback, Is.EqualTo(DeadAirFeedback.Aim));
            Assert.That(fight.Hits, Is.EqualTo(1));
            Assert.That(fight.Pulses, Is.EqualTo(4));

            var manual = aimMissCue + .31d;
            fight.SampleQaClock(manual, reload: true);
            Assert.That(fight.Reloading, Is.True);
            fight.SampleQaClock(manual + 1d, reload: true);
            Assert.That(fight.Reloading, Is.True);
            Assert.That(fight.Pulses, Is.EqualTo(4));
            Assert.That(crt.LastCassette.ReloadProgress, Is.EqualTo(.5f).Within(.0001f));
            fight.SampleQaClock(manual + 1.999d);
            Assert.That(crt.LastCassette.Pulses, Is.EqualTo(4));
            Assert.That(fight.Reloading, Is.True);
            fight.SampleQaClock(manual + 2d);
            Assert.That(fight.Reloading, Is.False);
            Assert.That(fight.Pulses, Is.EqualTo(6));
            Assert.That(crt.LastCassette.Pulses, Is.EqualTo(6));

            for (var cue = 5; cue <= 10; cue++)
                Assert.That(DeadAirPulseQa.HitCore(fight, _player, DeadAirBeatGrid.Time(cue * 2, DeadAirPhase.Carrier)), Is.True);
            var auto = DeadAirBeatGrid.Time(20, DeadAirPhase.Carrier);
            Assert.That(fight.Pulses, Is.Zero);
            Assert.That(fight.Reloading, Is.True);
            fight.SampleQaClock(auto + 1d);
            Assert.That(crt.LastCassette.ReloadProgress, Is.EqualTo(.5f).Within(.0001f));
            fight.SampleQaClock(auto + 1.999d);
            Assert.That(crt.LastCassette.Pulses, Is.Zero);
            Assert.That(fight.Reloading, Is.True);
            fight.SampleQaClock(auto + 2d);
            Assert.That(fight.Reloading, Is.False);
            Assert.That(DeadAirPulseQa.HitCore(fight, _player, DeadAirBeatGrid.Time(24, DeadAirPhase.Carrier)), Is.True);
            Assert.That(fight.Hits, Is.EqualTo(8));
            Assert.That(fight.Pulses, Is.EqualTo(5));
        }

        [Test]
        public void OffGridRedUsesOneTimingRejectSoundAndAimOrReloadDoesNotUseIt()
        {
            var fight = _route.Current.DeadAir;
            DeadAirSettings.Assist = false;
            DeadAirSettings.LatencyMilliseconds = 0;
            var audio = _route.ActiveRoom.GetComponent<DeadAirAudio>();
            Assert.That(audio, Is.Not.Null);
            const System.Reflection.BindingFlags inst =
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            const System.Reflection.BindingFlags type =
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var sounds = (string[])typeof(DeadAirAudio).GetField("s_cues", type).GetValue(null);
            var recent = (double[])typeof(DeadAirAudio).GetField("_cueRecent", inst).GetValue(audio);
            var before = (double[])recent.Clone();
            var late = System.Array.IndexOf(sounds, "Late");
            var pulse = System.Array.IndexOf(sounds, "PulseFire");
            var offGrid = DeadAirBeatGrid.Time(1, DeadAirPhase.Carrier);
            Assert.That(fight.SampleQaClock(offGrid, true), Is.False);
            Assert.That(fight.QaFeedback, Is.EqualTo(DeadAirFeedback.OffGrid));
            Assert.That(recent[late], Is.GreaterThan(before[late]));
            Assert.That(Enumerable.Range(0, sounds.Length).Where(i => recent[i] != before[i]), Is.EqualTo(new[]{late}));
            Assert.That(fight.Pulses, Is.EqualTo(6));
            Assert.That(fight.Hits, Is.Zero);

            // The off-grid attempt retired cues 2 and 4, not the next one.
            var cue = DeadAirBeatGrid.Time(6, DeadAirPhase.Carrier);
            var once = recent[late];
            Assert.That(fight.SampleQaClock(cue, true, miss: true), Is.True);
            Assert.That(recent[pulse], Is.GreaterThan(before[pulse]));
            Assert.That(fight.SampleQaClock(cue, true), Is.False);
            Assert.That(fight.QaFeedback, Is.EqualTo(DeadAirFeedback.Repeat));
            DeadAirPulseQa.WaitForImpact(fight, cue);
            Assert.That(fight.QaFeedback, Is.EqualTo(DeadAirFeedback.Aim));
            fight.SampleQaClock(cue + .31d, reload: true);
            Assert.That(fight.Reloading, Is.True);
            Assert.That(fight.SampleQaClock(cue + .39d, true), Is.False);
            Assert.That(recent[late], Is.EqualTo(once), "Aim, ignored repeat and in-service clicks do not replay timing SFX.");
        }

        [UnityTest]
        public IEnumerator TheRealLoanedModelMountsTheGlyphAndDrawsTheWorldTraceNotAnOverlay()
        {
            var fight = _route.Current.DeadAir;
            fight.SampleQaClock(.015d);
            yield return null;
            yield return null;

            var presentation = _player.WeaponView;
            var socket = presentation.GetComponentsInChildren<Transform>()
                .Single(t => t.name == "GLYPH Aim Module Socket");
            var aperture = socket.GetComponentsInChildren<Transform>().Single(t => t.name == "GLYPH_Origin");
            var local = socket.InverseTransformPoint(aperture.position);
            Assert.That(local.z, Is.GreaterThan(.016f), "The FBX has a physically forward aperture.");
            Assert.That(Vector2.Distance(Vector2.zero, new Vector2(local.x, local.y)), Is.LessThan(.002f));
            Assert.That(socket.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThanOrEqualTo(4));
            Assert.That(socket.GetComponentsInChildren<Collider>(), Is.Empty);
            Assert.That(socket.GetComponentsInChildren<MeshRenderer>().Any(r =>
                r.sharedMaterials.Any(m => m != null && m.name == "GLYPH / red" && m.IsKeywordEnabled("_EMISSION"))), Is.True);

            var traceRoot = _player.transform.Find("GLYPH World Trace");
            Assert.That(traceRoot, Is.Not.Null);
            var beam = traceRoot.Find("Translucent shaft").GetComponent<LineRenderer>();
            Assert.That(beam.enabled && beam.useWorldSpace, Is.True);
            Assert.That(Vector3.Distance(beam.GetPosition(0), beam.GetPosition(1)), Is.GreaterThan(1f));
            var contact = traceRoot.Find("Emissive contact").GetComponent<LineRenderer>();
            Assert.That(contact.enabled && contact.useWorldSpace, Is.True, "The arena surface receives the red contact.");
            Assert.That(Vector3.Distance(contact.GetPosition(0), beam.GetPosition(1)), Is.LessThan(.08f));
            Assert.That(traceRoot.GetComponentInChildren<Canvas>(), Is.Null);
        }

        [UnityTest]
        public IEnumerator ACommittedPhaseRailPulseBrieflyAddsLensAndEdgeFringeWithoutReplacingAdsOrAim()
        {
            yield return null;
            yield return null;
            const System.Reflection.BindingFlags inst =
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var fight = _route.Current.DeadAir;
            DeadAirSettings.Assist = false;
            DeadAirSettings.LatencyMilliseconds = 0;
            var cam = _player.CameraRig;
            cam.ReducedMotion = false;
            var apply = typeof(GravityCamera).GetMethod("ApplyEffects", inst);
            var shot = typeof(GravityCamera).GetField("_phaseRailShotAt", inst);
            var vcam = (Unity.Cinemachine.CinemachineCamera)typeof(GravityCamera)
                .GetField("_cinemachineCamera", inst).GetValue(cam);
            var grade = Object.FindAnyObjectByType<MeridianLuminance>();
            var paint = typeof(MeridianLuminance).GetMethod("Paint", inst);
            var fringe = typeof(MeridianLuminance).GetField("_railFringe", inst).GetValue(grade);
            Assert.That(fringe, Is.Not.Null);
            var intensity = fringe.GetType().GetField("intensity").GetValue(fringe);
            float Fringe() => (float)intensity.GetType().GetProperty("value").GetValue(intensity);

            float Present()
            {
                apply.Invoke(cam, null);
                paint.Invoke(grade, null);
                return vcam.Lens.FieldOfView;
            }

            var view = _player.WeaponView;
            var world = (Camera)typeof(WeaponPresentation).GetField("_worldCamera", inst).GetValue(view);
            var overlay = (Camera)typeof(WeaponPresentation).GetField("_viewCamera", inst).GetValue(view);
            var match = typeof(WeaponPresentation).GetMethod("MatchPhaseRailLens", inst);
            var cache = typeof(WeaponPresentation).GetMethod("CacheGlyphPose", inst);
            var overlayBase = overlay.fieldOfView;
            var worldBase = world.fieldOfView;
            Ray ProjectGlyph()
            {
                // In this fixture, advance the actual displayed virtual-camera
                // lens into the world Camera without a new motor/viewmodel tick.
                world.fieldOfView = vcam.Lens.FieldOfView;
                match.Invoke(view, null);
                cache.Invoke(view, new object[] { _gun.Instance(_gun.ActiveSlot) });
                Assert.That(view.TrySampleGlyph(_player.AimRay, _player.AimUp, out var glyph, out _),
                    Is.True, "Use the real off-axis PhaseRail aperture, not a center-pixel proxy.");
                return glyph;
            }

            var hip = Present();
            Assert.That(fight.SampleQaClock(.6d, shoot: true), Is.False);
            Assert.That(Present(), Is.EqualTo(hip).Within(.0001f));
            Assert.That(Fringe(), Is.Zero);

            const double cue = 3.6d; // the first unretired cue after that bad attempt
            var glyphBefore = ProjectGlyph();
            var ray = _player.AimRay;
            Assert.That(Vector3.Cross(glyphBefore.origin - ray.origin, ray.direction).magnitude, Is.GreaterThan(.005f));
            Assert.That(fight.SampleQaClock(cue, shoot: true), Is.True);
            Assert.That(cam.PhaseRailShotWeight, Is.Positive);
            Assert.That(Vector3.Angle(ray.direction, _player.AimRay.direction), Is.LessThan(.001f));
            // Probe the same rendered lens/owned profile at the envelope peak.
            shot.SetValue(cam, Time.unscaledTimeAsDouble - .014d);
            Assert.That(Present() - hip, Is.EqualTo(3.05f).Within(.005f));
            Assert.That(Fringe(), Is.EqualTo(.19f).Within(.005f));
            var glyphPeak = ProjectGlyph();
            Assert.That(Vector3.Distance(glyphPeak.origin, glyphBefore.origin), Is.LessThan(.0002f));
            Assert.That(Vector3.Distance(glyphPeak.direction, glyphBefore.direction), Is.LessThan(.0001f));
            Assert.That(overlay.fieldOfView, Is.GreaterThan(overlayBase));

            var aimed = _gun.Capture();
            aimed.Aiming = true;
            aimed.AimBlend = 1f;
            _gun.Restore(aimed);
            var ads = _gun.AimProfile.FieldOfView;
            Assert.That(Present() - ads, Is.EqualTo(1.86f).Within(.005f));
            shot.SetValue(cam, Time.unscaledTimeAsDouble - .10d);
            Assert.That(Present() - ads, Is.InRange(.26f, .44f));
            Assert.That(Fringe(), Is.LessThan(.012f), "Colour separation settles faster than the remaining lens bump.");
            shot.SetValue(cam, Time.unscaledTimeAsDouble - .133d);
            Assert.That(Present(), Is.EqualTo(ads).Within(.0001f));
            Assert.That(Fringe(), Is.Zero);
            match.Invoke(view, null);
            Assert.That(overlay.fieldOfView, Is.EqualTo(overlayBase).Within(.0001f));
            world.fieldOfView = worldBase;
            DeadAirPulseQa.WaitForImpact(fight, cue);

            cam.ReducedMotion = true;
            Assert.That(fight.SampleQaClock(4.8d, shoot: true), Is.True);
            Assert.That(cam.PhaseRailShotWeight, Is.Zero);
            Present();
            Assert.That(Fringe(), Is.Zero);
            cam.ReducedMotion = false;
            cam.SetPlayback(true);
            Assert.That(cam.PhaseRailShotWeight, Is.Zero);
            cam.SetPlayback(false);
            Assert.That(cam.PhaseRailShotWeight, Is.Zero);
        }

        [Test]
        public void ARealPulseRemainsInFlightUntilContactAndCanBeStoppedByWorldGeometry()
        {
            var fight = _route.Current.DeadAir;
            DeadAirSettings.Assist = false;
            DeadAirSettings.LatencyMilliseconds = 0;
            var now = DeadAirBeatGrid.Time(2, DeadAirPhase.Carrier);
            var ray = DeadAirPulseQa.Lead(fight, _player, now);
            Assert.That(Vector3.Distance(ray.origin, fight.Target), Is.GreaterThan(3f));
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.name = "Physical OVERTIME pulse obstruction";
            blocker.transform.SetPositionAndRotation(ray.GetPoint(1.7f), Quaternion.LookRotation(ray.direction));
            blocker.transform.localScale = new Vector3(.9f, .9f, .14f);
            Physics.SyncTransforms();
            try
            {
                Assert.That(fight.SampleQaAim(now, ray), Is.True);
                Assert.That(fight.Pulses, Is.EqualTo(5), "Ammo is consumed on launch, not first contact.");
                Assert.That(fight.Hits, Is.Zero);
                Assert.That(fight.QaPulseInFlight, Is.True);
                fight.SampleQaClock(now + .004d);
                Assert.That(fight.QaPulseInFlight, Is.True, "The shot has not reached the blocker yet.");
                DeadAirPulseQa.WaitForImpact(fight, now + .004d);
                Assert.That(fight.Hits, Is.Zero, "A world surface must block an aligned shot.");
                Assert.That(fight.QaFeedback, Is.EqualTo(DeadAirFeedback.Aim));
            }
            finally
            {
                Object.DestroyImmediate(blocker);
                Physics.SyncTransforms();
            }
            Assert.That(DeadAirPulseQa.HitCore(fight, _player, DeadAirBeatGrid.Time(4, DeadAirPhase.Carrier)), Is.True,
                "The next pulse can land after removing the same physical blocker.");
        }

        [Test]
        public void DisablingRoomRestoresWeaponAndRadialGravityExactlyOnce()
        {
            var fight = _route.Current.DeadAir;
            fight.enabled = false;
            CheckRestored();
            fight.enabled = true;
            fight.enabled = false;
            CheckRestored();
            Assert.That(fight.VictoryReady, Is.False);
        }

        private void CheckRestored()
        {
            Assert.That(_gun.HasBeatGun, Is.False);
            Assert.That(_gun.Instance(_gun.ActiveSlot), Is.SameAs(_original));
            Assert.That(_gun.Magazine, Is.EqualTo(_stored.Magazine));
            Assert.That(_gun.Capture().Stock, Is.EqualTo(_stored.Stock));
            Assert.That(_player.Motor.SurfaceLock, Is.Null);
        }

        private void Place(Vector3 point)
        {
            _player.PlaceAt(point, Quaternion.identity);
            Physics.SyncTransforms();
        }
    }
}
#endif


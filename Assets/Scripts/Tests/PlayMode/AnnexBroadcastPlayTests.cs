#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class AnnexBroadcastPlayTests
    {
        [Test]
        public void SameDepthBranchesShareAStageAndBarsRemainSampleExact()
        {
            var a = new RouteNode(11, 2, null, 0, RoomReward.None, 2);
            var b = new RouteNode(12, 2, null, 0, RoomReward.None, 2);
            var c = new RouteNode(13, 3, null, 0, RoomReward.None, 2);
            var before = new RouteNode(8, 1, null, 0, RoomReward.None, 1);
            var plan = new RoutePlan(new[] { new[] { before }, new[] { a, b }, new[] { c } });
            Assert.That(AnnexBroadcast.Rank(plan, 0, before, out _), Is.EqualTo(-1));
            Assert.That(AnnexBroadcast.Rank(plan, 1, a, out var rooms), Is.Zero);
            Assert.That(AnnexBroadcast.Rank(plan, 1, b, out _), Is.Zero);
            Assert.That(AnnexBroadcast.Rank(plan, 2, c, out _), Is.EqualTo(1));
            Assert.That(AnnexBroadcast.Rank(plan, 1, c, out _), Is.Negative, "A staged or debug node doesn't fake the committed slot.");
            Assert.That(rooms, Is.EqualTo(2));
            const double anchor = 817.125d;
            var at = AnnexBroadcast.NextHandoffBar(anchor, anchor + 6.1d);
            Assert.That(at, Is.EqualTo(anchor + 7.2d).Within(1e-8));
            var sample = DeadAirAudio.PlaybackSample(DeadAirPhase.Carrier, 0, anchor, at);
            Assert.That(sample, Is.EqualTo(345600));
            Assert.That(sample % (4 * DeadAirBeatGrid.NativeSamplesPerBeat), Is.Zero);
            var low = AnnexBroadcast.Reveal(0f);
            var mid = AnnexBroadcast.Reveal(.5f);
            var high = AnnexBroadcast.Reveal(1f);
            Assert.That(low.Carrier, Is.Positive);
            Assert.That(mid.Groove, Is.GreaterThan(low.Groove));
            Assert.That(high.Groove, Is.GreaterThan(mid.Groove));
            Assert.That(high.Cutoff, Is.GreaterThan(mid.Cutoff).And.GreaterThan(6f * low.Cutoff));
        }

        [UnityTest]
        public IEnumerator LiveRoomsLiftSameCarrierNoDoubleSourceAtSphereAndRespectPauseAndMute()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = director.ControlledPlayer;
            player.enabled = false;
            director.ExecutorTestInvulnerable = true;
            var music = ShiftSettings.Music;
            var previousTime = Time.timeScale;
            const int entry = MeridianCampaign.SecurityLength;
            try
            {
                ShiftSettings.Music = .76f;
                Assert.That(shell.Score.GetComponent<AnnexBroadcast>(), Is.Null, "Act I is still the ordinary Shift score.");
                yield return Travel(route, entry, 0);
                yield return new WaitForSecondsRealtime(1.05f);
                var scoreHost = shell.Score.transform;
                var carrier = Child<AudioSource>(scoreHost, "Annex / inherited Carrier motif");
                var groove = Child<AudioSource>(scoreHost, "Annex / inherited Carrier groove");
                var lp = carrier.GetComponent<AudioLowPassFilter>();
                var firstCarrier = carrier.volume;
                var firstGroove = groove.volume;
                var firstCutoff = lp.cutoffFrequency;
                Assert.That(firstCarrier, Is.GreaterThan(.08f), "Audible original motif starts in Records Intake.");
                Assert.That(firstGroove, Is.LessThan(firstCarrier * .25f));
                Assert.That(firstCutoff, Is.InRange(500f, 900f));

                yield return Travel(route, entry + 3, 0);
                yield return new WaitForSecondsRealtime(1.05f);
                var mid = groove.volume;
                Assert.That(mid, Is.GreaterThan(firstGroove * 2f));
                Assert.That(lp.cutoffFrequency, Is.GreaterThan(firstCutoff * 1.4f));
                yield return Travel(route, entry + 3, 1);
                yield return new WaitForSecondsRealtime(.9f);
                Assert.That(Child<AudioSource>(scoreHost, groove.name), Is.SameAs(groove));
                Assert.That(groove.volume, Is.EqualTo(mid).Within(.028f), "Same depth cannot stack a layer.");

                ShiftSettings.Music = 0f;
                yield return null;
                yield return null;
                Assert.That(carrier.volume, Is.Zero);
                Assert.That(groove.volume, Is.Zero);
                ShiftSettings.Music = .76f;
                Time.timeScale = 0f;
                yield return null;
                yield return null;
                Assert.That(carrier.isPlaying, Is.False);
                Assert.That(groove.isPlaying, Is.False);
                Time.timeScale = previousTime;
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(carrier.isPlaying && groove.isPlaying, Is.True);

                yield return Travel(route, route.RoomCount - 1, 0);
                yield return new WaitForSecondsRealtime(.95f);
                Assert.That(groove.volume, Is.GreaterThan(mid + .06f));
                var approaching = route.Current.DeadAir;
                var shellWall = approaching.GetComponentsInChildren<MeshRenderer>(true)
                    .Single(renderer => renderer.name == "Decorated pressure vessel");
                var poolId = Shader.PropertyToID("_StagePoolA");
                var block = new MaterialPropertyBlock();
                Vector3 Beam()
                {
                    shellWall.GetPropertyBlock(block);
                    return block.GetVector(poolId);
                }

                var firstBeam = Beam();
                var dj = approaching.GetComponentsInChildren<Transform>(true).First(t => t.name == "BodyRoot");
                var dancer = approaching.transform.Find("DEAD AIR / floor audience") ??
                    approaching.GetComponentsInChildren<Transform>(true).Single(t => t.name == "DEAD AIR / floor audience");
                var limb = dancer.GetComponentsInChildren<Transform>(true).First(t => t.name == "UpperArm_L");
                var health = player.Combat.Health.PreciseCurrent;
                var prePose = dj.localRotation;
                var preLimb = limb.localRotation;
                float beamShift = 0f, djShift = 0f, limbShift = 0f;
                for (var i = 0; i < 4; i++)
                {
                    yield return new WaitForSecondsRealtime(.25f);
                    beamShift = Mathf.Max(beamShift, Vector3.Angle(firstBeam, Beam()));
                    djShift = Mathf.Max(djShift, Quaternion.Angle(prePose, dj.localRotation));
                    limbShift = Mathf.Max(limbShift, Quaternion.Angle(preLimb, limb.localRotation));
                    Assert.That(approaching.Active || approaching.AttackDamageAllowed || approaching.OwnsScore, Is.False);
                    Assert.That(approaching.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.None));
                    Assert.That(approaching.StageMoves.Current.Kind, Is.EqualTo(DeadAirStageMove.None));
                    Assert.That(player.Combat.Health.PreciseCurrent, Is.EqualTo(health));
                    Assert.That(carrier.transform.parent, Is.SameAs(scoreHost));
                }
                // Compare exact live material pose to the existing transport,
                // not only to a framework flag or eventual post-latch motion.
                Assert.That(shell.Score.TryAnnexPreviewSeconds(AudioSettings.dspTime, out var visualSeconds), Is.True);
                var expected = DeadAirNightclub.Sample(DeadAirPhase.Carrier, visualSeconds, director.ReducedMotion, 0f, default).Seat(2);
                Assert.That(Vector3.Angle(Beam(), expected), Is.LessThan(2.5f));
                if (!director.ReducedMotion) Assert.That(beamShift, Is.GreaterThan(3f));
                Assert.That(djShift, Is.GreaterThan(1f));
                Assert.That(limbShift, Is.GreaterThan(6f));

                DeadAirWalkIn.FromRoomEntry(director, route, player);
                var fight = route.Current.DeadAir;
                Assert.That(fight.Active, Is.True);
                var audio = fight.GetComponent<DeadAirAudio>();
                Assert.That(carrier.transform.parent, Is.SameAs(audio.transform),
                    "The live source itself moves to the sphere, not a rescheduled copy.");
                Assert.That(groove.transform.parent, Is.SameAs(audio.transform));
                Assert.That(carrier.isPlaying && groove.isPlaying, Is.True);
                Assert.That(Child<AudioSource>(audio.transform, carrier.name), Is.SameAs(carrier));
                Assert.That(Child<AudioSource>(audio.transform, groove.name), Is.SameAs(groove));
                Assert.That(scoreHost.Cast<Transform>().Any(t => t.name == carrier.name || t.name == groove.name),
                    Is.False, "The campaign host no longer directly owns either inherited voice.");
                Assert.That(carrier.clip, Is.Not.Null);
                Assert.That(groove.clip, Is.Not.Null);
                var carrierFamily = scoreHost.root.GetComponentsInChildren<AudioSource>(true)
                    .Where(source => source.clip == carrier.clip || source.clip == groove.clip);
                Assert.That(carrierFamily, Is.EquivalentTo(new[] { carrier, groove }),
                    "The live campaign hierarchy contains exactly the adopted voices, not duplicate loops.");
            }
            finally
            {
                ShiftSettings.Music = music;
                Time.timeScale = previousTime;
            }
        }

        private static T Child<T>(Transform parent, string label) where T : Component
        {
            // Path separators in source names are labels, not hierarchies.
            var part = parent.Cast<Transform>().SingleOrDefault(t => t.name == label);
            Assert.That(part, Is.Not.Null, label);
            return part.GetComponent<T>();
        }

        private static IEnumerator Travel(SectorRoute route, int index, int branch)
        {
            Assert.That(route.DebugTravelCampaign(index, branch), Is.True, $"Route index {index}, branch {branch}");
            var expires = Time.realtimeSinceStartupAsDouble + 5d;
            while (route.Transferring && Time.realtimeSinceStartupAsDouble < expires) yield return null;
            Assert.That(route.RoomIndex, Is.EqualTo(index), "The sampled room is the committed branch.");
            yield return null;
        }
    }
}
#endif


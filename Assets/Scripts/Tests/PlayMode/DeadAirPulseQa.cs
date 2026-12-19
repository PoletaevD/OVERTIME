#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    // Tests advance the same clock, movement and collision path as play.
    // The test can lead a moving target, but cannot move it or report a hit.
    internal static class DeadAirPulseQa
    {
        internal static Ray Lead(DeadAirEncounter fight, PlaygroundPlayer player, double now)
        {
            var a = System.Math.Max(0d, now - .012d);
            fight.SampleQaClock(a);
            var prior = fight.Target;
            fight.SampleQaClock(now);
            var origin = player.AimRay.origin;
            var center = fight.Target;
            var vel = now > a ? Vector3.ClampMagnitude((center - prior) / (float)(now - a), 24f) : Vector3.zero;
            var estimate = Vector3.Distance(origin, center) / DeadAirEncounter.BeatPulseSpeed;
            return new Ray(origin, (center + vel * estimate - origin).normalized);
        }

        internal static bool HitCore(DeadAirEncounter fight, PlaygroundPlayer player, double now)
            => HitCore(fight, player, now, out _);

        internal static bool HitCore(DeadAirEncounter fight, PlaygroundPlayer player, double now, out string why)
        {
            var before = fight.Hits;
            var centered = Lead(fight, player, now);
            if (!TrySightline(fight, player, centered, out var aim))
            {
                why = "no open part of the core's face";
                return false;
            }
            if (!fight.SampleQaAim(now, aim))
            {
                why = fight.Reloading ? "cassette service" : fight.QaFeedback.ToString();
                return false;
            }
            Assert.That(fight.Hits, Is.EqualTo(before), "Launching a pulse must not score.");
            WaitForImpact(fight, now);
            var landed = fight.Hits == before + 1;
            why = landed ? "landed" : $"flight resolved as {fight.QaFeedback}; amps {fight.StageMoves.OrbitMask}";
            return landed;
        }

        private static bool TrySightline(DeadAirEncounter fight, PlaygroundPlayer player, Ray center, out Ray aim)
        {
            var right = Vector3.Cross(player.AimUp, center.direction).normalized;
            if (right.sqrMagnitude < .5f) right = Vector3.Cross(Vector3.forward, center.direction).normalized;
            if (right.sqrMagnitude < .5f) right = Vector3.right;
            var up = Vector3.Cross(center.direction, right).normalized;
            var t = Vector3.Distance(center.origin, fight.Target);
            for (var index = -1; index < 16; ++index)
            {
                var angle = (index % 8) * (Mathf.PI * .25f);
                var radius = index < 0 ? 0f : index < 8 ? .69f : 1.14f;
                var point = center.GetPoint(t) + radius * (right * Mathf.Cos(angle) + up * Mathf.Sin(angle));
                var ray = new Ray(center.origin, (point - center.origin).normalized);
                var reach = Mathf.Max(.05f, t - 1.05f);
                if (fight.StageMoves.FindAmp(ray, out _, out var amp) && amp < reach) continue;
                if (fight.Crowd.FindTarget(ray, out _, out var dancer) && dancer < reach) continue;
                var blocked = false;
                foreach (var hit in Physics.RaycastAll(ray, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider == null || hit.collider.transform.IsChildOf(player.transform)) continue;
                    blocked = true;
                    break;
                }
                if (blocked) continue;
                aim = ray;
                return true;
            }
            aim = default;
            return false;
        }

        // A player can hold fire for cover that cannot be shot through, or accept
        // a real miss and try a later cue. No fixture changes the enemies or collision.
        internal static double PlayPhase(DeadAirEncounter fight, PlaygroundPlayer player, DeadAirPhase phase,
            double started, int requiredSilent = 0, Action<double> afterHit = null)
        {
            var quota = fight.PhaseBudget;
            var silence = 0;
            var receipts = new List<string>();
            for (var beat = 0L; beat < 112L; beat++)
            {
                if (!DeadAirBeatGrid.IsCue(phase, beat)) continue;
                var isSilent = DeadAirBeatGrid.IsSilent(phase, beat);
                if (!isSilent && fight.PhaseDamage >= quota - Math.Max(0, requiredSilent - silence)*DeadAirStageMoves.UnshieldedHit) continue;
                var song = started + DeadAirBeatGrid.Time(beat, phase);
                if (!HitCore(fight, player, song, out var why))
                {
                    receipts.Add($"beat {beat}: {why}");
                    continue;
                }
                if (isSilent)
                {
                    Assert.That(fight.QaFeedback, Is.EqualTo(DeadAirFeedback.SilentPerfect));
                    silence++;
                }
                afterHit?.Invoke(song);
                if (fight.PhaseDamage >= quota)
                {
                    Assert.That(silence, Is.GreaterThanOrEqualTo(requiredSilent));
                    // Maximum pulse flight is shorter than one beat even with the
                    // real scheduling lead, so the launch's beat and contact's beat
                    // produce the same next bar at these deliberate exact cues.
                    var next = DeadAirBeatGrid.NextBar(song - started, DeadAirRules.MinBeats(phase), phase);
                    return started + DeadAirBeatGrid.Time(next, phase);
                }
            }

            Assert.Fail($"{phase} could not be completed with real shots ({fight.PhaseDamage}/{quota} HP units, {fight.Hits} valid hits); " +
                string.Join("; ", receipts));
            return double.NaN;
        }

        internal static void WaitForImpact(DeadAirEncounter fight, double launched)
        {
            for (var i = 1; i <= 42 && fight.QaPulseInFlight; i++)
                fight.SampleQaClock(launched + i / 144d);
            Assert.That(fight.QaPulseInFlight, Is.False, "Pulse exceeded the finite diameter of the sphere.");
        }
    }
}
#endif


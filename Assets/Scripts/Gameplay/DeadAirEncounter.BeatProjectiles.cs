using UnityEngine;
using UnityEngine.InputSystem;

namespace Overtime
{
    internal sealed partial class DeadAirEncounter
    {
        internal const float BeatPulseSpeed = 160f;
        private readonly BeatPulse[] _beatPulses = new BeatPulse[6];
        private readonly RaycastHit[] _beatWorld = new RaycastHit[32];
        private DeadAirPulseVfx _pulseVfx;

        private enum BeatContact { None, Core, Amp, Dancer, World }

        private struct BeatPulse
        {
            internal bool Live;
            internal bool Silent;
            internal long Token;
            internal long PhaseStart;
            internal double FiredAt;
            internal float Traveled;
            internal float Range;
            internal Ray Aim;
            internal Vector3 Muzzle;
            internal Vector3 PreviousCore;
        }

        private bool FireAt(double now, double dsp, Ray aim, bool canShoot, Vector3? glyphMuzzle = null)
        {
            _cassette.Advance(now);
            if (!_cassette.Ready || aim.direction.sqrMagnitude < .99f) return false;

            // Judging a rhythm input and hitting a moving object are independent.
            // No target query, damage, or feedback of a confirmed hit on launch.
            var phaseSeconds = now - _phaseStartSeconds;
            var latency = DeadAirSettings.LatencyMilliseconds * .001f;
            var assist = DeadAirSettings.Assist;
            var result = _grid.Ask(phaseSeconds, _phase, _phaseStart, _nextPhase, latency, assist,
                canShoot && _wonAt == long.MaxValue, true, out var token);
            var valid = result is DeadAirFeedback.Perfect or DeadAirFeedback.SilentPerfect;
            if (!valid)
            {
                _feedback = result;
                _feedbackAt = now;
                if (result is DeadAirFeedback.Early or DeadAirFeedback.Late or DeadAirFeedback.OffGrid)
                {
                    if (_grid.RetireTravelling(phaseSeconds, _phase, _phaseStart, _nextPhase, latency, assist) &&
                        _grid.IsRetired(_phaseStart, _lastGuide))
                        _audio.CancelPendingGuide(dsp);
                    _audio.PlayCue(result == DeadAirFeedback.Early ? "Early" : "Late");
                    PaintTiming(now, dsp, false);
                }
                return false;
            }

            var index = -1;
            for (var i = 0; i < _beatPulses.Length; i++)
            {
                if (_beatPulses[i].Live) continue;
                index = i;
                break;
            }
            if (index < 0 || !_cassette.TryPulse(now, out _)) return false;

            _grid.Commit(token);
            _feedback = DeadAirFeedback.None;
            _feedbackAt = now;
            var muzzle = glyphMuzzle ?? VisualMuzzle(aim);
            var silent = result == DeadAirFeedback.SilentPerfect;
            _beatPulses[index] = new BeatPulse
            {
                Live = true, Silent = silent, Token = token, PhaseStart = _phaseStart, FiredAt = now,
                Range = _arena.Radius * 2f + 4f, Aim = aim, Muzzle = muzzle, PreviousCore = _arena.TargetPoint
            };
            _pulseVfx ??= new DeadAirPulseVfx(transform, _beatPulses.Length);
            _pulseVfx.Launch(index, muzzle, aim.direction, silent, _player.ReducedMotion, now);
            _player.Combat.Weapon.FireBeatGun(_player.CameraRig);
            _audio.PlayCue("PulseFire");
            if (DeadAirSettings.Haptics && _player.Input.UsingGamepad && Gamepad.current is { } pad)
            {
                StopVibration();
                _vibrating = pad;
                pad.SetMotorSpeeds(.16f, .29f);
                _focusVibrationUntil = dsp + .085d;
            }
            return true;
        }

        private void ClockBeatProjectiles(double now)
        {
            if (_pulseVfx == null || _grid.Frozen || now < 0d) return;
            if (InBridge || _wonAt != long.MaxValue || _restored)
            {
                ClearBeatProjectiles();
                return;
            }

            var core = _arena.TargetPoint;
            for (var i = 0; i < _beatPulses.Length; i++)
            {
                ref var pulse = ref _beatPulses[i];
                if (!pulse.Live) continue;
                if (pulse.PhaseStart != _phaseStart)
                {
                    pulse.Live = false;
                    _pulseVfx.Hide(i);
                    continue;
                }

                var next = Mathf.Min(pulse.Range,
                    Mathf.Max(pulse.Traveled, (float)((now - pulse.FiredAt) * BeatPulseSpeed)));
                var span = next - pulse.Traveled;
                if (span <= 0f) continue;
                var segment = new Ray(pulse.Aim.GetPoint(pulse.Traveled), pulse.Aim.direction);
                var contact = TracePulse(segment, span, pulse.PreviousCore, core, out var distance, out var target);
                if (contact != BeatContact.None || next >= pulse.Range)
                {
                    pulse.Live = false;
                    _pulseVfx.Hide(i);
                    var arrived = pulse.FiredAt + (pulse.Traveled + distance) / BeatPulseSpeed;
                    if (contact != BeatContact.None)
                    {
                        _pulseVfx.Impact(i, segment.GetPoint(distance), -segment.direction, pulse.Silent,
                            _player.ReducedMotion, now, contact == BeatContact.Core);
                    }

                    switch (contact)
                    {
                        case BeatContact.Core:
                            _feedback = pulse.Silent ? DeadAirFeedback.SilentPerfect : DeadAirFeedback.Perfect;
                            _feedbackAt = now;
                            _lastHitAt = now;
                            RegisterHit(arrived, pulse.Token);
                            _audio.PlayCue(pulse.Silent ? "SilentPerfect" : "Perfect");
                            break;
                        case BeatContact.Amp when StageMoves.CounterAmp(target):
                        case BeatContact.Dancer when Crowd.DestroyDancer(target):
                            _feedback = DeadAirFeedback.None;
                            _feedbackAt = now;
                            _audio.PlayCue("PulseImpact");
                            break;
                        default:
                            _feedback = DeadAirFeedback.Aim;
                            _feedbackAt = now;
                            _audio.PlayCue(contact == BeatContact.World ? "PulseImpact" : "DryShot");
                            break;
                    }
                    continue;
                }

                pulse.Traveled = next;
                pulse.PreviousCore = core;
                var tail = Mathf.Max(0f, next - 3.2f);
                _pulseVfx.Fly(i, DisplayPosition(pulse, tail), DisplayPosition(pulse, next), pulse.Silent);
            }
            _pulseVfx.Clock(now);
        }

        private static Vector3 DisplayPosition(in BeatPulse pulse, float distance)
        {
            // First-person muzzle projection is cosmetic; incoming cover and boss hits
            // use the actual camera-aim segment on every tick.
            return Vector3.Lerp(pulse.Muzzle + pulse.Aim.direction * distance, pulse.Aim.GetPoint(distance),
                Mathf.SmoothStep(0f, 1f, distance / 3.8f));
        }

        internal bool TraceBeatGlyph(in Ray aim, out Vector3 end)
        {
            var core = _arena.TargetPoint;
            var hit = TracePulse(aim, _arena.Radius * 2f + 4f, core, core, out var depth, out _);
            end = aim.GetPoint(depth);
            return hit != BeatContact.None;
        }

        private BeatContact TracePulse(Ray ray, float span, Vector3 coreBefore, Vector3 coreAfter, out float distance, out int target)
        {
            // World geometry by default wins ties; it cannot be shot through by aligning
            // the reticle with an actor on the other side of a wall.
            distance = span;
            target = -1;
            var result = BeatContact.None;
            var found = Physics.RaycastNonAlloc(ray, _beatWorld, span, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (found == _beatWorld.Length)
            {
                foreach (var hit in Physics.RaycastAll(ray, span, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    AcceptBeatWorld(hit, ref distance, ref result);
            }
            else
            {
                for (var i = 0; i < found; i++)
                    AcceptBeatWorld(_beatWorld[i], ref distance, ref result);
            }
            if (ShouldTake(BeatCoreTravel(ray, span, coreBefore, coreAfter, DeadAirFlight.CoreHitRadius), distance, result, out var coreDistance))
            {
                distance = coreDistance;
                result = BeatContact.Core;
            }
            if (StageMoves.FindAmp(ray, out var lane, out var ampDepth) && ShouldTake(ampDepth, distance, result, out _))
            {
                distance = ampDepth;
                target = lane;
                result = BeatContact.Amp;
            }
            if (Crowd.FindTarget(ray, out var dancer, out var dancerDepth) && ShouldTake(dancerDepth, distance, result, out _))
            {
                distance = dancerDepth;
                target = dancer;
                result = BeatContact.Dancer;
            }
            return result;
        }

        private void AcceptBeatWorld(RaycastHit hit, ref float nearest, ref BeatContact contact)
        {
            if (hit.collider == null || hit.collider.transform.IsChildOf(_player.transform) ||
                !ShouldTake(hit.distance, nearest, contact, out _)) return;
            nearest = hit.distance;
            contact = BeatContact.World;
        }

        private static bool ShouldTake(float candidate, float best, BeatContact current, out float distance)
        {
            distance = candidate;
            return float.IsFinite(candidate) && candidate >= 0f &&
                (current == BeatContact.None ? candidate <= best : candidate < best);
        }

        internal static float BeatCoreTravel(Ray ray, float span, Vector3 before, Vector3 after, float radius)
        {
            var offset = ray.origin - before;
            var delta = ray.direction * span - (after - before);
            var a = Vector3.Dot(delta, delta);
            var b = Vector3.Dot(offset, delta);
            var c = Vector3.Dot(offset, offset) - radius * radius;
            if (c <= 0f) return 0f;
            if (a <= 1e-8f || b >= 0f) return float.PositiveInfinity;
            var discr = b * b - a * c;
            if (discr < 0f) return float.PositiveInfinity;
            var fraction = (-b - Mathf.Sqrt(discr)) / a;
            return fraction <= 1f && fraction >= 0f ? fraction * span : float.PositiveInfinity;
        }

        private void ClearBeatProjectiles()
        {
            System.Array.Clear(_beatPulses, 0, _beatPulses.Length);
            _pulseVfx?.Dispose();
            _pulseVfx = null;
        }
    }
}


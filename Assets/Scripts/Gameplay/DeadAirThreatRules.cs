using UnityEngine;

namespace Overtime
{
    internal enum DeadAirThreat { None, Note, Bass, Chord, Kick, Echo, Sector, Reverse, NeedleSweep, AmpGate, DropCells, EqualizerJump }

    internal struct DeadAirThreatFrame
    {
        internal int Generation;
        internal long Token;
        internal DeadAirThreat Kind;
        internal Vector3 Origin, Target, Second, Pole, Gap, Echo, Splash;
        internal float Age, Radius, ImpactAt;
        internal byte HitMask;
        internal DeadAirClubMap Club;
    }

    internal static class DeadAirThreatRules
    {
        internal const int IntroBeats = 8, PhraseBeats = 6, WarningBeat = 1, LaunchBeat = 3;
        internal const float NoteRadius = .38f, ChordDelay = .22f;
        internal const float WaveHalfWidth = .40f, WaveSetback = 4.5f, WaveStart = 1.25f, WaveEnd = 20f;
        internal const float MinNoteTime = .37f, MaxNoteTime = .61f;
        internal static float RadiusOf(in DeadAirThreatFrame frame) => frame.Radius > 0f ? frame.Radius : DeadAirIngress.Radius - .872f;
        internal static float AimAngle(in DeadAirThreatFrame frame) => WaveSetback / RadiusOf(frame);
        internal const float GapHalfAngle = 55f;
        internal static float GapDot => Mathf.Cos(GapHalfAngle * Mathf.Deg2Rad);

        internal static DeadAirThreat For(DeadAirPhase phase, long phrase) => phase switch
        {
            DeadAirPhase.Carrier => DeadAirThreat.Note,
            DeadAirPhase.Blackout => DeadAirThreat.Bass,
            _ => phrase % 2 == 0 ? DeadAirThreat.Chord : DeadAirThreat.Kick
        };

        internal static bool IsRing(DeadAirThreat kind) => kind is DeadAirThreat.Bass or DeadAirThreat.Kick or DeadAirThreat.Reverse;
        internal static bool IsNote(DeadAirThreat kind) => kind is DeadAirThreat.Note or DeadAirThreat.Chord or DeadAirThreat.Echo;

        // Distances are measured along the actual surface: changing the sphere doesn't
        // change escape distance, damage band width or metres/sec of the wavefront.
        internal static float WaveSpeed(DeadAirThreat kind, long token) => kind == DeadAirThreat.Kick ? 23f : token % 2 == 0 ? 16.5f : 20.5f;
        internal static float RingAngle(in DeadAirThreatFrame frame) => (frame.Kind == DeadAirThreat.Reverse
            ? DeadAirCounterplay.ReverseDistance(frame.Age) : WaveStart + frame.Age * WaveSpeed(frame.Kind, frame.Token)) / RadiusOf(frame);
        internal static float NoteFlight(in DeadAirThreatFrame frame, bool second = false) =>
            Mathf.Clamp(Vector3.Distance(frame.Origin, second ? frame.Second : frame.Target) / 42f, MinNoteTime, MaxNoteTime);
        internal static float Duration(in DeadAirThreatFrame frame) => frame.Kind switch
        {
            DeadAirThreat.Reverse => DeadAirCounterplay.ReverseFinish + .13f,
            DeadAirThreat.Sector => DeadAirCounterplay.SectorEnd + .16f,
            DeadAirThreat.Echo => DeadAirCounterplay.EchoStrike + DeadAirCounterplay.EchoRecovery,
            DeadAirThreat.Bass or DeadAirThreat.Kick => (WaveEnd - WaveStart) / WaveSpeed(frame.Kind, frame.Token),
            _ => Mathf.Max(NoteFlight(frame), frame.Kind == DeadAirThreat.Chord ? ChordDelay + NoteFlight(frame, true) : 0f) + .37f
        };

        internal static Vector3 NotePosition(in DeadAirThreatFrame frame, float age, bool second)
        {
            var target = second ? frame.Second : frame.Target;
            var flight = NoteFlight(frame, second);
            return Vector3.LerpUnclamped(frame.Origin, target, Mathf.Clamp(age, 0f, flight + .075f) / flight);
        }

        internal static Vector3 OnRing(Vector3 axis, Vector3 tangent, float angle, float around)
        {
            var side = Vector3.Cross(axis, tangent);
            return axis * Mathf.Cos(angle) + (tangent * Mathf.Cos(around) + side * Mathf.Sin(around)) * Mathf.Sin(angle);
        }

        internal static bool RingHits(in DeadAirThreatFrame frame, float previousAngle, Vector3 radial)
        {
            var dot = Mathf.Clamp(Vector3.Dot(frame.Pole, radial), -1f, 1f);
            var theta = Mathf.Acos(dot);
            var band = WaveHalfWidth / RadiusOf(frame);
            if (theta < previousAngle - band || theta > RingAngle(frame) + band) return false;
            var azimuth = Vector3.ProjectOnPlane(radial, frame.Pole).normalized;
            return Mathf.Abs(Vector3.Dot(azimuth, frame.Gap)) < GapDot;
        }

        internal static bool NoteHits(Vector3 from, Vector3 to, Vector3 capsuleCenter, Vector3 inward, float segment, float capsuleRadius)
        {
            var bottom = capsuleCenter - inward * segment;
            var top = capsuleCenter + inward * segment;
            var radius = capsuleRadius + NoteRadius;
            return SegmentGapSquared(from, to, bottom, top) <= radius * radius;
        }

        private static float SegmentGapSquared(Vector3 start, Vector3 end, Vector3 a, Vector3 b)
        {
            var u = end - start;
            var v = b - a;
            var w = start - a;
            var uu = Vector3.Dot(u, u);
            var vv = Vector3.Dot(v, v);
            var uv = Vector3.Dot(u, v);
            var uw = Vector3.Dot(u, w);
            var vw = Vector3.Dot(v, w);
            var det = uu * vv - uv * uv;
            var p = det > 1e-8f ? Mathf.Clamp01((uv * vw - uw * vv) / det) : 0f;
            var q = vv > 1e-8f ? (uv * p + vw) / vv : 0f;
            if (q < 0f || q > 1f || vv <= 1e-8f)
            {
                q = Mathf.Clamp01(q);
                p = uu > 1e-8f ? Mathf.Clamp01((uv * q - uw) / uu) : 0f;
            }
            return (w + u * p - v * q).sqrMagnitude;
        }

        internal static void AimRing(Vector3 radial, Vector3 direction, long phrase, float bodyRadius, out Vector3 pole, out Vector3 gap)
        {
            var heading = GravityFrame.Tangent(direction, radial);
            var sign = phrase % 2 == 0 ? 1f : -1f;
            pole = OnRing(radial, heading * sign, WaveSetback / bodyRadius, 0f);
            // The snapshotted player is in the red/purple portion, but success is one sidestep
            // away. Two opposing openings always survive, even when crossing a world pole.
            var towardPlayer = GravityFrame.Tangent(radial, pole);
            gap = Quaternion.AngleAxis(sign * 90f, pole) * towardPlayer;
        }
    }
}

using UnityEngine;

namespace Overtime
{
    internal static class DeadAirFlight
    {
        internal const float BodyScale = 2f;
        internal const float CoreHitRadius = 2.65f;
        // Measured authoring envelope is 2.922 m from the unloaded glass, before gestures.
        // Reserve the doubled body's shape, gaze turns, deck motion, and room fascia.
        internal const float MaxRootRadius = DeadAirIngress.Radius - 8.25f;
        private static readonly Vector2[] Ports = {
            // The first mooring is above and off to the side of the imported
            // skull's entrance sightline, still on the same near-shell orbit.
            new(65f,-12f), new(44f,-29f), new(24f,6f), new(-25f,22f),
            new(-14f,-15f), new(-66f,-10f), new(-35f,-42f), new(38f,-23f)
        };

        internal static Vector3 Sample(DeadAirPhase phase, double seconds, bool reducedMotion)
        {
            double bars = System.Math.Max(0d,seconds) / (DeadAirBeatGrid.SecondsPerBeat(phase) *
                (phase == DeadAirPhase.Carrier ? 8d : phase == DeadAirPhase.Blackout ? 7d : 6d));
            int part = (int)(System.Math.Floor(bars) % Ports.Length);
            float t = (float)(bars - System.Math.Floor(bars));
            int offset = ((int)phase - 1) * 2;
            var a = Ports[(part+offset) % Ports.Length];
            var b = Ports[(part+offset+1) % Ports.Length];
            // Ease the change of heading at each phrase boundary. Alternate lateral
            // sweeps, hooked ascents and low reversals; never chase the camera's gaze.
            float arc = Mathf.SmoothStep(0f,1f,t);
            var p = Vector2.Lerp(a,b,arc);
            float bow = Mathf.Sin(arc * Mathf.PI);
            p.y += (part % 3 == 0 ? 9f : part % 3 == 1 ? -5f : 0f) * bow;
            float weight = reducedMotion ? .75f : 1f;
            // Reduced motion limits travel about the same phase mooring. In
            // particular it must not drag the idle body into the entrance view.
            var mooring = Ports[offset];
            float yaw = (Mathf.Lerp(mooring.x, p.x, weight) + ((int)phase-1)*11f) * Mathf.Deg2Rad;
            float pitch = Mathf.Lerp(mooring.y, p.y, weight) * Mathf.Deg2Rad;
            float radius = MaxRootRadius - .004f - .28f * bow * bow;
            return new Vector3(Mathf.Sin(yaw)*Mathf.Cos(pitch), Mathf.Sin(pitch),
                Mathf.Cos(yaw)*Mathf.Cos(pitch)) * radius;
        }

        internal static Vector3 Glide(DeadAirPhase phase, double seconds, bool reducedMotion, float bridge, DeadAirPhase incoming)
        {
            var a=Sample(phase,seconds,reducedMotion);
            if(incoming <= phase) return a;
            var b=Sample(incoming,0d,reducedMotion);
            if (bridge >= 1f) return b;
            return Vector3.Slerp(a,b,Mathf.SmoothStep(0f,1f,bridge));
        }
    }
}

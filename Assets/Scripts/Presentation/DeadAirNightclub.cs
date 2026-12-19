using UnityEngine;

namespace Overtime
{
    // One house-light score. Colours support the scene and never encode danger or hit timing.
    // 01 Sub-Basement: graphite + cold long diagonal; 03 After Hours: amber pockets with
    // cold negative space; 02 Velvet: wine-coloured backlight plus a soft indigo edge.
    internal static class DeadAirNightclub
    {
        private static readonly Color s_blue = new(.16f, .52f, 1f);
        private static readonly Color s_copper = new(1f, .47f, .15f);
        private static readonly Color s_wine = new(1f, .16f, .49f);
        private static readonly Color s_navy = new(.11f, .22f, .60f);
        private static readonly Color s_steel = new(.16f, .29f, .50f);
        private static readonly Color s_iris = new(.33f, .20f, .68f);

        internal readonly struct Look
        {
            internal readonly Vector3 Themes;
            internal readonly Color Key, Echo;
            internal readonly float Breath, Release;
            private readonly DeadAirPhase _phase, _incoming;
            private readonly float _seconds, _crossfade;
            private readonly bool _reduced;
            internal Look(Vector3 themes, float breath, float release, DeadAirPhase phase, DeadAirPhase incoming,
                float seconds, float crossfade, bool reduced)
            {
                Themes = themes;
                Key = s_blue * themes.x + s_copper * themes.y + s_wine * themes.z;
                Echo = s_navy * themes.x + s_steel * themes.y + s_iris * themes.z;
                Key.a = 1f; Echo.a = 1f;
                Breath = breath; Release = release;
                _phase=phase; _incoming=incoming; _seconds=seconds; _crossfade=crossfade; _reduced=reduced;
            }

            internal float Practical(int slot) => slot switch
            {
                0 or 1 => .60f * Themes.x + .26f * Themes.y + .49f * Themes.z,
                2 or 3 => .18f * Themes.x + .12f * Themes.y + .18f * Themes.z,
                _ => .21f * Themes.x + .79f * Themes.y + .31f * Themes.z
            };

            internal Color PracticalTint(int slot) => slot switch
            {
                // Dark cool side opposite the warm low pools.
                2 or 3 => Echo,
                4 or 5 => Echo * Themes.x + s_copper * Themes.y + s_wine * Themes.z,
                _ => Key * (.80f + .20f * Themes.x)
            };

            internal float Beam(int slot) => (slot switch
            {
                2 => .106f*Themes.x + .021f*Themes.y + .023f*Themes.z,
                3 => .026f*Themes.x + .008f*Themes.y + .100f*Themes.z,
                4 => .002f*Themes.x + .075f*Themes.y + .012f*Themes.z,
                5 => .001f*Themes.x + .042f*Themes.y + .008f*Themes.z,
                _ => 0f
            }) * (1f + .055f*Breath + .18f*Release) * (_reduced ? .79f : 1f);

            internal Vector3 Seat(int slot)
            {
                var old = BeamDirection(_phase,slot,_seconds,_reduced);
                if(_crossfade <= 0f) return old;
                var next = BeamDirection(_incoming,slot,0f,_reduced);
                return Vector3.Slerp(old,next,_crossfade).normalized;
            }

            internal float WallKey(int slot)
                => Mathf.Clamp(Beam(slot) * (slot >= 4 ? .93f : .89f),0f,.113f);


            internal Color BeamTint(int slot) => slot is 4 or 5 ? PracticalTint(slot) : Key;
        }

        internal static Look Sample(DeadAirPhase phase, double seconds, bool reduced, float bridge, DeadAirPhase incoming,
            double? beamSeconds = null)
        {
            bool passing = incoming > phase && incoming <= DeadAirPhase.Reprise;
            var order = passing ? Mathf.SmoothStep(0f,1f,Mathf.Clamp01(bridge)) : 0f;
            var themes = Vector3.Lerp(Theme(phase), Theme(incoming), order);
            var age = (float)System.Math.Max(0d,seconds);
            // Nearly stationary short pools. Only one soft inherited release per entry/drop:
            // no modulo beats, retriggers, alternate lanes, moving spots or whole-shell flash.
            var breath = reduced ? 0f : Mathf.Sin(age * .27f) * (1f - order);
            var at = phase == DeadAirPhase.Carrier ? age - (float)(8d * DeadAirBeatGrid.SecondsPerBeat(phase)) : age;
            var release = reduced ? 0f : Rise(.03f,.82f,at) * (1f-Rise(1.13f,2.4f,at)) * (1f - order);
            // The directed sweep continues from the Annex sample position;
            // breath and the authored accent still use the local phase clock.
            return new Look(themes,breath,release,phase,incoming,(float)(beamSeconds ?? age),order,reduced);
        }

        // Fixed moving-head mounts. A whole phrase is laid out in each direction,
        // never an independent oscillating wash. Slowly cross the structural bays;
        // keep the same aiming point for beam geometry AND the lit panel below it.
        internal static Vector3 BeamDirection(DeadAirPhase phase,int slot,float seconds,bool reduced)
        {
            var phraseLength = (float)DeadAirBeatGrid.SecondsPerBeat(phase) * (phase == DeadAirPhase.Carrier ? 16f : 20f);
            var position = reduced ? 0f : Mathf.Max(0f,seconds)/phraseLength * Mathf.PI * 2f;
            float lat,yaw,pan,tilt;
            switch(phase)
            {
                case DeadAirPhase.Blackout:
                    lat = slot>=4 ? -26f : 16f;
                    yaw = slot%2==0 ? -47f : 44f;
                    pan = slot>=4 ? 25f : 10f; tilt = slot>=4 ? 9f : 6f;
                    break;
                case DeadAirPhase.Reprise:
                    lat = slot==3 ? -12f : 23f;
                    yaw = slot==3 ? 34f : -28f;
                    pan = slot==3 ? 27f : 13f; tilt = slot==3 ? 19f : 6f;
                    break;
                default:
                    lat = slot==2 ? -13f : 22f;
                    yaw = slot==2 ? -20f : 62f;
                    pan = slot==2 ? 31f : 15f; tilt = slot==2 ? 15f : 7f;
                    break;
            }
            if(!reduced)
            {
                var direction=slot%2==0?1f:-1f;
                yaw += Mathf.Sin(position*direction)*pan;
                lat += Mathf.Sin(position*direction+.64f)*tilt-Mathf.Sin(.64f)*tilt;
            }
            var p=lat*Mathf.Deg2Rad;var a=yaw*Mathf.Deg2Rad;
            var span=Mathf.Cos(p);
            return new Vector3(Mathf.Sin(a)*span,Mathf.Sin(p),Mathf.Cos(a)*span);
        }

        // Bounded boost at the signal itself, not a local light or whole-screen tint.
        internal static float DancerGain(int state) => state switch { 10 => .19f, 8 => 1.24f, 9 => 1.20f, _ => 1.43f };
        internal const float PhosphorGain = 1.64f;

        private static Vector3 Theme(DeadAirPhase phase) => phase switch
        {
            DeadAirPhase.Blackout => Vector3.up,
            DeadAirPhase.Reprise => Vector3.forward,
            _ => Vector3.right
        };

        private static float Rise(float a,float b,float x) => Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(a,b,x));
    }
}

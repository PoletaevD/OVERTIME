using UnityEngine;

namespace Overtime
{
    internal static class DeadAirEqualizer
    {
        internal const int Beats=6;
        // Playback envelope independent of decorative peak, reed lean, eye height,
        // frame rate, support polarity and accessibility preferences.
        internal const float Height=.57f, Half=1.28f;
        internal const float HopBefore=.255f;

        internal static bool Selected(DeadAirPhase phase,long token)
            => phase==DeadAirPhase.Reprise && token>=0 && token%4==1;

        internal static float At(in DeadAirClubMap map,float x)
        {
            var edge=DeadAirHighway.LongEdge(map);
            return (edge-x)/(2f*edge)*Beats*map.Beat;
        }

        internal static bool LipApproaching(in DeadAirThreatFrame f,Vector2 p)
        {
            float until=At(f.Club,p.x+Half)-f.Age;
            return until>=-.10f && until<=.48f;
        }

        internal static float Peak(float beat,float at,bool reduced)
        {
            var envelope=.38f+.25f*Mathf.Sin(beat*2f*Mathf.PI-at*.49f)+
                .16f*Mathf.Sin(at*1.09f+beat*2.7f);
            return Mathf.Clamp(envelope,reduced?.22f:.14f,reduced?.64f:.81f);
        }

        internal static float Lean(float beat,float at,bool reduced)
            => Mathf.Sin(beat*2f*Mathf.PI-at*.72f)*(reduced?.020f:.235f);
    }
}


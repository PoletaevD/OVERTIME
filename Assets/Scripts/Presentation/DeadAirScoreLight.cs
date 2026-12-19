
using UnityEngine;

namespace Overtime
{
    // Linear HDR budget for the score mesh, not a volume, camera or world light.
    // The full danger surface stays dim; only narrow accents clear real URP bloom.
    internal static class DeadAirScoreLight
    {
        private static readonly Color Enamel=new(2.42f,2.38f,2.54f,1f);
        internal const float FieldFraction=.40f, WarmField=.065f, PressuredField=.056f, HotField=.142f, HandoffField=.032f;

        internal static float Pulse(float beat,float offset,bool reduced)
        {
            // Smooth rise/fall, nonzero baseline. No downbeat discontinuity and
            // no luminance animation shared by an entire projected area.
            var phase=(beat+offset)*(2f*Mathf.PI);
            var groove=.5f+.5f*Mathf.Cos(phase);
            return reduced?.87f+.055f*groove:.74f+.22f*groove;
        }

        internal static Color Field(Color color,bool warning,bool hot,bool transfer,float q)
        {
            color*=FieldFraction;
            color.a=q*(transfer?HandoffField:hot?HotField:warning?WarmField:PressuredField);
            return color;
        }

        internal static Color Accent(Color color,float alpha,float pulse)
        {
            var c=Color.Lerp(color,Enamel,.16f)*(1.08f+.55f*pulse);
            c.a=Mathf.Clamp01(alpha);
            return c;
        }

        internal static Color Glint(Color color,float alpha,float pulse)
        {
            var c=Color.Lerp(color,Enamel,.38f)*(1.22f+.63f*pulse);
            c.a=Mathf.Clamp01(alpha);
            return c;
        }

        internal static float PoleFalloff(float latitude,float radius)=>
            Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.035f,.43f,Mathf.Abs(Mathf.Cos(latitude/radius))));
    }
}

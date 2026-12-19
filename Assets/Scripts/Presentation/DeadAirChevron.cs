
using UnityEngine;

namespace Overtime
{
    // Geometry for a surface glyph only. No forecast, motor, damage, HUD bearing
    // or aim is part of this input. "toward" is the unique short direction on the
    // sphere except at zero and antipodal distance, where the glyph fades safely.
    internal static class DeadAirChevron
    {
        internal readonly struct Shape
        {
            internal readonly Vector3 Left,Tip,Right;
            internal readonly float Confidence;
            internal Shape(Vector3 left,Vector3 tip,Vector3 right,float confidence)
            { Left=left;Tip=tip;Right=right;Confidence=confidence; }
        }

        internal static Shape At(Vector3 mark,Vector3 playerSupport,Vector3 preferred,
            float shellRadius,float length,float halfWidth)
        {
            var tangent=Vector3.ProjectOnPlane(playerSupport,mark);
            float strength=tangent.magnitude;
            const float absent=.012f,clear=.060f;
            float transparency=Mathf.Clamp01((strength-absent)/(clear-absent));
            transparency=transparency*transparency*(3f-2f*transparency);
            if(strength>absent)
                tangent/=strength;
            else
            {
                tangent=Vector3.ProjectOnPlane(preferred,mark);
                if(tangent.sqrMagnitude<.0004f)
                    tangent=Vector3.Cross(mark,Mathf.Abs(mark.y)<.8f?Vector3.up:Vector3.right);
                tangent=tangent.normalized;
            }

            var side=Vector3.Cross(mark,tangent).normalized;
            var step=tangent*(length*.5f/shellRadius);
            var baseMark=mark-step;
            side*=halfWidth/shellRadius;
            return new Shape((baseMark-side).normalized*shellRadius,(mark+step).normalized*shellRadius,
                (baseMark+side).normalized*shellRadius,transparency);
        }
    }
}

using UnityEngine;
namespace Overtime
{
    internal struct DeadAirAmpWave
    {
        internal const float Tell = .74f, Speed = 11f, ImpactRadius = .68f;
        internal const float BodyScale = 2f, BodyHitRadius = 1.28f;
        // Inboard elliptical formation: keeps both enlarged horns away from both
        // the full DJ envelope and walkable shell. Longer period reduces angular
        // AND peak tangential speed despite the wider shape.
        internal const float OrbitMajor = 7.05f, OrbitMinor = 6.55f, OrbitInboard = 4.25f;
        internal const double OrbitPeriodBeats = 52d;
        internal long Id;
        internal Vector3 Start, End;
        internal float Age;
        private Vector3 Direction => (End - Start).normalized;
        internal float EndAge => Tell + (Vector3.Distance(Start, End) + .8f) / Speed;
        internal Vector3 Position(float age) => Start + Direction * (Speed * Mathf.Max(0f,age-Tell));
        internal static Vector3 Orbit(Vector3 center,Vector3 core,Vector3 up,Vector3 side,double beat,int lane)
        {
            var shell = (core-center).normalized;
            var a = Vector3.Cross(shell,up);
            if(a.sqrMagnitude < .01f) a = Vector3.Cross(shell,side);
            a.Normalize();
            var b=Vector3.Cross(a,shell);
            var angle = (float)(beat % OrbitPeriodBeats / OrbitPeriodBeats) * (2f * Mathf.PI) + lane * Mathf.PI;
            return core - shell * OrbitInboard + a * (OrbitMajor * Mathf.Cos(angle)) + b * (OrbitMinor * Mathf.Sin(angle));
        }
        internal static bool RayDistance(Ray ray,Vector3 point,float radius,out float distance)
        {
            var delta=point-ray.origin;
            var mid=Vector3.Dot(delta,ray.direction);
            var side=(delta-ray.direction*mid).sqrMagnitude;
            float disc=radius*radius-side;
            if(disc < 0f || mid + Mathf.Sqrt(disc)<0f) { distance=float.PositiveInfinity; return false; }
            distance=Mathf.Max(0f,mid-Mathf.Sqrt(disc));return true;
        }
    }
}

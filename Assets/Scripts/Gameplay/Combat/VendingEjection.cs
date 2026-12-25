using UnityEngine;

namespace Overtime
{
    // One paid pickup owns one physical shot out of the cabinet. Flight is
    // short and not a temporal actor; only the permanent stock can spawn it.
    [DisallowMultipleComponent]
    internal sealed class VendingEjection : MonoBehaviour
    {
        private const float FlightTime = .51f;
        private const float Radius = .14f;
        private const int PickupLayer = 2; // real collision; not an aim-ray blocker
        private static readonly RaycastHit[] s_cast = new RaycastHit[18];
        private static readonly Collider[] s_overlap = new Collider[18];
        private Rigidbody _body;
        private Vector3 _destination;
        private Collider _cabinet;
        private float _remaining;
        internal bool Settled { get; private set; }
        internal Vector3 FirstVelocity { get; private set; }

        internal static Vector3 Velocity(Vector3 origin, Vector3 landing) =>
            (landing - origin - Physics.gravity * (.5f * FlightTime * FlightTime)) / FlightTime;

        internal static bool CanLaunch(Vector3 origin, Vector3 destination, Collider cabinet)
        {
            if ((destination - origin).sqrMagnitude < .35f) return false;
            var count = Physics.OverlapSphereNonAlloc(origin, Radius, s_overlap, VendingPlacement.Solid, QueryTriggerInteraction.Ignore);
            if (count == s_overlap.Length) return false;
            for (var index = 0; index < count; index++)
                if (s_overlap[index] != cabinet) return false;
            var v = Velocity(origin, destination);
            var prior = origin;
            for (var sample = 1; sample <= 10; sample++)
            {
                var t = FlightTime * sample / 10f;
                var point = origin + v * t + Physics.gravity * (.5f * t * t);
                if (!SegmentClear(prior, point, cabinet)) return false;
                prior = point;
            }
            return true;
        }

        private static bool SegmentClear(Vector3 a, Vector3 b, Collider cabinet)
        {
            var delta = b - a;
            if (delta.sqrMagnitude < .00004f) return true;
            var length = delta.magnitude;
            var count = Physics.SphereCastNonAlloc(a, Radius, delta / length, s_cast, length,
                VendingPlacement.Solid, QueryTriggerInteraction.Ignore);
            if (count == s_cast.Length) return false;
            for (var i = 0; i < count; i++)
                if (s_cast[i].collider != cabinet) return false;
            return true;
        }

        internal static VendingEjection Launch(GameObject pickup, Vector3 origin, Vector3 landing,
            Collider cabinet, CapsuleCollider player, bool reduced)
        {
            pickup.transform.position = origin;
            foreach (var old in pickup.GetComponentsInChildren<Collider>(true)) old.enabled = false;
            pickup.layer = PickupLayer;
            var flight = pickup.AddComponent<VendingEjection>();
            var sphere = pickup.AddComponent<SphereCollider>();
            sphere.radius = Radius;
            flight._body = pickup.AddComponent<Rigidbody>();
            if (cabinet != null) Physics.IgnoreCollision(sphere, cabinet);
            if (player != null) Physics.IgnoreCollision(sphere, player);
            flight._body.useGravity = true;
            flight._body.interpolation = RigidbodyInterpolation.Interpolate;
            flight._body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            flight._body.linearVelocity = flight.FirstVelocity = Velocity(origin, landing);
            if (!reduced) flight._body.angularVelocity = pickup.transform.up * 2f;
            flight._remaining = FlightTime;
            flight._cabinet = cabinet;
            flight._destination = landing;
            return flight;
        }

        private void FixedUpdate()
        {
            if (Settled) return;
            _remaining -= Time.fixedDeltaTime;
            if (_remaining > 0f) return;
            var point = _body.position;
            if (SegmentClear(point, _destination, _cabinet))
            {
                Settle(_destination);
                return;
            }

            // A late obstacle may move into a previously tested pad; never
            // snap through it. Use the actual nearby support if it is clear.
            if (Physics.Raycast(point + Vector3.up * .32f, Vector3.down, out var support, 1.8f,
                    VendingPlacement.Solid, QueryTriggerInteraction.Ignore) && support.collider != _cabinet &&
                Vector3.Dot(support.normal, Vector3.up) > .85f)
            {
                var floor = support.point + Vector3.up * .52f;
                if (SegmentClear(point, floor, _cabinet))
                {
                    Settle(floor);
                    return;
                }
            }

            // Continue real collision/settling until a moving prop clears the
            // path instead of paying a second item or creating an invisible reward.
            if (_body.IsSleeping()) Settle(point);
        }

        private void Settle(Vector3 point)
        {
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _body.isKinematic = true;
            _body.position = point;
            transform.SetPositionAndRotation(point, Quaternion.identity);
            Settled = true;
        }
    }
}

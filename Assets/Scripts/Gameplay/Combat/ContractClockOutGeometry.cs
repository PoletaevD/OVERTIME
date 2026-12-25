
using UnityEngine;

namespace Overtime
{
    internal static class ContractClockOutGeometry
    {
        private const string ServiceDeck = "Return service gate / isolated deck";
        private const string ExitDeck = "Exit deck";
        private const float PickupRadius = .54f;
        private const int Solid = VendingPlacement.Solid;
        private static readonly float[] s_lateral = { -1.05f, 1.05f, -1.42f, 1.42f };
        private static readonly float[] s_depth = { 0f, .28f, -.28f, .60f, -.60f };

        internal static bool TryFind(RoomRuntime room, PlaygroundPlayer player, out Vector3 pickup)
        {
            pickup = default;
            if (room == null || player == null || room.Encounter.Gate == null) return false;
            var frame = room.transform;
            // Literal slash, not a Unity hierarchy path. Require real authored floor, not a
            // random layer-zero surface during a collapse or a route appearing on top of props.
            var hallway = DirectChild(frame, ServiceDeck);
            var deck = DirectChild(hallway, ExitDeck)?.GetComponent<BoxCollider>();
            var body = new VendingPlacement.StandingProof(player);
            if (deck == null || !deck.enabled || !deck.gameObject.activeInHierarchy || !body.Valid) return false;
            var returnCenter = frame.TransformPoint(DeadAirIngress.ExitLocal);
            var gate = room.Encounter.Gate.transform.position;
            Physics.SyncTransforms();

            foreach (var x in s_lateral)
                foreach (var z in s_depth)
                {
                    var mark = returnCenter + frame.right * x + frame.forward * z;
                    if (Vector3.Dot(gate - mark, frame.forward) < .75f ||
                        !TryFloor(frame,deck,mark,out var floor)) continue;
                    var point = floor + frame.up * .67f;
                    // Never conjure a new parcel already touching the player. A later
                    // item may use the other certified side instead.
                    if ((player.Capsule.ClosestPoint(point)-point).sqrMagnitude<.75f*.75f ||
                        Physics.CheckSphere(point, PickupRadius, Solid, QueryTriggerInteraction.Ignore)) continue;

                    // Walk from the stock return to a point within base pickup range. A player
                    // does not need an upgraded magnet, flat-ground teleport, or a gravity swap.
                    var delta = Vector3.ProjectOnPlane(floor-returnCenter,frame.up);
                    if (delta.sqrMagnitude < .04f) continue;
                    var shoulder = floor - delta.normalized * .39f;
                    if (!Path(frame,deck,body,returnCenter,shoulder,out var stand) ||
                        !Reach(frame,body,stand,point)) continue;
                    pickup = point;
                    return true;
                }
            return false;
        }

        private static Transform DirectChild(Transform parent, string exactName)
        {
            if (parent == null) return null;
            foreach (Transform child in parent)
                if (child.name == exactName) return child;
            return null;
        }

        private static bool TryFloor(Transform frame, BoxCollider deck, Vector3 sample, out Vector3 floor)
        {
            floor = default;
            // Project probes from the room's authored floor plane. A supported flat service
            // bay is required; this must not opportunistically accept adjacent cover or stairs.
            var local = frame.InverseTransformPoint(sample);
            local.y = 1.45f;
            if (!Physics.Raycast(frame.TransformPoint(local), -frame.up, out var hit, 2.08f, Solid,
                    QueryTriggerInteraction.Ignore) || hit.collider != deck || Vector3.Dot(hit.normal,frame.up) < .98f)
                return false;
            var h = frame.InverseTransformPoint(hit.point).y;
            if (Mathf.Abs(h) > .09f) return false;
            floor = hit.point;
            return true;
        }

        private static bool Path(Transform frame, BoxCollider deck, VendingPlacement.StandingProof body,
            Vector3 from, Vector3 destination, out Vector3 stand)
        {
            stand = default;
            if (!TryFloor(frame,deck,from,out var previous) || !Stand(frame.up,previous,body)) return false;
            var count = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(from,destination) / .37f),1,8);
            for (var i = 1; i <= count; i++)
            {
                if (!TryFloor(frame,deck,Vector3.Lerp(from,destination,(float)i/count),out var next) ||
                    !Stand(frame.up,next,body)) return false;
                var rise = Vector3.Dot(next-previous,frame.up);
                if (Mathf.Abs(rise) > .09f) return false;
                var movement = Vector3.ProjectOnPlane(next-previous,frame.up);
                var length = movement.magnitude;
                var high = previous + frame.up * Mathf.Max(0f,rise);
                if (length > .001f && Physics.CapsuleCast(high + frame.up * (body.Radius+.045f),
                        high + frame.up * (body.Height-body.Radius),body.Radius,movement/length,length,
                        Solid,QueryTriggerInteraction.Ignore)) return false;
                previous = next;
            }
            stand = previous;
            return true;
        }

        private static bool Stand(Vector3 up, Vector3 floor, VendingPlacement.StandingProof body) =>
            !Physics.CheckCapsule(floor + up * (body.Radius+.045f), floor + up * (body.Height-body.Radius),
                body.Radius,Solid,QueryTriggerInteraction.Ignore);

        private static bool Reach(Transform frame, VendingPlacement.StandingProof body, Vector3 stand, Vector3 pickup)
        {
            var pocket = pickup - stand;
            var planar = Vector3.ProjectOnPlane(pocket, frame.up);
            var eye = stand + frame.up * body.Eye;
            var torso = stand + frame.up * Mathf.Clamp(Vector3.Dot(pocket,frame.up),body.Radius+.045f,
                body.Height-body.Radius);
            return planar.sqrMagnitude <= .54f*.54f &&
                !Physics.Linecast(torso,pickup,Solid,QueryTriggerInteraction.Ignore) &&
                !Physics.Linecast(eye,pickup,Solid,QueryTriggerInteraction.Ignore);
        }
    }
}

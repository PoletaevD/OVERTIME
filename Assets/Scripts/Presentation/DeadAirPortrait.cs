using UnityEngine;

namespace Overtime
{
    // Geometry-only observer frame. Forward belongs to the boss, so its projected
    // right is the opposite of the viewer's right. Never feed this back into gameplay.
    internal struct DeadAirPortrait
    {
        internal const float AimDegreesPerSecond = 330f;
        internal const float RollDegreesPerSecond = 115f;
        private const float Near = .035f;
        private const float DiscontinuousSample = 18f;
        private Quaternion _frame;
        private Vector3 _lastObserver;
        private bool _ready, _slewing;

        internal bool Follow(Vector3 toEye, Vector3 viewerUp, Vector3 viewerHeading, Vector3 roomUp,
            Vector3 roomRight, float delta, out Quaternion frame)
        {
            frame = _ready ? _frame : Quaternion.identity;
            if (!TryUnit(toEye, Near, out var wanted)) return _ready;

            var step = Mathf.Clamp(delta, 0f, .08f);
            if (_ready && step <= 0f) return true;
            var toward = wanted;
            Vector3 up;
            if (_ready)
            {
                var old = _frame * Vector3.forward;
                var oldUp = _frame * Vector3.up;
                // Transport the last roll by the same shortest turn as the facing.
                // A rare exactly opposite eye sample uses the old up as its turn axis.
                var dot = Mathf.Clamp(Vector3.Dot(old, wanted), -1f, 1f);
                var axis = Vector3.Cross(old, wanted);
                var bend = Mathf.Atan2(axis.magnitude, dot) * Mathf.Rad2Deg;
                // Ordinary motion and flight already have a continuous input.
                // Don't low-pass the bearing: doing so loses the CRT during an orbit.
                // Only an actual discontinuity (e.g. abruptly restored preview) slews.
                if (Vector3.Dot(_lastObserver, wanted) < Mathf.Cos(DiscontinuousSample * Mathf.Deg2Rad))
                    _slewing = true;
                var travel = _slewing ? Mathf.Min(bend, AimDegreesPerSecond * step) : bend;
                _slewing &= bend > travel + .001f;
                var turn = Quaternion.AngleAxis(travel, axis.sqrMagnitude > 1e-10f ? axis.normalized : oldUp);
                toward = turn * old;
                up = turn * oldUp;
            }
            else
            {
                up = StableUp(toward, roomUp, roomRight);
            }

            var wantedUp = ViewerUp(toward, viewerUp, viewerHeading, up);
            up = _ready
                ? Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(up, wantedUp, toward),
                    -RollDegreesPerSecond * step, RollDegreesPerSecond * step), toward) * up
                : wantedUp;
            frame = _frame = Quaternion.LookRotation(toward, up);
            _lastObserver = wanted;
            _ready = true;
            return true;
        }

        internal static Vector3 ViewerUp(Vector3 forward, Vector3 viewerUp, Vector3 heading, Vector3 fallback)
        {
            if (!TryUnit(viewerUp, .01f, out viewerUp)) return fallback;
            var up = Vector3.ProjectOnPlane(viewerUp, forward);
            var screenRight = Vector3.ProjectOnPlane(Vector3.Cross(viewerUp, heading), forward);
            var towardUp = TryUnit(up, .14f, out var projectedUp) ? projectedUp : fallback;
            if (!TryUnit(screenRight, .09f, out var right)) return towardUp;
            // The camera lateral axis remains observable when the player's gravity
            // up goes axial. Prefer it throughout a real view of the boss; ease to
            // projected up only when that lateral projection loses information.
            var fromSide = Vector3.Cross(right, forward).normalized;
            var weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.09f, .50f, screenRight.magnitude));
            return weight >= 1f ? fromSide :
                Quaternion.AngleAxis(Vector3.SignedAngle(towardUp, fromSide, forward) * weight, forward) * towardUp;
        }

        internal static Vector3 StableUp(Vector3 forward, Vector3 roomUp, Vector3 roomRight)
        {
            if (TryUnit(Vector3.ProjectOnPlane(roomUp, forward), .1f, out var up)) return up;
            if (TryUnit(Vector3.Cross(forward, roomRight), .1f, out up)) return up;
            var side = Mathf.Abs(forward.x) < .75f ? Vector3.right : Vector3.forward;
            return Vector3.Cross(forward, side).normalized;
        }

        private static bool TryUnit(Vector3 value, float minimum, out Vector3 unit)
        {
            var squared = value.sqrMagnitude;
            if (!(squared >= minimum * minimum) || float.IsInfinity(squared))
            {
                unit = default;
                return false;
            }
            unit = value / Mathf.Sqrt(squared);
            return true;
        }
    }
}

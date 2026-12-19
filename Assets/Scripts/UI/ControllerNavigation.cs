using UnityEngine;

namespace Overtime
{
    internal struct ControllerNavigation
    {
        private bool _held;

        internal void Reset() => _held = true;

        internal Vector2Int Read(Vector2 stick)
        {
            var magnitude = stick.sqrMagnitude;
            if (magnitude < 0.33f * 0.33f)
            {
                _held = false;
                return Vector2Int.zero;
            }

            if (_held || magnitude < 0.62f * 0.62f)
            {
                return Vector2Int.zero;
            }

            _held = true;
            return Mathf.Abs(stick.y) > Mathf.Abs(stick.x)
                ? new Vector2Int(0, stick.y > 0f ? 1 : -1)
                : new Vector2Int(stick.x > 0f ? 1 : -1, 0);
        }
    }
}

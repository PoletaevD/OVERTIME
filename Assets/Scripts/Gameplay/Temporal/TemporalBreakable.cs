using System;
using UnityEngine;

namespace Overtime
{
    internal enum FractureMode : byte { Decorative, Full, Partial }
    internal enum FractureFinish : byte { Cladding, Terrazzo, Alloy, Laminate }

    // Only the receivers explicitly referenced by this preset will react. Decorative
    // presets never own renderers or collision state, so they cannot cut a traversal path.
    [DisallowMultipleComponent]
    [AddComponentMenu("OVERTIME/Environment/Temporal Breakable")]
    internal sealed class TemporalBreakable : MonoBehaviour
    {
        [Serializable]
        internal sealed class Part
        {
            [Tooltip("Local colliders to receive impacts and disable at zero integrity.")]
            [SerializeField] internal Collider[] Receivers = Array.Empty<Collider>();
            [Tooltip("Local renderers disabled alongside the selected colliders.")]
            [SerializeField] internal Renderer[] Visuals = Array.Empty<Renderer>();
            [Min(1f)] [SerializeField] internal float Integrity = 26f;
        }

        [SerializeField] private FractureMode _mode = FractureMode.Decorative;
        [SerializeField] private FractureFinish _finish = FractureFinish.Cladding;
        [Tooltip("Only Decorative. These surfaces remain permanently solid.")]
        [SerializeField] private Collider[] _decorativeReceivers = Array.Empty<Collider>();
        [Tooltip("Required for Full/Partial. Never authorize a route, door, floor, or structural shell.")]
        [SerializeField] private bool _optionalProp;
        [Tooltip("Full uses one part. Partial uses separately authored collider/renderer sets.")]
        [SerializeField] private Part[] _parts = Array.Empty<Part>();

        internal FractureMode Mode => _mode;
        internal FractureFinish Finish => _finish;
        internal Collider[] DecorativeReceivers => _decorativeReceivers;
        internal bool OptionalProp => _optionalProp;
        internal Part[] Parts => _parts;

        internal void ConfigureDecorative(FractureFinish finish, params Collider[] receivers)
        {
            _mode=FractureMode.Decorative;
            _finish=finish;
            _decorativeReceivers=receivers;
            _parts=Array.Empty<Part>();
            _optionalProp=false;
        }

        internal void ConfigureOptionalProp(FractureMode mode,FractureFinish finish,params Part[] parts)
        {
            if (mode == FractureMode.Decorative) throw new ArgumentOutOfRangeException(nameof(mode));
            _mode=mode;
            _finish=finish;
            _parts=parts;
            _decorativeReceivers=Array.Empty<Collider>();
            _optionalProp=true;
        }

        private void Reset()
        {
            // Adding the default preset to a wall gives chips, never holes.
            _decorativeReceivers=GetComponentsInChildren<Collider>();
        }
    }
}

using UnityEngine;

namespace Overtime
{
    [DisallowMultipleComponent]
    internal sealed class ExecutorGravityEnvelope : MonoBehaviour
    {
        internal bool IsAdjacentFacet(Vector3 up, Vector3 normal)
        {
            var agreement = Vector3.Dot(up, normal);
            return agreement > .86f && agreement < .994f;
        }
    }
}


using UnityEngine;

namespace Overtime
{
    internal sealed class MeridianGeometryOwner : MonoBehaviour
    {
        internal Mesh Mesh;

        private void OnDestroy()
        {
            if (Mesh != null) Destroy(Mesh);
        }
    }
}

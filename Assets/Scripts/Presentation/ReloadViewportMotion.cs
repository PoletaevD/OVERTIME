using UnityEngine;

namespace Overtime
{
    // Only the first-person mesh moves. This service is fed by the weapon's
    // existing normalized clock and never owns ammo, audio, input, or physics.
    internal sealed class ReloadViewportMotion
    {
        private Transform _assembly;
        private Transform _offsetPart;
        private Vector3 _authoredLocal;
        private Renderer[] _surfaces;

        internal void Restore()
        {
            if (_offsetPart != null) _offsetPart.localPosition = _authoredLocal;
            _offsetPart = null;
        }

        internal void Apply(Camera camera, Transform assembly, float weight)
        {
            Restore();
            if (camera == null || assembly == null || weight <= .0001f) return;
            if (_assembly != assembly)
            {
                _assembly = assembly;
                _surfaces = assembly.GetComponentsInChildren<Renderer>(true);
            }

            var correction = RequiredDrop(camera, _surfaces);
            if (correction >= 0f) return;
            _offsetPart = assembly;
            _authoredLocal = assembly.localPosition;
            // Keep the accepted departure curve whenever its actual mesh
            // already clears the image. Never shrink or disable the asset.
            assembly.position += camera.transform.up * (correction * weight);
        }

        private static float RequiredDrop(Camera camera, Renderer[] surfaces)
        {
            const float edge = -.043f;
            var view = camera.transform;
            // The camera is normally perspective; sampling near and one world
            // unit farther also respects an authored lens shift/orthographic rig.
            var origin = camera.nearClipPlane;
            var yNear = view.InverseTransformPoint(camera.ViewportToWorldPoint(new Vector3(.5f, edge, origin))).y;
            var yFar = view.InverseTransformPoint(camera.ViewportToWorldPoint(new Vector3(.5f, edge, origin + 1f))).y;
            var slope = yFar - yNear;
            var correction = 0f;
            foreach (var renderer in surfaces)
            {
                if (renderer == null || !renderer.enabled || renderer.forceRenderingOff ||
                    !renderer.gameObject.activeInHierarchy ||
                    renderer is not (MeshRenderer or SkinnedMeshRenderer)) continue;
                var m = camera.worldToCameraMatrix * renderer.localToWorldMatrix;
                var box = renderer.localBounds;
                for (var corner = 0; corner < 8; ++corner)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f,
                        (corner & 4) == 0 ? -1f : 1f);
                    var point = m.MultiplyPoint3x4(box.center + Vector3.Scale(sign, box.extents));
                    // Unity's camera-space Z is negative forward. Conservatively
                    // include any corner crossing the near plane, not just pivots.
                    var depth = Mathf.Max(origin, -point.z);
                    correction = Mathf.Min(correction, yNear + (depth - origin) * slope - point.y);
                }
            }
            return correction;
        }

        internal static float Weight(WeaponId id, bool beat, float t)
        {
            var a = Timing(id, beat);
            return Envelope(t, a.Leave, a.Out, a.Return, a.Seat);
        }

        internal static (float Leave, float Out, float Return, float Seat) Timing(WeaponId id, bool beat)
        {
            if (beat) return (.26f, .454f, .58f, .80f);
            return id switch
            {
                WeaponId.Directive => (.26f, .45f, .56f, .77f),
                WeaponId.Termination => (.24f, .42f, .58f, .82f),
                WeaponId.Deadline => (.30f, .48f, .56f, .73f),
                WeaponId.SeveranceMkII => (.245f, .414f, .615f, .818f),
                _ => (.27f, .46f, .59f, .81f)
            };
        }

        private static float Envelope(float t, float leave, float outAt, float returnAt, float seat) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(leave, outAt, t)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(returnAt, seat, t)));
    }
}


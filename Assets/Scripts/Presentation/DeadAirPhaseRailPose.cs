using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    // Procedural playback of the approved Phase Rail reference. The static FBX
    // provides the poses/endpoints; reload progress owns the animation time scale.
    internal sealed class DeadAirPhaseRailPose : MonoBehaviour
    {
        private Transform _mag, _bolt, _latch, _reelA, _reelB;
        private Vector3 _magRest, _magOut, _boltRest, _boltOut, _latchAxis;
        private Quaternion _rootRest, _magRotation, _latchRest, _reelARest, _reelBRest;
        private Renderer[] _charge, _magLight;
        private Vector3 _gripPoint;
        private bool _canAnchorGrip, _hasAngledDisplay;
        private MaterialPropertyBlock _ink;
        private int _emission;

        internal Transform ReloadCassette => _mag;
        internal bool HasCassette => _mag != null && _magOut.sqrMagnitude > .0001f;
        internal bool HasCarrier => _bolt != null && _boltOut.sqrMagnitude > .00001f;

        internal static DeadAirPhaseRailPose Bind(GameObject model)
        {
            var display = model.AddComponent<DeadAirPhaseRailPose>();
            display.BindAnchors(model.transform);
            return display;
        }

        private void BindAnchors(Transform model)
        {
            _ink = new MaterialPropertyBlock();
            _emission = Shader.PropertyToID("_EmissionColor");
            _rootRest = model.localRotation;
            var parts = Index(model);
            _mag = Find(parts, "MagPivot");
            var outAnchor = Find(parts, "CassetteOutAnchor");
            if (_mag != null && outAnchor != null)
            {
                _magRest = _mag.localPosition;
                _magRotation = _mag.localRotation;
                _magOut = _mag.parent.InverseTransformPoint(outAnchor.position) - _magRest;
            }
            else _mag = null;

            _bolt = Find(parts, "BoltCarrier");
            var travel = Find(parts, "BoltTravelAnchor");
            if (_bolt != null && travel != null)
            {
                _boltRest = _bolt.localPosition;
                _boltOut = _bolt.parent.InverseTransformPoint(travel.position) - _boltRest;
            }
            else _bolt = null;

            _latch = Find(parts, "LatchPivot");
            var grip = Find(parts, "GripAnchor");
            var muzzle = Find(parts, "Muzzle");
            // Anchor-based mounting is only for the cassette rig. With older art,
            // keep the existing origin mount intact rather than shifting its silhouette.
            if (HasCassette && grip != null && muzzle != null)
            {
                var screenFace = Find(parts, "ScreenFaceAnchor");
                var screenNormal = Find(parts, "ScreenNormalAnchor");
                _hasAngledDisplay = screenFace != null && screenNormal != null
                    && (screenFace.position - screenNormal.position).sqrMagnitude > .0001f;
                if (_hasAngledDisplay)
                    RestoreLeftCrtParity(model, grip, muzzle, screenFace, screenNormal,
                        Find(parts, "ViewmodelLeftAnchor"));
                _gripPoint = Vector3.Scale(model.InverseTransformPoint(grip.position), model.localScale);
                _canAnchorGrip = true;
            }
            if (_latch != null)
            {
                _latchRest = _latch.localRotation;
                var frame = _latch.parent;
                var forward = grip != null && muzzle != null
                    ? frame.InverseTransformPoint(muzzle.position) - frame.InverseTransformPoint(grip.position)
                    : frame.InverseTransformDirection(model.forward);
                var hinge = Find(parts, "LatchOpenAnchor");
                var departure = hinge == null ? -frame.InverseTransformDirection(model.up)
                    : frame.InverseTransformPoint(hinge.position) - _latch.localPosition;
                var axis = Vector3.Cross(forward, departure);
                _latchAxis = axis.sqrMagnitude > .00001f ? axis.normalized : Vector3.right;
            }

            _reelA = Find(parts, "Cassette_Reel_A");
            _reelB = Find(parts, "Cassette_Reel_B");
            if (_reelA != null) _reelARest = _reelA.localRotation;
            if (_reelB != null) _reelBRest = _reelB.localRotation;
            _charge = Gather(parts, "ChargeGuide_L", "ChargeGuide_R", "ChargeGuide_Top", "ChargeCorner_L", "ChargeCorner_R");
            _magLight = Gather(parts, "Mag_Active");
        }

        private static void RestoreLeftCrtParity(Transform model, Transform grip, Transform muzzle,
            Transform face, Transform normal, Transform authoredLeft)
        {
            // The authored R02 single CRT faces left/rear/up relative to the
            // forward bore. With this FBX's imported parity, correcting yaw
            // alone puts both its actual glass and outward marker on the far
            // right. Reflect only the visual rig's lateral axis before binding
            // the grip, never the player camera, aim ray or world hit tests.
            var mount = model.parent;
            if (mount == null) return;
            var gripPoint = mount.InverseTransformPoint(grip.position);
            var shot = (mount.InverseTransformPoint(muzzle.position) - gripPoint).normalized;
            var glass = mount.InverseTransformPoint(face.position);
            var outward = (mount.InverseTransformPoint(normal.position) - glass).normalized;
            if (shot.z < .90f || outward.z > -.18f || outward.y < .045f)
                return;
            if (authoredLeft != null)
            {
                // Inset displays can face straight back/up. Their normal no
                // longer establishes lateral chirality, so use the explicit
                // source-side marker near the grip instead of the new glass.
                var delta = mount.InverseTransformPoint(authoredLeft.position) - gripPoint;
                if (delta.x < .018f || Mathf.Abs(delta.y) > .012f || Mathf.Abs(delta.z) > .012f) return;
            }
            else if (glass.x - gripPoint.x < .018f || outward.x < .55f)
                return;
            // A lateral reflection is safe only when the FBX root already
            // has the mount's lateral axis (either sign): don't change pitch
            // or mirror the barrel axis to fix unrelated art.
            if (Mathf.Abs((model.localRotation * Vector3.right).x) < .99f) return;
            var scale = model.localScale;
            scale.x = -scale.x;
            model.localScale = scale;
        }

        internal void Present(in DeadAirCassetteFrame cassette, in DeadAirCueFrame cue, bool reduced)
        {
            var service = cassette.Active && cassette.Reloading;
            // The authored keyframes are fractions of the exchange. A one-second
            // transport must stretch the whole movement, not seat it at half time.
            var t = service ? Mathf.Clamp01(cassette.ReloadProgress) : 0f;
            var latch = service ? Ramp(t, 0f, .172f) * (1f - Ramp(t, .606f, .96f)) : 0f;
            var peek = service ? Ramp(t, .224f, .474f) * (1f - Ramp(t, .474f, .834f)) : 0f;
            var settle = service ? Ramp(t, .704f, .854f) * (1f - Ramp(t, .854f, 1f)) : 0f;
            var kick = cassette.Active ? (1f - cassette.ShotProgress) * (1f - cassette.ShotProgress) : 0f;
            var cant = service && !reduced && HasCassette ? Ramp(t, 0f, .27f) * (1f - Ramp(t, .656f, 1f)) : 0f;

            // Cant only the viewmodel during exchange; input angles and cached ray
            // stay owned by the existing camera. Restore the exact rig bind pose.
            transform.localRotation = Quaternion.Euler(4f * cant, -3f * cant, -13f * cant) * _rootRest;
            if (_mag != null)
            {
                _mag.localPosition = _magRest + _magOut * peek;
                _mag.localRotation = Quaternion.Euler(5.5f * peek, 0f, 9.0f * peek) * _magRotation;
            }
            if (_bolt != null) _bolt.localPosition = _boltRest + _boltOut * Mathf.Max(settle, kick * .55f);
            if (_latch != null) _latch.localRotation = Quaternion.AngleAxis(28f * latch, _latchAxis) * _latchRest;
            // Reels snap only when reset to the old, fully seated cassette; motion on
            // either side is a smooth neutral-return cycle and never a recoil camera effect.
            var transfer = service ? Mathf.Sin(Mathf.PI * t) : 0f;
            if (_reelA != null) _reelA.localRotation = _reelARest * Quaternion.Euler(39f * transfer, 0f, 0f);
            if (_reelB != null) _reelB.localRotation = _reelBRest * Quaternion.Euler(-33f * transfer, 0f, 0f);

            var charge = cue.HasGuide ? Mathf.SmoothStep(0f, 1f, 2.8f * cue.Convergence) : 0f;
            var violet = new Color(.42f, .13f, .82f);
            var rhythm = cue.Silent ? new Color(.70f, .36f, .79f) : violet;
            Glow(_charge, rhythm * (.48f + charge * .58f + .3f * kick));
            var level = cassette.Active ? (float)cassette.Pulses / DeadAirCassette.Capacity : 0f;
            Glow(_magLight, new Color(.24f, .62f, .66f) * (service ? .29f + settle * .3f : .27f + level * .64f));
        }

        internal void PlaceViewmodel(float aim, float easedAim)
        {
            // R02's lens is aft of the hand. Position that hand higher and
            // forward enough to see the CRT at 64 degrees through the active
            // Weapon Camera, without any aim/camera changes. The ADS term
            // complements (does not replace) the stock movement-pivot move.
            var grip = _hasAngledDisplay
                ? Vector3.Lerp(new Vector3(-.06f, .08f, .05f), new Vector3(.16f, -.07f, .095f), easedAim)
                : new Vector3(.012f + .038f * aim, -.018f - .016f * aim, -.025f + .01f * aim);
            PlaceGrip(grip);
        }

        internal void PlaceGrip(Vector3 gripInMount)
        {
            // Derive the offset after applying the service cant. The primary hand
            // socket doesn't orbit the FBX origin and the forward cassette is free
            // to move down independently. Never drive the camera or aim ray here.
            transform.localPosition = _canAnchorGrip
                ? gripInMount - transform.localRotation * _gripPoint
                : gripInMount;
        }

        private void Glow(Renderer[] renderers, Color color)
        {
            if (renderers == null || renderers.Length == 0) return;
            foreach (var renderer in renderers)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(_ink);
                _ink.SetColor(_emission, color);
                renderer.SetPropertyBlock(_ink);
            }
        }

        private static float Ramp(float t, float a, float b)
            => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        private static Dictionary<string, Transform> Index(Transform root)
        {
            var parts = new Dictionary<string, Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (!parts.ContainsKey(t.name)) parts.Add(t.name, t);
            return parts;
        }

        private static Transform Find(Dictionary<string, Transform> parts, string name)
            => parts.TryGetValue(name, out var item) ? item : null;

        private static Renderer[] Gather(Dictionary<string, Transform> parts, params string[] labels)
        {
            var renderers = new HashSet<Renderer>();
            foreach (var label in labels)
                if (parts.TryGetValue(label, out var node))
                    foreach (var draw in node.GetComponentsInChildren<Renderer>(true)) renderers.Add(draw);
            var result = new Renderer[renderers.Count];
            renderers.CopyTo(result);
            return result;
        }
    }
}


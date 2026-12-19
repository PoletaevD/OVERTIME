using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One near-camera composition for the R02 virtual prop. No input, camera,
    // physics, regular optics or shot direction changes. The stock Vane mesh is reused.
    internal sealed class DeadAirR02Reflex : MonoBehaviour
    {
        internal const string OpticResource = "Vane";
        internal const string DotResource = "DeadAir/R02 Vane Dot";
        internal const float MinimumCrtDepth = .176f;
        internal const float MinimumAdsDepth = .365f;
        private static readonly Vector3 s_hipTuck = new(-.046f,-.026f,-.133f);
        private static readonly Vector3 s_vaneScale = new(.51f,.44f,.68f);
        private static readonly int s_opacity = Shader.PropertyToID("_DotStrength");
        private Transform _grip, _crt, _optic, _lens;
        private Transform[] _crtEdges;
        private MeshRenderer _dot;
        private Material _light;
        private MaterialPropertyBlock _ink;

        internal bool DotVisible => _dot != null && _dot.enabled;
        internal Vector3 DotPosition => _dot.transform.position;
        internal Vector3 LensPosition => _lens.position;
        internal Transform OpticRoot => _optic;

        internal static DeadAirR02Reflex Bind(GameObject model)
        {
            // Profile binding makes this safe with older V7/V6 assets and all ARC
            // guns: only the R02 fore rail and rear CRT have the full anchor set.
            if (model == null || Find(model.transform,"Primary_Rear_Grip_Loop") == null ||
                Find(model.transform,"ScreenNormalAnchor") == null ||
                Find(model.transform,"BeatScreen") == null) return null;
            var root = model.transform;
            var grip = Find(root,"GripAnchor");
            var crt = Find(root,"ScreenFaceAnchor");
            var socket = Find(root,"ADSAnchor");
            var contact = Find(root,"Muzzle");
            var secondary = Find(root,"Muzzle_Secondary");
            var ahead = Find(root,"GunFrontAnchor");
            var shader = Resources.Load<Shader>(DotResource);
            if (grip == null || crt == null || socket == null || contact == null || secondary == null || ahead == null ||
                shader == null || !shader.isSupported) return null;

            // Both axes come from the actual imported graphics, after R02's
            // left-CRT parity correction, including when its X scale is reflected.
            var forward = (ahead.position - contact.position).normalized;
            var up = Vector3.ProjectOnPlane(contact.position - secondary.position,forward).normalized;
            if (forward.sqrMagnitude < .5f || up.sqrMagnitude < .5f) return null;
            var right = Vector3.Cross(up,forward);
            var anchor = socket.position - right * Vector3.Dot(socket.position - grip.position,right)
                + forward * .046f + up * .0225f;
            var rig = model.AddComponent<DeadAirR02Reflex>();
            rig._grip = grip;
            rig._crt = crt;
            var edgeA = Find(root,"ScreenLeftAnchor");
            var edgeB = Find(root,"ScreenRightAnchor");
            if (edgeA != null && edgeB != null)
                rig._crtEdges = new[] { crt, edgeA, edgeB, Find(root,"ScreenTopAnchor"), Find(root,"ScreenBottomAnchor") };
            rig.Install(anchor,Quaternion.LookRotation(forward,up),shader);
            return rig;
        }

        private void Install(Vector3 point, Quaternion rotation, Shader shader)
        {
            _ink = new MaterialPropertyBlock();
            _optic = FieldMesh.Child(transform,"DEAD AIR / stock Vane collimator");
            _optic.SetPositionAndRotation(point,rotation);
            _optic.localScale = s_vaneScale;
            ArcFieldArt.Tint(_ink,WeaponId.Compliance,WeaponPayload.None);
            float film = .0115f;
            foreach (var piece in FieldMesh.Read(OpticResource))
            {
                FieldMesh.Draw(_optic,piece,_ink);
                if (piece.Kind == FieldMesh.Role.Glass) film = piece.Shape.bounds.center.z;
            }

            // Original film mesh, no closed optic hood. No ArcSightMark HUD ring
            // or Vane brackets are duplicated: only this one lit mark on the film.
            _lens = FieldMesh.Child(_optic,"R02 optical center");
            _lens.localPosition = new Vector3(0f,0f,film);
            var pointLight = FieldMesh.Child(transform,"R02 Vane single dot");
            pointLight.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            _dot = pointLight.gameObject.AddComponent<MeshRenderer>();
            _light = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "DEAD AIR / mint sight ink" };
            _dot.sharedMaterial = _light;
            _dot.shadowCastingMode = ShadowCastingMode.Off;
            _dot.receiveShadows = false;
            _dot.lightProbeUsage = LightProbeUsage.Off;
            _dot.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _dot.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _dot.localBounds = new Bounds(Vector3.zero,Vector3.one);
            _dot.enabled = false;
        }

        // Call after the original R02 bind/grip/service pose and recoil have been
        // sampled. Those clocks stay in charge. Only the rendered model is tucked
        // or aligned. The passed viewport was projected from the real gameplay ray.
        internal void Present(Camera eye, Vector2 viewport, float weight, bool serviceOrHidden, bool servicing = false)
        {
            _dot.enabled = false;
            if (eye == null) return;
            weight = Mathf.Clamp01(weight);
            var cameraFrame = eye.transform;
            var hand = _grip.position;

            // Tiny hip tilt around the actual grip lets the near CRT face lift,
            // while the hand/stock leave the lower right instead of floating out.
            var hip = 1f - weight;
            transform.rotation = Quaternion.AngleAxis(6.7f * hip,cameraFrame.right) * transform.rotation;
            transform.position += hand - _grip.position;
            var tuck = s_hipTuck * hip;
            var crtDepth = cameraFrame.InverseTransformPoint(_crt.position).z;
            tuck.z = Mathf.Max(tuck.z, (MinimumCrtDepth - crtDepth) * hip);
            transform.position += cameraFrame.TransformVector(tuck);
            if (_crtEdges != null && hip > .001f)
                transform.position += cameraFrame.TransformVector(HipFramingAdjustment(eye,_crtEdges) * hip);

            if (weight <= .001f) return;
            // Put the actual rail direction onto the sight line; translating a
            // side-on weapon to center would still not be a true ADS composition.
            var aim = eye.ViewportPointToRay(viewport).direction;
            var aligned = Quaternion.LookRotation(aim,cameraFrame.up);
            var rail = Quaternion.LookRotation(_optic.forward,_optic.up);
            var attitude = Quaternion.Slerp(Quaternion.identity,aligned * Quaternion.Inverse(rail),
                servicing ? weight*.67f : weight);
            hand = _grip.position;
            transform.rotation = attitude * transform.rotation;
            transform.position += hand - _grip.position;
            // Depth is determined only by the optic/near clip in ADS. The rear
            // CRT must not move the gun off-axis or keep it out at arm's length.
            var settledDepth = AdsDepth(eye.nearClipPlane);
            var aimLine = eye.ViewportToWorldPoint(new Vector3(viewport.x,viewport.y,settledDepth));
            transform.position += (aimLine - _lens.position) * weight;

            if (serviceOrHidden || weight < .76f) return;
            var film = eye.WorldToViewportPoint(_lens.position);
            if (film.z <= eye.nearClipPlane || (new Vector2(film.x,film.y) - viewport).sqrMagnitude > .00003f)
                return; // the light remains inside the clear lens aperture.
            _dot.transform.position = eye.ViewportToWorldPoint(new Vector3(viewport.x,viewport.y,film.z -.0007f));
            var opacity = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.80f,.99f,weight));
            _ink.Clear();
            _ink.SetFloat(s_opacity,opacity);
            _dot.SetPropertyBlock(_ink);
            _dot.enabled = opacity > .015f;
        }

        // R03 rear glass is authored substantially farther aft than R02's old
        // side CRT. Fit the actual panel edges in hip only, and move the model
        // only as far as necessary; no change to camera, optic, or housing.
        internal static Vector3 HipFramingAdjustment(Camera eye, Transform[] glass)
        {
            var frame = eye.transform;
            var depth = 0f;
            foreach (var mark in glass)
                if (mark != null)
                    depth = Mathf.Max(depth,Mathf.Max(MinimumCrtDepth,eye.nearClipPlane*2.35f) -
                        frame.InverseTransformPoint(mark.position).z);
            var minX = float.NegativeInfinity;
            var maxX = float.PositiveInfinity;
            var minY = float.NegativeInfinity;
            var maxY = float.PositiveInfinity;
            foreach (var mark in glass)
            {
                if (mark == null) continue;
                var point = frame.InverseTransformPoint(mark.position);
                var z = point.z + depth;
                var lower = frame.InverseTransformPoint(eye.ViewportToWorldPoint(new Vector3(.11f,.104f,z)));
                var upper = frame.InverseTransformPoint(eye.ViewportToWorldPoint(new Vector3(.955f,.79f,z)));
                minX = Mathf.Max(minX,lower.x - point.x);
                maxX = Mathf.Min(maxX,upper.x - point.x);
                minY = Mathf.Max(minY,lower.y - point.y);
                maxY = Mathf.Min(maxY,upper.y - point.y);
            }
            return new Vector3(NearestZero(minX,maxX),NearestZero(minY,maxY),depth);
        }

        private static float NearestZero(float min, float max) => min <= max ? Mathf.Clamp(0f,min,max) : .5f*(min+max);

        internal static float AdsDepth(float cameraNear)
            => Mathf.Max(MinimumAdsDepth, cameraNear * 5.5f);

        private static Transform Find(Transform parent,string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                var hit = Find(child,name);
                if (hit != null) return hit;
            }
            return null;
        }

        private void OnDestroy()
        {
            if (_light == null) return;
            if (Application.isPlaying) Destroy(_light);
            else DestroyImmediate(_light);
        }
    }
}

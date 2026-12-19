using UnityEngine;

namespace Overtime
{
    internal sealed class WeaponViewmodel : MonoBehaviour
    {
        private const float SlideOpenDuration = 0.035f;
        private const float SlideHoldDuration = 0.05f;
        private const float SlideCloseDuration = 0.125f;
        private const float SlideCloseStart = SlideOpenDuration + SlideHoldDuration;
        private const float SlideCycleDuration = SlideCloseStart + SlideCloseDuration;
        private const float ShotAnimationDuration = 0.10f;

        internal static readonly Color DefaultBoostEmission = new(2.9f, 0.88f, 0.24f);

        [SerializeField] private Transform _module;
        [SerializeField] private Transform _flash;
        [SerializeField] private Transform _slide;
        [SerializeField] private Renderer[] _chargeRails;
        [SerializeField] private Vector3 _moduleTravel = new(0.014f, -0.14f, -0.043f);
        [SerializeField] private Vector3 _slideTravel = new(0f, 0f, -0.046f);
        [SerializeField, ColorUsage(false, true)] private Color _boostEmission = DefaultBoostEmission;
        [SerializeField] private GameObject _animationRoot;
        [SerializeField] private AnimationClip _shotAnimation;
        [SerializeField] private AnimationClip _reloadAnimation;
        [SerializeField] private Material _attachmentMaterial;

        private Vector3 _moduleRest;
        private Vector3 _slideRest;
        private float _slideCycleTime = SlideCycleDuration;
        private float _slideCycleStart;
        private float _slideProgress;
        private float _shotAnimationTime = ShotAnimationDuration;
        private bool _reloadPose;
        private Renderer _moduleRenderer;
        private Bounds? _reloadBodyBounds;
        private Bounds? _reloadModuleBounds;
        private Renderer[] _renderers;
        private bool[] _rendererStates;
        private bool _scoped;
        internal Transform AimSocket { get; private set; }
        internal Transform FrontSight { get; private set; }
        internal Transform OpticSocket { get; private set; }
        internal float AimRelief { get; private set; }
        internal float OpticRelief { get; private set; }

        internal void BindImported(Transform muzzle, Transform rear, Transform front, Transform optic, float relief, float opticRelief, Material finish)
        {
            _flash = muzzle;
            AimSocket = rear;
            FrontSight = front;
            OpticSocket = optic;
            AimRelief = relief;
            OpticRelief = opticRelief;
            _attachmentMaterial = finish;
        }

        internal void BindField(Transform cell, Transform shutter, Transform emission, Material finish, WeaponId id)
        {
            _module = cell;
            _slide = shutter;
            _flash = emission;
            _attachmentMaterial = finish;
            _moduleRest = cell.localPosition;
            _slideRest = shutter.localPosition;
            _moduleTravel = id switch
            {
                WeaponId.ChainOfCommand => new Vector3(-0.12f, -0.05f, 0.026f),
                WeaponId.Restructuring => new Vector3(-0.038f, -0.18f, -0.04f),
                WeaponId.Overtime => new Vector3(-0.094f, -0.111f, 0.012f),
                _ => new Vector3(-0.023f, -0.15f, -0.026f)
            };
            _slideTravel = id switch
            {
                WeaponId.Micromanagement => new Vector3(0f, 0.004f, -0.029f),
                WeaponId.Restructuring => new Vector3(0f, -0.006f, 0.045f),
                WeaponId.Overtime => new Vector3(0f, 0.016f, 0.07f),
                _ => new Vector3(0f, 0.009f, -0.042f)
            };
        }

        private void Awake()
        {
            if (_module != null)
            {
                _moduleRest = _module.localPosition;
            }

            if (_slide != null)
            {
                _slideRest = _slide.localPosition;
            }
        }

        internal void PresentReload(bool reloading, float progress, float moduleMotion)
        {
            if (HasReloadAnimation)
            {
                if (reloading && _shotAnimationTime < ShotAnimationDuration)
                {
                    return;
                }

                if (reloading || _reloadPose)
                {
                    _reloadAnimation.SampleAnimation(_animationRoot, _reloadAnimation.length * Mathf.Clamp01(progress));
                }

                _reloadPose = reloading;
                return;
            }

            if (_module != null)
            {
                _module.localPosition = _moduleRest + InParentSpace(_module, _moduleTravel * moduleMotion);
            }
        }

        internal void PresentModuleOffscreen(Camera camera, float travel)
        {
            if (!_reloadPose || _module == null || camera == null || travel <= 0f)
            {
                return;
            }

            _moduleRenderer ??= _module.GetComponentInChildren<Renderer>();
            if (_moduleRenderer == null)
            {
                return;
            }

            var bounds = _moduleRenderer.bounds;
            var radius = bounds.extents.magnitude;
            var view = camera.transform;
            var viewport = camera.WorldToViewportPoint(bounds.center);
            // The farthest part of the cell has the lowest bottom edge in perspective.
            var depth = Mathf.Max(viewport.z + radius, camera.nearClipPlane);
            var bottom = camera.ViewportToWorldPoint(new Vector3(0.5f, -0.04f, depth));
            var drop = Mathf.Min(0f, Vector3.Dot(bottom - bounds.center, view.up) - radius);
            _module.position += (view.up * drop - view.right * 0.085f) * travel;
        }

        internal void FrameReloadExchange(Camera camera, Transform pivot, float weight, float exchange)
        {
            if (camera == null || _module == null)
            {
                return;
            }

            var view = camera.transform;
            var body = _reloadBodyBounds ??= RenderBounds(transform, _module);
            var bounds = TransformBounds(body, view.worldToLocalMatrix * transform.localToWorldMatrix);
            var lower = view.InverseTransformPoint(camera.ViewportToWorldPoint(new Vector3(0.07f, 0.10f, 1f)));
            var upper = view.InverseTransformPoint(camera.ViewportToWorldPoint(new Vector3(0.93f, 0.94f, 1f)));
            var near = camera.nearClipPlane + 0.02f;
            if (!camera.orthographic)
            {
                var opening = upper - lower;
                near = Mathf.Max(near, Mathf.Max(bounds.size.x / opening.x, bounds.size.y / opening.y));
            }

            var depth = Mathf.Max(bounds.min.z, near);
            var scale = camera.orthographic ? 1f : depth;
            var offset = new Vector3(
                FrameOffset(bounds.min.x, bounds.max.x, lower.x * scale, upper.x * scale),
                FrameOffset(bounds.min.y, bounds.max.y, lower.y * scale, upper.y * scale),
                depth - bounds.min.z);
            pivot.position += view.TransformVector(offset) * weight;

            if (exchange > 0f)
            {
                var module = _reloadModuleBounds ??= RenderBounds(_module, null);
                var cell = TransformBounds(module, view.worldToLocalMatrix * _module.localToWorldMatrix);
                var bottom = camera.ViewportToWorldPoint(new Vector3(0.5f, -0.04f, Mathf.Max(cell.max.z, near)));
                var drop = Mathf.Min(0f, view.InverseTransformPoint(bottom).y - cell.max.y);
                _module.position += view.up * (drop * exchange);
            }
        }

        private static float FrameOffset(float min, float max, float lower, float upper)
        {
            var from = lower - min;
            var to = upper - max;
            return from <= to ? Mathf.Clamp(0f, from, to) : (from + to) * 0.5f;
        }

        private static Bounds RenderBounds(Transform root, Transform excluded)
        {
            var bounds = new Bounds();
            var found = false;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (excluded != null && renderer.transform.IsChildOf(excluded))
                {
                    continue;
                }

                var part = TransformBounds(renderer.localBounds, root.worldToLocalMatrix * renderer.localToWorldMatrix);
                if (found)
                {
                    bounds.Encapsulate(part);
                }
                else
                {
                    bounds = part;
                    found = true;
                }
            }

            return bounds;
        }

        private static Bounds TransformBounds(Bounds bounds, Matrix4x4 matrix)
        {
            var center = matrix.MultiplyPoint3x4(bounds.center);
            var x = matrix.MultiplyVector(Vector3.right * bounds.extents.x);
            var y = matrix.MultiplyVector(Vector3.up * bounds.extents.y);
            var z = matrix.MultiplyVector(Vector3.forward * bounds.extents.z);
            var size = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)) * 2f;
            return new Bounds(center, size);
        }

        internal void CycleSlide()
        {
            if (_shotAnimation != null)
            {
                _shotAnimationTime = 0f;
                return;
            }

            _slideCycleStart = _slideProgress;
            _slideCycleTime = 0f;
        }

        internal void AdvanceSlide(float deltaTime)
        {
            if (_shotAnimation != null)
            {
                if (!_reloadPose && _shotAnimationTime < ShotAnimationDuration)
                {
                    _shotAnimationTime = Mathf.Min(_shotAnimationTime + deltaTime, ShotAnimationDuration);
                    _shotAnimation.SampleAnimation(_animationRoot, _shotAnimation.length * (_shotAnimationTime / ShotAnimationDuration));
                }

                return;
            }

            if (_slide == null || _slideCycleTime >= SlideCycleDuration)
            {
                return;
            }

            // Keep at least one frame at full travel when a frame runs long.
            _slideCycleTime += Mathf.Min(deltaTime, SlideHoldDuration);
            _slideProgress = _slideCycleTime < SlideOpenDuration
                ? Mathf.SmoothStep(_slideCycleStart, 1f, _slideCycleTime / SlideOpenDuration)
                : Mathf.SmoothStep(1f, 0f, (_slideCycleTime - SlideCloseStart) / SlideCloseDuration);
            _slide.localPosition = _slideRest + InParentSpace(_slide, _slideTravel * _slideProgress);
        }

        internal void PresentActionCycle(float progress)
        {
            if (_slide == null)
            {
                return;
            }

            var travel = progress < 0.47f
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.47f, progress))
                : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.54f, CombatWeapon.ActionCycleLatch, progress));
            _slide.localPosition = _slideRest + InParentSpace(_slide, _slideTravel * travel);
        }

        internal void ResetSlide()
        {
            if (_shotAnimation != null && _shotAnimationTime < ShotAnimationDuration)
            {
                _shotAnimation.SampleAnimation(_animationRoot, 0f);
                _shotAnimationTime = ShotAnimationDuration;
            }

            if (_reloadPose)
            {
                _reloadAnimation.SampleAnimation(_animationRoot, 0f);
                _reloadPose = false;
            }

            _slideCycleTime = SlideCycleDuration;
            _slideProgress = 0f;
            if (_slide != null)
            {
                _slide.localPosition = _slideRest;
            }
        }

        private Vector3 InParentSpace(Transform part, Vector3 offset) =>
            part.parent.InverseTransformVector(transform.TransformVector(offset));

        internal void SetScopeView(bool scoped)
        {
            if (_scoped == scoped)
            {
                return;
            }

            _scoped = scoped;
            if (_renderers == null)
            {
                _renderers = GetComponentsInChildren<Renderer>(true);
                _rendererStates = new bool[_renderers.Length];
            }

            for (var index = 0; index < _renderers.Length; index++)
            {
                var renderer = _renderers[index];
                if (scoped)
                {
                    _rendererStates[index] = renderer.forceRenderingOff;
                }

                renderer.forceRenderingOff = scoped || _rendererStates[index];
            }
        }

        internal Transform Module => _module;
        internal Transform Slide => _slide;
        internal Vector3 SlideOffset => _slide != null ? _slide.parent.TransformVector(_slide.localPosition - _slideRest) : Vector3.zero;
        internal Transform Flash => _flash;
        internal bool HasReloadAnimation => _reloadAnimation != null;
        internal Material AttachmentMaterial => _attachmentMaterial;
        internal Renderer[] ChargeRails => _chargeRails;
        internal Color BoostEmission => _boostEmission;
    }
}

using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed partial class SecurityEnemy
    {
        // A deployment is a world event, not an OnEnable effect. Snapshotting the
        // remaining time lets a reverse crossing reassemble it without playing audio.
        internal const float DispatchDuration = .48f;
        internal const float DispatchGrace = .58f;
        private const float LockLead = .225f;
        private static readonly int s_dispatchInk = Shader.PropertyToID("_DispatchInk");

        private MeshRenderer _landingSeal;
        private MeshRenderer _shutter;
        private MeshRenderer _charge;
        private MaterialPropertyBlock _dispatchBlock;
        private Vector3 _dispatchLocalCenter;
        private float _depthOffset;
        private float _sealHeight;

        private void PrepareThreatStamps()
        {
            if (_dispatchBlock != null)
            {
                ClearThreatStamps();
                return;
            }

            var material = Resources.Load<Material>("MERIDIAN Dispatch");
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (material == null || quad == null) return;
            _dispatchBlock = new MaterialPropertyBlock();
            if (_kind != SecurityEnemyKind.WallCrawler)
                _charge = Stamp("Hostile / aperture lock", material, quad, .61f, .61f);

            if (!_stagedEncounter || _body is not BoxCollider box) return;
            // Do not sample bounds: the combat hitboxes are off until the socket releases.
            var size = Vector3.Scale(box.size, box.transform.lossyScale);
            _dispatchLocalCenter = Quaternion.Inverse(_homeRotation) * (box.transform.TransformPoint(box.center) - _home);
            _depthOffset = Mathf.Min(.66f, .5f * size.z);
            var width = Mathf.Max(1.47f, size.x + .83f, _kind == SecurityEnemyKind.Enforcer ? 2.45f : 0f);
            var height = Mathf.Max(1.22f, size.y + .53f);
            _landingSeal = Stamp("Dispatch / registration", material, quad, width * 1.27f, width * 1.27f);
            _shutter = Stamp("Dispatch / security shutter", material, quad, width, height);
            _sealHeight = size.y * .5f;
        }

        private MeshRenderer Stamp(string label, Material material, Mesh quad, float width, float height)
        {
            var host = new GameObject(label) { layer = gameObject.layer };
            host.transform.SetParent(transform, false);
            host.transform.localScale = new Vector3(width, height, 1f);
            host.AddComponent<MeshFilter>().sharedMesh = quad;
            var draw = host.AddComponent<MeshRenderer>();
            draw.enabled = false;
            draw.sharedMaterial = material;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            draw.lightProbeUsage = LightProbeUsage.Off;
            draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
            // Vertex shader faces the camera and applies a pixel floor to the firing tell.
            draw.localBounds = new Bounds(Vector3.zero, Vector3.one * 3f);
            return draw;
        }

        internal void BeginDispatch()
        {
            _state.DispatchLeft = DispatchDuration;
            // Ready enemies are already targetable and can move. They cannot shoot
            // or shield-bash through the print, even with a short authored cooldown.
            // Preserve socket staggering instead of bunching the first half of a wave
            // into one simultaneous salvo on the first frame after the grace period.
            _state.Cooldown = Mathf.Max(_state.Cooldown, DispatchGrace + _state.Cooldown * .42f);
            _state.EnforcerBashCooldown = Mathf.Max(_state.EnforcerBashCooldown, DispatchGrace);
        }

        internal void ClearDispatch()
        {
            HideStamp(_landingSeal);
            HideStamp(_shutter);
        }

        private void ClearThreatStamps()
        {
            ClearDispatch();
            HideStamp(_charge);
        }

        private static void HideStamp(MeshRenderer draw)
        {
            if (draw != null && draw.enabled) draw.enabled = false;
        }

        private void ShowStamp(MeshRenderer draw, int role, float progress, bool released, bool quiet)
        {
            _dispatchBlock.SetVector(s_dispatchInk, new Vector4(role, Mathf.Clamp01(progress), released ? 1f : 0f, quiet ? 1f : 0f));
            draw.SetPropertyBlock(_dispatchBlock);
            if (!draw.enabled) draw.enabled = true;
        }

        internal void ShowIncoming(float progress, bool quiet)
        {
            if (!_encounterReady) DrawDispatch(progress, false, quiet);
        }

        private void DrawDispatch(float progress, bool released, bool quiet)
        {
            if (_shutter == null) return;
            var rotation = DeploymentRotation;
            var up = rotation * Vector3.up;
            var center = DeploymentPosition + rotation * _dispatchLocalCenter;
            var forward = rotation * Vector3.forward;
            var bearing = Vector3.ProjectOnPlane(_director.PlayerAim.origin - center, up).normalized;
            if (bearing.sqrMagnitude < .001f) bearing = forward;
            _shutter.transform.SetPositionAndRotation(center + bearing * _depthOffset, Quaternion.LookRotation(bearing, up));
            // The socket stays at the release point, including when a crawler leaves
            // immediately or an airborne drone changes attitude.
            _landingSeal.transform.SetPositionAndRotation(center - up * (_sealHeight - .044f),
                Quaternion.LookRotation(up, forward));
            ShowStamp(_landingSeal, 0, progress, released, quiet);
            ShowStamp(_shutter, 1, progress, released, quiet);
        }

        private void PresentThreatStamps(bool quiet)
        {
            if (!_health.Alive)
            {
                ClearThreatStamps();
                return;
            }
            if (_state.DispatchLeft > 0f)
                DrawDispatch(1f - _state.DispatchLeft / DispatchDuration, true, quiet);
            else ClearDispatch();

            if (_charge == null) return;
            if (!ReadLock(out var point, out var intensity))
            {
                HideStamp(_charge);
                return;
            }
            _charge.transform.position = point;
            ShowStamp(_charge, 2, intensity, false, quiet);
        }

        private bool ReadLock(out Vector3 point, out float intensity)
        {
            point = default;
            intensity = 0f;
            if (_state.EnforcerBash || _state.ReloadRemaining > 0f || _state.DispatchLeft > 0f ||
                (!_state.SeesPlayer && !_state.DirectionLocked)) return false;
            var state = _state.State;
            if (state is SecurityEnemyState.Dead or SecurityEnemyState.Idle or SecurityEnemyState.Moving or SecurityEnemyState.Reloading) return false;

            // Beam and shield units have an authored wind-up; don't promise an
            // imminent shot while they're still recovering. Flying/guard bursts
            // use cooldown between salvos, then phase time between discharges.
            if (_annexDuty != AnnexDuty.None || _kind is SecurityEnemyKind.Auditor or SecurityEnemyKind.Enforcer)
            {
                if (state != SecurityEnemyState.Aiming) return false;
            }
            else if (state == SecurityEnemyState.Attacking && _state.ShotsRemaining == 0) return false;

            var wait = Mathf.Max(_state.PhaseRemaining, _state.Cooldown);
            if (wait > LockLead) return false;
            intensity = 1f - wait / LockLead;
            if (_enforcer != null)
            {
                var muzzle = _enforcer.Muzzle(_state);
                point = muzzle.origin + muzzle.direction * .052f;
            }
            else if (_presentation?.GuardRig is { } guard)
                point = BarrelOrigin + _state.Aim * (guard.ShotReach(_state.Loadout, _state.Aim) + .052f);
            else
                point = AttackOrigin + _state.Aim * (_kind == SecurityEnemyKind.Auditor ? .75f : _projectileMuzzleOffset + .055f);
            return true;
        }
    }
}

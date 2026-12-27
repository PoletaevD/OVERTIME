using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Overtime
{
    [DisallowMultipleComponent]
    internal sealed class ComplianceEnforcerRig : MonoBehaviour
    {
        internal const float BashWindup = 0.32f;
        internal const float BashSwing = 0.44f;
        internal const float BashContact = 0.11f;
        internal const float MuzzleProtrusion = 0.095f;
        internal const float MuzzleHeight = 0.022f;
        private const float PortPivotDepth = 0.19f;
        private const float ShotgunRecoil = 0.035f;
        private const float StrideLength = 1.45f;
        private const int TrailPoints = 13;
        private static readonly Color s_sparkColor = new(3.2f, 1.15f, 0.26f);

        [SerializeField] private Animator _animator;
        [SerializeField] private AnimationClip _idle;
        [SerializeField] private AnimationClip _walk;
        [SerializeField] private Transform _shield;
        [SerializeField] private Transform _shieldGrip;
        [SerializeField] private Transform _port;
        [SerializeField] private BoxCollider _shieldCollider;
        [SerializeField] private Renderer _shieldSurface;
        [SerializeField] private Transform _shieldFragments;
        [SerializeField] private TextAsset _shieldCracks;
        [SerializeField] private Transform _shotgun;
        [SerializeField] private Transform _triggerGrip;
        [SerializeField] private Transform _muzzle;
        [SerializeField] private WeaponDefinition _weapon;
        [SerializeField] private Material _strikeMaterial;

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable _idlePose;
        private AnimationClipPlayable _walkPose;
        private SecurityGuardRig.Arm _leftArm;
        private SecurityGuardRig.Arm _rightArm;
        private SecurityGuardRagdoll _ragdoll;
        private Transform _hips;
        private Transform _chest;
        private Vector3 _shieldRest;
        private Vector3 _portOffset;
        private Pose _deadGrip;
        private Vector3 _muzzleOffset;
        private MuzzleFlashVfx _flash;
        private EnforcerShieldFracture _fracture;
        private LineRenderer[] _trails;
        private LineRenderer[] _sparks;
        private Light _impactLight;

        internal WeaponDefinition Weapon => _weapon;

        internal void EquipLauncher()
        {
            if (_weapon.Id == WeaponId.Restructuring) return;
            _weapon = Resources.Load<WeaponDefinition>("ARC Armory/ARC-06 Restructuring");
            foreach (var renderer in _shotgun.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
            // Keep the authored rig, grip and shield port. Seat the existing ARC-06 shell on its muzzle.
            var shell = FieldMesh.Child(_shotgun, "ARC-06 shield launcher");
            shell.localScale = Vector3.one * .72f;
            shell.localPosition = _shotgun.InverseTransformPoint(_muzzle.position) - Vector3.forward * (.72f * .72f);
            var ink = new MaterialPropertyBlock();
            ArcFieldArt.Tint(ink, WeaponId.Restructuring, WeaponPayload.None);
            foreach (var section in FieldMesh.Read("Arc06")) FieldMesh.Draw(shell, section, ink);
        }

        private void Awake()
        {
            _shieldRest = _shield.localPosition;
            _fracture = new EnforcerShieldFracture(_shield, _shieldSurface, _shieldFragments, _shieldCracks, _strikeMaterial);
            _portOffset = _shield.InverseTransformPoint(_port.position);
            _muzzleOffset = _shotgun.InverseTransformPoint(_muzzle.position);
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            _chest = _animator.GetBoneTransform(HumanBodyBones.UpperChest);
            _leftArm = new SecurityGuardRig.Arm(_animator, false);
            _rightArm = new SecurityGuardRig.Arm(_animator, true);
            _ragdoll = new SecurityGuardRagdoll(_animator, transform);
            _graph = PlayableGraph.Create("Compliance Enforcer locomotion");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _idlePose = AnimationClipPlayable.Create(_graph, _idle);
            _walkPose = AnimationClipPlayable.Create(_graph, _walk);
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            _graph.Connect(_idlePose, 0, _mixer, 0);
            _graph.Connect(_walkPose, 0, _mixer, 1);
            AnimationPlayableOutput.Create(_graph, "Enforcer", _animator).SetSourcePlayable(_mixer);
            _graph.Play();
        }

        internal void SetDeployed(bool deployed)
        {
            _shield.gameObject.SetActive(deployed);
            _shotgun.gameObject.SetActive(deployed);
            if (!deployed)
            {
                ClearShot();
                DrawStrike(0f, 0f, false, default);
            }
        }

        internal void ClearShot() => _flash?.Clear();

        internal void PlayShot(uint shot, bool reducedMotion)
        {
            _flash ??= new MuzzleFlashVfx(transform, gameObject.layer, "Enforcer Shotgun Flash", hostile: true);
            _flash.Play(_muzzle, shot, reducedMotion, Weapon.Id);
        }

        internal Ray Muzzle(in SecurityEnemy.AiState state)
        {
            if (state.EnforcerShieldDropped)
            {
                var aim = FreeGunRotation(state) * Vector3.forward;
                var grip = transform.TransformPoint(new Vector3(0.19f, 0.48f, 0.32f));
                return new Ray(grip + aim * (0.56f - ShotgunRecoil * state.Recoil), aim);
            }

            var shield = ShieldPose(state);
            var port = shield.position + shield.rotation * _portOffset;
            var forward = shield.rotation * Vector3.forward;
            // Pivot inside the port so the barrel can pitch without opening a gap under the shield.
            var direction = shield.rotation * Quaternion.Euler(-Mathf.Min(state.Pitch, 21f), 0f, 0f) * Vector3.forward;
            var pivot = port - forward * PortPivotDepth + shield.rotation * Vector3.up * MuzzleHeight;
            return new Ray(pivot + direction * (PortPivotDepth + MuzzleProtrusion - ShotgunRecoil * state.Recoil), direction);
        }

        internal bool CanFireFrom(Pose pose, Vector3 target, Vector3 attackOrigin, bool shieldDropped, int geometry)
        {
            var tangent = Vector3.ProjectOnPlane(target - pose.position, pose.up);
            if (tangent.sqrMagnitude < .01f) return false;
            var rotation = Quaternion.LookRotation(tangent, pose.up);
            var forward = rotation * Vector3.forward;
            var scale = transform.lossyScale;
            Vector3 pivot;
            float reach;
            if (shieldDropped)
            {
                pivot = pose.position + rotation * Vector3.Scale(new Vector3(.19f, .48f, .32f), scale);
                reach = .56f;
            }
            else
            {
                var shieldPosition = pose.position + rotation * Vector3.Scale(_shieldRest, scale);
                pivot = shieldPosition + rotation * _portOffset - forward * PortPivotDepth + pose.up * MuzzleHeight;
                reach = PortPivotDepth + MuzzleProtrusion;
            }

            var ray = target - pivot;
            if (ray.sqrMagnitude <= reach * reach) return false;
            var direction = ray.normalized;
            if (!shieldDropped && Mathf.Abs(Vector3.Dot(direction, pose.up)) > Mathf.Sin(21f * Mathf.Deg2Rad)) return false;
            var muzzle = pivot + direction * reach;
            return !Physics.Linecast(attackOrigin, muzzle, geometry, QueryTriggerInteraction.Ignore) &&
                !Physics.Linecast(muzzle, target, geometry, QueryTriggerInteraction.Ignore);
        }

        internal void PlaceShield(in SecurityEnemy.AiState state)
        {
            if (state.EnforcerShieldDropped)
            {
                DrawFallenShield(new Pose(state.EnforcerShield.Position, state.EnforcerShield.Rotation));
                return;
            }

            var pose = ShieldPose(state);
            _shield.SetPositionAndRotation(pose.position, pose.rotation);
        }

        internal bool MagneticShieldClear(Pose pose, int geometry)
        {
            // Use the real mounted box, not the smaller Enforcer torso. Its
            // broad rim must clear the seam throughout a climb and a wall turn.
            var rotation = pose.rotation;
            var center = pose.position + pose.rotation * _shieldRest + rotation * _shieldCollider.center;
            var half = _shieldCollider.size * .5f - new Vector3(.012f, .039f, .012f);
            return !Physics.CheckBox(center, half, rotation, geometry, QueryTriggerInteraction.Ignore);
        }

        private Pose ShieldPose(in SecurityEnemy.AiState state)
        {
            var windup = state.EnforcerBash && state.State == SecurityEnemyState.Aiming
                ? 1f - state.PhaseRemaining / BashWindup : 0f;
            var swing = state.EnforcerBash && state.State == SecurityEnemyState.Attacking
                ? BashSwing - state.PhaseRemaining : 0f;
            var draw = Mathf.SmoothStep(0f, 1f, windup);
            if (state.EnforcerBash && state.State == SecurityEnemyState.Attacking)
            {
                draw = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0f, BashContact, swing));
            }

            var strike = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, BashContact, swing)) *
                Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(BashContact, BashSwing, swing));
            var offset = new Vector3(-0.15f * draw + 0.09f * strike, 0.035f * draw + 0.08f * strike, -0.10f * draw + 0.135f * strike);
            var rotation = Quaternion.Euler(-8f * draw - 5f * strike, -17f * draw + 10f * strike, -10f * draw + 8f * strike);
            return new Pose(transform.TransformPoint(_shieldRest + offset), transform.rotation * rotation);
        }

        internal void Present(float time, float preview, in SecurityEnemy.AiState state, in SecurityEnemy.AiState previous,
            float shieldDamage, bool reducedMotion)
        {
            var age = Mathf.Round(state.EnforcerShieldFallTime * TemporalTimeline.TicksPerSecond);
            if (previous.EnforcerShieldShattered && age > 0f)
            {
                var previousAge = Mathf.Round(previous.EnforcerShieldFallTime * TemporalTimeline.TicksPerSecond);
                age = Mathf.Lerp(age, previousAge, preview);
            }
            if (state.State == SecurityEnemyState.Dead)
            {
                _ragdoll.Draw(state.RagdollTick, preview);
                var hand = _rightArm.Hand;
                _shotgun.SetPositionAndRotation(hand.position + hand.rotation * _deadGrip.position, hand.rotation * _deadGrip.rotation);
                PresentDroppedShield(state, previous, preview);
                _fracture.Present(state.EnforcerShieldShattered, age, shieldDamage, reducedMotion);
                DrawStrike(0f, 0f, false, default);
                return;
            }

            EvaluatePose(time, preview, state, previous);
            PresentDroppedShield(state, previous, preview);
            _fracture.Present(state.EnforcerShieldShattered, age, shieldDamage, reducedMotion);
            var charge = state.EnforcerBash && state.State == SecurityEnemyState.Aiming
                ? Mathf.Clamp01(1f - state.PhaseRemaining / BashWindup) : 0f;
            var impactAge = BashSwing - state.PhaseRemaining - BashContact;
            var trail = state.EnforcerBash && state.State == SecurityEnemyState.Attacking && impactAge >= 0f
                ? Mathf.Clamp01(1f - impactAge / 0.21f) : 0f;
            var intensity = reducedMotion ? 0.46f : 1f;
            DrawStrike(trail * intensity, charge * intensity, state.EnforcerBashHit, state.EnforcerBashPoint);
            _flash?.Present(Camera.main, time);
        }

        private void EvaluatePose(float time, float preview, in SecurityEnemy.AiState state, in SecurityEnemy.AiState previous)
        {
            _ragdoll.RestoreBoneOffsets();
            var walk = Mathf.SmoothStep(0f, 1f, Mathf.Lerp(state.LocomotionBlend, previous.LocomotionBlend, preview));
            var stride = Mathf.Lerp(state.StrideDistance, previous.StrideDistance, preview);
            _mixer.SetInputWeight(0, 1f - walk);
            _mixer.SetInputWeight(1, walk);
            _idlePose.SetTime(Mathf.Repeat(time, _idle.length));
            _walkPose.SetTime(Mathf.Repeat(stride / StrideLength, 1f) * _walk.length);
            _graph.Evaluate(0f);
            var chestRotation = _chest.rotation;
            _hips.rotation = Quaternion.AngleAxis(Mathf.LerpAngle(state.LegYaw, previous.LegYaw, preview) * walk, transform.up) * _hips.rotation;
            _chest.rotation = chestRotation;

            PlaceShield(state);
            var muzzle = Muzzle(state);
            var gunRotation = state.EnforcerShieldDropped ? FreeGunRotation(state) : Quaternion.LookRotation(muzzle.direction, _shield.up);
            _shotgun.SetPositionAndRotation(muzzle.origin - gunRotation * _muzzleOffset, gunRotation);
            if (!state.EnforcerShieldDropped)
            {
                _leftArm.Solve(_shieldGrip.position, _shieldGrip.rotation, transform.TransformDirection(new Vector3(-1f, -0.85f, -0.15f)));
            }
            _rightArm.Solve(_triggerGrip.position, _triggerGrip.rotation, transform.TransformDirection(new Vector3(1f, -0.95f, -0.16f)));
            _ragdoll.BlendAlive();
        }

        internal void BeginRagdoll(float time, ref SecurityEnemy.AiState state, Vector3 impulse)
        {
            EvaluatePose(time, 0f, state, state);
            var hand = _rightArm.Hand;
            var inverse = Quaternion.Inverse(hand.rotation);
            _deadGrip = new Pose(inverse * (_shotgun.position - hand.position), inverse * _shotgun.rotation);
            _ragdoll.Begin(impulse, state.GuardVelocity);
            if (!state.EnforcerShieldDropped)
            {
                DropShield(ref state);
            }
            ClearShot();
        }

        private Quaternion FreeGunRotation(in SecurityEnemy.AiState state) =>
            transform.rotation * Quaternion.Euler(-state.Pitch, 0f, 0f);

        internal void DropShield(ref SecurityEnemy.AiState state, bool shatter = false)
        {
            PlaceShield(state);
            state.EnforcerShield = new EnforcerShieldFall
            {
                Position = _shield.TransformPoint(_shieldCollider.center),
                Rotation = _shield.rotation,
                Velocity = state.GuardVelocity * 0.45f + transform.forward * 0.95f + Vector3.up * 0.48f,
                AngularVelocity = transform.right * 2.4f + transform.forward * 0.8f
            };
            state.EnforcerShieldDropped = true;
            state.EnforcerShieldShattered = shatter;
            if (shatter)
            {
                _fracture.Begin(state.EnforcerShield);
            }
        }

        internal void AdvanceRagdoll(ref SecurityEnemy.AiState state, float step, int geometry) =>
            _ragdoll.Advance(++state.RagdollTick, step, geometry);

        internal void AdvanceShield(ref SecurityEnemy.AiState state, float step, int geometry)
        {
            if (state.EnforcerShieldShattered)
            {
                _fracture.Advance(state.EnforcerShieldFallTime, step, geometry);
                return;
            }

            state.EnforcerShield.Advance(_shieldCollider.size * 0.5f, step, geometry);
        }

        private void PresentDroppedShield(in SecurityEnemy.AiState state, in SecurityEnemy.AiState previous, float preview)
        {
            if (state.EnforcerShieldDropped)
            {
                var fall = state.EnforcerShield;
                var from = previous.EnforcerShieldDropped ? previous.EnforcerShield : fall;
                DrawFallenShield(new Pose(Vector3.Lerp(fall.Position, from.Position, preview),
                    Quaternion.Slerp(fall.Rotation, from.Rotation, preview)));
            }
        }

        private void DrawFallenShield(Pose pose)
        {
            _shield.SetPositionAndRotation(pose.position - pose.rotation * _shieldCollider.center, pose.rotation);
        }

        private void DrawStrike(float power, float charge, bool hit, Vector3 contact)
        {
            if (_trails == null)
            {
                if (power <= 0f && charge <= 0f)
                {
                    return;
                }

                _trails = new[] { MakeLine("Shield sweep left", TrailPoints), MakeLine("Shield sweep right", TrailPoints) };
                _sparks = new LineRenderer[7];
                for (var index = 0; index < _sparks.Length; index++)
                {
                    _sparks[index] = MakeLine("Shield contact spark", 2);
                }

                _impactLight = new GameObject("Shield strike light").AddComponent<Light>();
                _impactLight.transform.SetParent(transform, false);
                _impactLight.type = LightType.Point;
                _impactLight.color = new Color(1f, 0.43f, 0.12f);
                _impactLight.range = 2.5f;
            }

            for (var side = 0; side < _trails.Length; side++)
            {
                var trail = _trails[side];
                trail.enabled = power > 0f;
                if (!trail.enabled)
                {
                    continue;
                }

                var sign = side == 0 ? -1f : 1f;
                trail.widthMultiplier = 0.095f * power;
                for (var index = 0; index < TrailPoints; index++)
                {
                    var t = (float)index / (TrailPoints - 1);
                    var angle = Mathf.Lerp(1.00f, 0.12f, t);
                    var local = new Vector3(sign * (0.15f + Mathf.Sin(angle) * 0.76f), Mathf.Lerp(-0.50f, 0.22f, t),
                        0.33f + Mathf.Cos(angle) * (0.54f + (1f - power) * 0.18f));
                    trail.SetPosition(index, _shield.TransformPoint(local));
                }
            }

            for (var index = 0; index < _sparks.Length; index++)
            {
                var spark = _sparks[index];
                spark.enabled = power > 0f && hit;
                if (!spark.enabled)
                {
                    continue;
                }

                var angle = index * 2.4f;
                var direction = transform.up * Mathf.Sin(angle) + transform.right * Mathf.Cos(angle) - transform.forward * 0.42f;
                var point = contact + direction * ((1f - power) * (0.42f + index * 0.025f));
                spark.widthMultiplier = 0.033f * power;
                spark.SetPosition(0, point);
                spark.SetPosition(1, point + direction * (0.11f + power * 0.14f));
            }

            _impactLight.enabled = power > 0f || charge > 0f;
            _impactLight.intensity = power * 2.4f + charge * charge * 1.3f;
            _impactLight.transform.position = hit ? contact : _shield.TransformPoint(new Vector3(0f, -0.1f, 0.57f));
        }

        private LineRenderer MakeLine(string label, int points)
        {
            var instance = new GameObject(label);
            instance.transform.SetParent(transform, false);
            var line = instance.AddComponent<LineRenderer>();
            line.sharedMaterial = _strikeMaterial;
            line.useWorldSpace = true;
            line.positionCount = points;
            line.startColor = points == 2 ? s_sparkColor : Color.clear;
            line.endColor = points == 2 ? Color.clear : s_sparkColor;
            line.widthCurve = points == 2 ? AnimationCurve.Linear(0f, 1f, 1f, 0f)
                : new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.55f, 1f), new Keyframe(1f, 0f));
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void OnDestroy()
        {
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }
            _flash?.Dispose();
        }
    }

    // The drop lives in the same fixed-tick snapshots as the enemy, so the shield can fall again after a rewind.
    internal struct EnforcerShieldFall
    {
        private const float CornerRadius = 0.075f;
        internal Vector3 Position;
        internal Quaternion Rotation;
        internal Vector3 Velocity;
        internal Vector3 AngularVelocity;

        internal void Advance(Vector3 extents, float step, int geometry)
        {
            var corners = Vector3.Max(Vector3.zero, extents - Vector3.one * CornerRadius);
            var substep = step * 0.5f;
            for (var iteration = 0; iteration < 2; iteration++)
            {
                Velocity += Physics.gravity * substep;
                AngularVelocity *= 1f - 0.85f * substep;
                var nextPosition = Position + Velocity * substep;
                var speed = AngularVelocity.magnitude;
                var nextRotation = speed > 0.001f ? Quaternion.AngleAxis(speed * substep * Mathf.Rad2Deg, AngularVelocity / speed) * Rotation : Rotation;
                for (var corner = 0; corner < 8; corner++)
                {
                    var local = new Vector3((corner & 1) == 0 ? -corners.x : corners.x,
                        (corner & 2) == 0 ? -corners.y : corners.y, (corner & 4) == 0 ? -corners.z : corners.z);
                    var offset = Rotation * local;
                    var start = Position + offset;
                    var rotated = nextRotation * local;
                    var predicted = nextPosition + rotated;
                    var travel = predicted - start;
                    var distance = travel.magnitude;
                    if (distance > 0.0001f && Physics.SphereCast(start, CornerRadius, travel / distance, out var hit,
                        distance + 0.004f, geometry, QueryTriggerInteraction.Ignore))
                    {
                        var normal = hit.normal;
                        var separation = Vector3.Dot(hit.point + normal * (CornerRadius + 0.003f) - predicted, normal);
                        nextPosition += normal * Mathf.Max(0f, separation);
                        var lever = rotated - normal * CornerRadius;
                        var pointVelocity = Velocity + Vector3.Cross(AngularVelocity, lever);
                        var approach = Mathf.Min(0f, Vector3.Dot(pointVelocity, normal));
                        var torque = Vector3.Cross(lever, normal);
                        var impulse = normal * (-1.10f * approach / (1f + torque.sqrMagnitude * 2.4f));
                        Velocity += impulse - Vector3.ProjectOnPlane(pointVelocity, normal) * 0.075f;
                        AngularVelocity += Vector3.Cross(lever, impulse) * 2.4f;
                    }
                }
                Position = nextPosition;
                Rotation = nextRotation;
            }
        }
    }
}

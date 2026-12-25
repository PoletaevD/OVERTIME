using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Overtime
{
    [DisallowMultipleComponent]
    internal sealed class SecurityGuardRig : MonoBehaviour
    {
        internal const float BarrelSideOffset = 0.14f;

        [SerializeField] private Animator _animator;
        [SerializeField] private AnimationClip _idle;
        [SerializeField] private AnimationClip _run;
        [SerializeField] private WeaponMount[] _loadout;

        private PlayableGraph _animation;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable _idlePose;
        private AnimationClipPlayable _runPose;
        private Transform _hips;
        private Transform _chest;
        private Arm _rightArm;
        private Arm _leftArm;
        private SecurityGuardRagdoll _ragdoll;
        private Pose _deadGrip;
        private MuzzleFlashVfx _flash;
        private int _visibleWeapon = -1;

        internal int WeaponCount => _loadout.Length;
        internal WeaponDefinition Weapon(int index) => _loadout[index].Definition;
        internal float ShotReach(int index, Vector3 aim) => _loadout[index].Reach - Retraction(_loadout[index].Definition.Type, aim, 1f);

#if UNITY_EDITOR
        internal void SetLoadout(WeaponMount[] loadout)
        {
            _loadout = loadout;
        }
#endif

        private void Awake()
        {
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            _chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
            _rightArm = new Arm(_animator, true);
            _leftArm = new Arm(_animator, false);
            _ragdoll = new SecurityGuardRagdoll(_animator, transform);
            foreach (var weapon in _loadout)
            {
                weapon.Initialize();
            }

            _animation = PlayableGraph.Create("Security Guard Animation");
            _animation.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _idlePose = AnimationClipPlayable.Create(_animation, _idle);
            _runPose = AnimationClipPlayable.Create(_animation, _run);
            _mixer = AnimationMixerPlayable.Create(_animation, 2);
            _animation.Connect(_idlePose, 0, _mixer, 0);
            _animation.Connect(_runPose, 0, _mixer, 1);
            AnimationPlayableOutput.Create(_animation, "Security Guard", _animator).SetSourcePlayable(_mixer);
            _animation.Play();
        }

        internal void BeginRagdoll(Vector3 origin, float time, in SecurityEnemy.AiState state, Vector3 impulse)
        {
            Present(origin, time, 0f, state);
            _deadGrip = HoldOffset(_loadout[state.Loadout].Root);
            _ragdoll.Begin(impulse, state.GuardVelocity);
            ClearShot();
        }

        internal void AdvanceRagdoll(int tick, float step, int geometry) => _ragdoll.Advance(tick, step, geometry);

        internal void Present(Vector3 origin, float time, float preview, in SecurityEnemy.AiState state)
        {
            SelectWeapon(state.Loadout);
            var weapon = _loadout[state.Loadout];
            var aim = state.Aim;
            if (state.State == SecurityEnemyState.Dead && _ragdoll.Draw(state.RagdollTick, preview))
            {
                HoldWeapon(weapon.Root, _deadGrip);
                return;
            }

            _ragdoll.RestoreBoneOffsets();
            // Sample the pose from the world timeline so rewind and bullet time also drive the rig.
            var runWeight = Mathf.SmoothStep(0f, 1f, state.LocomotionBlend);
            _mixer.SetInputWeight(0, 1f - runWeight);
            _mixer.SetInputWeight(1, runWeight);
            _idlePose.SetTime(Mathf.Repeat(time, _idle.length));
            _runPose.SetTime(Mathf.Repeat(state.StrideDistance / 1.65f, 1f) * _run.length);
            _animation.Evaluate(0f);

            var chestRotation = _chest.rotation;
            _hips.rotation = Quaternion.AngleAxis(state.LegYaw * runWeight, transform.up) * _hips.rotation;
            var right = Vector3.Cross(transform.up, aim);
            if (right.sqrMagnitude < 0.0001f)
            {
                right = transform.right;
            }

            var vertical = Vector3.Dot(aim, transform.up);
            var pitch = -Mathf.Atan2(vertical, Vector3.ProjectOnPlane(aim, transform.up).magnitude) * Mathf.Rad2Deg;
            _chest.rotation = Quaternion.AngleAxis(pitch * 0.38f, right) * Quaternion.AngleAxis(16f, transform.up) * chestRotation;
            var lean = state.Cover.Offset;
            if (lean.sqrMagnitude > .0001f)
            {
                _chest.position += lean * .76f;
                var signedLean = Vector3.Dot(lean, transform.right);
                _chest.rotation = Quaternion.AngleAxis(-signedLean * 32f, transform.forward) * _chest.rotation;
            }

            var progress = state.ReloadRemaining > 0f ? 1f - state.ReloadRemaining / weapon.Definition.Tuning.Reload : 0f;
            var reloadPose = EaseWindow(progress, 0f, 0.22f, 0.75f, 1f);
            var cellTravel = EaseWindow(progress, 0.21f, 0.49f, 0.53f, 0.79f);
            var rotation = Quaternion.LookRotation(aim, Vector3.Cross(aim, right)) * Quaternion.Euler(-14f * reloadPose, 0f, -32f * reloadPose);
            weapon.Root.SetPositionAndRotation(origin - aim * Retraction(weapon.Definition.Type, aim, state.Recoil) - transform.up * (0.025f * reloadPose), rotation);
            weapon.MoveCell(cellTravel);

            var support = Vector3.Lerp(weapon.SupportHand.position, weapon.ReloadHand.position, reloadPose);
            var supportRotation = Quaternion.Slerp(weapon.SupportHand.rotation, weapon.ReloadHand.rotation, reloadPose);
            _rightArm.Solve(weapon.TriggerHand.position, weapon.TriggerHand.rotation, transform.TransformDirection(new Vector3(0.65f, -1f, -0.15f)));
            _leftArm.Solve(support + weapon.CellOffset(cellTravel), supportRotation, transform.TransformDirection(new Vector3(-0.55f, -1f, 0.15f)));

            var grip = HoldOffset(weapon.Root);
            if (_ragdoll.BlendAlive())
            {
                HoldWeapon(weapon.Root, grip);
            }
            _flash?.Present(Camera.main, time);
        }

        private Pose HoldOffset(Transform weapon)
        {
            var hand = _rightArm.Hand;
            var inverse = Quaternion.Inverse(hand.rotation);
            return new Pose(inverse * (weapon.position - hand.position), inverse * weapon.rotation);
        }

        private void HoldWeapon(Transform weapon, Pose grip)
        {
            var hand = _rightArm.Hand;
            weapon.SetPositionAndRotation(hand.position + hand.rotation * grip.position, hand.rotation * grip.rotation);
        }

        private static float EaseWindow(float time, float begin, float raised, float returnStart, float end)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(begin, raised, time)) *
                Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(returnStart, end, time));
        }

        private static float Retraction(WeaponType type, Vector3 aim, float recoil)
        {
            // Pull the weapon closer on steep shots while keeping the barrel on its ray.
            var highAngle = Mathf.InverseLerp(0.64f, 0.998f, Mathf.Abs(aim.y));
            var reachCorrection = Mathf.Lerp(0.15f, 0.22f, Mathf.Clamp01(-aim.y));
            var kick = type == WeaponType.Scatter ? 0.065f : type == WeaponType.SemiAutomatic ? 0.028f : 0.045f;
            var pull = type == WeaponType.SemiAutomatic ? 0.45f : 1f;
            return Mathf.SmoothStep(0f, pull * reachCorrection, highAngle) + recoil * kick;
        }

        private void SelectWeapon(int index)
        {
            if (_visibleWeapon == index)
            {
                return;
            }

            for (var option = 0; option < _loadout.Length; option++)
            {
                _loadout[option].Root.gameObject.SetActive(option == index);
            }
            _visibleWeapon = index;
        }

        internal void PlayShot(int index, uint shot, bool reducedMotion)
        {
            var weapon = _loadout[index];
            _flash ??= new MuzzleFlashVfx(transform, gameObject.layer, "Guard Muzzle Flash VFX", hostile: true);
            _flash.Play(weapon.Muzzle, shot, reducedMotion, weapon.Definition.Id);
        }

        internal void ClearShot()
        {
            _flash?.Clear();
        }

        private void OnDestroy()
        {
            if (_animation.IsValid())
            {
                _animation.Destroy();
            }

            _flash?.Dispose();
        }

        [Serializable]
        internal sealed class WeaponMount
        {
            [SerializeField] internal WeaponDefinition Definition;
            [SerializeField] internal Transform Root;
            [SerializeField] internal Transform Muzzle;
            [SerializeField] internal Transform TriggerHand;
            [SerializeField] internal Transform SupportHand;
            [SerializeField] internal Transform ReloadHand;
            [SerializeField] private Transform _cell;
            [SerializeField] private float _extraction;

            private Vector3 _cellRest;
            internal float Reach { get; private set; }

            internal WeaponMount(WeaponDefinition definition, Transform root, Transform muzzle, Transform triggerHand, Transform supportHand,
                Transform reloadHand, Transform cell, float extraction)
            {
                Definition = definition;
                Root = root;
                Muzzle = muzzle;
                TriggerHand = triggerHand;
                SupportHand = supportHand;
                ReloadHand = reloadHand;
                _cell = cell;
                _extraction = extraction;
            }

            internal void Initialize()
            {
                _cellRest = _cell.localPosition;
                Reach = Root.InverseTransformPoint(Muzzle.position).z;
            }

            internal Vector3 CellOffset(float travel) => -Root.up * (_extraction * travel);

            internal void MoveCell(float travel)
            {
                _cell.localPosition = _cellRest + _cell.parent.InverseTransformVector(CellOffset(travel));
            }
        }

        internal readonly struct Arm
        {
            private readonly Transform _shoulder;
            private readonly Transform _elbow;
            private readonly Transform _wrist;
            private readonly Finger[] _fingers;
            internal Transform Hand => _wrist;

            internal Arm(Animator animator, bool right)
            {
                _shoulder = animator.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
                _elbow = animator.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
                _wrist = animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                var thumb = right ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal;
                _fingers = new Finger[15];
                for (var index = 0; index < _fingers.Length; index++)
                {
                    var finger = index / 3;
                    var joint = index % 3;
                    var curl = finger switch
                    {
                        0 => joint == 0 ? 13f : 20f,
                        1 when right => joint == 0 ? 12f : 24f,
                        _ when right => joint == 0 ? 53f : 62f,
                        _ => joint == 0 ? 25f : 43f
                    };
                    _fingers[index] = new Finger(animator.GetBoneTransform(thumb + index), curl);
                }
            }

            internal void Solve(Vector3 position, Quaternion rotation, Vector3 pole)
            {
                var origin = _shoulder.position;
                var upperLength = Vector3.Distance(origin, _elbow.position);
                var lowerLength = Vector3.Distance(_elbow.position, _wrist.position);
                var toTarget = position - origin;
                var direction = toTarget.normalized;
                var reach = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f, upperLength + lowerLength - 0.001f);
                var along = (upperLength * upperLength - lowerLength * lowerLength + reach * reach) / (2f * reach);
                var bend = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
                var elbow = origin + direction * along + Vector3.ProjectOnPlane(pole, direction).normalized * bend;

                _shoulder.rotation = Quaternion.FromToRotation(_elbow.position - origin, elbow - origin) * _shoulder.rotation;
                _elbow.rotation = Quaternion.FromToRotation(_wrist.position - _elbow.position, origin + direction * reach - _elbow.position) * _elbow.rotation;
                _wrist.rotation = rotation;
                foreach (var finger in _fingers)
                {
                    finger.Pose();
                }
            }

        }

        private readonly struct Finger
        {
            private readonly Transform _bone;
            private readonly Quaternion _grip;

            internal Finger(Transform bone, float curl)
            {
                _bone = bone;
                _grip = bone != null ? bone.localRotation * Quaternion.AngleAxis(curl, Vector3.right) : Quaternion.identity;
            }

            internal void Pose()
            {
                if (_bone != null)
                {
                    _bone.localRotation = _grip;
                }
            }
        }
    }
}

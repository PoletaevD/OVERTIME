using UnityEngine;

namespace Overtime
{
    internal sealed class SecurityGuardRagdoll
    {
        internal const int LastTick = 2 * TemporalTimeline.TicksPerSecond;
        private const float RecoveryDuration = 0.22f;

        private enum Joint
        {
            None = -1,
            Hips, Spine, Chest, Neck, Head,
            LeftShoulder, LeftArm, LeftElbow, LeftHand,
            RightShoulder, RightArm, RightElbow, RightHand,
            LeftLeg, LeftKnee, LeftFoot, RightLeg, RightKnee, RightFoot
        }

        private static readonly (HumanBodyBones Bone, Joint Parent, Joint Tip, float Radius)[] s_joints =
        {
            (HumanBodyBones.Hips, Joint.None, Joint.Spine, 0.18f),
            (HumanBodyBones.Spine, Joint.Hips, Joint.Chest, 0.16f),
            (HumanBodyBones.UpperChest, Joint.Spine, Joint.Neck, 0.17f),
            (HumanBodyBones.Neck, Joint.Chest, Joint.Head, 0.105f),
            (HumanBodyBones.Head, Joint.Neck, Joint.None, 0.16f),
            (HumanBodyBones.LeftShoulder, Joint.Chest, Joint.LeftArm, 0.11f),
            (HumanBodyBones.LeftUpperArm, Joint.LeftShoulder, Joint.LeftElbow, 0.10f),
            (HumanBodyBones.LeftLowerArm, Joint.LeftArm, Joint.LeftHand, 0.075f),
            (HumanBodyBones.LeftHand, Joint.LeftElbow, Joint.None, 0.075f),
            (HumanBodyBones.RightShoulder, Joint.Chest, Joint.RightArm, 0.11f),
            (HumanBodyBones.RightUpperArm, Joint.RightShoulder, Joint.RightElbow, 0.10f),
            (HumanBodyBones.RightLowerArm, Joint.RightArm, Joint.RightHand, 0.075f),
            (HumanBodyBones.RightHand, Joint.RightElbow, Joint.None, 0.075f),
            (HumanBodyBones.LeftUpperLeg, Joint.Hips, Joint.LeftKnee, 0.13f),
            (HumanBodyBones.LeftLowerLeg, Joint.LeftLeg, Joint.LeftFoot, 0.11f),
            (HumanBodyBones.LeftFoot, Joint.LeftKnee, Joint.None, 0.105f),
            (HumanBodyBones.RightUpperLeg, Joint.Hips, Joint.RightKnee, 0.13f),
            (HumanBodyBones.RightLowerLeg, Joint.RightLeg, Joint.RightFoot, 0.11f),
            (HumanBodyBones.RightFoot, Joint.RightKnee, Joint.None, 0.105f)
        };

        // Query-only volumes follow the same animated bones as the visible guard and enforcer.
        internal static System.Collections.Generic.Dictionary<Collider, HitRegion> BuildHitRegions(Animator rig, int layer)
        {
            var zones = new System.Collections.Generic.Dictionary<Collider, HitRegion>(s_joints.Length);
            for (var i = 0; i < s_joints.Length; i++)
            {
                var joint = s_joints[i];
                var bone = rig.GetBoneTransform(joint.Bone);
                var tip = joint.Tip != Joint.None ? rig.GetBoneTransform(s_joints[(int)joint.Tip].Bone) : null;
                var region = (Joint)i switch
                {
                    Joint.Head => HitRegion.Head,
                    Joint.LeftArm or Joint.LeftElbow or Joint.LeftHand or Joint.RightArm or Joint.RightElbow or Joint.RightHand => HitRegion.Arm,
                    Joint.LeftLeg or Joint.LeftKnee or Joint.LeftFoot or Joint.RightLeg or Joint.RightKnee or Joint.RightFoot => HitRegion.Leg,
                    _ => HitRegion.Body
                };
                var volume = new GameObject("Shot: " + joint.Bone) { layer = layer };
                var mount = volume.transform;
                mount.SetParent(bone, false);
                var axis = tip != null ? tip.position - bone.position : Vector3.zero;
                mount.position = bone.position + axis * .5f + (region == HitRegion.Head ? rig.transform.up * .07f : Vector3.zero);
                if (axis.sqrMagnitude > .000001f) mount.rotation = Quaternion.FromToRotation(Vector3.up, axis);
                // FBX bone units need not be metres; the existing ragdoll radii are world-space.
                var collider = volume.AddComponent<CapsuleCollider>();
                var scale = mount.lossyScale;
                collider.radius = joint.Radius / Mathf.Max(.0001f, Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
                collider.height = Mathf.Max(joint.Radius * 2f, axis.magnitude + joint.Radius) / Mathf.Max(.0001f, Mathf.Abs(scale.y));
                collider.isTrigger = true;
                zones.Add(collider, region);
            }
            return zones;
        }

        private static readonly (Joint A, Joint B)[] s_braces =
        {
            (Joint.LeftLeg, Joint.RightLeg),
            (Joint.LeftShoulder, Joint.RightShoulder),
            (Joint.LeftArm, Joint.RightArm),
            (Joint.LeftShoulder, Joint.RightArm),
            (Joint.RightShoulder, Joint.LeftArm),
            (Joint.Spine, Joint.LeftLeg),
            (Joint.Spine, Joint.RightLeg)
        };

        private readonly Transform _root;
        private readonly Transform[] _bones = new Transform[s_joints.Length];
        private readonly Vector3[] _boneOffsets = new Vector3[s_joints.Length];
        private Vector3[] _frames;
        private Vector3[] _initialVelocity;
        private Vector3[] _positions;
        private Quaternion[] _restRotations;
        private Pose[] _shownPose;
        private Pose[] _animatedPose;
        private Link[] _links;
        private Quaternion _hipsFrame;
        private Quaternion _chestFrame;
        private bool _showingRagdoll;
        private bool _drivingSkeleton;
        private float _recoveryStarted = -1f;

        internal SecurityGuardRagdoll(Animator animator, Transform root)
        {
            _root = root;
            for (var index = 0; index < _bones.Length; index++)
            {
                _bones[index] = animator.GetBoneTransform(s_joints[index].Bone);
                _boneOffsets[index] = _bones[index].localPosition;
            }
        }

        internal void Begin(Vector3 impulse, Vector3 velocity)
        {
            _frames ??= new Vector3[(LastTick + 1) * _bones.Length];
            _initialVelocity ??= new Vector3[_bones.Length];
            _positions ??= new Vector3[_bones.Length];
            _restRotations ??= new Quaternion[_bones.Length];
            _shownPose ??= new Pose[_bones.Length];
            _animatedPose ??= new Pose[_bones.Length];
            _links ??= new Link[_bones.Length - 1 + s_braces.Length];

            var pelvis = _bones[0].position;
            for (var index = 0; index < _bones.Length; index++)
            {
                var part = _bones[index];
                _positions[index] = _frames[index] = part.position;
                _restRotations[index] = part.rotation;
                var height = Vector3.Dot(part.position - pelvis, _root.up);
                _initialVelocity[index] = velocity * 0.55f + impulse * Mathf.Lerp(0.1f, 1.25f, Mathf.InverseLerp(-0.7f, 0.75f, height));
            }

            _hipsFrame = TorsoFrame(Joint.Hips, Joint.Spine, Joint.LeftLeg, Joint.RightLeg);
            _chestFrame = TorsoFrame(Joint.Spine, Joint.Chest, Joint.LeftArm, Joint.RightArm);
            for (var index = 1; index < _bones.Length; index++)
            {
                _links[index - 1] = CreateLink(index, (int)s_joints[index].Parent);
            }

            for (var index = 0; index < s_braces.Length; index++)
            {
                var (a, b) = s_braces[index];
                _links[_bones.Length - 1 + index] = CreateLink((int)a, (int)b);
            }
            _recoveryStarted = -1f;
        }

        private Link CreateLink(int a, int b) => new(a, b, Vector3.Distance(_positions[a], _positions[b]));

        internal void Advance(int tick, float step, int geometry)
        {
            var current = (tick - 1) * _bones.Length;
            var earlier = current - _bones.Length;
            var next = current + _bones.Length;
            // Each frame starts from the recorded pair, so a branch from rewind keeps its momentum.
            for (var index = 0; index < _bones.Length; index++)
            {
                var point = _frames[current + index];
                var travel = tick == 1 ? _initialVelocity[index] * step : point - _frames[earlier + index];
                _positions[index] = point + 0.988f * travel + Physics.gravity * (step * step);
            }

            for (var iteration = 0; iteration < 5; iteration++)
            {
                foreach (var link in _links)
                {
                    var delta = _positions[link.B] - _positions[link.A];
                    var length = delta.magnitude;
                    if (length < 0.0001f)
                    {
                        continue;
                    }

                    var partA = s_joints[link.A].Radius;
                    var partB = s_joints[link.B].Radius;
                    var correction = delta * ((length - link.Length) / (length * (partA + partB)));
                    _positions[link.A] += correction * partB;
                    _positions[link.B] -= correction * partA;
                }
            }

            for (var index = 0; index < _bones.Length; index++)
            {
                var start = _frames[current + index];
                var travel = _positions[index] - start;
                var distance = travel.magnitude;
                var direction = travel.normalized;
                if (distance > 0.00001f && Physics.SphereCast(start, s_joints[index].Radius, direction, out var hit, distance, geometry, QueryTriggerInteraction.Ignore))
                {
                    travel = direction * Mathf.Max(0f, hit.distance - 0.002f) +
                        Vector3.ProjectOnPlane(travel - direction * hit.distance, hit.normal) * 0.55f;
                }

                _frames[next + index] = start + travel;
            }
        }

        internal bool Draw(int tick, float preview)
        {
            if (_frames == null)
            {
                return false;
            }

            var current = tick * _bones.Length;
            var previous = Mathf.Max(0, current - _bones.Length);
            for (var index = 0; index < _bones.Length; index++)
            {
                _positions[index] = Vector3.Lerp(_frames[current + index], _frames[previous + index], preview);
            }

            for (var index = 0; index < _bones.Length; index++)
            {
                var rotation = BoneRotation(index);
                _bones[index].SetPositionAndRotation(_positions[index], rotation);
                _shownPose[index] = new Pose(_root.InverseTransformPoint(_positions[index]), Quaternion.Inverse(_root.rotation) * rotation);
            }
            _showingRagdoll = true;
            _drivingSkeleton = true;
            return true;
        }

        internal void RestoreBoneOffsets()
        {
            if (!_drivingSkeleton)
            {
                return;
            }

            for (var index = 0; index < _bones.Length; index++)
            {
                _bones[index].localPosition = _boneOffsets[index];
            }
            _drivingSkeleton = false;
        }

        internal bool BlendAlive()
        {
            if (_showingRagdoll)
            {
                _recoveryStarted = Time.unscaledTime;
                _showingRagdoll = false;
            }
            if (_recoveryStarted < 0f)
            {
                return false;
            }

            var age = (Time.unscaledTime - _recoveryStarted) / RecoveryDuration;
            if (age >= 1f)
            {
                _recoveryStarted = -1f;
                return false;
            }

            for (var index = 0; index < _bones.Length; index++)
            {
                _animatedPose[index] = new Pose(_bones[index].position, _bones[index].rotation);
            }

            var blend = Mathf.SmoothStep(0f, 1f, age);
            for (var index = 0; index < _bones.Length; index++)
            {
                var from = _shownPose[index];
                var target = _animatedPose[index];
                _bones[index].SetPositionAndRotation(Vector3.Lerp(_root.TransformPoint(from.position), target.position, blend),
                    Quaternion.Slerp(_root.rotation * from.rotation, target.rotation, blend));
            }
            _drivingSkeleton = true;
            return true;
        }

        private Quaternion BoneRotation(int index)
        {
            if (index == (int)Joint.Hips)
            {
                return TorsoFrame(Joint.Hips, Joint.Spine, Joint.LeftLeg, Joint.RightLeg) * Quaternion.Inverse(_hipsFrame) * _restRotations[index];
            }
            if (index == (int)Joint.Chest)
            {
                return TorsoFrame(Joint.Spine, Joint.Chest, Joint.LeftArm, Joint.RightArm) * Quaternion.Inverse(_chestFrame) * _restRotations[index];
            }

            var (_, parent, tip, _) = s_joints[index];
            if (tip != Joint.None)
            {
                var oldAxis = _frames[(int)tip] - _frames[index];
                var newAxis = _positions[(int)tip] - _positions[index];
                return Quaternion.FromToRotation(oldAxis, newAxis) * _restRotations[index];
            }

            var parentIndex = (int)parent;
            return _bones[parentIndex].rotation * Quaternion.Inverse(_restRotations[parentIndex]) * _restRotations[index];
        }

        private Quaternion TorsoFrame(Joint origin, Joint above, Joint left, Joint right)
        {
            var up = _positions[(int)above] - _positions[(int)origin];
            var across = _positions[(int)right] - _positions[(int)left];
            return Quaternion.LookRotation(Vector3.Cross(across, up), up);
        }

        private readonly struct Link
        {
            internal readonly int A;
            internal readonly int B;
            internal readonly float Length;

            internal Link(int a, int b, float length)
            {
                A = a;
                B = b;
                Length = length;
            }
        }
    }
}

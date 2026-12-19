using System;
using UnityEngine;

namespace Overtime
{
    internal sealed class ExecutorRig : MonoBehaviour
    {
        [Serializable]
        internal struct Pose
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale;

            internal Pose(Transform part)
            {
                Position = part.localPosition;
                Rotation = part.localRotation;
                Scale = part.localScale;
            }

            internal void Apply(Transform part, in Pose other, float blend)
            {
                part.SetLocalPositionAndRotation(Vector3.LerpUnclamped(Position, other.Position, blend),
                    Quaternion.SlerpUnclamped(Rotation, other.Rotation, blend));
                part.localScale = Vector3.LerpUnclamped(Scale, other.Scale, blend);
            }
        }

        [Serializable]
        internal struct Joint
        {
            public Transform Part;
            public Pose Rest, PreFold, HalfFold, Fold, Crouch, Launch, Air, Land, Open;
            public ExecutorNodes Node;
            public bool Travel;

            internal void Apply(float fold, float leap, float opening)
            {
                if (Node != ExecutorNodes.None)
                {
                    Rest.Apply(Part, Open, opening);
                    return;
                }

                if (!Travel)
                {
                    return;
                }

                if (fold > 0f)
                {
                    if (fold < .31f) Rest.Apply(Part, PreFold, fold / .31f);
                    else if (fold < .66f) PreFold.Apply(Part, HalfFold, (fold - .31f) / .35f);
                    else HalfFold.Apply(Part, Fold, (fold - .66f) / .34f);
                }
                else if (leap < .30f) Rest.Apply(Part, Crouch, leap / .30f);
                else if (leap < .43f) Crouch.Apply(Part, Launch, (leap - .30f) / .13f);
                else if (leap < .63f) Launch.Apply(Part, Air, (leap - .43f) / .20f);
                else if (leap < .80f) Air.Apply(Part, Land, (leap - .63f) / .17f);
                else Land.Apply(Part, Rest, (leap - .80f) / .20f);
            }
        }

        [Serializable]
        internal struct Leg
        {
            public Transform Mount, Hip, Knee, Foot;
            public Vector3 RestAnchor;

            internal void Plant(Vector3 anchor)
            {
                var hip = Hip.position;
                var knee = Knee.position;
                var foot = Foot.position;
                var upper = (knee - hip).magnitude;
                var lower = (foot - knee).magnitude;
                var delta = anchor - hip;
                var length = Mathf.Clamp(delta.magnitude, Mathf.Abs(lower - upper) + .002f, upper + lower - .002f);
                if (upper < .02f || lower < .02f || length < .02f) return;
                var direction = delta.normalized;
                var bend = Vector3.ProjectOnPlane(knee - hip, direction).normalized;
                if (bend.sqrMagnitude < .01f) bend = Vector3.ProjectOnPlane(Vector3.up, direction).normalized;
                var along = (upper * upper - lower * lower + length * length) / (2f * length);
                var desiredKnee = hip + direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
                var restFoot = Foot.rotation;
                Hip.rotation = Quaternion.FromToRotation(knee - hip, desiredKnee - hip) * Hip.rotation;
                Knee.rotation = Quaternion.FromToRotation(Foot.position - Knee.position, hip + direction * length - Knee.position) * Knee.rotation;
                Foot.rotation = restFoot;
            }
        }

        [Serializable]
        internal struct Aperture
        {
            public ExecutorNodes Node;
            public Collider Collider;
            public Vector3 ClosedDimensions, OpenDimensions;

            internal void Apply(bool exposed)
            {
                var dimensions = exposed ? OpenDimensions : ClosedDimensions;
                if (Collider is SphereCollider sphere) sphere.radius = dimensions.x;
                else if (Collider is BoxCollider box) box.size = dimensions;
            }
        }

        public Joint[] Joints;
        public Leg[] Legs;
        public Transform Chassis, Ballast, Body, ModelRoot;
        public Transform Laser, Bombardment, LowerLeftEmitter, LowerRightEmitter;
        public Transform[] Radial, Rings;
        public Quaternion[] RingRest;
        public Collider[] Armor, Nodes;
        public Aperture[] Apertures;
        public Renderer[] HotSurfaces;
        public Renderer[] NodeSurfaces;
        public Vector3 CenterRest;
        public Vector3 BodyLocalRest;
        public Vector3[] FoldedSupport;
        public Quaternion BodyRest;
        private MaterialPropertyBlock _block;
        private bool _collisionEnabled = true;
        private float _displayPower = -1f;
        private ExecutorNodes _displayNodes, _collisionNodes;
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");

        internal void Apply(in ExecutorBossController.Frame frame)
        {
            Chassis.SetPositionAndRotation(frame.Position, frame.Heading);
            Ballast.localRotation = Quaternion.Inverse(frame.Heading) * frame.Roll * frame.Heading;
            Ballast.localPosition = CenterRest - Ballast.localRotation * CenterRest;
            Body.localPosition = BodyLocalRest;
            foreach (var joint in Joints)
            {
                joint.Apply(frame.Fold, frame.Leap, frame.Opening.For(joint.Node));
            }

            Body.rotation = Ballast.rotation * Quaternion.Slerp(frame.Aim, Quaternion.identity, frame.Fold) * BodyRest;
            if (frame.Attack == ExecutorAttack.MechanicalPursuit && frame.Speed > 0f)
            {
                var bob = Mathf.Sin(frame.Age * 14f) * .045f * Mathf.Clamp01(frame.Speed / 4f);
                Body.position += frame.Heading * new Vector3(bob, Mathf.Abs(bob) * .65f, 0f);
            }

            if (frame.Fold < .01f && frame.Leap < .01f)
            {
                for (var index = 0; index < Legs.Length; index++)
                {
                    Legs[index].Plant(frame.Feet.At(index));
                }
            }

            for (var index = 0; index < Rings.Length; index++)
            {
                Rings[index].localRotation = RingRest[index] * Quaternion.AngleAxis(frame.Rotor * (index % 2 == 0 ? 1f : -1.35f), index % 3 == 0 ? Vector3.up : Vector3.forward);
            }

            if (_collisionNodes != frame.OpenNodes)
            {
                foreach (var aperture in Apertures) aperture.Apply((frame.OpenNodes & aperture.Node) != 0);
                _collisionNodes = frame.OpenNodes;
            }

            var collidable = frame.Stage != ExecutorStage.Collapse && frame.Stage != ExecutorStage.Defeated;
            if (collidable != _collisionEnabled)
            {
                _collisionEnabled = collidable;
                foreach (var collider in Armor) collider.enabled = collidable;
                foreach (var collider in Nodes) collider.enabled = collidable;
            }
        }

        internal void Illuminate(in ExecutorBossController.Frame frame)
        {
            _block ??= new MaterialPropertyBlock();
            var power = frame.Stage switch
            {
                ExecutorStage.Idle when !frame.Started => .08f,
                ExecutorStage.Activation => Mathf.Lerp(.08f, 1.4f, Mathf.Clamp01(frame.Age)),
                ExecutorStage.Collapse => Mathf.Max(0f, 1f - frame.Progress) * (1.3f + Mathf.Sin(frame.Age * 19f) * .38f),
                ExecutorStage.Defeated => 0f,
                _ => frame.Phase == ExecutorPhase.Overdrive ? 1.9f : 1f
            };
            var powerChanged = !Mathf.Approximately(_displayPower, power);
            if (powerChanged)
            {
                _displayPower = power;
                _block.SetColor(s_emission, new Color(1f, .019f, .009f) * power);
                foreach (var surface in HotSurfaces) surface.SetPropertyBlock(_block);
            }
            if (!powerChanged && _displayNodes == frame.OpenNodes && frame.OpenNodes == ExecutorNodes.None) return;
            _displayNodes = frame.OpenNodes;
            for (var index = 0; index < NodeSurfaces.Length; index++)
            {
                if (NodeSurfaces[index] == null) continue;
                var open = (frame.OpenNodes & (ExecutorNodes)(1 << index)) != 0;
                // Warm gold is reserved for damageable apertures, not for red threat lamps.
                var emission = open ? new Color(1f, .61f, .10f) * (3.15f + .32f * Mathf.Cos(frame.Clock * 7f))
                    : new Color(1f, .012f, .009f) * (.18f * power);
                _block.SetColor(s_emission, emission);
                NodeSurfaces[index].SetPropertyBlock(_block);
            }
        }

        internal float ContactHeight(Quaternion rotation, Vector3 up)
        {
            var down = Quaternion.Inverse(rotation) * -up;
            var height = 0f;
            foreach (var point in FoldedSupport) height = Mathf.Max(height, Vector3.Dot(point, down));
            return height + .014f;
        }

        internal Vector3 ApertureNormal(int index)
        {
            return index switch
            {
                3 => Bombardment.forward,
                4 => LowerLeftEmitter.forward,
                5 => LowerRightEmitter.forward,
                _ => (Nodes[index].bounds.center - Center).normalized
            };
        }

        internal Vector3 Center => Body.position;
    }

    internal struct ExecutorOpenings
    {
        internal const float OpenThreshold = .79f;
        private float _core, _left, _right, _upper, _lowerLeft, _lowerRight;

        internal float For(ExecutorNodes node) => node switch
        {
            ExecutorNodes.Core => _core, ExecutorNodes.Left => _left, ExecutorNodes.Right => _right,
            ExecutorNodes.Upper => _upper, ExecutorNodes.LowerLeft => _lowerLeft, ExecutorNodes.LowerRight => _lowerRight, _ => 0f
        };

        internal ExecutorNodes Move(ExecutorNodes target, float step)
        {
            _core = MoveNode(_core, target, ExecutorNodes.Core, step);
            _left = MoveNode(_left, target, ExecutorNodes.Left, step);
            _right = MoveNode(_right, target, ExecutorNodes.Right, step);
            _upper = MoveNode(_upper, target, ExecutorNodes.Upper, step * 1.25f);
            _lowerLeft = MoveNode(_lowerLeft, target, ExecutorNodes.LowerLeft, step * 1.25f);
            _lowerRight = MoveNode(_lowerRight, target, ExecutorNodes.LowerRight, step * 1.25f);
            return (_core > OpenThreshold ? ExecutorNodes.Core : 0) | (_left > OpenThreshold ? ExecutorNodes.Left : 0)
                   | (_right > OpenThreshold ? ExecutorNodes.Right : 0) | (_upper > OpenThreshold ? ExecutorNodes.Upper : 0)
                   | (_lowerLeft > OpenThreshold ? ExecutorNodes.LowerLeft : 0) | (_lowerRight > OpenThreshold ? ExecutorNodes.LowerRight : 0);
        }

        private float MoveNode(float value, ExecutorNodes target, ExecutorNodes node, float step)
        {
            return Mathf.MoveTowards(value, (target & node) != 0 ? 1f : 0f, step);
        }
    }
}


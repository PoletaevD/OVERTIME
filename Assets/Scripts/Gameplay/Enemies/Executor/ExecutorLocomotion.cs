using UnityEngine;

namespace Overtime
{
    internal sealed class ExecutorLocomotion
    {
        internal struct Foot
        {
            internal Vector3 Anchor, Origin, Target;
            internal float Clock;
            internal bool Swing;
        }

        internal struct Gait
        {
            internal Foot A, B, C, D;
            internal int NextPair;
            internal Vector3 At(int index) => index switch { 0 => A.Anchor, 1 => B.Anchor, 2 => C.Anchor, _ => D.Anchor };
        }

        internal void ResetFeet(ref ExecutorBossController.Frame frame, ExecutorRig rig)
        {
            frame.Feet = default;
            for (var index = 0; index < 4; index++)
            {
                ref var foot = ref At(ref frame.Feet, index);
                foot.Anchor = Natural(frame, rig, index);
            }
        }

        internal bool Walk(ref ExecutorBossController.Frame frame, Vector3 target, float speed, float dt, ExecutorArena arena, ExecutorRig rig)
        {
            var direction = Vector3.ProjectOnPlane(target - frame.Position, frame.SupportNormal);
            var move = direction.normalized * Mathf.Min(speed * dt, Mathf.Max(0f, direction.magnitude - 3.2f));
            var start = frame.Position;
            frame.Position = arena.Surface(start + move, frame.SupportNormal, 2.4f, out _);
            frame.Speed = (frame.Position - start).magnitude / dt;
            if (move.sqrMagnitude > .0001f)
            {
                frame.Heading = Quaternion.RotateTowards(frame.Heading, Quaternion.LookRotation(direction, frame.SupportNormal), 63f * dt);
            }
            return AnimateFeet(ref frame, arena, rig, dt);
        }

        internal bool AnimateFeet(ref ExecutorBossController.Frame frame, ExecutorArena arena, ExecutorRig rig, float dt)
        {
            var landed = false;
            var swinging = false;
            for (var index = 0; index < 4; index++)
            {
                ref var foot = ref At(ref frame.Feet, index);
                if (!foot.Swing) continue;
                foot.Clock += dt;
                var fraction = Mathf.Clamp01(foot.Clock / .14f);
                foot.Anchor = Vector3.Lerp(foot.Origin, foot.Target, Mathf.SmoothStep(0f, 1f, fraction)) + frame.SupportNormal * (.36f * Mathf.Sin(Mathf.PI * fraction));
                foot.Swing = fraction < 1f;
                swinging |= foot.Swing;
                landed |= !foot.Swing;
            }
            if (swinging) return landed;
            var first = frame.Feet.NextPair;
            var second = 3 - first;
            if (PairError(frame, rig, first, second) < .24f)
            {
                first = 1 - first;
                second = 3 - first;
                if (PairError(frame, rig, first, second) < .24f) return landed;
            }
            StartStep(ref frame, arena, rig, first);
            StartStep(ref frame, arena, rig, second);
            frame.Feet.NextPair = 1 - first;
            return landed;
        }

        private float PairError(in ExecutorBossController.Frame frame, ExecutorRig rig, int first, int second)
        {
            return Mathf.Max(Vector3.Distance(frame.Feet.At(first), Natural(frame, rig, first)), Vector3.Distance(frame.Feet.At(second), Natural(frame, rig, second)));
        }

        private void StartStep(ref ExecutorBossController.Frame frame, ExecutorArena arena, ExecutorRig rig, int index)
        {
            ref var foot = ref At(ref frame.Feet, index);
            foot.Swing = true;
            foot.Clock = 0f;
            foot.Origin = foot.Anchor;
            var lead = Vector3.ProjectOnPlane(frame.Motion.Target - frame.Position, frame.SupportNormal).normalized * Mathf.Min(.27f, frame.Speed * .06f);
            var target = Natural(frame, rig, index) + lead;
            var floor = arena.ProjectToSurface(target, frame.SupportNormal);
            foot.Target = Physics.Raycast(floor + frame.SupportNormal, -frame.SupportNormal, out var surface, 1.6f, 1, QueryTriggerInteraction.Ignore)
                ? surface.point + (target - floor) : target;
        }

        private Vector3 Natural(in ExecutorBossController.Frame frame, ExecutorRig rig, int index) => frame.Position + frame.Heading * rig.Legs[index].RestAnchor;

        private ref Foot At(ref Gait feet, int index)
        {
            switch (index)
            {
                case 0: return ref feet.A;
                case 1: return ref feet.B;
                case 2: return ref feet.C;
                default: return ref feet.D;
            }
        }
    }
}


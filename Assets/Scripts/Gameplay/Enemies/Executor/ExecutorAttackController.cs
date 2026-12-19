using UnityEngine;

namespace Overtime
{
    internal sealed class ExecutorAttackController
    {
        internal struct Motion
        {
            internal Vector3 Start, Target, Normal, Direction, End, BeamStart, BeamEnd;
            internal Vector3 RollCenter, NextNormal, LaunchNormal;
            internal Quaternion StartHeading, LandingHeading;
            internal Vector3 A, B, C, D, E;
            internal float Flash, Radius, RollRemaining, RollContactOffset, NextContactAge;
            internal bool BeamAvailable(int pass, float age) => (Hits & (1 << pass)) == 0 && age >= NextContactAge;

            internal void RegisterBeamContact(int pass, float age)
            {
                Hits |= 1 << pass;
                NextContactAge = age + BeamInterval;
            }
            internal int Pattern, Part, Fired, Hits, Waves;
            internal bool BeamLive, WallImpact, ChargeHit, MagneticShock;
            internal Vector3 Bomb(int index) => index switch { 0 => A, 1 => B, 2 => C, 3 => D, _ => E };
        }

        private readonly ExecutorBossController _boss;
        private readonly ExecutorLocomotion _locomotion;
        private const float BeamInterval = .36f;
        internal const float BeamTurn = .57f;

        internal ExecutorAttackController(ExecutorBossController boss, ExecutorLocomotion locomotion)
        {
            _boss = boss;
            _locomotion = locomotion;
        }

        internal bool IsRoll(ExecutorAttack attack) => attack is ExecutorAttack.RollingCharge or ExecutorAttack.MultiCharge or ExecutorAttack.RollingSlam;
        internal bool IsLeap(ExecutorAttack attack) => attack is ExecutorAttack.CrushingLeap or ExecutorAttack.ChainLeap;
        internal bool IsMobile(ExecutorAttack attack) => IsRoll(attack) || IsLeap(attack) || attack == ExecutorAttack.MechanicalPursuit;

        internal void Plan(ref ExecutorBossController.Frame frame, in ExecutorTuning.AttackSettings settings, int part)
        {
            var player = _boss.Target;
            var up = _boss.Arena.Center.up;
            var targetUp = _boss.PlayerUp;
            var velocity = _boss.PlayerVelocity;
            var predicted = player + Vector3.ClampMagnitude(velocity * .34f, 3.2f);
            var pattern = frame.Motion.Pattern;
            frame.Motion = new Motion { Start = frame.Position, Part = part, Pattern = pattern, Radius = settings.Radius };
            ref var motion = ref frame.Motion;
            motion.Target = predicted;
            motion.Normal = frame.SupportNormal;
            motion.LaunchNormal = frame.SupportNormal;
            motion.StartHeading = frame.Heading;
            if (IsRoll(frame.Attack))
            {
                var normal = frame.SupportNormal;
                motion.Direction = Vector3.ProjectOnPlane(predicted - frame.Position, normal).normalized;
                if (motion.Direction.sqrMagnitude < .01f) motion.Direction = frame.Heading * Vector3.forward;
                motion.RollCenter = _boss.Arena.ProjectToSurface(frame.Position, normal, _boss.Tuning.Radius);
                motion.End = _boss.Arena.RollBoundary(motion.RollCenter, motion.Direction, _boss.Tuning.Radius, out motion.NextNormal);
                motion.RollRemaining = frame.Phase == ExecutorPhase.Overdrive ? _boss.Tuning.OverdriveRollDistance : Vector3.Distance(motion.RollCenter, motion.End);
                motion.Radius = _boss.Tuning.Radius;
                motion.Target = predicted;
            }
            else if (IsLeap(frame.Attack))
            {
                var preferred = frame.Phase == ExecutorPhase.Overdrive ? targetUp : up;
                motion.Target = _boss.Arena.Surface(predicted, preferred, 3.1f, out motion.Normal);
                motion.Start = _boss.Arena.ProjectToSurface(frame.Position, frame.SupportNormal);
                motion.End = motion.Target;
                var travel = Vector3.ProjectOnPlane(motion.Target - motion.Start, motion.Normal);
                if (travel.sqrMagnitude < .1f)
                    travel = Quaternion.FromToRotation(frame.SupportNormal, motion.Normal) * (frame.Heading * Vector3.forward);
                motion.LandingHeading = Quaternion.LookRotation(travel.normalized, motion.Normal);
            }
            else if (frame.Attack == ExecutorAttack.GravityShockwave)
            {
                motion.Target = _boss.Arena.Surface(frame.Position, frame.SupportNormal, 0f, out motion.Normal);
            }
            else if (frame.Attack == ExecutorAttack.EnergyBombardment)
            {
                motion.A = _boss.Arena.Surface(predicted, targetUp, 2.6f, out motion.Normal);
                var axis = Vector3.ProjectOnPlane(frame.Heading * Vector3.right, motion.Normal).normalized;
                if (axis.sqrMagnitude < .01f) axis = Vector3.Cross(motion.Normal, _boss.Arena.Center.forward).normalized;
                if (axis.sqrMagnitude < .01f) axis = Vector3.Cross(motion.Normal, _boss.Arena.Center.right).normalized;
                var forward = Vector3.Cross(motion.Normal, axis);
                var wall = Mathf.Abs(Vector3.Dot(motion.Normal, up)) < .65f;
                if (wall)
                {
                    axis = up;
                    forward = Vector3.Cross(motion.Normal, up);
                }
                motion.B = _boss.Arena.Surface(motion.A + axis * 4.4f + (wall ? forward * 1.2f : Vector3.zero), targetUp, 2.4f, out _);
                motion.C = _boss.Arena.Surface(motion.A - axis * 4.4f - (wall ? forward * 1.2f : Vector3.zero), targetUp, 2.4f, out _);
                motion.D = _boss.Arena.Surface(motion.A + forward * 5.3f + (wall ? up * 6.1f : Vector3.zero), targetUp, 2.4f, out _);
                motion.E = _boss.Arena.Surface(motion.A - forward * 5.3f - (wall ? up * 6.1f : Vector3.zero), targetUp, 2.4f, out _);
            }
        }

        internal void Telegraph(ref ExecutorBossController.Frame frame, float dt)
        {
            var progress = frame.Progress;
            var attack = frame.Attack;
            var up = frame.SupportNormal;
            var aimTarget = IsRoll(attack) ? frame.Motion.Direction
                : attack == ExecutorAttack.GravityShockwave ? _boss.Target - _boss.Rig.Center
                : frame.Motion.Target - _boss.Rig.Center;
            var flat = Vector3.ProjectOnPlane(aimTarget, up);
            if (flat.sqrMagnitude > .025f)
            {
                var facing = Quaternion.LookRotation(flat, up);
                frame.Aim = Quaternion.RotateTowards(frame.Aim, Quaternion.Inverse(frame.Heading) * facing, dt * 220f);
            }

            if (IsLeap(attack))
            {
                frame.Leap = frame.Stage == ExecutorStage.Telegraph ? progress * .23f : Mathf.Lerp(.23f, .34f, progress);
            }
            else if (attack == ExecutorAttack.GravityShockwave)
            {
                frame.Leap = frame.Stage == ExecutorStage.Telegraph ? progress * .17f : Mathf.Lerp(.17f, .4f, progress);
            }

            if (attack == ExecutorAttack.LaserSweep)
            {
                if (frame.Stage == ExecutorStage.Telegraph || progress < .53f)
                {
                    var target = _boss.Target + Vector3.ClampMagnitude(_boss.PlayerVelocity * .18f, 1.7f);
                    frame.Motion.Target = Vector3.MoveTowards(frame.Motion.Target, target, dt * 13f);
                }
                SetBeam(ref frame, 0f, false, 0);
            }
        }

        internal bool Execute(ref ExecutorBossController.Frame frame, in ExecutorTuning.AttackSettings settings, float dt)
        {
            ref var motion = ref frame.Motion;
            motion.Flash = Mathf.MoveTowards(motion.Flash, 0f, dt * 2.6f);
            switch (frame.Attack)
            {
                case ExecutorAttack.LaserSweep:
                    SetBeam(ref frame, frame.Progress, true, settings.Damage);
                    break;
                case ExecutorAttack.RadialBarrage:
                    Barrage(ref frame, settings);
                    break;
                case ExecutorAttack.OverdriveBarrage:
                    Barrage(ref frame, settings);
                    if (frame.Progress >= .53f)
                    {
                        if (motion.Waves == 0)
                        {
                            motion.Waves = 1;
                            BarrageShockwave(ref frame, 17f, settings.Damage, .42f);
                        }
                    }
                    break;
                case ExecutorAttack.GravityShockwave:
                    frame.Leap = Mathf.Lerp(.4f, .89f, Mathf.Clamp01(frame.Progress * 8f));
                    if (motion.Fired == 0)
                    {
                        Impact(ref frame, motion.Target, .85f);
                        _boss.EmitWave(ref frame, motion.Target, motion.Normal, settings.Speed / settings.Execution, settings.Damage);
                    }
                    break;
                case ExecutorAttack.EnergyBombardment:
                    Bombardment(ref frame, settings);
                    break;
                case ExecutorAttack.RollingCharge:
                case ExecutorAttack.MultiCharge:
                case ExecutorAttack.RollingSlam:
                    return Roll(ref frame, settings, dt);
                case ExecutorAttack.MechanicalPursuit:
                    var target = _boss.Target;
                    motion.Target = target;
                    if (frame.Phase == ExecutorPhase.Pursuit && Vector3.Distance(frame.Position, _boss.Arena.Center.position) > 13f)
                    {
                        // Recover an inward roll lane without aimlessly walking straight back to the middle.
                        var center = _boss.Arena.Center.position;
                        var inward = Vector3.ProjectOnPlane(target - center, frame.SupportNormal);
                        target = center + Vector3.ClampMagnitude(inward, 5f);
                    }
                    if (_locomotion.Walk(ref frame, target, _boss.Tuning.WalkSpeed * (frame.Phase == ExecutorPhase.Overdrive ? 1.23f : 1f) * (1f - .8f * Mathf.InverseLerp(.75f, 1f, frame.Progress)), dt, _boss.Arena, _boss.Rig))
                        _boss.Sound(ExecutorCue.Step, frame.Position, .48f);
                    break;
                case ExecutorAttack.CrushingLeap:
                case ExecutorAttack.ChainLeap:
                    Leap(ref frame, settings);
                    break;
            }
            return frame.Progress >= 1f;
        }

        internal void Recover(ref ExecutorBossController.Frame frame, in ExecutorTuning.AttackSettings settings, float dt)
        {
            ref var motion = ref frame.Motion;
            motion.BeamLive = false;
            motion.Flash = Mathf.MoveTowards(motion.Flash, 0f, dt * 1.7f);
            if (IsLeap(frame.Attack))
            {
                frame.Leap = Mathf.Lerp(.80f, 1f, frame.Progress);

            }
            else if (frame.Attack == ExecutorAttack.GravityShockwave)
            {
                frame.Leap = Mathf.MoveTowards(frame.Leap, 1f, dt * 1.2f);

            }
            else if (frame.Attack == ExecutorAttack.OverdriveBarrage && frame.Age >= .13f && motion.Waves < 2)
            {
                motion.Waves = 2;
                BarrageShockwave(ref frame, 24f, Mathf.RoundToInt(settings.Damage * .9f), .56f);
            }
        }

        private void BarrageShockwave(ref ExecutorBossController.Frame frame, float speed, int damage, float shake)
        {
            var origin = _boss.Arena.Surface(frame.Position, frame.SupportNormal, 0f, out var normal);
            _boss.Impact(origin, shake);
            _boss.EmitWave(ref frame, origin, normal, speed, damage);
        }

        private void SetBeam(ref ExecutorBossController.Frame frame, float progress, bool fire, int damage)
        {
            ref var motion = ref frame.Motion;
            var origin = _boss.Rig.Laser.position;
            var center = (motion.Target - origin).normalized;
            if (center.sqrMagnitude < .01f) center = frame.Heading * Vector3.forward;
            var axis = SweepAxis(center, motion.LaunchNormal, frame.Heading, motion.Pattern);
            var turn = frame.Phase == ExecutorPhase.Overdrive ? BeamTurn : 1f;
            var leg = fire ? Mathf.InverseLerp(0f, turn, progress) : 0f;
            var returnLeg = fire ? Mathf.InverseLerp(turn, 1f, progress) : 0f;
            var sweepAngle = Mathf.Lerp(-46f, 46f, Mathf.SmoothStep(0f, 1f, leg - returnLeg));
            var tiltedAxis = Quaternion.AngleAxis(Mathf.Sin(Mathf.PI * returnLeg) * 30f, center) * axis;
            var direction = Quaternion.AngleAxis(sweepAngle, tiltedAxis) * center;
            var length = _boss.ClipBeam(origin, direction);
            motion.BeamStart = origin;
            motion.BeamEnd = origin + direction * length;
            motion.BeamLive = fire;
            // The outgoing and return passes are separate, readable hits. Never use global
            // time buckets: a target entering a beam at the end of one could be hit twice in 8 ms.
            var pass = turn < 1f && progress >= turn ? 1 : 0;
            if (!fire || !motion.BeamAvailable(pass, frame.Age)) return;
            if (_boss.DistanceToPlayer(motion.BeamStart, motion.BeamEnd) <= motion.Radius && _boss.Hurt(damage, origin))
                motion.RegisterBeamContact(pass, frame.Age);
        }

        internal static Vector3 SweepAxis(Vector3 center, Vector3 support, Quaternion heading, int pattern)
        {
            // A world-up spin around a vertical ray doesn't sweep at all. Build an orthogonal
            // frame on the launch surface, including when aiming directly at the opposite deck.
            var up = Vector3.ProjectOnPlane(support, center);
            if (up.sqrMagnitude < .01f) up = Vector3.ProjectOnPlane(heading * Vector3.forward, center);
            if (up.sqrMagnitude < .01f) up = Vector3.ProjectOnPlane(heading * Vector3.right, center);
            up.Normalize();
            var across = Vector3.Cross(center, up).normalized;
            return (pattern % 3) switch { 0 => up, 1 => across, _ => (up + across).normalized };
        }

        private void Barrage(ref ExecutorBossController.Frame frame, in ExecutorTuning.AttackSettings settings)
        {
            ref var motion = ref frame.Motion;
            var wave = motion.Fired;
            if (wave >= settings.Count || frame.Progress < (float)wave / settings.Count) return;
            motion.Fired++;
            motion.Flash = 1f;
            _boss.Sound(ExecutorCue.Volley, _boss.Rig.Center, .76f);
            var up = frame.SupportNormal;
            var center = _boss.Rig.Center;
            var target = _boss.Target + Vector3.ClampMagnitude(_boss.PlayerVelocity * .32f, 3f);
            var aim = (target - center).normalized;
            if (aim.sqrMagnitude < .01f) aim = frame.Heading * Vector3.forward;
            var flat = Vector3.ProjectOnPlane(aim, up).normalized;
            if (flat.sqrMagnitude < .01f) flat = Vector3.ProjectOnPlane(frame.Heading * Vector3.forward, up).normalized;
            var overdrive = frame.Attack == ExecutorAttack.OverdriveBarrage;
            var ringCount = overdrive ? _boss.Tuning.OverdriveRadialSpokes : _boss.Tuning.RadialSpokes;
            var pitch = Mathf.Clamp(Vector3.Dot(aim, up), -.46f, .46f) + (wave % 2 == 0 ? -.07f : .07f);
            var offset = (wave + .5f) * 180f / ringCount * (motion.Pattern % 2 == 0 ? 1f : -1f);
            for (var index = 0; index < ringCount; index++)
            {
                var heading = Quaternion.AngleAxis(index * 360f / ringCount + offset, up) * flat;
                var direction = (heading + up * (pitch + (index % 2 == 0 ? -.06f : .06f))).normalized;
                _boss.Launch(BarrageSocket(direction), direction, settings.Speed, settings.Damage, settings.Radius);
            }

            var axis = Vector3.ProjectOnPlane(_boss.PlayerUp, aim).normalized;
            if (axis.sqrMagnitude < .01f) axis = Vector3.Cross(aim, _boss.Arena.Center.forward).normalized;
            if (axis.sqrMagnitude < .01f) axis = Vector3.Cross(aim, _boss.Arena.Center.right).normalized;
            // Alternating fans cut across the target's surface, then across their jump or gravity-switch route.
            if (wave % 2 != 0) axis = Quaternion.AngleAxis(overdrive ? 72f : 42f, aim) * axis;
            var fanCount = overdrive ? _boss.Tuning.OverdriveFanSpokes : _boss.Tuning.RadialFanSpokes;
            for (var index = 0; index < fanCount; index++)
            {
                var angle = (index - (fanCount - 1) * .5f) * _boss.Tuning.BarrageFanSpacing;
                var source = BarrageSocket(Quaternion.AngleAxis(angle, axis) * aim);
                var direction = Quaternion.AngleAxis(angle, axis) * (target - source).normalized;
                _boss.Launch(source, direction, settings.Speed * 1.12f, settings.Damage, settings.Radius, true);
            }
        }

        private Vector3 BarrageSocket(Vector3 direction)
        {
            var sockets = _boss.Rig.Radial;
            var center = _boss.Rig.Center;
            var source = sockets[0].position;
            var best = Vector3.Dot(source - center, direction);
            for (var index = 1; index < sockets.Length; index++)
            {
                var position = sockets[index].position;
                var bearing = Vector3.Dot(position - center, direction);
                if (bearing <= best) continue;
                source = position;
                best = bearing;
            }
            return source;
        }

        internal float BombProgress(float attackProgress, int index, int count)
        {
            var launch = index * .085f;
            return Mathf.Clamp01((attackProgress - launch) / (BombArrival(index, count) - launch));
        }

        internal float BombArrival(int index, int count) => .96f - (count - 1 - index) * .085f;

        internal Vector3 BombPosition(in Motion motion, int index, float progress)
        {
            var end = motion.Bomb(index) + motion.Normal * .19f;
            return Vector3.Lerp(motion.BeamStart, end, progress) + motion.Normal * (Mathf.Sin(Mathf.PI * progress) * (3.4f + index * .54f));
        }

        private void Bombardment(ref ExecutorBossController.Frame frame, in ExecutorTuning.AttackSettings settings)
        {
            ref var motion = ref frame.Motion;
            if (motion.Fired == 0)
            {
                motion.BeamStart = _boss.Rig.Bombardment.position;
                motion.Fired = 1;
                _boss.Sound(ExecutorCue.Bomb, motion.BeamStart, .9f);
            }
            for (var index = 0; index < Mathf.Min(5, settings.Count); index++)
            {
                if (BombProgress(frame.Progress, index, settings.Count) < 1f || (motion.Hits & (1 << index)) != 0) continue;
                motion.Hits |= 1 << index;
                var point = motion.Bomb(index);
                motion.Flash = 1f;
                _boss.Impact(point, .48f);
                // Adjacent footprints can overlap at wall seams; still present every detonation.
                if (frame.Age >= motion.NextContactAge && Vector3.Distance(_boss.Target, point) <= settings.Radius + _boss.PlayerRadius
                    && _boss.Hurt(settings.Damage, point)) motion.NextContactAge = frame.Age + .24f;
            }
        }

        internal void BeginRoll(ref ExecutorBossController.Frame frame)
        {
            var tuning = _boss.Tuning;
            var cruiseSpeed = frame.Phase == ExecutorPhase.Overdrive ? tuning.OverdriveRollSpeed : tuning.RollSpeed;
            frame.Speed = cruiseSpeed * tuning.RollLaunchFraction;
            frame.Position = frame.Motion.RollCenter - (frame.Heading * Vector3.up) * _boss.Rig.CenterRest.y;
        }

        internal float RollDuration(in ExecutorBossController.Frame frame)
        {
            var tuning = _boss.Tuning;
            var overdrive = frame.Phase == ExecutorPhase.Overdrive;
            var speed = overdrive ? tuning.OverdriveRollSpeed : tuning.RollSpeed;
            return frame.Motion.RollRemaining / speed + speed / tuning.RollAcceleration + (overdrive ? 1f : .2f);
        }

        private bool Roll(ref ExecutorBossController.Frame frame, in ExecutorTuning.AttackSettings settings, float dt)
        {
            ref var motion = ref frame.Motion;
            var tuning = _boss.Tuning;
            var overdrive = frame.Phase == ExecutorPhase.Overdrive;
            var normal = frame.SupportNormal;
            if (overdrive && Vector3.Dot(_boss.PlayerUp, normal) > .84f && motion.RollRemaining > tuning.OverdriveBrakingDistance)
            {
                var bearing = Vector3.ProjectOnPlane(_boss.Target - motion.RollCenter, normal);
                if (bearing.sqrMagnitude > 2.5f && Vector3.Dot(bearing.normalized, motion.Direction) > .12f)
                {
                    var steered = Vector3.RotateTowards(motion.Direction, bearing.normalized, tuning.OverdriveTurnRate * Mathf.Deg2Rad * dt, 0f);
                    motion.Direction = Vector3.ProjectOnPlane(steered, normal).normalized;
                    motion.End = _boss.Arena.RollBoundary(motion.RollCenter, motion.Direction, tuning.Radius, out motion.NextNormal);
                }
            }

            var targetSpeed = overdrive ? tuning.OverdriveRollSpeed : tuning.RollSpeed;
            var acceleration = tuning.RollAcceleration;
            if (overdrive && motion.RollRemaining < tuning.OverdriveBrakingDistance)
            {
                acceleration = targetSpeed * targetSpeed / (2f * tuning.OverdriveBrakingDistance);
                targetSpeed = Mathf.Max(.65f, Mathf.Sqrt(2f * acceleration * motion.RollRemaining));
            }
            frame.Speed = Mathf.MoveTowards(frame.Speed, targetSpeed, acceleration * dt);
            var budget = Mathf.Min(motion.RollRemaining, frame.Speed * dt);
            var stalled = false;
            for (var segment = 0; segment < 4 && budget > .00001f; segment++)
            {
                var start = motion.RollCenter;
                var toEdge = Mathf.Max(0f, Vector3.Dot(motion.End - start, motion.Direction));
                var distance = Mathf.Min(budget, toEdge);
                var axis = Vector3.Cross(frame.SupportNormal, motion.Direction);
                motion.RollCenter += motion.Direction * distance;
                motion.RollRemaining = Mathf.Max(0f, motion.RollRemaining - distance);
                frame.Roll = Quaternion.AngleAxis(distance / tuning.Radius * Mathf.Rad2Deg, axis) * frame.Roll;
                if (!motion.ChargeHit && _boss.DistanceToPlayer(start, motion.RollCenter) <= tuning.Radius)
                {
                    motion.ChargeHit = _boss.Hurt(settings.Damage, motion.RollCenter, motion.Direction * 8f + frame.SupportNormal * 3f);
                    if (motion.ChargeHit) _boss.Impact(motion.RollCenter, .9f);
                }

                budget -= distance;
                if (toEdge > distance + .0002f)
                    break;
                if (!overdrive)
                {
                    motion.WallImpact = true;
                    if (frame.Phase == ExecutorPhase.Pursuit)
                    {
                        motion.MagneticShock = _boss.DropPlayerFromSurface();
                        if (motion.ChargeHit && !motion.MagneticShock)
                            _boss.ShoveFromChargeWall(motion.RollCenter, frame.SupportNormal, motion.NextNormal);
                    }
                    Impact(ref frame, motion.RollCenter - motion.NextNormal * tuning.Radius, tuning.WallImpactShake);
                    stalled = true;
                    break;
                }
                if (motion.NextNormal.sqrMagnitude < .95f || Vector3.Dot(frame.SupportNormal, motion.NextNormal) > .999f)
                {
                    stalled = true;
                    break;
                }
                var rotation = Quaternion.FromToRotation(frame.SupportNormal, motion.NextNormal);
                frame.SupportNormal = motion.NextNormal;
                motion.Direction = Vector3.ProjectOnPlane(rotation * motion.Direction, frame.SupportNormal).normalized;
                motion.End = _boss.Arena.RollBoundary(motion.RollCenter, motion.Direction, tuning.Radius, out motion.NextNormal);
                _boss.Impact(motion.RollCenter - frame.SupportNormal * tuning.Radius, .46f);
            }

            var desiredHeading = Quaternion.LookRotation(motion.Direction, frame.SupportNormal);
            var currentHeading = frame.Heading;
            frame.Heading = Quaternion.RotateTowards(currentHeading, desiredHeading, dt * 760f);
            frame.Roll = frame.Roll * currentHeading * Quaternion.Inverse(frame.Heading);
            var heightAdjustment = _boss.Rig.ContactHeight(frame.Roll * frame.Heading, frame.SupportNormal) - tuning.Radius;
            if (overdrive)
            {
                var alignment = Mathf.InverseLerp(.85f, .995f, Vector3.Dot(frame.Heading * Vector3.up, frame.SupportNormal));
                motion.RollContactOffset = Mathf.MoveTowards(motion.RollContactOffset, Mathf.Clamp(heightAdjustment, -.27f, .43f), dt * 3.4f);
                heightAdjustment = motion.RollContactOffset * alignment;
            }
            frame.Position = motion.RollCenter - (frame.Heading * Vector3.up) * _boss.Rig.CenterRest.y + frame.SupportNormal * heightAdjustment;
            return stalled || motion.RollRemaining <= .0002f;
        }

        internal Vector3 LeapPosition(in Motion motion, float progress)
        {
            var controlHeight = _boss.Tuning.LeapHeight * 4f / 3f;
            var first = motion.Start + motion.LaunchNormal * controlHeight;
            var last = motion.Target + motion.Normal * controlHeight;
            var a = Vector3.Lerp(motion.Start, first, progress);
            var b = Vector3.Lerp(first, last, progress);
            var c = Vector3.Lerp(last, motion.Target, progress);
            return Vector3.Lerp(Vector3.Lerp(a, b, progress), Vector3.Lerp(b, c, progress), progress);
        }

        private void Leap(ref ExecutorBossController.Frame frame, in ExecutorTuning.AttackSettings settings)
        {
            ref var motion = ref frame.Motion;
            var p = frame.Progress;
            frame.Leap = Mathf.Lerp(.34f, .80f, p);
            frame.Aim = Quaternion.Slerp(frame.Aim, Quaternion.identity, Mathf.Clamp01(p * 4f));
            frame.Position = LeapPosition(motion, p);
            frame.Heading = Quaternion.Slerp(motion.StartHeading, motion.LandingHeading, Mathf.SmoothStep(0f, 1f, p));
            frame.SupportNormal = frame.Heading * Vector3.up;
            frame.Speed = (motion.Target - motion.Start).magnitude / settings.Execution;
            if (p < 1f || motion.Fired > 0) return;
            frame.Position = motion.Target;
            frame.SupportNormal = motion.Normal;
            _boss.LandFeet(ref frame);
            Impact(ref frame, motion.Target, _boss.Tuning.LeapLandingShake);
            var shoved = _boss.ShoveFromLanding(motion.Target, motion.Normal, motion.LandingHeading * Vector3.forward, settings.Radius);
            var direct = Vector3.Distance(_boss.Target, motion.Target) <= settings.Radius + _boss.PlayerRadius
                && _boss.Hurt(settings.Damage, motion.Target, shoved ? Vector3.zero : motion.Normal * 5f);
            // The shock front still travels the whole arena; only this impact's victim is spent.
            _boss.EmitWave(ref frame, motion.Target, motion.Normal, settings.Speed, Mathf.RoundToInt(settings.Damage * .65f), direct);
        }

        private void Impact(ref ExecutorBossController.Frame frame, Vector3 point, float force)
        {
            frame.Motion.Fired++;
            frame.Motion.Flash = 1f;
            _boss.Impact(point, force);
        }
    }
}


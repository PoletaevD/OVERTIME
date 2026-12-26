using UnityEngine;

namespace Overtime
{
    internal sealed partial class SecurityEnemy
    {
        internal const string ReturnToSenderModel = "Enemies/Return To Sender";
        internal const float ReturnToSenderLead = .96f;
        internal const float ReturnToSenderRadius = 2.35f;
        private const float SenderReach = 7.4f;
        // Return to Sender is a second-deck-only role. Scale travel, not its warning clock.
        private const float SenderFlightScale = 6f;
        internal const float SenderDashSpeed = 8.6f * SenderFlightScale;
        private const int SenderDamage = 30;

        private ReturnToSenderLook _returnToSender;
        private BoxCollider _senderArena;

        // Both the mark and the shot direction come from the same world snapshot.
        // No real-time coroutine, transform target or persistent damage trigger.
        internal struct ReturnToSenderState
        {
            internal Vector3 Mark;
            internal Vector3 FloorMark;
            internal Vector3 Up;
            internal float CommitAge;
            internal bool BurstCommitted;
        }

        internal bool IsReturnToSender => _returnToSender != null;

        internal static bool CanPlaceReturnToSender(RouteNode node) =>
            node?.Deck >= 2 && node.Room != null && !node.Room.IsQuiet &&
            node.Room.Category is not (RoomCategory.Entry or RoomCategory.Executor) &&
            node.Room.Id is not ("annex-registrar" or DeadAirArena.RoomId);

        internal static void AssignReturnToSender(RouteNode node, SecurityEnemy[] enemies, BoxCollider arena)
        {
            if (!CanPlaceReturnToSender(node) || arena == null) return;
            // Keep the first authored ordinary chassis available to a Reclaim
            // technician. A capsule's spent hull deliberately cannot be serviced.
            var reserveServiceDrone = System.Array.Exists(enemies, actor => actor.Duty == AnnexDuty.Reclaim);
            var originalCount = node.Room.Variants[node.Variant].OriginalCount;
            for (var index = 0; index < originalCount; index++)
            {
                var actor = enemies[index];
                if (actor.Kind != SecurityEnemyKind.Drone || actor.Duty != AnnexDuty.None) continue;
                if (reserveServiceDrone)
                {
                    reserveServiceDrone = false;
                    continue;
                }

                // Do not turn a stock Drone into an invisible attacker if the asset
                // is missing. Keep its original collider, ID and reinforcement slot.
                var visual = Resources.Load<GameObject>(ReturnToSenderModel);
                if (visual != null) actor.ConfigureReturnToSender(visual, arena);
                return;
            }
        }

        internal void ConfigureReturnToSender(GameObject visual, BoxCollider arena)
        {
            if (_returnToSender != null || _kind != SecurityEnemyKind.Drone || Duty != AnnexDuty.None ||
                visual == null || arena == null) return;
            _returnToSender = ReturnToSenderLook.Create(transform, visual);
            if (_returnToSender == null) return;
            _senderArena = arena;
            _wreckEnabled = false;  // A spent capsule has no Surety/Reclaim salvage.
            _presentation?.SetDeployed(false);
            SetReturnToSenderVisibility(_encounterReady && _health.Alive);
        }

        private void SimulateReturnToSender(CapsuleCollider player, Vector3 target, float step)
        {
            if (!_director.HasLivingPlayer || player == null) return;

            var origin = transform.position;
            var up = player.transform.up;
            var delta = target - origin;
            _state.SeesPlayer = InsideSenderArena(target) && !Physics.Linecast(origin, target, _geometry, QueryTriggerInteraction.Ignore);

            if (_state.State == SecurityEnemyState.Aiming)
            {
                // A step only advances the warning; it never retargets it.
                OrientDrone(_state.Sender.Mark - origin, step, _state.Sender.Mark);
                if (_state.PhaseRemaining > 0f) return;
                // The warning freezes its destination. At commit the actual
                // player must still be visible and in this arena.
                if (!_state.SeesPlayer || !InsideSenderArena(target))
                {
                    _state.State = SecurityEnemyState.Moving;
                    _state.DirectionLocked = false;
                    _state.Sender = default;
                    _state.Cooldown = .22f;
                    return;
                }
                _state.State = SecurityEnemyState.Attacking;
                _state.Attacks++;
                return;
            }

            if (_state.State == SecurityEnemyState.Attacking)
            {
                _state.Sender.CommitAge += step;
                var advance = _state.Sender.Mark - origin;
                var distance = advance.magnitude;
                if (distance < .035f)
                {
                    BurstReturnToSender(target);
                    return;
                }

                var intended = Mathf.Min(distance, SenderDashSpeed * step);
                var direction = advance / distance;
                if (Physics.SphereCast(origin, _moveRadius, direction, out var obstruction,
                        intended + .025f, _geometry, QueryTriggerInteraction.Ignore))
                {
                    transform.position = origin + direction * Mathf.Max(0f, obstruction.distance - .025f);
                    BurstReturnToSender(target);
                    return;
                }

                transform.position = origin + direction * intended;
                if (intended >= distance - .005f) BurstReturnToSender(target);
                return;
            }

            if (_state.SeesPlayer && _state.Cooldown <= 0f && delta.sqrMagnitude <= SenderReach * SenderReach &&
                InsideSenderArena(target) && !Physics.SphereCast(origin, _moveRadius, delta.normalized, out _,
                    Mathf.Max(0f, delta.magnitude - .08f), _geometry, QueryTriggerInteraction.Ignore))
            {
                _state.DroneVelocity = Vector3.zero;
                _state.DroneDetourRemaining = 0f;
                _state.State = SecurityEnemyState.Aiming;
                _state.DirectionLocked = true;
                // The attack still targets the capsule center. Project only
                // the visual warning onto the current support surface, once.
                var floorMark = target;
                if (Physics.Raycast(target, -up, out var support, 2.2f, _geometry,
                    QueryTriggerInteraction.Ignore) && Vector3.Dot(support.normal, up) > .72f)
                    floorMark = support.point + up * .045f;
                _state.Sender = new ReturnToSenderState { Mark = target, FloorMark = floorMark, Up = up };
                _state.PhaseRemaining = ReturnToSenderLead;
                _director.Sound(FieldCue.ReturnToSenderWarn, origin);
                return;
            }

            _state.State = SecurityEnemyState.Moving;
            if (!_state.SeesPlayer)
            {
                OrientDrone(PatrolDrone(step, SenderFlightScale), step);
                return;
            }

            // Use the ordinary room patrol volume and geometry avoidance up to the
            // warning. No chase outside the room and no tracking once committed.
            var bounds = _senderArena;
            var approach = bounds == null ? target : bounds.ClosestPoint(target);
            var desired = Vector3.ClampMagnitude((approach - origin) * (1.65f * SenderFlightScale),
                _moveSpeed * SenderFlightScale);
            FlyDrone(desired, step, SenderFlightScale);
            OrientDrone(delta, step, target);
        }

        // Surveillance sockets can have missing or coincident patrol points. Fly a local
        // circuit instead; its waypoint and velocity already rewind with AiState.
        private Vector3 SenderPatrolPoint(int waypoint)
        {
            var offset = ((waypoint + (_rewardId & 3)) % 4) switch
            {
                0 => new Vector3(3.2f, .35f, 0f),
                1 => new Vector3(0f, .85f, 2.6f),
                2 => new Vector3(-3.2f, .35f, 0f),
                _ => new Vector3(0f, .10f, -2.6f)
            };
            return DeploymentPosition + _senderArena.transform.rotation * offset;
        }

        private bool InsideSenderArena(Vector3 point)
        {
            if (_senderArena == null) return false;
            var local = _senderArena.transform.InverseTransformPoint(point) - _senderArena.center;
            var extent = _senderArena.size * .5f;
            return Mathf.Abs(local.x) <= extent.x && Mathf.Abs(local.y) <= extent.y && Mathf.Abs(local.z) <= extent.z;
        }

        internal static bool SenderHasBlastLine(Vector3 origin, Vector3 target, LayerMask geometry)
        {
            if ((target - origin).sqrMagnitude > ReturnToSenderRadius * ReturnToSenderRadius) return false;
            // A door may close on an already moving unit. Casts skip start-inside,
            // so that exceptional obstruction must not let it hurt through a wall.
            if (Physics.CheckSphere(origin, .035f, geometry, QueryTriggerInteraction.Ignore)) return false;
            return !Physics.Linecast(origin, target, geometry, QueryTriggerInteraction.Ignore);
        }

        private void BurstReturnToSender(Vector3 target)
        {
            if (!_health.Alive || _state.State != SecurityEnemyState.Attacking) return;
            var center = transform.position;
            _state.Sender.BurstCommitted = true;
            _state.State = SecurityEnemyState.Dead;
            _state.DeathTime = 0f;
            _state.DirectionLocked = _state.SeesPlayer = false;
            _state.DroneVelocity = Vector3.zero;
            _director.PlayerProjectiles?.ShowRestructuringBurst(center, _state.Sender.Up, ReturnToSenderRadius);
            if (SenderHasBlastLine(center, target, _geometry))
                _director.DamagePlayer(ScaledDamage(SenderDamage), center);

            // Never go through Hit/Projectile or issue a kill reward for a miss,
            // but still let normal encounter accounting see a dead actor.
            _health.ApplyDamage(_health.Current);
            SetHitboxes(false);
            ClearThreatStamps();
        }

        private void SetReturnToSenderVisibility(bool body)
        {
            _returnToSender?.ShowImmediate(body, _encounterReady && _state.Sender.BurstCommitted &&
                _state.DeathTime < ReturnToSenderLook.BurstVisualSeconds);
        }

        private void PresentReturnToSender(float time)
        {
            if (!_encounterReady)
            {
                _returnToSender.ShowImmediate(false, false);
                return;
            }

            var phase = !_health.Alive || _deathCommitted
                ? _state.Sender.BurstCommitted ? SenderVisualPhase.Burst : SenderVisualPhase.Hidden
                : _state.State switch
                {
                    SecurityEnemyState.Aiming => SenderVisualPhase.Draw,
                    SecurityEnemyState.Attacking => SenderVisualPhase.Commit,
                    _ => SenderVisualPhase.Drift
                };
            var progress = phase == SenderVisualPhase.Draw
                ? 1f - Mathf.Clamp01(_state.PhaseRemaining / ReturnToSenderLead)
                : 1f;
            _returnToSender.Present(phase, progress, _state.Sender.CommitAge, _state.DeathTime, time,
                _state.Sender.FloorMark, _state.Sender.Up, _director.ReducedMotion);
        }
    }
}

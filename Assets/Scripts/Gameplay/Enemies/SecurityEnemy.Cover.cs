using UnityEngine;

namespace Overtime
{
    internal enum CoverPhase : byte { None, Approach, Telegraph, Exposed, Return, Hold }
    internal enum SecurityRole : byte { Alone, Pressure, Reposition }

    // Snapshot-valued reservation. There is no independent reservation that could survive rewind.
    internal readonly struct SecurityCoverOption
    {
        internal readonly Collider Blocker;
        internal readonly Vector3 Foot;
        internal readonly Vector3 Side;
        internal readonly Vector3 Up;
        internal readonly float Seconds;
        internal bool Exists => Blocker != null && Blocker.enabled && Blocker.gameObject.activeInHierarchy;
        internal SecurityCoverOption(Collider blocker, Vector3 foot, Vector3 side, Vector3 up, float seconds)
        {
            Blocker = blocker;
            Foot = foot;
            Side = side;
            Up = up;
            Seconds = seconds;
        }
    }

    internal struct SecurityCoverState
    {
        internal SecurityCoverOption Choice;
        internal CoverPhase Phase;
        internal Vector3 Waypoint;
        internal float Concern;
        internal float ProbeDelay;
        internal float Timer;
        internal float Lean;
        internal float RecentPressure;
        internal float ValidateDelay;
        internal uint Shots;
        internal uint Picks;
        internal uint ExposureStart;
        internal Vector3 Offset => Choice.Side * (Lean * SecurityEnemy.CoverLeanMetres);
    }

    /// <summary>A room evaluates roles/reservations on demand from its live actors, never globally.</summary>
    internal sealed class SecurityTactics
    {
        private readonly SecurityEnemy[] _members;

        internal SecurityTactics(SecurityEnemy[] members) => _members = members;

        internal SecurityRole RoleFor(SecurityEnemy requester)
        {
            SecurityEnemy anchor = null;
            var count = 0;
            foreach (var member in _members)
            {
                if (!member.CanTakeTacticalRole) continue;
                count++;
                if (!member.CanMaintainPressure) continue;
                if (anchor == null || member.TacticalKey < anchor.TacticalKey) anchor = member;
            }
            if (count < 2 || anchor == null) return SecurityRole.Alone;
            return requester == anchor ? SecurityRole.Pressure : SecurityRole.Reposition;
        }

        internal bool IsTaken(SecurityEnemy requester, Vector3 foot)
        {
            foreach (var other in _members)
                if (other != requester && other.CanTakeTacticalRole && other.ReservesCoverNear(foot))
                    return true;
            return false;
        }
    }

    internal sealed partial class SecurityEnemy
    {
        internal const float CoverLeanMetres = .46f;
        private const float CoverTelegraph = .26f;
        private const float CoverExposure = .70f;
        private const float CoverArrive = .12f;
        private const float CoverRadius = 6.6f;
        private static readonly Collider[] s_coverHits = new Collider[32]; // Main-thread simulation only.
        private SecurityTactics _tactics;
        private BoxCollider _coverBody;
        private BoxCollider _coverUpper;
        private Vector3 _coverBodyCenter;
        private Vector3 _coverBodySize;
        private Vector3 _coverWeakRest;
        internal Vector3 CoverOffset => _state.Cover.Offset;
        internal CoverPhase CurrentCoverPhase => _state.Cover.Phase;
        internal Vector3? ReservedCoverFoot => _state.Cover.Choice.Exists ? _state.Cover.Choice.Foot : null;
        internal uint CoverShots => _state.Cover.Shots;
        internal uint CoverChoices => _state.Cover.Picks;
        internal uint SurfaceChoices => _state.Goap.SurfaceChoices;
        internal uint SurfaceTraversals => _state.Goap.SurfaceTraversals;
        internal uint SurfaceShots => _state.Goap.SurfaceShots;
        internal int TacticalKey => _rewardId;
        internal bool CanTakeTacticalRole => _encounterReady && !_deathCommitted && _health.Alive &&
            UsesGoap && _state.Goap.ContactRemaining > 0f;
        internal bool CanMaintainPressure => _state.SeesPlayer && (_enforcer != null || _state.Magazine > 0) &&
            (_state.Cover.RecentPressure > 0f || _state.State is SecurityEnemyState.Aiming or SecurityEnemyState.Attacking);

        internal void BindSecurityTactics(SecurityTactics tactics) => _tactics = tactics;

        internal bool ReservesCoverNear(Vector3 foot) => _state.Cover.Choice.Exists &&
            _state.Cover.Phase != CoverPhase.None && (_state.Cover.Choice.Foot - foot).sqrMagnitude < 1.22f * 1.22f;

        private void InitializeCoverHitbox()
        {
            if (_coverUpper != null || Kind != SecurityEnemyKind.Guard || _presentation?.GuardRig == null ||
                _body is not BoxCollider box) return;
            _coverBody = box;
            _coverBodyCenter = box.center;
            _coverBodySize = box.size;
            if (_weakPoint != null) _coverWeakRest = _weakPoint.transform.localPosition;
            var hitbox = new GameObject("Peek torso (temporal hit proxy)") { layer = box.gameObject.layer };
            hitbox.transform.SetParent(box.transform, false);
            _coverUpper = hitbox.AddComponent<BoxCollider>();
            _coverUpper.isTrigger = box.isTrigger;
            _coverUpper.enabled = false;
        }

        private void ApplyCoverHitboxes(bool alive)
        {
            if (_coverUpper == null) return;
            var offset = CoverOffset;
            var leaning = alive && offset.sqrMagnitude > .0001f;
            _coverUpper.enabled = leaning;
            if (!leaning)
            {
                _coverBody.center = _coverBodyCenter;
                _coverBody.size = _coverBodySize;
                if (_weakPoint != null && _weakPoint.transform != _coverBody.transform)
                    _weakPoint.transform.localPosition = _coverWeakRest;
                return;
            }

            var torsoPivot = _coverBodyCenter + Vector3.up * (_coverBodySize.y * .04f);
            var torsoShift = _coverBody.transform.InverseTransformVector(offset * .76f);
            var roll = -Vector3.Dot(offset, transform.right) * 32f;
            _coverUpper.transform.localPosition = torsoPivot + torsoShift;
            _coverUpper.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
            _coverUpper.center = Vector3.up * (_coverBodySize.y * .23f);
            _coverUpper.size = new Vector3(_coverBodySize.x * .92f, _coverBodySize.y * .48f, _coverBodySize.z * .89f);
            _coverBody.size = new Vector3(_coverBodySize.x, _coverBodySize.y * .58f, _coverBodySize.z);
            _coverBody.center = _coverBodyCenter - Vector3.up * (_coverBodySize.y * .21f);
            if (_weakPoint != null && _weakPoint.transform != _coverBody.transform)
                _weakPoint.transform.localPosition = _coverWeakRest +
                    _weakPoint.transform.parent.InverseTransformVector(offset * .94f);
        }

        private SecurityCoverOption SenseCover(Vector3 target, SecurityRole role, out Vector3 first)
        {
            first = default;
            if (_coverUpper == null || _state.Cover.ProbeDelay > 0f) return default;
            _state.Cover.ProbeDelay = .54f + (_rewardId & 7) * .047f;
            var position = transform.position;
            var speed = Mathf.Max(.1f, _moveSpeed);
            var up = IsMagneticallyMounted ? transform.up : Vector3.up;
            var count = Physics.OverlapSphereNonAlloc(position, CoverRadius, s_coverHits, _geometry, QueryTriggerInteraction.Ignore);
            var best = default(SecurityCoverOption);
            var bestCost = float.PositiveInfinity;
            for (var index = 0; index < count; index++)
            {
                var blocker = s_coverHits[index];
                s_coverHits[index] = null;
                if (blocker == null || blocker.attachedRigidbody != null || !blocker.transform.IsChildOf(transform.parent))
                    continue;

                var bounds = blocker.bounds;
                var forward = Vector3.ProjectOnPlane(target - bounds.center, up);
                if (forward.sqrMagnitude < .35f) continue;
                forward.Normalize();
                var right = Vector3.Cross(up, forward);
                var halfWidth = Extent(bounds.extents, right);
                var halfHeight = Extent(bounds.extents, up);
                var halfDepth = Extent(bounds.extents, forward);
                if (halfWidth < .36f || halfWidth > 3.2f || halfHeight < .37f || halfHeight > 2.4f || halfDepth > 2.8f)
                    continue;

                for (var side = -1; side <= 1; side += 2)
                {
                    var displace = right * side;
                    var foot = bounds.center - forward * (halfDepth + _moveRadius + .09f) +
                        displace * (halfWidth - .17f);
                    foot = position + Vector3.ProjectOnPlane(foot - position, up);
                    var path = foot - position;
                    if (path.sqrMagnitude > CoverRadius * CoverRadius || (_tactics?.IsTaken(this, foot) ?? false)) continue;
                    var stance = new SecurityCoverOption(blocker, foot, displace, up, 0f);
                    if (!PeekIsUseful(stance, target)) continue;

                    var angle = Vector3.Angle(Vector3.ProjectOnPlane(position - target, up), Vector3.ProjectOnPlane(foot - target, up));
                    if (role == SecurityRole.Reposition && _state.Cover.Concern <= 0f && angle < 13f) continue;
                    var overhead = TacticalRangePenalty(Vector3.Distance(foot, target)) +
                        (role == SecurityRole.Reposition ? Mathf.Lerp(.55f, 0f, Mathf.InverseLerp(13f, 70f, angle)) : 0f);
                    if (overhead + path.magnitude / speed >= bestCost ||
                        !TryCoverRoute(position, stance, out var waypoint, out var distance)) continue;
                    var cost = overhead + distance / speed;
                    if (cost >= bestCost) continue;
                    first = waypoint;
                    bestCost = cost;
                    best = new SecurityCoverOption(blocker, foot, displace, up, cost);
                }
            }

            return best;
        }

        private static float Extent(Vector3 extents, Vector3 direction) =>
            extents.x * Mathf.Abs(direction.x) + extents.y * Mathf.Abs(direction.y) + extents.z * Mathf.Abs(direction.z);

        private bool PeekIsUseful(in SecurityCoverOption option, Vector3 known)
        {
            if (!option.Exists) return false;
            var tangent = Vector3.ProjectOnPlane(known - option.Foot, option.Up);
            if (tangent.sqrMagnitude < .25f) return false;
            var basis = Quaternion.LookRotation(tangent, option.Up);
            var body = new Pose(option.Foot, basis);
            if (Vector3.Dot(option.Up, Vector3.up) < .96f &&
                (_magneticProbe == null || !_magneticProbe.Valid(body, false))) return false;
            var chest = body.position + body.rotation * Vector3.Scale(_attackOrigin, transform.lossyScale);
            var side = option.Side * CoverLeanMetres;
            var torsoRadius = Mathf.Min(.24f, _moveRadius * .57f);
            if (!Physics.Linecast(chest, known, out var cover, _geometry, QueryTriggerInteraction.Ignore) ||
                cover.collider != option.Blocker ||
                !Physics.Linecast(chest + option.Up * .34f, known, out var headCover, _geometry, QueryTriggerInteraction.Ignore) ||
                headCover.collider != option.Blocker ||
                Physics.SphereCast(chest, torsoRadius, side.normalized, out _, side.magnitude,
                    _geometry, QueryTriggerInteraction.Ignore)) return false;
            return GuardCanFireAtRailPose(body, known, side, validateMuzzle: true);
        }

        private bool PeekFootCanReach(Vector3 origin, Vector3 foot, Vector3 up)
        {
            if ((foot - origin).sqrMagnitude <= CoverArrive * CoverArrive) return true;
            if (Vector3.Dot(up, Vector3.up) >= .96f) return CanCrossGround(origin, foot);
            if (_magneticProbe == null) return false;
            var delta = foot - origin;
            var rotation = Quaternion.LookRotation(delta, up);
            if (!_magneticProbe.CanTurn(new Pose(origin, transform.rotation), rotation)) return false;
            var samples = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / .26f));
            for (var i = 1; i <= samples; i++)
                if (!_magneticProbe.Valid(new Pose(Vector3.Lerp(origin, foot, i / (float)samples), rotation), false)) return false;
            return true;
        }

        private bool TryCoverRoute(Vector3 from, in SecurityCoverOption option, out Vector3 waypoint, out float length)
        {
            var foot = option.Foot;
            waypoint = foot;
            length = Vector3.Distance(from, foot);
            if (length <= CoverArrive) return true;
            if (Vector3.Dot(option.Up, Vector3.up) < .96f) return PeekFootCanReach(from, foot, option.Up);
            if (CanWalkFloorRoute(from, foot)) return true;

            var tail = 0f;
            bool LastLeg(Vector3 corner, Vector3 end)
            {
                tail = Vector3.Distance(corner, end);
                return tail <= 1.1f && (tail <= .01f || CanWalkFloorRoute(corner, end));
            }
            if (!_guardNavigation.TryFiringRoute(from, foot, _moveRadius, _geometry,
                    LastLeg, CanWalkFloorRoute, out waypoint, out length)) return false;
            length += tail;
            return true;
        }

        private void PickCover(in SecurityCoverOption option, Vector3 waypoint)
        {
            ref var state = ref _state.Cover;
            if (!state.Choice.Exists || (state.Choice.Foot - option.Foot).sqrMagnitude > .03f)
                state.Picks++;
            state.Choice = option;
            state.Waypoint = waypoint;
            state.Phase = CoverPhase.Approach;
            state.Timer = 0f;
        }

        private void ReleaseCover()
        {
            _state.Cover.Choice = default;
            _state.Cover.Lean = 0f;
            _state.Cover.Phase = CoverPhase.None;
        }

        private void CoverAbort()
        {
            ref var state = ref _state.Cover;
            if (state.Lean > .0001f)
            {
                state.Phase = CoverPhase.Return;
                state.Timer = -1f;
                return;
            }
            state.Phase = CoverPhase.None;
            state.Choice = default;
            state.ProbeDelay = Mathf.Max(.48f, state.ProbeDelay);
            _state.Goap.Replan = 0f;
        }

        private bool RunCover(Vector3 liveTarget, float step)
        {
            ref var state = ref _state.Cover;
            if (state.Phase == CoverPhase.None) return false;
            var known = _state.Goap.LastContact;
            if (state.Phase != CoverPhase.Return && (!state.Choice.Exists || _state.Goap.ContactRemaining <= 0f ||
                !_director.HasLivingPlayer || (_tactics?.IsTaken(this, state.Choice.Foot) ?? false)))
            {
                CoverAbort();
                if (state.Phase == CoverPhase.None) return false;
            }

            state.ValidateDelay -= step;
            var option = state.Choice;
            switch (state.Phase)
            {
                case CoverPhase.Approach:
                    var delta = option.Foot - transform.position;
                    if (delta.sqrMagnitude <= CoverArrive * CoverArrive)
                    {
                        if (!PeekIsUseful(option, known)) { CoverAbort(); return false; }
                        TurnToward(known - transform.position, step);
                        state.Phase = CoverPhase.Telegraph;
                        state.Timer = CoverTelegraph;
                        state.ExposureStart = _state.Attacks;
                    }
                    else
                    {
                        var position = transform.position;
                        var leg = state.Waypoint - position;
                        var next = position + Vector3.ClampMagnitude(leg, _moveSpeed * step * 6f);
                        if (leg.sqrMagnitude <= CoverArrive * CoverArrive || !PeekFootCanReach(position, next, option.Up) ||
                            MovesIntoNeighbor(position, next))
                        {
                            if (!TryCoverRoute(position, option, out state.Waypoint, out _)) { CoverAbort(); return false; }
                            leg = state.Waypoint - position;
                        }
                        var move = Vector3.ClampMagnitude(leg, _moveSpeed * step);
                        if (MovesIntoNeighbor(position, position + move))
                        {
                            CoverAbort();
                            return false;
                        }
                        if (Vector3.Dot(option.Up, Vector3.up) > .96f)
                        {
                            if (!TryMove(move, step)) { CoverAbort(); return false; }
                        }
                        else
                        {
                            transform.SetPositionAndRotation(transform.position + move, Quaternion.LookRotation(leg, option.Up));
                        }
                        TurnToward(leg, step);
                        _state.State = SecurityEnemyState.Moving;
                    }
                    return true;

                case CoverPhase.Telegraph:
                    if (state.ValidateDelay <= 0f)
                    {
                        state.ValidateDelay = .065f;
                        if (!PeekIsUseful(option, known)) { CoverAbort(); return true; }
                    }
                    state.Timer -= step;
                    SetCoverLean(1f, step, CoverTelegraph);
                    TurnToward(known - AttackOrigin, step, trackPlayer: true);
                    _state.State = SecurityEnemyState.Aiming;
                    if (state.Timer <= 0f)
                    {
                        var peek = new Pose(transform.position, transform.rotation);
                        if (!PeekIsUseful(option, known) || !GuardCanFireAtRailPose(peek, liveTarget, CoverOffset, validateMuzzle: true))
                        {
                            CoverAbort();
                            return true;
                        }
                        state.Phase = CoverPhase.Exposed;
                        state.Timer = CoverExposure;
                    }
                    return true;

                case CoverPhase.Exposed:
                    state.Timer -= step;
                    var pose = new Pose(transform.position, transform.rotation);
                    if (state.Timer <= 0f || (_state.Attacks > state.ExposureStart && _state.ShotsRemaining == 0) ||
                        !GuardCanFireAtRailPose(pose, liveTarget, CoverOffset, validateMuzzle: true))
                    {
                        state.Phase = CoverPhase.Return;
                        state.Timer = 0f;
                        _state.ShotsRemaining = 0;
                        return true;
                    }
                    RememberGoapContact(liveTarget);
                    _state.SeesPlayer = true;
                    SimulateGuard(_presentation.GuardRig, liveTarget, sawPlayer: true, step, fromCover: true);
                    if (_state.Attacks > state.ExposureStart) state.RecentPressure = 1.15f;
                    return true;

                case CoverPhase.Return:
                    SetCoverLean(0f, step, .20f);
                    if (state.Lean <= .0001f)
                    {
                        if (state.Timer < 0f || !PeekIsUseful(option, known)) CoverAbort();
                        else
                        {
                            state.Phase = CoverPhase.Hold;
                            state.Timer = .51f + (_rewardId & 7) * .048f;
                        }
                    }
                    return true;

                case CoverPhase.Hold:
                    state.Timer -= step;
                    _state.State = _state.ReloadRemaining > 0f ? SecurityEnemyState.Reloading : SecurityEnemyState.Recovering;
                    if (state.Timer <= 0f)
                    {
                        if (_state.ReloadRemaining > 0f) return true;
                        if (!PeekIsUseful(option, known)) CoverAbort();
                        else
                        {
                            state.Phase = CoverPhase.Telegraph;
                            state.Timer = CoverTelegraph;
                            state.ExposureStart = _state.Attacks;
                        }
                    }
                    return true;
            }

            return false;
        }

        private void SetCoverLean(float target, float delta, float seconds)
        {
            _state.Cover.Lean = Mathf.MoveTowards(_state.Cover.Lean, target, delta / seconds);
            ApplyCoverHitboxes(true);
        }
    }
}

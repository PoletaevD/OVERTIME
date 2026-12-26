using System;
using UnityEngine;

namespace Overtime
{
    internal enum WeaponModStage : byte
    {
        Applied,
        Tick,
        Discharged
    }

    internal readonly struct WeaponModContact
    {
        internal readonly WeaponPayload Payload;
        internal readonly WeaponModStage Stage;
        internal readonly Vector3 Point;
        internal readonly Vector3 Normal;
        internal readonly Vector3 EndPoint;
        internal readonly float Radius;

        internal WeaponModContact(WeaponPayload payload, WeaponModStage stage, Vector3 point, Vector3 normal, Vector3 endPoint = default, float radius = 0f)
        {
            Payload = payload;
            Stage = stage;
            Point = point;
            Normal = normal;
            EndPoint = endPoint;
            Radius = radius;
        }
    }

    // One world-clock ledger. No coroutine or wall-clock callback can survive a rewound branch.
    internal sealed class WeaponModEffects
    {
        internal const float ThermicInterval = 0.34f;
        internal const int ThermicTicks = 3;
        internal const float ThermicDamageMultiplier = 2f;
        internal const float ArcSecondaryFraction = .50f;
        internal const float StasisCooldown = 3.25f;
        internal const float EchoDelay = 0.62f;
        private const float Clearance = 0.055f;
        private const int EffectCapacity = 32;
        private const int VisualCapacity = 12;

        private readonly TemporalDirector _director;
        private readonly Effect[] _live = new Effect[EffectCapacity];
        private readonly Effect[] _history;
        private readonly Cue[] _cues = new Cue[VisualCapacity];
        private readonly Cue[] _cueHistory;
        private readonly RaycastHit[] _hits = new RaycastHit[48];
        private readonly Collider[] _overlaps = new Collider[24];
        private readonly WeaponModVisuals _visuals;
        private AmmoStatusInk _statusInk;
        private int _active, _visible;

        internal int ActiveCount => _active;

        internal bool HasStasisOn(ICombatDamageable target)
        {
            if (target == null || !target.Health.Alive) return false;
            foreach (var effect in _live)
                if (effect.Active && effect.Payload == WeaponPayload.Stasis && ReferenceEquals(effect.Target, target)) return true;
            return false;
        }

        internal float ThermicRemaining(ICombatDamageable target)
        {
            if (target == null || !target.Health.Alive) return 0f;
            foreach (var effect in _live)
                if (effect.Active && effect.Payload == WeaponPayload.Thermic && ReferenceEquals(effect.Target, target))
                    return effect.Timer.TimeRemaining;
            return 0f;
        }

        internal WeaponModEffects(TemporalDirector director, int historySize)
        {
            _director = director;
            _history = new Effect[EffectCapacity * historySize];
            _cueHistory = new Cue[VisualCapacity * historySize];
            _visuals = new WeaponModVisuals(director.transform, VisualCapacity);
        }

        internal void Contact(WeaponPayload payload, float magnitude, ICombatDamageable target, Collider collider, Vector3 point, Vector3 normal, Vector3 incoming, float damage, WeaponModTier tier = WeaponModTier.I)
        {
            if (!_director.CanDamageWorld || collider == null || collider.TryGetComponent<CombatShield>(out _) ||
                payload is WeaponPayload.None or WeaponPayload.Cryo || target == null || damage <= 0f)
            {
                return;
            }

            var outward = normal.sqrMagnitude > 0.5f ? normal.normalized : -incoming.normalized;
            if (outward.sqrMagnitude < 0.5f)
            {
                outward = Vector3.up;
            }

            var origin = new SurfacePoint(collider.transform, point, outward);
            switch (payload)
            {
                case WeaponPayload.Thermic:
                    if (target.Health.Alive && Insert(payload, target, collider, origin, ThermicDamageMultiplier * Mathf.Min(12f, damage * Mathf.Clamp(magnitude, 0.35f, WeaponModTiers.ByRank(tier,.45f,.57f,.70f)) / ThermicTicks), 0f, ThermicInterval, ThermicTicks))
                    {
                        Publish(payload, WeaponModStage.Applied, origin, 0.24f);
                    }
                    break;
                case WeaponPayload.Stasis:
                    if (target.Health.Alive && target is (SecurityEnemy or ExecutorBossController) &&
                        Insert(payload, target, collider, origin, 0f, 0f, StasisCooldown, 1))
                    {
                        var duration = Mathf.Clamp(magnitude, 1.7f, WeaponModTiers.ByRank(tier,2.1f,2.36f,2.60f));
                        if (target is SecurityEnemy enemy)
                        {
                            enemy.ApplyChill(duration, WeaponPayload.Stasis);
                        }
                        else if (target is ExecutorBossController boss)
                        {
                            boss.ApplyChill(duration, WeaponPayload.Stasis);
                        }

                        Publish(payload, WeaponModStage.Applied, origin, 0.38f);
                    }
                    break;
                case WeaponPayload.Arc:
                    if (target is (SecurityEnemy or ExecutorBossController) &&
                        FindNext(origin.Position, target, Mathf.Clamp(magnitude, 4.5f, WeaponModTiers.ByRank(tier,6f,7.25f,8.50f)), null, out var link))
                    {
                        // This dose is half of the already-resolved primary body hit. The recipient
                        // still resolves its own one armor/protection gate, and cannot fire another arc.
                        if (SecondaryHit(link.Target, link.Hit, link.Point, damage * ArcSecondaryFraction, payload) > 0f)
                        {
                            Publish(payload, WeaponModStage.Discharged, new SurfacePoint(null, point, outward), 0.20f, link.Point);
                        }
                    }
                    break;
                case WeaponPayload.Phase:
                    Publish(payload, WeaponModStage.Applied, new SurfacePoint(null, point, outward), 0.23f, origin.Position + incoming * 0.5f);
                    break;
                case WeaponPayload.Echo:
                    if (Insert(payload, target, collider, origin, Mathf.Min(48f, damage * 0.52f), Mathf.Clamp(magnitude, 2.4f, WeaponModTiers.ByRank(tier,3.20f,3.85f,4.50f)), EchoDelay, 1))
                    {
                        Publish(payload, WeaponModStage.Applied, origin, EchoDelay);
                    }
                    break;
            }
        }

        private bool Insert(WeaponPayload payload, ICombatDamageable target, Collider hit, in SurfacePoint origin, float damage, float radius, float delay, int count)
        {
            var empty = -1;
            for (var index = 0; index < _live.Length; index++)
            {
                ref var effect = ref _live[index];
                if (!effect.Active)
                {
                    if (empty < 0) empty = index;
                    continue;
                }

                // Repeated shots do not refresh, stack or replace a contact in flight.
                if (effect.Payload == payload && ReferenceEquals(effect.Target, target))
                {
                    return false;
                }
            }

            if (empty < 0)
            {
                return false;
            }

            _live[empty] = new Effect(payload, target, hit, origin, damage, radius, new WeaponModTimer(delay, count));
            _active++;
            _director.InvalidateWorldFrame();
            return true;
        }

        internal void Simulate(float step)
        {
            if (!_director.CanDamageWorld)
            {
                return;
            }

            if (_visible > 0)
            {
                for (var index = 0; index < _cues.Length; index++)
                {
                    if (_cues[index].Remaining <= 0f) continue;
                    _cues[index].Remaining -= step;
                    if (_cues[index].Remaining <= 0f) _visible--;
                }
            }

            if (_active == 0)
            {
                return;
            }

            for (var index = 0; index < _live.Length; index++)
            {
                ref var effect = ref _live[index];
                if (!effect.Active)
                {
                    continue;
                }

                if (effect.Payload != WeaponPayload.Echo && !effect.Target.Health.Alive)
                {
                    effect = default;
                    _active--;
                    continue;
                }

                if (!effect.Timer.Advance(step))
                {
                    continue;
                }

                switch (effect.Payload)
                {
                    case WeaponPayload.Thermic:
                        // Already on the host. This is not a new ray fired from the player.
                        var body = Body(effect.Target, effect.Origin.Position) ?? effect.Hit;
                        if (body != null && body.enabled && SecondaryHit(effect.Target, body, effect.Origin.Position, effect.Damage, effect.Payload) > 0f)
                        {
                            Publish(effect.Payload, WeaponModStage.Tick, effect.Origin, 0.20f);
                        }
                        break;
                    case WeaponPayload.Echo:
                        Discharge(effect);
                        break;
                }

                if (!effect.Timer.Active)
                {
                    effect = default;
                    _active--;
                }
            }
        }

        private void Discharge(in Effect effect)
        {
            Physics.SyncTransforms();
            var center = effect.Origin.Position;
            Publish(WeaponPayload.Echo, WeaponModStage.Discharged, new SurfacePoint(null, center, effect.Origin.Direction), 0.28f, radius: effect.Radius);
            var host = effect.Target;
            if (Visible(center, null, host, effect.Radius, out var primary))
            {
                SecondaryHit(host, primary.Hit, primary.Point, effect.Damage, WeaponPayload.Echo);
            }

            ICombatDamageable previous = null;
            // Keep the splash modest even in a tight crowd. It never chains.
            for (var index = 0; index < 2; index++)
            {
                if (!FindNext(center, host, effect.Radius, previous, out var next))
                {
                    break;
                }

                var falloff = Mathf.Lerp(0.60f, 0.32f, next.Distance / effect.Radius);
                SecondaryHit(next.Target, next.Hit, next.Point, effect.Damage * falloff, WeaponPayload.Echo);
                previous = next.Target;
            }
        }

        private float SecondaryHit(ICombatDamageable target, Collider hit, Vector3 point, float damage, WeaponPayload payload)
        {
            // Damage still goes through armor, ordinary reward gates and temporal constraints.
            return _director.DamageTarget(target, hit, damage, out _, point: point, tint: WeaponModCatalog.Color(payload)).PreciseAmount;
        }

        private bool FindNext(Vector3 origin, ICombatDamageable source, float range, ICombatDamageable skip, out ContactHit closest)
        {
            var best = range;
            var found = false;
            closest = default;
            foreach (var actor in _director.WorldActors)
            {
                if (actor is not ICombatDamageable target || ReferenceEquals(target, source) || ReferenceEquals(target, skip))
                {
                    continue;
                }

                if (Visible(origin, source, target, best, out var contact)
                    && (!found || contact.Distance < best - 0.0001f || target.RewardId < closest.Target.RewardId))
                {
                    found = true;
                    closest = contact;
                    best = contact.Distance;
                }
            }

            return found;
        }

        private bool Visible(Vector3 origin, ICombatDamageable source, ICombatDamageable target, float range, out ContactHit impact)
        {
            impact = default;
            if (!target.Health.Alive || Body(target, origin) is not { enabled: true } body)
            {
                return false;
            }

            var delta = body.bounds.center - origin;
            var distance = delta.magnitude;
            if (distance > range || distance < 0.0001f)
            {
                return false;
            }

            var overlaps = Physics.OverlapSphereNonAlloc(origin, 0.009f, _overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (overlaps == _overlaps.Length)
            {
                return false;
            }

            for (var index = 0; index < overlaps; index++)
            {
                var contact = _overlaps[index];
                if (contact != null && !Ignored(contact, source) && !ReferenceEquals(contact.GetComponentInParent<ICombatDamageable>(), target))
                {
                    return false;
                }

                if (contact != null && contact.TryGetComponent<CombatShield>(out _))
                {
                    return false;
                }
            }

            var count = Physics.RaycastNonAlloc(origin, delta / distance, _hits, distance + 0.003f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == _hits.Length)
            {
                return false;
            }

            var near = float.PositiveInfinity;
            var selected = default(RaycastHit);
            for (var index = 0; index < count; index++)
            {
                var hit = _hits[index];
                if (hit.collider != null && !Ignored(hit.collider, source) &&
                    (hit.distance < near || hit.distance == near && hit.collider.TryGetComponent<CombatShield>(out _)))
                {
                    selected = hit;
                    near = hit.distance;
                }
            }

            if (selected.collider == null || selected.collider.TryGetComponent<CombatShield>(out _) ||
                !ReferenceEquals(selected.collider.GetComponentInParent<ICombatDamageable>(), target))
            {
                return false;
            }

            impact = new ContactHit(target, selected.collider, selected.point, distance);
            return true;
        }

        private bool Ignored(Collider collider, ICombatDamageable source)
        {
            if (collider.TryGetComponent<CombatShield>(out _))
            {
                return false;
            }

            return collider == _director.PlayerCapsule || source != null &&
                ReferenceEquals(collider.GetComponentInParent<ICombatDamageable>(), source);
        }

        private static Collider Body(ICombatDamageable target, Vector3 origin) => target switch
        {
            SecurityEnemy { EncounterReady: true } enemy => enemy.Body,
            ExecutorBossController boss when boss.State.Started => boss.BlastHitbox(origin),
            _ => null
        };

        private void Publish(WeaponPayload payload, WeaponModStage stage, in SurfacePoint origin, float duration, Vector3 endpoint = default, float radius = 0f)
        {
            var oldest = 0;
            for (var index = 0; index < _cues.Length; index++)
            {
                if (_cues[index].Remaining <= 0f)
                {
                    oldest = index;
                    break;
                }

                if (_cues[index].Remaining < _cues[oldest].Remaining) oldest = index;
            }

            if (_cues[oldest].Remaining <= 0f) _visible++;
            _cues[oldest] = new Cue(payload, stage, origin, endpoint, duration, radius);
            _director.InvalidateWorldFrame();
            _director.PublishWeaponModContact(new WeaponModContact(payload, stage, origin.Position, origin.Direction, endpoint, radius));
        }

        internal void Capture(int slot)
        {
            Array.Copy(_live, 0, _history, slot * _live.Length, _live.Length);
            Array.Copy(_cues, 0, _cueHistory, slot * _cues.Length, _cues.Length);
        }

        internal void Restore(int slot)
        {
            Array.Copy(_history, slot * _live.Length, _live, 0, _live.Length);
            Array.Copy(_cueHistory, slot * _cues.Length, _cues, 0, _cues.Length);
            _active = 0;
            _visible = 0;
            foreach (var effect in _live) if (effect.Active) _active++;
            foreach (var cue in _cues) if (cue.Remaining > 0f) _visible++;
        }

        internal void Clear(bool releaseRecordedOwners)
        {
            Array.Clear(_live, 0, _live.Length);
            Array.Clear(_cues, 0, _cues.Length);
            _active = _visible = 0;
            if (releaseRecordedOwners)
            {
                Array.Clear(_history, 0, _history.Length);
                Array.Clear(_cueHistory, 0, _cueHistory.Length);
            }

            _visuals.Clear();
            _statusInk?.Clear();
        }

        internal void Present()
        {
            var view = _director.PlayerAim;
            var reduced = _director.ReducedMotion;
            _visuals.Present(_cues, _visible, view, reduced);
            _statusInk?.Begin(view);
            var actors = _director.WorldActors;
            for (var i = 0; i < actors.Count; i++)
            {
                if (_statusInk != null && _statusInk.VisibleOwners >= AmmoStatusInk.MaximumOwners) break;
                if (actors[i] is not ICombatDamageable owner || !actors[i].isActiveAndEnabled || !owner.Health.Alive) continue;
                float chill;
                WeaponPayload kind;
                Collider body;
                switch (actors[i])
                {
                    case SecurityEnemy { EncounterReady: true } enemy:
                        chill = enemy.ChillRemaining;
                        kind = enemy.ChillInk;
                        body = enemy.Body;
                        break;
                    case ExecutorBossController boss when boss.State.Started:
                        chill = boss.ChillRemaining;
                        kind = boss.ChillInk;
                        body = boss.BlastHitbox(view.origin);
                        break;
                    default: continue;
                }
                var burn = _active > 0 ? ThermicRemaining(owner) : 0f;
                if (chill <= 0f && burn <= 0f || body == null || !body.enabled) continue;
                var at = body.bounds;
                var up = actors[i].transform.up;
                var e = at.extents;
                var half = Vector3.Dot(new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)), e);
                var width = Mathf.Max(.26f, Mathf.Min(e.x, e.z));
                _statusInk ??= AmmoStatusInk.Create(_director.transform);
                if (_statusInk.VisibleOwners == 0) _statusInk.Begin(view);
                _statusInk.Mark(at.center, up, half, width, owner.RewardId, kind, chill, burn, view, reduced);
            }
            _statusInk?.Commit();
        }

        private struct Effect
        {
            internal readonly WeaponPayload Payload;
            internal readonly ICombatDamageable Target;
            internal readonly Collider Hit;
            internal readonly SurfacePoint Origin;
            internal readonly float Damage;
            internal readonly float Radius;
            internal WeaponModTimer Timer;
            internal bool Active => Timer.Active;

            internal Effect(WeaponPayload payload, ICombatDamageable target, Collider hit, in SurfacePoint origin, float damage, float radius, WeaponModTimer timer)
            {
                Payload = payload;
                Target = target;
                Hit = hit;
                Origin = origin;
                Damage = damage;
                Radius = radius;
                Timer = timer;
            }
        }

        internal readonly struct SurfacePoint
        {
            private readonly Transform _frame;
            private readonly Vector3 _point;
            private readonly Vector3 _normal;
            private readonly Vector3 _fallbackPoint;
            private readonly Vector3 _fallbackNormal;

            internal SurfacePoint(Transform frame, Vector3 point, Vector3 normal)
            {
                _frame = frame;
                _fallbackPoint = point;
                _fallbackNormal = normal;
                _point = frame != null ? frame.InverseTransformPoint(point) : point;
                _normal = frame != null ? frame.InverseTransformDirection(normal) : normal;
            }

            internal Vector3 Direction => _frame != null ? _frame.TransformDirection(_normal).normalized : _fallbackNormal;
            internal Vector3 Position => (_frame != null ? _frame.TransformPoint(_point) : _fallbackPoint) + Direction * Clearance;
        }

        internal struct Cue
        {
            internal readonly WeaponPayload Payload;
            internal readonly WeaponModStage Stage;
            internal readonly SurfacePoint Origin;
            internal readonly Vector3 EndPoint;
            internal readonly float Length;
            internal readonly float Radius;
            internal float Remaining;

            internal Cue(WeaponPayload payload, WeaponModStage stage, in SurfacePoint origin, Vector3 endpoint, float duration, float radius)
            {
                Payload = payload;
                Stage = stage;
                Origin = origin;
                EndPoint = endpoint;
                Length = Remaining = duration;
                Radius = radius;
            }
        }

        private readonly struct ContactHit
        {
            internal readonly ICombatDamageable Target;
            internal readonly Collider Hit;
            internal readonly Vector3 Point;
            internal readonly float Distance;

            internal ContactHit(ICombatDamageable target, Collider hit, Vector3 point, float distance)
            {
                Target = target;
                Hit = hit;
                Point = point;
                Distance = distance;
            }
        }
    }

    internal struct WeaponModTimer
    {
        private readonly float _interval;
        private float _remaining;
        private int _count;

        internal WeaponModTimer(float interval, int count)
        {
            _interval = interval;
            _remaining = interval;
            _count = count;
        }

        internal bool Active => _count > 0;
        internal float TimeRemaining => Active ? Mathf.Max(0f, _remaining + (_count - 1) * _interval) : 0f;

        internal bool Advance(float step)
        {
            if (_count <= 0 || step <= 0f)
            {
                return false;
            }

            _remaining -= step;
            if (_remaining > 0.000001f)
            {
                return false;
            }

            _count--;
            _remaining += _interval;
            return true;
        }
    }
}

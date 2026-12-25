using UnityEngine;

namespace Overtime
{
    internal sealed partial class TemporalProjectileEmitter
    {
        private const float CarryoverRange = 5.2f;
        internal const float CarryoverRetention = .42f;

        internal static float EchoLaunchDelay(WeaponSignature signature) =>
            signature == WeaponSignature.Carryover ? .46f : ArcProfile.EchoDelay;

        private void TryLegendaryCarryover(in Projectile echo, SecurityEnemy victim, Vector3 contact, Vector3 incoming)
        {
            if (!_playerPool || _combatDirector == null || !victim.EncounterReady ||
                PoolCapacity <= ActiveCount || CountArc(ArcKind.Echo) >= ArcProfile.Read(WeaponId.Overtime).ActiveLimit)
                return;

            var origin = contact - incoming.normalized * .035f;
            SecurityEnemy chosen = null;
            var point = origin;
            var nearest = CarryoverRange * CarryoverRange;
            var stableId = int.MaxValue;
            foreach (var actor in _combatDirector.WorldActors)
            {
                if (actor is not SecurityEnemy candidate || candidate == victim || !candidate.EncounterReady ||
                    !candidate.Health.Alive || candidate.Body is not { enabled: true } body) continue;
                var center = body.bounds.center;
                var squared = (center - origin).sqrMagnitude;
                var id = ((ICombatDamageable)candidate).RewardId;
                if (squared <= .001f || squared > nearest || squared == nearest && id >= stableId ||
                    !ArcVisible(origin, center, echo.Layers, echo.Owner, candidate, victim, out var first) ||
                    first == null) continue;
                point = center;
                nearest = squared;
                stableId = id;
                chosen = candidate;
            }

            if (chosen == null) return;
            var distance = Mathf.Sqrt(nearest);
            var direction = (point - origin) / distance;
            var speed = Mathf.Max(1f, echo.InitialSpeed);
            var extra = new Projectile
            {
                Position = origin,
                Direction = direction,
                Speed = speed,
                InitialSpeed = speed,
                Range = Mathf.Min(CarryoverRange + .35f, distance + .35f),
                Remaining = (distance + .35f) / speed + .025f,
                ArcUp = ArcProfile.SafeUp(direction, echo.ArcUp),
                Owner = echo.Owner,
                Layers = echo.Layers,
                Radius = echo.Radius * .82f,
                Damage = echo.Damage * CarryoverRetention,
                Retention = 1f,
                Ballistics = new ProjectileBallistics(WeaponId.Overtime, 1, 0, 0f, 0f, 0f, 0f, 0f, 0f),
                IsEcho = true,
                CarryoverSpent = true,
                BlastSpent = true,
            };
            extra.RoomExclusions.Add(((ICombatDamageable)victim).RewardId);
            TryLaunch(extra);
        }
    }
}

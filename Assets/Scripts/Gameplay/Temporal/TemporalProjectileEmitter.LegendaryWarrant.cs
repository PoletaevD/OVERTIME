using UnityEngine;

namespace Overtime
{
    internal sealed partial class TemporalProjectileEmitter
    {
        private const float LegendaryWarrantSeconds = .72f;

        // Only call after MK II's intrinsic stasis was accepted on this living shooter.
        // Enemy shots stay in their original pools and ordinary world snapshots.
        private void ApplyLegendaryWarrant(SecurityEnemy source)
        {
            if (!_playerPool || _combatDirector == null || !_combatDirector.CanDamageWorld ||
                source == null || !source.Health.Alive || !source.EncounterReady || source.ChillRemaining <= 0f)
            {
                return;
            }

            var owner = source.transform;
            var center = source.Body is { enabled: true } body ? body.bounds.center : owner.position;
            var muzzle = source.AttackOrigin;
            TemporalProjectileEmitter selected = null;
            var chosenSlot = -1;
            var closest = float.PositiveInfinity;
            var newest = 0u;
            foreach (var actor in _combatDirector.WorldActors)
            {
                if (actor is not TemporalProjectileEmitter emitter || emitter._playerPool ||
                    emitter._live == null || emitter._combatDirector != _combatDirector)
                {
                    continue;
                }

                for (var slot = 0; slot < emitter._live.Length; slot++)
                {
                    ref readonly var projectile = ref emitter._live[slot];
                    if (!projectile.Active || projectile.Owner != owner || projectile.Settled ||
                        projectile.Speed <= .0001f || projectile.Direction.sqrMagnitude < .000001f ||
                        projectile.ArcDelay > 0f || projectile.IsEcho || projectile.Executor ||
                        projectile.WarrantSpent || projectile.WarrantFreezeRemaining > 0f)
                    {
                        continue;
                    }

                    var distance = (projectile.Position - center).sqrMagnitude;
                    if (!(distance >= 0f) || float.IsInfinity(distance) ||
                        distance > closest || distance == closest &&
                        (selected != emitter || unchecked((int)(projectile.Generation - newest)) <= 0) ||
                        !emitter.WarrantHasClearLine(muzzle, projectile.Position, projectile.Layers, owner))
                    {
                        continue;
                    }

                    selected = emitter;
                    chosenSlot = slot;
                    closest = distance;
                    newest = projectile.Generation;
                }
            }

            if (chosenSlot < 0) return;
            ref var frozen = ref selected._live[chosenSlot];
            frozen.WarrantSpent = true;
            frozen.WarrantFreezeRemaining = Mathf.Min(LegendaryWarrantSeconds, source.ChillRemaining);
            _combatDirector.InvalidateWorldFrame();
        }

        private bool WarrantHasClearLine(Vector3 origin, Vector3 target, int layers, Transform owner)
        {
            // Use this hostile bolt's authored collision mask and own-owner exclusion.
            // A saturated/embedded query cannot prove there is no intervening cover.
            if (layers == 0 || !LegendaryWarrantPointValid(origin) || !LegendaryWarrantPointValid(target) ||
                FindOverlap(origin, .012f, layers, owner, out _, out _, out var overlapFull) || overlapFull)
            {
                return false;
            }

            var delta = target - origin;
            var distance = delta.magnitude;
            if (distance <= .011f) return true;
            return !FindHit(origin, 0f, delta / distance, distance - .005f, layers, owner, out _, out var full) && !full;
        }

        // Bound per-projectile step, never the outer emitter's 'step' parameter.
        // At zero remaining flight time, skip movement AND projectile lifetime/range/cycle.
        private static float ConsumeWarrantFreeze(ref Projectile projectile, float step) =>
            SpendWarrantTime(ref projectile.WarrantFreezeRemaining, step);

        internal static float SpendWarrantTime(ref float remaining, float step)
        {
            if (!(step > 0f) || !(remaining > 0f)) return step;
            var frozen = Mathf.Min(remaining, step);
            remaining = Mathf.Max(0f, remaining - frozen);
            return Mathf.Max(0f, step - frozen);
        }

        private static bool LegendaryWarrantPointValid(Vector3 value) =>
            !float.IsInfinity(value.x) && !float.IsNaN(value.x) &&
            !float.IsInfinity(value.y) && !float.IsNaN(value.y) &&
            !float.IsInfinity(value.z) && !float.IsNaN(value.z);
    }
}

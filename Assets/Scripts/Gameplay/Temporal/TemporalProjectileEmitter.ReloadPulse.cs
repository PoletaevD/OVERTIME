using System;
using UnityEngine;

namespace Overtime
{
    internal enum ReloadPulseKind : byte { Detonation, Kickback }

    internal readonly struct ReloadPulseCue
    {
        internal readonly ReloadPulseKind Kind;
        internal readonly Vector3 Center;
        internal readonly Vector3 Up;
        internal readonly float Radius;

        internal ReloadPulseCue(ReloadPulseKind kind, Vector3 center, Vector3 up, float radius)
        {
            Kind = kind;
            Center = center;
            Up = up;
            Radius = radius;
        }
    }

    internal sealed partial class TemporalProjectileEmitter
    {
        internal const float DetonationRadius = 3.40f;
        internal const float KickbackRadius = 3.65f;
        internal event Action<ReloadPulseCue> ReloadPulsePlayed;

        internal void ResolveReloadPulse(WeaponInstance item)
        {
            if (!_playerPool || item == null || _combatDirector == null || !_combatDirector.CanDamageWorld ||
                !_combatDirector.HasLivingPlayer || _combatDirector.PlayerCapsule is not { } capsule) return;

            var damageTier = item.TierOf(WeaponModifier.Detonation);
            var pushTier = item.TierOf(WeaponModifier.Kickback);
            var damageRadius = WeaponModTiers.DetonationRadius(damageTier);
            var pushRadius = WeaponModTiers.KickbackRadius(pushTier);
            var damage = Mathf.Clamp(item.Modifier(WeaponModifier.Detonation), 0f, WeaponModTiers.DetonationCap(damageTier));
            var push = Mathf.Clamp(item.Modifier(WeaponModifier.Kickback), 0f, WeaponModTiers.KickbackCap(pushTier));
            if (damage <= 0f && push <= 0f) return;
            var center = capsule.transform.TransformPoint(capsule.center);
            var up = capsule.transform.up;
            Physics.SyncTransforms();

            foreach (var actor in _combatDirector.WorldActors)
            {
                if (actor is not SecurityEnemy { EncounterReady: true } enemy || !enemy.Health.Alive ||
                    enemy.Body is not { enabled: true } body) continue;
                var point = body.bounds.center;
                var distance = Vector3.Distance(center, body.ClosestPoint(center));
                if (distance > Mathf.Max(damageRadius, pushRadius) || (point - center).sqrMagnitude <= .0001f ||
                    !ArcVisible(center, point, Physics.DefaultRaycastLayers, capsule.transform, enemy, null, out var first)) continue;

                // Both use the same intact body/cover check. A blast that kills
                // a target does not also manipulate its death presentation.
                if (damage > 0f && distance < damageRadius)
                {
                    var strength = Mathf.Lerp(1f, .52f, distance / damageRadius);
                    _combatDirector.DamageTarget(enemy, first ?? body, damage * strength, out _, point: point,
                        tint: new Color(1f, .55f, .25f));
                }
                if (push > 0f && distance < pushRadius && enemy.Health.Alive)
                    enemy.QueueReloadKickback(point - center, push * Mathf.Lerp(1f, .4f, distance / pushRadius), pushTier);
            }

            if (damage > 0f) ReloadPulsePlayed?.Invoke(new ReloadPulseCue(ReloadPulseKind.Detonation, center, up, damageRadius));
            if (push > 0f) ReloadPulsePlayed?.Invoke(new ReloadPulseCue(ReloadPulseKind.Kickback, center, up, pushRadius));
        }
    }
}

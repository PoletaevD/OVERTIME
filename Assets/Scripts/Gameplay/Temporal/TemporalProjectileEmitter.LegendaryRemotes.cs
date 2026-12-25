using UnityEngine;

namespace Overtime
{
    internal sealed partial class TemporalProjectileEmitter
    {
        private const float LegendaryBankTurnLimit = 30f;

        internal bool TryLegendaryRemote(WeaponSignature signature, Ray aim, int weaponInstanceId)
        {
            if (!_playerPool || _combatDirector == null || !_combatDirector.CanAffectWorld ||
                !_combatDirector.HasLivingPlayer || weaponInstanceId == 0 ||
                _combatDirector.Mode is not (TemporalMode.Normal or TemporalMode.BulletTime))
            {
                return false;
            }

            var (arc, weapon) = signature switch
            {
                WeaponSignature.RemoteApproval => (ArcKind.Fuse, WeaponId.Restructuring),
                WeaponSignature.CutTheCorner => (ArcKind.Disk, WeaponId.Severance),
                _ => (ArcKind.None, default(WeaponId))
            };
            if (arc == ArcKind.None) return false;

            var newest = -1;
            var generation = 0u;
            for (var slot = 0; slot < _live.Length; slot++)
            {
                ref readonly var candidate = ref _live[slot];
                if (!candidate.Active || candidate.ArcDelay > 0f || candidate.IsEcho || candidate.FuseSide ||
                    candidate.Ballistics.Signature != signature || candidate.Ballistics.Arc != arc ||
                    candidate.Ballistics.Weapon != weapon || candidate.LegendaryWeaponInstanceId != weaponInstanceId)
                {
                    continue;
                }

                // Generation belongs to world history. This comparison still selects correctly
                // if the unsigned counter wraps between two otherwise live launches.
                if (newest >= 0 && unchecked((int)(candidate.Generation - generation)) <= 0) continue;
                newest = slot;
                generation = candidate.Generation;
            }

            if (newest < 0) return false;
            ref var projectile = ref _live[newest];
            if (signature == WeaponSignature.RemoteApproval)
            {
                // In tight geometry a command cannot bypass the standard fuse origin test.
                // Keep a blocked live charge unchanged; its ordinary fuse still owns its fate.
                if (!ArcOriginClear(projectile.Position, .026f, projectile.Layers, projectile.Owner))
                {
                    return false;
                }

                Detonate(ref projectile);
                _activeCount--; // This immediate path is outside SimulateFlight.
                Apply(newest);
            }
            else
            {
                // A failed command on the latest disk never targets an older disk instead.
                if (projectile.Ricochets <= 0 || projectile.LegendaryBankPending || projectile.LegendaryBankSpent ||
                    !LegendaryAimValid(aim.direction))
                {
                    return false;
                }

                projectile.LegendaryBankAim = aim.direction.normalized;
                projectile.LegendaryBankPending = true;
            }

            _combatDirector.InvalidateWorldFrame();
            return true;
        }

        // Called only inside the ordinary bank path, after a physical world-surface
        // contact passed CanBank. Actor/shield contact stays wholly stock.
        private static Vector3 ApplyLegendaryBank(ref Projectile projectile, Vector3 surfaceNormal, Vector3 reflected)
        {
            if (!projectile.LegendaryBankPending || projectile.LegendaryBankSpent ||
                projectile.Ballistics.Signature != WeaponSignature.CutTheCorner ||
                projectile.Ballistics.Arc != ArcKind.Disk || projectile.Ricochets <= 0)
            {
                return reflected;
            }

            var aim = projectile.LegendaryBankAim;
            projectile.LegendaryBankPending = false;
            projectile.LegendaryBankSpent = true;
            projectile.LegendaryBankAim = default;
            return LegendaryBankDirection(reflected, surfaceNormal, aim);
        }

        internal static Vector3 LegendaryBankDirection(Vector3 reflected, Vector3 surfaceNormal, Vector3 aim)
        {
            if (!LegendaryAimValid(reflected) || !LegendaryAimValid(surfaceNormal) || !LegendaryAimValid(aim))
                return reflected;

            var normal = surfaceNormal.normalized;
            var direction = reflected.normalized;
            var outgoing = Vector3.Dot(direction, normal);
            if (!(outgoing > .0001f)) return reflected;

            // Rotate the stock reflection along this same face. Preserve the angle away
            // from it, even if the camera aims back into it, and never steer in flight.
            var tangent = direction - outgoing * normal;
            var desired = Vector3.ProjectOnPlane(aim.normalized, normal);
            if (tangent.sqrMagnitude < .000001f || desired.sqrMagnitude < .000001f)
                return reflected;

            var degrees = Mathf.Clamp(Vector3.SignedAngle(tangent, desired, normal),
                -LegendaryBankTurnLimit, LegendaryBankTurnLimit);
            if (Mathf.Abs(degrees) < .001f) return reflected;
            return (Quaternion.AngleAxis(degrees, normal) * tangent + normal * outgoing).normalized;
        }

        private static bool LegendaryAimValid(Vector3 value) =>
            !float.IsInfinity(value.x) && !float.IsNaN(value.x) &&
            !float.IsInfinity(value.y) && !float.IsNaN(value.y) &&
            !float.IsInfinity(value.z) && !float.IsNaN(value.z) &&
            value.sqrMagnitude > .000001f && !float.IsInfinity(value.sqrMagnitude);
    }
}

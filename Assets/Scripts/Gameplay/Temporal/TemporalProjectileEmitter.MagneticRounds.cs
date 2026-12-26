using UnityEngine;

namespace Overtime
{
    internal sealed partial class TemporalProjectileEmitter
    {
        internal const float SmartAmmoDamage = .70f;
        private static float SmartReach(in Projectile shot) => WeaponModTiers.MagneticReach(shot.Ballistics.MagneticTier);
        private const float MagneticTieDot = .0000001f;
        private const float SmartMaxSlope = .95f * WeaponModTiers.MagneticSidePull; // Maximum derivative; no turn back toward the shooter.
        private const float SmartChord = .43f;
        private const float SmartClearance = .018f;
        private const float SmartMaxDeparture = .012f;

        // A single forward-only animation curve from the muzzle, stored with the projectile
        // in world history. No target switches, wall pathfinding or time-dependent renderer.
        internal readonly struct BodyLockCurve
        {
            internal readonly Vector3 Pull, Axis;
            internal readonly float Start, Span;
            internal bool Valid => Span > 0f && Pull.sqrMagnitude > .000001f;
            // Smoothstep |f''| <= 6; include a small existing Arc-bow curvature allowance.
            internal float CurvatureBound => 6f*Pull.magnitude/(Span*Span)+.10f;
            internal float Chord => Valid ? Mathf.Min(SmartChord,Mathf.Sqrt(8f*SmartMaxDeparture/CurvatureBound)) : SmartChord;
            internal BodyLockCurve(Vector3 pull,Vector3 axis,float start,float span) { Pull=pull; Axis=axis; Start=start; Span=span; }
            internal Vector3 Offset(float distance)
            {
                if (!Valid) return default;
                var u = Mathf.Clamp01((distance - Start) / Span);
                return Pull * (u*u*(3f-2f*u));
            }
            internal Vector3 Slope(float distance)
            {
                if (!Valid) return default;
                var u = Mathf.Clamp01((distance - Start) / Span);
                return Pull * (6f*u*(1f-u)/Span);
            }
        }

        private static bool SmartTarget(SecurityEnemy enemy) => enemy != null && enemy.EncounterReady &&
            enemy.Health.Alive && enemy.Body is { enabled:true };

        private void AssignBodyLock(ref Projectile shot)
        {
            shot.Lock = default;
            if (!_playerPool || _combatDirector == null || !_combatDirector.CanAffectWorld ||
                !(shot.Ballistics.MagneticGuidance > 0f) || shot.Layers == 0) return;
            var zones = shot.Ballistics.Arc != ArcKind.Fuse || shot.FuseSide;
            var maxReach = SmartReach(shot);
            var reach = Mathf.Min(maxReach, Mathf.Min(shot.Range, shot.Speed * shot.Remaining));
            if (reach <= .35f ||
                FindOverlap(shot.Position, Mathf.Max(.006f, shot.Radius), shot.Layers, shot.Owner,
                    out _, out _, out var overlapFull, zones:zones) || overlapFull) return;
            var origin = shot.Position;
            var direction = shot.Direction;
            var direct = FindHit(origin, shot.Radius, direction, reach, shot.Layers, shot.Owner,
                out var foreground, out var directFull, zones:zones);
            if (directFull) return;
            if (direct)
            {
                // In particular a precise, currently visible headshot keeps its exact aim.
                if (foreground.collider.TryGetComponent<CombatShield>(out _) ||
                    foreground.collider.GetComponentInParent<ICombatDamageable>() != null) return;
                reach = Mathf.Min(reach, foreground.distance);
            }

            var best = WeaponModTiers.MagneticConeCos(shot.Ballistics.MagneticTier);
            var bestDepth = float.PositiveInfinity;
            var bestId = int.MaxValue;
            SecurityEnemy chosen = null;
            foreach (var actor in _combatDirector.WorldActors)
            {
                if (actor is not SecurityEnemy candidate || !SmartTarget(candidate)) continue;
                var body = candidate.Body;
                var delta = candidate.MagneticBody.bounds.center - origin;
                var depth = Vector3.Dot(delta,direction);
                if (depth <= .40f || depth > reach || delta.sqrMagnitude > maxReach * maxReach) continue;
                var near = body.ClosestPoint(origin + direction * depth) - origin;
                if (near.sqrMagnitude <= .00001f) continue;
                var dot = Vector3.Dot(direction,near.normalized);
                var id = ((ICombatDamageable)candidate).RewardId;
                if (dot < best - MagneticTieDot || Mathf.Abs(dot-best) <= MagneticTieDot &&
                    (depth > bestDepth + .00001f || Mathf.Abs(depth-bestDepth) <= .00001f && id >= bestId)) continue;
                if (!SmartBodyLine(origin,delta,shot,candidate,zones)) continue;
                best=dot; bestDepth=depth; bestId=id;
                chosen=candidate;
            }
            if (chosen==null) return;
            var center=chosen.MagneticBody.bounds.center-origin;
            // Keep a single endpoint in the game's recorded world, not a homing search every frame.
            var animationLead=Vector3.ClampMagnitude(chosen.RecentTravelVelocity() *
                Mathf.Min(.45f,bestDepth/Mathf.Max(shot.Speed,.01f)),2.5f);
            shot.Lock=FormBodyLock(shot,chosen,center+animationLead,zones,animationLead.sqrMagnitude>.000001f);
            if (shot.Lock.Valid) shot.MagneticBend=Mathf.Atan2(1.5f*shot.Lock.Pull.magnitude,shot.Lock.Span)*Mathf.Rad2Deg;
        }

        private bool SmartBodyLine(Vector3 from,Vector3 to, in Projectile shot,SecurityEnemy candidate,bool zones)
        {
            var length=to.magnitude;
            return length>.001f && FindHit(from,Mathf.Min(.12f,shot.Radius),to/length,length+.02f,shot.Layers,shot.Owner,
                out var hit,out var saturated,shot.Targets,shot.RoomExclusions,zones) && !saturated && SmartContact(hit.collider,candidate);
        }

        private static bool SmartContact(Collider col, SecurityEnemy enemy) => col==enemy.Body || enemy.IsBallisticZone(col);

        private Vector3 SmartBaseBias(in Projectile shot,float distance)
        {
            var bow=shot.ArcRoundAxis*(ArcRoundBow(shot.SegmentDistance+distance)-ArcRoundBow(shot.SegmentDistance));
            if (shot.Ballistics.Arc==ArcKind.Fuse)
            {
                var t=distance/Mathf.Max(shot.Speed,.01f);
                bow += Physics.gravity*(.5f*ArcProfile.FuseGravityScale*t*t);
            }
            return bow;
        }

        private BodyLockCurve FormBodyLock(in Projectile shot,SecurityEnemy candidate,Vector3 destination,bool zones,bool moving)
        {
            var depth=Vector3.Dot(destination,shot.Direction);
            var maxReach=SmartReach(shot);
            if (depth<.15f||depth>shot.Range+.01f||depth>maxReach) return default;
            var adjusted=destination-SmartBaseBias(shot,depth);
            depth=Vector3.Dot(adjusted,shot.Direction);
            if (depth<.15f||depth>shot.Range+.01f||depth>maxReach) return default;
            var sideways=Vector3.ProjectOnPlane(adjusted,shot.Direction);
            if (sideways.magnitude * 1.5f > depth * SmartMaxSlope) return default;
            var curve=new BodyLockCurve(sideways,shot.Direction,0f,depth);
            if (!curve.Valid) return default;
            // Each physical chord uses the native sphere. This additional conservative
            // preflight rejects cover OVERTIME should never let magnetism route around.
            var prev=shot.Position;
            // Broad checks happen once per launch, including every simultaneous shotgun pellet.
            // Expand by the maximum curve/chord deviation; live contact still uses the real radius.
            var count=Mathf.Clamp(Mathf.CeilToInt(depth/1.5f),4,12);
            var step=depth/count;
            var clearance=SmartClearance+curve.CurvatureBound*step*step/8f;
            for (var i=1;i<=count;i++)
            {
                var d=depth*i/count;
                var point=shot.Position+shot.Direction*d + SmartBaseBias(shot,d) + curve.Offset(d);
                var chord=point-prev;
                if (chord.sqrMagnitude<=.000001f) continue;
                var len=chord.magnitude;
                var hit=FindHit(prev,shot.Radius+clearance,chord/len,len,shot.Layers,shot.Owner,
                    out var cast,out var saturated,shot.Targets,shot.RoomExclusions,zones);
                if (saturated) return default;
                if (hit) return SmartContact(cast.collider,candidate) ? curve : default;
                prev=point;
            }
            // A moving body is not at its future position yet; only real sweeps can award a hit.
            return moving ? curve : default;
        }

        private void AdvanceBodyLock(ref Projectile shot,float distance)
        {
            var collisions=MaxCollisionIterations;
            var unspent=distance;
            // This loop only runs along the magnet animation. All ordinary
            // shots use the pre-existing branch byte-for-byte, including Arc Rounds.
            for (var i=0;i<24 && unspent>.000001f && shot.Active && !shot.Settled && !shot.Hit && collisions>0;i++)
            {
                if (!shot.Lock.Valid)
                {
                    if (shot.ArcRoundAxis.sqrMagnitude>.5f) AdvanceArcRound(ref shot,unspent);
                    else AdvanceProjectile(ref shot,unspent,1f,ref collisions);
                    return;
                }
                var from=shot.SegmentDistance;
                var direction=shot.Direction;
                var curve=shot.Lock;
                var span=Mathf.Min(shot.Range,Mathf.Min(unspent,curve.Chord));
                var end=curve.Start+curve.Span;
                if (from+.00001f<end && from+span>end) span=end-from;
                if (span<=.000001f) break;
                var delta=direction*span + shot.ArcRoundAxis*(ArcRoundBow(from+span)-ArcRoundBow(from))
                    +curve.Offset(from+span)-curve.Offset(from);
                var length=delta.magnitude;
                if (length<=.000001f) break;
                var oldSpeed=shot.Speed;
                var banks=shot.Ricochets;
                var speedScale=span/length;
                unspent-=span;
                shot.Direction=delta/length;
                AdvanceProjectile(ref shot,length,speedScale,ref collisions);
                // Keep the original axis for the next physical chord; native banks own
                // the new direction, and a fuse keeps its native gravity/time budget.
                if (banks==shot.Ricochets && !shot.Settled) shot.Direction=direction;
                if (oldSpeed>0f && shot.Speed<oldSpeed) unspent*=shot.Speed/oldSpeed;
            }
        }
    }
}

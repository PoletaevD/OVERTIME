using UnityEngine;

namespace Overtime
{
    internal sealed partial class TemporalProjectileEmitter
    {
        internal const float SmartAmmoDamage = .70f;
        private static float SmartReach(in Projectile shot) => WeaponModTiers.MagneticReach(shot.Ballistics.MagneticTier);
        private const float MagneticTieDot = .0000001f;
        private const float SmartMaxSlope = .95f; // Maximum derivative; no turn back toward the shooter.
        private const float SmartChord = .43f;
        private const float SmartClearance = .018f;
        private const float SmartMaxDeparture = .012f;

        // A single short, forward-only terminal steering curve, stored with the projectile
        // in world history. No target switches, wall pathfinding or time-dependent renderer.
        internal readonly struct BodyLockCurve
        {
            internal readonly Vector3 Pull, Axis;
            internal readonly float Start, Span;
            internal bool Valid => Span > 0f && Pull.sqrMagnitude > .000001f;
            // Quartic |f''| <= 12; include a small existing Arc-bow curvature allowance.
            internal float Chord => Valid ? Mathf.Min(SmartChord,Mathf.Sqrt(8f*SmartMaxDeparture/
                (12f*Pull.magnitude/(Span*Span)+.10f))) : SmartChord;
            internal BodyLockCurve(Vector3 pull,Vector3 axis,float start,float span) { Pull=pull; Axis=axis; Start=start; Span=span; }
            internal Vector3 Offset(float distance)
            {
                if (!Valid) return default;
                var u = Mathf.Clamp01((distance - Start) / Span);
                return Pull * (u*u*u*(4f-3f*u));
            }
            internal Vector3 Slope(float distance)
            {
                if (!Valid) return default;
                var u = Mathf.Clamp01((distance - Start) / Span);
                return Pull * (12f*u*u*(1f-u)/Span);
            }
        }

        private struct BodyLock
        {
            internal SecurityEnemy Target;
            internal BodyLockCurve Curve;
            internal float Trigger;
            internal bool Active => Target != null || Curve.Valid;
        }

        private static bool SmartTarget(SecurityEnemy enemy) => enemy != null && enemy.EncounterReady &&
            enemy.Health.Alive && enemy.Body is { enabled:true };

        private void AssignBodyLock(ref Projectile shot)
        {
            shot.Lock = default;
            if (!_playerPool || _combatDirector == null || !_combatDirector.CanAffectWorld ||
                !(shot.Ballistics.MagneticGuidance > 0f) || shot.Layers == 0) return;
            var maxReach = SmartReach(shot);
            var reach = Mathf.Min(maxReach, Mathf.Min(shot.Range, shot.Speed * shot.Remaining));
            if (reach <= .35f ||
                FindOverlap(shot.Position, Mathf.Max(.006f, shot.Radius), shot.Layers, shot.Owner,
                    out _, out _, out var overlapFull) || overlapFull) return;
            var origin = shot.Position;
            var direction = shot.Direction;
            var direct = FindHit(origin, shot.Radius, direction, reach, shot.Layers, shot.Owner,
                out var foreground, out var directFull);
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
            foreach (var actor in _combatDirector.WorldActors)
            {
                if (actor is not SecurityEnemy candidate || !SmartTarget(candidate)) continue;
                var body = candidate.Body;
                var delta = body.bounds.center - origin;
                var depth = Vector3.Dot(delta,direction);
                if (depth <= .40f || depth > reach || delta.sqrMagnitude > maxReach * maxReach) continue;
                var near = body.ClosestPoint(origin + direction * depth) - origin;
                if (near.sqrMagnitude <= .00001f) continue;
                var dot = Vector3.Dot(direction,near.normalized);
                var id = ((ICombatDamageable)candidate).RewardId;
                if (dot < best - MagneticTieDot || Mathf.Abs(dot-best) <= MagneticTieDot &&
                    (depth > bestDepth + .00001f || Mathf.Abs(depth-bestDepth) <= .00001f && id >= bestId)) continue;
                if (!SmartBodyLine(origin, delta, shot, body, Mathf.Min(shot.Radius,.12f))) continue;
                var tail = Vector3.ProjectOnPlane(delta,direction).magnitude;
                if (tail < .006f) continue;
                // Low-error lanes turn farther downrange; wide shots can start the approach
                // sooner to avoid an abrupt sideways turn in the final 50 cm.
                var need = tail * (16f/9f) / SmartMaxSlope;
                var length = Mathf.Min(6.6f, Mathf.Max(1.7f, Mathf.Max(need+.24f, depth*.44f)));
                var start = Mathf.Clamp(depth-length, Mathf.Min(.29f,depth*.23f), depth*.77f);
                if (depth - start + .00001f < need) continue;
                best=dot; bestDepth=depth; bestId=id;
                shot.Lock = new BodyLock { Target=candidate, Trigger=start };
                shot.MagneticBend = Mathf.Min(42f, Mathf.Atan2(tail,depth-start)*Mathf.Rad2Deg);
            }
        }

        // Accept exactly the authored body collider, not arbitrary collider siblings.
        private bool SmartBodyLine(Vector3 from,Vector3 to, in Projectile shot,Collider body,float radius)
        {
            var length=to.magnitude;
            return length>.001f && FindHit(from,radius,to/length,length+.02f,shot.Layers,shot.Owner,
                out var hit,out var saturated,shot.Targets,shot.RoomExclusions) && !saturated && hit.collider==body;
        }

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

        private BodyLockCurve FormBodyLock(in Projectile shot,SecurityEnemy candidate)
        {
            if (!SmartTarget(candidate)) return default;
            var body=candidate.Body;
            var torso=body.bounds.center-shot.Position;
            if (!SmartBodyLine(shot.Position,torso,shot,body,Mathf.Min(.12f,shot.Radius))) return default;
            var depth=Vector3.Dot(torso,shot.Direction);
            var maxReach=SmartReach(shot);
            if (depth<.15f||depth>shot.Range+.01f||depth>maxReach) return default;
            var adjusted=torso-SmartBaseBias(shot,depth);
            depth=Vector3.Dot(adjusted,shot.Direction);
            if (depth<.15f||depth>shot.Range+.01f||depth>maxReach) return default;
            var sideways=Vector3.ProjectOnPlane(adjusted,shot.Direction);
            if (sideways.magnitude * (16f/9f) > depth * SmartMaxSlope) return default;
            var curve=new BodyLockCurve(sideways,shot.Direction,shot.SegmentDistance,depth);
            if (!curve.Valid) return default;
            // Each physical chord uses the native sphere. This additional conservative
            // preflight rejects cover OVERTIME should never let magnetism route around.
            var prev=shot.Position;
            var count=Mathf.Clamp(Mathf.CeilToInt(depth/curve.Chord),4,24);
            for (var i=1;i<=count;i++)
            {
                var d=depth*i/count;
                var point=shot.Position+shot.Direction*d + SmartBaseBias(shot,d) + curve.Offset(shot.SegmentDistance+d);
                var chord=point-prev;
                if (chord.sqrMagnitude<=.000001f) continue;
                var len=chord.magnitude;
                var hit=FindHit(prev,shot.Radius+SmartClearance,chord/len,len,shot.Layers,shot.Owner,
                    out var cast,out var saturated,shot.Targets,shot.RoomExclusions);
                if (saturated) return default;
                if (hit) return cast.collider==body ? curve : default;
                prev=point;
            }
            return default;
        }

        private void AdvanceBodyLock(ref Projectile shot,float distance)
        {
            var collisions=MaxCollisionIterations;
            var unspent=distance;
            // This loop only runs inside the magnet terminal window. All ordinary
            // shots use the pre-existing branch byte-for-byte, including Arc Rounds.
            for (var i=0;i<24 && unspent>.000001f && shot.Active && !shot.Settled && collisions>0;i++)
            {
                if (!shot.Lock.Active)
                {
                    if (shot.ArcRoundAxis.sqrMagnitude>.5f) AdvanceArcRound(ref shot,unspent);
                    else AdvanceProjectile(ref shot,unspent,1f,ref collisions);
                    return;
                }
                var from=shot.SegmentDistance;
                var direction=shot.Direction;
                var pending=shot.Lock.Target;
                if (pending!=null && from+.00001f>=shot.Lock.Trigger)
                {
                    shot.Lock.Curve=FormBodyLock(shot,pending);
                    shot.Lock.Target=null;
                    if (!shot.Lock.Curve.Valid)
                    {
                        shot.MagneticBend=0f;
                        continue;
                    }
                }
                var span=Mathf.Min(shot.Range,Mathf.Min(unspent,shot.Lock.Curve.Chord));
                if (shot.Lock.Target!=null && from+span>shot.Lock.Trigger) span=shot.Lock.Trigger-from;
                var curve=shot.Lock.Curve;
                var end=curve.Start+curve.Span;
                if (curve.Valid && from+.00001f<end && from+span>end) span=end-from;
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

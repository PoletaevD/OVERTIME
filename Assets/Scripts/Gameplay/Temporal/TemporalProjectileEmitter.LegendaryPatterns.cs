using UnityEngine;

namespace Overtime
{
    internal sealed partial class TemporalProjectileEmitter
    {
        private const float CustodyWindow = 2.2f;
        private const float CustodyPull = .48f;

        internal static Vector3 FloorManagerDirection(Quaternion frame, int index, float spread, bool vertical)
        {
            var j = index == 0 ? 0f : (index & 1) != 0 ? -1f : 1f;
            var angle = j * Mathf.Clamp(spread, 0f, 16f);
            return frame * (Quaternion.AngleAxis(angle, vertical ? Vector3.right : Vector3.up) * Vector3.forward);
        }

        private void SplitFloorManager(int slot, ref Projectile parent)
        {
            // Three launch parents; no more than two branches apiece. Extra
            // lanes share the original damage and cannot inherit contact budgets.
            var stock = parent.Damage;
            parent.Damage = stock * .38f;
            parent.Radius *= .83f;
            var child = parent;
            child.Damage = stock * .31f * WeaponModTiers.SplitStrength(parent.Ballistics.SplitTier);
            child.Radius *= .74f;
            child.VisualJoinDistance = 0f;
            child.VisualMuzzleOffset = Vector3.zero;
            child.MagneticBend = 0f;
            child.Lock = default;
            child.LegendaryWeaponInstanceId = 0;
            child.PayloadArmed = child.ChillArmed = false;
            child.Ricochets = child.PerkRicochets = child.Penetrations = 0;
            child.CornerOfficeSpent = child.BlastSpent = true;
            child.Split = true;
            var tangent = (parent.Direction+parent.Lock.Curve.Slope(parent.SegmentDistance)).normalized;
            var frame = Quaternion.LookRotation(parent.Lock.Curve.Valid ? tangent : parent.Direction, parent.ArcUp);
            var axis = parent.Ballistics.SignatureAimed ? Vector3.right : Vector3.up;
            child.Direction = frame * (Quaternion.AngleAxis(-2.2f, axis) * Vector3.forward);
            TryLaunch(child);
            child.Direction = frame * (Quaternion.AngleAxis(2.2f, axis) * Vector3.forward);
            TryLaunch(child);
            Apply(slot, true);
        }

        internal bool TryLegendaryCustodyJump(int instanceId)
        {
            if (!_playerPool || instanceId == 0 || _combatDirector == null || !_combatDirector.HasLivingPlayer ||
                !_combatDirector.CanAffectWorld || _combatDirector.Mode is not (TemporalMode.Normal or TemporalMode.BulletTime) ||
                !_legendaryCustody.Linked || _legendaryCustody.WeaponInstanceId != instanceId) return false;

            var chain = _legendaryCustody;
            _legendaryCustody = default;
            var nudged = false;
            for (var joint = 0; joint < chain.Count; joint++)
            {
                var actor = chain.Actor(joint);
                if (!CustodyEligible(actor) || actor.HasReloadKickback) continue;
                var pull = CustodyVector(actor, chain.Actor(joint - 1)) + CustodyVector(actor, chain.Actor(joint + 1));
                if (pull.sqrMagnitude <= .0001f) continue;
                nudged |= actor.QueueReloadKickback(pull, Mathf.Min(CustodyPull, pull.magnitude * CustodyPull));
            }
            _combatDirector.InvalidateWorldFrame();
            return nudged;
        }

        private static bool CustodyEligible(SecurityEnemy enemy) => enemy != null && enemy.EncounterReady &&
            enemy.Health.Alive && enemy.Kind != SecurityEnemyKind.Auditor && enemy.Body is { enabled: true };

        private static Vector3 CustodyVector(SecurityEnemy actor, SecurityEnemy connected)
        {
            if (!CustodyEligible(connected)) return Vector3.zero;
            var a = actor.Body.bounds.center;
            var b = connected.Body.bounds.center;
            var delta = b - a;
            if (delta.sqrMagnitude > ArcProfile.CommandRange * ArcProfile.CommandRange ||
                Physics.Linecast(a, b, actor.GeometryMask, QueryTriggerInteraction.Ignore)) return Vector3.zero;
            return delta.normalized;
        }

        private struct CustodyChain
        {
            private SecurityEnemy _one, _two, _three, _four;
            private float _remaining;
            internal readonly int WeaponInstanceId;
            internal int Count { get; private set; }
            internal bool Linked => Count > 1 && _remaining > 0f;

            internal CustodyChain(SecurityEnemy starter, int instanceId)
            {
                _one = starter;
                _two = _three = _four = null;
                _remaining = CustodyWindow;
                WeaponInstanceId = instanceId;
                Count = 1;
            }

            internal void Append(SecurityEnemy member)
            {
                switch (Count++)
                {
                    case 1: _two = member; break;
                    case 2: _three = member; break;
                    case 3: _four = member; break;
                    default: Count = 4; break;
                }
            }

            internal SecurityEnemy Actor(int index) => index >= Count ? null : index switch
            {
                0 => _one, 1 => _two, 2 => _three, 3 => _four, _ => null
            };

            internal void Tick(float step)
            {
                if (_remaining <= 0f) return;
                _remaining = Mathf.Max(0f, _remaining - step);
                if (_remaining == 0f) this = default;
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal sealed class ArenaMechanism : TemporalActor<ArenaMechanism.Snapshot>
    {
        [SerializeField] private Vector3 _travel;
        [SerializeField] private Vector3 _rotationAxis = Vector3.up;
        [SerializeField] private float _rotationDegrees;
        [SerializeField, Min(1f)] private float _period = 6f;
        [SerializeField, Range(0f, 1f)] private float _phase;
        [SerializeField] private Collider[] _obstacles;

        private TemporalDirector _director;
        private EncounterController _encounter;
        private Vector3 _origin;
        private Quaternion _restRotation;
        private Snapshot _state;
        private Collider _carriageHull;

        internal override bool AllowsGravityAttachment => false;
        internal Vector3 DepartmentTravel { get => _travel; set => _travel = value; }
        internal float DepartmentRotation => _rotationDegrees;
        internal float Phase => _state.Phase;

        internal void Bind(TemporalDirector director, EncounterController encounter)
        {
            _director = director;
            _encounter = encounter;
            _origin = transform.localPosition;
            _restRotation = transform.localRotation;
            // Keep the serialized shape and layer. The artwork is a separate, collider-free skin.
            if (Mathf.Abs(_rotationDegrees) <= .01f)
            {
                foreach (var obstacle in _obstacles)
                {
                    if (obstacle is BoxCollider && obstacle.name == "Armoured Moving Housing" && obstacle.enabled && !obstacle.isTrigger)
                    {
                        _carriageHull = obstacle;
                        break;
                    }
                }
            }
        }

        internal override void CollectColliders(List<Collider> colliders)
        {
            colliders.AddRange(_obstacles);
        }

        internal override void ResetState()
        {
            _state = new Snapshot { Phase = _phase };
            UpdatePose();
        }

        internal override void Simulate(float step)
        {
            if (_encounter.State != EncounterState.Active)
            {
                return;
            }

            var previous = _state;
            _state.Phase = Mathf.Repeat(_state.Phase + step / _period, 1f);
            UpdatePose();
            if (_carriageHull != null ? CarriageObstructed(previous) : !_director.IsPlayerProtected && TouchesPlayer())
            {
                RestoreState(previous);
            }
        }

        private void UpdatePose()
        {
            var travel = (1f - Mathf.Cos(_state.Phase * Mathf.PI * 2f)) * 0.5f;
            transform.SetLocalPositionAndRotation(_origin + _travel * travel, _restRotation * Quaternion.AngleAxis(_rotationDegrees * _state.Phase, _rotationAxis));
            _state.Position = transform.localPosition;
            _state.Rotation = transform.localRotation;
        }

        private bool CarriageObstructed(in Snapshot previous)
        {
            var hull = (BoxCollider)_carriageHull;
            var part = hull.transform;
            var shift = transform.parent.TransformVector(_state.Position - previous.Position);
            var distance = shift.magnitude;
            if (distance <= .000001f) return false;

            // The authored bodies are translations only. Query the actual box at provisional
            // poses; do not move/sync the world repeatedly, and don't use casts that miss
            // initial overlaps. Play ticks on these assets move the box only a few cm.
            var steps = Mathf.CeilToInt(distance / .035f);
            var newPosition = part.position;
            var oldPosition = newPosition - shift;
            var rotation = part.rotation;
            var centerBias = part.TransformVector(hull.center);
            var hullRadius = Vector3.Scale(hull.size, part.lossyScale).magnitude * .5f;

            bool Obstructs(Collider body)
            {
                if (body == null || !body.enabled || !body.gameObject.activeInHierarchy) return false;
                var bounds = body.bounds;
                var range = hullRadius + bounds.extents.magnitude + distance * .5f;
                if ((bounds.center - ((oldPosition + newPosition) * .5f + centerBias)).sqrMagnitude > range * range) return false;

                var t = body.transform;
                var depth = Physics.ComputePenetration(hull, oldPosition, rotation, body, t.position, t.rotation, out _, out var overlap)
                    ? overlap : 0f;
                for (var index = 1; index <= steps; index++)
                {
                    var position = oldPosition + shift * (index / (float)steps);
                    if (Physics.ComputePenetration(hull, position, rotation, body, t.position, t.rotation, out _, out var next))
                    {
                        // Allow separation from an overlap restored by a player-only rewind,
                        // but never move into a previously clear actor or worsen its overlap.
                        if (depth <= 0f || next > depth + .00001f) return true;
                        depth = next;
                    }
                    else depth = 0f;
                }
                return false;
            }

            if (!_director.IsPlayerProtected && Obstructs(_director.PlayerCapsule)) return true;
            foreach (var enemy in _encounter.Enemies)
            {
                if (enemy != null && Obstructs(enemy.MachineryBody)) return true;
            }
            return false;
        }

        // The guard pathfinder's generic capsule is narrower than the turning body
        // boxes of some prefabs. Reserve only the measured turn envelope beside a
        // carriage, not a bigger capsule against every wall in the game.
        internal bool BlocksGroundRoute(Vector3 from, Vector3 to, float radius, float halfHeight)
        {
            if (_carriageHull is not BoxCollider hull || !hull.enabled || !hull.gameObject.activeInHierarchy) return false;
            var t = hull.transform;
            var center = t.TransformPoint(hull.center);
            var extent = Vector3.Scale(hull.size, t.lossyScale) * .5f;
            extent = new Vector3(Mathf.Abs(extent.x), Mathf.Abs(extent.y), Mathf.Abs(extent.z));
            var delta = to - from;
            var length = delta.magnitude;
            var possible = extent.magnitude + radius + halfHeight + length * .5f;
            if (((from + to) * .5f - center).sqrMagnitude > possible * possible) return false;

            var unrotate = Quaternion.Inverse(t.rotation);
            var origin = unrotate * (from - center);
            var change = unrotate * delta;
            float Clearance(Vector3 point)
            {
                if (Mathf.Abs(point.y) > extent.y + halfHeight) return float.PositiveInfinity;
                var x = Mathf.Abs(point.x) - extent.x;
                var z = Mathf.Abs(point.z) - extent.z;
                if (x <= 0f && z <= 0f) return Mathf.Max(x, z);
                x = Mathf.Max(0f, x);
                z = Mathf.Max(0f, z);
                return Mathf.Sqrt(x * x + z * z);
            }

            var prior = Clearance(origin);
            var samples = Mathf.Max(1, Mathf.CeilToInt(length / .11f));
            for (var i = 1; i <= samples; i++)
            {
                var clearance = Clearance(origin + change * (i / (float)samples));
                if (clearance < radius)
                {
                    if (prior >= radius || clearance + .00001f < prior) return true;
                }
                prior = clearance;
            }
            return false;
        }

        private bool TouchesPlayer()
        {
            var capsule = _director.PlayerCapsule;
            var player = capsule.transform;
            var center = player.TransformPoint(capsule.center);
            foreach (var obstacle in _obstacles)
            {
                var part = obstacle.transform;
                var radius = part.lossyScale.magnitude * 0.87f + capsule.height;
                if ((part.position - center).sqrMagnitude < radius * radius && Physics.ComputePenetration(capsule, player.position, player.rotation, obstacle, part.position, part.rotation, out _, out var depth) && depth > 0.004f)
                {
                    return true;
                }
            }

            return false;
        }

        private protected override Snapshot CaptureState() => _state;

        private protected override void RestoreState(in Snapshot snapshot)
        {
            _state = snapshot;
            transform.SetLocalPositionAndRotation(snapshot.Position, snapshot.Rotation);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            var start = Application.isPlaying ? transform.parent.TransformPoint(_origin) : transform.position;
            Gizmos.DrawLine(start, start + transform.parent.TransformVector(_travel));
            Gizmos.DrawWireSphere(start + transform.parent.TransformVector(_travel), 0.3f);
        }
#endif

        internal struct Snapshot
        {
            internal float Phase;
            internal Vector3 Position;
            internal Quaternion Rotation;
        }
    }
}

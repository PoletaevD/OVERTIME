using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal enum ArenaHazardKind
    {
        SweepingLaser,
        ElectricalPanel,
        SecurityBarrier
    }

    internal enum HazardPhase
    {
        Dormant,
        Warning,
        Active,
        Recovery
    }

    internal sealed class ArenaHazard : TemporalActor<ArenaHazard.Snapshot>
    {
        [SerializeField] private ArenaHazardKind _kind;
        [SerializeField] private GameObject _warning;
        [SerializeField] private GameObject _active;
        [SerializeField] private LineRenderer _beam;
        [SerializeField] private Vector3 _halfExtents = new(2f, 0.5f, 2f);
        [SerializeField] private float _length = 12f;
        [SerializeField] private float _sweepDegrees = 115f;
        [SerializeField] private float _delay = 2f;
        [SerializeField] private float _warningSeconds = 0.8f;
        [SerializeField] private float _activeSeconds = 1.2f;
        [SerializeField] private float _recoverySeconds = 2.8f;
        [SerializeField] private float _damageInterval = 0.65f;
        [SerializeField] private int _damage = 12;

        private TemporalDirector _director;
        private EncounterController _encounter;
        private bool _selected;
        private Snapshot _state;
        private static readonly int s_dispatchInk = Shader.PropertyToID("_DispatchInk");
        private Mesh _film;
        private Renderer _signal;
        private MeridianLaserArt _laserArt;
        private MaterialPropertyBlock _ink;

        internal ArenaHazardKind Kind => _kind;
        internal HazardPhase Phase => _state.Phase;
        internal float DamageCooldown => _state.DamageCooldown;

        internal void Bind(TemporalDirector director, EncounterController encounter, bool selected)
        {
            _director = director;
            _encounter = encounter;
            _selected = selected;
            PrepareSignal();
        }

        // Draw the same field on a wall or a ceiling. Local Y is the open side of
        // a panel; a curtain spans local XY. No new colliders, clocks or lights.
        private void PrepareSignal()
        {
            if (_beam != null && _laserArt == null)
            {
                _laserArt = MeridianLaserArt.Create(transform, _warning.transform, _active.transform, _beam);
                if (_laserArt != null) return;
            }

            if (!_selected || _signal != null || _laserArt != null)
            {
                return;
            }

            var material = Resources.Load<Material>("MERIDIAN Dispatch");
            if (material == null || !material.shader.isSupported)
            {
                return; // Keep the prefab presentation on unsupported hardware.
            }

            _ink = new MaterialPropertyBlock();
            if (_beam != null)
            {
                _signal = _beam;
                var socket = _active.GetComponentInChildren<MeshRenderer>(true);
                if (socket != null)
                {
                    _ink.SetColor("_BaseColor", MeridianPalette.Amber);
                    _ink.SetColor("_EmissionColor", (Color)MeridianPalette.Hot * 1.65f);
                    socket.SetPropertyBlock(_ink);
                    _ink.Clear();
                }
            }
            else
            {
                MeridianLaserArt.InstallFieldTerminals(transform, _kind, _halfExtents);
                _film = BuildField();
                gameObject.AddComponent<MeshFilter>().sharedMesh = _film;
                _signal = gameObject.AddComponent<MeshRenderer>();
                _signal.shadowCastingMode = ShadowCastingMode.Off;
                _signal.receiveShadows = false;
                _signal.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                _signal.lightProbeUsage = LightProbeUsage.Off;
                _signal.reflectionProbeUsage = ReflectionProbeUsage.Off;
                foreach (var strip in GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (strip.transform.IsChildOf(_warning.transform) || strip.transform.IsChildOf(_active.transform))
                    {
                        strip.enabled = false;
                    }
                }
            }

            _signal.sharedMaterial = material;
            _signal.enabled = false;
        }

        private Mesh BuildField()
        {
            // One batch per field. UV.z selects the face, so the two boundary
            // stamps and the side view agree with the capsule's contact planes.
            var vertices = new List<Vector3>(36);
            var uv = new List<Vector3>(36);
            var indices = new List<int>(54);

            void Face(Vector3 center, Vector3 u, Vector3 v, float layer)
            {
                var i = vertices.Count;
                vertices.Add(center - u - v);
                vertices.Add(center - u + v);
                vertices.Add(center + u + v);
                vertices.Add(center + u - v);
                uv.Add(new Vector3(0, 0, layer));
                uv.Add(new Vector3(0, 1, layer));
                uv.Add(new Vector3(1, 1, layer));
                uv.Add(new Vector3(1, 0, layer));
                indices.Add(i);
                indices.Add(i + 1);
                indices.Add(i + 2);
                indices.Add(i);
                indices.Add(i + 2);
                indices.Add(i + 3);
            }

            var x = Vector3.right * _halfExtents.x;
            var y = Vector3.up * _halfExtents.y;
            var z = Vector3.forward * _halfExtents.z;
            if (_kind == ArenaHazardKind.ElectricalPanel)
            {
                // Inverted cable trays and the Dynamo drum project up to 47 cm
                // out of the architecture. Register the foil above those, but
                // still inside the live field. Ground strips stay close to the deck.
                var deck = Vector3.Dot(transform.up, Vector3.up) > .9f;
                var surface = Vector3.up * Mathf.Min(deck ? .045f : .376f, _halfExtents.y);
                var foot = Vector3.down * .135f;
                for (var side = -1; side <= 1; side += 2)
                {
                    var rail = (surface + y) * .5f;
                    var edge = (y - surface) * .5f;
                    Face(rail + z * side, x, edge, 1);
                    Face(rail + x * side, z, edge, 1);
                    var baseLine = (surface + foot) * .5f;
                    var lip = (surface - foot) * .5f;
                    Face(baseLine + z * side, x, lip, 2);
                    Face(baseLine + x * side, z, lip, 2);
                }

                Face(surface, x, z, 0);
            }
            else
            {
                Face(Vector3.zero, x, y, 0);
                for (var side = -1; side <= 1; side += 2)
                {
                    Face(z * side, x, y, 1);
                    Face(x * side, y, z, 2);
                    Face(y * side, x, z, 2);
                }
            }

            var mesh = new Mesh { name = "MERIDIAN / live register" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            return mesh;
        }

        private void OnDestroy()
        {
            if (_film != null)
            {
                Destroy(_film);
            }
        }

        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces)
        {
            PrintSignal(!showTraces);
        }

        private void PrintSignal(bool reducedMotion)
        {
            if (_signal == null || !_signal.enabled)
            {
                return;
            }

            var live = _state.Phase == HazardPhase.Active;
            var seconds = live ? _activeSeconds : _warningSeconds;
            var progress = Mathf.Clamp01(1f - _state.Remaining / seconds);
            var role = _beam != null ? 5 : _kind == ArenaHazardKind.ElectricalPanel ? 3 : 4;
            _ink.SetVector(s_dispatchInk, new Vector4(role, progress, live ? 1f : 0f, reducedMotion ? 1f : 0f));
            _signal.SetPropertyBlock(_ink);
        }

        internal override void ResetState()
        {
            _state = new Snapshot { Remaining = _delay, Armed = _selected };
            ApplyPresentation();
        }

        internal void Disarm()
        {
            _state = default;
            ApplyPresentation();
        }

        internal override void Simulate(float step)
        {
            if (!_state.Armed || _encounter.State != EncounterState.Active)
            {
                return;
            }

            _state.Remaining -= step;
            _state.DamageCooldown = Mathf.Max(0f, _state.DamageCooldown - step);
            if (_state.Remaining <= 0f)
            {
                _state.Phase = _state.Phase switch
                {
                    HazardPhase.Dormant or HazardPhase.Recovery => HazardPhase.Warning,
                    HazardPhase.Warning => HazardPhase.Active,
                    _ => HazardPhase.Recovery
                };

                _state.Remaining += _state.Phase switch
                {
                    HazardPhase.Warning => _warningSeconds,
                    HazardPhase.Active => _activeSeconds,
                    _ => _recoverySeconds
                };
                if (_state.Phase is HazardPhase.Warning or HazardPhase.Active)
                {
                    var cue = _state.Phase == HazardPhase.Warning ? FieldCue.TrapWarn : _kind == ArenaHazardKind.SweepingLaser ? FieldCue.LaserLive : FieldCue.GridLive;
                    _director.Sound(cue, transform.position);
                }

                ApplyPresentation();
            }

            if (_kind == ArenaHazardKind.SweepingLaser && _state.Phase is HazardPhase.Warning or HazardPhase.Active)
            {
                UpdateBeam();
            }

            if (_state.Phase != HazardPhase.Active || _state.DamageCooldown > 0f || !_director.CanDamagePlayer)
            {
                return;
            }

            var capsule = _director.PlayerCapsule;
            var center = capsule.transform.TransformPoint(capsule.center);
            var offset = capsule.transform.up * (capsule.height * 0.5f - capsule.radius);
            var start = center + offset;
            var end = center - offset;
            var hit = _kind == ArenaHazardKind.SweepingLaser ? BeamTouchesPlayer(start, end, capsule.radius) : InHazardVolume(start, end, capsule.radius);
            if (hit && _director.DamagePlayer(_damage, transform.position))
            {
                _state.DamageCooldown = _damageInterval;
            }
        }

        private void UpdateBeam()
        {
            var direction = BeamDirection();
            _state.BeamLength = Physics.Raycast(transform.position, direction, out var wall, _length, 1, QueryTriggerInteraction.Ignore) ? wall.distance : _length;
            DrawBeam(direction);
        }

        private void DrawBeam(Vector3 direction)
        {
            if (_laserArt != null)
            {
                var charge = Mathf.Clamp01(1f - _state.Remaining / Mathf.Max(.001f, _warningSeconds));
                _laserArt.Show(direction, _state.BeamLength, _state.Phase, charge, _director.ReducedMotion);
                return;
            }

            if (_state.Phase == HazardPhase.Warning)
            {
                var charge = Mathf.Clamp01(1f - _state.Remaining / _warningSeconds);
                _beam.widthMultiplier = Mathf.Lerp(0.032f, 0.095f, charge * charge);
                _beam.startColor = _beam.endColor = Color.Lerp(new Color(1f, 0.66f, 0.16f), new Color(1f, 0.26f, 0.08f), charge);
            }
            else
            {
                _beam.widthMultiplier = .115f;
                _beam.startColor = _beam.endColor = new Color(1f, .16f, .06f);
            }

            _beam.SetPosition(0, transform.position);
            _beam.SetPosition(1, transform.position + direction * _state.BeamLength);
        }

        private Vector3 BeamDirection()
        {
            var progress = _state.Phase == HazardPhase.Active ? Mathf.Clamp01(1f - _state.Remaining / _activeSeconds) : 0f;
            return transform.rotation * Quaternion.AngleAxis((progress - 0.5f) * _sweepDegrees, Vector3.up) * Vector3.forward;
        }

        private bool BeamTouchesPlayer(Vector3 start, Vector3 end, float radius)
        {
            var origin = transform.position;
            var beamEnd = origin + BeamDirection() * _state.BeamLength;
            // Keep the original radius threshold (the beam's core axis versus capsule radius);
            // the soft visual halo is telegraphy, not an enlarged damaging volume.
            return SegmentDistanceSquared(start, end, origin, beamEnd) <= radius * radius;
        }

        internal static float SegmentDistanceSquared(Vector3 startA, Vector3 endA, Vector3 startB, Vector3 endB)
        {
            var u = endA - startA;
            var v = endB - startB;
            var offset = startA - startB;
            var a = Vector3.Dot(u, u);
            var e = Vector3.Dot(v, v);
            var f = Vector3.Dot(v, offset);
            const float epsilon = .0000001f;
            float s;
            float t;
            if (a <= epsilon)
            {
                s = 0f;
                t = e <= epsilon ? 0f : Mathf.Clamp01(f / e);
            }
            else
            {
                var c = Vector3.Dot(u, offset);
                if (e <= epsilon)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    var b = Vector3.Dot(u, v);
                    var ds = a * e - b * b;
                    s = ds > epsilon ? Mathf.Clamp01((b * f - c * e) / ds) : 0f;
                    t = (b * s + f) / e;
                    if (t <= 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t >= 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }
            return (offset + u * s - v * t).sqrMagnitude;
        }


        private bool InHazardVolume(Vector3 start, Vector3 end, float radius)
        {
            var a = transform.InverseTransformPoint(start);
            var b = transform.InverseTransformPoint(end);
            var segment = b - a;
            var low = 0f;
            var high = 1f;
            for (var axis = 0; axis < 3; axis++)
            {
                var limit = _halfExtents[axis] + radius;
                if (Mathf.Abs(segment[axis]) <= 0.00001f)
                {
                    if (Mathf.Abs(a[axis]) > limit)
                    {
                        return false;
                    }

                    continue;
                }

                var near = (-limit - a[axis]) / segment[axis];
                var far = (limit - a[axis]) / segment[axis];
                low = Mathf.Max(low, Mathf.Min(near, far));
                high = Mathf.Min(high, Mathf.Max(near, far));
                if (low > high)
                {
                    return false;
                }
            }

            return true;
        }

        private void ApplyPresentation()
        {
            var warning = _state.Phase == HazardPhase.Warning;
            var active = _state.Phase == HazardPhase.Active;
            _warning.SetActive(warning);
            _active.SetActive(active);
            if (_signal != null)
            {
                _signal.enabled = warning || active;
                PrintSignal(_director.ReducedMotion);
            }

            if (_beam != null)
            {
                _beam.enabled = warning || active;
                if (_beam.enabled)
                {
                    // Restored warning width and tip must match the captured tick.
                    DrawBeam(BeamDirection());
                }
                else
                {
                    _laserArt?.Hide();
                }
            }
        }

        private protected override Snapshot CaptureState() => _state;

        private protected override void RestoreState(in Snapshot snapshot)
        {
            _state = snapshot;
            ApplyPresentation();
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.matrix = transform.localToWorldMatrix;
            if (_kind == ArenaHazardKind.SweepingLaser)
            {
                Gizmos.DrawRay(Vector3.zero, Quaternion.AngleAxis(-_sweepDegrees * 0.5f, Vector3.up) * Vector3.forward * _length);
                Gizmos.DrawRay(Vector3.zero, Quaternion.AngleAxis(_sweepDegrees * 0.5f, Vector3.up) * Vector3.forward * _length);
            }
            else
            {
                Gizmos.DrawWireCube(Vector3.zero, _halfExtents * 2f);
            }

            Gizmos.matrix = Matrix4x4.identity;
        }
#endif

        internal struct Snapshot
        {
            internal bool Armed;
            internal HazardPhase Phase;
            internal float Remaining;
            internal float DamageCooldown;
            internal float BeamLength;
        }
    }
}

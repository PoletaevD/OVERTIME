using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal enum AnnexDuty { None, Reader, Ward, Carbon, Surety, Press, Reclaim }

    internal sealed partial class SecurityEnemy
    {
        private AnnexDuty _annexDuty;
        private AnnexEnemyInstrument _annexInstrument;

        internal AnnexDuty Duty => _annexDuty;
        internal void ConfigureAnnex(int marker)
        {
            var duty = _kind == SecurityEnemyKind.Auditor ? AnnexDuty.Reader :
                _kind == SecurityEnemyKind.Guard ? AnnexDuty.Ward : AnnexDuty.None;
            if (duty == AnnexDuty.None || _annexInstrument != null) return;
            _annexDuty = duty;
            _annexInstrument = AnnexEnemyInstrument.Create(this, duty, marker);
        }

        // All gameplay clocks, aim and attack phase are already included in AiState snapshots.
        private bool SimulateAnnex(Vector3 target, float step, Vector3 previousPosition)
        {
            if (_annexDuty == AnnexDuty.None) return false;
            if (_machine != null) return SimulateMachine(target, step);
            if (_plant != null) return SimulatePlant(target, step);
            bool ward = _annexDuty == AnnexDuty.Ward;
            if (ward) _state.GuardPursuingPlayer |= _state.SeesPlayer;
            var origin = ward ? BarrelOrigin : AttackOrigin;
            var delta = target - origin;
            if (_state.State == SecurityEnemyState.Attacking && _state.PhaseRemaining > 0f)
            {
                if (ward) AdvanceGuardLocomotion(Vector3.zero, step);
                return true;
            }

            if (_state.Cooldown > 0f)
            {
                _state.State = SecurityEnemyState.Recovering;
                _state.DirectionLocked = false;
                if (_state.SeesPlayer) TurnToward(delta, step);
                if (ward) AdvanceGuardLocomotion(Vector3.zero, step);
                return true;
            }

            if (_state.State == SecurityEnemyState.Aiming)
            {
                if (_state.PhaseRemaining <= 0f)
                {
                    _state.State = SecurityEnemyState.Attacking;
                    _state.PhaseRemaining = .13f;
                    _state.Cooldown = ward ? 1.59f : 2.2f;
                    _state.Recoil = 1f;
                    _state.Attacks++;
                    bool struck = false;
                    for (int ray = 0; ray < (ward ? 3 : 1); ray++)
                    {
                        AnnexProbe(origin, AnnexRay(ray), _director.CanDamagePlayer, out var hitsPlayer);
                        struck |= hitsPlayer;
                    }
                    if (struck) _director.DamagePlayer(ScaledDamage(ward ? 15 : 18), origin);
                    _director.Sound(ward ? FieldCue.GuardFire : FieldCue.AuditorFire, origin);
                }
                if (ward) AdvanceGuardLocomotion(Vector3.zero, step);
                return true;
            }

            var range = ward ? 10.5f : 22f;
            if (_state.SeesPlayer && delta.sqrMagnitude <= range * range)
            {
                TurnToward(delta, step);
                if (delta.sqrMagnitude > .01f && Vector3.Angle(_state.Aim, delta) < 8f)
                {
                    _state.Aim = delta.normalized;
                    _state.DirectionLocked = true;
                    _state.State = SecurityEnemyState.Aiming;
                    _state.PhaseRemaining = ward ? .72f : .92f;
                    if (ward) _director.Sound(FieldCue.TrapWarn, origin);
                    else _director.StartAuditorCharge(origin);
                    return true;
                }
            }

            _state.State = SecurityEnemyState.Idle;
            _state.DirectionLocked = false;
            if (ward)
            {
                if (_director.HasLivingPlayer && _state.GuardPursuingPlayer &&
                    (!_state.SeesPlayer || delta.sqrMagnitude > range * range))
                    MoveGuardToFiringLine(target, step * .88f);
                else if (!_state.SeesPlayer)
                {
                    var heading = MoveOnRoute(step * .62f);
                    if (heading.sqrMagnitude > .0001f) TurnToward(heading, step);
                }
                var motion = transform.position - previousPosition;
                if (motion.sqrMagnitude > .000001f) _state.State = SecurityEnemyState.Moving;
                AdvanceGuardLocomotion(motion, step);
            }
            return true;
        }

        private float AnnexVulnerability()
        {
            if (_plant != null && _state.State == SecurityEnemyState.Recovering) return Press ? 1.6f : 1.25f;
            if (_annexDuty != AnnexDuty.Ward) return 1f;
            return _state.State == SecurityEnemyState.Recovering ? 1.55f : .76f;
        }

        private Vector3 AnnexRay(int i) => i == 0 ? _state.Aim :
            Quaternion.AngleAxis(i == 1 ? -8f : 8f, Vector3.up) * _state.Aim;

        private float AnnexProbe(Vector3 origin, Vector3 direction, bool players, out bool hitPlayer)
        {
            var capsule = _director.PlayerCapsule;
            float range = _annexDuty == AnnexDuty.Ward ? 12.25f : 24f;
            var layers = players ? _geometry.value | (1 << capsule.gameObject.layer) : _geometry.value;
            if (Physics.Raycast(origin, direction, out var hit, range, layers, QueryTriggerInteraction.Ignore))
            {
                hitPlayer = players && hit.collider == capsule;
                return hit.distance;
            }
            hitPlayer = false;
            return range;
        }

        private void AnnexPresent()
        {
            if (_annexInstrument == null) return;
            bool shown = !_deathCommitted && _encounterReady && _health.Alive;
            bool ward = _annexDuty == AnnexDuty.Ward;
            bool tell = shown && _state.State is SecurityEnemyState.Aiming or SecurityEnemyState.Attacking;
            bool active = _state.State == SecurityEnemyState.Attacking;
            bool open = _state.State == SecurityEnemyState.Recovering;
            _annexInstrument.Display(shown, open, tell, active, _state.PhaseRemaining);
            if (!tell) return;
            var origin = ward ? BarrelOrigin : AttackOrigin;
            for (int ray = 0; ray < (ward ? 3 : 1); ray++)
            {
                var direction = AnnexRay(ray);
                _annexInstrument.Lane(ray, origin, origin + direction * AnnexProbe(origin, direction, false, out _));
            }
        }
    }

    internal sealed class AnnexEnemyInstrument : MonoBehaviour
    {
        private readonly LineRenderer[] _lanes = new LineRenderer[3];
        private readonly Transform[] _wings = new Transform[2];
        private static readonly int s_tint = Shader.PropertyToID("_Tint");
        private static readonly int s_style = Shader.PropertyToID("_FlightStyle");
        private MaterialPropertyBlock _ink;
        private Material _material;
        private SecurityEnemy _host;
        private AnnexDuty _duty;

        internal static AnnexEnemyInstrument Create(SecurityEnemy host, AnnexDuty duty, int marker)
        {
            var part = new GameObject(duty == AnnexDuty.Ward ? "Annex / folding ledger" : "Annex / reader forks");
            part.transform.SetParent(host.transform, false);
            var instrument = part.AddComponent<AnnexEnemyInstrument>();
            instrument._duty = duty;
            instrument._host = host;
            var ward = duty == AnnexDuty.Ward;
            var tracer = Resources.Load<Material>("Projectile Forms/Flight Tracer");
            var shell = Resources.Load<Shader>("Meridian Structure");
            if (shell != null)
            {
                instrument._material = new Material(shell) { name = "Annex / enamel binding" };
                if (!ward) part.transform.position = host.AttackOrigin;
                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    var pivot = ward ? new Vector3(side * .204f, .416f, -.086f) : new Vector3(side * .364f, 0f, .04f);
                    var wing = Binding(ward, side).Bake(part.transform, i == 0 ? "Left hinge" : "Right hinge", instrument._material, pivot);
                    instrument._wings[i] = wing.transform;
                }
            }

            if (tracer != null)
            {
                instrument._ink = new MaterialPropertyBlock();
                instrument._ink.SetVector(s_tint, ward ? new Vector4(1f, .432f, .086f, .96f) : new Vector4(.55f, .48f, 1f, .98f));
            }
            for (int i = 0; i < (duty == AnnexDuty.Ward ? 3 : 1); i++)
            {
                var paint = new GameObject("Locked trajectory");
                paint.transform.SetParent(part.transform, false);
                var line = paint.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                if (tracer != null) line.sharedMaterial = tracer;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                instrument._lanes[i] = line;
            }
            part.SetActive(false);
            return instrument;
        }

        // Shoulder bindings and the reader's bookends are attached to the actor,
        // not stacked over its name. One baked renderer per half; no primitive colliders.
        private static MeridianMesh Binding(bool ward, int side)
        {
            var art = new MeridianMesh();
            var spine = MeridianPalette.Graphite;
            var top = MeridianPalette.Ivory;
            var metal = MeridianPalette.Alloy;
            var tab = ward ? MeridianPalette.Pigment(0xf6a949) : MeridianPalette.Pigment(0xbdb8ff);
            if (ward)
            {
                art.Beam(new Vector3(-side * .12f, -.05f, 0f), new Vector3(side * .11f, .067f, 0f), .105f, .088f, spine);
                art.Shell(new Vector3(side * .108f, .046f, .014f), new Vector3(.277f, .156f, .211f), .046f, spine, .009f);
                art.Shell(new Vector3(side * .108f, .142f, .014f), new Vector3(.256f, .047f, .198f), .036f, top, .007f);
                for (int i = 0; i < 3; i++)
                {
                    var pos = new Vector3(side * (.105f + .019f * i), .10f - .052f * i, .138f);
                    art.Box(pos, new Vector3(.187f, .045f, .055f), metal);
                    art.Box(pos + Vector3.forward * .031f, new Vector3(.155f, .028f, .012f), tab, Surface.Luminous, 1.05f);
                }
                art.Box(new Vector3(side * .246f, .055f, .015f), new Vector3(.016f, .092f, .104f), tab);
            }
            else
            {
                art.Shell(new Vector3(0f, .054f, .023f), new Vector3(.215f, .32f, .23f), .042f, spine, .012f);
                for (int i = 0; i < 2; i++)
                {
                    var pos = new Vector3(side * .026f, i * .208f - .034f, .225f);
                    art.Shell(pos, new Vector3(.128f, .104f, .546f), .028f, top, .009f);
                    art.Box(pos + Vector3.forward * .285f, new Vector3(.108f, .078f, .05f), spine);
                    art.Box(pos + Vector3.forward * .315f, new Vector3(.087f, .049f, .018f), tab, Surface.Luminous, 1.16f);
                    art.Box(pos + new Vector3(side * .064f, 0f, .035f), new Vector3(.012f, .036f, .37f), tab, Surface.Luminous);
                }
            }
            return art;
        }

        internal void Display(bool show, bool open, bool tell, bool active, float remaining)
        {
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
            if (!show) return;
            if (_duty == AnnexDuty.Ward)
            {
                if (_wings[0] != null) _wings[0].localRotation = Quaternion.Euler(0, open ? -54f : 0f, open ? -32f : 0f);
                if (_wings[1] != null) _wings[1].localRotation = Quaternion.Euler(0, open ? 54f : 0f, open ? 32f : 0f);
            }

            else if (_host.Aim.sqrMagnitude > .001f)
            {
                transform.rotation = Quaternion.LookRotation(_host.Aim, _host.transform.up);
            }

            if (tell && _ink != null)
            {
                _ink.SetVector(s_style, new Vector4(14f, 0f, 1f, active ? 1f : 0f));
            }
            foreach (var line in _lanes)
            {
                if (line == null) continue;
                line.enabled = tell;
                if (tell)
                {
                    var width = active ? .092f : Mathf.Lerp(.015f, .046f, 1f - Mathf.Clamp01(remaining));
                    if (_ink != null)
                    {
                        width = active ? .141f : .009f + width * 1.85f;
                        line.SetPropertyBlock(_ink);
                    }
                    line.startWidth = width;
                    line.endWidth = width;
                }
            }
        }

        internal void Lane(int index, Vector3 origin, Vector3 end)
        {
            var line = _lanes[index];
            if (line == null) return;
            line.SetPosition(0, origin);
            line.SetPosition(1, end);
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}

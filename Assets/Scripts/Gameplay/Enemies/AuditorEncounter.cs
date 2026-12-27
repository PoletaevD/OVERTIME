using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    // One world actor owns pose, pattern clock and aim lock. The ordinary hostile pool owns every travelling pearl.
    internal sealed class AuditorEncounter : TemporalActor<AuditorEncounter.Frame>, ICombatDamageable
    {
        internal enum Pattern { Seals, DoubleHelix, Ledger, Divisions, CarbonCopy, Rosette }
        internal struct Frame
        {
            internal int Tick, Age, Cycle, Phase;
            internal float Hp, Opening, Yaw;
            internal Vector3 Axis, Origin;
        }
        internal Frame State => _f;
        internal Pattern CurrentPattern => Select(_f.Phase, _f.Cycle);
        internal const int Tell = 100, Release = 300, Period = 430;
        [SerializeField] internal TemporalDirector Director;
        [SerializeField] internal TemporalProjectileEmitter Pearls;
        [SerializeField] internal Transform ExitSeal;
        private Frame _f;
        private Collider[] _parts;
        private MeshRenderer[] _shellMeshes;
        private MeshRenderer _prism;
        private Collider _core;
        private Vector3 _home, _coreScale;
        private Quaternion _rest;
        private readonly Transform[] _petals = new Transform[4];
        private readonly Vector3[] _bases = new Vector3[4];
        private readonly Quaternion[] _rotations = new Quaternion[4];
        private MaterialPropertyBlock _ink;
        private static readonly int Glow = Shader.PropertyToID("_EmissionColor");
        public CombatHealth Health { get; private set; }
        public int RewardId => 209001;
        internal Collider Core => _core;
        internal bool VictoryReady => _f.Phase == 4 && _f.Age >= 84;
        internal float Fraction => Mathf.Clamp01(_f.Hp * 3 / Health.Maximum - (3 - _f.Phase));
        internal override bool AllowsGravityAttachment => false;

        internal override void Initialize(int capacity)
        {
            if (_parts == null)
            {
                _home = transform.position;
                _rest = transform.rotation;
                _ink = new MaterialPropertyBlock();
                Health = GetComponent<CombatHealth>();
                var colliders = new List<Collider>(7);
                _shellMeshes = GetComponentsInChildren<MeshRenderer>();
                foreach (var r in _shellMeshes)
                {
                    // One tight query hull per moving piece; the empty space between plates stays shoot-through.
                    var bounds = r.GetComponent<MeshFilter>().sharedMesh.bounds;
                    var collider = r.gameObject.AddComponent<BoxCollider>();
                    collider.center = bounds.center;
                    collider.size = Vector3.Scale(bounds.size, new Vector3(.84f, .8f, .9f));
                    colliders.Add(collider);
                    if (r.name.Contains("Audit prism"))
                    {
                        _prism = r; _core = collider; _coreScale = r.transform.localScale;
                    }
                    if (!r.name.StartsWith("Pivot - ")) continue;
                    int i = (r.name.Contains("Starboard") ? 2 : 0) + (r.name.Contains("keel") ? 1 : 0);
                    _petals[i] = r.transform; _bases[i] = r.transform.localPosition; _rotations[i] = r.transform.localRotation;
                }
                _parts = colliders.ToArray();
                Pearls.ConfigureAuditPool(Director, 160);
            }
            base.Initialize(capacity);
        }
        internal override void ResetState()
        {
            _f = new Frame { Phase = 1, Hp = Health.Maximum, Axis = Vector3.back, Origin = _home };
            Health.Restore(Health.Maximum);
            LockAim();
            Pose();
        }
        internal override void CollectColliders(List<Collider> target) => target.AddRange(_parts);
        private protected override Frame CaptureState() => _f;
        private protected override void RestoreState(in Frame value)
        {
            _f = value; Health.RestorePrecise(_f.Hp); Pose();
        }
        internal static Pattern Select(int phase, int cycle) => phase switch
        {
            1 => cycle % 2 == 0 ? Pattern.Seals : Pattern.DoubleHelix,
            2 => (cycle % 3) switch { 0 => Pattern.Ledger, 1 => Pattern.Divisions, _ => Pattern.DoubleHelix },
            _ => (cycle % 4) switch { 0 => Pattern.Rosette, 1 => Pattern.CarbonCopy, 2 => Pattern.Divisions, _ => Pattern.Ledger }
        };
        public DamageResult Hit(Collider hit, float amount, bool reducedMotion, out bool weakPoint)
        {
            weakPoint = hit == _core;
            if (!Health.Alive || !weakPoint && System.Array.IndexOf(_parts, hit) < 0) return default;
            var damage = Health.ApplyFractionalDamage(amount * (weakPoint ? (_f.Age >= Release ? 1.85f : 1.25f) : .42f));
            _f.Hp = Health.PreciseCurrent;
            int phase = _f.Hp <= 0 ? 4 : _f.Hp <= Health.Maximum / 3f ? 3 : _f.Hp <= Health.Maximum * 2f / 3 ? 2 : 1;
            if (phase != _f.Phase)
            {
                _f.Phase = phase; _f.Age = 0; _f.Cycle = 0;
                LockAim();
                Director.Sound(phase == 4 ? FieldCue.RoomClear : FieldCue.Protocol, transform.position);
                if (phase == 4) Pearls.ClearOwner(transform);
                Pose();
            }
            return damage;
        }
        private void LockAim()
        {
            _f.Origin = _f.Tick == 0 ? _home : transform.position;
            Vector3 delta = Director.ControlledPlayer.AimRay.origin - _f.Origin;
            _f.Axis = delta.sqrMagnitude > .01f ? delta.normalized : Vector3.back;
        }
        internal override void Simulate(float step)
        {
            if (VictoryReady) return;
            _f.Tick++; _f.Age++;
            if (_f.Phase < 4)
            {
                if (_f.Age >= Period) { _f.Cycle++; _f.Age = 0; LockAim(); }
                Vector3 target = Vector3.ProjectOnPlane(Director.ControlledPlayer.AimRay.origin - transform.position, Vector3.up);
                if (target.sqrMagnitude > .02f) _f.Yaw = Mathf.MoveTowardsAngle(_f.Yaw, Vector3.SignedAngle(Vector3.back, target, Vector3.up), step * 95f);
                if (_f.Age == 2) Director.Sound(FieldCue.TrapWarn, transform.position);
                if (_f.Age == Tell) Director.Sound(FieldCue.GridLive, transform.position);
            }
            float flare = _f.Age < Tell ? .24f * Mathf.SmoothStep(0, 1, _f.Age / (float)Tell) : _f.Age >= Release ? .30f : .07f;
            _f.Opening = Mathf.MoveTowards(_f.Opening, (_f.Phase - 1) * .76f + flare, step * 1.7f);
            Pose();
            if (_f.Phase < 4 && _f.Age >= Tell && _f.Age < Release) Emit(_f.Age - Tell);
        }
        private void Pose()
        {
            bool dead = _f.Phase == 4;
            float t = _f.Tick / 120f, collapse = dead ? Mathf.SmoothStep(0, 1, _f.Age / 84f) : 0;
            Vector3 sway = new Vector3(3.2f * Mathf.Sin(t * .35f), .56f * Mathf.Sin(t * .87f), 1.12f * Mathf.Sin(t * .58f));
            transform.SetPositionAndRotation(_home + sway - Vector3.up * collapse * 2.2f, Quaternion.AngleAxis(_f.Yaw, Vector3.up) * _rest);
            float prelude = !dead && _f.Age < Tell ? Mathf.Sin(Mathf.PI * _f.Age / Tell) : 0f;
            Pattern motif = CurrentPattern;
            for (int i = 0; i < 4; i++)
            {
                float side = i < 2 ? -1 : 1, row = i % 2 == 0 ? 1 : -1;
                Vector3 offset = new Vector3(side * (1.12f + .12f * Mathf.Sin(t * 1.8f + i)), row * .68f, .20f * Mathf.Sin(t + i)) * _f.Opening;
                // The armor previews the first volley: spread ranks, counter-turning banks, or a breathing ring.
                if (prelude > 0)
                {
                    if (motif == Pattern.Ledger) offset += new Vector3(side*.65f, -row*.18f, 0) * prelude;
                    else if (motif == Pattern.Divisions || motif == Pattern.DoubleHelix)
                        offset += new Vector3(side*.18f, side*row*.54f, 0) * prelude;
                    else offset += new Vector3(side*.28f, row*.34f, 0) * prelude;
                }
                var p = _petals[i];
                p.localPosition = _bases[i] + transform.InverseTransformVector(Quaternion.AngleAxis(_f.Yaw, Vector3.up) * offset);
                float wing = _f.Phase < 3 ? 0f : Mathf.Sin(t*1.65f + i*.8f)*8f;
                p.localRotation = Quaternion.AngleAxis(side * row * -16f * _f.Opening + wing * Mathf.Min(1f, _f.Opening), Quaternion.Inverse(_rest) * Vector3.forward) * _rotations[i];
            }
            for (int i = 0; i < _parts.Length; i++)
            {
                if (_parts[i].enabled == dead) _parts[i].enabled = !dead;
                if (_shellMeshes[i].enabled == VictoryReady) _shellMeshes[i].enabled = !VictoryReady;
            }
            float charge = _f.Age < Tell ? Mathf.SmoothStep(0, 1, _f.Age / (float)Tell) : _f.Age >= Release ? .88f : .15f;
            _prism.transform.localScale = _coreScale * (1f + .17f * charge + .09f * (_f.Phase - 1));
            _ink.SetColor(Glow, Color.Lerp(new Color(.01f,.9f,1.3f), _f.Age >= Release ? new Color(.2f,2.1f,2.5f) : new Color(2.4f,.55f,.08f), charge));
            _prism.SetPropertyBlock(_ink);
            if (ExitSeal && ExitSeal.gameObject.activeSelf == VictoryReady) ExitSeal.gameObject.SetActive(!VictoryReady);
        }

        // Lock each pattern to the player's bearing during its tell, never steer travelling pearls.
        private void Emit(int beat)
        {
            Vector3 z = _f.Axis, x = Vector3.Cross(Vector3.up,z);
            x = x.sqrMagnitude < .01f ? Vector3.right : x.normalized;
            Vector3 y = Vector3.Cross(z,x).normalized;
            Vector3 o = CurrentPattern == Pattern.CarbonCopy ? _f.Origin + z * .68f : _prism.bounds.center + z * .24f;
            void Shot(Vector3 origin, Vector3 direction, int ink, float speed = 5.65f) =>
                Pearls.TryLaunchAudit(origin, direction.normalized, speed, (byte)ink, transform);
            Vector3 Spoke(float a) => x * Mathf.Cos(a) + y * Mathf.Sin(a);
            float tau = 2 * Mathf.PI;
            switch (CurrentPattern)
            {
                case Pattern.Seals:
                    if (beat % 55 != 0) return;
                    for (int i=0; i<24; i++)
                    {
                        if ((i + beat / 55 * 2) % 12 < 3) continue;
                        float a = i * tau / 24;
                        Shot(o, z + Spoke(a) * (.36f + .17f * (beat / 55 % 2)) + y * (.13f * Mathf.Sin(2*a)), 1);
                    }
                    break;
                case Pattern.DoubleHelix:
                    if (beat % 6 != 0) return;
                    for (int j=0; j<4; j++)
                    {
                        float a = beat * .033f + j * tau / 4;
                        Shot(o + .28f * Spoke(a), z + Spoke(a) * (.35f + .13f * Mathf.Sin(beat*.017f)), j % 2 + 1);
                    }
                    break;
                case Pattern.Ledger:
                    if (beat % 56 != 0) return;
                    int wave = beat / 56, gate = wave % 2 == 0 ? -2 : 2;
                    for (int row=0; row<3; row++)
                    for (int col=-6; col<=6; col++)
                    {
                        if (Mathf.Abs(col-gate) <= 1) continue;
                        Shot(o + x * col * 1.06f + y * (row-1) * 1.18f, z, row==1 ? 3 : 1, 5.35f);
                    }
                    break;
                case Pattern.Divisions:
                    if (beat % 29 != 0) return;
                    for (int bank=0; bank<2; bank++)
                    {
                        int n = (beat/29 + bank*2) % 4;
                        Vector3 tip = _petals[n].position;
                        for(int lane=-3; lane<=3; lane++)
                            Shot(tip, z + x * (lane*.145f + (bank==0 ? -.21f : .21f)) + y * (.25f*Mathf.Sin(beat*.019f + bank*2f)), bank+1);
                    }
                    break;
                case Pattern.CarbonCopy:
                    if (beat % 48 != 0 && beat % 48 != 22) return;
                    bool echo = beat % 48 == 22;
                    for(int i=0;i<18;i++)
                    {
                        if (i%9 < 2) continue;
                        float a = i*tau/18 + (beat/48)*.35f;
                        Shot(o + (echo ? .55f*x : Vector3.zero), z + Spoke(a)*.42f, echo ? 3 : 1, echo ? 5.0f : 5.9f);
                    }
                    break;
                case Pattern.Rosette:
                    if (beat % 10 != 0) return;
                    for(int i=0;i<7;i++)
                    {
                        float a=i*tau/7 + beat*.019f, r=.37f+.23f*Mathf.Cos(beat*.065f);
                        Shot(o+Spoke(a)*.42f, z + Spoke(a)*r, (i+beat/40)%3+1, 5.8f);
                    }
                    break;
            }
        }
    }
}

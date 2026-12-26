using System.Collections.Generic;
using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    // An optional piece of room equipment, never an encounter slot or kill reward.
    internal sealed class ShieldGenerator : TemporalActor<float>, ICombatDamageable
    {
        internal const float Range = 14f, Capacity = 30f, Recovery = 24f, HitDelay = 1.5f;
        private SecurityEnemy[] _roster;
        private LineRenderer[] _links;
        private MeshRenderer _housing;
        private Vector3 Port => transform.TransformPoint(Vector3.up * .55f);
        internal BoxCollider Body { get; private set; }
        public CombatHealth Health { get; private set; }
        public int RewardId => -99; // reserved non-reward slot in room contact masks
        internal override bool AllowsGravityAttachment => false;

        internal static ShieldGenerator Install(Transform room, Pose mount, SecurityEnemy[] roster)
        {
            var host = new GameObject("Shield generator") { layer = roster[0].Body.gameObject.layer };
            host.transform.SetParent(room, false);
            host.transform.SetPositionAndRotation(mount.position, mount.rotation);
            var bank = host.AddComponent<ShieldGenerator>();
            bank._roster = roster;
            bank.Body = host.AddComponent<BoxCollider>();
            bank.Body.center = Vector3.up * .29f;
            bank.Body.size = new Vector3(.94f, .58f, .94f);
            bank.Health = host.AddComponent<CombatHealth>();
            bank.BuildHousing();
            var material = Resources.Load<Material>("Projectile Forms/Flight Tracer");
            var ink = new MaterialPropertyBlock();
            ink.SetVector("_Tint", new Vector4(.035f, 1.3f, 1.7f, 1f));
            bank._links = new LineRenderer[roster.Length];
            for (int i = 0; i < roster.Length; i++)
            {
                roster[i].Generator = bank;
                var wire = new GameObject("Shield link " + (i + 1));
                wire.transform.SetParent(host.transform, false);
                var line = wire.AddComponent<LineRenderer>();
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.startWidth = .07f;
                line.endWidth = .045f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.sharedMaterial = material;
                line.SetPropertyBlock(ink);
                line.enabled = false;
                bank._links[i] = line;
            }
            bank.ResetState();
            return bank;
        }

        private void BuildHousing()
        {
            var enamel = new Material(Resources.Load<Shader>("Meridian Structure")) { name = "Shield capacitor ceramic" };
            gameObject.AddComponent<OrientationArtMaterial>().Material = enamel;
            var cage = new MeridianMesh();
            cage.Box(Vector3.up * .065f, new Vector3(.96f, .13f, .96f), Graphite);
            cage.Box(Vector3.up * .16f, new Vector3(.84f, .08f, .84f), Alloy);
            for (int i = 0; i < 4; i++)
            {
                var turn = Quaternion.Euler(0, i * 90f, 0);
                cage.Box(turn * new Vector3(.34f, .32f, .32f), new Vector3(.11f, .34f, .11f), Ivory);
                cage.Box(turn * new Vector3(0, .28f, .40f), new Vector3(.48f, .045f, .035f), Cyan, Surface.Luminous, 2f, turn);
            }
            for (int i = 0; i < 3; i++)
                cage.Box(Vector3.up * (.24f + i * .12f), new Vector3(.56f, .075f, .56f), Cyan, Surface.Luminous, 2f, Quaternion.Euler(0, 45, 0));
            cage.Box(Vector3.up * .55f, new Vector3(.39f, .07f, .39f), Pearl, Surface.Shell, 1f, Quaternion.Euler(0, 45, 0));
            _housing = cage.Bake(transform, "Capacitor / floating plates", enamel);
        }

        internal bool Links(SecurityEnemy enemy) => Health.Alive && enemy.EncounterReady && enemy.Health.Alive &&
            enemy.isActiveAndEnabled && (enemy.transform.position - Port).sqrMagnitude <= Range * Range;

        public DamageResult Hit(Collider hit, float amount, bool reducedMotion, out bool weakPoint)
        {
            weakPoint = false;
            if (hit != Body) return default;
            var result = Health.ApplyFractionalDamage(amount);
            if (result.Killed)
            {
                foreach (var actor in _roster) actor.DropProjectedShield();
                Draw();
            }
            return result;
        }

        private void Draw()
        {
            Body.enabled = _housing.enabled = Health.Alive;
            for (int i = 0; i < _roster.Length; i++)
            {
                var line = _links[i];
                line.enabled = Links(_roster[i]);
                if (!line.enabled) continue;
                line.SetPosition(0, Port);
                line.SetPosition(1, _roster[i].Body.bounds.center);
            }
        }

        internal override void ResetState() { Health.Restore(Health.Maximum); Draw(); }
        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces) => Draw();
        internal override void Simulate(float step) { }
        internal override void CollectColliders(List<Collider> colliders) => colliders.Add(Body);
        private protected override float CaptureState() => Health.PreciseCurrent;
        private protected override void RestoreState(in float value) { Health.RestorePrecise(value); Draw(); }
    }
}

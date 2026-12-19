using System.Collections.Generic;
using UnityEngine;
using static Overtime.MeridianPalette;
using static Overtime.OrientationInlay;

namespace Overtime
{
    internal sealed class PracticeSeal : TemporalActor<float>, ICombatDamageable
    {
        private const float ContactDuration = .88f;
        private static readonly int s_incident = Shader.PropertyToID("_Incident");

        private BoxCollider _body;
        private MeshRenderer _halo;
        private MeshRenderer _stamp;
        private MaterialPropertyBlock _ink;
        private float _pulse;
        internal bool Witnessed { get; private set; }
        public CombatHealth Health { get; private set; }
        public int RewardId => 0;

        internal static PracticeSeal Fit(RoomRuntime room, Material enamel)
        {
            var stand = new GameObject("Practice seal / amber when struck");
            stand.transform.SetParent(room.transform, false);
            stand.transform.localPosition = new Vector3(-3.1f, 1.58f, 14.8f);
            var target = stand.AddComponent<PracticeSeal>();
            var rig = new GameObject("Proof surface") { layer = room.Markers[0].Enemy.Body.gameObject.layer };
            rig.transform.SetParent(stand.transform, false);
            target._body = rig.AddComponent<BoxCollider>();
            target._body.size = new Vector3(1.04f, 1.04f, .22f);
            target.Health = stand.AddComponent<CombatHealth>();
            if (enamel != null)
            {
                target.BuildFace(enamel);
            }

            target.ResetState();
            return target;
        }

        private void BuildFace(Material enamel)
        {
            // The hall already owns the iron backplate and oak foot. Seat the insert against
            // that plate; only the original proof surface registers contact.
            var frame = new MeridianMesh();
            Plate(frame, new Vector3(0, 0, .107f), 1.01f, 1.01f, .038f, .07f, Graphite);
            Plate(frame, new Vector3(0, 0, .017f), 1.04f, 1.04f, .168f, .072f, Ivory);
            Plate(frame, new Vector3(0, 0, -.067f), .977f, .977f, .026f, .211f, Ink);
            Plate(frame, new Vector3(0, -.589f, .014f), .425f, .132f, .21f, .036f, Graphite);
            Plate(frame, new Vector3(0, -.59f, -.092f), .38f, .084f, .017f, .016f, Alloy);
            for (var i = 0; i < 4; i++)
            {
                var socket = Radial(45 + i * 90) * .603f + Vector3.back * .071f;
                Ring(frame, socket, .036f, .019f, Iron);
                frame.Panel(socket + Vector3.back * .002f, Vector3.right * .038f, Vector3.up * .01f, Graphite);
            }

            frame.Arc(Vector3.back * .085f, .462f, .035f, .024f, 0f, 360f, Alloy, Quaternion.identity);
            Ring(frame, Vector3.back * .095f, .429f, .013f, Pearl);
            Ring(frame, Vector3.back * .083f, .316f, .184f, Iron);
            Ring(frame, Vector3.back * .085f, .266f, .136f, Graphite);
            Ring(frame, Vector3.back * .087f, .255f, .009f, Zinc);
            Ring(frame, Vector3.back * .089f, .164f, .017f, Ivory);
            for (var i = 0; i < 32; i++)
            {
                var up = Radial(i * 11.25f);
                var right = new Vector3(up.y, -up.x, 0);
                if (i % 8 == 0)
                {
                    var nose = up * .179f + Vector3.back * .097f;
                    frame.Triangle(nose, nose + up * .131f - right * .031f, nose + up * .131f + right * .031f, Pearl);
                }
                else
                {
                    frame.Panel(up * .287f + Vector3.back * .089f, right * .009f, up * .023f, Zinc);
                }
            }

            frame.Bake(transform, "Proof / ceramic and knurled bezel", enamel);
            var signal = new MeridianMesh();
            for (var i = 0; i < 4; i++)
            {
                Ring(signal, Vector3.back * .089f, .395f, .055f, Cyan, Surface.Interlock, 1.52f, 5f + i * 90f, 80f);
            }

            Ring(signal, Vector3.back * .098f, .131f, .026f, Cyan, Surface.Interlock, 1.9f);
            signal.Panel(Vector3.back * .1f, Vector3.right * .041f, Vector3.up * .041f, Cyan, Surface.Interlock, 1.9f);
            _halo = signal.Bake(transform, "Proof / live aperture", enamel);
            _ink = new MaterialPropertyBlock();

            // Also change the shape, not just the colour. This stamp is driven by the same
            // recorded sample as the halo, including a rewind across the instant of contact.
            var mark = new MeridianMesh();
            Plate(mark, Vector3.back * .102f, .191f, .191f, .006f, .051f, Ink);
            var elbow = new Vector3(-.019f, -.042f, -.107f);
            mark.Beam(new Vector3(-.061f, .002f, -.107f), elbow, .005f, .021f, Pearl, Surface.Luminous, 1.85f);
            mark.Beam(elbow, new Vector3(.061f, .047f, -.107f), .005f, .021f, Pearl, Surface.Luminous, 1.85f);
            _stamp = mark.Bake(transform, "Proof / verified", enamel);
        }

        public DamageResult Hit(Collider hit, float amount, bool reducedMotion, out bool weakPoint)
        {
            weakPoint = hit == _body;
            if (!weakPoint || amount <= 0f)
            {
                return default;
            }

            Witnessed = true;
            _pulse = ContactDuration;
            Draw();
            return new DamageResult(Mathf.Min(25, amount), false);
        }

        internal override void ResetState()
        {
            _pulse = 0f;
            Health.Restore(Health.Maximum);
            Draw();
        }

        internal override void CollectColliders(List<Collider> colliders) => colliders.Add(_body);

        internal override void Simulate(float step)
        {
            if (_pulse <= 0f)
            {
                return;
            }

            _pulse = Mathf.Max(0, _pulse - step);
            Draw();
        }

        private void Draw()
        {
            if (_halo == null)
            {
                return;
            }

            _stamp.enabled = _pulse > 0;
            _ink.SetColor(s_incident, Color.Lerp(Cyan, Amber, Mathf.SmoothStep(0f, 1f, _pulse * 5f)));
            _halo.SetPropertyBlock(_ink);
        }

        private protected override float CaptureState() => _pulse;

        private protected override void RestoreState(in float frame)
        {
            if (_pulse == frame)
            {
                return;
            }

            _pulse = frame;
            Draw();
        }
    }
}

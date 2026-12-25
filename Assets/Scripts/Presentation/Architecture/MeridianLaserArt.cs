using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    // Prefabs keep their authored clock, warning roots and LineRenderer. The new
    // case and status LEDs are visual-only and work on already serialized rooms.
    internal sealed class MeridianLaserArt
    {
        private static readonly int s_sweep = Shader.PropertyToID("_MeridianSweep");
        private static Material s_casing;
        private static Material s_beam;
        private readonly Transform _root;
        private readonly Transform _pivot;
        private readonly LineRenderer _beam;
        private readonly MaterialPropertyBlock _signal = new();

        private MeridianLaserArt(Transform root, Transform pivot, LineRenderer beam)
        {
            _root = root;
            _pivot = pivot;
            _beam = beam;
        }

        private static Material CaseMaterial()
        {
            if (s_casing != null) return s_casing;
            var shader = Resources.Load<Shader>("Meridian Structure");
            if (shader == null || !shader.isSupported) return null;
            return s_casing = new Material(shader) { name = "MERIDIAN / enamel security equipment" };
        }

        internal static MeridianLaserArt Create(Transform root, Transform warning, Transform active, LineRenderer laser)
        {
            var caseMat = CaseMaterial();
            if (s_beam == null)
            {
                var shader = Resources.Load<Shader>("Meridian Safety Beam");
                if (shader != null && shader.isSupported)
                    s_beam = new Material(shader) { name = "MERIDIAN / graded safety beam" };
            }
            if (caseMat == null || s_beam == null) return null;

            var mounting = new MeridianMesh();
            mounting.Shell(new Vector3(0, 0, -.26f), new Vector3(.44f, .29f, .19f), .045f, Iron);
            mounting.Shell(new Vector3(0, .04f, -.21f), new Vector3(.38f, .27f, .15f), .034f, Pigment(0xb7b6ac));
            for (int side = -1; side <= 1; side += 2)
            {
                mounting.Shell(new Vector3(side * .155f, -.036f, -.105f), new Vector3(.065f, .12f, .27f), .020f, Alloy);
                mounting.Arc(new Vector3(side * .155f, .057f, -.127f), .029f, .009f, .008f, 0f, 360f, Graphite, Quaternion.identity);
                mounting.Box(new Vector3(side * .155f, .055f, -.119f), new Vector3(.035f, .006f, .007f), Iron);
                mounting.Box(new Vector3(side * .155f, -.077f, .037f), new Vector3(.038f, .033f, .020f), Pigment(0xa6a7a0));
            }
            FitMount(mounting, root);
            mounting.Bake(root, "MERIDIAN / security mount", caseMat);

            var optic = new MeridianMesh();
            var neck = new Vector3(0, 0, -.073f);
            for (int i = 0; i < 10; i++)
            {
                var rim = Quaternion.Euler(0, 0, 36f * i);
                optic.Box(neck + rim * new Vector3(0, .079f, 0), new Vector3(.055f, .034f, .122f), i % 2 == 0 ? Alloy : Iron, rotation: rim);
            }
            optic.Arc(new Vector3(0, 0, -.009f), .087f, .019f, .031f, 0f, 360f, Zinc, Quaternion.identity);
            optic.Arc(new Vector3(0, 0, -.015f), .066f, .025f, .022f, 0f, 360f, Graphite, Quaternion.identity);
            optic.Panel(new Vector3(0, 0, -.023f), -Vector3.right * .054f, Vector3.up * .054f, Pigment(0x244b44));
            var opticPivot = optic.Bake(root, "MERIDIAN / gimballed optic", caseMat).transform;

            DisableProxy(root.Find("Emitter Shroud"));
            DisableProxy(warning);
            DisableProxy(active);
            AddLens(warning, Hot, .70f);
            AddLens(active, Pigment(0xff4a37), 1.3f);

            laser.sharedMaterial = s_beam;
            laser.useWorldSpace = true;
            laser.alignment = LineAlignment.View;
            laser.textureMode = LineTextureMode.Stretch;
            laser.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
            laser.numCapVertices = 0;
            laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            laser.receiveShadows = false;
            laser.startColor = laser.endColor = Color.white;
            return new MeridianLaserArt(root, opticPivot, laser);

            void AddLens(Transform state, Color32 color, float power)
            {
                var lens = new MeridianMesh();
                lens.Arc(Vector3.zero, .036f, .030f, .022f, 0, 360, color, Quaternion.identity, Surface.Luminous, power);
                lens.Box(new Vector3(-.155f, -.077f, .050f), new Vector3(.032f, .018f, .008f), color, Surface.Luminous, power);
                lens.Box(new Vector3(.155f, -.077f, .050f), new Vector3(.032f, .018f, .008f), color, Surface.Luminous, power);
                lens.Bake(state, "MERIDIAN / state indicators", caseMat);
            }
        }

        private static void FitMount(MeridianMesh metal, Transform root)
        {
            // Generated rooms may move the laser away from its old pedestal. A
            // real vertical support or backplate keeps the fixture from hovering.
            // These fittings intentionally do not modify any collision mask.
            Physics.SyncTransforms();
            var shoe = new Vector3(0f, .08f, -.26f);
            var position = root.TransformPoint(shoe);
            var back = -root.forward;
            if (Physics.Raycast(position, back, out var rear, .78f, 1, QueryTriggerInteraction.Ignore))
            {
                var socket = root.InverseTransformPoint(rear.point + rear.normal * .025f);
                metal.Beam(shoe, socket, .135f, .114f, Iron);
                metal.Box(socket, new Vector3(.28f, .24f, .068f), Alloy);
                return;
            }

            // Always fit this stem to actual architecture instead of the former
            // legacy ceiling height. The folded crossplate is visible from below.
            if (!Physics.Raycast(position, Vector3.up, out var roof, 14f, 1, QueryTriggerInteraction.Ignore)) return;
            var roofAt = root.InverseTransformPoint(roof.point + roof.normal * .025f);
            metal.Beam(shoe, roofAt, .065f, .084f, Iron);
            metal.Beam(shoe + Vector3.right * .056f, roofAt + Vector3.right * .056f, .021f, .029f, Zinc);
            metal.Box(roofAt, new Vector3(.33f, .073f, .28f), Alloy, rotation: Quaternion.Inverse(root.rotation));
            metal.Shell(shoe, new Vector3(.22f, .12f, .19f), .031f, Alloy);
        }

        internal void Show(Vector3 direction, float length, HazardPhase phase, float charge, bool reducedMotion)
        {
            _pivot.rotation = Quaternion.LookRotation(direction, _root.up);
            var active = phase == HazardPhase.Active;
            _beam.widthMultiplier = active ? .235f : .115f;
            _beam.SetPosition(0, _root.position);
            _beam.SetPosition(1, _root.position + direction * length);
            _signal.SetVector(s_sweep, new Vector4(length, charge, active ? 1f : 0f, reducedMotion ? 1f : 0f));
            _beam.SetPropertyBlock(_signal);
        }

        internal void Hide() => _pivot.localRotation = Quaternion.identity;

        internal static void InstallFieldTerminals(Transform root, ArenaHazardKind kind, Vector3 limit)
        {
            var material = CaseMaterial();
            if (material == null) return;
            var mesh = new MeridianMesh();
            if (kind == ArenaHazardKind.ElectricalPanel)
            {
                if (root.Find("Panel Border") is { } basePanel) DisableProxy(basePanel);
                for (int side = -1; side <= 1; side += 2)
                {
                    var x = side * Mathf.Max(.12f, limit.x - .10f);
                    mesh.Shell(new Vector3(x, .033f, 0), new Vector3(.17f, .088f, limit.z * 1.95f), .032f, Iron);
                    for (int z = -1; z <= 1; z += 2)
                    {
                        var center = new Vector3(x, .079f, z * limit.z * .85f);
                        mesh.Shell(center, new Vector3(.19f, .094f, .35f), .039f, Zinc);
                        mesh.Box(center + Vector3.up * .051f, new Vector3(.059f, .016f, .145f), Pigment(0xd0a466));
                    }
                }
            }
            else
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var x = side * (limit.x - .085f);
                    mesh.Shell(new Vector3(x, 0f, -.06f), new Vector3(.17f, limit.y * 1.97f, .24f), .039f, Iron);
                    mesh.Box(new Vector3(x, 0, -.183f), new Vector3(.097f, limit.y * 1.7f, .024f), Zinc);
                    for (int row = -1; row <= 1; row += 2)
                    {
                        mesh.Box(new Vector3(x, row * limit.y * .81f, -.203f), new Vector3(.067f, .11f, .029f), Pigment(0xad895e));
                    }
                }
            }
            mesh.Bake(root, "MERIDIAN / safety field terminals", material);
        }

        private static void DisableProxy(Transform anchor)
        {
            if (anchor == null) return;
            foreach (var renderer in anchor.GetComponentsInChildren<MeshRenderer>(true))
                renderer.enabled = false;
        }
    }
}

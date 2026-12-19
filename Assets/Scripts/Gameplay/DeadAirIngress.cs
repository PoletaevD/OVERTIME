using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // Prefab coordinates; the atlas and all collision are aligned to the same exposed
    // south throat. The far exit remains a separate service lift, behind the sealed route.
    internal sealed class DeadAirIngress : MonoBehaviour
    {
        internal const float Radius = 19f;
        internal const float CenterZ = 23.5f;
        internal const float CutBehind = 9f;
        internal const float CutAhead = .25f;
        internal const float CutHalfWidth = 2.55f;
        internal const float SeamBehind = -.18f;
        internal const float MaxLatchDelta = .036f;
        internal static Vector3 CenterLocal => new(0f, Radius, CenterZ);
        internal static Vector3 EntryLocal => new(0f, .872f, CenterZ);
        internal const float ServiceGateZ = CenterZ + Radius + 4.3f;
        internal static Vector3 ExitLocal => new(0f, .89f, ServiceGateZ - 1.3f);

        private Material _deck, _ink, _pale, _finish;
        private Mesh _plate, _skin;
        private Material _accent;
        private GameObject _beforeOnly;
        private Transform _retractable;
        private Collider[] _passageSolids;
        private float _sealBlend;
        private Transform _anchor;
        private MeshCollider _openHull;
        private Mesh _shell;
        private bool _closed;
        internal bool Closed => _closed;

        internal static DeadAirIngress Build(RoomRuntime room, Transform anchor, PlaygroundPlayer player)
        {
            var ingress = room.gameObject.AddComponent<DeadAirIngress>();
            ingress._anchor = anchor;
            player.Motor.BindDeadAirIngress(ingress);
            ingress.ReplaceOldVault(room);
            ingress.BuildWalkway();
            return ingress;
        }

        // Initial exterior airlock and the post-victory gate are original routes. No old
        // Atrium side wall/roof protrudes into the doubled 38 m play volume.
        private void ReplaceOldVault(RoomRuntime room)
        {
            var gate = room.Encounter.Gate.transform;
            var trigger = room.Encounter.ExitZone.transform;
            var shift = transform.forward * (ServiceGateZ - transform.InverseTransformPoint(gate.position).z);
            var transfer = room.transform.Find("MERIDIAN Transfer Airlock");
            // Move the entire authorized prefab assembly, not merely its functional panel.
            // Verify its assigned gate/trigger so an unrelated named transform cannot come along.
            if (transfer == null || !gate.IsChildOf(transfer) || !trigger.IsChildOf(transfer)) transfer = gate;
            transfer.position += shift;
            if (trigger != transfer && !trigger.IsChildOf(transfer)) trigger.position += shift;
            if (room.Exit != transfer && !room.Exit.IsChildOf(transfer)) room.Exit.position += shift;

            // Built by SecurityRouteBuilder.Header as its own TMP RectTransform, alongside
            // the physical sign plate. Keep it with the original return gate outside the hull.
            // The authored title contains a literal '/', which Transform.Find treats as a path.
            const string authoredTitle = "VERTICAL TRANSFER  /  MERIDIAN";
            foreach (Transform child in room.transform)
            {
                if (child.name != authoredTitle || !child.TryGetComponent<TMPro.TMP_Text>(out var label) ||
                    label.text != authoredTitle) continue;
                child.position += shift;
                break;
            }
            var architecture = room.transform.Find("Architecture");
            if (architecture != null)
                foreach (Transform piece in architecture)
                {
                    if (piece == gate || gate.IsChildOf(piece) || piece == trigger || trigger.IsChildOf(piece)) continue;
                    var name = piece.name;
                    var z = piece.localPosition.z;
                    var isDoor = name.StartsWith("Airlock") || name.StartsWith("Exit");
                    if (name == "Arrival Door" || z < .4f && isDoor) continue;
                    if (z > 32f && isDoor)
                    {
                        piece.position += shift;
                        continue;
                    }
                    piece.gameObject.SetActive(false);
                }

            // Authored Atrium signs and platforms used to appear inside the broadcast shell.
            // Keep the corridor entry sign; move only the final sign outside with its door.
            foreach (Transform item in room.transform)
                if (item.localPosition.z > 32f && item.name.StartsWith("Department Sign")) item.position += shift;
        }

        internal bool CanLatch(PlaygroundPlayer player, Vector3 center, out float correction)
        {
            correction = float.PositiveInfinity;
            if (player == null || player.Capsule == null || !player.Motor.Grounded || _closed) return false;
            var position = player.transform.position;
            var local = transform.InverseTransformPoint(position);
            var toward = Vector3.Dot(player.Motor.Velocity, transform.forward);
            if (!AtSeam(local) || toward < .18f || Vector3.Dot(player.Motor.Up, transform.up) < .98f) return false;
            var radialError = Vector3.Distance(center, position) - (Radius - player.Capsule.height * .5f - CapsuleCollision.Skin);
            correction = Mathf.Abs(radialError);
            return radialError <= .004f && correction <= MaxLatchDelta;
        }

        private static bool AtSeam(Vector3 local) => local.z >= CenterZ + SeamBehind && local.z <= CenterZ + 3.6f &&
            Mathf.Abs(local.x) < 2.24f && local.y is > .80f and < 1.5f;

        internal bool IsInCommitZone(Vector3 world) => AtSeam(transform.InverseTransformPoint(world));

        internal bool BlocksSurfaceGesture(Vector3 world)
        {
            if (_closed) return false;
            var p = transform.InverseTransformPoint(world);
            return Mathf.Abs(p.x) < 3.2f && p.z >= -.2f && p.z <= CenterZ + 3.6f && p.y < 3.6f;
        }

        internal void Seal(bool closed)
        {
            if (_closed == closed) return;
            _closed = closed;
            _openHull.enabled = !closed;
            foreach (var solid in _passageSolids) solid.enabled = !closed;
            // Keep the passage rendered; only the terminal collar sinks into its deck.
            // The analytic motor owns collision once the hatch seals.
        }

        private void LateUpdate()
        {
            if (_retractable == null) return;
            _sealBlend = Mathf.MoveTowards(_sealBlend, _closed ? 1f : 0f, Time.deltaTime * 3.8f);
            _retractable.localPosition = Vector3.down * (3.15f * Mathf.SmoothStep(0f, 1f, _sealBlend));
        }

        private void BuildWalkway()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            _deck = New(lit, "Burnished graphite", new Color(.137f, .145f, .17f));
            _ink = New(lit, "Gunmetal ceramic", new Color(.085f, .094f, .125f));
            _accent = New(lit, "Anodized sill bronze", new Color(.39f, .304f, .21f));
            _accent.SetFloat("_Metallic", .60f);
            _pale = New(unlit, "Powdered ivory lane", new Color(.47f, .54f, .53f));
            _beforeOnly = Child("Approach collision and footing", transform, Vector3.zero);
            var lane = _beforeOnly.transform;
            _retractable = Child("Retracting maglock collar", lane, Vector3.zero).transform;
            // A physical, visibly solid collar blocks hopping around the unbuilt boundary.
            // Cap sensors activate ONLY after forward contact on the sphere-shaped plate.
            Box(lane, "Approach deck", new Vector3(0f, -.26f, (CenterZ - 3.7f) * .5f),
                new Vector3(5.10f, .52f, CenterZ - 3.7f), _deck);
            foreach (var sign in new[] { -1f, 1f })
            {
                Box(lane, "Duct side / collision core", new Vector3(sign * 2.64f, 1.55f, 6.85f),
                    new Vector3(.22f, 3.10f, 13.7f), _ink, true, false);
                Box(_retractable, "Sleeve safety plinth / collision core", new Vector3(sign * 2.44f, .92f, 19.55f),
                    new Vector3(.16f, 1.84f, 11.7f), _ink, true, false);
                for (var rail = 0; rail < 3; rail++)
                {
                    var y = .355f + rail * .50f;
                    var half = new Vector3(.065f, .071f, 11.65f);
                    Box(_retractable, "Retractable guide rail", new Vector3(sign * 2.40f, y, 19.49f), half, rail == 1 ? _accent : _ink, false);
                }
                for (var post = 0; post < 8; post++)
                    Box(_retractable, "Bronze guide upright", new Vector3(sign * 2.405f, .69f, 14f + post * 1.56f),
                        new Vector3(.14f, 1.39f, .095f), _ink, false);
            }
            Box(lane, "Duct roof / collision", new Vector3(0f, 3.29f, 6.85f), new Vector3(5.25f, .31f, 13.7f), _deck, true, false);
            var loft = Child("Curved / compression-to-sphere reveal", lane, Vector3.zero);
            _skin = DeadAirPassageSkin.Build();
            loft.AddComponent<MeshFilter>().sharedMesh = _skin;
            loft.AddComponent<MeshRenderer>().sharedMaterials = new[] { _ink, _deck, _accent };
            var authoredCollar = Resources.Load<GameObject>("DeadAir/DeadAirIngressCollar");
            if (authoredCollar != null)
            {
                var trim = Instantiate(authoredCollar, _anchor, false);
                Transform pole = null, approach = null;
                foreach (var marker in trim.GetComponentsInChildren<Transform>(true))
                {
                    if (marker.name == "CollarPole") pole = marker;
                    else if (marker.name == "CollarApproach") approach = marker;
                }
                if (pole != null && approach != null)
                {
                    var face = Vector3.ProjectOnPlane(approach.position - pole.position, _anchor.up);
                    if (face.sqrMagnitude > .025f)
                        trim.transform.Rotate(_anchor.up, Vector3.SignedAngle(face, -_anchor.forward, _anchor.up), Space.World);
                }
                foreach (var solid in trim.GetComponentsInChildren<Collider>(true)) solid.enabled = false;
                DeadAirMaterials.Apply(trim);
            }

            _finish = DeadAirPassageSkin.Dress(lane, transform.Find("MERIDIAN Transfer Airlock"));
            // Keep the original marker fallback if the shared structure shader is unavailable.
            for (var i = 0; _finish == null && i < 5; i++)
            {
                var z = 1.95f + 2.68f * i;
                var roof = Mathf.Lerp(3.06f, 2.23f, Mathf.InverseLerp(6f, 14.4f, z));
                Box(lane, "Recessed narrow ceiling wayfinder", new Vector3(0f, roof + .01f, z),
                    new Vector3(1.65f, .035f, .078f), _pale, false);
            }

            var landing = Child("Radius-matched landing plate", lane, Vector3.zero);
            _plate = LandingMesh();
            landing.AddComponent<MeshFilter>().sharedMesh = _plate;
            landing.AddComponent<MeshRenderer>().sharedMaterial = _deck;
            landing.AddComponent<MeshCollider>().sharedMesh = _plate;
            // If jumping over the tangent seam, a visible slatted stop lets you land in
            // the trigger. After commit the collar physically lowers, never cuts the view.
            var stopZ = CenterZ + 1.86f;
            Box(_retractable, "Terminal secure grille / solid volume", new Vector3(0f, 1.01f, stopZ),
                new Vector3(4.66f, 2.02f, .15f), _ink, true, false);
            for (var bar = 0; bar < 3; bar++)
                Box(_retractable, "Slatted regulator / visible", new Vector3(0f, .32f + bar * .56f, stopZ),
                    new Vector3(4.62f, .105f, .13f), bar == 2 ? _accent : _ink, false);
            for (var slot = -3; slot <= 3; slot++)
                Box(_retractable, "Thin structural grille rib", new Vector3(slot * .72f, .75f, stopZ),
                    new Vector3(.080f, 1.50f, .115f), _ink, false);
            _passageSolids = System.Array.FindAll(_beforeOnly.GetComponentsInChildren<Collider>(), solid => solid.enabled);

            _shell = DeadAirHull.Build(Radius, openThroat: true);
            _openHull = Child("Open sphere / static boundary", _anchor, Vector3.zero).AddComponent<MeshCollider>();
            _openHull.sharedMesh = _shell;

            var exit = Child("Return service gate / isolated deck", transform, Vector3.zero).transform;
            Box(exit, "Exit deck", new Vector3(0f, -.26f, ServiceGateZ - .42f), new Vector3(5.25f, .52f, 4.35f), _deck);
            Box(exit, "Exit duct top", new Vector3(0f, 2.78f, ServiceGateZ - .61f), new Vector3(5.25f, .30f, 4.08f), _ink);
            foreach (var sign in new[] { -1f, 1f })
                Box(exit, "Exit duct side", new Vector3(sign * 2.66f, 1.31f, ServiceGateZ - .42f), new Vector3(.23f, 2.62f, 4.35f), _ink);
        }

        private static Mesh LandingMesh()
        {
            const int columns = 48, rows = 36;
            var v = new Vector3[(columns + 1) * (rows + 1)];
            var indices = new int[columns * rows * 6];
            var index = 0;
            for (var row = 0; row <= rows; ++row)
            {
                var rz = Mathf.Lerp(-3.85f, .91f, row / (float)rows);
                for (var col = 0; col <= columns; ++col)
                {
                    var x = Mathf.Lerp(-2.51f, 2.51f, col / (float)columns);
                    var a = row * (columns + 1) + col;
                    var y = Mathf.SmoothStep(0f, 1f, (rz + 3.82f) / 2.55f) *
                        (.016f + Radius - Mathf.Sqrt(Radius * Radius - x * x - rz * rz));
                    v[a] = new Vector3(x, y, CenterZ + rz);
                    if (row == rows || col == columns) continue;
                    var b = a + columns + 1;
                    indices[index++] = a; indices[index++] = b; indices[index++] = a + 1;
                    indices[index++] = b; indices[index++] = b + 1; indices[index++] = a + 1;
                }
            }

            var mesh = new Mesh { name = "DEAD AIR / tangent contact plate", vertices = v, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Material New(Shader shader, string name, Color color)
        {
            var result = new Material(shader) { name = "DEAD AIR / " + name };
            result.SetColor("_BaseColor", color);
            return result;
        }

        private static GameObject Child(string name, Transform parent, Vector3 local)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.transform.localPosition = local;
            return child;
        }

        private static void Box(Transform parent, string name, Vector3 local, Vector3 scale, Material material, bool solid = true, bool visible = true)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = local;
            cube.transform.localScale = scale;
            var renderer = cube.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.enabled = visible;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            cube.GetComponent<Collider>().enabled = solid;
        }

        private void OnDestroy()
        {
            if (_plate != null) Destroy(_plate);
            if (_skin != null) Destroy(_skin);
            if (_accent != null) Destroy(_accent);
            if (_shell != null) Destroy(_shell);
            if (_deck != null) Destroy(_deck);
            if (_ink != null) Destroy(_ink);
            if (_pale != null) Destroy(_pale);
            if (_finish != null) Destroy(_finish);
        }
    }
}

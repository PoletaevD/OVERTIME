using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        // Use the authored body as the rigid parent. Its clock, obstacle array and shadow
        // proxy remain intact; all visible surfaces travel together in a single local batch.
        private void FitCarriages()
        {
            foreach (var actor in _room.WorldActors)
            {
                if (actor is not ArenaMechanism carriage) continue;
                // Two-way strokes, not current velocity: the same engraving reads in reverse.
                var axis = carriage.name switch
                {
                    "Lockdown Shutter" or "Service Block West" or "Automated Inspection Rail" => Vector3.right,
                    "Auxiliary Containment Shutter" or "Bridge Counterweight" => Vector3.up,
                    "Service Block East" or "East Automated Freight" or "West Automated Freight" => Vector3.forward,
                    _ => Vector3.zero
                };
                if (axis == Vector3.zero) continue;
                var hull = carriage.transform.Find("Armoured Moving Housing");
                var lamp = carriage.transform.Find("Motion Warning Strip");
                if (hull == null || lamp == null || !hull.TryGetComponent<BoxCollider>(out var box) || !hull.TryGetComponent<MeshRenderer>(out var proxy) || !lamp.TryGetComponent<MeshRenderer>(out var strip)) continue;

                var s = Vector3.Scale(hull.localScale, box.size);
                if (s.x < 1.7f || s.y < 2f || s.z < .32f || hull.localRotation != Quaternion.identity) continue;
                var skin = new MeridianMesh();
                skin.Shell(Vector3.zero, s - new Vector3(.10f, .036f, .10f), .076f, Ink);
                skin.Shell(Vector3.up * (.447f * s.y), new Vector3(s.x, .106f * s.y, s.z), .083f, Alloy);
                skin.Shell(Vector3.down * (.424f * s.y), new Vector3(s.x, .152f * s.y, s.z), .083f, Iron);
                for (var side = -1; side <= 1; side += 2)
                {
                    CarriageFace(skin, Vector3.forward * side, s.x, s.y, s.z, axis);
                    CarriageFace(skin, Vector3.right * side, s.z, s.y, s.x, axis);
                    CarriageShoe(skin, s, side, axis);
                }

                var center = hull.localPosition + Vector3.Scale(hull.localScale, box.center);
                skin.Bake(carriage.transform, "MERIDIAN carriage", _material, center);
                proxy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                strip.enabled = false;
            }
        }

        private void CarriageFace(MeridianMesh skin, Vector3 normal, float width, float height, float depth, Vector3 axis)
        {
            var face = Quaternion.LookRotation(-normal, Vector3.up);
            var right = face * Vector3.right;
            var trim = IsAnnex ? s_reliefBronze : Zinc;
            Vector3 At(float x, float y, float inset) => right * x + Vector3.up * (height * y) + normal * (depth * .5f - inset);
            void Bar(float x, float y, float inset, float w, float h, float thickness, Color32 color) =>
                skin.Box(At(x, y, inset), new Vector3(w, h, thickness), color, rotation: face);

            // Thin shutter edges carry a captive guide runner instead of a compressed door.
            if (width < 1f)
            {
                Bar(0, .018f, .026f, width * .49f, height * .71f, .052f, Alloy);
                Bar(0, .018f, .003f, width * .17f, height * .61f, .012f, trim);
                return;
            }

            var span = width - .50f;
            var panel = face * Quaternion.Euler(-90, 0, 0);
            var large = At(-span * .16f, -.041f, .036f);
            var small = At(span * .34f, -.041f, .036f);
            skin.Shell(large, new Vector3(span * .68f - .024f, .059f, height * .50f), .11f, IsAnnex ? s_catalogue : CastStone, .016f, panel);
            skin.Shell(small, new Vector3(span * .32f - .024f, .059f, height * .50f), .08f, Directorate, .016f, panel);

            // Paired guides, captive shoes and a punched inspection tag on the access leaf.
            for (var edge = -1; edge <= 1; edge += 2)
            {
                var x = edge * (width * .5f - .161f);
                Bar(x, -.034f, .032f, .086f, height * .57f, .046f, Alloy);
                Bar(x, -.034f, .011f, .034f, height * .50f, .014f, trim);
                for (var end = -1; end <= 1; end += 2)
                {
                    var y = -.034f + end * .221f;
                    Bar(x, y, .026f, .139f, .15f, .053f, trim);
                    Bar(x, y, .001f, .065f, .046f, .008f, Ink);
                }
                Bar(edge * span * .31f, -.421f, .004f, span * .23f, .075f, .023f, Ink);
                Bar(edge * span * .31f, -.432f, -.006f, span * .19f, .022f, .012f, Alloy);
            }
            var tag = small + Vector3.up * (height * .141f) + normal * .033f;
            skin.Panel(tag, right * (span * .20f), Vector3.up * .136f, trim);
            for (var i = 0; i < 5; i++)
                skin.Panel(tag + right * ((i - 2) * span * .031f) + normal * .004f, right * (span * .014f), Vector3.up * (i == 1 ? .043f : .087f), Ink);
            for (var i = 0; i < 3; i++)
                Bar(span * .34f, -.161f - i * .031f, .002f, span * .17f, .035f, .017f, Graphite);

            // A recessed, break-ended amber tell occupies the old warning strip's sightline.
            Bar(0, .30f, .031f, width * .85f, .21f, .053f, Graphite);
            var lens = width * .31f;
            skin.Panel(At(0, .30f, -.001f), right * (2f * lens), Vector3.up * .089f, Amber, Surface.Luminous, .88f);
            for (var edge = -1; edge <= 1; edge += 2)
                skin.Panel(At(edge * (lens + .072f), .30f, -.001f), right * .081f, Vector3.up * .089f, Amber, Surface.Luminous, .88f);

            var stamp = large + normal * .035f;
            var pitch = Mathf.Min(height * .092f, span * .146f);
            if (Mathf.Abs(Vector3.Dot(axis, normal)) > .5f)
            {
                // End-on freight: angled crash bars rather than a false turn instruction.
                for (var i = -1; i <= 1; i++)
                    skin.Panel(stamp + right * (i * pitch * .82f), right * (.42f * pitch), (Vector3.up * 1.68f + right * .58f) * pitch, Iron);
                return;
            }

            var cross = Vector3.Cross(axis, normal);
            for (var tip = -1; tip <= 1; tip += 2)
            {
                var nose = stamp + axis * (tip * pitch * 1.19f);
                for (var arm = -1; arm <= 1; arm += 2)
                {
                    var delta = (cross * (arm * .82f) - axis * (tip * .71f)) * pitch;
                    skin.Panel(nose + delta * .5f, Vector3.Cross(normal, delta).normalized * (.32f * pitch), delta, Ink);
                }
            }
        }

        private void CarriageShoe(MeridianMesh skin, Vector3 size, int side, Vector3 axis)
        {
            // The inverted route sees both caps, including the bridge counterweight's sole.
            var lid = Vector3.up * (side * size.y * .5f);
            var across = axis.z > .5f ? Vector3.right : Vector3.forward;
            var along = axis.z > .5f ? Vector3.forward : Vector3.right;
            var width = Vector3.Dot(across, size);
            var length = Vector3.Dot(along, size);
            for (var rail = -1; rail <= 1; rail += 2)
            {
                var bed = lid + across * (rail * width * .241f);
                skin.Box(bed, along * (length - .34f) + across * Mathf.Min(.27f, width * .27f) + Vector3.up * .012f, Graphite);
                skin.Box(bed + Vector3.up * (side * .005f), along * (length - .44f) + across * .054f + Vector3.up * .014f, IsAnnex ? s_reliefBronze : Zinc);
            }
        }

        private void PlaceHeroMotion()
        {
            FitCarriages();
            if (_identity is not ("annex-index" or "annex-spool" or "annex-cold")) return;
            var basis = new Vector3(_side*_halfWidth*.49f,_roof-.50f,_length*.53f);
            var chips = new MeridianMesh();
            for(int i=0;i<5;i++)
            {
                var socket = Vector3.forward * ((i-2)*.24f);
                chips.Box(socket,new Vector3(.35f,.036f,.085f),i==2?Ivory:Zinc,Surface.Luminous,1.04f);
                for(int punch=0;punch<3;punch++)
                    chips.Box(socket+new Vector3((punch-1)*.067f,-.020f,0),new Vector3(.020f,.017f,.045f),Ink);
            }
            var tape = chips.Bake(_surround,"Annex / tracking film packet",_material,basis);
            var motion=tape.gameObject.AddComponent<AnnexTapeMotion>();
            motion.Configure(_director,basis,_length*.095f,_plan*.67f);
        }
    }

    internal sealed class AnnexTapeMotion : MonoBehaviour
    {
        private TemporalDirector _director;
        private Vector3 _base;
        private float _travel;
        private float _phase;

        internal void Configure(TemporalDirector director,Vector3 pathStart,float travel,float phase)
        {
            _director=director;
            _base=pathStart;
            _travel=travel;
            _phase=phase;
        }

        private void LateUpdate()
        {
            if (_director == null || _director.WorldTimeline == null) return;
            // Pure world-sequence position, no independent clock to desync during Override.
            var time=(float)_director.WorldTimeline.Position;
            var step=Mathf.Repeat(time*.54f+_phase,1f);
            var eased=Mathf.SmoothStep(0f,1f,Mathf.PingPong(step*2f,1f));
            var amount=_director.ReducedMotion ? .5f : eased;
            transform.localPosition=_base+Vector3.forward*((amount-.5f)*_travel);
        }
    }
}
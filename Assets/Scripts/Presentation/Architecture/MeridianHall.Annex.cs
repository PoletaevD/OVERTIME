using System;
using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        private static readonly Color32 s_catalogue = Pigment(0xa5cec0);
        private static readonly Color32 s_carmine = Pigment(0xd78e76);
        private static readonly Color32 s_frost = Pigment(0xc9e2f5);

        private bool BuildAnnex()
        {
            if (!_identity.StartsWith("annex-", StringComparison.Ordinal)) return false;
            // Closed, dim wing: keep unsafe orange for normal traps and issued warning text.
            District = Wing.Archive;
            _material.SetFloat("_Wing", (float)District);
            var label = _identity.Substring(6).ToUpperInvariant();
            Mark(new Vector3(0, _roof - .99f, _length - 1.02f),
                "RECORDS ANNEX   /   " + label, .47f, Pearl, 0, true);

            switch (_identity)
            {
                case "annex-intake": AnnexStations("RECEIPT", 3, 1.17f, 2.12f, .71f, s_catalogue); break;
                case "annex-index": AnnexDrawers(false); AnnexStations("INDEX", 4, 2.46f, 1.04f, .91f, s_catalogue); break;
                case "annex-spool": AnnexReels(); break;
                case "annex-audit": AnnexHearing(); break;
                case "annex-vault": AnnexDrawers(true); AnnexStations("LOCK BOX", 3, 2.7f, 1.47f, 1.4f, s_carmine); break;
                case "annex-relay": AnnexLattice(); break;
                case "annex-cold": AnnexColdStore(); break;
                case "annex-seal": AnnexSeal(); break;
                case "annex-negative": AnnexLattice(); AnnexStations("NEGATIVE", 3, 2.18f, 1.22f, .82f, s_catalogue); break;
                case "annex-dispatch": AnnexStations("OUTBOUND", 4, 2.62f, 1.28f, 1.26f, s_carmine); break;
                case "annex-registrar": AnnexSeal(); break;
                default: AnnexDrawers(false); break;
            }
            return true;
        }

        private void AnnexStations(string name, int count, float height, float width, float depth, Color32 paint)
        {
            var stride = (_length - 10f) / Mathf.Max(1, count);
            if (stride < 1.75f) return;
            var size = new Vector3(width, height, depth);
            for (int i = 0; i < count; i++)
            {
                var side = (i + _plan) % 2 == 0 ? _side : -_side;
                var x = side * Mathf.Lerp(3.4f, _halfWidth - 2.15f, (_plan % 3) * .5f);
                var at = new Vector3(x, height * .5f, 5.9f + (i + .42f) * stride);
                if (!AnnexSolid(at, size, name))
                {
                    at.x = -at.x;
                    if (!AnnexSolid(at, size, name)) continue;
                }
                _mesh.Shell(at, size, .14f, Graphite);
                _mesh.Shell(at + Vector3.up * height * .32f, new Vector3(width, height * .26f, depth), .11f, Ivory);
                var face = at - Vector3.forward * (depth * .5f + .018f);
                _mesh.Box(face + Vector3.up * height * .29f, new Vector3(width * .7f, .12f, .029f), paint);
                for (int line = 0; line < 4; ++line)
                    _mesh.Box(face + Vector3.up * (line - 1.5f) * height * .1f, new Vector3(width * .67f, .07f, .029f), Zinc);
            }
        }

        private bool AnnexSolid(Vector3 p, Vector3 s, string id)
        {
            var bounds = new Bounds(p, s);
            if (bounds.min.z < 5.2f || bounds.max.z > _length - 4.8f ||
                Mathf.Abs(p.x) - s.x * .5f < 2.2f || Mathf.Abs(p.x) + s.x * .5f > _halfWidth - 1.65f ||
                Intersects(_occupied, new Bounds(p, s + new Vector3(2.25f, 1.7f, 2.1f))) ||
                Intersects(_clearance, new Bounds(p, s + new Vector3(1.7f, 2.4f, 1.7f)))) return false;

            var shell = new GameObject("Annex / " + id);
            shell.transform.SetParent(_surround, false);
            shell.transform.localPosition = p;
            shell.AddComponent<BoxCollider>().size = s;
            _occupied.Add(bounds);
            AddedGround++;
            return true;
        }

        private void AnnexDrawers(bool locked)
        {
            var bays = Mathf.Clamp(Mathf.RoundToInt(_length / 4.4f), 3, 11);
            var pitch = _length / bays;
            var stripe = locked ? s_carmine : s_catalogue;
            for (int side = -1; side <= 1; side += 2)
            for (int i = 1; i < bays - 1; i++)
            {
                var z = (i + .5f) * pitch;
                var x = side * (_halfWidth - .22f);
                _mesh.Shell(new Vector3(x, _roof * .49f, z), new Vector3(.19f, _roof * .79f, pitch - .27f), .09f, Ink);
                var rows = locked ? 3 : 11;
                var rise = (_roof * .72f - .12f) / rows;
                for (int row = 0; row < rows; row++)
                {
                    var y = _roof * .13f + (row + .5f) * rise;
                    var drawer = new Vector3(x - side * .11f, y, z);
                    _mesh.Box(drawer, new Vector3(.07f, rise - .047f, pitch - .53f), locked ? Alloy : Ivory);
                    if (locked)
                    {
                        _mesh.Beam(drawer + new Vector3(-side * .055f, -rise * .4f, -.97f),
                            drawer + new Vector3(-side * .055f, rise * .4f, .97f), .047f, .093f, stripe);
                    }
                    else
                    {
                        _mesh.Box(drawer + Vector3.forward * (pitch * .3f) - Vector3.right * (side * .042f),
                            new Vector3(.034f, .063f, .32f), stripe);
                    }
                }
            }
        }

        private void AnnexReels()
        {
            var r = Mathf.Min(_roof * .34f, _length * .095f);
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector3(side * (_halfWidth - .25f), _roof * .51f, _length * (.28f + .229f * i));
                var q = Quaternion.Euler(0, side * 90f, 0);
                _mesh.Arc(p, r, r, .08f, 0f, 360f, Ink, q);
                _mesh.Arc(p - Vector3.right * side * .055f, r * .87f, .06f, .034f, 0f, 360f, Ivory, q);
                _mesh.Arc(p - Vector3.right * side * .060f, r * .46f, .17f, .051f, 0f, 360f, Zinc, q);
                for (int spoke = 0; spoke < 6; spoke++)
                    _mesh.Arc(p - Vector3.right * side * .059f, r * .8f, r * .26f, .022f,
                        spoke * 60f + _plan * 7, spoke * 60f + _plan * 7 + 19, s_catalogue, q);
            }
        }

        private void AnnexHearing()
        {
            AnnexStations("TESTIMONY DESK", 3, 1.24f, 2.19f, .65f, s_carmine);
            for (int side = -1; side <= 1; side += 2)
                for (int band = 0; band < 6; band++)
                {
                    var p = new Vector3(side * (_halfWidth - .28f), _roof * .24f + band * _roof * .094f, _length * .56f);
                    _mesh.Box(p, new Vector3(.17f, _roof * .08f, _length * (.58f - .045f * band)), band % 2 == 0 ? Graphite : Zinc);
                }
            var y = Mathf.Min(4.25f + .26f * _plan, _roof - 2.56f);
            AddDeck(new Vector3(_side * (_halfWidth - 2.2f), y, _length * .67f),
                new Vector3(4.4f, .34f, 6.3f), "Witness gallery");
        }

        private void AnnexLattice()
        {
            var stride = (_length - 7f) / 7f;
            for (int rail = -3; rail <= 3; rail++)
            for (int i = 0; i < 7; i++)
            {
                var lane = _halfWidth * rail / 4.2f;
                var sway = (_plan % 2 == 0 ? 1f : -1f) * (i % 2 == 0 ? .61f : -.61f);
                var a = new Vector3(lane + sway, _roof - .369f, 3.5f + i * stride);
                var b = new Vector3(lane - sway, _roof - .369f, a.z + stride);
                _mesh.Beam(a, b, .11f, .026f, rail % 3 == 0 ? s_catalogue : Iron);
                _mesh.Beam(a - Vector3.right * .16f, b - Vector3.right * .16f, .053f, .025f, Zinc);
                _mesh.Box(a, new Vector3(.34f, .076f, .23f), Pearl);
            }
            for (int i = 0; i < 2; i++)
                AddDeck(new Vector3(_side * (1 - 2 * i) * (_halfWidth - 1.5f), _roof - 2.69f, _length * (.39f + .20f * i)),
                    new Vector3(3f, .29f, 5.45f), "Signal bridge");
        }

        private void AnnexColdStore()
        {
            AnnexStations("INSULATED CANISTER", 3, 1.7f, 1.38f, 1.45f, s_frost);
            for (int side = -1; side <= 1; side += 2)
            for (int i = 1; i < 19; i++)
            {
                var panel = new Vector3(side * (_halfWidth - .27f), _roof * .52f, _length * (.145f + .036f * i));
                var rib = _roof * (.48f + .027f * ((i * 3 + _plan) % 6));
                _mesh.Box(panel, new Vector3(.13f, rib, .24f), i % 5 == 0 ? Zinc : s_frost);
                _mesh.Box(panel - Vector3.right * side * .075f, new Vector3(.017f, rib * .85f, .027f),
                    s_frost, Surface.Luminous, 1.25f);
            }
        }

        private void AnnexSeal()
        {
            var flat = Quaternion.Euler(90, 0, 0);
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector3(0f, _roof - .293f, _length * (.35f + i * .17f));
                var r = Mathf.Min(_halfWidth * .63f, _length * .073f);
                _mesh.Arc(p, r, .28f, .043f, 0, 360, Iron, flat);
                for (int j = 0; j < 8; j++)
                    _mesh.Arc(p - Vector3.up * .023f, r * .97f, .07f, .022f,
                        45f * j + 3f * i, 45f * j + 31f + 3f * i, Ivory, flat);
                _mesh.Arc(p - Vector3.up * .014f, r * .66f, .06f, .023f, 0, 360, s_catalogue, flat);
            }
        }
    }
}

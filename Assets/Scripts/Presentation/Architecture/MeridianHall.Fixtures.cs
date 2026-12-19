using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        private void ReadObstacles(Transform fixtures)
        {
            foreach (Transform item in fixtures)
            {
                if (!item.TryGetComponent<BoxCollider>(out var collider) || collider.isTrigger) continue;
                var size = Vector3.Scale(item.localScale, collider.size);
                var rotation = item.localRotation;
                var e = size * .5f;
                var box = new Bounds(item.localPosition, Vector3.zero);
                for (var i = 0; i < 8; i++)
                    box.Encapsulate(item.localPosition + rotation * new Vector3((i & 1)==0 ? e.x : -e.x, (i & 2)==0 ? e.y : -e.y, (i & 4)==0 ? e.z : -e.z));
                _occupied.Add(box);
            }

            foreach (var marker in _room.Markers)
            {
                var point = transform.InverseTransformPoint(marker.Point.position);
                _clearance.Add(new Bounds(point, new Vector3(1.65f,2.4f,1.65f)));
                foreach (var patrol in marker.Patrol)
                {
                    if (patrol != null) _clearance.Add(new Bounds(transform.InverseTransformPoint(patrol.position),new Vector3(1.3f,2.2f,1.3f)));
                }
            }

            foreach (var cache in _room.AmmoSockets)
                _clearance.Add(new Bounds(transform.InverseTransformPoint(cache.position),new Vector3(1.24f,1.8f,1.24f)));
            foreach (var actor in _room.WorldActors)
            {
                var p = transform.InverseTransformPoint(actor.transform.position);
                if (actor is ArenaMechanism)
                    _clearance.Add(new Bounds(p,new Vector3(10,8,11)));
                else if (actor is ArenaHazard)
                    _clearance.Add(new Bounds(p,new Vector3(5,3.8f,5)));
            }
        }

        private void Populate(Transform root)
        {
            var furniture = new Millwork(_mesh, IsAnnex, _plan);
            var active = _identity != "annex-registrar";
            foreach (Transform t in root)
            {
                if (t.TryGetComponent<TemporalActor>(out _)) continue;
                if (t.TryGetComponent<Renderer>(out var renderer)) renderer.enabled = false;
                if (!t.TryGetComponent<BoxCollider>(out var box) || box.isTrigger) continue;
                var p = t.localPosition;
                var s = Vector3.Scale(t.localScale,box.size);
                var q = t.localRotation;
                if (s.y < .8f || s.x > 8f && p.y > 3.2f && s.z > 3 || Quaternion.Angle(q,Quaternion.identity) > .01f)
                {
                    var tray = active && q == Quaternion.identity && p.y > 2.5f && s.y >= .30f && s.x > 2.35f && s.z > 2.5f;
                    Deck(p, s, q, tray);
                    if (tray) furniture.Soffit(p, s);
                }
                else if (active && furniture.Fit(t.name, p, s))
                {
                    continue;
                }
                else if (s.y > 3.9f && Mathf.Min(s.x,s.z) < 1.8f && Mathf.Max(s.x,s.z) < 4f)
                {
                    Pillar(p,s);
                }
                else if (t.name is "Generator Housing" or "Turbine Pedestal" or "Isolation Vessel" or "Turbine Axle Support")
                {
                    Condenser(p,s);
                }
                else if (t.name is "Freight Container" or "Inspection Stack" or "Server Bank" or "Production Spine")
                {
                    Rack(p,s,t.name == "Server Bank");
                }
                else if (s.x > 8f && s.y > 3f)
                {
                    Partition(p,s);
                }
                else
                {
                    Console(p,s);
                }
            }
        }

        // Cut the detailing INTO the existing blockers. Recess is measured from the authored
        // collider, never from the previous strip. Every face goes into the room's one static bake.
        internal readonly struct Millwork
        {
            private readonly MeridianMesh _batch;
            private readonly bool _records;
            private readonly int _layout;
            private Color32 Enamel => _records ? Patina : IronOxide;

            internal Millwork(MeridianMesh batch, bool records, int layout)
            {
                _batch = batch;
                _records = records;
                _layout = layout;
            }

            internal bool Fit(string label, Vector3 p, Vector3 s)
            {
                if (s.z < .55f || s.x < 1.65f || s.y < .9f) return false;
                switch (label)
                {
                    case "Inspection Partition" or "West Security Partition" or "East Security Partition" when s.x > 8f && s.y >= 3f:
                        Bulkhead(p, s);
                        return true;
                    case "Freight Container" or "Inspection Stack" or "Production Spine" or "Track Divider" when s.z > 3f && s.y > 1.5f:
                        Hold(p, s);
                        return true;
                    case "Credential Turnstile" or "Screening Console" or "Auditor Podium" or "Receiving Desk":
                    case "Scanner Housing" or "Relay Cabinet" or "Freight Scanner Base" or "Checkpoint Island":
                    case "Cover Module A" or "Cover Module B" or "Cover Module C" or "Cover Module D":
                    case "Information Island" or "Power Control Console" or "Isolation Console" or "Service Island" or "Generator Foundation":
                        Counter(p, s);
                        return true;
                    default:
                        return false;
                }
            }

            // In both switchback plans the wall is offset toward the closed end. A single
            // painted arrow at the free end reads correctly on the return face as well.
            internal static int Aisle(float x) => x > 0f ? -1 : x < 0f ? 1 : 0;

            private void Bulkhead(Vector3 p, Vector3 s)
            {
                var h = s.y;
                var count = Mathf.RoundToInt(s.x / 2.45f);
                var pitch = (s.x - .42f) / count;
                var open = Aisle(p.x);
                _batch.Shell(p, new Vector3(s.x - .23f, h * .95f, s.z - .23f), .092f, Ink);
                _batch.Shell(p + Vector3.up * (h * .46f), new Vector3(s.x, h * .08f, s.z), .083f, Iron);
                _batch.Shell(p - Vector3.up * (h * .443f), new Vector3(s.x, h * .114f, s.z), .083f, Graphite);
                for (var side = -1; side <= 1; side += 2)
                {
                    _batch.Shell(p + Vector3.right * (side * (s.x * .5f - .10f)), new Vector3(.20f, h * .81f, s.z - .012f), .05f, side == open ? Enamel : Iron);
                    var face = new Press(_batch, p, Vector3.forward * side, s.z);
                    for (var i = 0; i < count; i++)
                    {
                        var x = (i - (count - 1) * .5f) * pitch;
                        var direction = -side * open;
                        if (direction < 0 && i == 0 || direction > 0 && i == count - 1)
                        {
                            face.Plate(x, .014f * h, pitch - .046f, .795f * h, Enamel, .021f);
                            face.Waymark(x, direction, Mathf.Min(.41f * pitch, .23f * h));
                            face.Print(x, h * .34f, pitch * .64f, .066f, Ivory);
                            face.Print(x, -h * .28f, pitch * .64f, .045f, _records ? s_reliefBronze : Ink);
                        }
                        else if (_records && h > 4f)
                        {
                            // A cinched folio safe, not a second gallery of open card drawers.
                            for (var tray = -1; tray <= 1; tray++)
                            {
                                var y = (.014f + tray * .263f) * h;
                                face.Plate(x, y, pitch - .048f, h * .253f, tray == 0 ? Alloy : Zinc, .079f);
                                face.Plate(x, y, pitch * .48f, h * .044f, Iron, .056f);
                            }
                            var lockX = x + (i % 2 == 0 ? -.21f : .21f) * pitch;
                            face.Plate(lockX, h * .014f, pitch * .087f, h * .791f, s_bronze, .032f);
                            face.Plate(lockX, h * .014f, pitch * .17f, h * .099f, Patina, .013f);
                        }
                        else if (_records)
                        {
                            const int rows = 4;
                            for (var row = 0; row < rows; row++)
                            {
                                var ordinate = h * (.014f + ((row + .5f) / rows - .5f) * .79f);
                                var filed = (row + i * 3 + _layout) % 7;
                                face.Drawer(x, ordinate, pitch - .053f, h * .79f / rows - .033f, filed);
                            }
                        }
                        else
                        {
                            // Shuttered inspection hatches. Keep a wide quiet surface behind targets.
                            face.Plate(x, .014f * h, pitch - .042f, .79f * h, CastStone, .061f);
                            face.Plate(x, h * .09f, pitch * .82f, .172f * h, Graphite, .039f);
                            for (var blade = 0; blade < 4; blade++)
                                face.Plate(x, h * (.034f + blade * .037f), pitch * .755f, h * .022f, Iron, .021f);
                            face.Print(x, h * .163f, pitch * .65f, .032f, Pearl);
                            face.Plate(x, -h * .217f, pitch - .046f, .061f * h, IronOxide, .025f);
                            face.Print(x, -h * .19f, pitch - .046f, .024f, Zinc);
                        }
                    }
                }
            }

            // Security's slot scanners hand off to card catalogues on the second shift. Two
            // facing queues leave the central aisle unadorned. The counter top stays traversable.
            private void Counter(Vector3 p, Vector3 s)
            {
                var h = s.y;
                var w = s.x;
                var d = s.z;
                var end = p.x < 0f ? -1 : 1;
                var cheek = Mathf.Min(.52f, w * .245f);
                _batch.Shell(p, new Vector3(w - .138f, h * .944f, d - .216f), .088f, Graphite);
                _batch.Shell(p - Vector3.up * (h * .392f), new Vector3(w - .04f, h * .216f, d - .024f), .093f, Iron);
                _batch.Shell(p + Vector3.up * (h * .425f), new Vector3(w, h * .15f, d), .074f, _records ? s_bronze : CastStone);
                _batch.Shell(p + new Vector3(end * (w - cheek) * .5f, h * .032f, 0), new Vector3(cheek, h * .65f, d), .08f, Enamel);
                var span = w - cheek - .12f;
                var bay = -end * (cheek - .06f) * .5f;
                for (var side = -1; side <= 1; side += 2)
                {
                    var face = new Press(_batch, p, Vector3.forward * side, d);
                    var center = -side * bay;
                    if (_records)
                    {
                        var columns = Mathf.Max(1, Mathf.RoundToInt(span / 1.38f));
                        var rows = h > 1.7f ? 3 : 2;
                        for (var i = 0; i < columns; i++)
                        for (var j = 0; j < rows; j++)
                        {
                            var x = center + span * ((i + .5f) / columns - .5f);
                            var y = h * (.032f + ((j + .5f) / rows - .5f) * .59f);
                            face.Drawer(x, y, span / columns - .033f, h * .59f / rows - .025f, (_layout + i + 2 * j) % 7);
                        }
                    }
                    else
                    {
                        face.Plate(center, -.11f * h, span, .302f * h, CastStone, .029f);
                        face.Plate(center, .278f * h, span, .112f * h, Ivory, .019f);
                        face.Plate(center, .124f * h, span * .92f, .103f * h, Ink, .057f);
                        face.Print(center, .134f * h, span * .80f, .029f, Strip, .046f, Surface.Luminous, .87f);
                        face.Ticket(center + span * .294f, -.102f * h, Mathf.Min(.44f, span * .29f));
                    }
                }
            }

            // Heavy two-door customs cages vs. sealed film transports. The run chooses which
            // docket was left in the sleeve and which side of a container was inspected.
            private void Hold(Vector3 p, Vector3 s)
            {
                var h = s.y;
                var w = s.x;
                var d = s.z;
                var cold = d > 13f;
                var index = (Mathf.RoundToInt(p.z) + _layout) & 3;
                _batch.Shell(p, new Vector3(w - .218f, h * .95f, d - .218f), .075f, Graphite);
                for (var side = -1; side <= 1; side += 2)
                {
                    _batch.Shell(p + Vector3.up * (side * h * .46f), new Vector3(w, h * .08f, d), .106f, Iron);
                    for (var corner = -1; corner <= 1; corner += 2)
                    {
                        var pivot = p + new Vector3(side * (w * .5f - .115f), 0, corner * (d * .5f - .115f));
                        _batch.Shell(pivot, new Vector3(.23f, h * .874f, .23f), .049f, _records ? Patina : Alloy);
                    }

                    var face = new Press(_batch, p, Vector3.forward * side, d);
                    var width = w - .51f;
                    if (_records)
                    {
                        face.Plate(0, 0, width, h * .814f, Patina, .071f);
                        face.Plate(0, .051f * h, width * .92f, h * .565f, Ink, .053f);
                        var radius = Mathf.Min(width * .196f, h * .23f);
                        for (var reel = -1; reel <= 1; reel += 2)
                            face.Reel(width * reel * .218f, .051f * h, radius, index);
                        face.Plate(0, -.312f * h, width, h * .071f, s_bronze, .032f);
                    }
                    else
                    {
                        for (var leaf = -1; leaf <= 1; leaf += 2)
                        {
                            face.Plate(width * leaf * .25f, 0, width * .49f, h * .816f, leaf > 0 ? CastStone : Zinc, .079f);
                            face.Plate(width * leaf * .115f, 0, .084f, h * .808f, Iron, .043f);
                            for (var j = -1; j <= 1; j += 2)
                                face.Plate(width * leaf * .115f, h * j * .286f, .17f, .102f, Alloy, .018f);
                        }
                        face.Plate(0, -.086f * h, width * .46f, h * .112f, IronOxide, .017f);
                        face.Ticket(width * .316f, h * .19f, width * .248f);
                    }

                    var wall = new Press(_batch, p, Vector3.right * side, w);
                    var ribs = Mathf.Clamp(Mathf.RoundToInt(d / (_records ? 1.24f : .76f)), 4, 16);
                    var span = (d - .49f) / ribs;
                    var marked = index % ribs;
                    for (var i = 0; i < ribs; i++)
                    {
                        var x = (i - (ribs - 1) * .5f) * span;
                        var paint = _records ? (cold ? s_frost : Alloy) : CastStone;
                        wall.Plate(x, 0, span - .044f, h * .815f, i == marked ? Enamel : paint, .061f);
                        if (_records)
                        {
                            wall.Plate(x, h * .22f, span * .82f, h * .163f, Ink, .035f);
                            wall.Print(x, h * .22f, span * .57f, h * .065f, i == marked ? s_reliefBronze : s_catalogue);
                        }
                        else
                        {
                            wall.Plate(x - span * .329f, 0, span * .14f, h * .80f, i == marked ? IronOxide : Zinc, .019f);
                        }
                    }
                    if (_records)
                        wall.Plate(0, -h * .217f, d - .49f, .12f, s_bronze, .015f);
                    else
                        wall.Ticket((marked - (ribs - 1) * .5f) * span + span * .06f, .17f * h, span * .58f);
                }
            }

            // Flush cast-in trays on the underside of horizontal suspended decks. No lights or
            // trim below the original contact plane, even when the player is upside down.
            internal void Soffit(Vector3 p, Vector3 s)
            {
                var longAxis = s.z > s.x ? Vector3.forward : Vector3.right;
                var shortAxis = Vector3.Cross(Vector3.up, longAxis);
                var run = Mathf.Max(s.x, s.z) - .56f;
                var width = Mathf.Min(s.x, s.z) - .48f;
                var center = p - Vector3.up * (s.y * .5f);
                var bays = Mathf.Max(2, Mathf.RoundToInt(run / 3.65f));
                var pitch = run / bays;
                _batch.Panel(center + Vector3.up * .016f, shortAxis * width, -longAxis * run, Graphite);
                for (var i = 0; i < bays; i++)
                {
                    var rib = center + longAxis * (pitch * (i - (bays - 1) * .5f));
                    _batch.Panel(rib + Vector3.up * .009f, shortAxis * (width * .80f), -longAxis * (pitch - .092f), Iron);
                    _batch.Panel(rib + Vector3.up * .005f, shortAxis * (width * .45f), -longAxis * (pitch - .092f), _records ? Patina : IronOxide);
                }
                for (var side = -1; side <= 1; side += 2)
                    _batch.Panel(center + shortAxis * (width * side * .29f) + Vector3.up * .003f, shortAxis * .05f, -longAxis * (run - .13f), _records ? s_reliefBronze : Zinc);
            }

            // Unit axes in room space. Local +X is right to the viewer on all four sides.
            private readonly struct Press
            {
                private readonly MeridianMesh _batch;
                private readonly Vector3 _origin;
                private readonly Vector3 _normal;
                private readonly Vector3 _right;

                internal Press(MeridianMesh batch, Vector3 center, Vector3 normal, float thickness)
                {
                    _batch = batch;
                    _origin = center + normal * (thickness * .5f);
                    _normal = normal;
                    _right = Vector3.Cross(normal, Vector3.up);
                }

                private Vector3 At(float x, float y, float recess) => _origin + _right * x + Vector3.up * y - _normal * recess;

                internal void Plate(float x, float y, float w, float h, Color32 color, float recess)
                {
                    var size = _normal.x == 0 ? new Vector3(w, h, .126f - recess) : new Vector3(.126f - recess, h, w);
                    _batch.Box(At(x, y, (recess + .126f) * .5f), size, color);
                }

                internal void Print(float x, float y, float w, float h, Color32 color, float recess = .006f, Surface surface = Surface.Shell, float power = 1f)
                    => _batch.Panel(At(x, y, recess), _right * w, Vector3.up * h, color, surface, power);

                internal void Waymark(float x, int sign, float r)
                {
                    var p = At(x, 0, .009f);
                    var along = _right * (sign * r);
                    var across = Vector3.up * (sign * r);
                    var tip = p + along;
                    var heel = p + along * .538f;
                    var end = p - along * .26f;
                    _batch.Quad(tip, end - across, end - along * .44f - across, heel, Pearl);
                    _batch.Quad(heel, end - along * .44f + across, end + across, tip, Pearl);
                    Print(x - sign * r * .13f, 0, 1.69f * r, .296f * r, Pearl, .005f);
                }

                internal void Ticket(float x, float y, float w)
                {
                    Print(x, y, w, w * .51f, Ivory, .014f);
                    Print(x - w * .098f, y + w * .129f, w * .63f, w * .072f, Graphite);
                    for (var i = 0; i < 7; i++)
                        Print(x + w * (i - 3) * .124f, y - w * .082f, w * (i % 3 == 0 ? .086f : .039f), w * .19f, Iron);
                }

                internal void Drawer(float x, float y, float w, float h, int docket)
                {
                    var brass = docket == 0 ? s_reliefBronze : s_bronze;
                    Plate(x, y, w, h, docket == 0 ? Patina : Alloy, .056f);
                    Plate(x, y - .11f * h, w * .32f, h * .255f, Ink, .041f);
                    Plate(x, y - .034f * h, w * .35f, h * .115f, brass, .012f);
                    Print(x - w * .337f, y + h * .163f, w * .188f, h * .231f, docket == 3 ? Graphite : s_paper, .043f);
                    if (docket != 3)
                        Print(x - w * .354f, y + h * .177f, w * .096f, h * .056f, Iron, .034f);
                }

                internal void Reel(float x, float y, float r, int index)
                {
                    Disc(x, y, r, Zinc, .038f, 24);
                    Disc(x, y, r * .209f, s_reliefBronze, .021f, 12);
                    for (var n = 0; n < 5; n++)
                    {
                        var angle = n * (Mathf.PI * .4f) + index * .29f;
                        Disc(x + Mathf.Sin(angle) * r * .618f, y + Mathf.Cos(angle) * r * .618f, r * .242f, Ink, .023f, 10);
                    }
                }

                private void Disc(float x, float y, float r, Color32 color, float recess, int segments)
                {
                    var center = At(x, y, recess);
                    var a = center + Vector3.up * r;
                    for (var n = 1; n <= segments; n++)
                    {
                        var angle = n * (Mathf.PI * 2f / segments);
                        var b = center + (_right * Mathf.Sin(angle) + Vector3.up * Mathf.Cos(angle)) * r;
                        _batch.Triangle(center, a, b, color);
                        a = b;
                    }
                }
            }
        }

        private void Console(Vector3 p, Vector3 s)
        {
            var cut = Mathf.Min(.24f,Mathf.Min(s.x,s.z)*.25f);
            var y = s.y;
            var middle = Mathf.Min(y*.23f,.27f);
            _mesh.Shell(p,new Vector3(s.x*.958f,y*.99f,s.z*.954f),cut,Ink);
            _mesh.Shell(p-Vector3.up*(y*.32f),new Vector3(s.x,y*.27f,s.z),cut,Iron);
            _mesh.Shell(p+Vector3.up*(y*.18f),new Vector3(s.x,y*.56f,s.z),cut*.42f,CastStone);
            for (int face=-1;face<=1;face+=2)
            {
                float offset = face*(s.z*.5f+.009f);
                for (int bolt=-1;bolt<=1;bolt+=2)
                {
                    var rail = p + new Vector3(s.x*.405f*bolt,y*.082f,offset);
                    _mesh.Box(rail,new Vector3(.052f,y*.60f,.036f),Ink);
                    _mesh.Box(rail+Vector3.up*(y*.21f),new Vector3(.093f,.055f,.051f),Zinc);
                }
                _mesh.Box(p+new Vector3(0,y*.36f,offset),new Vector3(s.x*.53f,.027f,.036f),Iron);
            }
            _mesh.Shell(p+Vector3.up*(y*.457f),new Vector3(s.x*.94f,y*.087f,s.z*.895f),cut,Graphite);
            for (var side = -1; side <= 1; side += 2)
            {
                var face = p + Vector3.forward * (side*s.z*.5f);
                _mesh.Box(face+Vector3.up*(y*.089f),new Vector3(s.x*.68f,middle,.025f),Graphite);
                _mesh.Box(face+new Vector3(-s.x*.228f,y*.09f,side*.018f),new Vector3(s.x*.17f,.039f,.021f),Cyan,Surface.Luminous,1.8f);
                for (var i = 0; i < 4; i++)
                {
                    var dx = s.x*(.124f+.05f*i);
                    _mesh.Box(face+new Vector3(dx,y*.092f,side*.018f),new Vector3(s.x*.03f,middle*.55f,.01f),Alloy,rotation:Quaternion.Euler(0,0,-17));
                }
                _mesh.Box(face + new Vector3(s.x*.26f,y*.286f,side*.006f),new Vector3(s.x*.13f,.043f,.025f),_theme);
            }
            _mesh.Box(p+new Vector3(-s.x*.30f,y*.502f,0),new Vector3(s.x*.21f,.016f,s.z*.56f),_theme);
        }

        private void Pillar(Vector3 p, Vector3 s)
        {
            var y = s.y;
            var cut = Mathf.Min(s.x,s.z)*.20f;
            _mesh.Shell(p,new Vector3(s.x*.91f,y,s.z*.91f),cut,Graphite);
            _mesh.Shell(p+Vector3.up*(y*.201f),new Vector3(s.x,y*.56f,s.z),.075f,CastStone);
            _mesh.Shell(p-Vector3.up*(y*.244f),new Vector3(s.x,y*.303f,s.z),.084f,Directorate);
            _mesh.Shell(p-Vector3.up*(y*.445f),new Vector3(s.x,y*.076f,s.z),cut,Iron);
            _mesh.Shell(p-Vector3.up*(y*.086f),new Vector3(s.x*.98f,.051f,s.z*.98f),cut,Cyan);
            for (var i = -1; i <= 1; i += 2)
            {
                _mesh.Box(p+new Vector3(0,y*.225f,i*s.z*.498f),new Vector3(s.x*.36f,y*.445f,.042f),Iron);
                _mesh.Box(p+new Vector3(0,y*.266f,i*(s.z*.5f+.035f)),new Vector3(s.x*.064f,y*.286f,.02f),Pearl,Surface.Luminous,1.65f);
                _mesh.Box(p+new Vector3(i*s.x*.49f,-y*.169f,0),new Vector3(.045f,.082f,s.z*.49f),Ink);
                _mesh.Beam(p+new Vector3(0,y*.26f,i*(s.z*.5f+.015f)),p+new Vector3(0,y*.476f,i*(s.z*.5f+.43f)),.15f,.085f,Zinc);
            }
        }

        private void Condenser(Vector3 p, Vector3 s)
        {
            var top = s.y*.5f;
            var radius = Mathf.Min(s.x,s.z)*.49f;
            _mesh.Shell(p,s,.58f,Graphite,.115f);
            _mesh.Shell(p+Vector3.up*top*.79f, new Vector3(s.x+.038f,s.y*.19f,s.z+.038f),.65f,Ivory);
            _mesh.Shell(p-Vector3.up*top*.79f, new Vector3(s.x+.038f,s.y*.19f,s.z+.038f),.65f,Alloy);
            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = -2; i <= 2; i++)
                {
                    var off = s.z*i*.135f;
                    var piece = p+new Vector3(s.x*.49f*side,0,off);
                    _mesh.Shell(piece,new Vector3(.16f,s.y*.55f,s.z*.10f),.042f,i==0?_theme:Ivory);
                    _mesh.Box(piece+new Vector3(side*.096f,0,0),new Vector3(.042f,s.y*.34f,.07f),Graphite);
                }
                var front = p + Vector3.forward*(s.z*.5f+.02f)*side;
                _mesh.Arc(front,Mathf.Min(radius*.66f,top*.59f),.092f,.12f,0,360,Alloy,Quaternion.identity);
                for (var i = 0; i < 4; i++)
                    _mesh.Arc(front+Vector3.forward*.07f*side,Mathf.Min(radius*.55f,top*.48f),.071f,.1f,i*90+6,i*90+83,Cyan,Quaternion.identity,Surface.Luminous,1.5f);
                _mesh.Box(front,new Vector3(.17f,top*.48f,.05f),Plum,Surface.Luminous,1.7f);
            }
        }

        private void Rack(Vector3 p,Vector3 s,bool server)
        {
            _mesh.Shell(p,s,.18f,Iron);
            var height = s.y;
            var count = Mathf.Clamp(Mathf.RoundToInt(s.z*.9f),3,10);
            for (var i = -1; i <= 1; i += 2)
            {
                var front = p + Vector3.forward * i * (s.z*.5f-.012f);
                _mesh.Shell(front,new Vector3(s.x*.83f,height*.91f,.092f),.044f,server?Ink:Zinc);
                for (var j = 0; j < (server ? 10 : 4); j++)
                {
                    var y = (j+.5f)/(server?10:4);
                    var center = front + new Vector3(0,height*(y-.5f)*.81f,i*.056f);
                    _mesh.Box(center,new Vector3(s.x*.74f,server?.19f:height*.165f,.04f),server?Iron:_theme);
                    _mesh.Box(center + new Vector3(-s.x*.26f,.025f,i*.028f),new Vector3(s.x*.117f,.042f,.025f),server?Cyan:Ink,server?Surface.Luminous:Surface.Shell,1.3f);
                }
                for (var j = 0; j < count; j++)
                {
                    var z = s.z*((j+.5f)/count-.5f);
                    var offset = new Vector3(i*s.x*.495f,0,z);
                    _mesh.Shell(p+offset,new Vector3(.11f,height*.91f,s.z*.86f/count),.045f,j==0 ? _theme : Zinc);
                    _mesh.Box(p+offset+new Vector3(.065f*i,height*.23f,0),new Vector3(.014f,.043f,s.z*.56f/count),Ink);
                }
            }
        }

        private void Partition(Vector3 p, Vector3 s)
        {
            _mesh.Shell(p,s,.16f,Graphite);
            var n = Mathf.CeilToInt(s.x/2.5f);
            var span = (s.x-.64f)/n;
            for (var i=0; i<n; i++)
            {
                var x = -s.x*.5f+.32f+span*(i+.5f);
                _mesh.Shell(p+new Vector3(x,s.y*.035f,0),new Vector3(span-.045f,s.y*.82f,s.z+.046f),.10f,i==0?_theme:Ivory);
                _mesh.Box(p+new Vector3(x,-s.y*.19f,0),new Vector3(span-.046f,.16f,s.z+.062f),_theme);
                _mesh.Box(p+new Vector3(x,s.y*.286f,0),new Vector3(span*.74f,.22f,s.z+.062f),Ink);
                _mesh.Box(p+new Vector3(x,s.y*.291f,0),new Vector3(span*.55f,.043f,s.z+.069f),Pearl,Surface.Luminous,1.6f);
            }
        }

        private void Deck(Vector3 p, Vector3 s, Quaternion rotation, bool tray = false)
        {
            var inset = tray ? Vector3.up * .024f : Vector3.zero;
            _mesh.Shell(p + inset * .5f, s - inset, .19f, Zinc, .045f, rotation);
            _mesh.Shell(p-rotation*Vector3.up*(s.y*.17f),new Vector3(s.x+.015f,s.y*.49f,s.z+.015f),.21f,Graphite,.039f,rotation);
            var top = p + rotation*Vector3.up*(s.y*.5f+.004f);
            var x = rotation*Vector3.right;
            var z = rotation*Vector3.forward;
            _mesh.Panel(top,x*(s.x-.29f),z*(s.z-.29f),Iron);
            for (var i = -1; i <= 1; i += 2)
            {
                _mesh.Panel(top + x*(i*(s.x*.5f-.20f)) + rotation*Vector3.up*.003f, x*.054f,z*(s.z-.52f),Pearl);
                _mesh.Box(p+rotation*new Vector3(i*(s.x*.5f+.018f),0,0),new Vector3(.032f,.037f,s.z*.82f),Cyan,Surface.Luminous,1.12f,rotation);
                _mesh.Box(p+rotation*new Vector3(0,0,i*(s.z*.5f+.018f)),new Vector3(s.x*.81f,.043f,.026f),Cyan,Surface.Luminous,1.12f,rotation);
            }
        }

        // Generate ground contact in room-local space rather than requiring rebakes for each seed.
        private void BuildContactMap()
        {
            const int width = 128;
            const int height = 192;
            var pixels = new Color32[width*height];
            System.Array.Fill(pixels, new Color32(255,255,255,255));
            float side = _side;
            float rake = _plan % 2 == 0 ? .52f : -.52f;
            var dx = (_halfWidth*2)/width;
            var dz = _length/height;
            foreach (var b in _occupied)
            {
                // Project the whole static footprint, including elevated walkways, onto the
                // waxed floor along the exact light vector used by the clerestory shader.
                CastShade(b, pixels, width, height, dx, dz, side, rake);
                if (b.min.y > .48f) continue;
                var min = b.min;
                var max = b.max;
                var x0 = Mathf.Max(0,Mathf.FloorToInt((min.x+_halfWidth-1.6f)/dx));
                var x1 = Mathf.Min(width-1,Mathf.CeilToInt((max.x+_halfWidth+1.6f)/dx));
                var z0 = Mathf.Max(0,Mathf.FloorToInt((min.z-1.6f)/dz));
                var z1 = Mathf.Min(height-1,Mathf.CeilToInt((max.z+1.6f)/dz));
                for (var y=z0; y<=z1; y++)
                for (var x=x0; x<=x1; x++)
                {
                    var sx = (x+.5f)*dx-_halfWidth;
                    var sz = (y+.5f)*dz;
                    var a = Mathf.Max(0,Mathf.Max(min.x-sx,sx-max.x));
                    var c = Mathf.Max(0,Mathf.Max(min.z-sz,sz-max.z));
                    var distance = Mathf.Sqrt(a*a+c*c);
                    var amount = 1f-.76f*Mathf.Exp(-3.4f*distance);
                    var index = y*width+x;
                    pixels[index].r = (byte)Mathf.Min(pixels[index].r,amount*255);
                }
            }
            _contact = new Texture2D(width,height,TextureFormat.RGBA32,false,true) { name = "MERIDIAN / deck occlusion", wrapMode = TextureWrapMode.Clamp };
            _contact.SetPixelData(pixels,0);
            _contact.Apply(false,true);
            _material.SetTexture("_Shade",_contact);
            int bays = Mathf.Max(4,Mathf.RoundToInt(_length/4.65f));
            int glass = 0;
            for (int bay=0;bay<bays;bay++)
                if (Glazed(bay,_side,bays) || (_gallery != null && _gallery.InBay(_side,bay)))
                    glass |= 1 << bay;
            _material.SetVector("_Lantern", new Vector4(side,rake,bays,Lounge ? 1f : 0f));
            _material.SetFloat("_Apertures", glass);
            _material.SetTexture("_Aggregate", Aggregate());
        }

        // Intersection of a rising sun ray with a box in room space. Baking a visibility
        // channel once per room avoids a new real-time shadow atlas and per-pixel raymarch.
        private void CastShade(Bounds b, Color32[] pixels, int width, int height, float dx, float dz, float side, float rake)
        {
            var a = b.min;
            var c = b.max;
            float low = Mathf.Max(0,a.y) / .56f;
            float high = c.y / .56f;
            var minX = a.x - Mathf.Max(low*side,high*side);
            var maxX = c.x - Mathf.Min(low*side,high*side);
            var minZ = a.z - Mathf.Max(low*rake,high*rake);
            var maxZ = c.z - Mathf.Min(low*rake,high*rake);
            int x0 = Mathf.Max(0,Mathf.FloorToInt((minX + _halfWidth)/dx));
            int x1 = Mathf.Min(width-1,Mathf.CeilToInt((maxX + _halfWidth)/dx));
            int z0 = Mathf.Max(0,Mathf.FloorToInt(minZ/dz));
            int z1 = Mathf.Min(height-1,Mathf.CeilToInt(maxZ/dz));
            for (var z=z0; z<=z1; z++)
            {
                float pz = (z+.5f)*dz;
                float nearZ = ((rake > 0 ? a.z : c.z)-pz)/rake;
                float farZ = ((rake > 0 ? c.z : a.z)-pz)/rake;
                float enter = Mathf.Max(low,nearZ), leave = Mathf.Min(high,farZ);
                if (leave < enter) continue;
                for (var x=x0; x<=x1; x++)
                {
                    float px = (x+.5f)*dx-_halfWidth;
                    float nearX = ((side>0 ? a.x : c.x)-px)*side;
                    float farX = ((side>0 ? c.x : a.x)-px)*side;
                    if (Mathf.Max(enter,nearX) <= Mathf.Min(leave,farX)) pixels[z*width+x].g = 0;
                }
            }
        }

        // Independent, mipmapped material grain. No texture import, no gameplay RNG.
        private Texture2D _aggregate;
        private Texture2D Aggregate()
        {
            const int size = 128;
            var grain = new byte[size*size];
            new System.Random(2719).NextBytes(grain);
            _aggregate = new Texture2D(size,size,TextureFormat.R8,true,true)
            {
                name = "MERIDIAN / foundry grain",
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear
            };
            _aggregate.SetPixelData(grain,0);
            _aggregate.Apply(true,true);
            return _aggregate;
        }
    }
}

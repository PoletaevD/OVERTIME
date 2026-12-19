using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One small pooled stage rig. Rim lines have fixed counts, no lights, colliders,
    // camera post effect or allocations in Show; visibility never defines hitboxes.
    internal sealed class DeadAirStageLook
    {
        private const int RingSegments = 48;
        private static readonly int s_base = Shader.PropertyToID("_BaseColor");
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        private static readonly Color s_left = new(1.34f, .43f, .15f);
        private static readonly Color s_right = new(.42f, 1.33f, 1.50f);
        private static readonly Color s_safe = new(.67f, 1.54f, 1.13f);
        private static readonly Color s_scrape = new(1.42f, .58f, .27f);
        private readonly Material _ink, _chassis;
        private readonly MaterialPropertyBlock _properties = new();
        private readonly Dictionary<string, AudioClip> _audio = new();
        private readonly Dictionary<Material, Material> _podPigments = new();
        private readonly AudioSource[] _voice = new AudioSource[3];
        private readonly LineRenderer[] _pads = new LineRenderer[2], _pulse = new LineRenderer[2], _innerEdge = new LineRenderer[2];
        private readonly LineRenderer[] _links = new LineRenderer[2], _linkNotes = new LineRenderer[2];
        private readonly LineRenderer[] _orbitRings = new LineRenderer[2];
        private readonly LineRenderer[] _crowd = new LineRenderer[6];
        private readonly LineRenderer[,] _dock = new LineRenderer[2, 3];
        private readonly Model[] _amps = new Model[2], _shelters = new Model[2];
        private readonly LineRenderer _spindle, _scrape, _conductorTell;
        private readonly Transform _group;
        private readonly DeadAirStageMarkers _markers;

        internal DeadAirStageLook(Transform root)
        {
            _group = Child(root, "DEAD AIR / Live stage machinery");
            _markers = new DeadAirStageMarkers(_group);
            _ink = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave, name = "Stage pressure phosphor" };
            _chassis = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontSave, name = "Dark acoustic equipment" };
            _conductorTell = Line("Conductor / advance warning at face", RingSegments+1);
            _chassis.SetColor(s_base, new Color(.115f, .13f, .167f));
            var amp = Resources.Load<GameObject>("DeadAir/DeadAirFeedbackPod");
            var shelter = Resources.Load<GameObject>("DeadAir/DeadAirAcousticShelter");
            for (var i = 0; i < _voice.Length; i++)
            {
                var a = _voice[i] = Child(_group, "Stage foley " + i).gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = .94f;
                a.dopplerLevel = 0f;
                a.minDistance = 5f;
                a.maxDistance = 34f;
            }
            for (var i = 0; i < _pads.Length; i++)
            {
                _pads[i] = Line("Shell pressure footprint " + i, RingSegments + 1);
                _innerEdge[i] = Line("Chalk shelter boundary " + i, RingSegments + 1);
                _pulse[i] = Line("Amp pressure mouth " + i, RingSegments + 1);
                for (var arc = 0; arc < _dock.GetLength(1); arc++)
                    _dock[i, arc] = Line("Feedback deployment aperture " + i + " / " + arc, RingSegments + 1);
                _amps[i] = MakeModel(amp, false, i);
                _links[i] = Line("Amp / signal cable " + i, 9);
                _linkNotes[i] = Line("Amp / power packet toward conductor " + i, 2);
                _orbitRings[i] = Line("Amp / directed pressure front " + i,RingSegments+1);
                _shelters[i] = MakeModel(shelter, true, i);
            }
            _spindle = Line("Chassis scratch corona", 19);
            _scrape = Line("Actual shell scrape wake", 27);
            for (var i = 0; i < _crowd.Length; ++i) _crowd[i] = Line("Room overdrive meter " + i, 19);
            foreach (var (key, fallback) in new[]
            {
                ("BossScrapeWindup", "BossEchoCharge"), ("BossScrapePass", "BossNoteImpact"),
                ("BossAmpWarning", "BossSectorWindup"), ("BossAmpCommit", "BossSectorStrike"),
                ("BossAmpCut", "BossEchoImpact"), ("BossShelterRise", "BossReverseWindup"), ("BossShelterDrop", "BossReverseDrop")
            }) _audio[key] = Resources.Load<AudioClip>("DeadAir/Audio/" + key) ?? Resources.Load<AudioClip>("DeadAir/Audio/" + fallback);
            Clear();
        }

        internal void Cue(string cue, int lane, Vector3 point)
        {
            var a = _voice[cue.StartsWith("BossAmp", System.StringComparison.Ordinal) ? Mathf.Clamp(lane, 0, 1) : 2];
            if (!_audio.TryGetValue(cue, out var clip) || clip == null) return;
            a.transform.position = point;
            a.pitch = cue == "BossAmpWarning" ? (lane == 0 ? .93f : 1.07f) : 1f;
            a.PlayOneShot(clip, cue == "BossAmpCut" ? .48f : .63f);
        }

        internal void Clear()
        {
            HideGeometry();
            for(int i=0;i<2;++i) { _links[i].enabled = _linkNotes[i].enabled = _orbitRings[i].enabled = false; Activate(_amps[i].Root,false); }
            foreach (var a in _voice) a?.Stop();
        }

        private void HideGeometry()
        {
            for (var i = 0; i < _pads.Length; i++)
            {
                _pads[i].enabled = _innerEdge[i].enabled = _pulse[i].enabled = false;
                HideDock(i);
                Activate(_shelters[i].Root, false);
            }
            _conductorTell.enabled = _spindle.enabled = _scrape.enabled = false;
            foreach (var edge in _crowd) edge.enabled = false;
            _markers.Hide();
        }

        internal void Show(in DeadAirStageFrame forecast, in DeadAirStageFrame live, float progress, byte silenced,
            Vector3 center, float radius, Vector3 bossCore, bool reduced, Vector3 playerFeet, bool warnInHud, float warningAge)
        {
            var warned = forecast.Kind != DeadAirStageMove.None;
            var frame = warned ? forecast : live;
            if (frame.Kind == DeadAirStageMove.None)
            {
                HideGeometry();
                return;
            }

            var amps = frame.Kind == DeadAirStageMove.Amps;
            var shelter = frame.Kind == DeadAirStageMove.Shelter;
            var scrape = frame.Kind == DeadAirStageMove.Scrape;
            for (var i = 0; i < _pads.Length; ++i)
            {
                var enabledAmp = amps && (((warned ? silenced : frame.Silenced) & (1 << i)) == 0);
                HideDock(i);
                Activate(_shelters[i].Root, shelter);
                if (!enabledAmp) _pulse[i].enabled = false;
                if (!enabledAmp && !shelter) _pads[i].enabled = false;
                if (!shelter) _innerEdge[i].enabled = false;
                if (enabledAmp) Amp(frame, i, warned, progress, warningAge, center, radius, reduced);
                if (shelter) Shelter(frame, i, warned, progress, center, radius, reduced);
            }
            _spindle.enabled = _scrape.enabled = false;
            if (scrape) Scrape(frame, warned, progress, center, radius, bossCore, reduced);
            foreach (var bar in _crowd) bar.enabled = false;
            if (shelter) PressureReadout(frame, warned, progress, center, radius, reduced);
            _conductorTell.enabled = false;
            if(warned && (scrape || shelter))
            {
                var toward = (playerFeet-bossCore).normalized;
                if(toward.sqrMagnitude > .01f)
                {
                    var up=DeadAirPortrait.StableUp(toward,Vector3.up,Vector3.right);
                    var width = scrape ? .057f : .092f;
                    var size = scrape ? Mathf.Lerp(1.48f,1.10f,progress) : Mathf.Lerp(1.05f,1.54f,progress);
                    DrawFlat(_conductorTell,bossCore+toward*.24f,toward,up,size,
                        (scrape?s_scrape:s_safe)*1.24f,reduced?width*.72f:width);
                }
            }
            _markers.Show(frame, warned, warned ? silenced : frame.Silenced, center, radius, bossCore, playerFeet, warnInHud);
        }

        internal void OrbitPod(int lane,bool active,Vector3 podAt,Vector3 core,Vector3 player,
            in DeadAirAmpWave wave,double beat,bool reduced)
        {
            var pod=_amps[lane];
            Activate(pod.Root,active);
            _links[lane].enabled = _linkNotes[lane].enabled = active;
            _orbitRings[lane].enabled = false;
            if(!active) return;
            Vector3 look=(wave.Id != 0 ? wave.End : player) - podAt;
            if(look.sqrMagnitude < .00001f) look=Vector3.forward;
            var f=look.normalized;
            var up=DeadAirPortrait.StableUp(f,Vector3.up,Vector3.right);
            pod.Root.SetPositionAndRotation(podAt,Quaternion.LookRotation(f,up)*pod.Calibration);
            pod.Root.localScale = Vector3.one * DeadAirAmpWave.BodyScale;
            var hue=lane==0?s_left:s_right;
            var charge=wave.Id != 0 ? Mathf.Clamp01(wave.Age/DeadAirAmpWave.Tell) : 0f;
            Paint(pod.Core,hue*(1.05f+charge*1.1f));
            var drift=(float)(beat%2d)*.5f;
            var link=_links[lane];
            Style(link,hue*(reduced?.46f:.64f),.027f);
            var curve=(core+podAt)*.5f + up*.35f;
            for(int j=0;j<9;++j) link.SetPosition(j,Bezier(podAt,curve,core,j/8f));
            var packet=_linkNotes[lane];
            Style(packet,Color.Lerp(hue,Color.white,.33f)*1.6f,.078f);
            packet.SetPosition(0,Bezier(podAt,curve,core,drift*.88f));
            packet.SetPosition(1,Bezier(podAt,curve,core,drift*.88f+.12f));
            if(wave.Id==0)return;
            bool warning=wave.Age<DeadAirAmpWave.Tell;
            var heading=warning?f:(wave.End-wave.Start).normalized;
            if(heading.sqrMagnitude<.01f) heading=f;
            var at=warning?podAt+heading*(.38f * DeadAirAmpWave.BodyScale):wave.Position(wave.Age);
            float radius=warning?Mathf.Lerp(.29f,.56f,charge):DeadAirAmpWave.ImpactRadius;
            DrawFlat(_orbitRings[lane],at,heading,DeadAirPortrait.StableUp(heading,up,Vector3.right),
                radius,hue*(warning?1.12f:1.75f),reduced?.058f:.085f);
        }

        private static Vector3 Bezier(Vector3 a,Vector3 b,Vector3 c,float t)
            => Vector3.Lerp(Vector3.Lerp(a,b,t),Vector3.Lerp(b,c,t),t);

        private void Amp(in DeadAirStageFrame f, int lane, bool warning, float progress, float warningAge, Vector3 c, float r, bool reduced)
        {
            var pod = _amps[lane];
            var foot = DeadAirStageShape.AmpFootprint(f, lane);
            var position = c + DeadAirStageShape.AmpPosition(f, lane);
            var target = c + foot * (r - .047f);
            var forward = (target - position).normalized;
            var rollUp = DeadAirPortrait.StableUp(forward, -f.Radial, f.Side);
            pod.Root.SetPositionAndRotation(position, Quaternion.LookRotation(forward, rollUp) * pod.Calibration);
            var hue = lane == 0 ? s_left : s_right;
            var scale = warning ? AmpBodyScale(warningAge, lane) :
                Mathf.Lerp(1f, 0f, SmoothRange(DeadAirStageShape.AmpRest - .075f, DeadAirStageShape.AmpRest, f.Age));
            pod.Root.localScale = Vector3.one * Mathf.Max(.001f, scale);
            Activate(pod.Root, scale > .003f);
            var gain = warning ? 1.19f + (.46f + .12f * Mathf.Cos((progress * 5f - lane * .38f) * Mathf.PI * 2f)) * progress :
                Mathf.Lerp(1.55f, .52f, f.Age / DeadAirStageShape.AmpRest);
            Paint(pod.Core, Color.Lerp(hue, new Color(1.16f, 1.14f, 1.025f), .22f) * gain);

            if (warning) DrawDock(lane, warningAge, position, forward, rollUp, hue, reduced);
            // The footprint remains the true danger radius, not the smaller materialization halo.
            var footprint = Color.Lerp(hue, new Color(1.25f, 1.18f, 1.06f), .24f);
            DrawRing(_pads[lane], c, foot, f.Along, r - .039f, DeadAirStageShape.AmpDanger,
                footprint * (warning ? .76f + .27f * progress : 1.06f), reduced ? .050f : .067f);
            if (!warning)
            {
                var lip = Mathf.InverseLerp(.027f, DeadAirStageShape.AmpImpact, f.Age);
                var fade = Mathf.Lerp(.95f, .24f, Mathf.InverseLerp(DeadAirStageShape.AmpImpact, DeadAirStageShape.AmpRest, f.Age));
                DrawFlat(_pulse[lane], Vector3.Lerp(position, target, lip), forward, rollUp,
                    Mathf.Lerp(.42f, 1.63f, lip), hue * fade, reduced ? .045f : .078f);
            }
            else _pulse[lane].enabled = false;
        }

        // Warning and registration times are owned by the stage actor. The real
        // housing reaches full scale before the existing 0.15 s shootable gate.
        internal static float AmpBodyScale(float age, int lane)
            => SmoothRange(lane == 0 ? .032f : .045f, .145f, age);

        internal static float AmpAperture(float age)
            => (.42f + .58f * SmoothRange(0f, .049f, age)) * (1f - SmoothRange(.155f, .445f, age));

        private static float SmoothRange(float minimum, float maximum, float x)
        {
            var k = Mathf.InverseLerp(minimum, maximum, x);
            return k * k * (3f - 2f * k);
        }

        private void HideDock(int lane)
        {
            for (var arc = 0; arc < _dock.GetLength(1); arc++) _dock[lane, arc].enabled = false;
        }

        private void DrawDock(int lane, float age, Vector3 position, Vector3 forward, Vector3 up, Color color, bool reduced)
        {
            var power = AmpAperture(age);
            if (power < .013f) return;
            var timing = SmoothRange(0f, .235f, age);
            var side = Vector3.Cross(up, forward).normalized;
            var halo = Color.Lerp(color, new Color(1.38f, 1.29f, 1.13f), .47f) * (power * (reduced ? .81f : 1.23f));
            var rad = Mathf.Lerp(.18f, .73f, timing);
            // Three cropped orbital arcs read from below or the side without a full-screen flash.
            DockArc(_dock[lane, 0], position + forward * .065f, up, side, rad, -1.02f + timing * .36f,
                2.67f, halo, .031f * power);
            DockArc(_dock[lane, 1], position - forward * .11f, side, forward, rad * 1.12f, .83f - .54f * timing,
                2.17f, halo * .78f, .024f * power);
            if (!reduced)
                DockArc(_dock[lane, 2], position, forward, up, rad * .91f, -2.04f - timing * .65f,
                    1.88f, halo * .73f, .022f * power);
        }

        private void DockArc(LineRenderer line, Vector3 center, Vector3 a, Vector3 b,
            float radius, float offset, float travel, Color color, float width)
        {
            Style(line, color, width);
            for (var i = 0; i <= RingSegments; i++)
            {
                var t = i / (float)RingSegments;
                var angle = offset + travel * t;
                var flare = radius * Mathf.Lerp(.92f, 1f, Mathf.Sin(Mathf.PI * t));
                line.SetPosition(i, center + (a * Mathf.Cos(angle) + b * Mathf.Sin(angle)) * flare);
            }
            line.enabled = true;
        }

        private void Shelter(in DeadAirStageFrame f, int lane, bool warning, float progress, Vector3 c, float r, bool reduced)
        {
            var pocket = DeadAirStageShape.Shelter(f, lane);
            var along = GravityFrame.Tangent(f.Along, pocket);
            var padRoot = DeadAirStageShape.Along(pocket, along, .92f, f.Radius);
            var inward = -padRoot;
            var aim = GravityFrame.Tangent(pocket, inward);
            var model = _shelters[lane];
            model.Root.SetPositionAndRotation(c + padRoot * (r - .08f), Quaternion.LookRotation(aim, inward) * model.Calibration);
            // Real wings pivot, not purely animated noise on a flat safe circle.
            var spread = warning ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.06f, .37f, progress)) : 1f;
            var fold = (1f - spread) * 64f;
            var side = Vector3.Cross(inward, aim);
            Fold(model.Left, model.LeftRest, model.Root.position, side, inward, fold);
            Fold(model.Right, model.RightRest, model.Root.position, side, inward, fold);
            var hue = s_safe * (warning ? .68f + .31f * progress : 1f);
            Paint(model.Core, hue);
            DrawRing(_pads[lane], c, pocket, along, r - .043f, DeadAirStageShape.ShelterSafe, hue, .071f);
            DrawRing(_innerEdge[lane], c, pocket, along, r - .054f, DeadAirStageShape.ShelterSafe * .81f,
                new Color(.47f, 1.14f, .99f) * .66f, reduced ? .021f : .034f);
        }

        private static void Fold(Transform hinge, Quaternion rest, Vector3 root, Vector3 lateral, Vector3 inward, float degrees)
        {
            if (hinge == null) return;
            hinge.localRotation = rest;
            // Bind signed side in the calibrated imported pose, not raw FBX axis conventions.
            var sign = Vector3.Dot(hinge.position - root, lateral) < 0f ? 1f : -1f;
            hinge.localRotation = rest * Quaternion.AngleAxis(sign * degrees, hinge.InverseTransformDirection(inward));
        }

        private void PressureReadout(in DeadAirStageFrame f, bool warning, float progress, Vector3 c, float r, bool reduced)
        {
            var volts = warning ? Mathf.SmoothStep(0f, 1f, progress) : 1f - Mathf.Clamp01(f.Age / DeadAirStageShape.ShelterRest);
            for (var bank = 0; bank < _crowd.Length; ++bank)
            {
                var line = _crowd[bank];
                var leg = bank % 2 == 0 ? -1f : 1f;
                var step = 5.95f + bank / 2 * 1.75f;
                line.enabled = true;
                Style(line, new Color(1.25f, .53f, .28f) * (.44f + volts * .62f), reduced ? .027f : .035f);
                for (var j = 0; j < line.positionCount; ++j)
                {
                    var stride = f.Side * (leg * step) + f.Along * (1f + j * (.074f + volts * .012f));
                    var direction = DeadAirStageShape.Along(f.Radial, stride.normalized, stride.magnitude, f.Radius);
                    line.SetPosition(j, c + direction * (r - .044f));
                }
            }
        }

        private void Scrape(in DeadAirStageFrame f, bool warning, float progress, Vector3 center, float radius, Vector3 boss, bool reduced)
        {
            if (warning)
            {
                // Short stylized crown around the source; not a path or a line to the player.
                var pulse = Mathf.SmoothStep(.24f, 1f, progress);
                var forward = f.Radial;
                var a = GravityFrame.Tangent(f.Side, forward);
                var b = Vector3.Cross(forward, a);
                _spindle.enabled = true;
                Style(_spindle, s_scrape * (.58f + pulse * .72f), reduced ? .038f : .064f);
                for (var i = 0; i < _spindle.positionCount; i++)
                {
                    var t = (i / (float)(_spindle.positionCount - 1) - .5f) * 2.7f + progress * .66f;
                    var rim = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                    _spindle.SetPosition(i, boss - forward * .22f + rim * Mathf.Lerp(1.05f, .77f, pulse));
                }
                return;
            }
            if (f.Age < DeadAirStageShape.ScrapeBegin) return;
            var age = f.Age;
            var tail = Mathf.Max(DeadAirStageShape.ScrapeBegin, age - .18f);
            var power = 1f - Mathf.InverseLerp(DeadAirStageShape.ScrapeEnd, DeadAirStageShape.ScrapeRest, age);
            _scrape.enabled = true;
            Style(_scrape, s_scrape * Mathf.Lerp(.25f, 1.1f, power), reduced ? .073f : .13f);
            for (var i = 0; i < _scrape.positionCount; i++)
            {
                var t = i / (float)(_scrape.positionCount - 1);
                var n = DeadAirStageShape.ScrapeDirection(f, Mathf.Lerp(tail, age, t));
                _scrape.SetPosition(i, center + n * (radius - Mathf.Lerp(.052f, .13f, t * power)));
            }
        }

        private void DrawRing(LineRenderer line, Vector3 center, Vector3 radial, Vector3 hint, float radius, float metres, Color color, float width)
        {
            var basis = GravityFrame.Tangent(hint, radial);
            line.enabled = true;
            Style(line, color, width);
            for (var j = 0; j <= RingSegments; j++)
            {
                var direction = DeadAirThreatRules.OnRing(radial, basis, metres / radius, j * (2f * Mathf.PI / RingSegments));
                line.SetPosition(j, center + direction * radius);
            }
        }

        private void DrawFlat(LineRenderer line, Vector3 center, Vector3 normal, Vector3 tangent, float radius, Color color, float width)
        {
            var side = Vector3.Cross(normal, tangent);
            line.enabled = true;
            Style(line, color, width);
            for (var j = 0; j <= RingSegments; j++)
            {
                var a = j * (2f * Mathf.PI / RingSegments);
                line.SetPosition(j, center + (tangent * Mathf.Cos(a) + side * Mathf.Sin(a)) * radius);
            }
        }

        private void Style(LineRenderer line, Color color, float width)
        {
            line.startWidth = line.endWidth = width;
            // URP/Unlit's material property supplies real HDR emission without
            // changing the project Volume or risking a recycled shared material.
            Paint(line, color);
        }

        private void Paint(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            _properties.Clear();
            _properties.SetColor(s_base, color);
            _properties.SetColor(s_emission, color * .74f);
            renderer.SetPropertyBlock(_properties);
        }

        private Model MakeModel(GameObject resource, bool shelter, int lane)
        {
            var root = Child(_group, (shelter ? "Folding pressure booth " : "Feedback amplifier ") + (lane + 1));
            if (resource != null)
            {
                var geometry = Object.Instantiate(resource, root, false);
                foreach (var item in geometry.GetComponentsInChildren<Collider>(true)) item.enabled = false;
                var light = Find(geometry.transform, shelter ? "SafeLens" : "AmpCore");
                if (light != null && light.TryGetComponent<Renderer>(out var draw)) draw.sharedMaterial = _ink;
                if (!shelter) LiftPodPigments(geometry, light);
                var prefix = shelter ? "Shelter" : "Amp";
                var axis = Find(geometry.transform, prefix + "Forward");
                var top = Find(geometry.transform, prefix + "Up");
                var correct = Quaternion.identity;
                if (axis != null && top != null)
                {
                    var toward = (root.InverseTransformPoint(axis.position)).normalized;
                    var up = (root.InverseTransformPoint(top.position)).normalized;
                    if (toward.sqrMagnitude > .7f && up.sqrMagnitude > .7f && Mathf.Abs(Vector3.Dot(toward, up)) < .98f)
                        correct = Quaternion.Inverse(Quaternion.LookRotation(toward, up));
                }
                return new Model(root, light != null ? light.GetComponent<Renderer>() : null,
                    Find(geometry.transform, "Wing_L"), Find(geometry.transform, "Wing_R"), correct);
            }
            if (!shelter)
            {
                var housing = Box(root, "Faceted amp housing", Vector3.zero, new Vector3(.86f, .72f, .68f), _chassis, PrimitiveType.Cube);
                LiftPodPigments(housing.gameObject, null);
                var disk = Box(root, "AmpCore", new Vector3(0f, 0f, .378f), new Vector3(.61f, .61f, .12f), _ink, PrimitiveType.Sphere);
                return new Model(root, disk, null, null, Quaternion.identity);
            }
            var left = Child(root, "Wing_L"); left.localPosition = new Vector3(-.57f, .06f, 0f);
            var right = Child(root, "Wing_R"); right.localPosition = new Vector3(.57f, .06f, 0f);
            Box(root, "Acoustic spine", Vector3.up * .74f, new Vector3(1.12f, 1.47f, .18f), _chassis, PrimitiveType.Cube);
            Box(left, "Layered baffle L", new Vector3(-.49f, .72f, 0f), new Vector3(.98f, 1.45f, .15f), _chassis, PrimitiveType.Cube);
            Box(right, "Layered baffle R", new Vector3(.49f, .72f, 0f), new Vector3(.98f, 1.45f, .15f), _chassis, PrimitiveType.Cube);
            var slit = Box(root, "SafeLens", new Vector3(0f, 1.2f, .104f), new Vector3(.91f, .11f, .045f), _ink, PrimitiveType.Cube);
            return new Model(root, slit, left, right, Quaternion.identity);
        }

        private void LiftPodPigments(GameObject art, Transform lens)
        {
            foreach (var renderer in art.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.transform == lens) continue;
                var materials = renderer.sharedMaterials;
                for (var slot = 0; slot < materials.Length; slot++)
                {
                    var src = materials[slot];
                    if (src == null) continue;
                    var baseProperty = src.HasProperty(s_base) ? s_base : Shader.PropertyToID("_Color");
                    if (!src.HasProperty(baseProperty)) continue;
                    if (!_podPigments.TryGetValue(src, out var dst))
                    {
                        dst = new Material(src) { name = src.name + " / pod readability", hideFlags = HideFlags.DontSave };
                        var n = src.name;
                        var recess = n.Contains("Cavity") || n.Contains("MountRubber") || n.Contains("ConeCarbon");
                        var trim = n.Contains("Louver") || n.Contains("RaisedRib") || n.Contains("Bronze") || n.Contains("Copper");
                        var paint = src.GetColor(baseProperty);
                        var lift = recess ? .045f : trim ? .45f : .31f;
                        dst.SetColor(baseProperty, Color.Lerp(paint, new Color(.52f, .57f, .64f, paint.a), lift));
                        if (dst.HasProperty(s_emission))
                        {
                            var pigment = (trim ? new Color(.36f, .26f, .17f) : new Color(.14f, .16f, .20f)) * (recess ? .30f : 1f);
                            var old = src.GetColor(s_emission);
                            dst.SetColor(s_emission, new Color(Mathf.Max(old.r, pigment.r), Mathf.Max(old.g, pigment.g), Mathf.Max(old.b, pigment.b), 1f));
                            dst.EnableKeyword("_EMISSION");
                            dst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                        }
                        _podPigments.Add(src, dst);
                    }
                    materials[slot] = dst;
                }
                renderer.sharedMaterials = materials;
            }
        }

        private static Renderer Box(Transform root, string name, Vector3 local, Vector3 scale, Material mat, PrimitiveType kind)
        {
            var g = GameObject.CreatePrimitive(kind);
            g.name = name;
            g.transform.SetParent(root, false);
            g.transform.localPosition = local;
            g.transform.localScale = scale;
            if (g.TryGetComponent<Collider>(out var collider)) collider.enabled = false;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        private LineRenderer Line(string label, int vertices)
        {
            var line = Child(_group, label).gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.sharedMaterial = _ink;
            line.positionCount = vertices;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private static Transform Find(Transform parent, string exact)
        {
            foreach (var t in parent.GetComponentsInChildren<Transform>(true))
                if (t.name == exact) return t;
            return null;
        }
        private static Transform Child(Transform parent, string label)
        {
            var result = new GameObject(label).transform;
            result.SetParent(parent, false);
            return result;
        }
        private static void Activate(Transform t, bool visible)
        {
            if (t.gameObject.activeSelf != visible) t.gameObject.SetActive(visible);
        }
        public void Dispose()
        {
            if (_group != null) Object.Destroy(_group.gameObject);
            if (_ink != null) Object.Destroy(_ink);
            if (_chassis != null) Object.Destroy(_chassis);
            foreach (var pigment in _podPigments.Values) if (pigment != null) Object.Destroy(pigment);
        }

        private readonly struct Model
        {
            internal readonly Transform Root, Left, Right;
            internal readonly Renderer Core;
            internal readonly Quaternion LeftRest, RightRest, Calibration;
            internal Model(Transform root, Renderer core, Transform left, Transform right, Quaternion calibration)
            {
                Root = root; Core = core; Left = left; Right = right;
                LeftRest = left != null ? left.localRotation : Quaternion.identity;
                RightRest = right != null ? right.localRotation : Quaternion.identity;
                Calibration = calibration;
            }
        }
    }
}

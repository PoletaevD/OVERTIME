using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed class DeadAirArena : MonoBehaviour
    {
        internal const string RoomId = "annex-dead-air";
        private const float ShellRadius = DeadAirIngress.Radius;
        private const float SafeAngle = .105f;
        internal const float SafeDot = .1048072f; // sin(SafeAngle); physical rule unaffected by paint
        internal const float RailHalfWidth = .0065f;
        internal const int HatchCount = 24;
        internal const float HatchAngle = .047f;
        internal const float HatchDepth = .026f;
        private static readonly int s_base = Shader.PropertyToID("_BaseColor");
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        private Transform _anchor;
        private Transform _boss;
        private Transform _target;
        private Transform _leaves;
        private Transform _portrait, _visualCore, _portraitFront;
        private Vector3 _portraitRest, _portraitPoseOffset;
        private Quaternion _authoredLook = Quaternion.identity;
        private Quaternion _portraitFacing;
        private Vector3 _portraitObserver;
        private bool _hasPortraitFacing;
        private double _portraitSampleAt = -1d;
        private DeadAirPortrait _portraitFrame;
        private float _facingYaw = 180f;
        private Renderer[] _signals;
        private DeadAirMotion _motion;
        private Texture2D _eye;
        private Texture2D _wave;
        private Light _rim;
        private MaterialPropertyBlock _ink;
        private Material _glow;
        private Transform _shutters;
        private DeadAirIngress _ingress;
        private MeshFilter _fallbackShell;
        private Mesh _fallbackOpen, _fallbackClosed;
        internal Bounds FlightBounds => new(Center, Vector3.one * (2f * Radius));
        internal bool CanLatch(PlaygroundPlayer player, out float correction) => _ingress.CanLatch(player, Center, out correction);
        private DeadAirDischarge _discharge;
        private bool _dischargeOnSongClock;
        private Vector3 _normal;
        private bool _shuttersVisible;

        private Light _wash;
        private readonly Light[] _house = new Light[6];
        private DeadAirBossInsets _insets;
        private DeadAirReadabilityLighting _readability;
        private DeadAirStageLighting _stageLighting;
        private DeadAirRave _rave;
        private DeadAirBlackroom _blackroom;
        private DeadAirAttacks _stageThreats;
        private DeadAirStageMoves _stageMoves;
        private LineRenderer _stageForecast;


        internal float Radius => ShellRadius;
        internal Vector3 Center => _anchor.position;
        internal Vector3 TargetPoint => _target == null ? _boss.position : _target.position;
        internal Transform Entry { get; private set; }
        internal Transform Exit { get; private set; }

        internal static DeadAirArena Attach(RoomRuntime room, PlaygroundPlayer player)
        {
            var arena = room.gameObject.AddComponent<DeadAirArena>();
            arena.Build(room, player);
            return arena;
        }

        internal void BindStageMoves(DeadAirStageMoves stageMoves) => _stageMoves = stageMoves;

        internal bool CanBegin(Vector3 capsuleCenter)
        {
            return _ingress.IsInCommitZone(capsuleCenter);
        }

        private void Build(RoomRuntime room, PlaygroundPlayer player)
        {
            _ink = new MaterialPropertyBlock();
            // Keep the authored arrival shutters, deck and final exit. The Atrium's upper
            // architecture and all cover are incompatible with inside-the-sphere movement.
            room.transform.Find("Arena Fixtures")?.gameObject.SetActive(false);
            room.transform.Find("Architecture/Room Ceiling")?.gameObject.SetActive(false);
            room.transform.Find("World Machinery")?.gameObject.SetActive(false);
            room.transform.Find("Encounter Markers")?.gameObject.SetActive(false);
            // Old practicals cast across the entire interior; retain the entry light only.
            foreach (var oldLight in room.GetComponentsInChildren<Light>(true))
                if (oldLight.name is "Bounce Lighting" or "Transfer Lighting") oldLight.enabled = false;
            _anchor = Child("DEAD AIR / Broadcast sphere", transform, DeadAirIngress.CenterLocal);
            _readability = DeadAirReadabilityLighting.Attach(_anchor);
            Entry = Child("South pole commit point", transform, DeadAirIngress.EntryLocal);
            Exit = Child("Service return", transform, DeadAirIngress.ExitLocal);
            _ingress = DeadAirIngress.Build(room, _anchor, player);
            _eye = Resources.Load<Texture2D>("DeadAir/Textures/DA_CRT_Eye");
            _wave = Resources.Load<Texture2D>("DeadAir/Textures/DA_CRT_Signal");
            var art = Resources.Load<GameObject>("DeadAir/DeadAirVenue38");
            var bossArt = Resources.Load<GameObject>("DeadAir/DeadAirBoss");
            _glow = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "DEAD AIR / independent shutter ink" };
            _glow.SetColor(s_base, Color.white);
            if (art != null)
            {
                var venue = Instantiate(art, _anchor, false);
                var pole = Find(venue.transform, "IngressPole");
                var start = Find(venue.transform, "IngressStart");
                if (pole != null && start != null)
                {
                    var direction = Vector3.ProjectOnPlane(start.position - pole.position, _anchor.up);
                    if (direction.sqrMagnitude > .01f)
                        venue.transform.Rotate(_anchor.up, Vector3.SignedAngle(direction, -_anchor.forward, _anchor.up), Space.World);
                }
                StripCollision(venue);
                DeadAirMaterials.Apply(venue, venue: true);
                // One named old landmark, independent of optional technique/shader support.
                DeadAirBlackroom.HideLegacyHorizon(venue.transform);
                DeadAirBlackroom.HideDetachedVenueDressing(venue.transform);
                var atlas = Resources.Load<Texture2D>("DeadAir/Textures/DA_Sphere38_SatinGraphite");
                if (atlas != null)
                    foreach (var renderer in venue.GetComponentsInChildren<Renderer>(true))
                        foreach (var material in renderer.sharedMaterials)
                            if (material != null && material.name.Contains("DA_Ash"))
                            {
                                material.SetTexture("_BaseMap", atlas);
                                material.SetTextureScale("_BaseMap", Vector2.one);
                                material.SetFloat("_BumpScale", .01f);
                            }
                _blackroom = DeadAirBlackroom.Attach(_anchor, transform, venue.transform, Radius);
                _readability.BindVenue(venue, atlas, _blackroom != null);
                DeadAirAfterlife.Attach(_anchor, Radius, showBroadcastCells: false);
                _leaves = Find(venue.transform, "HatchLeaves");
            }
            else
            {
                var shell = Child("Backup curved venue", _anchor, Vector3.zero);
                _fallbackShell = shell.gameObject.AddComponent<MeshFilter>();
                _fallbackOpen = DeadAirHull.Build(Radius + .05f, openThroat: true);
                _fallbackClosed = DeadAirHull.Build(Radius + .05f);
                var renderer = shell.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _glow;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                Paint(renderer, new Color(.16f, .18f, .215f));
            }
            _boss = Child("Station engineer / flight root", _anchor, DeadAirFlight.Sample(DeadAirPhase.Carrier, 0d, false));
            if (bossArt != null)
            {
                var machine = Instantiate(bossArt, _boss, false);
                StripCollision(machine);
                DeadAirMaterials.Apply(machine);
                BindPortrait(machine.transform);
                _motion = machine.AddComponent<DeadAirMotion>();
                _motion.Bind(machine.transform, DeadAirFlight.BodyScale);
                _readability.BindBoss(machine, _portrait, _blackroom != null);
                _insets = DeadAirBossInsets.Attach(machine);
                var crt = Find(machine.transform, "CRT_Active");
                _signals = crt != null ? crt.GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>();
            }
            else
            {
                var machine = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                machine.name = "Backup timing core";
                machine.transform.SetParent(_boss, false);
                machine.transform.localScale = Vector3.one * (1.65f * DeadAirFlight.BodyScale);
                StripCollision(machine);

                var mesh = machine.GetComponent<Renderer>();
                mesh.sharedMaterial = _glow;
                _signals = new[] { mesh };
                _target = machine.transform;
            }
            if (_target == null) _target = _boss;

            _shutters = Child("Spherical sweep shutter", _anchor, Vector3.zero);
            // The safe zone is bounded by two constant chalk lines. Sparse red diagonals
            // on the outsides indicate the danger side without ever masking the arena.
            var rails = new Color(.68f, .655f, .595f);
            var marks = new Color(.48f, .16f, .084f);
            foreach (var side in new[] { -1f, 1f })
            {
                var edge = side * SafeDot;
                var rail = Band(side < 0f ? "Ivory / left safety rail" : "Ivory / right safety rail",
                    _shutters, edge - RailHalfWidth, edge + RailHalfWidth, Radius - .035f, 1, 120);
                Paint(rail, rails);
                Paint(Hatches(side < 0f ? "Red / left danger hatches" : "Red / right danger hatches", side), marks);
            }
            _shutters.gameObject.SetActive(false);
            _discharge = new DeadAirDischarge(_anchor);

            _wash = Child("Cold monitor bounce", _boss, Vector3.up).gameObject.AddComponent<Light>();
            _wash.type = LightType.Point;
            _wash.range = _blackroom == null ? 12.5f : 5.2f;
            _wash.shadows = LightShadows.None;
            _wash.intensity = _blackroom == null ? 2.15f : .45f;
            _wash.color = new Color(.35f, .62f, 1f);
            _rim = Child("Neon broadcast rim", _anchor, new Vector3(3.2f, 1.4f, -3f)).gameObject.AddComponent<Light>();
            _rim.type = LightType.Point;
            _rim.range = _blackroom == null ? 8.8f : 5.5f;
            _rim.shadows = LightShadows.None;
            _rim.intensity = _blackroom == null ? 1.05f : .28f;
            _rim.color = new Color(.48f, .38f, .68f);
            AddVenuePracticals();
            if (art != null)
            {
                _stageLighting = DeadAirStageLighting.Attach(_anchor, Radius, _blackroom != null);
                if (_blackroom == null) _rave = DeadAirRave.Attach(_anchor, Radius);
                else
                {
                    var before = DeadAirNightclub.Sample(DeadAirPhase.Carrier, 0d, true, 0f, default);
                    MixNight(in before);
                    _readability?.MixNight(in before);
                }
            }
            Hatch(true);
        }

        private void BindPortrait(Transform machine)
        {
            _visualCore = Find(machine, "BeatTarget");
            _portraitFront = Find(machine, "FrontAnchor");
            var core = _visualCore != null ? _visualCore.position : _boss.position;
            _portraitRest = _boss.InverseTransformPoint(core);
            _portrait = Child("DEAD AIR / observer-facing presentation", _boss, _portraitRest);
            _target = Child("Authoritative rhythm core", _boss, _portraitRest);
            machine.SetParent(_portrait, true);
            // Size the visible model around the glass rather than the flight root:
            // no camera zoom, root translation, DSP or observer-facing axis change.
            _portrait.localScale = Vector3.one * DeadAirFlight.BodyScale;
            if (_portraitFront == null) return;

            var legacy = Vector3.ProjectOnPlane(_boss.InverseTransformPoint(_portraitFront.position), Vector3.up);
            if (legacy.sqrMagnitude > .025f) _facingYaw = Vector3.SignedAngle(Vector3.forward, legacy, Vector3.up);
            var toward = _portrait.InverseTransformDirection(_portraitFront.position - core).normalized;
            if (toward.sqrMagnitude < .5f) return;
            var platter = Find(machine, "Turntable_L");
            var deck = Find(machine, "Deck_L");
            var up = platter != null && deck != null
                ? _portrait.InverseTransformDirection(platter.position - deck.position)
                : Vector3.up;
            _authoredLook = Quaternion.LookRotation(toward, DeadAirPortrait.StableUp(toward, up, Vector3.right));
        }

        private void TurnPortrait(Vector3 eye, Vector3 viewUp, Vector3 viewHeading)
        {
            if (_portrait == null) return;
            _portraitObserver = eye;
            _portrait.localPosition = _portraitRest;
            // Track elapsed time between actual portrait samples, not the current
            // editor frame step (which can be much smaller after skipped frames).
            var now = Time.realtimeSinceStartupAsDouble;
            var step = _portraitSampleAt >= 0d ? Mathf.Clamp((float)(now - _portraitSampleAt), 0f, .08f) : 0f;
            _portraitSampleAt = now;
            var core = _boss.TransformPoint(_portraitRest + _portraitPoseOffset);
            _hasPortraitFacing = _portraitFrame.Follow(eye - core, viewUp, viewHeading, _anchor.up, _anchor.right,
                step, out _portraitFacing);
            if (_hasPortraitFacing)
                _portrait.rotation = _portraitFacing * Quaternion.Inverse(_authoredLook);
        }

        private void AlignVisibleCore()
        {
            if (_portrait == null || _visualCore == null) return;
            _portraitPoseOffset = _portrait.InverseTransformPoint(_visualCore.position);
            // Recover exactly where the original authored BeatTarget would sit
            // under the legacy yaw-only flight root, including its body pose.
            _target.localPosition = _portraitRest + _portraitPoseOffset;
            FinalizeThreatPose();
        }

        internal void FinalizeThreatPose()
        {
            if (_portrait == null || _visualCore == null) return;
            if (_hasPortraitFacing && _portraitFront != null)
            {
                var physicalForward = _portraitFront.position - _visualCore.position;
                var toEye = _portraitObserver - _target.position;
                if (physicalForward.sqrMagnitude > .01f && toEye.sqrMagnitude > .001f)
                    _portrait.rotation = Quaternion.FromToRotation(physicalForward, toEye.normalized) *
                        _portrait.rotation;
            }
            // Wind-up and recoil can articulate after the score pose. Correct the
            // ART only. Never replace the attack origin, animation offset or hit point.
            _portrait.position += _target.position - _visualCore.position;
        }

        private void AddVenuePracticals()
        {
            // Fixed shell lamps reveal the Blender galleries without flashing the room
            // or having the hazard wave occlude the boss as it crosses the arena.
            for (var index = 0; index < 6; ++index)
            {
                var angle = index * Mathf.PI / 3f + .27f;
                var position = new Vector3(Mathf.Cos(angle) * 11.6f, index % 2 == 0 ? 8f : -5.7f, Mathf.Sin(angle) * 11.6f);
                if (_blackroom != null) position = DeadAirBlackroom.HousePosition(index);
                var practical = Child("Acoustic bay bounce " + index, _anchor, position).gameObject.AddComponent<Light>();
                practical.type = LightType.Point;
                practical.shadows = LightShadows.None;
                practical.range = _blackroom == null ? 17f : index < 2 ? 7.5f : 5.7f;
                practical.intensity = HouseLevel(index);
                practical.color = index % 2 == 0 ? new Color(.57f, .66f, .88f) : new Color(.89f, .74f, .61f);
                _house[index] = practical;
            }
        }

        internal void Hatch(bool open)
        {
            if (_leaves != null) _leaves.gameObject.SetActive(!open);
            _blackroom?.Hatch(open);
            if (_fallbackShell != null) _fallbackShell.sharedMesh = open ? _fallbackOpen : _fallbackClosed;
            _ingress.Seal(!open);
        }

        internal bool TestCore(Ray aim)
        {
            var offset = TargetPoint - aim.origin;
            var forward = Vector3.Dot(offset, aim.direction);
            return forward > .3f && (offset - aim.direction * forward).sqrMagnitude <=
                DeadAirFlight.CoreHitRadius * DeadAirFlight.CoreHitRadius;
        }

        internal void Signal(Vector3 eye, Vector3 viewUp, Vector3 viewHeading, DeadAirPhase phase, double phaseSeconds,
            float beatPhase, bool cue, bool silent, int stems, bool reduced, float impulse,
            float bridge = 0f, DeadAirPhase incoming = default, bool approach = false, double? beamSeconds = null)
        {
            var dt = Time.unscaledDeltaTime;
            // Preshow animates the DJ rig at the first mooring. The real flight
            // pattern and its hit geometry still begin at the combat downbeat.
            _boss.localPosition = DeadAirFlight.Glide(phase, approach ? 0d : phaseSeconds, reduced, bridge, incoming);
            if (!approach && _stageMoves != null && bridge <= 0f)
            {
                var wanted = _stageMoves.MoveFlight(_boss.position, Center);
                if ((wanted - _boss.position).sqrMagnitude > 1e-10f)
                    _boss.position = Center + Vector3.ClampMagnitude(wanted - Center, DeadAirFlight.MaxRootRadius);
            }
            // Retain original yaw for rhythm hit geometry and immutable world
            // attacks. Only the rig underneath its presentation pivot can pitch.
            var flat = Vector3.ProjectOnPlane(_boss.position - eye, _anchor.up);
            if (flat.sqrMagnitude > .45f)
            {
                var heading = Quaternion.LookRotation(-flat, _anchor.up) * Quaternion.Euler(0f, -_facingYaw, 0f);
                _boss.rotation = Quaternion.RotateTowards(_boss.rotation, heading, 110f * Mathf.Min(.05f, dt));
            }
            TurnPortrait(eye, viewUp, viewHeading);

            var baseColor = phase switch
            {
                DeadAirPhase.Carrier => new Color(.35f, .93f, 1.22f),
                DeadAirPhase.Blackout => new Color(1.0f, .51f, .36f),
                _ => new Color(.36f, 1.02f, .93f)
            };
            if (_motion != null)
                _motion.Present(phase, phaseSeconds, beatPhase, cue, silent, stems, eye, reduced, impulse, bridge, incoming);
            AlignVisibleCore();
            if (_motion == null || _motion.DisplayCount == 0)
            {
                var factor = 1f + impulse * 1.6f;
                var pulse = cue && beatPhase < .29f;
                var active = pulse ? (silent ? new Color(1.2f, .88f, .48f) : Color.white) * 2.15f : baseColor;
                foreach (var renderer in _signals)
                    Paint(renderer, active * factor, phase == DeadAirPhase.Carrier || phase == DeadAirPhase.Blackout && !silent ? _eye : _wave);
            }
            _readability?.Present(eye);
            var night = DeadAirNightclub.Sample(phase,phaseSeconds,reduced,bridge,incoming,beamSeconds);
            if (_blackroom != null && _insets != null) _insets.PresentNight(in night);
            else _insets?.Present(phase, phaseSeconds, beatPhase, reduced, bridge, incoming);
            var danger = !approach && CurrentAttackSharesTheStage();
            _stageLighting?.Present(eye, phase, phaseSeconds, beatPhase, cue, silent, stems, reduced,
                danger, bridge, incoming, TargetPoint, night, clearCombatPortrait: !approach);
            var show = DeadAirRave.Score(phase, phaseSeconds, silent, stems, reduced, danger, bridge);
            _rave?.Present(show, TargetPoint, eye);
            if (_blackroom != null)
            {
                _blackroom.Present(in night);
                MixNight(in night);
                _readability?.MixNight(in night);
                if (!_dischargeOnSongClock) _discharge?.Present(Time.unscaledTimeAsDouble);
                return;
            }
            if (_rave != null)
            {
                MixHouse(show, reduced, danger, dt);
                _readability?.SetCurtain(show.Baton.Hush);
            }
            // Keep the neutral photographic boss rig. The small body wash
            // follows the act instead of tinting or flashing the camera.
            var nextWash = Color.Lerp(new Color(.65f, .63f, .74f), baseColor, .28f);
            nextWash = Color.Lerp(nextWash, show.Echo, show.Accent * .31f);
            _wash.color = Color.Lerp(_wash.color, nextWash, 1f - Mathf.Exp(-dt * 1.2f));
            var intensity = phase == DeadAirPhase.Reprise ? 1.6f + stems * .18f : 2.15f;
            _wash.intensity = Mathf.Lerp(_wash.intensity, intensity + show.Accent * .82f,
                1f - Mathf.Exp(-dt * (reduced ? 1.8f : 7f)));
            if (!_dischargeOnSongClock) _discharge?.Present(Time.unscaledTimeAsDouble);
        }

        private void MixNight(in DeadAirNightclub.Look look)
        {
            for (var i = 0; i < _house.Length; i++)
            {
                var lamp = _house[i];
                if (lamp == null) continue;
                lamp.color = look.PracticalTint(i);
                lamp.intensity = look.Practical(i);
            }
            _wash.color = Color.Lerp(new Color(.45f,.52f,.63f), look.Echo, .30f);
            _rim.color = look.Key;
        }

        private float HouseLevel(int i) => _blackroom == null ? (i % 2 == 0 ? 2.3f : 1.65f) :
            (i < 2 ? 3.75f : i < 4 ? 1.62f : 2.50f);

        private void MixHouse(in DeadAirRave.Phrase phrase, bool reduced, bool danger, float dt)
        {
            var smooth = 1f - Mathf.Exp(-Mathf.Max(0f,dt) * 4.7f);
            for (var i = 0; i < _house.Length; i++)
            {
                var lamp = _house[i];
                if (lamp == null) continue;
                var even = (i & 1) == 0;
                var neutral = even ? new Color(.57f,.66f,.88f) : new Color(.89f,.74f,.61f);
                var ink = even ? phrase.Key : phrase.Echo;
                float mix = reduced ? .08f : danger ? .22f : .52f;
                lamp.color = Color.Lerp(lamp.color,Color.Lerp(neutral,ink,mix),smooth);
                var measure = Mathf.Cos((phrase.Beat*.25f - i/6f)*Mathf.PI*2f);
                var sweep = phrase.Baton;
                var gain = reduced ? .93f : danger ? .94f :
                    .79f + phrase.Accent*(.16f+.15f*measure) - .38f*sweep.Hush;
                if (!reduced && !danger)
                    gain += sweep.Power*.27f*Mathf.SmoothStep(0f,1f,1f-Mathf.Abs(sweep.Travel*1.52f-.26f-i*.16f));
                lamp.intensity = Mathf.Lerp(lamp.intensity,HouseLevel(i)*gain,smooth);
            }
        }

        private bool CurrentAttackSharesTheStage()
        {
            // Read only: the attack actor owns threat history. Its live, first forecast
            // renderer is set for every ring / bolt warning; never guess from song time.
            if (_stageThreats == null) TryGetComponent(out _stageThreats);
            if (_stageThreats == null && _stageForecast == null)
                _stageForecast = Find(transform, "DEAD AIR / Firing instruments")?.Find("Forecast shell 1")?.GetComponent<LineRenderer>();
            return _stageMoves != null && _stageMoves.Visible ||
                _stageThreats != null && _stageThreats.PhraseBusy ||
                _stageForecast != null && _stageForecast.enabled && _stageForecast.gameObject.activeInHierarchy;
        }

        internal void Beam(Vector3 from, Vector3 to, bool hit, bool reduced = false, bool silent = false, double songTime = double.NaN)
        {
            _dischargeOnSongClock = !double.IsNaN(songTime);
            _discharge?.Fire(from, to, hit, reduced, silent, _dischargeOnSongClock ? songTime : Time.unscaledTimeAsDouble);
        }

        internal void PresentDischarge(double songTime)
        {
            if (_dischargeOnSongClock) _discharge?.Present(songTime);
        }

        internal void BeginSweep(Vector3 capsuleCenter, DeadAirPhase phase, long strike)
        {
            var radial = (capsuleCenter - Center).normalized;
            var tangent = Vector3.Cross(_anchor.up, radial);
            if (tangent.sqrMagnitude < .04f) tangent = Vector3.ProjectOnPlane(_anchor.right, radial);
            tangent.Normalize();
            if ((strike / 4) % 2 == 0) tangent = -tangent;
            // Shift left/right without demanding inversion. A full two-second warning
            // always leaves a short walk to the white stripe from the sampled position.
            var aim = SafeAngle + (phase == DeadAirPhase.Carrier ? .095f : .155f);
            _normal = tangent * Mathf.Cos(aim) + radial * Mathf.Sin(aim);
            _shutters.rotation = Quaternion.FromToRotation(Vector3.up, _normal);
        }

        internal bool Safe(Vector3 point) => Mathf.Abs(Vector3.Dot((point - Center).normalized, _normal)) <= SafeDot;

        internal void Shutters(bool visible)
        {
            if (visible == _shuttersVisible) return;
            _shuttersVisible = visible;
            _shutters.gameObject.SetActive(visible);
        }

        // Surface area is linear in y on a unit sphere. Hatches only occupy their
        // angular duty cycle, so even this conservative bounding-box estimate is <2%.
        internal static float SweepPaintCoverage =>
            2f * RailHalfWidth + HatchDepth * (HatchCount * HatchAngle / (2f * Mathf.PI));

        private Renderer Hatches(string name, float side)
        {
            var root = Child(name, _shutters, Vector3.zero).gameObject;
            var filter = root.AddComponent<MeshFilter>();
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = _glow;
            var vertex = new Vector3[HatchCount * 4];
            var triangles = new int[HatchCount * 6];
            for (var i = 0; i < HatchCount; i++)
            {
                var angle = i * (2f * Mathf.PI / HatchCount);
                var from = side * (SafeDot + .022f);
                var to = from + side * HatchDepth;
                var j = i * 4;
                vertex[j] = At(angle, from);
                vertex[j + 1] = At(angle + HatchAngle, from);
                vertex[j + 2] = At(angle + .042f, to);
                vertex[j + 3] = At(angle + HatchAngle + .042f, to);
                var k = i * 6;
                triangles[k] = j;
                triangles[k + 1] = side > 0f ? j + 1 : j + 2;
                triangles[k + 2] = side > 0f ? j + 2 : j + 1;
                triangles[k + 3] = j + 3;
                triangles[k + 4] = side > 0f ? j + 2 : j + 1;
                triangles[k + 5] = side > 0f ? j + 1 : j + 2;
            }

            var mesh = new Mesh { name = "DEAD AIR / " + name, vertices = vertex, triangles = triangles };
            mesh.RecalculateNormals();
            filter.sharedMesh = mesh;
            return renderer;

            Vector3 At(float angle, float y)
            {
                var radius = Radius - .04f;
                var horizontal = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                return new Vector3(horizontal * Mathf.Cos(angle), y, horizontal * Mathf.Sin(angle)) * radius;
            }
        }

        private Renderer Band(string name, Transform parent, float from, float to, float radius, int rows, int columns)
        {
            var root = Child(name, parent, Vector3.zero).gameObject;
            var filter = root.AddComponent<MeshFilter>();
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = _glow;
            var vertex = new Vector3[(rows + 1) * (columns + 1)];
            var indices = new int[rows * columns * 6];
            var i = 0;
            for (var r = 0; r <= rows; r++)
            {
                var y = Mathf.Lerp(from, to, r / (float)rows);
                var w = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                for (var c = 0; c <= columns; c++)
                {
                    var theta = c * (2f * Mathf.PI / columns);
                    var a = r * (columns + 1) + c;
                    vertex[a] = new Vector3(w * Mathf.Cos(theta), y, w * Mathf.Sin(theta)) * radius;
                    if (r >= rows || c >= columns) continue;
                    var b = a + columns + 1;
                    // Inward-facing triangles.
                    indices[i++] = a; indices[i++] = a + 1; indices[i++] = b;
                    indices[i++] = b; indices[i++] = a + 1; indices[i++] = b + 1;
                }
            }

            var mesh = new Mesh { name = "DEAD AIR / " + name, vertices = vertex, triangles = indices };
            mesh.RecalculateNormals();
            filter.sharedMesh = mesh;
            return renderer;
        }

        private void Paint(Renderer renderer, Color color, Texture2D map = null)
        {
            _ink.Clear();
            _ink.SetColor(s_base, color);
            _ink.SetColor(s_emission, color * .8f);
            if (map != null)
            {
                _ink.SetTexture("_BaseMap", map);
                _ink.SetTexture("_EmissionMap", map);
            }
            renderer.SetPropertyBlock(_ink);
        }

        private static void StripCollision(GameObject item)
        {
            foreach (var collider in item.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        }

        private static Transform Find(Transform parent, string name)
        {
            foreach (var node in parent.GetComponentsInChildren<Transform>(true))
                if (node.name == name) return node;
            return null;
        }

        private static Transform Child(string name, Transform parent, Vector3 local)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = local;
            return child;
        }

        private void OnDestroy()
        {
            _blackroom?.Dispose();
            _rave?.Dispose();
            _stageLighting?.Dispose();
            _discharge?.Dispose();
            if (_shutters != null)
                foreach (var filter in _anchor.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh != null && filter.sharedMesh.name.StartsWith("DEAD AIR / ")) Destroy(filter.sharedMesh);
            if (_glow != null) Destroy(_glow);
            if (_fallbackOpen != null) Destroy(_fallbackOpen);
            if (_fallbackClosed != null) Destroy(_fallbackClosed);
        }
    }
}

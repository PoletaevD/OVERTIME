using UnityEngine;

namespace Overtime
{
    // Presentation only. The encounter owns time, the hit target, warning windows,
    // pulses and returned stems. An absolute sample is independent of frame rate.
    internal sealed class DeadAirMotion : MonoBehaviour
    {
        private static readonly int s_frame = Shader.PropertyToID("_DAFrame");
        private static readonly int s_bridge = Shader.PropertyToID("_DABridge");
        internal const float BridgeLength = (float)DeadAirBeatGrid.BridgeSeconds;
        private static readonly int s_signal = Shader.PropertyToID("_DASignal");
        private static readonly int s_aim = Shader.PropertyToID("_DAAim");
        private static readonly int s_channel = Shader.PropertyToID("_DAChannel");
        private static readonly int s_plate = Shader.PropertyToID("_DAPlate");
        private static readonly int s_hasPlate = Shader.PropertyToID("_DAHasPlate");
        private static readonly string[] s_lenses = { "CRT_Active", "CRT_L_Raster", "CRT_R_Raster" };
        private static readonly string[] s_legacyLenses = { "CRT_Header_Raster", "CRT_Basement_Raster" };
        private static readonly string[] s_artPlateSuffix = { "Eye", "L", "R" };
        private const int BlankPort = 5;
        private Material _phosphor;
        private MaterialPropertyBlock _ink;
        private readonly Screen[] _screens = new Screen[s_lenses.Length];
        private readonly Screen[] _coveredLenses = new Screen[s_legacyLenses.Length];
        private readonly Desk[] _desks = new Desk[2];
        private Transform _body, _face, _opticPlate, _frontMarker, _target;
        private Vector3 _basePosition, _modelUp, _modelForward, _modelRight;
        private Quaternion _baseRotation, _eyeBaseRotation;
        private bool _ready;
        private float _gestureScale = 1f;
        internal int DisplayCount { get; private set; }
        internal int DeckCount { get; private set; }
        internal Vector2 Gaze { get; private set; }
        internal float BridgeProgress { get; private set; }

        internal void Bind(Transform rig, float gestureScale = 1f)
        {
            if (_ready || rig == null) return;
            _gestureScale = gestureScale;
            _body = Find(rig, "BodyRoot");
            if (_body == null) return;
            _ready = true;
            _ink = new MaterialPropertyBlock();
            _basePosition = _body.localPosition;
            _baseRotation = _body.localRotation;
            _face = Find(rig, "ScreenPivot");
            _target = Find(rig, "BeatTarget");
            _frontMarker = Find(rig, "FrontAnchor");
            _opticPlate = Find(rig, "EyeFocusPivot");
            if (_opticPlate != null) _eyeBaseRotation = _opticPlate.localRotation;

            var turntable = Find(rig, "Turntable_L");
            var deck = Find(rig, "Deck_L");
            var up = turntable != null && deck != null ? (turntable.position - deck.position).normalized : _body.up;
            if (up.sqrMagnitude < .5f) up = _body.up;
            var guess = _frontMarker != null && _target != null ? (_frontMarker.position - _target.position).normalized : -_body.forward;
            var front = Vector3.ProjectOnPlane(guess, up).normalized;
            if (front.sqrMagnitude < .5f) front = -_body.forward;
            var r = Find(rig, "Shoulder_R");
            var l = Find(rig, "Shoulder_L");
            var right = Vector3.Cross(front, up).normalized;
            if (r != null && l != null && Vector3.Dot(right, r.position - l.position) < 0f) right = -right;
            _modelUp = _body.InverseTransformDirection(up);
            _modelForward = _body.InverseTransformDirection(front);
            _modelRight = _body.InverseTransformDirection(right);

            _desks[0] = new Desk(rig, "L");
            _desks[1] = new Desk(rig, "R");
            foreach (var arm in _desks) if (arm.Ready) DeckCount++;
            var shader = Resources.Load<Shader>("DeadAir/DeadAir Phosphor");
            if (shader == null || !shader.isSupported) return; // still poses the imported rig
            _phosphor = new Material(shader) { name = "DEAD AIR / recorded phosphor", hideFlags = HideFlags.HideAndDontSave };
            _phosphor.SetFloat("_DAPhosphorGain", DeadAirNightclub.PhosphorGain);
            for (var i = 0; i < _screens.Length; i++)
            {
                var glass = Find(rig, s_lenses[i]);
                if (glass == null || !glass.TryGetComponent<Renderer>(out var draw)) continue;
                // Exact renderer binding: all surrounding plastic, text and captive
                // screws retain the original Blender materials.
                _screens[i] = new Screen(draw, i, _phosphor);
                DisplayCount++;
            }
            // Old FBX files include two additional monitors. A sealed dark lens keeps
            // their physical shell and reflections from clipping, without extra feeds.
            for (var i = 0; i < _coveredLenses.Length; i++)
            {
                var oldGlass = Find(rig, s_legacyLenses[i]);
                if (oldGlass == null || !oldGlass.TryGetComponent<Renderer>(out var draw)) continue;
                var cover = _coveredLenses[i] = new Screen(draw, BlankPort, _phosphor);
                cover.Paint(_ink, default, default, default, 0);
            }
        }

        // All timing inputs come from the authoritative DSP transport. The driver
        // does not call while paused/focus is lost, so pose and scan freeze together.
        internal void Present(DeadAirPhase phase, double phaseSeconds, float beatPhase, bool cue, bool silent,
            int stems, Vector3 eyeWorld, bool reducedMotion, float hitImpulse, float bridge = 0f, DeadAirPhase incoming = default)
        {
            if (!_ready) return;
            var changing = incoming is DeadAirPhase.Blackout or DeadAirPhase.Reprise && incoming > phase;
            bridge = changing ? Mathf.Clamp01(bridge) : 0f;
            // End matches a regular incoming t=0 sample, including the phase-III
            // NO SIGNAL and its dipped posture. A skipped frame never owns state.
            BridgeProgress = bridge;
            if (changing && bridge >= 1f)
            {
                phase = incoming;
                phaseSeconds = 0d;
                stems = 0;
                beatPhase = 0f;
                cue = DeadAirBeatGrid.IsCue(phase, 0);
                silent = false;
                hitImpulse = 0f;
                changing = false;
            }
            stems = Mathf.Clamp(stems, 0, 3);
            var score = new Score(phase, phaseSeconds, stems, reducedMotion, hitImpulse);
            var handover = changing ? new Bridge(score, incoming, bridge) : default;
            ApplyBody(score, handover);
            var up = _body.TransformDirection(_modelUp);
            var front = _body.TransformDirection(_modelForward);
            var right = _body.TransformDirection(_modelRight);
            // The arm gesture belongs to the source choreography until the
            // handover takes weight. Apply a smooth release, and ease in from
            // the neutral incoming pose rather than snapping at song sample zero.
            var sourceSeconds = changing ? phaseSeconds - BridgeLength * bridge : phaseSeconds;
            var stage = DeadAirRave.CueBreak(phase,(float)(sourceSeconds/DeadAirBeatGrid.SecondsPerBeat(phase)),0f,reducedMotion);
            var arrival = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.16f,(float)sourceSeconds));
            var pass = changing ? 1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.40f,bridge)) : 1f;
            var flourish = stage.Power * arrival * pass;
            _desks[0].Apply(score, handover, true, up, front, right, _gestureScale, flourish);
            _desks[1].Apply(score, handover, false, up, front, right, _gestureScale, flourish);

            var center = _face != null ? _face.position : _body.position;
            if (_frontMarker != null && _target != null)
                front = (_frontMarker.position - _target.position).normalized;
            var gaze = eyeWorld - center;
            var depth = Mathf.Max(.65f, Vector3.Dot(gaze, front));
            // No mechanical look behind itself. The pupil tracks even while shooting
            // from a wall; the aimable center remains the center of the CRT glass.
            var attention = Mathf.SmoothStep(0f, 1f, depth / 2.5f);
            var pupilX = Mathf.Clamp(Vector3.Dot(gaze, right) / (depth + .5f), -.72f, .72f) * attention;
            var pupilY = Mathf.Clamp(Vector3.Dot(gaze, up) / (depth + .5f), -.58f, .58f) * attention;
            // The engineer glances down at the deck during the handover, rather
            // than keeping the eye locked on the crosshair through the dip.
            if (handover.Active)
            {
                pupilX = Mathf.Lerp(pupilX, -.33f, handover.Fader * .82f);
                pupilY = Mathf.Lerp(pupilY, -.49f, handover.Fader * .86f);
            }
            Gaze = new Vector2(pupilX, pupilY);
            if (_opticPlate != null)
                _opticPlate.localRotation = _eyeBaseRotation * Quaternion.Euler(-pupilY * 10f, pupilX * 13f, 0f);

            var picture = new Vector4((int)phase, stems, Mathf.Repeat(beatPhase, 1f), (float)score.BeatInBar / 4f);
            var signal = new Vector4(score.Elapsed % 128f, silent ? 1f : 0f, cue ? 1f : 0f, score.Hit);
            var look = new Vector4(pupilX, pupilY, reducedMotion ? 1f : 0f, score.Restore);
            var relay = handover.Active ? new Vector4(handover.Progress, (int)incoming, handover.Dip, handover.Transfer) : default;
            foreach (var port in _screens) port?.Paint(_ink, picture, signal, look, (int)phase - 1, relay);
        }

        private void ApplyBody(in Score score, in Bridge bridge)
        {
            _body.localPosition = _basePosition;
            _body.localRotation = _baseRotation;
            BodyCue(score, out var shift, out var angles);
            if (bridge.Active)
            {
                BodyCue(bridge.Next, out var reset, out var nextAngle);
                shift = Vector3.Lerp(shift, reset, bridge.Transfer);
                angles = Vector3.Lerp(angles, nextAngle, bridge.Transfer);
                shift += new Vector3(-.072f, -.34f, .115f) * (bridge.Dip * score.Quiet);
                angles += new Vector3(-11f, -2.6f, -5.3f) * (bridge.Dip * score.Quiet);
            }
            var up = _body.TransformDirection(_modelUp);
            var front = _body.TransformDirection(_modelForward);
            var right = _body.TransformDirection(_modelRight);
            _body.position += (right * shift.x + up * shift.y + front * shift.z) * _gestureScale;
            _body.rotation = Quaternion.AngleAxis(angles.z, front) *
                Quaternion.AngleAxis(angles.x, right) *
                Quaternion.AngleAxis(angles.y, up) * _body.rotation;
        }

        private static void BodyCue(in Score score, out Vector3 shift, out Vector3 angles)
        {
            // Weight drops onto each kick, then crosses left/right on alternate beats.
            // The score clock drives the body even during silent gun cues.
            var step = Mathf.Sin(score.Beat * Mathf.PI);
            var down = .5f + .5f * Mathf.Cos(score.Beat * Mathf.PI * 2f);
            var lift = -.16f * down + .075f * score.Punch;
            var drop = score.Phase == DeadAirPhase.Reprise ? -.27f * (1f - score.Energy) : 0f;
            var side = Mathf.Sin(score.Beat * .785398f);
            var amplitude = score.Lean * score.Quiet;
            shift = new Vector3(.19f * amplitude * step + .05f * amplitude * side, drop + lift * score.Quiet, 0f);
            angles = new Vector3((-3.9f * score.Punch + 5.2f * score.Hit) * amplitude,
                Mathf.Sin(score.Beat * 1.570796f) * 4.8f * amplitude, (step * 7.2f + side * 2.8f) * amplitude);
        }

        internal static float BridgeDeckAngle(DeadAirPhase phase, DeadAirPhase incoming, float seconds, float progress,
            bool left, int stems, bool reduced)
        {
            progress = Mathf.Clamp01(progress);
            var startSeconds = Mathf.Max(0f, seconds - progress * BridgeLength);
            var oldBeat = startSeconds / (float)DeadAirBeatGrid.SecondsPerBeat(phase);
            var opening = DeckAngle(oldBeat, startSeconds, left, phase, stems, reduced);
            var end = DeckAngle(0f, 0f, left, incoming, 0, reduced);
            var clockScale = (left ? 1f : -1f) * (reduced ? .43f : 1f);
            var idleSpin = (phase == DeadAirPhase.Blackout ? 268f : 205f) * clockScale;
            const float brakes = .46f;
            const float winding = .60f;
            var held = opening + idleSpin * BridgeLength * brakes * .5f;
            if (progress < brakes)
            {
                var t = progress / brakes;
                // Integral of constant deceleration. The plate really comes to rest.
                return Mathf.Repeat(Mathf.Lerp(opening, held, t * (2f - t)), 360f);
            }
            if (progress <= winding) return Mathf.Repeat(held, 360f);
            var ramp = Mathf.InverseLerp(winding, 1f, progress);
            var sweep = Mathf.DeltaAngle(held, end);
            var nextSpin = (incoming == DeadAirPhase.Blackout ? 268f : 205f) * clockScale;
            var step = ramp * ramp * (3f - 2f * ramp);
            var slope = ramp * ramp * (ramp - 1f);
            return Mathf.Repeat(held + sweep * step + nextSpin * BridgeLength * (1f - winding) * slope, 360f);
        }

        private readonly struct Bridge
        {
            internal readonly bool Active;
            internal readonly float Progress, Transfer, Dip, Fader;
            internal readonly Score Next;
            internal Bridge(in Score score, DeadAirPhase incoming, float progress)
            {
                Active = true;
                Progress = progress;
                Transfer = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f, .97f, progress));
                var arc = Mathf.Sin(progress * Mathf.PI);
                Dip = arc * arc;
                Fader = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.13f, .43f, progress)) *
                    (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.61f, .89f, progress)));
                Next = new Score(incoming, 0d, 0, score.Quiet < .5f, 0f);
            }
        }

        internal static float DeckAngle(float beat, float elapsed, bool left, DeadAirPhase phase, int stems, bool reduced)
        {
            var reverse = left ? 1f : -1f;
            var offset = left ? 13f : 117f;
            var stableSpin = (phase == DeadAirPhase.Blackout ? 268f : 205f) * elapsed;
            // Scrub never accumulates or pushes the playhead. At both ends of a
            // scratch the authored vinyl meets its ordinary angular position.
            var local = Mathf.Repeat(beat + (left ? 0f : 2f), 4f);
            var scratch = Mathf.Sin(local * Mathf.PI * 3f) * Bump(local, 1.30f, .48f) *
                (phase == DeadAirPhase.Blackout ? 78f : phase == DeadAirPhase.Reprise && stems == 0 ? 9f : 47f);
            return Mathf.Repeat(offset + (stableSpin + scratch) * reverse * (reduced ? .43f : 1f), 360f);
        }

        private static float Bump(float n, float center, float width) =>
            1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(n - center) / width);

        private readonly struct Score
        {
            internal readonly DeadAirPhase Phase;
            internal readonly int Stems;
            internal readonly float Elapsed, Beat, BeatInBar, Punch, Quiet, Lean, Hit, Energy, Restore;
            internal Score(DeadAirPhase phase, double seconds, int stems, bool reduced, float impulse)
            {
                Phase = phase;
                Stems = stems;
                Elapsed = (float)System.Math.Max(0d, seconds);
                Beat = (float)(Elapsed / DeadAirBeatGrid.SecondsPerBeat(phase));
                BeatInBar = Mathf.Repeat(Beat, 4f);
                Punch = Bump(Mathf.Repeat(Beat + .04f, 1f), .04f, .26f);
                Energy = phase == DeadAirPhase.Reprise ? Mathf.Lerp(.11f, 1f, stems / 3f) : 1f;
                Restore = phase == DeadAirPhase.Reprise ? stems / 3f : 1f;
                Lean = (phase == DeadAirPhase.Blackout ? 1.23f : 1f) * Energy;
                Quiet = reduced ? .26f : 1f;
                Hit = Mathf.Clamp01(impulse);
            }
        }

        private sealed class Desk
        {
            private readonly Joint _shoulder, _elbow, _wrist, _needle, _record;
            private readonly Transform _deck;
            private readonly Vector3 _wristFromDesk;
            internal bool Ready => _deck != null && _record.Node != null && _shoulder.Node != null &&
                _elbow.Node != null && _wrist.Node != null;

            internal Desk(Transform rig, string suffix)
            {
                _shoulder = new Joint(Find(rig, "Shoulder_" + suffix));
                _elbow = new Joint(Find(rig, "Elbow_" + suffix));
                _wrist = new Joint(Find(rig, "Wrist_" + suffix));
                _needle = new Joint(Find(rig, "Needle_" + suffix));
                _record = new Joint(Find(rig, "Turntable_" + suffix));
                _deck = Find(rig, "Deck_" + suffix);
                if (Ready) _wristFromDesk = _deck.InverseTransformPoint(_wrist.Node.position);
            }

            internal void Apply(in Score score, in Bridge bridge, bool left, Vector3 up, Vector3 front,
                Vector3 right, float gestureScale, float release)
            {
                if (_record.Node != null)
                {
                    _record.Reset();
                    var angle = bridge.Active
                        ? BridgeDeckAngle(score.Phase, bridge.Next.Phase, score.Elapsed, bridge.Progress, left, score.Stems, score.Quiet < .5f)
                        : DeckAngle(score.Beat, score.Elapsed, left, score.Phase, score.Stems, score.Quiet < .5f);
                    _record.Turn(up, angle);
                }
                HandCue(score, left, out var reach, out var wrist, out var needle);
                if (bridge.Active)
                {
                    HandCue(bridge.Next, left, out var nextReach, out var nextWrist, out var nextNeedle);
                    var fader = bridge.Fader * score.Quiet;
                    var weight = bridge.Dip * score.Quiet;
                    reach = Vector3.Lerp(reach, nextReach, bridge.Transfer);
                    wrist = Vector2.Lerp(wrist, nextWrist, bridge.Transfer);
                    needle = Vector2.Lerp(needle, nextNeedle, bridge.Transfer);
                    // The gate-hand crosses the inner side of its desk while the other
                    // rolls away from the stalled platter, with the original joint chain.
                    reach += left ? new Vector3(.228f, -.155f, .156f) * fader :
                        new Vector3(.126f, .174f, -.072f) * weight;
                    wrist += left ? new Vector2(-14f, -19f) * fader : new Vector2(17f, 15f) * weight;
                    needle += new Vector2(left ? -18f : 17f, -5f) * weight;
                }
                // The DJ cues the crowd with actual authored arm pivots;
                // do not touch the portrait, hit core or body position.
                var switchHand = Mathf.Sin(score.Beat*Mathf.PI) * .28f;
                var flourish = release * (.68f + (left ? -switchHand : switchHand));
                reach += new Vector3(left ? -.11f : .11f,.195f,.12f) * flourish;
                wrist += new Vector2(left ? -20f : 20f,-19f)*flourish;
                if (_needle.Node != null)
                {
                    _needle.Reset();
                    _needle.Turn(up, needle.x);
                    _needle.Turn(right, needle.y);
                }
                if (!Ready) return;

                _shoulder.Reset();
                _elbow.Reset();
                _wrist.Reset();
                var home = _deck.TransformPoint(_wristFromDesk);
                var tip = home + (right * reach.x + up * reach.y + front * reach.z) * gestureScale;
                AimTwoLinks(tip, right * (left ? -1f : 1f) + up * .58f);
                _wrist.Turn(up, wrist.x);
                _wrist.Turn(right, wrist.y);
            }

            private static void HandCue(in Score score, bool left, out Vector3 hand, out Vector2 wrist, out Vector2 needle)
            {
                var beat = Mathf.Repeat(score.Beat + (left ? 0f : 2f), 4f);
                var scratch = Bump(beat, 1.30f, .48f);
                var reach = Bump(beat, 1.37f, .84f);
                var knock = Bump(beat, .21f, .22f);
                var side = left ? -1f : 1f;
                var gain = score.Quiet * score.Energy;
                var sweep = .155f * Mathf.Sin(beat * 2f) * scratch + .12f * Mathf.Sin(beat * Mathf.PI * .5f);
                var raise = .255f * (1f - reach) + .18f * knock + .12f * score.Hit;
                var advance = .155f * reach - .10f * (1f - reach);
                hand = new Vector3(sweep - .11f * side * reach, raise - .068f * scratch, advance) * gain;
                wrist = new Vector2(side * (23f * scratch + 11f * Mathf.Sin(beat * .78f)),
                    17f * (1f - reach) - 13f * reach + 6.7f * knock) * gain;
                needle = new Vector2(side * (13f * scratch + Mathf.Sin(score.Beat * .78f) * 6f),
                    -5.5f * reach + score.Hit * 4f) * gain;
            }

            private void AimTwoLinks(Vector3 desired, Vector3 bias)
            {
                var a = _shoulder.Node.position;
                var b = _elbow.Node.position;
                var tip = _wrist.Node.position;
                var ul = Vector3.Distance(a, b);
                var ll = Vector3.Distance(b, tip);
                if (ul < .001f || ll < .001f || (desired - a).sqrMagnitude < .00001f) return;
                var axis = (desired - a).normalized;
                var d = Mathf.Clamp(Vector3.Distance(a, desired), Mathf.Abs(ul - ll) + .002f, ul + ll - .002f);
                var reach = (ul * ul + d * d - ll * ll) / (2f * d);
                var bend = Vector3.ProjectOnPlane((b - a).normalized + bias * .17f, axis).normalized;
                if (bend.sqrMagnitude < .5f) bend = Vector3.ProjectOnPlane(bias, axis).normalized;
                if (bend.sqrMagnitude < .5f) return;
                var elbowAt = a + axis * reach + bend * Mathf.Sqrt(Mathf.Max(0f, ul * ul - reach * reach));
                var endAt = a + axis * d;
                _shoulder.Node.rotation = Quaternion.FromToRotation(b - a, elbowAt - a) * _shoulder.Node.rotation;
                _elbow.Node.rotation = Quaternion.FromToRotation(_wrist.Node.position - _elbow.Node.position,
                    endAt - _elbow.Node.position) * _elbow.Node.rotation;
            }
        }

        private readonly struct Joint
        {
            internal readonly Transform Node;
            private readonly Quaternion _neutral;
            internal Joint(Transform node)
            {
                Node = node;
                _neutral = node != null ? node.localRotation : Quaternion.identity;
            }
            internal void Reset() => Node.localRotation = _neutral;
            internal void Turn(Vector3 axis, float degrees) => Node.rotation = Quaternion.AngleAxis(degrees, axis) * Node.rotation;
        }

        private sealed class Screen
        {
            private readonly Renderer _draw;
            private readonly Material _original;
            private readonly int _channel;
            private readonly Texture[] _plates = new Texture[3];
            internal Screen(Renderer draw, int channel, Material phosphor)
            {
                _draw = draw;
                _original = draw.sharedMaterial;
                _channel = channel;
                draw.sharedMaterial = phosphor;
                if (channel is 1 or 2)
                    for (var p = 0; p < _plates.Length; p++)
                        _plates[p] = Resources.Load<Texture2D>($"DeadAir/CRT/DA_CRT_{p+1:00}_{s_artPlateSuffix[channel]}");
            }

            internal void Paint(MaterialPropertyBlock block, Vector4 timing, Vector4 signal, Vector4 look, int phase, Vector4 bridge = default)
            {
                block.Clear();
                block.SetVector(s_frame, timing);
                block.SetVector(s_bridge, bridge);
                block.SetVector(s_signal, signal);
                block.SetVector(s_aim, look);
                block.SetFloat(s_channel, _channel);
                var plate = _plates[Mathf.Clamp(phase, 0, 2)];
                block.SetFloat(s_hasPlate, plate != null ? 1f : 0f);
                if (plate != null) block.SetTexture(s_plate, plate);
                _draw.SetPropertyBlock(block);
            }

            internal void Restore()
            {
                if (_draw == null) return;
                _draw.SetPropertyBlock(null);
                _draw.sharedMaterial = _original;
            }
        }

        private static Transform Find(Transform parent, string exact)
        {
            if (parent.name == exact) return parent;
            foreach (Transform child in parent)
            {
                var hit = Find(child, exact);
                if (hit != null) return hit;
            }
            return null;
        }

        // Cosmetic articulation after the normal authored score pose. Camera, clocks,
        // lock, collision and input never read this. No extra light or lens effect.
        internal void ThreatTell(DeadAirThreat kind, float progress, bool launched, bool reduced)
        {
            if (!_ready || kind == DeadAirThreat.None) return;
            var t = Mathf.Clamp01(progress);
            var signal = launched ? Mathf.Exp(-8f * progress) * .54f : Mathf.Sin(t * Mathf.PI * .83f);
            var weight = signal * (reduced ? .35f : 1f);
            var phrase = kind switch
            {
                DeadAirThreat.Echo => new Vector3(-7f, 4f, -9f),
                DeadAirThreat.Sector => new Vector3(3f, 0f, 16f),
                DeadAirThreat.Reverse => new Vector3(-13f, -7f, 5f),
                DeadAirThreat.Bass => new Vector3(8f, -2f, 5f),
                _ => new Vector3(-4f, 7f, -4f)
            };
            _body.localRotation *= Quaternion.Euler(phrase * weight);
            if (_opticPlate != null) _opticPlate.localRotation *= Quaternion.Euler(-phrase.x * .67f * weight, 0f, -phrase.z * .55f * weight);
        }

        private void OnDestroy()
        {
            foreach (var screen in _screens) screen?.Restore();
            foreach (var cover in _coveredLenses) cover?.Restore();
            if (_phosphor != null) Destroy(_phosphor);
        }
    }
}

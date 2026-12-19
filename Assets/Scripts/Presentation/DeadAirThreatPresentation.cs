using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Overtime
{
    internal sealed class DeadAirThreatPresentation : IDisposable
    {
        private const int Segments = 48;
        private static readonly Color Amber = new(1.46f, .52f, .09f);
        private static readonly Color Violet = new(.79f, .22f, 1.32f);
        private static readonly Color Ice = new(.52f, 1.11f, 1.02f);
        private static readonly int s_base = Shader.PropertyToID("_BaseColor");
        private readonly GameObject _root;
        private readonly Material _material;
        private readonly MaterialPropertyBlock _ink = new();
        private readonly LineRenderer[] _forecast, _wave, _undertow;
        private readonly DeadAirAcousticPulse _pulse;
        private readonly DeadAirPressureSurface _pressure;
        private readonly DeadAirThreatInk _hazard;
        private bool _legacyPressureWarning;
        private readonly AudioSource _charge, _strike, _surfaceVoice;
        private readonly AudioClip _warn, _fire;
        private readonly AudioClip[] _note, _echo, _sector, _reverse;

        internal DeadAirThreatPresentation(Transform room)
        {
            _root = new GameObject("DEAD AIR / Firing instruments");
            _root.transform.SetParent(room, false);
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _material = new Material(shader) { hideFlags = HideFlags.DontSave, name = "DEAD AIR / Attack glyph" };
            _forecast = Lines("Forecast shell", 4);
            _wave = Lines("Travelling split wave", 4);
            _undertow = Lines("Bass waveform / second harmonic", 2);
            _pulse = new DeadAirAcousticPulse(_root.transform);
            _pressure = new DeadAirPressureSurface(_root.transform);
            _hazard = new DeadAirThreatInk(_root.transform);
            _surfaceVoice = Source("Contact / radial shell");
            _note = Takes("BossNoteCharge", "BossNoteLaunch", "BossNoteImpact", null);
            _echo = Takes("BossEchoCharge", "BossEchoLaunch", "BossEchoImpact", null);
            _sector = Takes("BossSectorWindup", "BossSectorStrike", "BossSectorImpact", null);
            _reverse = Takes("BossReverseWindup", "BossReverseDrop", "BossReverseImpact", "BossReverseTurn");
            _charge = Source("Warning / source");
            _strike = Source("Attack / source");
            _warn = Resources.Load<AudioClip>("DeadAir/Audio/BossCharge") ?? Resources.Load<AudioClip>("DeadAir/Audio/Warn");
            _fire = Resources.Load<AudioClip>("DeadAir/Audio/BossLaunch") ?? Resources.Load<AudioClip>("DeadAir/Audio/Sweep");
        }

        private AudioSource Source(string name)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(_root.transform, false);
            var source = obj.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = .68f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.maxDistance = 27f;
            source.minDistance = 4f;
            source.dopplerLevel = 0f;
            return source;
        }

        private LineRenderer[] Lines(string name, int count)
        {
            var lines = new LineRenderer[count];
            for (var i = 0; i < count; ++i) lines[i] = Line(name + " " + (i + 1));
            return lines;
        }

        private LineRenderer Line(string name)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(_root.transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.enabled = false;
            line.useWorldSpace = true;
            line.sharedMaterial = _material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            return line;
        }

        private void Style(LineRenderer line, Color color, float width, int count)
        {
            line.enabled = true;
            line.widthMultiplier = width;
            line.positionCount = count;
            _ink.Clear();
            _ink.SetColor(s_base, color);
            _ink.SetColor("_Color", color);
            line.SetPropertyBlock(_ink);
        }

        internal void Cue(bool attack, DeadAirThreat kind, Vector3 origin)
        {
            var voice = attack ? _strike : _charge;
            var authored = Bank(kind)?[attack ? 1 : 0];
            var clip = authored ?? (attack ? _fire : _warn);
            var side = origin;
            var localized = !attack && _hazard.TryWarningPosition(kind, out side);
            // The one original charge clip now comes from its actual hazard side. No second
            // source, hard stereo pan, clip/timing changes, or movement of the launch voice.
            voice.spatialBlend = localized ? 1f : .68f;
            Play(voice, clip, localized ? side : origin, attack ? .63f : .53f,
                authored == null && DeadAirThreatRules.IsRing(kind) ? .91f : 1f);
        }

        private static AudioClip[] Takes(params string[] names)
        {
            var takes = new AudioClip[names.Length];
            for (var i = 0; i < names.Length; ++i)
                if (names[i] != null) takes[i] = Resources.Load<AudioClip>("DeadAir/Audio/" + names[i]);
            return takes;
        }

        private AudioClip[] Bank(DeadAirThreat kind) => kind switch
        {
            DeadAirThreat.Note or DeadAirThreat.Chord => _note,
            DeadAirThreat.Echo => _echo,
            DeadAirThreat.Sector => _sector,
            DeadAirThreat.Reverse => _reverse,
            _ => null
        };

        internal void CounterCue(DeadAirThreat kind, int pass, Vector3 origin)
        {
            var bank = Bank(kind);
            var take = kind == DeadAirThreat.Reverse && pass == 1 ? 3 : kind == DeadAirThreat.Echo && pass == 1 ? 0 : 2;
            if (bank == null) return;
            // Echo's authored second tell already arrives from the latched real disc.
            _surfaceVoice.spatialBlend = kind == DeadAirThreat.Echo && pass == 1 ? 1f : .68f;
            Play(_surfaceVoice, bank[take], origin, take == 3 ? .59f : .49f, 1f);
        }

        private static void Play(AudioSource voice, AudioClip clip, Vector3 point, float gain, float pitch)
        {
            if (clip == null || ShiftSettings.Effects <= .001f) return;
            voice.transform.position = point;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, ShiftSettings.Effects * gain);
        }

        internal void Warn(in DeadAirThreatFrame frame, Vector3 center, float radius, float progress)
        {
            progress = Mathf.Clamp01(progress);
            // Charge is purely source-local; never paint a trajectory from boss to player.
            _pulse.Charge(frame, progress);
            if (_hazard.Warn(frame, center, radius, progress))
            {
                Disable(_forecast);
                // Keep the existing warning witness used by the local stage-light contrast guard.
                // Its thin grounded edge is meaningful, and never shows a boss-to-player vector.
                if (frame.Kind == DeadAirThreat.Echo)
                    LockMark(_forecast[0], _forecast[1], center, radius, frame.Target, progress);
                else
                {
                    var gap = DeadAirThreatInkLayout.GapDegrees(frame.Kind, true) * Mathf.Deg2Rad;
                    var angle = frame.Kind == DeadAirThreat.Sector
                        ? DeadAirThreatInkLayout.SectorFar / DeadAirThreatRules.RadiusOf(frame)
                        : DeadAirThreatRules.AimAngle(frame);
                    Arc(_forecast[0], frame.Pole, frame.Gap, center, radius - .105f, angle,
                        gap, Mathf.PI - gap, Amber * .64f, .061f);
                }
                return;
            }
            if (frame.Kind == DeadAirThreat.Sector)
            {
                _legacyPressureWarning = true;
                _pressure.Sector(frame, center, radius, true);
                var extent = DeadAirThreatRules.GapHalfAngle * Mathf.Deg2Rad;
                var safe = (DeadAirThreatRules.GapHalfAngle - DeadAirCounterplay.SectorTurn) * Mathf.Deg2Rad;
                var at = DeadAirThreatRules.AimAngle(frame);
                Arc(_forecast[0], frame.Pole, frame.Gap, center, radius - .11f, at, extent, Mathf.PI - extent, Violet, .14f);
                Arc(_forecast[1], frame.Pole, frame.Gap, center, radius - .11f, at, Mathf.PI + extent, Mathf.PI * 2f - extent, Violet, .14f);
                Arc(_forecast[2], frame.Pole, frame.Gap, center, radius - .12f, at, -safe, safe, Ice, .12f);
                Arc(_forecast[3], frame.Pole, frame.Gap, center, radius - .12f, at, Mathf.PI - safe, Mathf.PI + safe, Ice, .12f);
            }
            else if (DeadAirThreatRules.IsRing(frame.Kind))
            {
                Ring(_forecast, frame, center, radius - .105f, DeadAirThreatRules.AimAngle(frame), true, progress);
            }
            else
            {
                LockMark(_forecast[0], _forecast[1], center, radius, frame.Target, progress);
                if (frame.Kind == DeadAirThreat.Chord)
                    LockMark(_forecast[2], _forecast[3], center, radius, frame.Second, progress);
            }
        }

        private void LockMark(LineRenderer outer, LineRenderer inner, Vector3 center, float radius, Vector3 point, float progress)
        {
            var normal = (point - center).normalized;
            var tangent = GravityFrame.Tangent(Vector3.right, normal);
            const int count = 24;
            var angle = Mathf.Lerp(.18f, .092f, progress);
            Style(outer, Amber * .78f, .09f, count + 1);
            Style(inner, Violet * .82f, .044f, count + 1);
            for (var i = 0; i <= count; ++i)
            {
                var a = Mathf.PI * 2f * i / count;
                outer.SetPosition(i, center + DeadAirThreatRules.OnRing(normal, tangent, angle, a) * (radius - .10f));
                inner.SetPosition(i, center + DeadAirThreatRules.OnRing(normal, tangent, .087f, a) * (radius - .105f));
            }
        }

        internal void HideWarning()
        {
            _pulse.HideWarning();
            _hazard.HideWarning();
            _legacyPressureWarning = false;
            _pressure.Clear();
            Disable(_forecast);
        }

        internal void Show(in DeadAirThreatFrame frame, Vector3 center, float radius, Vector3 eye, Vector3 up)
        {
            _pulse.Show(frame, center, radius);
            // Do not wipe a live warning while the active frame is still None.
            if (!_legacyPressureWarning || frame.Kind != DeadAirThreat.None) _pressure.Clear();
            var hasInk = _hazard.Show(frame, center, radius, eye);
            if (hasInk && (frame.Kind is DeadAirThreat.Sector or DeadAirThreat.Reverse))
            {
                Disable(_wave);
                Disable(_undertow);
                return;
            }
            if (frame.Kind == DeadAirThreat.Sector)
            {
                _pressure.Sector(frame, center, radius, false);
                Disable(_wave);
                Disable(_undertow);
                return;
            }
            if (DeadAirThreatRules.IsNote(frame.Kind)) _pressure.Splash(frame, center, radius);
            if (frame.Kind == DeadAirThreat.Echo && !hasInk) _pressure.Echo(frame, center, radius);
            if (DeadAirThreatRules.IsRing(frame.Kind))
            {
                var angle = DeadAirThreatRules.RingAngle(frame);
                Ring(_wave, frame, center, radius - .13f, angle, false, 1f);
                var gap = DeadAirThreatRules.GapHalfAngle * Mathf.Deg2Rad;
                var returnTrack = frame.Kind == DeadAirThreat.Reverse && frame.Age > DeadAirCounterplay.ReverseOut;
                var after = Mathf.Max(.024f, angle + (returnTrack ? 1.0f : -1.0f) / frame.Radius);
                var halo = returnTrack ? new Color(.86f, 1.61f, 2.4f) * .73f : frame.Kind == DeadAirThreat.Kick ? Amber * .58f : Violet * .61f;
                var basis = DeadAirCounterplay.GapAt(frame, frame.Age);
                Arc(_undertow[0], frame.Pole, basis, center, radius - .10f, after, gap, Mathf.PI - gap, halo, .135f, .22f);
                Arc(_undertow[1], frame.Pole, basis, center, radius - .10f, after, Mathf.PI + gap, 2f * Mathf.PI - gap, halo, .135f, .22f);
                return;
            }
            Disable(_wave);
            Disable(_undertow);
        }

        private void Ring(LineRenderer[] lines, in DeadAirThreatFrame frame, Vector3 center, float radius, float angle, bool warning, float progress)
        {
            var gap = DeadAirThreatRules.GapHalfAngle * Mathf.Deg2Rad;
            var strength = warning ? .39f + progress * .23f : 1f;
            var returning = frame.Kind == DeadAirThreat.Reverse && frame.Age > DeadAirCounterplay.ReverseOut;
            var holding = returning && frame.Age < DeadAirCounterplay.ReverseOut + DeadAirCounterplay.ReverseHold;
            var danger = (returning ? new Color(.56f, 1.38f, 2.08f) : frame.Kind == DeadAirThreat.Kick ? Amber : Violet) * strength;
            var basis = DeadAirCounterplay.GapAt(frame, frame.Age);
            var width = warning ? .15f : holding ? .21f : .68f;
            Arc(lines[0], frame.Pole, basis, center, radius, angle, gap, Mathf.PI - gap, danger, width);
            Arc(lines[1], frame.Pole, basis, center, radius, angle, Mathf.PI + gap, 2f * Mathf.PI - gap, danger, width);
            Arc(lines[2], frame.Pole, basis, center, radius, angle, -gap + .07f, gap - .07f, Ice * strength, warning ? .078f : .065f);
            Arc(lines[3], frame.Pole, basis, center, radius, angle, Mathf.PI - gap + .07f, Mathf.PI + gap - .07f, Ice * strength, warning ? .078f : .065f);
        }

        private void Arc(LineRenderer line, Vector3 axis, Vector3 basis, Vector3 center, float radius, float angle, float from, float to, Color color, float width, float overtone = 0f)
        {
            Style(line, color, width, Segments + 1);
            for (var i = 0; i <= Segments; ++i)
            {
                var around = Mathf.Lerp(from, to, i / (float)Segments);
                var ring = angle + Mathf.Sin(around * 24f) * overtone / radius;
                line.SetPosition(i, center + DeadAirThreatRules.OnRing(axis, basis, ring, around) * radius);
            }
        }

        private static void Disable(LineRenderer[] lines)
        {
            foreach (var line in lines) line.enabled = false;
        }

        internal void Clear()
        {
            HideWarning();
            Disable(_wave);
            Disable(_undertow);
            _pulse.Clear();
            _pressure.Clear();
            _surfaceVoice.Stop();
            _charge.Stop();
            _strike.Stop();
        }

        public void Dispose()
        {
            _pulse.Dispose();
            _hazard.Dispose();
            _pressure.Dispose();
            if (_material != null) Object.Destroy(_material);
            if (_root != null) Object.Destroy(_root);
        }
    }
}

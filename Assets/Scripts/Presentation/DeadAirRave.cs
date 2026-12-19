using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Overtime
{
    // MERIDIAN pirate broadcast. A spherical pixel-vault rooted in the venue,
    // not in the camera. One immutable 16-bit mesh, one material, one property
    // block per frame, no additional lights, colliders, or render textures.
    internal sealed class DeadAirRave : IDisposable
    {
        private const int Rows = 6, Sectors = 14, ColumnsPerBank = 4;
        internal const int TileCount = Rows * Sectors * ColumnsPerBank;
        internal const int VertexBudget = TileCount * 9;
        private static readonly int s_wave = Shader.PropertyToID("_ShowWave");
        private static readonly int s_ink = Shader.PropertyToID("_ShowInk");
        private static readonly int s_echo = Shader.PropertyToID("_ShowEcho");
        private static readonly int s_focus = Shader.PropertyToID("_ShowFocus");
        private static readonly int s_crescendo = Shader.PropertyToID("_ShowCrescendo");
        private static readonly int s_form = Shader.PropertyToID("_ShowForm");
        private readonly Transform _anchor;
        private readonly Mesh _vault;
        private readonly Material _material;
        private readonly MeshRenderer _renderer;
        private readonly MaterialPropertyBlock _ink = new();

        internal readonly struct Phrase
        {
            internal readonly float Beat, Accent, Level, Width, Motion, Transition;
            internal readonly Color Key, Echo;
            internal readonly int Act;
            internal readonly Break Baton;
            internal Phrase(int act, float beat, float accent, float level, float width, float motion, float transition,
                Color key, Color echo, in Break baton)
            {
                Act = act; Beat = beat; Accent = accent; Level = level; Width = width; Motion = motion;
                Transition = transition; Key = key; Echo = echo; Baton = baton;
            }
        }

        // The break is a pause/release cue for the house only. It doesn't
        // change the music clock, floor navigation, aim or encounter rules.
        internal readonly struct Break
        {
            internal readonly float Hush, Travel, Power;
            internal Break(float hush,float travel,float power) { Hush=hush; Travel=travel; Power=power; }
        }

        internal static float CarrierBreath(float beat) =>
            Rise(6.88f,7.94f,Mathf.Repeat(beat,16f)) *
            (1f - Rise(8.01f,8.35f,Mathf.Repeat(beat,16f)));

        private static float Rise(float from,float to,float x) =>
            Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(from,to,x));

        internal static Break CueBreak(DeadAirPhase phase, float beat, float bridge, bool reduced, bool danger=false)
        {
            if (reduced) return default;
            if (bridge > 0f)
            {
                // Leave the boss worklight and the guides on. The booth breathes
                // almost to black before the new native downbeat, not between frames.
                var hush = Rise(.03f,.52f,bridge) * (1f-.22f*Rise(.85f,1f,bridge));
                return new Break(hush,0f,0f);
            }
            float inPhrase = Mathf.Repeat(Mathf.Max(0f,beat),16f);
            if (beat < 0f) return default;
            var age = phase == DeadAirPhase.Carrier ? inPhrase - 8f : inPhrase;
            var sweep = Rise(-.07f,.19f,age) * (1f-Rise(2.12f,2.88f,age));
            var lift = phase == DeadAirPhase.Carrier ? CarrierBreath(beat) :
                .78f*(1f-Rise(0f,.49f,age)) + .66f*Rise(15.10f,15.95f,inPhrase);
            if (danger) { sweep *= .36f; lift *= .35f; }
            return new Break(lift,Mathf.Clamp01(age / 2.85f),sweep);
        }

        // Colour and amplitude are decor; never feed them into attack rules, aim or tempo.
        internal static Phrase Score(DeadAirPhase phase, double seconds, bool silent, int stems, bool reduced, bool danger, float bridge)
        {
            var beat = Mathf.Max(0f, (float)(seconds / DeadAirBeatGrid.SecondsPerBeat(phase)));
            var within = Mathf.Repeat(beat, 1f);
            var bar = Mathf.Repeat(beat, 4f);
            var loop = Mathf.Repeat(beat, 16f);
            var lift = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(8f,14.4f,loop));
            var intro = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,7f,beat));
            var firstDrop = phase == DeadAirPhase.Carrier ? Mathf.InverseLerp(3f,0f,Mathf.Abs(beat-8.3f)) :
                1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.2f,4f,beat));
            // Rounded excitation, lingering floor. No black/white hard toggles.
            var kick = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.20f,within)) *
                (1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.20f,.75f,within)));
            var barThrob = Mathf.Sin((bar + .08f) * Mathf.PI * .25f); barThrob *= barThrob;
            float accent, level, width;
            Color key, echo;
            switch (phase)
            {
                case DeadAirPhase.Blackout:
                    key = new Color(.86f,.052f,.64f); echo = new Color(.20f,.081f,1f);
                    accent = (.52f+.30f*firstDrop+.22f*lift)*kick;
                    level = .65f + .39f*firstDrop + .25f*lift;
                    width = .77f;
                    break;
                case DeadAirPhase.Reprise:
                    key = new Color(.19f,.32f,1f); echo = new Color(.95f,.065f,.49f);
                    accent = (.52f+.42f*Mathf.Clamp01(stems/3f))*kick;
                    level = .68f+.28f*Mathf.Clamp01(stems/3f)+.22f*firstDrop;
                    width = .88f;
                    break;
                default:
                    key = new Color(.22f,.13f,.98f); echo = new Color(.66f,.075f,.81f);
                    accent = (.21f+.36f*intro+.30f*firstDrop)*kick;
                    level = .38f+.30f*intro+.24f*firstDrop;
                    width = .54f;
                    break;
            }
            if (silent)
            {
                // Audience sees the inhale without masquerading as a shot beat.
                var dip = Mathf.SmoothStep(0f,1f,Mathf.Sin(Mathf.PI * within));
                level *= Mathf.Lerp(1f,.49f,dip);
                accent *= 1f-dip;
            }
            if (bridge > 0f)
            {
                var breath = Mathf.Sin(Mathf.PI * Mathf.Clamp01(bridge));
                level *= Mathf.Lerp(1f,.32f,breath);
                accent *= 1f-breath;
            }
            var baton = CueBreak(phase,(float)(seconds/DeadAirBeatGrid.SecondsPerBeat(phase)),bridge,reduced,danger);
            // Ordinary pulse steps aside for a defined auditorium inhale and
            // the directional sweep takes over, never a camera or full-white hit.
            level *= Mathf.Lerp(1f,.21f,baton.Hush);
            accent *= 1f-baton.Hush*.85f;
            // Animated decoration yields to the local foreground, not the other way round.
            if (danger) { level *= .61f; accent *= .28f; }
            if (reduced) { level = .25f; accent = 0f; width = .43f; }
            return new Phrase((int)phase, Mathf.Repeat(beat,128f), accent + (reduced ? 0f : barThrob*.027f),
                level,width,reduced ? 0f : 1f,bridge,key,echo,baton);
        }

        internal static DeadAirRave Attach(Transform anchor, float radius)
        {
            var shader = Resources.Load<Shader>("DeadAir/DA_RaveVault");
            if (shader == null || !shader.isSupported || anchor == null) return null;
            return new DeadAirRave(anchor,radius,shader);
        }

        private DeadAirRave(Transform anchor, float radius, Shader shader)
        {
            _anchor = anchor;
            var node = new GameObject("DEAD AIR / Equalizer vault");
            node.transform.SetParent(anchor,false);
            var filter = node.AddComponent<MeshFilter>();
            _renderer = node.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _material = new Material(shader) {name="DEAD AIR / LED floor and vault",hideFlags=HideFlags.DontSave};
            _renderer.sharedMaterial = _material;
            _vault = Plot(radius - .089f);
            filter.sharedMesh = _vault;
            // Do not change the authored arrival skull/entry commitment lighting.
            _renderer.enabled = false;
        }

        internal void Present(in Phrase phrase, Vector3 core, Vector3 eye)
        {
            if (_renderer == null) return;
            _renderer.enabled = true;
            _ink.SetColor(s_ink,phrase.Key);
            _ink.SetColor(s_echo,phrase.Echo);
            _ink.SetVector(s_wave,new Vector4(phrase.Beat,phrase.Accent,phrase.Level,phrase.Width));
            _ink.SetVector(s_form,new Vector4(phrase.Act,phrase.Motion,phrase.Transition,0f));
            var special = phrase.Baton;
            _ink.SetVector(s_crescendo,new Vector4(special.Hush,special.Travel,special.Power,0f));
            var focus = (_anchor.InverseTransformPoint(core) - _anchor.InverseTransformPoint(eye)).normalized;
            var pole = _anchor.InverseTransformPoint(core).sqrMagnitude > .01f ?
                _anchor.InverseTransformPoint(core).normalized : focus;
            _ink.SetVector(s_focus,new Vector4(pole.x,pole.y,pole.z,.32f));
            _renderer.SetPropertyBlock(_ink);
        }

        internal static Mesh Plot(float radius)
        {
            var pos = new List<Vector3>(VertexBudget);
            var uv = new List<Vector2>(VertexBudget);
            var meta = new List<Vector4>(VertexBudget);
            var tris = new List<int>(TileCount*24);
            for (var row=0; row<Rows; ++row)
            {
                // Short wide banks appear wherever the player stands on the shell.
                // Keep the actual poles/entrance uncovered; stagger housings between galleries.
                var lat = -66f + row*25.8f;
                for (var sector=0;sector<Sectors;++sector)
                for (var col=0;col<ColumnsPerBank;++col)
                {
                    var az = 360f/Sectors * (sector + (row % 2)*.49f) + (col-1.5f)*3.42f;
                    var sizeX = 1.57f;
                    var sizeY = 3.2f + ((row+sector)%4)*.69f;
                    int start = pos.Count;
                    for(var y=0;y<3;++y)
                    for(var x=0;x<3;++x)
                    {
                        var la=(lat+(y-1)*sizeY)*Mathf.Deg2Rad;
                        var azim=(az+(x-1)*sizeX)*Mathf.Deg2Rad;
                        var at = new Vector3(Mathf.Sin(azim)*Mathf.Cos(la), Mathf.Sin(la), Mathf.Cos(azim)*Mathf.Cos(la));
                        pos.Add(at*radius);
                        uv.Add(new Vector2(x*.5f,y*.5f));
                        meta.Add(new Vector4(row/(float)(Rows-1),(sector+.11f*col)/Sectors,col/(float)(ColumnsPerBank-1),((sector+row)%3)/2f));
                        if(x==2||y==2)continue;
                        var k = start+3*y+x;
                        tris.Add(k);tris.Add(k+3);tris.Add(k+1);
                        tris.Add(k+1);tris.Add(k+3);tris.Add(k+4);
                    }
                }
            }
            var m = new Mesh {name="DEAD AIR / surveyed stage tile film",hideFlags=HideFlags.DontSave};
            m.SetVertices(pos);m.SetUVs(0,uv);m.SetUVs(1,meta);m.SetTriangles(tris,0);
            m.bounds=new Bounds(Vector3.zero,Vector3.one*(radius*2+.2f));
            m.UploadMeshData(true);
            return m;
        }

        public void Dispose()
        {
            if (_renderer != null) Object.Destroy(_renderer.gameObject);
            if (_vault != null) Object.Destroy(_vault);
            if (_material != null) Object.Destroy(_material);
        }
    }
}

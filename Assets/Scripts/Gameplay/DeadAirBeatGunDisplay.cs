using UnityEngine;

namespace Overtime
{
    // One submesh, one small unlit pass. No screen-space light, bloom or polling clock.
    internal sealed class DeadAirBeatGunDisplay : MonoBehaviour
    {
        private Renderer _screen;
        private Material _material;
        private MaterialPropertyBlock _ink;
        private int _cue;
        private int _result;
        private int _state;
        private int _magazine;
        private float _focus;

        internal DeadAirCueFrame LastFrame { get; private set; }
        internal DeadAirCassetteFrame LastCassette { get; private set; }
        internal bool HasScreen => _screen != null && _material != null;

        internal static DeadAirBeatGunDisplay Bind(GameObject model)
        {
            Renderer screen = null;
            var angledR02 = false;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "ScreenFaceAnchor") angledR02 = true;
                if (t.name != "BeatScreen" || screen != null) continue;
                screen = t.GetComponent<Renderer>() ?? t.GetComponentInChildren<Renderer>(true);
            }

            var shader = Resources.Load<Shader>("DeadAir/BeatGun Meter");
            if (screen == null || shader == null || !shader.isSupported) return null;
            var display = model.AddComponent<DeadAirBeatGunDisplay>();
            display._screen = screen;
            display._cue = Shader.PropertyToID("_Cue");
            display._result = Shader.PropertyToID("_Result");
            display._state = Shader.PropertyToID("_Readout");
            display._magazine = Shader.PropertyToID("_Magazine");
            display._ink = new MaterialPropertyBlock();
            display._material = new Material(shader) { name = "MERIDIAN / BeatGun phosphor", hideFlags = HideFlags.DontSave };
            display._material.SetFloat("_ShellPalette", angledR02 ? 1f : 0f);
            screen.sharedMaterial = display._material;
            display.Present(default, default);
            return display;
        }

        internal void Present(in DeadAirCueFrame frame, in DeadAirCassetteFrame cassette)
        {
            LastFrame = frame;
            LastCassette = cassette;
            if (!HasScreen) return;
            _ink.SetVector(_cue, new Vector4(frame.Convergence, frame.Open ? 1f : 0f, frame.Silent ? 1f : 0f, frame.HasGuide ? 1f : 0f));
            _ink.SetVector(_result, new Vector4(frame.ShapeCode, frame.FeedbackStrength, frame.Armed ? 1f : 0f, 0f));
            _ink.SetVector(_state, new Vector4((int)frame.Phase, frame.Active ? 1f : 0f, frame.Transition ? 1f : 0f, 0f));
            _ink.SetVector(_magazine, new Vector4(cassette.Pulses, DeadAirCassette.Capacity,
                cassette.Reloading ? 1f : 0f, cassette.ReloadProgress));
            _screen.SetPropertyBlock(_ink);
        }

        // Follow the rendered pose even while the cue clock is stopped.
        internal void SetFocus(float pose)
        {
            var focus = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .80f, pose));
            if (_focus == focus || !HasScreen) return;
            _focus = focus;
            _material.SetFloat("_DisplayFocus", focus);
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}


#if UNITY_EDITOR
using UnityEngine;
using System.Threading;

namespace Overtime
{
    // Opt-in Play Mode test probe. Never part of a build or a scene. Attach exclusively to
    // this game's listener or transport; it has no recording device, file or network access.
    internal sealed class ShiftAudioMeter : MonoBehaviour
    {
        private float[] _buffer;
        private volatile bool _sampling;
        private int _next;
        private int _lanes;
        internal int Frames => Samples / Mathf.Max(1, Channels);
        internal int Samples => Volatile.Read(ref _next);
        internal int Channels => Volatile.Read(ref _lanes);
        internal float[] SamplesBuffer => _buffer;

        internal void Arm(int seconds)
        {
            _sampling = false;
            _buffer = new float[AudioSettings.outputSampleRate * 2 * Mathf.Clamp(seconds,1,30)];
            _next = _lanes = 0;
            _sampling = true;
        }

        internal void Finish() => _sampling = false;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (!_sampling || data == null || channels <= 0) return;
            int index = _next;
            if (_lanes == 0) Volatile.Write(ref _lanes,channels);
            if (_lanes != channels || index + data.Length > _buffer.Length)
            {
                _sampling = false;
                return;
            }
            System.Array.Copy(data,0,_buffer,index,data.Length);
            Volatile.Write(ref _next,index+data.Length);
        }
    }
}
#endif

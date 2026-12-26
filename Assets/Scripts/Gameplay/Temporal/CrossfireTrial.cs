using UnityEngine;

namespace Overtime
{
    // One opt-in playable trial. The director owns this clock and the hostile bolts on the same timeline.
    internal sealed class CrossfireTrial : TemporalActor<int>
    {
        internal const int BankTicks = 600, WarningTicks = 120, WaveTicks = 42, Rays = 7;
        internal const float BoltRadius = .12f, BoltLifetime = 2.85f;
        [SerializeField] private TemporalProjectileEmitter _pool;
        [SerializeField] private CombatTarget[] _nodes;
        [SerializeField] private Transform[] _signals;
        [SerializeField] private GameObject _clear;
        private int _tick;

        internal static int WaveAt(int age)
        {
            var elapsed = age - WarningTicks;
            return elapsed >= 0 && elapsed <= 2 * WaveTicks && elapsed % WaveTicks == 0 ? elapsed / WaveTicks : -1;
        }

        // Rectangular comb leaves a continuous center aisle. Wall fans use their own plane below the catwalk height.
        internal static Ray Bolt(int node, Vector3 source, int lane, int wave)
        {
            var spread = lane - Rays / 2;
            if (node < 2)
                return new Ray(source + new Vector3(spread * .67f, -.3f, -.52f),
                    new Vector3(0f, -.26f - .012f * wave, -1f).normalized);
            var fan = Quaternion.AngleAxis(20f + spread * 9f + (wave - 1) * 4f, Vector3.up) * Vector3.right;
            return new Ray(source + Vector3.right * .57f, fan);
        }

        internal override void ResetState() => _tick = -180;
        private protected override int CaptureState() => _tick;
        private protected override void RestoreState(in int snapshot) => _tick = snapshot;

        internal override void Simulate(float step)
        {
            if (++_tick < 0) return;
            var wave = WaveAt(_tick % BankTicks);
            if (wave < 0) return;
            var first = (_tick / BankTicks % 2) * 2;
            for (var n = first; n < first + 2; n++)
            {
                if (!_nodes[n].Health.Alive) continue;
                for (var lane = 0; lane < Rays; lane++)
                {
                    var bolt = Bolt(n, _nodes[n].transform.position, lane, wave);
                    _pool.TryLaunch(bolt.origin, bolt.direction, 8.5f, BoltLifetime, BoltRadius, 7, n < 2, _nodes[n].transform);
                }
            }
        }

        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces)
        {
            var phase = _tick % BankTicks;
            var bank = _tick / BankTicks % 2;
            var alive = false;
            for (var n = 0; n < _nodes.Length; n++)
            {
                var ready = _nodes[n].Health.Alive;
                alive |= ready;
                var signal = _signals[n];
                var lit = ready && _tick >= 0 && n / 2 == bank && phase < WarningTicks + 2 * WaveTicks + 10;
                if (signal.gameObject.activeSelf != lit) signal.gameObject.SetActive(lit);
                if (lit) signal.localScale = Vector3.one * Mathf.Lerp(.35f, 1f, (float)phase / WarningTicks);
            }
            if (_clear.activeSelf == alive) _clear.SetActive(!alive);
        }
    }
}

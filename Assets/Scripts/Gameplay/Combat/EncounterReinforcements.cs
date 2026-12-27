using UnityEngine;

namespace Overtime
{
    internal sealed class EncounterReinforcements : TemporalActor<EncounterReinforcements.Snapshot>
    {
        private const float WarningTime = 0.65f;
        private const float BlockedRetry = 0.14f;
        private const float UnreachableRetry = 0.45f;
        private const float UnreachableTimeout = 32f;
        private const int ProbesPerTick = 10;
        private SecurityEnemy[] _enemies;
        private GameObject[] _signals;
        private int _initial;
        private int _threshold;
        private int _batchSize;
        private int _liveLimit;
        private Snapshot _state;
        private TemporalDirector _director;
        private EncounterSpawnSearch _search;

        internal int Pending => _enemies.Length - _state.Released;
        internal bool Retrying => _state.BlockedTime >= .4f && Pending > 0;
        internal bool Unavailable(int index) => index < 64 && (_state.Unavailable & (1UL << index)) != 0;

        internal void Configure(SecurityEnemy[] enemies, GameObject[] signals, EncounterVariant variant, TemporalDirector director,
            RoomRuntime room, int seed)
        {
            _director = director;
            _enemies = enemies;
            _signals = signals;
            _initial = Mathf.Min(variant.InitialActive, enemies.Length);
            _threshold = variant.ReinforcementThreshold;
            _batchSize = variant.ReinforcementBatch;
            _liveLimit = variant.OriginalCount < enemies.Length ? _initial : int.MaxValue;
            _search = new EncounterSpawnSearch(room, seed);
            Physics.SyncTransforms();
            for (var i = 0; i < enemies.Length; i++)
            {
                var actor = enemies[i];
                if (!actor.TryWallDeployment(room, enemies, out var wall)) continue;
                var previous = actor.transform.position;
                actor.transform.SetPositionAndRotation(wall.position, wall.rotation);
                if (signals[i] != null)
                {
                    signals[i].transform.position += wall.position - previous;
                    signals[i].transform.rotation = wall.rotation;
                }
            }
        }

        // A newly installed gallery or breakable pane can cover a room's original wall.
        internal void MountTurrets()
        {
            Physics.SyncTransforms();
            for (var i = 0; i < _enemies.Length; i++)
            {
                var actor = _enemies[i];
                if (!_search.TryTurretDeployment(actor, _enemies, i, out var mount)) continue;
                var previous = actor.transform.position;
                var turn = mount.rotation * Quaternion.Inverse(actor.transform.rotation);
                actor.transform.SetPositionAndRotation(mount.position, mount.rotation);
                if (_signals[i] == null) continue;
                var signal = _signals[i].transform;
                signal.SetPositionAndRotation(mount.position + turn * (signal.position - previous), turn * signal.rotation);
            }
        }

        internal ShieldGenerator MountGenerator(RouteNode node)
        {
            if (!node.AllowsEnemyShields || node.Depth < 3 || node.Depth % 3 != 0 || node.Room.IsQuiet ||
                node.Room.Category is RoomCategory.Entry or RoomCategory.Containment or RoomCategory.Executor ||
                node.Room.Prefab.Encounter.Boss != null || !_search.TryGeneratorMount(_enemies, out var mount)) return null;
            return ShieldGenerator.Install(transform, mount, _enemies);
        }

        internal void Begin()
        {
            if (_state.Started) return;
            RestoreState(new Snapshot(true, 0, 0, 0f));
            var nearest = -1;
            var best = float.PositiveInfinity;
            var listener = _director.PlayerCapsule.transform.position;
            Physics.SyncTransforms();
            while (_state.Released < _initial)
            {
                var index = _state.Released;
                var enemy = _enemies[index];
                // Begin is on the crossing tick. Keep the existing opening
                // audio and release clear sockets promptly; only defer a slot
                // if its real volume is obstructed.
                if (enemy.Health.Alive && !_search.OriginalIsClear(enemy, _director.PlayerCapsule, out _))
                {
                    _state.Timer = BlockedRetry;
                    break;
                }
                Release(index, false, false);
                if (!enemy.Health.Alive) continue;
                var distance = (enemy.transform.position - listener).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = index;
            }
            if (_state.Released >= _initial) _state.Timer = 0.35f;
            // Opening formations can have eleven actors. Locate the nearest arrival,
            // not eleven summed transients. Subsequent telegraphs are per socket.
            if (nearest >= 0) _director.Sound(FieldCue.Dispatch, _enemies[nearest].transform.position);
        }

        internal override void ResetState()
        {
            RestoreState(default);
        }

        internal override void Simulate(float step)
        {
            var available = Pending;
            if (!_state.Started || available <= 0) return;

            if (_state.BlockedTime > 0f) _state.BlockedTime += step;
            if (_state.Warning > 0) _state.WarningAge = Mathf.Min(WarningTime, _state.WarningAge + step);
            _state.Timer = Mathf.Max(0f, _state.Timer - step);
            if (_state.Timer > 0f) return;

            if (_state.Released < _initial || _state.Warning > 0)
            {
                var end = _state.Released < _initial ? _initial : _state.Released + _state.Warning;
                while (_state.Released < end)
                {
                    var index = _state.Released;
                    var enemy = _enemies[index];
                    // Reclaim can reanimate a body after a wave has already been announced.
                    if (index >= _initial && enemy.Health.Alive && _liveLimit != int.MaxValue && LivingReleased() >= _liveLimit)
                    {
                        _state.Timer = .24f;
                        return;
                    }
                    if (!enemy.Health.Alive)
                    {
                        Release(index, false, false);
                        continue;
                    }
                    var player = _director.PlayerCapsule;
                    if (_search.OriginalIsClear(enemy, player, out var originalPossible))
                    {
                        Release(index, true, false);
                        continue;
                    }

                    _state.BlockedTime = Mathf.Max(_state.BlockedTime, step);
                    _state.PassHadClearance |= originalPossible;
                    var candidates = _search.CandidateCount(enemy);
                    var limit = Mathf.Min(_state.Probe + ProbesPerTick, candidates);
                    var moved = false;
                    while (_state.Probe < limit)
                    {
                        var probe = _state.Probe++;
                        if (_search.TryCandidate(enemy, player, index, probe, out var pose, out var possible))
                        {
                            enemy.PlaceDeployment(pose);
                            Release(index, true, true);
                            moved = true;
                            break;
                        }
                        _state.PassHadClearance |= possible;
                    }
                    if (moved) continue;

                    if (_state.Probe >= candidates)
                    {
                        if (!_state.PassHadClearance && _state.BlockedTime >= UnreachableTimeout && index < 64)
                        {
                            // Even the room-wide emergency scan is structurally
                            // unable to seat this actor. Do not mark a kill or
                            // pay a kill reward: close this invalid slot and
                            // keep the usable wave/objective playable.
                            Debug.LogWarning($"{name}: no geometrically viable deployment for {enemy.Kind} slot {index + 1}; closing the unusable slot.", this);
                            _state.Unavailable |= 1UL << index;
                            Release(index, false, false);
                            continue;
                        }
                        _state.Probe = 0;
                        _state.PassHadClearance = false;
                        _state.Timer = UnreachableRetry;
                    }
                    else
                    {
                        // An empty room must not wait another full slow scan after the deadline.
                        // Keep the per-tick search budget and still prove that every pose is blocked.
                        _state.Timer = _state.BlockedTime >= UnreachableTimeout && !_state.PassHadClearance && LivingReleased() == 0
                            ? 0f : BlockedRetry;
                    }
                    return;
                }
                _state.Timer = 0.24f;
                return;
            }

            if (LivingReleased() <= _threshold)
            {
                _state.Warning = Mathf.Min(_batchSize, available);
                _state.Timer = WarningTime;
                _state.WarningAge = 0f;
                for (var index = _state.Released; index < _state.Released + _state.Warning; index++)
                {
                    SetSignal(index, true);
                    _director.Sound(FieldCue.Reinforcement, _enemies[index].transform.position);
                }
            }
        }

        private int LivingReleased()
        {
            var living = 0;
            for (var index = 0; index < _state.Released; index++)
                if (_enemies[index].EncounterReady && _enemies[index].Health.Alive) living++;
            return living;
        }

        private void Release(int index, bool sound, bool relocated)
        {
            var enemy = _enemies[index];
            var available = !Unavailable(index);
            enemy.SetEncounterReady(available);
            SetSignal(index, false);
            if (available && enemy.Health.Alive)
            {
                enemy.BeginDispatch();
                if (relocated || index >= _initial) Physics.SyncTransforms();
                if (sound) _director.Sound(FieldCue.Dispatch, enemy.transform.position);
            }
            _state.Released++;
            if (_state.Warning > 0) _state.Warning--;
            _state.Probe = 0;
            _state.PassHadClearance = false;
            _state.BlockedTime = 0f;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void DebugReleaseAll()
        {
            RestoreState(new Snapshot(true, _enemies.Length, 0, 0f));
        }
#endif

        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces)
        {
            for (var index = _state.Released; index < _state.Released + _state.Warning; index++)
                _enemies[index].ShowIncoming(_state.WarningAge / WarningTime, !showTraces);
        }

        private void SetSignal(int index, bool enabled)
        {
            if (!enabled) _enemies[index].ClearDispatch();
            var signal = _signals[index];
            if (signal != null && signal.activeSelf != enabled) signal.SetActive(enabled);
        }

        private protected override Snapshot CaptureState() => _state;

        private protected override void RestoreState(in Snapshot snapshot)
        {
            _state = snapshot;
            for (var index = 0; index < _enemies.Length; index++)
            {
                _enemies[index].SetEncounterReady(index < snapshot.Released && !Unavailable(index));
                SetSignal(index, index >= snapshot.Released && index < snapshot.Released + snapshot.Warning);
            }
        }

        internal struct Snapshot
        {
            internal bool Started;
            internal int Released;
            internal int Warning;
            internal float Timer;
            internal float WarningAge;
            internal int Probe;
            internal float BlockedTime;
            internal bool PassHadClearance;
            internal ulong Unavailable;

            internal Snapshot(bool started, int released, int warning, float timer)
            {
                this = default;
                Started = started;
                Released = released;
                Warning = warning;
                Timer = timer;
            }
        }
    }
}


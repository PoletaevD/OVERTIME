using UnityEngine;

namespace Overtime
{
    internal enum EncounterState
    {
        Waiting,
        Active,
        Cleared,
        Completed,
        RewardSelection,
        RouteSelection
    }

    internal sealed class EncounterController : MonoBehaviour
    {
        [SerializeField] private string _roomName;
        [SerializeField] private SecurityEnemy[] _enemies;
        [SerializeField] private BoxCollider _combatZone;
        [SerializeField] private BoxCollider _exitZone;
        [SerializeField] private EncounterGate _gate;
        [SerializeField] private ExecutorBossController _boss;
        [SerializeField] private int _reserveReward = 30;

        private EncounterReinforcements _reinforcements;

        internal int PendingReinforcements => _reinforcements?.Pending ?? 0;
        internal bool RetryingDeployment => _reinforcements?.Retrying ?? false;
        internal int ActiveEnemies
        {
            get
            {
                var count = BossAlive && State == EncounterState.Active ? 1 : 0;
                foreach (var enemy in _enemies)
                {
                    count += enemy.EncounterReady && enemy.Health.Alive ? 1 : 0;
                }

                return count;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void DebugReleaseAll()
        {
            _reinforcements?.DebugReleaseAll();
        }
#endif

        internal void SetReinforcements(EncounterReinforcements reinforcements)
        {
            _reinforcements = reinforcements;
        }

        internal string RoomName => _roomName;
        internal void NameRoom(string title) => _roomName = title;
        internal Vector3 Exit => _gate.transform.position;
        internal EncounterState State { get; private set; }
        internal SecurityEnemy[] Enemies => _enemies;
        internal int ReserveReward => _reserveReward;
        internal BoxCollider CombatZone => _combatZone;
        internal BoxCollider ExitZone => _exitZone;
        internal EncounterGate Gate => _gate;
        internal ExecutorBossController Boss => _boss;
        internal MeridianRegistrar Registrar { get; set; }
        internal DeadAirEncounter DeadAir { get; set; }
        private bool BossAlive => _boss != null ? _boss.Health.Alive
            : DeadAir != null ? !DeadAir.VictoryReady : Registrar != null && Registrar.Health.Alive;

        internal void AssignEnemies(SecurityEnemy[] enemies)
        {
            _enemies = enemies;
        }

        internal void RequestRoute()
        {
            State = EncounterState.RouteSelection;
        }

        internal void Complete()
        {
            State = EncounterState.Completed;
        }

        internal int LivingEnemies
        {
            get
            {
                var count = BossAlive ? 1 : 0;
                for (var index = 0; index < _enemies.Length; index++)
                {
                    if (_enemies[index].Health.Alive && _reinforcements?.Unavailable(index) != true) count++;
                }

                return count;
            }
        }

        internal void Prepare()
        {
            var commanders = System.Array.FindAll(_enemies, e => e.Order == FieldOrder.Commander);
            foreach (var enemy in _enemies)
            {
                enemy.BindCommanders(commanders);
                enemy.SetEncounterReady(false);
                enemy.SetNeighbors(_enemies, this);
            }

            _gate.SetOpen(false, true);
        }

        internal void UnlockExit(PlaygroundPlayer player)
        {
            State = EncounterState.Cleared;
            _gate.SetOpen(true, player.ReducedMotion);
        }

        internal void Advance(TemporalDirector director, PlaygroundPlayer player, SectorRoute route)
        {
            var capsule = player.Capsule;
            var position = capsule.transform.TransformPoint(capsule.center);
            switch (State)
            {
                case EncounterState.Waiting when director.HasLivingPlayer &&
                    (DeadAir != null ? DeadAir.CanBegin(player) :
                        _combatZone.bounds.Contains(position) || _boss != null && GetComponent<RoomRuntime>().HasEntered(position)):
                    if (_reinforcements != null)
                    {
                        _reinforcements.Begin();
                    }
                    else
                    {
                        foreach (var enemy in _enemies)
                        {
                            enemy.SetEncounterReady(true);
                        }
                    }

                    State = EncounterState.Active;
                    _boss?.Begin();
                    Registrar?.Begin();
                    DeadAir?.Begin(route, player);
                    if (_boss != null || Registrar != null || DeadAir != null) GetComponent<RoomRuntime>().SetArrivalSeal(true);
                    director.SealHistory();
                    break;
                case EncounterState.Active when director.HasLivingPlayer && CanClear():
                    director.Sound(FieldCue.RoomClear, _gate.transform.position);
                    State = EncounterState.RewardSelection;
                    break;
                case EncounterState.Cleared when _exitZone.bounds.Contains(position):
                    director.Sound(FieldCue.Door, _gate.transform.position);
                    _gate.SetOpen(false, player.ReducedMotion);
                    State = EncounterState.Completed;
                    break;
            }
        }

        private bool CanClear()
        {
            if (DeadAir != null) return DeadAir.VictoryReady;
            if (_boss != null) return _boss.VictoryReady && !_boss.IsWorldReversing;
            if (Registrar != null) return Registrar.VictoryReady && !Registrar.IsWorldReversing;
            return ActiveEnemies == 0 && PendingReinforcements == 0;
        }


    }
}

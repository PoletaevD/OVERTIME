using System;
using UnityEngine;

namespace Overtime
{
    internal sealed class RunProgression : MonoBehaviour
    {
        [SerializeField] private RunUpgradeCatalog _catalog;
        [SerializeField] private bool _useFixedSeed;
        [SerializeField] private int _seed;
        [SerializeField] private LayerMask _blastObstacles = 1;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private static int? s_nextDebugSeed;
#endif

        private TemporalDirector _director;
        private PlayerUpgradeEffects _playerEffects;
        private PerkBlastTuning _perkBlasts;

        internal RunUpgradeState Build { get; private set; }
        internal UpgradeSelection Selection { get; private set; }
        internal int Seed { get; private set; }
        internal PlayerUpgradeEffects PlayerEffects => _playerEffects;
        internal RecallEchoPresentation.Snapshot Echo { get; private set; }

        internal event Action<RunUpgradeDefinition> Acquired;

        internal void Initialize(TemporalDirector director, PlaygroundPlayer player)
        {
            _director = director;
            Seed = _useFixedSeed ? _seed : Guid.NewGuid().GetHashCode();
            if (gameObject.scene.name == MeridianShell.RunScene) Seed = MeridianShell.ResolveSeed(Seed);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (s_nextDebugSeed.HasValue)
            {
                Seed = s_nextDebugSeed.Value;
                s_nextDebugSeed = null;
            }
#endif
            Build = new RunUpgradeState(_catalog);
            Selection = new UpgradeSelection(_catalog, Build, Seed);
            _playerEffects = new PlayerUpgradeEffects(Build, player.Motor, player.Combat.Weapon);
            player.Motor.BindUpgrades(Build);
            player.Combat.BindUpgrades(Build, _playerEffects);
            _director.Energy.BindUpgrades(Build);
            _director.AbilityCompleted += OnAbilityCompleted;
            _director.RewindEnded += OnRewindEnded;
            _perkBlasts = Resources.Load<PerkBlastTuning>("Perk Blast Tuning");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            gameObject.AddComponent<UpgradeDebugHud>().Initialize(GetComponent<SectorRoute>(), director, player);
#endif
        }

        internal bool Confirm(int index)
        {
            if (!Selection.Confirm(index, out var definition))
            {
                return false;
            }

            ApplyAcquisition(definition);
            return true;
        }

        internal void SimulateWorld(float step)
        {
            Echo = Echo.Advance(step);
        }

        internal void RestoreWorld(in RecallEchoPresentation.Snapshot echo)
        {
            Echo = echo;
        }

        private void OnDestroy()
        {
            if (_director != null)
            {
                _director.AbilityCompleted -= OnAbilityCompleted;
                _director.RewindEnded -= OnRewindEnded;
            }

            _playerEffects?.Unbind();
        }

        internal RunUpgradeCatalog Catalog => _catalog;
        internal bool TryGrantExternal(RunUpgradeDefinition definition)
        {
            if (Build==null || Selection==null || Selection.Count!=0 || !_director.HasLivingPlayer || !Build.Acquire(definition)) return false;
            ApplyAcquisition(definition);
            _director.InvalidatePlayerFrame();
            return true;
        }

        private void ApplyAcquisition(RunUpgradeDefinition definition)
        {
            if (definition.Id == UpgradeId.EnergyCapacity)
                _director.Energy.AddEnergy(definition.ValueAt(Build.Level(definition.Id)) - definition.ValueAt(Build.Level(definition.Id)-1));
            _director.ControlledPlayer.Combat.ApplyPerk(definition.Id);

            if (Acquired != null)
                foreach(Action<RunUpgradeDefinition> listener in Acquired.GetInvocationList())
                    try { listener(definition); } catch(Exception e) { Debug.LogException(e); }
        }

        private void OnRewindEnded(TemporalMode mode, Vector3 endpoint)
        {
            if (mode is TemporalMode.Reset or TemporalMode.Override or TemporalMode.Recall)
                PerkBlast(UpgradeId.RewindBlast, endpoint);
        }

        internal void ResolvePerkLanding(PlaygroundPlayer player, bool worldInteractive)
        {
            if (!_playerEffects.ResolveSurfaceBlast(player.Capsule, worldInteractive, (float)TemporalTimeline.TickDuration,
                    out var contact, out var normal)) return;
            PerkBlast(UpgradeId.LandingBlast, contact, normal);
        }

        private void PerkBlast(UpgradeId id, Vector3 endpoint, Vector3? surfaceNormal = null)
        {
            var rank = Build.Level(id);
            if (rank == 0 || _perkBlasts == null || !_director.CanAffectWorld ||
                !_perkBlasts.TryRead(rank, out var damage, out var radius)) return;
            // The blast occurs at the settled endpoint and may use the run's ordinary
            // enemy damage multiplier, but never a shot prime or off-floor shot bonus.
            damage *= 1f + Build.Bonus(UpgradeId.GeneralDamage);
            if (surfaceNormal.HasValue)
                radius += Build.Definition(id)?.Radius ?? 1f;
            Detonate(endpoint, Build.BlastRadius(id,radius), damage, surfaceNormal);
        }

        private void OnAbilityCompleted(TemporalMode mode, Vector3 origin)
        {
            if (_playerEffects.Complete(mode))
            {
                _director.InvalidatePlayerFrame();
            }
            if (mode == TemporalMode.Override && Build.Definition(UpgradeId.ResidualMemory) is { } residual)
            {
                _director.InvalidateWorldFrame();
                foreach (var enemy in _director.CurrentEnemies)
                {
                    enemy.ApplyInstability(Build.Bonus(UpgradeId.ResidualMemory), residual.Seconds);
                }

                _director.CurrentBoss?.ApplyInstability(Build.Bonus(UpgradeId.ResidualMemory), residual.Seconds);
            }
            else if (mode == TemporalMode.Recall && Build.Definition(UpgradeId.BadTake) is { } badTake)
            {
                Detonate(origin, badTake.Radius, Build.Bonus(UpgradeId.BadTake));
            }
        }

        private void Detonate(Vector3 origin, float radius, float damage, Vector3? surfaceNormal = null)
        {
            _director.InvalidateWorldFrame();
            if (surfaceNormal is Vector3 normal)
                _director.PublishImpact(new ProjectileImpact(origin, normal, default, false, false, true, explosion: true, blastRadius: radius));
            else
                Echo = new RecallEchoPresentation.Snapshot(origin, radius, RecallEchoPresentation.Duration);
            foreach (var enemy in _director.CurrentEnemies)
            {
                if (!enemy.EncounterReady || !enemy.Health.Alive)
                {
                    continue;
                }

                var target = enemy.Body.ClosestPoint(origin);
                if ((target - origin).sqrMagnitude <= radius * radius && !Physics.Linecast(origin, target, _blastObstacles, QueryTriggerInteraction.Ignore))
                {
                    _director.DamageTarget(enemy, enemy.Body, damage, out _, point: target, tint: new Color(0.78f, 0.56f, 1f));
                }
            }

            if (_director.CurrentBoss is { } boss && boss.Health.Alive && boss.BlastHitbox(origin) is { } hitbox)
            {
                var delta = hitbox.ClosestPoint(origin) - origin;
                var distance = delta.magnitude;
                if (distance <= radius && (distance < 0.01f || !Physics.Raycast(origin, delta / distance, distance - 0.01f, _blastObstacles, QueryTriggerInteraction.Ignore)))
                {
                    _director.DamageTarget(boss, hitbox, damage, out _, point: origin + delta, tint: new Color(0.78f, 0.56f, 1f));
                }
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void DebugRestartWithSeed(int seed)
        {
            s_nextDebugSeed = seed;
            GetComponent<SectorRoute>().Restart();
        }

        internal RunUpgradeDefinition[] DebugDefinitions => _catalog.Definitions;

        internal bool DebugGrant(RunUpgradeDefinition definition)
        {
            if (Selection.Count > 0 || !_director.HasLivingPlayer || !Build.Acquire(definition))
            {
                return false;
            }

            ApplyAcquisition(definition);
            _director.SealHistory();
            return true;
        }
#endif
    }
}

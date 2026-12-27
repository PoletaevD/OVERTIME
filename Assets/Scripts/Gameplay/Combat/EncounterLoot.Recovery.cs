using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed partial class EncounterLoot
    {
        private sealed class Supply
        {
            internal bool Chrono, Coin, PendingRoll, Large;
            internal bool Heavy, ClockOutManaged, ClockOutParked;
            internal double ChanceDraw, KindDraw;
            internal long CoinKey;
            internal SecurityEnemy Source;
            internal float BossThreshold;
            internal int BossPlate = -1;
            internal bool Paid;
            internal Transform Model;
            internal Transform Face;
            internal Transform Credit;
            internal VendingEjection Ejection;
            internal bool VendingSphere;
            internal bool RiskMedkit;
            internal int FlightId;
            internal TrailRenderer Streak;
            internal Vector3 From, To, Lift;
            internal double SpawnTime, LastTime;
        }

        internal const int BaseCoinCredits = 10;
        internal const int RiskMedkitHealth = 50;
        private const float OrbCharge = 15f;
        private const int KitHealth = 20;
        private const float CommonSupplyChance = .17f;
        private const float HeavySupplyChance = .30f;
        private const double ChronoShare = .56d;
        private const double RandomChronoDropScale = .25d;
        private const float BossMinSpacing = .21f;
        private const float BossMaxSpacing = .29f;
        private const float ExecutorMinSpacing = .145f;
        private const float ExecutorMaxSpacing = .175f;
        private readonly List<Supply> _supplies = new(12);
        private RunUpgradeState _build;
        private TemporalDirector _director;
        private SectorRoute _route;
        private CombatHealth _boss;
        private ExecutorBossController _executor;
        private int _executorPlateSeed;
        private System.Random _lootRandom;
        private float _nextGate;
        private float _supplyClock;

        private void PrepareRecovery(RouteNode node, int seed, SectorRoute route, TemporalDirector director)
        {
            _route = route;
            _director = director;
            _build = route.Progression.Build;
            // A separate deterministic stream: neither the route nor the next protocol
            // changes because a player collected a drop or rewound over a kill.
            _lootRandom = new System.Random(unchecked(seed * 613 ^ node.Id * 7919 ^ node.Variant * 29 ^ 0x52455354));
            var encounter = _room.Encounter;
            _executor = encounter.Boss;
            if (_executor != null)
            {
                _executorPlateSeed = unchecked(seed * 607 ^ node.Id * 5471 ^ node.Variant * 313 ^ 0x45583031);
                _executor.PlateBroken += OnExecutorPlateBroken;
            }
            _boss = _executor != null ? _executor.Health : encounter.Registrar?.Health;
            if (_boss != null)
            {
                _nextGate = 1f - GateSpacing();
                _boss.Damaged += OnBossDamage;
                return;
            }

            // Freeze random draws per authored enemy, not the build: perk levels are sampled at
            // the first real kill. Rewinding never rerolls the result or restores a paid credit.
            var coins = new System.Random(unchecked(seed*193 ^ node.Id*4093 ^ node.Variant*79 ^ 0x434F494E));
            for(var index=0; index<encounter.Enemies.Length; index++)
            {
                var enemy=encounter.Enemies[index];
                var heavy = enemy.Kind is SecurityEnemyKind.Auditor or SecurityEnemyKind.Enforcer;
                _supplies.Add(new Supply { Source=enemy, Heavy=heavy, PendingRoll=true, ChanceDraw=_lootRandom.NextDouble(), KindDraw=_lootRandom.NextDouble() });
                long key=((long)node.Id << 32) | (uint)index;
                _supplies.Add(new Supply { Source=enemy, Coin=true, CoinKey=key, PendingRoll=true, ChanceDraw=coins.NextDouble() });
            }

            // Existing cache slots are now in-room resources, not inventory credits.
            if (node.Reward is RoomReward.AmmunitionCache or RoomReward.ChronoCache)
            {
                Physics.SyncTransforms();
                var sockets = _room.AmmoSockets;
                var position = sockets.Length == 0 ? RewardPosition(1.7f, 4f) :
                    OnSurface(sockets[_lootRandom.Next(sockets.Length)].position);
                AddRecovery(node.Reward == RoomReward.ChronoCache, position);
            }
        }

        private void OnDestroy()
        {
            if (_boss != null) _boss.Damaged -= OnBossDamage;
            if (_executor != null) _executor.PlateBroken -= OnExecutorPlateBroken;
        }

        internal static bool ResolveSupply(bool heavy, double roll, double kind, float orbBonus, float medkitBonus, out bool chrono)
        {
            var baseChance=heavy ? HeavySupplyChance : CommonSupplyChance;
            var orbChance=baseChance*ChronoShare*(1d+Mathf.Max(0f,orbBonus));
            var kitChance=baseChance*(1d-ChronoShare)*(1d+Mathf.Max(0f,medkitBonus));
            var total=orbChance+kitChance;
            chrono=kind<orbChance/total;
            // Keep the original kind draw and medkit acceptance window. Thin only
            // rolls that would have awarded a chrono orb; removed orbs stay empty.
            var threshold=System.Math.Min(1d,total);
            return roll < (chrono ? threshold * RandomChronoDropScale : threshold);
        }
        internal static bool TryRollEnemySupply(SecurityEnemyKind kind, float bonus, System.Random random, out bool chrono) =>
            ResolveSupply(kind is SecurityEnemyKind.Auditor or SecurityEnemyKind.Enforcer,
                random.NextDouble(), random.NextDouble(),bonus,bonus,out chrono);
        internal static float CoinDropChance(float bonus) => Mathf.Clamp01(.25f*(1f+bonus));

        private float GateSpacing() => _executor != null
            ? Mathf.Lerp(ExecutorMinSpacing, ExecutorMaxSpacing, (float)_lootRandom.NextDouble())
            : Mathf.Lerp(BossMinSpacing, BossMaxSpacing, (float)_lootRandom.NextDouble());

        internal static bool ExecutorPlateChrono(int seed, int plate) =>
            new System.Random(unchecked(seed * 1511 ^ plate * 2017 ^ 0x504C4154)).NextDouble() < .5d;

        private void OnExecutorPlateBroken(int index, Vector3 position)
        {
            foreach (var existing in _supplies)
                if (existing.BossPlate == index) return;

            // Stable roll per plate in this room. Paid supplies stay paid because
            // CHRONO pickups are irreversible (rewinding over a plate cannot refill them).
            var landing = BossLanding(position);
            var drop = AddRecovery(ExecutorPlateChrono(_executorPlateSeed, index), landing);
            drop.BossPlate = index;
            EmitDrop(drop,position,landing,_room.transform.up,true);
        }

        private void OnBossDamage(DamageResult damage)
        {
            if (damage.Killed || damage.PreciseAmount <= 0f) return;
            var fraction = _executor != null ? 1f - _executor.FightDamageFraction : _boss.PreciseCurrent / _boss.Maximum;
            if (_room.Encounter.Registrar != null)
            {
                // Match the Registrar's existing pattern and speed changes.
                if (fraction <= MeridianRegistrar.AuditFraction) _route.CompletePhase(1);
                if (fraction <= MeridianRegistrar.FastFraction) _route.CompletePhase(2);
            }

            // Health thresholds, not hit counts. Overlapping bursts and rewinds can
            // neither reroll nor duplicate a gate. Hide unclaimed orbs before the gate.
            while (_nextGate > .04f && fraction <= _nextGate)
            {
                var position = BossLanding();
                var drop = AddRecovery(true, position);
                drop.BossThreshold = _nextGate;
                EmitDrop(drop,_boss.transform.position,position,_room.transform.up,true);
                _nextGate -= GateSpacing();
            }
        }

        private Vector3 BossLanding(Vector3? origin = null)
        {
            var zone = _room.Encounter.CombatZone;
            var centre = zone.transform.TransformPoint(zone.center);
            var boss = _room.Encounter.Boss;
            if (origin is Vector3 from) centre = Vector3.ProjectOnPlane(from - centre, _room.transform.up) + centre;
            else if (boss != null) centre = Vector3.ProjectOnPlane(boss.transform.position - centre, _room.transform.up) + centre;
            var up = _room.transform.up;
            var angle = origin.HasValue
                ? (float)new System.Random(_executorPlateSeed ^ Mathf.RoundToInt(centre.x * 17f + centre.z * 31f)).NextDouble() * 360f
                : (float)_lootRandom.NextDouble() * 360f;
            for (var attempt = 0; attempt < 9; attempt++)
            {
                var radial = Quaternion.AngleAxis(angle + attempt * 137.5f, up) * _room.transform.forward;
                var radius = origin.HasValue ? (attempt < 5 ? 3.1f : 4.2f) : (attempt < 5 ? 4.8f : 3.2f);
                var probe = centre + radial * radius;
                if (!zone.bounds.Contains(probe)) continue;
                if (!Physics.Raycast(probe, -up, out var hit, 48f, 1, QueryTriggerInteraction.Ignore)) continue;
                var point = hit.point + up * .52f;
                if (Vector3.Dot(hit.normal, up) > .75f && !Physics.CheckSphere(point, .31f, 1, QueryTriggerInteraction.Ignore)) return point;
            }
            return OnSurface(zone.transform.TransformPoint(zone.center));
        }

        internal void DropRiskMedkit()
        {
            if (_supplies.Exists(drop => drop.RiskMedkit)) return; // local safeguard, even after pickup
            Physics.SyncTransforms();
            var drop = new Supply { RiskMedkit = true };
            _supplies.Add(drop);
            var pad=RewardPosition(-1.3f, 1.7f);
            SpawnSupply(drop,pad);
            EmitDrop(drop,pad,pad,_room.transform.up,true);
        }

        private Supply AddRecovery(bool chrono, Vector3 position)
        {
            var drop = new Supply { Chrono = chrono };
            _supplies.Add(drop);
            SpawnSupply(drop, position);
            return drop;
        }

        private void AdvanceRecovery(PlaygroundPlayer player, bool collect, long? clockOutAward)
        {
            var capsule = player.Capsule;
            var contactRadius = .66f*(1f + _build.Bonus(UpgradeId.PickupMagnet));
            var aim = player.AimRay;
            if (collect) _supplyClock += Time.unscaledDeltaTime;
            for (var i = 0; i < _supplies.Count; ++i)
            {
                var drop = _supplies[i];
                if (drop.Paid || drop.ClockOutParked || drop.Ejection != null && !drop.Ejection.Settled) continue;
                if (drop.Source != null)
                {
                    if (!drop.Source.EncounterReady || drop.Source.Health.Alive)
                    {
                        if (drop.Model != null && drop.Model.gameObject.activeSelf) drop.Model.gameObject.SetActive(false);
                        continue;
                    }
                    if (drop.PendingRoll)
                    {
                        drop.PendingRoll=false;
                        bool rolled=drop.Coin ? drop.ChanceDraw < CoinDropChance(_build.Bonus(UpgradeId.CoinChance)) :
                            ResolveSupply(drop.Heavy,drop.ChanceDraw,drop.KindDraw,_build.Bonus(UpgradeId.EnergyOrbChance),_build.Bonus(UpgradeId.MedkitChance),out drop.Chrono);
                        if (!rolled) { drop.Paid=true; continue; }
                    }
                    if (drop.Model == null || !drop.Model.gameObject.activeSelf)
                    {
                        var source = drop.Source.Body;
                        var pos = source.enabled ? source.bounds.center : drop.Source.transform.position;
                        var up = _room.transform.up;
                        var pad = OnSurface(pos);
                        var origin = pos + up*Mathf.Max(0f,Vector3.Dot(pad-pos,up));
                        SpawnSupply(drop,pad);
                        EmitDrop(drop,origin,pad,up);
                    }
                }
                if (drop.BossThreshold > 0f || drop.BossPlate >= 0)
                {
                    var visible = drop.BossPlate >= 0 ? _executor != null && _executor.IsPlateBroken(drop.BossPlate)
                        : (_executor != null ? 1f - _executor.FightDamageFraction : _boss.PreciseCurrent / _boss.Maximum) <= drop.BossThreshold;
                    if (visible != drop.Model.gameObject.activeSelf)
                    {
                        drop.Model.gameObject.SetActive(visible);
                        if (visible && drop.Streak != null)
                        {
                            drop.SpawnTime=drop.LastTime=_director.WorldTimeline.Position;
                            drop.Streak.Clear();
                        }
                    }
                    if (!visible) continue;
                }
                PresentDrop(drop);
                var item = drop.Model.position;
                var direction = item - aim.origin;
                if (direction.sqrMagnitude > .0001f) drop.Face.rotation = Quaternion.LookRotation(direction, player.AimUp);
                var pulse = player.ReducedMotion ? 0f : Mathf.Sin(_supplyClock * 3.6f + i);
                drop.Face.localPosition = Vector3.up * (.055f * pulse);
                if (drop.Credit != null)
                    drop.Credit.localRotation = player.ReducedMotion ? Quaternion.identity :
                        Quaternion.Euler(12f, _supplyClock * 103f + i * 19f, 0f);
                if (!collect || (drop.ClockOutManaged && clockOutAward != drop.CoinKey)) continue;
                var contact = capsule.ClosestPoint(item);
                if ((item - contact).sqrMagnitude > contactRadius * contactRadius ||
                    Physics.Linecast(contact, item, 1, QueryTriggerInteraction.Ignore)) continue;
                if (drop.Coin)
                {
                    if (!player.Combat.Alive) continue;
                    var credited = _build.CreditCoinOnce(drop.CoinKey, drop.Large ? RoomRewardChoices.LargeCoinCredits : BaseCoinCredits, out var heals);
                    var healing = 0;
                    if (credited && heals)
                    {
                        var hp = player.Combat.Health;
                        var previous = hp.Current;
                        hp.RestorePrecise(hp.PreciseCurrent + 3f);
                        healing = hp.Current - previous;
                        if (healing > 0) _director.InvalidatePlayerFrame();
                    }
                    // Updated only on physical eligible contact above. Hide and
                    // retire the world pickup before publishing one feedback cue.
                    drop.Paid = true;
                    drop.Model.gameObject.SetActive(false);
                    if (credited) _director.ConfirmCreditPickup(healing);
                    continue;
                }
                else if (!TryCollect(drop.Chrono, player.Combat.Health, drop.RiskMedkit, drop.Large)) continue;
                drop.Paid = true;
                drop.Model.gameObject.SetActive(false);
            }
        }

        private bool TryCollect(bool chrono, CombatHealth health, bool riskMedkit, bool large)
        {
            if (!health.Alive) return false;
            var energy = _director.Energy;
            var hp = health.Current;
            var charge = energy.Current;
            bool ammoGained=false;
            if (chrono)
            {
                if (large) energy.Recharge();
                else energy.AddEnergy(OrbCharge);
                var fraction=_build.Bonus(UpgradeId.OrbMagazine);
                if (fraction>0f && _weapon != null)
                    ammoGained=_weapon.TryCollectOrbAmmo(Mathf.CeilToInt(_weapon.MagazineCapacity*fraction-0.00001f),_build.Powered(Circuit.LiveCircuit));
            }
            else if (hp < health.Maximum)
            {
                if (large) health.RestorePrecise(health.PreciseCurrent + RoomRewardChoices.LargeKitHP);
                else health.Restore(hp + (riskMedkit ? RiskMedkitHealth : KitHealth));
            }
            else if (!riskMedkit && _build.Powered(Circuit.SupplyChain) && charge<energy.Maximum) energy.AddEnergy(5f);
            var gained=energy.Current-charge;
            if (health.Current==hp && gained<=0f && !ammoGained) return false;
            _director.InvalidatePlayerFrame();
            _director.ConfirmRecovery(health.Current - hp, gained);
            return true;
        }

        private void SpawnSupply(Supply drop, Vector3 position)
        {
            if (drop.Model != null)
            {
                drop.Model.position = position;
                drop.Model.gameObject.SetActive(true);
                return;
            }
            var tint = drop.Coin ? new Color(1.13f,1.25f,.164f) : drop.Chrono ? new Color(.15f, 2.7f, 4.4f) : new Color(.28f, 3.6f, 1.15f);
            var label = drop.Large ? (drop.Coin ? "LARGE REWARD / 60 CREDITS" :
                drop.Chrono ? "LARGE REWARD / CHRONO REFILL" : "LARGE REWARD / +50 HP") :
                drop.Coin ? "Meridian credit" : drop.Chrono ? "Chrono Orb" :
                drop.VendingSphere ? "HP Sphere" : drop.RiskMedkit ? "Risk Route Medkit" : "Medkit";
            var model = drop.Model = Root(label, position);
            var face = drop.Face = new GameObject("Recovery beacon").transform;
            face.SetParent(model, false);
            if(drop.Large)
            {
                face.localScale=Vector3.one*1.72f;
                Ring(model,.56f,.034f,tint,true);
                Ring(model,.66f,.016f,tint,true);
            }
            Ring(model, .29f, .018f, tint, true);
            Ring(face, .32f, .017f, tint, false);
            Part(model, new Vector3(0f, -.34f, 0f), new Vector3(.02f, .28f, .02f), _emitter, tint);
            if (drop.Coin)
            {
                drop.Credit = MeridianCreditModel.Attach(face);
                if (drop.Credit == null)
                {
                    var edge = Ring(face, .14f, .044f, tint, false);
                    Ring(face, .095f, .016f, tint, false);
                    Part(edge, Vector3.zero, new Vector3(.045f, .17f, .035f), _emitter, tint);
                    Part(edge, Vector3.zero, new Vector3(.14f, .038f, .035f), _emitter, tint);
                }
            }
            else if (drop.Chrono || drop.VendingSphere)
            {
                var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                core.name = drop.Chrono ? "Chrono core" : "Medical core";
                core.GetComponent<Collider>().enabled = false;
                core.transform.SetParent(face, false);
                core.transform.localScale = Vector3.one * .31f;
                var renderer = core.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.sharedMaterial = _emitter;
                _colorBlock.SetColor(s_color, tint * .6f);
                renderer.SetPropertyBlock(_colorBlock);
                var orbit = Ring(face, .26f, .027f, drop.Chrono ? new Color(3.2f, 3.8f, 4f) : new Color(.65f, 3.4f, 1.65f), false);
                orbit.localRotation = Quaternion.Euler(55f, 0f, 28f);
            }
            else
            {
                Part(face, Vector3.zero, new Vector3(.46f, .36f, .18f), _shell);
                Part(face, Vector3.back * .105f, new Vector3(.31f, .092f, .038f), _emitter, tint);
                Part(face, Vector3.back * .105f, new Vector3(.092f, .31f, .038f), _emitter, tint);
                Part(face, Vector3.up * .19f, new Vector3(.17f, .047f, .1f), _shell);
                if (drop.RiskMedkit) face.localScale = Vector3.one * 1.25f;
            }
        }

        private Transform Ring(Transform root, float radius, float width, Color color, bool floor)
        {
            var line = new GameObject(floor ? "Landing halo" : "Beacon rim").AddComponent<LineRenderer>();
            line.transform.SetParent(root, false);
            line.useWorldSpace = false;
            line.sharedMaterial = _emitter;
            line.shadowCastingMode = ShadowCastingMode.Off;
            _colorBlock.SetColor(s_color, color);
            line.SetPropertyBlock(_colorBlock);
            line.widthMultiplier = width;
            line.loop = true;
            line.positionCount = 32;
            for (int i = 0; i < line.positionCount; i++)
            {
                var t = i * (2f * Mathf.PI / line.positionCount);
                var x = radius * Mathf.Cos(t);
                var y = radius * Mathf.Sin(t);
                line.SetPosition(i, floor ? new Vector3(x, -.48f, y) : new Vector3(x, y, 0f));
            }
            return line.transform;
        }
    }
}

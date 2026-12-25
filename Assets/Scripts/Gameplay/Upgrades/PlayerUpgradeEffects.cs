using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal sealed class PlayerUpgradeEffects
    {
        private readonly RunUpgradeState _build;
        private readonly GravityMotor _motor;
        private readonly CombatWeapon _weapon;
        private Snapshot _state;
        private bool _canFeed = true;

        // A player-only rewind can restore an armed pose, never an already-spent reward.
        private readonly HashSet<int> _knifeSiphonTargets = new();
        private readonly HashSet<long> _spentPerkProcs = new();
        private long _nextPerkProc;

        internal PlayerUpgradeEffects(RunUpgradeState build, GravityMotor motor, CombatWeapon weapon)
        {
            _build = build;
            _motor = motor;
            _weapon = weapon;
            _motor.SurfaceChanged += OnSurfaceChanged;
        }

        internal Snapshot State => _state;
        internal bool Charged => ActivePerkProc(_state.KnifePrimerProc) || ActivePerkProc(_state.SwapShotProc) ||
            _state.Orbit > 0f || _state.Kinetic > 0f || _state.SecondDraft > 0f || _state.Exchange > 0f || _state.BladeAndBullet > 0f;
        internal float MeleeExtraReach => _state.MagneticExecution > 0f ? _build.Definition(UpgradeId.MagneticExecution)?.Radius ?? 0f : 0f;
        private bool OffFloor => _motor.SurfaceLock == null && _motor.Magnetic &&
            Vector3.Dot(_motor.Up, Vector3.up) < .72f;

        private float GravityBonus => OffFloor ? _build.Bonus(UpgradeId.GravityDamage) : 0f;

        internal float MeleeDamageMultiplier => (1f + _build.Bonus(UpgradeId.GeneralDamage)) *
            (1f + GravityBonus) * Boost(_state.MagneticExecution, UpgradeId.MagneticExecution);

        internal void ResolveMelee(Ray aim, in RoomTargetMask hits, TemporalDirector director, float swingDamage = 0f)
        {
            var wave = _build.Bonus(UpgradeId.KnifeWave);
            if (wave > 0f && swingDamage > 0f)
            {
                director.PlayerProjectiles.LaunchKnifeWave(aim, 9f, swingDamage * wave, hits, piercing: true);
                return;
            }

            _state.MagneticExecution = 0f;
            _state.Cloak = 0f;
            if (_state.TimeSever > 0f && _build.Definition(UpgradeId.TimeSever) is { } sever)
            {
                _state.TimeSever = 0f;
                director.PlayerProjectiles.Explode(aim.origin, sever.Radius, sever.Magnitude, director.PlayerCapsule.transform, true);
            }

            // Keep a single wave and the direct hit mask even when both wave sources are armed.
            var edge = _build.Definition(UpgradeId.ExtendedEdge);
            if (_state.Aftercut > 0f)
            {
                _state.Aftercut = 0f;
                director.PlayerProjectiles.LaunchKnifeWave(aim, Mathf.Max(ProtocolCircuits.WaveRange, edge?.Radius ?? 0f), Mathf.Max(ProtocolCircuits.WaveDamage, edge?.Magnitude ?? 0f), hits);
            }
            else if (edge != null)
            {
                director.PlayerProjectiles.LaunchKnifeWave(aim, edge.Radius, edge.Magnitude, hits);
            }
        }

        internal void ConfirmMeleeContact()
        {
            _state.BladeAndBullet = Duration(UpgradeId.BladeAndBullet);
        }

        internal void ConfirmDirectKnifeContact(int rewardId, CombatHealth health)
        {
            ConfirmMeleeContact();
            if (_build.Bonus(UpgradeId.KnifePrimer) > 0f)
                _state.KnifePrimerProc = ++_nextPerkProc;

            // "First hit" is per actual target, not per ownership/rank of the perk.
            if (rewardId <= 0 || !_knifeSiphonTargets.Add(rewardId)) return;
            var heal = Mathf.RoundToInt(_build.Bonus(UpgradeId.KnifeSiphon));
            if (heal > 0 && health != null && health.Alive)
                health.RestorePrecise(health.PreciseCurrent + heal);
        }

        internal float IncomingDamageMultiplier => Protection(_state.QualityAssurance, UpgradeId.QualityAssurance) * Protection(_state.SafeReturn, UpgradeId.SafeReturn) * (_state.Cloak > 0f ? ProtocolCircuits.GuardScale : 1f);

        internal float ModifyShotDamage(float damage, float extraBonus = 0f)
        {
            // Damage-from-this-shot bonuses share a single additive bucket.
            var shotBonus = extraBonus + GravityBonus;
            if (ActivePerkProc(_state.KnifePrimerProc)) shotBonus += _build.Bonus(UpgradeId.KnifePrimer);
            if (ActivePerkProc(_state.SwapShotProc)) shotBonus += _build.Bonus(UpgradeId.SwapShot);
            damage *= 1f + shotBonus;
            var freefall = _motor.Grounded ? 1f : 1f + _build.Bonus(UpgradeId.Freefall);
            var vertical = _motor.Magnetic && _motor.Grounded && Vector3.Dot(_motor.Up, Vector3.up) < 0.5f ? 1f + _build.Bonus(UpgradeId.VerticalAdvantage) : 1f;
            var closing = extraBonus > 0f && _weapon.Magazine==1 && ActivePerkProc(_state.KnifePrimerProc) && _build.Powered(Circuit.ClosingArgument)
                ? _weapon.Tuning(_weapon.ActiveSlot).Damage*.15f : 0f;
            return closing + damage * Boost(_state.Kinetic, UpgradeId.KineticCharge) * Boost(_state.SecondDraft, UpgradeId.SecondDraft) * Boost(_state.ExploitWindow, UpgradeId.ExploitWindow) * Boost(_state.Exchange, UpgradeId.TacticalExchange) * Boost(_state.BladeAndBullet, UpgradeId.BladeAndBullet) * freefall * vertical;
        }

        internal void ConfirmShot()
        {
            SpendPerkProc(ref _state.KnifePrimerProc);
            SpendPerkProc(ref _state.SwapShotProc);
            _state.Kinetic = 0f;
            _state.SecondDraft = 0f;
            _state.Exchange = 0f;
            _state.BladeAndBullet = 0f;
            _state.Cloak = 0f;
            _state.Orbit = 0f;

            // CombatWeapon confirms once per successful volley, after magazine consumption.
            if (_state.ReserveCooldown <= 0f && _build.Powered(Circuit.Reserve) && _weapon.Magazine == 0 && _weapon.TryAutoFeed(ProtocolCircuits.FeedRounds))
            {
                _state.ReserveCooldown = ProtocolCircuits.FeedCooldown;
            }
        }

        internal void CompleteSwitch()
        {
            if (_build.Bonus(UpgradeId.SwapShot) > 0f)
                _state.SwapShotProc = ++_nextPerkProc;

            if (_state.ExchangeCooldown <= 0f && _build.Definition(UpgradeId.TacticalExchange) is { } exchange)
            {
                _state.Exchange = exchange.Seconds;
                _state.ExchangeCooldown = exchange.Limit;
            }
        }

        internal void Simulate(float step, bool canFeed = true)
        {
            _canFeed = canFeed;
            _state.Cloak = Mathf.Max(0f, _state.Cloak - step);
            _state.Aftercut = Mathf.Max(0f, _state.Aftercut - step);
            _state.Orbit = Mathf.Max(0f, _state.Orbit - step);
            _state.ReserveCooldown = Mathf.Max(0f, _state.ReserveCooldown - step);
            _state.Exchange = Mathf.Max(0f, _state.Exchange - step);
            _state.ExchangeCooldown = Mathf.Max(0f, _state.ExchangeCooldown - step);
            _state.Kinetic = Mathf.Max(0f, _state.Kinetic - step);
            _state.AutoFeed = Mathf.Max(0f, _state.AutoFeed - step);
            _state.SecondDraft = Mathf.Max(0f, _state.SecondDraft - step);
            _state.QualityAssurance = Mathf.Max(0f, _state.QualityAssurance - step);
            _state.ExploitWindow = Mathf.Max(0f, _state.ExploitWindow - step);
            _state.SafeReturn = Mathf.Max(0f, _state.SafeReturn - step);
            _state.TimeSever = Mathf.Max(0f, _state.TimeSever - step);
            _state.MagneticExecution = Mathf.Max(0f, _state.MagneticExecution - step);
            _state.BladeAndBullet = Mathf.Max(0f, _state.BladeAndBullet - step);
        }

        internal bool Complete(TemporalMode mode)
        {
            switch (mode)
            {
                case TemporalMode.Reset:
                    _state.SecondDraft = Duration(UpgradeId.SecondDraft);
                    _state.QualityAssurance = Duration(UpgradeId.QualityAssurance);
                    if (_build.Powered(Circuit.Reprint))
                    {
                        _weapon.TryAutoFeed(Mathf.Max(1, _weapon.MagazineCapacity / 3));
                    }
                    return _state.SecondDraft > 0f || _state.QualityAssurance > 0f || _build.Powered(Circuit.Reprint);
                case TemporalMode.Override:
                    _state.ExploitWindow = Duration(UpgradeId.ExploitWindow);
                    _state.Cloak = _build.Powered(Circuit.Cloak) ? ProtocolCircuits.GuardDuration : 0f;
                    return _state.ExploitWindow > 0f || _state.Cloak > 0f;
                case TemporalMode.Recall:
                    _state.SafeReturn = Duration(UpgradeId.SafeReturn);
                    _state.TimeSever = Duration(UpgradeId.TimeSever);
                    _state.Aftercut = _build.Powered(Circuit.Aftercut) ? ProtocolCircuits.WaveDuration : 0f;
                    return _state.SafeReturn > 0f || _state.TimeSever > 0f || _state.Aftercut > 0f;
                default:
                    return false;
            }
        }

        internal void Restore(in Snapshot snapshot)
        {
            _state = snapshot;
        }

        // A rotation or momentary contact is not a transition. Commit a new
        // support only after the actual motor confirms settled attachment.
        internal bool ResolveSurfaceBlast(CapsuleCollider capsule, bool worldInteractive, float step,
            out Vector3 origin, out Vector3 normal)
        {
            origin = normal = default;
            if (_build.Definition(UpgradeId.LandingBlast) is not { } perk || capsule == null) return false;
            if (_motor.SurfaceLock != null || _motor.CurrentTransitionReason == GravityMotor.TransitionReason.Spawn)
            {
                _state.SurfaceObserved = false;
                SpendPerkProc(ref _state.LandingProc);
                if (_motor.SurfaceLock != null) return false;
            }

            _state.SurfaceCooldown = Mathf.Max(0f, _state.SurfaceCooldown - step);
            var active = ActivePerkProc(_state.LandingProc);
            if (!worldInteractive && active)
            {
                SpendPerkProc(ref _state.LandingProc);
                active = false;
            }
            if (active)
                _state.SurfaceFuse = Mathf.Max(0f, _state.SurfaceFuse - step);

            var up = _motor.Up;
            if (_motor.Grounded && !_motor.Transitioning && Vector3.Dot(_motor.ContactNormal, up) > .82f)
            {
                if (!_state.SurfaceObserved)
                {
                    _state.SurfaceObserved = true;
                    _state.SettledUp = up;
                }
                else if (Vector3.Dot(_state.SettledUp, up) < .94f)
                {
                    _state.SettledUp = up;
                    if (worldInteractive && !active && _state.SurfaceCooldown <= 0f)
                    {
                        var center = capsule.transform.TransformPoint(capsule.center);
                        // Use the physical capsule extent along gravity, not the AABB
                        // projection (which overestimates clearance on rotated surfaces).
                        var axisIndex = capsule.direction;
                        var localAxis = axisIndex == 0 ? Vector3.right : axisIndex == 1 ? Vector3.up : Vector3.forward;
                        var axis = capsule.transform.TransformDirection(localAxis).normalized;
                        var scale = capsule.transform.lossyScale;
                        var axisScale = Mathf.Abs(scale[axisIndex]);
                        var radialScale = Mathf.Max(Mathf.Abs(scale[(axisIndex + 1) % 3]), Mathf.Abs(scale[(axisIndex + 2) % 3]));
                        var radius = capsule.radius * radialScale;
                        var halfCore = Mathf.Max(0f, capsule.height * axisScale * .5f - radius);
                        var extent = radius + Mathf.Abs(Vector3.Dot(axis, up)) * halfCore;
                        var contact = new Ray(center, -up);
                        _state.SurfacePosition = _motor.Surface.Raycast(contact, out var hit, extent + .35f)
                            ? hit.point + hit.normal * .11f : center - up * Mathf.Max(0f, extent - .11f);
                        _state.SurfaceNormal = hit.collider != null ? hit.normal : _motor.ContactNormal;
                        _state.SurfaceFuse = Mathf.Max(.12f, perk.Seconds);
                        _state.SurfaceCooldown = Mathf.Max(_state.SurfaceFuse + .16f, perk.Limit);
                        _state.LandingProc = ++_nextPerkProc;
                    }
                }
            }

            if (!active || _state.SurfaceFuse > 0f) return false;
            origin = _state.SurfacePosition;
            normal = _state.SurfaceNormal;
            SpendPerkProc(ref _state.LandingProc);
            return true;
        }

        internal void Unbind()
        {
            _motor.SurfaceChanged -= OnSurfaceChanged;
        }

        private bool ActivePerkProc(long id) => id != 0 && !_spentPerkProcs.Contains(id);

        private void SpendPerkProc(ref long id)
        {
            if (id != 0) _spentPerkProcs.Add(id);
            id = 0;
        }

        private void OnSurfaceChanged()
        {
            _state.Kinetic = Duration(UpgradeId.KineticCharge);
            if (_canFeed && _motor.Magnetic)
            {
                _state.MagneticExecution = Duration(UpgradeId.MagneticExecution);
                _state.Orbit = _build.Powered(Circuit.Orbit) ? ProtocolCircuits.OrbitDuration : 0f;
            }

            var feed = _build.Definition(UpgradeId.AutoFeed);
            if (_canFeed && _motor.Magnetic && feed != null && _state.AutoFeed <= 0f && _weapon.TryAutoFeed(Mathf.RoundToInt(_build.Bonus(UpgradeId.AutoFeed))))
            {
                _state.AutoFeed = feed.Seconds;
            }
        }

        private float Duration(UpgradeId id)
        {
            return _build.Definition(id)?.Seconds ?? 0f;
        }

        private float Boost(float remaining, UpgradeId id)
        {
            return remaining > 0f ? 1f + _build.Bonus(id) : 1f;
        }

        private float Protection(float remaining, UpgradeId id)
        {
            return remaining > 0f ? 1f - Mathf.Clamp01(_build.Bonus(id)) : 1f;
        }

        internal struct Snapshot
        {
            internal long KnifePrimerProc;
            internal long SwapShotProc;
            internal long LandingProc;
            internal bool SurfaceObserved;
            internal float SurfaceFuse, SurfaceCooldown;
            internal Vector3 SettledUp, SurfacePosition, SurfaceNormal;
            internal float Cloak;
            internal float Aftercut;
            internal float Orbit;
            internal float ReserveCooldown;
            internal float Kinetic;
            internal float AutoFeed;
            internal float SecondDraft;
            internal float QualityAssurance;
            internal float ExploitWindow;
            internal float SafeReturn;
            internal float Exchange;
            internal float ExchangeCooldown;
            internal float TimeSever;
            internal float MagneticExecution;
            internal float BladeAndBullet;
        }
    }
}

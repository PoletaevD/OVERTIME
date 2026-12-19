#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Overtime
{
    internal sealed class ExecutorDebugPanel : MonoBehaviour
    {
        public SectorRoute Route;
        public TemporalDirector Director;
        private bool _visible, _ammo, _time, _loop;
        private string _health;
        private ExecutorAttack _attack = ExecutorAttack.LaserSweep;
        private ExecutorCombo _combo = ExecutorCombo.ChargeLaser;
        private ExecutorNodes _open;
        private int _gizmos;
        private Vector2 _scroll;

        private void Update()
        {
            if (Keyboard.current?.f7Key.wasPressedThisFrame == true)
            {
                _visible = !_visible;
                Director.ControlledPlayer.SetRewardSelection(_visible);
                Cursor.lockState = _visible ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = _visible;
            }
            if (!_ammo && !_time) return;
            if (_ammo)
            {
                var weapon = Route.Weapon;
                if (weapon.Magazine <= 1 || weapon.Reserve < 8) Route.RefillExecutorTestAmmo();
            }
            if (_time && Director.Energy.Current < 95f) Director.Energy.Recharge();
        }

        private void OnGUI()
        {
            if (!_visible || Director.CurrentBoss is not { } boss) return;
            _health ??= boss.Health.Maximum.ToString();
            var state = boss.State;
            var width = Mathf.Min(510f, Screen.width - 30f);
            var height = Mathf.Min(755f, Screen.height - 30f);
            GUILayout.BeginArea(new Rect(15f, 15f, width, height), GUI.skin.box);
            GUILayout.Label("MERIDIAN / EXECUTOR EX-01   ·   F7");
            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.Label($"{state.Phase}  /  {state.Stage}   {state.Age:0.00}/{state.Duration:0.00}s");
            GUILayout.Label($"Attack {state.Attack}  ·  Next {state.Queued}  ·  {state.Schedule.Combo}");
            GUILayout.Label($"Open {state.OpenNodes}  ·  Vulnerable {state.ExposureLeft:0.00}s  ·  Speed {state.Speed:0.0} m/s");
            GUILayout.Label($"World {Director.WorldTimeline.Rate:0.00}× {Director.WorldTimeline.Direction}  ·  {Director.Mode}  ·  Bolts {boss.ActiveProjectiles}");
            GUILayout.Label($"Armor {state.ArmorDamage:0.00}   Weak {state.ExposedDamage:0.00}   Bare {state.BareDamage:0.00}   Total {state.ArmorDamage + state.ExposedDamage + state.BareDamage:0.00}   {state.Clock:0.0}s");
            GUILayout.Label($"HP {boss.Health.PreciseCurrent:0.00} / {boss.Health.Maximum}   ·   {_attack} cooldown {Mathf.Max(0, state.Schedule.Cooldowns.At(_attack) - state.Clock):0.0}s");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Start Fight")) StartFight();
            if (GUILayout.Button("Restart Fight")) Route.Restart();
            if (GUILayout.Button("Reset Player")) ResetPlayer();
            if (GUILayout.Button("Reset Boss"))
            {
                if (Route.Current.State == EncounterState.Active)
                {
                    boss.DebugLoop = ExecutorAttack.None;
                    boss.DebugPaused = false;
                    boss.ResetState();
                    boss.Begin();
                    _open = ExecutorNodes.None;
                    Director.SealHistory();
                }
                else Route.Restart();
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Kill Boss")) boss.DebugHealth(0);
            if (GUILayout.Button("Kill Player")) { Director.ExecutorTestInvulnerable = false; Director.DamagePlayer(10000); }
            if (GUILayout.Button(boss.DebugPaused ? "Resume Boss AI" : "Pause Boss AI")) boss.DebugPaused = !boss.DebugPaused;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Set Phase 1")) boss.DebugPhase(ExecutorPhase.Lockdown);
            if (GUILayout.Button("Set Phase 2")) boss.DebugPhase(ExecutorPhase.Pursuit);
            if (GUILayout.Button("Set Phase 3")) boss.DebugPhase(ExecutorPhase.Overdrive);
            _health = GUILayout.TextField(_health, GUILayout.Width(62));
            if (GUILayout.Button("Set HP") && float.TryParse(_health, out var value)) boss.DebugHealth(value);
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            foreach (ExecutorAttack attack in Enum.GetValues(typeof(ExecutorAttack)))
                if (attack != ExecutorAttack.None && GUILayout.Toggle(attack == _attack, attack.ToString(), GUI.skin.button)) _attack = attack;
            GUILayout.BeginHorizontal();
            _loop = GUILayout.Toggle(_loop, "Loop selected");
            if (GUILayout.Button("Force Attack")) { boss.DebugPaused = false; boss.DebugLoop = _loop ? _attack : ExecutorAttack.None; boss.DebugForce(_attack); }
            if (GUILayout.Button("Stop Attack")) { boss.DebugLoop = ExecutorAttack.None; boss.DebugForce(ExecutorAttack.None); }
            if (GUILayout.Button("Surface Purge")) boss.DebugPurge();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Previous Combo")) _combo = (ExecutorCombo)Mathf.Max(1, (int)_combo - 1);
            if (GUILayout.Button(_combo.ToString())) { boss.DebugPaused = false; boss.DebugCombo(_combo); }
            if (GUILayout.Button("Next Combo")) _combo = (ExecutorCombo)Mathf.Min(5, (int)_combo + 1);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Fold")) boss.DebugTransform(true);
            if (GUILayout.Button("Unfold")) boss.DebugTransform(false);
            if (GUILayout.Button("Jump")) boss.DebugForce(ExecutorAttack.CrushingLeap);
            if (GUILayout.Button("Walk")) boss.DebugForce(ExecutorAttack.MechanicalPursuit);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            for (var index = 0; index < 6; index++)
            {
                var node = (ExecutorNodes)(1 << index);
                if (GUILayout.Button(node.ToString())) { _open ^= node; boss.DebugExpose(_open); }
            }
            if (GUILayout.Button("Close All")) { _open = ExecutorNodes.None; boss.DebugExpose(_open, true); }
            GUILayout.EndHorizontal();

            Director.ExecutorTestInvulnerable = GUILayout.Toggle(Director.ExecutorTestInvulnerable, "Invulnerability");
            _ammo = GUILayout.Toggle(_ammo, "Unlimited ammunition");
            _time = GUILayout.Toggle(_time, "Unlimited temporal energy");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restore Health")) Director.ControlledPlayer.Combat.Health.Restore(Director.ControlledPlayer.Combat.Health.Maximum);
            if (GUILayout.Button("Restore Ammunition")) Route.RefillExecutorTestAmmo();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Route.Weapon.AuthoredPrimary.name)) Route.Weapon.DebugEquip(Route.Weapon.AuthoredPrimary);
            foreach (var weapon in Route.SecondaryOptions)
                if (GUILayout.Button(weapon.name)) Route.Weapon.DebugEquip(weapon);
            GUILayout.EndHorizontal();

            var labels = new[] { "Hitboxes", "Nodes", "Charge / leap trajectory", "Damage zones", "Landing / target", "Attack direction" };
            for (var index = 0; index < labels.Length; index++)
            {
                var bit = 1 << index;
                var active = GUILayout.Toggle((_gizmos & bit) != 0, labels[index]);
                _gizmos = active ? _gizmos | bit : _gizmos & ~bit;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void StartFight()
        {
            var arena = Route.ActiveRoom.GetComponent<ExecutorArena>();
            Director.ControlledPlayer.PlaceAt(arena.Center.position - arena.Center.forward * 10f + arena.Center.up * .9f, arena.Center.rotation);
            Physics.SyncTransforms();
            Director.Advance(0d, default);
        }

        private void ResetPlayer()
        {
            var player = Director.ControlledPlayer;
            player.Combat.ResetState();
            player.SetGameOver(false);
            player.PlaceAt(Route.ActiveRoom.Entry.position, Route.ActiveRoom.Entry.rotation);
            Director.InvalidatePlayerFrame();
        }

        private void OnDrawGizmos()
        {
            if (!Application.isPlaying || Director == null || Director.CurrentBoss is not { } boss) return;
            var frame = boss.State;
            var plan = frame.Motion;
            if ((_gizmos & 1) != 0)
            {
                Gizmos.color = Color.gray;
                foreach (var hitbox in boss.Rig.Armor) Gizmos.DrawWireCube(hitbox.bounds.center, hitbox.bounds.size);
            }
            if ((_gizmos & 2) != 0)
            {
                for (var index = 0; index < boss.Rig.Nodes.Length; index++)
                {
                    var collider = boss.Rig.Nodes[index];
                    Gizmos.color = (frame.OpenNodes & (ExecutorNodes)(1 << index)) != 0 ? Color.red : Color.yellow;
                    Gizmos.DrawWireSphere(collider.bounds.center, collider.bounds.extents.magnitude * .68f);
                }
            }
            if ((_gizmos & 4) != 0)
            {
                Gizmos.color = Color.cyan;
                var previous = plan.Start;
                for (var index = 1; index <= 16; index++)
                {
                    var t = index / 16f;
                    var point = Vector3.Lerp(plan.Start, plan.End, t);
                    if (boss.Attacks.IsLeap(frame.Attack)) point = boss.Attacks.LeapPosition(plan, t);
                    Gizmos.DrawLine(previous, point);
                    previous = point;
                }
            }
            if ((_gizmos & 8) != 0) { Gizmos.color = Color.magenta; Gizmos.DrawWireSphere(plan.Target, plan.Radius); }
            if ((_gizmos & 16) != 0) { Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(plan.Target, .45f); Gizmos.DrawWireSphere(boss.Target, .22f); }
            if ((_gizmos & 32) != 0) { Gizmos.color = Color.red; Gizmos.DrawLine(plan.BeamStart, plan.BeamEnd); Gizmos.DrawRay(plan.Start, plan.Direction * 5f); }
        }
    }
}
#endif


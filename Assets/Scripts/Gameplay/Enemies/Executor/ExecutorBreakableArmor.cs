using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal sealed class ExecutorBreakableArmor : MonoBehaviour
    {
        internal const int PanelCount = 6;
        private const float SettlingTime = 2f;

        [Serializable]
        internal struct Panel
        {
            public Renderer Surface;
            public Renderer[] Hardware;
            public Collider Hitbox, BackingHitbox;
            public Renderer Backing;
            public Transform Anchor, Fragments;
            public TextAsset Cracks;
        }

        internal struct Plate
        {
            internal float Damage, Age;
            internal bool Broken;
        }

        internal struct State
        {
            internal Plate A, B, C, D, E, F;
        }

        public Panel[] Panels;
        public Material Glow;
        private EnforcerShieldFracture[] _fractures;

        private void Awake()
        {
            _fractures = new EnforcerShieldFracture[Panels.Length];
            for (var index = 0; index < Panels.Length; index++)
            {
                var panel = Panels[index];
                _fractures[index] = new EnforcerShieldFracture(panel.Anchor, panel.Surface, panel.Fragments, panel.Cracks, Glow);
            }
        }

        internal void CollectColliders(List<Collider> colliders)
        {
            foreach (var panel in Panels) colliders.Add(panel.BackingHitbox);
        }

        internal bool IsBacking(Collider hit)
        {
            if (hit == null || !hit.enabled) return false;
            foreach (var panel in Panels)
                if (hit == panel.BackingHitbox) return true;
            return false;
        }

        internal bool Damage(ref State state, Collider hit, float amount, float durability, Vector3 velocity)
        {
            for (var index = 0; index < Panels.Length; index++)
            {
                var panel = Panels[index];
                if (panel.Hitbox != hit) continue;
                ref var plate = ref At(ref state, index);
                if (plate.Broken) return false;
                plate.Damage = Mathf.Min(durability, plate.Damage + amount);
                if (plate.Damage < durability) return false;

                plate.Broken = true;
                plate.Age = 0f;
                panel.Hitbox.enabled = false;
                panel.BackingHitbox.enabled = true;
                _fractures[index].Begin(new EnforcerShieldFall
                {
                    Position = panel.Anchor.position,
                    Rotation = panel.Anchor.rotation,
                    Velocity = velocity
                });
                return true;
            }

            return false;
        }

        internal void Advance(ref State state, float step)
        {
            for (var index = 0; index < Panels.Length; index++)
            {
                ref var plate = ref At(ref state, index);
                if (!plate.Broken || plate.Age >= SettlingTime) continue;
                plate.Age = Mathf.Min(SettlingTime, plate.Age + step);
                _fractures[index].Advance(plate.Age, step, 1);
            }
        }

        internal void RestoreColliders(in State state, bool alive)
        {
            var copy = state;
            for (var index = 0; index < Panels.Length; index++)
            {
                var panel = Panels[index];
                var broken = At(ref copy, index).Broken;
                var outer = alive && !broken;
                var inner = alive && broken;
                if (panel.Hitbox.enabled != outer) panel.Hitbox.enabled = outer;
                if (panel.BackingHitbox.enabled != inner) panel.BackingHitbox.enabled = inner;
            }
        }

        internal void Present(in State state, float durability, bool reducedMotion)
        {
            var copy = state;
            for (var index = 0; index < Panels.Length; index++)
            {
                var panel = Panels[index];
                var plate = At(ref copy, index);
                _fractures[index].Present(plate.Broken, plate.Age * TemporalTimeline.TicksPerSecond, plate.Damage / durability, reducedMotion);
                foreach (var piece in panel.Hardware) piece.enabled = !plate.Broken;
                panel.Backing.enabled = plate.Broken;
            }
        }

        internal ref Plate At(ref State state, int index)
        {
            switch (index)
            {
                case 0: return ref state.A;
                case 1: return ref state.B;
                case 2: return ref state.C;
                case 3: return ref state.D;
                case 4: return ref state.E;
                default: return ref state.F;
            }
        }
    }
}


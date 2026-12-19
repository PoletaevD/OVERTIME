using UnityEngine;

namespace Overtime
{
    internal sealed class ExecutorWavefield
    {
        internal const int Capacity = 8;
        internal const float HalfWidth = .55f;
        private readonly ExecutorSurfaceField[] _fields = new ExecutorSurfaceField[Capacity];
        private ExecutorSurfaceField.Geometry _geometry;

        internal struct Wave
        {
            internal Vector3 Center, Normal;
            internal float Speed, Radius, Limit;
            internal int Damage;
            internal bool Active, Hit;
        }

        internal struct State
        {
            internal Wave A, B, C, D, E, F, G, H;
        }

        internal void Emit(ref State state, ExecutorArena arena, Vector3 center, Vector3 normal, float speed, int damage, bool alreadyHit = false)
        {
            for (var index = 0; index < Capacity; index++)
            {
                ref var wave = ref At(ref state, index);
                if (wave.Active) continue;
                wave = new Wave
                {
                    Center = center, Normal = normal, Speed = speed, Limit = arena.Height + arena.Radius * 2.1f + HalfWidth,
                    Damage = damage, Active = true, Hit = alreadyHit
                };
                return;
            }
        }

        internal void Advance(ref State state, ExecutorBossController boss, float dt)
        {
            for (var index = 0; index < Capacity; index++)
            {
                ref var wave = ref At(ref state, index);
                if (!wave.Active) continue;
                var previous = wave.Radius;
                wave.Radius = Mathf.Min(wave.Limit, previous + dt * wave.Speed);
                if (!wave.Hit && CrossesPlayer(wave, previous, boss, index))
                    wave.Hit = boss.Hurt(wave.Damage, wave.Center);
                wave.Active = wave.Radius < wave.Limit;
            }
        }

        internal ExecutorSurfaceField.Geometry GeometryFor(ExecutorArena arena) => _geometry ??= new ExecutorSurfaceField.Geometry(arena);

        internal ExecutorSurfaceField FieldFor(ExecutorArena arena, int index, in Wave wave)
        {
            var field = _fields[index] ??= new ExecutorSurfaceField(GeometryFor(arena));
            field.SetSource(wave.Center, wave.Normal);
            return field;
        }

        private bool CrossesPlayer(in Wave wave, float previous, ExecutorBossController boss, int index)
        {
            var distance = FieldFor(boss.Arena, index, wave).Distance(boss.Target, boss.PlayerUp, out var height);
            return height >= -.18f && height < 1.36f && distance >= previous - HalfWidth && distance <= wave.Radius + HalfWidth;
        }

        internal ref Wave At(ref State state, int index)
        {
            switch (index)
            {
                case 0: return ref state.A;
                case 1: return ref state.B;
                case 2: return ref state.C;
                case 3: return ref state.D;
                case 4: return ref state.E;
                case 5: return ref state.F;
                case 6: return ref state.G;
                default: return ref state.H;
            }
        }
    }
}


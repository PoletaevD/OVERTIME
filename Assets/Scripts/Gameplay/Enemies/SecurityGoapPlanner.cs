using System;
using CrashKonijn.Agent.Core;
using CrashKonijn.Goap.Core;
using CrashKonijn.Goap.Resolver;
using CrashKonijn.Goap.Runtime;
using Unity.Collections;
using Unity.Mathematics;

namespace Overtime
{
    internal enum SecurityIntent : byte
    {
        None, Fire, Reload, FloorLine, SurfaceLine, ReachCover, CoverPress
    }

    /// <summary>
    /// CrashKonijn plans against one forward tick. Its job is completed before that tick moves an
    /// enemy; there is no asynchronously queued action able to outlive a rewind or room transfer.
    /// This instance is shared by the director; all mutable combat/motion state lives on the actor.
    /// </summary>
    internal sealed class SecurityGoapPlanner : IDisposable
    {
        private sealed class Key : IWorldKey
        {
            public string Name { get; }

            internal Key(string name) => Name = name;
        }
        private sealed class EngageGoal : GoalBase { }

        public sealed class Data : IActionData
        {
            public ITarget Target { get; set; }
        }

        private sealed class Order : GoapActionBase<Data>
        {
            internal SecurityIntent Intent { get; }

            internal Order(SecurityIntent intent, ICondition[] prerequisites, IWorldKey effect)
            {
                Intent = intent;
                SetConfig(new ActionConfig
                {
                    Name = intent.ToString(),
                    Conditions = prerequisites,
                    Effects = new IEffect[] { new Effect { WorldKey = effect, Increase = true } }
                });
            }

            // Overtime's TemporalActor executes the order. The package supplies the search and plan.
            public override IActionRunState Perform(IMonoAgent agent, Data data, IActionContext context) =>
                throw new InvalidOperationException("Security orders execute through the fixed-step actor bridge.");
        }

        private readonly GraphResolver _resolver;
        private readonly IConditionBuilder _conditions;
        private readonly IPositionBuilder _positions;
        private readonly IEnabledBuilder _enabled;
        private readonly IExecutableBuilder _executable;
        private readonly ICostBuilder _costs;
        private readonly int[] _goals;
        private readonly Order _fire;
        private readonly Order _reload;
        private readonly Order _floor;
        private readonly Order _surface;
        private readonly Order _reachCover;
        private readonly Order _coverPress;
        private readonly ICondition _atCover;
        private readonly ICondition _hasShots;
        private readonly ICondition _hasShotLine;

        internal SecurityGoapPlanner()
        {
            var pressured = new Key("TargetPressured");
            var loaded = new Key("Loaded");
            var shotLine = new Key("FiringLine");
            var cover = new Key("AtValidatedCover");
            _hasShots = AboveZero(loaded);
            _hasShotLine = AboveZero(shotLine);
            _atCover = AboveZero(cover);
            var goal = new EngageGoal();
            goal.SetConfig(new GoalConfig(typeof(EngageGoal)) { Conditions = { AboveZero(pressured) } });
            _fire = new Order(SecurityIntent.Fire, new[] { _hasShots, _hasShotLine }, pressured);
            _reload = new Order(SecurityIntent.Reload, Array.Empty<ICondition>(), loaded);
            _floor = new Order(SecurityIntent.FloorLine, Array.Empty<ICondition>(), shotLine);
            _surface = new Order(SecurityIntent.SurfaceLine, Array.Empty<ICondition>(), shotLine);

            _reachCover = new Order(SecurityIntent.ReachCover, Array.Empty<ICondition>(), cover);
            _coverPress = new Order(SecurityIntent.CoverPress, new[] { _atCover, AboveZero(loaded) }, pressured);
            _resolver = new GraphResolver(new IConnectable[] { goal, _fire, _reload, _floor, _surface, _reachCover, _coverPress }, new KeyResolver());
            _conditions = _resolver.GetConditionBuilder();
            _positions = _resolver.GetPositionBuilder();
            _enabled = _resolver.GetEnabledBuilder();
            _executable = _resolver.GetExecutableBuilder();
            _costs = _resolver.GetCostBuilder();
            _goals = new[] { _resolver.GetIndex(goal) };
        }

        internal SecurityIntent Resolve(bool loaded, bool lineHere, float reloadTime, float floorTime, float surfaceTime,
            bool atCover = false, float coverTime = float.PositiveInfinity, float openRisk = 0f)
        {
            bool coverReady = !float.IsPositiveInfinity(coverTime);
            bool floorReady = !float.IsPositiveInfinity(floorTime);
            bool surfaceReady = !float.IsPositiveInfinity(surfaceTime);
            _conditions.SetConditionMet(_hasShots, loaded);
            _conditions.SetConditionMet(_hasShotLine, lineHere);
            _conditions.SetConditionMet(_coverPress.Conditions[1], loaded);
            _conditions.SetConditionMet(_atCover, atCover);
            _enabled.SetEnabled(_fire, true).SetEnabled(_reload, !loaded)
                .SetEnabled(_floor, floorReady).SetEnabled(_surface, surfaceReady)
                .SetEnabled(_reachCover, coverReady).SetEnabled(_coverPress, coverReady || atCover);
            _executable.SetExecutable(_fire, loaded && lineHere)
                .SetExecutable(_reload, !loaded && (lineHere || floorReady || surfaceReady || coverReady || atCover))
                .SetExecutable(_floor, floorReady).SetExecutable(_surface, surfaceReady)
                .SetExecutable(_reachCover, coverReady)
                .SetExecutable(_coverPress, loaded && atCover);
            _costs.SetCost(_fire, .1f + openRisk).SetCost(_reload, reloadTime)
                .SetCost(_floor, floorReady ? floorTime : 1000f)
                .SetCost(_surface, surfaceReady ? surfaceTime : 1000f)
                .SetCost(_reachCover, coverReady ? coverTime : 1000f)
                .SetCost(_coverPress, .36f);

            var result = _resolver.StartResolve(new RunData
            {
                StartIndex = new NativeArray<int>(_goals, Allocator.TempJob),
                AgentPosition = float3.zero,
                IsEnabled = new NativeArray<bool>(_enabled.Build(), Allocator.TempJob),
                IsExecutable = new NativeArray<bool>(_executable.Build(), Allocator.TempJob),
                Positions = new NativeArray<float3>(_positions.Build(), Allocator.TempJob),
                Costs = new NativeArray<float>(_costs.Build(), Allocator.TempJob),
                ConditionsMet = new NativeArray<bool>(_conditions.Build(), Allocator.TempJob),
                DistanceMultiplier = 0f // Actual route time already includes banks and detours.
            }).Complete();

            return result.Actions.Length > 0 && result.Actions[0] is Order order ? order.Intent : SecurityIntent.None;
        }

        public void Dispose() => _resolver.Dispose();

        private static ICondition AboveZero(IWorldKey key) =>
            new ValueCondition { WorldKey = key, Comparison = Comparison.GreaterThan, Amount = 0 };
    }
}

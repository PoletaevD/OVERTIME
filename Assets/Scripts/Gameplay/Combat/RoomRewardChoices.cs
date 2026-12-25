using System;
using System.Collections.Generic;

namespace Overtime
{
    internal static class RoomRewardChoices
    {
        internal const int LargeKitHP = 50;
        internal const int LargeCoinCredits = 60;
        internal const int PremiumWeight = 8; // each normal kind weighs 100
        private static readonly RoomReward[] s_kinds =
        {
            RoomReward.LargeMedkit, RoomReward.LargeCredit, RoomReward.LargeChrono,
            RoomReward.PremiumProtocol, RoomReward.DeluxeVending, RoomReward.PremiumWeapon
        };

        // This random stream is independent from map topology, weapon mods, shops and upgrades.
        private static Random Stream(int seed, int step, int salt)
            => new(unchecked(seed * 98317 ^ step * 16777619 ^ salt ^ 0x524F4F4D));

        internal static (RoomReward first, RoomReward second) RollPair(int seed, int step, int salt,
            Func<RoomReward,bool> eligible)
        {
            var random=Stream(seed,step,salt);
            var first=Draw(random,RoomReward.None,eligible);
            return (first,Draw(random,first,eligible));
        }

        private static int Weight(RoomReward kind)
            => kind is RoomReward.LargeMedkit or RoomReward.LargeCredit or RoomReward.LargeChrono ? 100 : PremiumWeight;

        private static RoomReward Draw(Random random,RoomReward except,Func<RoomReward,bool> eligible)
        {
            var total=0;
            foreach(var kind in s_kinds) if(kind!=except && eligible(kind)) total+=Weight(kind);
            if(total==0) throw new InvalidOperationException("Missing two eligible room rewards.");
            var value=random.Next(total);
            foreach(var kind in s_kinds)
            {
                if(kind==except || !eligible(kind)) continue;
                value-=Weight(kind);
                if(value<0) return kind;
            }
            throw new InvalidOperationException("Room reward selection exhausted.");
        }

        internal static RoomReward Fallback(int seed, int step, int salt,RoomReward except,Func<RoomReward,bool> eligible)
            => Draw(Stream(seed,step,salt),except,eligible);

        internal static bool IsContract(RoomReward kind) => kind >= RoomReward.LargeMedkit && kind <= RoomReward.PremiumWeapon;
        // The dynamic Annex boss is attached on arrival; the chamber boss is authored into its prefab.
        // Legacy Registrar and category-marked forced/debug boss records must not synthesize a contract fork.
        internal static bool IsBossGate(RouteNode node) => node?.Room != null &&
            (node.Room.Category==RoomCategory.Executor ||
             node.Room.Id is DeadAirArena.RoomId or "annex-registrar" ||
             node.Room.Prefab?.Encounter?.Boss != null);

        internal static RouteNode FindBossGate(IReadOnlyList<RouteNode> options)
        {
            foreach(var option in options)
                if(IsBossGate(option)) return option;
            return null;
        }

        internal static RouteNode UnrewardedBossGate(RouteNode node)
        {
            if(!IsBossGate(node)) throw new ArgumentException("Expected a boss gate.",nameof(node));
            if(node.Reward==RoomReward.None && node.ApproachReward==RoomReward.None && node.RiskReward==RiskDoorReward.None)
                return node;
            return new RouteNode(node.Id,node.Depth,node.Room,node.Variant,RoomReward.None,node.Deck)
                { Interior=node.Interior };
        }

        internal static bool IsMandatory(RouteNode node) => node.Room.IsQuiet || IsBossGate(node);

        internal static RoutePlan Build(RoutePlan old, int seed, Func<RouteNode,int,RouteNode> alternate)
        {
            var levels=new RouteNode[old.Count][];
            levels[0]=new[]{old.At(0)[0].WithReward(RoomReward.None)};
            for(int index=1;index<levels.Length;index++)
            {
                var layout=old.At(index);
                if(FindBossGate(layout) is { } boss)
                {
                    levels[index]=new[]{UnrewardedBossGate(boss)};
                    continue;
                }
                // The required preboss vendor is the existing standard shop. Do not assign a second
                // type to that room; the two eligible regular replacement rewards stay available.
                var standardSupply=index+1<old.Count && FindBossGate(old.At(index+1))!=null;
                var left=layout[0];
                var forced=IsMandatory(left);
                var right=layout.Count>=2 ? layout[1] : forced
                    ? new RouteNode(left.Id,left.Depth,left.Room,left.Variant,RoomReward.None,left.Deck) : alternate(left,index);
                var pair=RollPair(seed,index,0,kind=> !(forced || standardSupply) || kind!=RoomReward.DeluxeVending);
                if(forced)
                {
                    left=left.WithReward(RoomReward.None); right=right.WithReward(RoomReward.None);
                    left.ApproachReward=pair.first; right.ApproachReward=pair.second;
                }
                else
                {
                    left=left.WithReward(pair.first); right=right.WithReward(pair.second);
                }
                levels[index]=new[]{left,right};
            }
            return new RoutePlan(levels);
        }

        internal static RouteNode[] RerollUnavailable(IReadOnlyList<RouteNode> pair,int seed,int depth,int source,
            Func<RouteNode,RoomReward,bool> eligible)
        {
            var a=pair[0];var b=pair[1];
            var left=a.AdvertisedReward;var right=b.AdvertisedReward;
            if(!eligible(a,left)) left=Fallback(seed,depth,source,right,k=>eligible(a,k));
            if(left==right || !eligible(b,right)) right=Fallback(seed,depth,source^0x5247,left,k=>eligible(b,k));
            return new[]{a.WithReward(left),b.WithReward(right)};
        }
    }
}

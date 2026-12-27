using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal sealed partial class EncounterLoot
    {
        private readonly HashSet<long> _spawnedContractAwards = new();
        private readonly Dictionary<long, Supply> _clockOutSupplies = new();
        private readonly HashSet<long> _clockOutGunClaims = new();

        internal bool ClockOutCollected(long key) => _clockOutGunClaims.Contains(key) ||
            (_clockOutSupplies.TryGetValue(key, out var item) && item.Paid);

        // Pure eligibility only: delivery still uses the real contact, resource and coin ledger.
        internal bool CanUseClockOutSupply(RoomReward reward, CombatHealth health)
        {
            var energy = _director.Energy;
            return reward switch
            {
                RoomReward.LargeMedkit => health.Current < health.Maximum ||
                    (_build.Powered(Circuit.SupplyChain) && energy.Current < energy.Maximum),
                RoomReward.LargeChrono => energy.Current < energy.Maximum ||
                    (_build.Bonus(UpgradeId.OrbMagazine) > 0f && _weapon != null &&
                     !_weapon.HasBeatGun && !_weapon.HasUnlimitedMagazine && !_weapon.IsSwitching &&
                     _weapon.Magazine < _weapon.MagazineCapacity && (_weapon.InfiniteReserve || _weapon.Reserve > 0)),
                RoomReward.LargeCredit => true,
                _ => false
            };
        }

        internal bool ParkClockOutSupply(long key)
        {
            if (!_clockOutSupplies.TryGetValue(key,out var item) || item.Paid) return false;
            item.ClockOutParked = true;
            item.Model.gameObject.SetActive(false);
            return true;
        }

        internal void DeclineClockOutParcel(long key)
        {
            ParkClockOutSupply(key);
            for (var index=_guns.Count-1;index>=0;index--)
            {
                var gun=_guns[index];
                if (gun.ClockOutAward!=key) continue;
                if (_hover==gun)
                {
                    _hover=null;
                    _hint=string.Empty;
                }
                _guns.RemoveAt(index);
                gun.Model.SetActive(false);
                Destroy(gun.Model);
            }
        }

        internal bool SpawnClockOutReward(PlaygroundPlayer player, long key, RoomReward reward,
            WeaponInstance gun, Vector3 certifiedPoint, Vector3 up)
        {
            if (_clockOutSupplies.TryGetValue(key, out var parked) && parked.ClockOutParked && !parked.Paid)
            {
                parked.Model.SetPositionAndRotation(certifiedPoint,Quaternion.FromToRotation(Vector3.up,up));
                if (parked.Streak!=null)
                {
                    parked.Streak.Clear(); parked.Streak.emitting=false;
                    parked.From=parked.To=certifiedPoint; parked.Lift=Vector3.zero;
                }
                parked.ClockOutParked=false;
                parked.Model.gameObject.SetActive(true);
                return true; // resume the same real object and entitlement key
            }
            if (_spawnedContractAwards.Contains(key)) return false;
            if (reward == RoomReward.PremiumWeapon)
            {
                if (gun == null) return false;
                // Distinct held awards must never retire another by sharing a normal loot group.
                AddGun(gun, certifiedPoint, player.ReducedMotion, clockOutAward:key);
            }
            else
            {
                if (reward is not (RoomReward.LargeMedkit or RoomReward.LargeChrono or RoomReward.LargeCredit))
                    return false;
                var item = new Supply { Large=true, Chrono=reward==RoomReward.LargeChrono,
                    Coin=reward==RoomReward.LargeCredit, CoinKey=key, ClockOutManaged=true };
                _supplies.Add(item);
                SpawnSupply(item, certifiedPoint);
                EmitDrop(item,certifiedPoint,certifiedPoint,up,true);
                _clockOutSupplies.Add(key,item);
            }
            _spawnedContractAwards.Add(key);
            return true;
        }

        internal static long ContractAwardKey(int roomId,bool approach) =>
            ((long)roomId<<32) | (approach ? 0x7fffffffu : 0x7ffffffeu);

        internal bool SpawnContractReward(PlaygroundPlayer player,int roomId,bool approach,Vector3 preferred,
            RoomReward reward,WeaponInstance gun,bool promotedToArrival=false)
        {
            var key=ContractAwardKey(roomId,approach);
            if (_spawnedContractAwards.Contains(key)) return true;
            if (!TryContractSocket(player,approach,promotedToArrival,preferred,out var point,out var up)) return false;
            if(gun!=null) AddGun(gun,point,player.ReducedMotion,roomId);
            else
            {
                var drop=new Supply { Large=true, Chrono=reward==RoomReward.LargeChrono,
                    Coin=reward==RoomReward.LargeCredit,CoinKey=key };
                _supplies.Add(drop);
                SpawnSupply(drop,point);
                EmitDrop(drop,point,point,up,true);
            }
            _spawnedContractAwards.Add(key);
            return true;
        }

        private bool TryContractSocket(PlaygroundPlayer player,bool approach,bool carried,Vector3 preferred,out Vector3 point,out Vector3 up)
        {
            var aim=player.AimRay;
            up=player.Motor.Up;
            Physics.SyncTransforms();
            var forward=Vector3.ProjectOnPlane(aim.direction,up);
            if (forward.sqrMagnitude<.015f) forward=Vector3.ProjectOnPlane(player.transform.forward,up);
            if (forward.sqrMagnitude<.015f) forward=Vector3.Cross(player.transform.right,up);
            forward.Normalize();
            var right=Vector3.Cross(up,forward);
            if(approach && !carried)
            {
                up=_room.transform.up;
                if(TryRewardSocket(preferred,up,aim.origin,false,out point)) return true;
            }
            else
            {
                // Bias forward, then widen to find a visible legal socket without using camera-down
                // or an authored obstacle. Lay flat on the player's current gravity side.
                for (int d=0; d<4; d++)
                    for(int lateral=0;lateral<5;lateral++)
                    {
                        var side=(lateral==0 ? 0 : (lateral+1)/2*(lateral%2==0 ? 1 : -1))*.60f;
                        if(TryRewardSocket(aim.origin+forward*(2f+.58f*d)+right*side,up,aim.origin,true,out point))return true;
                    }
            }
            // Carried physical pickups get one extra swept candidate region at the real
            // entrance. Never use an old world's approach point in a new room.
            up=_room.transform.up;
            if(carried)
            {
                var entry=_room.Entry;
                for(int d=0;d<6;d++)
                    for(int l=-2;l<=2;l++)
                        if(TryRewardSocket(entry.position+entry.forward*(2.15f+.56f*d)+entry.right*l*.54f,up,aim.origin,true,out point))
                            return true;
            }
            var exit=_room.Exit;
            for(int d=0;d<6;d++)
                for(int l=-3;l<=3;l++)
                    if(TryRewardSocket(exit.position-exit.forward*(1.9f+.63f*d)+exit.right*l*.55f,up,aim.origin,false,out point))
                        return true;
            point=default;return false;
        }

        private static bool TryRewardSocket(Vector3 probe,Vector3 up,Vector3 eye,bool visible,out Vector3 point,Transform supportRoot=null)
        {
            point=default;
            if(!Physics.Raycast(probe+up*.35f,-up,out var hit,4.4f,1,QueryTriggerInteraction.Ignore) ||
                Vector3.Dot(hit.normal,up)<.68f || (supportRoot!=null && !hit.transform.IsChildOf(supportRoot))) return false;
            var candidate=hit.point+up*.67f;
            if(Physics.CheckSphere(candidate,.54f,1,QueryTriggerInteraction.Ignore)) return false;
            if(visible && Physics.Linecast(eye,candidate,1,QueryTriggerInteraction.Ignore)) return false;
            point=candidate;return true;
        }
    }
}

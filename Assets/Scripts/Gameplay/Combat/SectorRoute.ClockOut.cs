
using UnityEngine;
using UnityEngine.InputSystem;

namespace Overtime
{
    internal sealed partial class SectorRoute
    {
        private RoomRuntime _clockOutRoom;
        private ContractClockOutHud _clockOutHud;
        private ContractEntitlement _clockOutActive;
        private ContractEntitlement _clockOutDraft;
        private Vector3 _clockOutCounter;
        private ClockOutExitChoice _clockOutExit;
        private double _nextClockOutPlacement;
        private bool _clockOutForcedArrival;
        internal int DeclinedClockOutAwards { get; private set; }

        // A held object belongs to the successful *final normal* route, not a boss battle,
        // not an optional/debug arena, and not a transition into either boss.
        private void TryBeginClockOut(EncounterController room)
        {
            if (_clockOutRoom != null || _clockOutForcedArrival || !UseRoomContracts || !UsesTerminalResults ||
                !Generated || _pendingContractAwards.Count == 0 || !IsNaturalFinalDeadAir(room) ||
                _loot == null) return;
            _clockOutRoom = _activeRoom;
            _clockOutExit.Reset();
            _nextClockOutPlacement = Elapsed;
            EnsureClockOutHud();
        }

        private void EnsureClockOutHud()
        {
            if (_clockOutHud == null)
                _clockOutHud = ContractClockOutHud.Create(transform, _player, _director, ResetClockOutConfirmation);
        }

        private bool HasClockOutAuthority() =>
            !Finished && _director.HasLivingPlayer && _director.CanAffectWorld && !_director.RewardSelection &&
            _player != null && _player.Capsule != null && !_player.Suspended && _player.Input.Focused &&
            !ClockOutInspectionRequested() && _loot != null && IsNaturalFinalDeadAir(Current);

        // RunBuildHud opens in LateUpdate, after PlaygroundPlayer's Update dispatches E.
        // Match the exact keyboard/gamepad held levels used by that view on the current
        // sampled frame, without changing global input, inspector or exercise ordering.
        internal static bool ClockOutInspectionRequested() =>
            RunBuildHud.Inspecting || Keyboard.current?.tabKey.isPressed == true ||
            Gamepad.current?.selectButton.isPressed == true;

        private bool InsideClockOutExit()
        {
            var capsule = _player?.Capsule;
            var exit = _clockOutRoom?.Encounter.ExitZone;
            return capsule != null && exit != null && exit.bounds.Contains(capsule.transform.TransformPoint(capsule.center));
        }

        private bool IsNaturalFinalDeadAir(EncounterController room)
        {
            if (RoomIndex + 1 != RoomCount || room != Current || room.State != EncounterState.Cleared ||
                room.DeadAir?.VictoryReady != true || room.ExitZone == null || room.Gate == null ||
                CurrentNode == null || CurrentNode.Room.Id != DeadAirArena.RoomId) return false;
            var expected = Plan.At(RoomIndex);
            return expected.Count == 1 && expected[0].Id == CurrentNode.Id && expected[0].Room == CurrentNode.Room;
        }

        private void ResetClockOutConfirmation() => _clockOutExit.Reset();

        // Returning false re-enters the original EncounterController exit state, including
        // the normal sound, close, seal, and results. It never directly completes a shift.
        private bool AdvanceClockOut(bool interact, bool validInput, bool inExit)
        {
            if (!validInput)
            {
                // In normal death the director skips this tick altogether. Other transient
                // losses (rewind, focus, draft, pause) may reach it. None abandons or recreates
                // an active world object/draft or hands a still-held award to stock clock-out.
                _clockOutExit.Reset();
                return true;
            }
            EnsureClockOutHud();
            if (_clockOutActive != null && _loot.ClockOutCollected(_clockOutActive.Key))
            {
                _pendingContractAwards.Remove(_clockOutActive);
                _clockOutActive = null;
                _clockOutExit.Reset();
                _nextClockOutPlacement = Elapsed;
                interact = false; // a weapon's E must not also arm the exit
            }
            if (_pendingContractAwards.Count == 0)
            {
                EndClockOut();
                return false;
            }

            if (_clockOutActive != null && IsClockOutSupply(_clockOutActive.Reward) &&
                !_loot.CanUseClockOutSupply(_clockOutActive.Reward,_player.Combat.Health) &&
                _loot.ParkClockOutSupply(_clockOutActive.Key))
            {
                _clockOutActive = null;
                _nextClockOutPlacement = Elapsed;
            }

            if (_clockOutExit.Update(inExit, true, interact, Elapsed))
            {
                // A deliberate decline is not a collected receipt. Never credit or convert it.
                foreach (var award in _pendingContractAwards) _loot.DeclineClockOutParcel(award.Key);
                DeclinedClockOutAwards = _pendingContractAwards.Count;
                _pendingContractAwards.Clear();
                EndClockOut();
                return false;
            }

            if (validInput && _clockOutActive == null && _clockOutDraft == null && Elapsed >= _nextClockOutPlacement)
                TryPlaceClockOut();

            // The one visible draft candidate keeps a real certified point; E requires genuine
            // proximity/visibility just like the held physical parcel, never a global hotkey award.
            if (validInput && !inExit && _clockOutActive?.Reward == RoomReward.PremiumProtocol &&
                interact && LookingAtClockOutCounter())
            {
                if (_progression.Selection.HasPremium() && OpenReward(_clockOutActive.DraftId, priority:true, premiumOnly:true))
                {
                    _clockOutDraft = _clockOutActive;
                    _clockOutActive = null;
                }
                else
                {
                    _clockOutActive = null;
                    _nextClockOutPlacement = Elapsed + .45d;
                }
            }

            if (inExit)
                _clockOutHud.Display(_clockOutExit.Armed ? "PRESS INTERACT AGAIN TO LEAVE WITHOUT REWARDS" :
                    "INTERACT: LEAVE WITHOUT REWARDS", _clockOutExit.Armed ? "Step back to keep collecting." :
                    $"{_pendingContractAwards.Count} held • collect at the service return or choose to leave.");
            else if (_clockOutActive?.Reward == RoomReward.PremiumProtocol)
                _clockOutHud.Display(LookingAtClockOutCounter() ? "INTERACT: CLAIM HELD PROTOCOL" :
                    "HELD PROTOCOL AT THE SERVICE RETURN", ClockOutSide());
            else if (_clockOutActive != null)
                _clockOutHud.Display("HELD REWARD AT THE SERVICE RETURN", ClockOutSide());
            else
                _clockOutHud.Display("HELD REWARDS • COUNTER NOT READY",
                    $"{_pendingContractAwards.Count} held. Step clear or use the exit to finish without them.");
            return true;
        }

        private string ClockOutSide() => Vector3.Dot(_clockOutCounter - _activeRoom.transform.position,
            _activeRoom.transform.right) < 0f ? "Left side of the final gate." : "Right side of the final gate.";

        private bool LookingAtClockOutCounter()
        {
            var aim = _player.AimRay;
            var offset = _clockOutCounter - aim.origin;
            return offset.sqrMagnitude is > .001f and < 4.00f && Vector3.Dot(aim.direction,offset.normalized) >= .82f &&
                !Physics.Linecast(aim.origin, _clockOutCounter, VendingPlacement.Solid, QueryTriggerInteraction.Ignore);
        }

        private void TryPlaceClockOut()
        {
            _nextClockOutPlacement = Elapsed + .45d;
            if (!ContractClockOutGeometry.TryFind(_activeRoom, _player, out _clockOutCounter)) return;
            // Physical supplies the current player can use take precedence over a held
            // optional draft/weapon. Full health/chrono never obstruct another deliverable.
            for (var pass = 0; pass < 2; pass++)
            foreach (var award in _pendingContractAwards)
            {
                var supply = IsClockOutSupply(award.Reward);
                if (supply != (pass == 0) || (supply && !_loot.CanUseClockOutSupply(award.Reward,_player.Combat.Health)))
                    continue;
                if (award.Reward == RoomReward.PremiumProtocol)
                {
                    if (!_progression.Selection.HasPremium()) continue; // let a subsequent real parcel through
                }
                else
                {
                    if (award.Reward == RoomReward.PremiumWeapon && award.Gun == null)
                        award.Gun = _lootRoll.RollPremium(_progression.Seed, award.Node, _lootDefinitions, award.Approach);
                    if (!_loot.SpawnClockOutReward(_player, award.Key, award.Reward, award.Gun, _clockOutCounter,
                            _activeRoom.transform.up)) continue;
                    if (award.Gun != null) _director.Sound(FieldCue.RareLoot, _clockOutCounter);
                }
                _clockOutActive = award;
                return;
            }
        }

        private static bool IsClockOutSupply(RoomReward reward) =>
            reward is RoomReward.LargeMedkit or RoomReward.LargeChrono or RoomReward.LargeCredit;

        private void EndClockOut()
        {
            _clockOutRoom = null;
            _clockOutExit.Reset();
            _clockOutActive = null;
            _clockOutDraft = null;
            if (_clockOutHud == null) return;
            _clockOutHud.gameObject.SetActive(false);
            Destroy(_clockOutHud.gameObject);
            _clockOutHud = null;
        }
    }

    // Only two fresh edges at the actual exit may finish with an unpaid claim. Holding,
    // a duplicate edge in the same interval, leaving the gate, or loss of control never skips.
    internal struct ClockOutExitChoice
    {
        internal const double MinimumConfirmSeconds = .25d;
        internal const double MaximumConfirmSeconds = 8d;
        private double _pressedAt;
        internal bool Armed { get; private set; }

        internal bool Update(bool inExit, bool acceptsInput, bool pressed, double elapsed)
        {
            if (!inExit || !acceptsInput || elapsed < 0d || double.IsNaN(elapsed) || double.IsInfinity(elapsed))
            {
                Reset();
                return false;
            }
            if (Armed && (elapsed < _pressedAt || elapsed - _pressedAt > MaximumConfirmSeconds)) Reset();
            if (!pressed) return false;
            if (!Armed)
            {
                _pressedAt = elapsed;
                Armed = true;
                return false;
            }
            if (elapsed - _pressedAt < MinimumConfirmSeconds) return false;
            Reset();
            return true;
        }

        internal void Reset()
        {
            Armed = false;
            _pressedAt = 0d;
        }
    }
}

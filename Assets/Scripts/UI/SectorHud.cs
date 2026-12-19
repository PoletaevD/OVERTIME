using DG.Tweening;
using TMPro;
using UnityEngine;

namespace Overtime
{
    internal sealed class SectorHud : MonoBehaviour
    {
        [SerializeField] private SectorRoute _route;
        [SerializeField] private TemporalDirector _director;
        [SerializeField] private PlaygroundPlayer _player;
        [SerializeField] private Camera _view;
        [SerializeField] private TMP_Text _roomNumber;
        [SerializeField] private TMP_Text _roomTitle;
        [SerializeField] private TMP_Text _status;
        [SerializeField] private TMP_Text _exitArrow;
        [SerializeField] private CanvasGroup _intro;
        [SerializeField] private TMP_Text _introText;
        [SerializeField] private CanvasGroup _success;
        [SerializeField] private TMP_Text _stats;
        [SerializeField] private TMP_Text _debug;

        private Tween _banner;
        private Tween _finish;
        private int _roomIndex = -1;
        private EncounterController _lastRoom;
        private EncounterState _state;
        private int _living = -1;
        private int _pending = -1;
        private bool _retrying;
        private bool _finished;

        private void OnDestroy()
        {
            _banner?.Kill();
            _finish?.Kill();
        }

        private void LateUpdate()
        {
            var room = _route.Current;
            var roomChanged = _lastRoom != room;
            if (roomChanged)
            {
                _lastRoom = room;
                _roomIndex = _route.RoomIndex;
                _roomNumber.SetText(_route.Generated ? $"ROOM {_roomIndex + 1:00} / {_route.RoomCount:00}" : $"ROOM {_roomIndex + 1:00}");
                _roomTitle.SetText(room.RoomName.ToUpperInvariant());
            }

            if (roomChanged || _state != room.State)
            {
                _state = room.State;
                _living = _pending = -1;
                _retrying = false;
                if (_state != EncounterState.Cleared) _exitArrow.gameObject.SetActive(false);
                if (_state == EncounterState.Cleared)
                {
                    var reward = _route.CurrentNode?.Reward ?? RoomReward.None;
                    var status = _route.Seamless ? "CLEAR    /    EXITS OPEN" : reward == RoomReward.None ? "CLEAR    /    +30 RESERVE" : $"CLEAR    /    {RouteCard.RewardText(reward)}";
                    _status.SetText(status);
                    Announce("CLEAR");
                }
                else if (_state == EncounterState.RewardSelection)
                {
                    _status.SetText("CLEAR    /    PROTOCOL PENDING");
                }
                else if (_state == EncounterState.RouteSelection)
                {
                    _status.SetText("CLEAR    /    ASSIGNMENT PENDING");
                }
                else if (_state == EncounterState.Waiting)
                {
                    _status.SetText("ENTER COMBAT ZONE");
                }
                else if (_state == EncounterState.Active)
                {
                    if (room.Boss == null) Announce(_roomTitle.text);
                }
            }

            if (_state == EncounterState.Active && (room.ActiveEnemies != _living ||
                room.PendingReinforcements != _pending || room.RetryingDeployment != _retrying))
            {
                _living = room.ActiveEnemies;
                _pending = room.PendingReinforcements;
                _retrying = room.RetryingDeployment;
                if (room.Boss != null) _status.SetText("CONTAINMENT ACTIVE");
                else if (_retrying && _living == 0) _status.SetText("DEPLOYMENT BLOCKED  /  REROUTING");
                else if (_pending > 0) _status.SetText("HOSTILES  {0:00}   /   INBOUND  {1:00}", _living, _pending);
                else _status.SetText("HOSTILES  {0:00}", _living);
            }

            if (_state == EncounterState.Cleared)
            {
                // Once through the gate, the corridor's lit chevrons own the turn.
                // Never point back to the room just cleared. Walking back in restores the cue.
                var show = !_route.InPassage || _route.Passage.transform.InverseTransformPoint(_player.transform.position).z < 0f;
                if (_exitArrow.gameObject.activeSelf != show) _exitArrow.gameObject.SetActive(show);
                if (show)
                {
                    var bearing = _view.transform.InverseTransformPoint(room.Exit);
                    var angle = Mathf.Atan2(-bearing.x, bearing.z) * Mathf.Rad2Deg;
                    _exitArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
            }

            if (_route.Finished && !_finished && !_route.UsesTerminalResults)
            {
                ShowSuccess();
            }

            if (_debug.gameObject.activeInHierarchy && _director.PlayerTimeline != null)
            {
                var player = _director.PlayerProjectiles;
                var enemy = _route.EnemyProjectiles;
                _debug.SetText("PROJECTILES  PLAYER {0:00} / ENEMY {1:00}   CAP {2:00}\nENCOUNTER {3:00}   ACTIVE {4:00}   PENDING {5:00}   WORLD ACTORS {6:00}", player.ActiveCount, enemy.ActiveCount, player.PoolCapacity + enemy.PoolCapacity, _roomIndex + 1, room.ActiveEnemies, room.PendingReinforcements, _director.WorldActorCount);
            }
        }

        private void Announce(string label)
        {
            _banner?.Kill();
            _introText.SetText(label);
            _intro.alpha = _player.ReducedMotion ? 1f : 0f;
            _banner = DOTween.Sequence().SetUpdate(true)
                .Append(DOTween.To(() => _intro.alpha, value => _intro.alpha = value, 1f, _player.ReducedMotion ? 0f : 0.14f))
                .AppendInterval(0.78f)
                .Append(DOTween.To(() => _intro.alpha, value => _intro.alpha = value, 0f, _player.ReducedMotion ? 0f : 0.3f));
        }

        private void ShowSuccess()
        {
            _finished = true;
            var seconds = (int)_route.Elapsed;
            _stats.SetText($"TIME  {seconds / 60:00}:{seconds % 60:00}\nHOSTILES DOWN  {_route.EnemiesDefeated:00}\nTEMPORAL USES  {_route.PowersUsed:00}\nVITALS  {_player.Combat.Health.Current:0}");
            var delay = _route.Current.Boss != null && !_player.ReducedMotion ? 0.95f : 0f;
            _finish = DOTween.To(() => _success.alpha, value => _success.alpha = value, 1f, _player.ReducedMotion ? 0f : 0.38f).SetDelay(delay).SetUpdate(true).SetEase(Ease.OutCubic);
        }
    }
}

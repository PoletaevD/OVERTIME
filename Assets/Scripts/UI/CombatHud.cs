using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    internal sealed class CombatHud : MonoBehaviour
    {
        private static readonly Color s_text = new(0.91f, 0.95f, 0.97f);
        private static readonly Color s_chrono = new(0.27f, 0.88f, 0.90f);
        private static readonly Color s_damage = new(1f, 0.36f, 0.26f);
        private static readonly Color s_weak = new(1f, 0.74f, 0.34f);

        [SerializeField] private TemporalDirector _director;
        [SerializeField] private PlaygroundPlayer _player;
        [SerializeField] private TMP_Text _healthLabel;
        [SerializeField] private Image _healthFill;
        [SerializeField] private CanvasGroup _damageFlash;
        [SerializeField] private TMP_Text _energyLabel;
        [SerializeField] private TMP_Text _costLabel;
        [SerializeField] private Image _energyFill;
        [SerializeField] private TMP_Text _stationHint;
        [SerializeField] private TMP_Text _hitMarker;
        [SerializeField] private TMP_Text _hitLabel;
        [SerializeField] private CanvasGroup _hitGroup;
        [SerializeField] private CanvasGroup _deathGroup;
        [SerializeField] private TMP_Text _deathTitle;
        [SerializeField] private TMP_Text _deathInfo;
        [SerializeField] private Button _restart;
        [SerializeField] private SecurityEnemy[] _enemies;
        [SerializeField] private TMP_Text _remainingLabel;
        [SerializeField] private Sprite _damageArc;
        [SerializeField] private TMP_Text _lootHint;
        [SerializeField] private TMP_Text _ammoNotice;

        private DamageNumbers _numbers;
        private DamageIndicators _indicators;
        private Tween _remainingPulse;
        private int _remaining = -1;

        private Tween _healthPulse;
        private Sequence _ammoNoticeFade;
        private LootComparisonSlip _comparison;
        private Tween _energyPulse;
        private Tween _hitPulse;
        private Tween _stationTween;
        private float _hitWindow;
        private int _groupedDamage;
        private bool _groupedKill;
        private bool _groupedWeak;
        private bool _groupedShield;
        private enum RecoveryCue { Hidden, Reset, Recall, Both, DrillOver }

        private RecoveryCue _recoveryCue;
        private bool _recoveryPad;
        private RectTransform _recoveryFrame;
        private Image _recoveryRule;
        private TMP_Text _deadline;
        private float _recoveryWindow;
        private int _lastTenth;
        private CanvasGroup _stationGroup;
        private Color _healthColor;
        private float _energy = -1f;
        private float _maximumEnergy = -1f;
        private int _health = -1;
        private bool _nearStation;

        private void Awake()
        {
            if (_lootHint != null)
            {
                _comparison = new LootComparisonSlip(_lootHint);
            }

            _numbers = new DamageNumbers((RectTransform)transform, _player.GetComponentInChildren<Camera>(), _hitLabel);
            _stationGroup = _stationHint.GetComponent<CanvasGroup>();
            _healthPulse = BuildPulse(0.34f, PresentHealthPulse);
            _energyPulse = BuildPulse(0.42f, value => _energyFill.color = Color.Lerp(s_chrono, Color.white, value));
            _hitPulse = BuildPulse(0.22f, PresentHitPulse);
            _restart.onClick.AddListener(_director.RequestRestart);
            BuildRecoveryFrame();
            var arc = _damageArc != null ? _damageArc : Resources.Load<Sprite>("Damage Arc");
            if (arc != null)
            {
                _indicators = new DamageIndicators(transform, arc);
            }

            if (_remainingLabel != null)
            {
                _remainingPulse = BuildPulse(0.38f, value => _remainingLabel.color = Color.Lerp(s_chrono, s_weak, value));
            }
        }

        private void OnEnable()
        {
            _director.DamageConfirmed += _numbers.Show;
            _director.ProjectileHit += OnImpact;
            _director.RecoveryCollected += OnRecoveryCollected;
            _player.Combat.Health.Damaged += OnDamage;
            _director.ModeChanged += OnModeChanged;
            _director.DirectionalDamage += OnDirectionalDamage;
            _director.DirectionalShieldDamage += OnShieldDamage;
        }

        private void OnDisable()
        {
            _director.DamageConfirmed -= _numbers.Show;
            _numbers.Clear();
            _director.ProjectileHit -= OnImpact;
            _director.RecoveryCollected -= OnRecoveryCollected;
            _player.Combat.Health.Damaged -= OnDamage;
            _director.ModeChanged -= OnModeChanged;
            _director.DirectionalDamage -= OnDirectionalDamage;
            _director.DirectionalShieldDamage -= OnShieldDamage;
            _hitPulse.Pause();
            _hitGroup.alpha = 0f;
            _indicators?.Clear();
            HideRecovery();
        }

        private void OnDestroy()
        {
            _restart.onClick.RemoveListener(_director.RequestRestart);
            _healthPulse.Kill();
            _ammoNoticeFade?.Kill();
            _comparison?.Dispose();
            _energyPulse.Kill();
            _hitPulse.Kill();
            _stationTween?.Kill();
            _remainingPulse?.Kill();
            _numbers?.Dispose();
            _indicators?.Dispose();
        }

        private void LateUpdate()
        {
            _numbers.Project(_player.ReducedMotion);
            var combat = _player.Combat;
            RefreshHealth(combat.Health);
            RefreshLootHint();
            RefreshEnergy();
            RefreshDeath(combat);
            if (_remainingLabel != null)
            {
                RefreshEncounter();
            }

            if (_director.CanAffectWorld)
            {
                _indicators?.Orient(_player.CameraRig);
            }
            else
            {
                _indicators?.Clear();
            }
        }

        private void OnRecoveryCollected(int healing, float chrono)
        {
            if (_ammoNotice == null)
            {
                return;
            }

            _ammoNotice.color = healing > 0 ? new Color32(137, 255, 186, 255) : s_chrono;
            if (healing > 0 && chrono > 0) _ammoNotice.SetText("+{0:0} HP   +{1:0} CHRONO", healing, chrono);
            else if (healing > 0) _ammoNotice.SetText("+{0:0} HP", healing);
            else _ammoNotice.SetText("+{0:0} CHRONO", chrono);
            _ammoNotice.alpha = 1f;
            _ammoNoticeFade?.Kill();
            _ammoNoticeFade = DOTween.Sequence().SetUpdate(true).AppendInterval(0.8f);
            _ammoNoticeFade.Append(DOTween.To(() => _ammoNotice.alpha, value => _ammoNotice.alpha = value, 0f, _player.ReducedMotion ? 0f : 0.24f));
        }

        private void RefreshLootHint()
        {
            if (_comparison == null)
            {
                return;
            }

            var hovered = _director.RewardSelection || !_director.HasLivingPlayer ? null : _director.HoveredWeapon;
            _comparison.Present(hovered, _player.Combat.Weapon, _player.ReducedMotion);
        }

        private void RefreshEncounter()
        {
            var remaining = 0;
            foreach (var enemy in _enemies)
            {
                remaining += enemy.Health.Alive ? 1 : 0;
            }

            if (_remaining == remaining)
            {
                return;
            }

            _remainingLabel.SetText(remaining > 0 ? "HOSTILES  {0:00}" : "AREA SECURE  /  F5", remaining);
            if (_remaining >= 0 && !_player.ReducedMotion)
            {
                _remainingPulse.Restart();
            }

            _remaining = remaining;
        }

        private void OnDirectionalDamage(Vector3 source, int damage)
        {
            _indicators?.Signal(_player.CameraRig, source, damage, _player.ReducedMotion);
        }

        private void OnShieldDamage(Vector3 source,int absorbed)
        {
            _indicators?.Signal(_player.CameraRig,source,absorbed,_player.ReducedMotion,true);
        }

        private void RefreshHealth(CombatHealth health)
        {
            if (_health == health.Current)
            {
                return;
            }

            _healthLabel.color = health.Current * 4 <= health.Maximum ? s_damage : s_text;
            _healthLabel.SetText("<b><i>{0:0}</i></b> <size=38%> / {1:0}  HP</size>", health.Current, health.Maximum);
            SetFill(_healthFill, (float)health.Current / health.Maximum);
            if (_health >= 0 && health.Current > _health)
            {
                PulseHealth(s_chrono);
            }

            _health = health.Current;
        }

        private void OnDamage(DamageResult damage)
        {
            PulseHealth(s_damage);
        }

        private void PulseHealth(Color color)
        {
            _healthColor = color;
            PresentHealthPulse(1f);
            _healthPulse.Restart();
        }

        private void PresentHealthPulse(float amount)
        {
            var intensity = amount * (_player.ReducedMotion ? 0.55f : 1f);
            _healthFill.color = Color.Lerp(s_text, _healthColor, intensity);
            _damageFlash.alpha = _healthColor == s_damage ? intensity * 0.65f : 0f;
        }

        private void RefreshEnergy()
        {
            var energy = _director.Energy;
            var value = energy.Current;
            if (!Mathf.Approximately(_energy, value) || !Mathf.Approximately(_maximumEnergy, energy.Maximum))
            {
                _energyLabel.SetText("<b>{0:0}</b> <size=70%>CHRONO</size>", value, energy.Maximum);
                SetFill(_energyFill, value / energy.Maximum);
                if (_energy >= 0f && value > _energy)
                {
                    _energyPulse.Restart();
                }

                _energy = value;
                _maximumEnergy = energy.Maximum;
            }

            var cost = _director.EnergyCost;
            _costLabel.color = energy.Empty ? s_damage : s_text;
            if (energy.Empty)
            {
                _costLabel.SetText("CHRONO DEPLETED");
            }
            else if (_director.Mode == TemporalMode.Reset && _director.PlayerTimeline.AtStart && _director.WorldTimeline.AtStart)
            {
                _costLabel.SetText("HISTORY START  /  NO DRAIN");
            }
            else if (cost > 0f)
            {
                _costLabel.SetText(_director.Mode == TemporalMode.BulletTime ? "-{0:0} / REAL SECOND" : "-{0:0.0} / REWOUND SECOND", cost);
            }
            else
            {
                _costLabel.SetText(string.Empty);
            }

            var near = _director.CanRecharge && _director.HasLivingPlayer && _director.CanAffectWorld;
            if (_nearStation != near)
            {
                _nearStation = near;
                Fade(_stationGroup, ref _stationTween, near);
            }
        }

        private void BuildRecoveryFrame()
        {
            // A small cut in the same dark steel as the shift terminal. Keep the
            // reticle clear and stay above the transient damage readouts.
            _recoveryFrame = (RectTransform)_deathGroup.transform;
            _recoveryFrame.SetAsLastSibling();
            _recoveryFrame.anchorMin = _recoveryFrame.anchorMax = Vector2.one * 0.5f;
            _recoveryFrame.pivot = new Vector2(0.5f, 0f);
            _recoveryFrame.anchoredPosition = Vector2.up * 56f;
            // ShiftPrint's badge vertices start at local (0, 0). Give the ink
            // its own lower-left origin; the outer frame stays center-anchored.
            var plate = new GameObject("Recovery Backplate", typeof(RectTransform)).AddComponent<ShiftPrint>();
            var ink = plate.rectTransform;
            ink.SetParent(_recoveryFrame, false);
            ink.SetAsFirstSibling();
            ink.anchorMin = ink.pivot = Vector2.zero;
            ink.anchorMax = Vector2.one;
            ink.offsetMin = ink.offsetMax = Vector2.zero;
            plate.Shape = ShiftPrint.Cut.Badge;
            plate.color = ProtocolInk.Inset;
            plate.raycastTarget = false;

            var amber = new Color32(255, 166, 91, 255);
            ProtocolInk.Style(_deathTitle, 26f, amber, FontStyles.Bold | FontStyles.Italic);
            _deathTitle.characterSpacing = 4f;
            ProtocolInk.Style(_deathInfo, 33f, ProtocolInk.Paper, FontStyles.Bold, minimum: 22f);
            _deadline = ProtocolInk.Label("Recovery Deadline", _recoveryFrame, _deathTitle);
            ProtocolInk.Style(_deadline, 56f, amber, FontStyles.Bold | FontStyles.Italic, minimum: 38f);
            _deadline.alignment = TextAlignmentOptions.Right;

            _recoveryRule = new GameObject("Recovery Window", typeof(RectTransform)).AddComponent<Image>();
            _recoveryRule.rectTransform.SetParent(_recoveryFrame, false);
            _recoveryRule.color = amber;
            _recoveryRule.raycastTarget = false;
            HideRecovery();
        }

        private void HideRecovery()
        {
            _recoveryCue = RecoveryCue.Hidden;
            _deathGroup.alpha = 0f;
            _deathGroup.blocksRaycasts = false;
            _restart.gameObject.SetActive(false);
            _deathInfo.SetText(string.Empty);
            _deadline.SetText(string.Empty);
        }

        private RecoveryCue CurrentCue(PlayerCombat combat)
        {
            if (combat.Alive)
            {
                return RecoveryCue.Hidden;
            }

            // In a shift the terminal, not the drill button, owns the result.
            if (combat.GameOver)
            {
                return MeridianReadouts.Active == null ? RecoveryCue.DrillOver : RecoveryCue.Hidden;
            }

            // The two powers don't always reach the same living snapshot.
            var reset = _director.CanRecover(TemporalMode.Reset);
            var recall = _director.CanRecover(TemporalMode.Recall);
            if (reset && recall)
            {
                return RecoveryCue.Both;
            }

            return reset ? RecoveryCue.Reset : recall ? RecoveryCue.Recall : RecoveryCue.Hidden;
        }

        private void RefreshDeath(PlayerCombat combat)
        {
            var cue = CurrentCue(combat);
            if (cue == RecoveryCue.Hidden)
            {
                if (_recoveryCue != RecoveryCue.Hidden)
                {
                    HideRecovery();
                }

                return;
            }

            var remaining = (float)combat.RecoveryRemaining;
            if (_recoveryCue == RecoveryCue.Hidden || remaining > _recoveryWindow)
            {
                _recoveryWindow = remaining;
                _lastTenth = -1;
            }

            var pad = _player.Input.UsingGamepad;
            if (_recoveryCue != cue || _recoveryPad != pad)
            {
                PresentRecovery(cue, pad);
            }

            FitRecoveryFrame();
            if (cue == RecoveryCue.DrillOver)
            {
                return;
            }

            // The simulation owns the deadline. No fading out over a successful
            // rescue and no independent tween ticking through a suspended frame.
            SetFill(_recoveryRule, remaining / _recoveryWindow);
            var tenth = Mathf.Max(1, Mathf.CeilToInt(remaining * 10f));
            if (_lastTenth != tenth)
            {
                _lastTenth = tenth;
                _deadline.SetText("{0:1}<size=60%> s</size>", tenth * 0.1f);
            }
        }

        private void FitRecoveryFrame()
        {
            var canvas = _deathTitle.canvas;
            if (canvas == null)
            {
                return;
            }

            var boost = Mathf.Clamp(0.65f / canvas.scaleFactor, 1f, 1.3f);
            var available = Mathf.Max(1f, ((RectTransform)canvas.transform).rect.width - 64f);
            var scale = Mathf.Min(boost, available / _recoveryFrame.rect.width);
            if (!Mathf.Approximately(scale, _recoveryFrame.localScale.x))
            {
                _recoveryFrame.localScale = Vector3.one * scale;
            }
        }

        private void PresentRecovery(RecoveryCue cue, bool pad)
        {
            _recoveryCue = cue;
            _recoveryPad = pad;
            var retry = cue == RecoveryCue.DrillOver;
            var width = retry ? 560f : pad ? 864f : 704f;
            _recoveryFrame.sizeDelta = new Vector2(width, 116f);
            ProtocolInk.Place(_deathTitle.rectTransform, 24f, 65f, width - 184f, 38f);
            ProtocolInk.Place(_deathInfo.rectTransform, 24f, 20f, width - 184f, 46f);
            ProtocolInk.Place(_deadline.rectTransform, width - 152f, 20f, 128f, 84f);
            ProtocolInk.Place(_recoveryRule.rectTransform, 24f, 12f, width - 48f, 4f);
            _deadline.enabled = !retry;
            _recoveryRule.gameObject.SetActive(!retry);
            _restart.gameObject.SetActive(retry);
            _deathGroup.blocksRaycasts = retry;
            _deathGroup.alpha = 1f;
            if (retry)
            {
                _recoveryWindow = 0f;
                _deadline.SetText(string.Empty);
                ProtocolInk.Place((RectTransform)_restart.transform, 264f, 33f, 270f, 50f);
                _deathTitle.SetText("GAME OVER");
                _deathInfo.SetText("F5  /  RETRY");
                return;
            }

            _deathTitle.SetText("TEMPORAL RECOVERY");
            string Action(TemporalMode mode, string verb) => $"<color=#69E9ED>[{_player.Input.TemporalLabel(mode)}]</color> {verb}";
            var first = cue == RecoveryCue.Recall ? Action(TemporalMode.Recall, "RECALL") : Action(TemporalMode.Reset, "RESET");
            var second = cue == RecoveryCue.Both ? "  <size=75%>OR</size>  " + Action(TemporalMode.Recall, "RECALL") : string.Empty;
            _deathInfo.SetText("HOLD  " + first + second);
        }

        private void OnImpact(ProjectileImpact shot)
        {
            if (shot.ExecutorContact) return;
            if (!shot.FromPlayer || (shot.Damage.Amount == 0 && !shot.Shielded))
            {
                return;
            }

            if (shot.Shielded)
            {
                _numbers.Block(shot.Point);
            }

            var fresh = Time.unscaledTime >= _hitWindow;
            if (fresh)
            {
                _hitWindow = Time.unscaledTime + 0.075f;
                _groupedDamage = 0;
                _groupedKill = _groupedWeak = _groupedShield = false;
            }

            _groupedDamage += shot.Damage.Amount;
            _groupedKill |= shot.Damage.Killed;
            _groupedWeak |= shot.WeakPoint;
            _groupedShield |= shot.Shielded;
            var blocked = _groupedDamage == 0 && _groupedShield;
            _hitMarker.color = blocked ? new Color(0.48f, 0.70f, 1f) : _groupedKill ? s_damage : _groupedWeak ? s_weak : s_text;
            _hitLabel.color = _hitMarker.color;
            _hitMarker.SetText(blocked ? "[ ]" : _groupedKill ? "<b>X</b>" : _groupedWeak ? "< >" : "x");
            _hitLabel.SetText(blocked ? "SHIELD BLOCK" : _groupedKill ? "TARGET DESTROYED" : _groupedWeak ? "WEAK POINT" : string.Empty);
            if (fresh)
            {
                PresentHitPulse(1f);
                _hitPulse.Restart();
            }
        }

        private void OnModeChanged(TemporalMode mode)
        {
            if (!_director.CanDamageWorld)
            {
                _numbers.Clear();
                _hitWindow = 0f;
                _hitPulse.Pause();
                _hitGroup.alpha = 0f;
                _indicators?.Clear();
            }
        }

        private void PresentHitPulse(float value)
        {
            _hitGroup.alpha = Mathf.Clamp01(value * 1.9f);
            _hitMarker.rectTransform.localScale = Vector3.one * (1f + (_player.ReducedMotion ? 0f : value * 0.2f));
        }

        private void Fade(CanvasGroup group, ref Tween tween, bool visible)
        {
            tween?.Kill();
            if (_player.ReducedMotion)
            {
                group.alpha = visible ? 1f : 0f;
                return;
            }

            tween = DOTween.To(() => group.alpha, value => group.alpha = value, visible ? 1f : 0f, 0.18f).SetUpdate(true).SetEase(Ease.OutCubic);
        }

        private static Tween BuildPulse(float seconds, TweenCallback<float> present)
        {
            return DOVirtual.Float(1f, 0f, seconds, present).SetUpdate(true).SetAutoKill(false).SetEase(Ease.OutQuad).Pause();
        }

        private static void SetFill(Image image, float value)
        {
            image.rectTransform.localScale = new Vector3(Mathf.Clamp01(value), 1f, 1f);
        }
    }
}

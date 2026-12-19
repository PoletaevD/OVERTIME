using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    internal sealed class ExecutorBossHud : MonoBehaviour
    {
        public SectorRoute Route;
        public CanvasGroup Panel;
        public Image[] Segments;
        public Image[] PhaseMarkers;
        public TMP_Text Protocol, Transition, HitType, HitMarker;
        private bool _visible;
        private GameObject _panelWarning;
        private TMP_Text _intent, _aperture;
        private Image _tell;
        private static readonly Color s_warning = new(1f, .52f, .23f);
        private static readonly Color s_open = new(1f, .81f, .39f);
        private static readonly Color s_held = new(.41f, .91f, .93f);
        private RectTransform _warningIcon, _warningArrow;
        private static readonly Color s_active = new(1f, .29f, .19f);
        private RectTransform _bar, _fill;
        private SurfaceHeatHud _surfaceHeat;
        private Object _meterOwner;
        private int _meterPhase;
        private float _refillAge;

        private RectTransform Band(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            image.rectTransform.SetParent(parent, false);
            return image.rectTransform;
        }

        private void MakeBar()
        {
            _bar = Band("Phase health", Panel.transform.parent, new Color(.055f,.065f,.085f,.92f));
            _bar.anchorMin = _bar.anchorMax = new Vector2(.5f, 1f);
            _bar.pivot = new Vector2(.5f, 1f);
            _bar.anchoredPosition = new Vector2(0f, -29f);
            _bar.sizeDelta = new Vector2(628f, 11f);
            _fill = Band("Remaining", _bar, new Color(1f, .29f, .21f));
            _fill.anchorMin = Vector2.zero;
            _fill.offsetMin = new Vector2(2f,2f);
            _fill.offsetMax = new Vector2(-2f,-2f);
            // Old scene readouts are serialized: keep all bound references for the
            // separate danger/hit indications, but never render a second health UI.
            foreach (Transform child in Panel.transform)
            {
                if (child == HitMarker.transform || child == HitType.transform || child == Protocol.transform ||
                    child == Transition.transform) continue;
                child.gameObject.SetActive(false);
            }
            Protocol.enabled = false;
            Transition.enabled = false;
        }

        private void PresentMeter(Object owner, int phase, float ratio)
        {
            if (owner == null)
            {
                if (_bar != null && _bar.gameObject.activeSelf) _bar.gameObject.SetActive(false);
                _meterOwner = null;
                return;
            }
            if (_bar == null) MakeBar();
            if (!_bar.gameObject.activeSelf) _bar.gameObject.SetActive(true);
            if (owner != _meterOwner || phase < _meterPhase) _refillAge = 1f;
            else if (phase > _meterPhase) _refillAge = 0f;
            else _refillAge += Time.deltaTime;
            _meterOwner = owner;
            _meterPhase = phase;
            var shown = Mathf.Clamp01(ratio) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f,.38f,_refillAge));
            _fill.gameObject.SetActive(shown > .0001f);
            _fill.anchorMax = new Vector2(shown, 1f);
            _fill.offsetMax = new Vector2(Mathf.Lerp(2f, -2f, shown), -2f);
        }

        internal static float PhaseRatio(ExecutorTuning t, ExecutorPhase phase, float current, float maximum, float entryHealth)
        {
            // Damage can overshoot a threshold. Remember the *actual* phase start in
            // the actor's rewindable frame rather than silently erasing that damage.
            var floor = maximum * (phase == ExecutorPhase.Lockdown ? t.PursuitThreshold :
                phase == ExecutorPhase.Pursuit ? t.OverdriveThreshold : 0f);
            return Mathf.InverseLerp(floor, Mathf.Max(floor, entryHealth), current);
        }

        private void LateUpdate()
        {
            var room = Route != null && Route.ActiveRoom != null ? Route.Current : null;
            var boss = room != null ? room.Boss : null;
            var frame = boss != null ? boss.State : default;
            var visible = boss != null && frame.Started && !boss.VictoryReady;
            if (visible) PresentMeter(boss, (int)frame.Phase, PhaseRatio(boss.Tuning, frame.Phase, frame.Health, boss.Health.Maximum, frame.PhaseEntryHealth));
            else if (room != null && room.DeadAir is { Active: true, VictoryReady: false } air)
                PresentMeter(air, (int)air.Phase, air.PhaseHealth01);
            else PresentMeter(null, 0, 0f);
            if (visible != _visible || Panel.gameObject.activeSelf != visible)
            {
                _visible = visible;
                Panel.gameObject.SetActive(visible);
            }
            if (!visible)
            {
                _surfaceHeat?.Hide();
                return;
            }

            PresentSurfaceHazard(boss, frame);
            if (_intent == null) CreateCounterReadout();
            PresentCounter(boss, frame);
            Panel.alpha = frame.Stage == ExecutorStage.Activation ? DOVirtual.EasedValue(0f, 1f, frame.Progress, Ease.OutCubic) : 1f;
            var breach = frame.BreachAge < .46f && !frame.WeakHit;
            HitType.text = frame.WeakHit ? "WEAK POINT" : breach ? "PLATE BROKEN" : frame.ArmoredHit ? "ARMORED" : "EXPOSED";
            HitMarker.text = frame.ArmoredHit && !breach ? "[ ]" : "X";
            var hitColor = frame.WeakHit ? s_open : breach ? s_held : frame.ArmoredHit ? new Color(.69f, .76f, .80f) : Color.white;
            HitType.color = HitMarker.color = hitColor;
            // Keep both marks centred on ultrawide and 4:3 canvases, not only at 1920 x 1080.
            var panel = (RectTransform)Panel.transform;
            var center = -((RectTransform)panel.parent).rect.height * .5f - panel.anchoredPosition.y;
            HitType.rectTransform.anchoredPosition = new Vector2(0f, center + 40f);
            HitMarker.rectTransform.anchoredPosition = new Vector2(0f, center);
            HitType.alpha = breach ? 1f : Mathf.Clamp01(1f - frame.HitAge * 1.65f);
            HitMarker.alpha = Mathf.Clamp01(1f - frame.HitAge * 3.8f);
            PresentPanelWarning(boss, frame);
        }

        private void CreateCounterReadout()
        {
            Protocol.fontSize = 17f;
            _intent = Caption("EX-01 / cast", -43f, 236f);
            _aperture = Caption("EX-01 / aperture", 169f, 171f);
            _tell = new GameObject("EX-01 / cast time", typeof(RectTransform)).AddComponent<Image>();
            _tell.raycastTarget = false;
            var rt = _tell.rectTransform;
            rt.SetParent(Panel.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, 1f);
            rt.pivot = new Vector2(0f, .5f);
            rt.anchoredPosition = new Vector2(-146f, -79f);
        }

        private TMP_Text Caption(string title, float x, float width)
        {
            var label = Instantiate(Protocol, Panel.transform);
            label.name = title;
            label.enabled = true;
            label.alignment = TextAlignmentOptions.Center;
            label.characterSpacing = 2f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(width, 22f);
            label.rectTransform.anchoredPosition = new Vector2(x, -67f);
            return label;
        }

        private void PresentCounter(ExecutorBossController boss, in ExecutorBossController.Frame frame)
        {
            var warning = frame.Stage is ExecutorStage.Telegraph or ExecutorStage.Windup;
            var running = frame.Stage == ExecutorStage.Execution;
            _intent.text = warning || running ? AttackName(frame) : string.Empty;
            _intent.color = warning ? s_warning : new Color(1f, .69f, .46f);
            // Use the physical colliders' bitmask, not DesiredNodes or a UI timer.
            _aperture.text = frame.OpenNodes switch
            {
                ExecutorNodes.None => string.Empty,
                ExecutorNodes.Core => "CORE OPEN",
                ExecutorNodes.Lower => "LOWER PAIR",
                ExecutorNodes.Upper => "TOP OPEN",
                ExecutorNodes.Sides => "SIDES OPEN",
                _ => "NODES OPEN"
            };
            _aperture.color = s_open;
            _tell.enabled = warning;
            if (!warning) return;
            var profile = boss.Tuning.Settings(frame.Attack);
            var duration = profile.Telegraph + profile.Windup / boss.Tuning.Phases[(int)frame.Phase].WindupSpeed;
            var age = frame.Age + (frame.Stage == ExecutorStage.Windup ? profile.Telegraph : 0f);
            _tell.color = frame.Stage == ExecutorStage.Windup ? s_active : s_warning;
            _tell.rectTransform.sizeDelta = new Vector2(206f * Mathf.Clamp01(age / Mathf.Max(.001f, duration)), 2.5f);
        }

        private static string AttackName(in ExecutorBossController.Frame frame) => frame.Attack switch
        {
            ExecutorAttack.LaserSweep when frame.Phase == ExecutorPhase.Overdrive =>
                frame.Stage == ExecutorStage.Execution && frame.Progress >= ExecutorAttackController.BeamTurn ? "RETURN SWEEP" : "DOUBLE SWEEP",
            ExecutorAttack.LaserSweep => "LASER SWEEP",
            ExecutorAttack.RadialBarrage => "RADIAL BURST",
            ExecutorAttack.GravityShockwave => "SHOCKWAVE",
            ExecutorAttack.EnergyBombardment => "BOMBARDMENT",
            ExecutorAttack.RollingCharge => "CHARGE",
            ExecutorAttack.MultiCharge => frame.Motion.Part == 0 ? "DOUBLE CHARGE" : "RETURN CHARGE",
            ExecutorAttack.MechanicalPursuit => "TRACKING",
            ExecutorAttack.CrushingLeap => "CRUSHING LEAP",
            ExecutorAttack.ChainLeap => "CHAIN LEAP",
            ExecutorAttack.RollingSlam => "CHARGE + LEAP",
            ExecutorAttack.OverdriveBarrage => "OVERLOAD",
            _ => string.Empty
        };

        private void PresentSurfaceHazard(ExecutorBossController boss, in ExecutorBossController.Frame frame)
        {
            var phase = boss.PurgePhase(frame);
            if (!boss.Health.Alive || phase == SurfaceHeatPhase.Off) { _surfaceHeat?.Hide(); return; }
            _surfaceHeat ??= new SurfaceHeatHud(Panel.transform.parent, Protocol.font, topOffset: -146f);
            var name = frame.PurgeSurface switch
            {
                ExecutorSurface.Floor => "FLOOR",
                ExecutorSurface.Ceiling => "CEILING",
                _ => "WALL " + (frame.PurgeFacet + 1).ToString("00")
            };
            var age = frame.Purge.Age(frame.Clock);
            var warning = boss.Tuning.PurgeWarning;
            var hot = boss.Tuning.PurgeBlast + boss.Tuning.PurgeHot;
            var end = phase == SurfaceHeatPhase.Warning ? warning : phase == SurfaceHeatPhase.Cooling
                ? warning + hot + boss.Tuning.PurgeSettle : warning + hot;
            var duration = phase == SurfaceHeatPhase.Warning ? warning : phase == SurfaceHeatPhase.Cooling
                ? boss.Tuning.PurgeSettle : hot;
            var remaining = Mathf.Max(0f,end-age);
            _surfaceHeat.Present(name, phase, remaining, remaining / Mathf.Max(.001f,duration), Camera.main,
                frame.PurgeSource, -frame.PurgeNormal, boss.InLockedPurgeZone(frame));
        }

        private void PresentPanelWarning(ExecutorBossController boss, in ExecutorBossController.Frame frame)
        {
            var source = Vector3.zero;
            var hasWarning = !frame.Purge.Active && boss.Arena.WallPanels != null &&
                boss.Arena.WallPanels.TryWarning(frame.WallPanels, boss.Target, out source);
            if (!boss.Health.Alive || !hasWarning || Camera.main is not Camera camera)
            {
                if (_panelWarning != null) _panelWarning.SetActive(false);
                return;
            }

            if (_panelWarning == null) CreatePanelWarning();
            _panelWarning.SetActive(true);
            var local = camera.transform.InverseTransformPoint(source);
            var direction = new Vector2(local.x, local.y);
            direction = direction.sqrMagnitude > .025f ? direction.normalized : local.z < 0f ? Vector2.down : Vector2.up;
            _warningIcon.anchoredPosition = direction * 108f;
            _warningArrow.anchoredPosition = direction * 28f;
            _warningArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        }

        private void OnDestroy() => _surfaceHeat?.Dispose();

        private void CreatePanelWarning()
        {
            var amber = new Color(1f, .66f, .20f);
            _panelWarning = new GameObject("Wall panel danger", typeof(RectTransform));
            _warningIcon = (RectTransform)_panelWarning.transform;
            _warningIcon.SetParent(HitMarker.rectTransform, false);
            _warningIcon.sizeDelta = new Vector2(32f, 32f);
            var plate = _panelWarning.AddComponent<Image>();
            plate.color = new Color(.09f, .045f, .02f, .92f);
            plate.raycastTarget = false;

            var sign = new GameObject("Warning symbol", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            sign.rectTransform.SetParent(_warningIcon, false);
            sign.rectTransform.sizeDelta = _warningIcon.sizeDelta;
            sign.text = "!";
            sign.font = Protocol.font;
            sign.fontSize = 25f;
            sign.fontStyle = FontStyles.Bold;
            sign.alignment = TextAlignmentOptions.Center;
            sign.color = amber;
            sign.raycastTarget = false;

            _warningArrow = new GameObject("Direction to panel", typeof(RectTransform)).GetComponent<RectTransform>();
            _warningArrow.SetParent(_warningIcon, false);
            for (var index = -1; index <= 1; index += 2)
            {
                var stroke = new GameObject("Chevron stroke", typeof(RectTransform)).AddComponent<Image>();
                stroke.rectTransform.SetParent(_warningArrow, false);
                stroke.rectTransform.anchoredPosition = new Vector2(index * 4f, 0f);
                stroke.rectTransform.sizeDelta = new Vector2(3f, 12f);
                stroke.rectTransform.localRotation = Quaternion.Euler(0f, 0f, index * 43f);
                stroke.color = amber;
                stroke.raycastTarget = false;
            }
        }
    }
}


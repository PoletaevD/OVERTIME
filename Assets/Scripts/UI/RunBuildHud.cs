using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Overtime
{
    internal sealed class RunBuildHud : MonoBehaviour
    {
        [SerializeField] private RunProgression _progression;
        [SerializeField] private TemporalDirector _director;
        [SerializeField] private PlaygroundPlayer _player;
        [SerializeField] private Image[] _icons;
        [SerializeField] private TMP_Text[] _levels;
        [SerializeField] private TMP_Text[] _timers;
        [SerializeField] private CanvasGroup _protection;
        [SerializeField] private CanvasGroup _notice;
        [SerializeField] private TMP_Text _noticeText;
        [SerializeField] private CanvasGroup _inspection;
        [SerializeField] private TMP_Text _weaponStats;
        [SerializeField] private TMP_Text _chronoStats;
        [SerializeField] private TMP_Text[] _columns;

        private RunDossier _dossier;
        private Tween _inspectFade;
        private Sequence _noticeFade,_bonusFade;
        private RunUpgradeState _observed;
        private readonly HashSet<string> _announced=new();
        private CanvasGroup _bonusToast;
        private Image _bonusStamp;
        private TMP_Text _bonusName;
        private double _bonusVisibleUntil;
        private bool _inspecting;
        internal static bool Inspecting { get; private set; }

        private void Awake()
        {
            var panel=(RectTransform)_inspection.transform;
            // Keep the authored binding contract, but replace its text-only content.
            for(int i=panel.childCount-1;i>=0;i--) panel.GetChild(i).gameObject.SetActive(false);
            if(_icons.Length>0) _icons[0].transform.parent.gameObject.SetActive(false);
            _protection.alpha=0f;
            _inspection.alpha=0f;
            _inspection.blocksRaycasts=false;
            _dossier=new RunDossier(panel,_weaponStats);
            BuildBonusToast();
        }

        private void OnEnable()
        {
            _progression.Acquired+=ShowAcquired;
            Watch(_progression.Build,true);
        }

        private void Watch(RunUpgradeState build,bool restore)
        {
            if(ReferenceEquals(_observed,build)) return;
            if(_observed!=null) _observed.BonusPerkGranted-=ShowBonus;
            _observed=build;
            _announced.Clear();
            if(build==null) return;
            if(restore)
                foreach(var bonus in build.BonusPerks) _announced.Add(bonus.Id);
            build.BonusPerkGranted+=ShowBonus;
        }

        private void OnDisable()
        {
            _progression.Acquired-=ShowAcquired;
            _inspectFade?.Kill();_noticeFade?.Kill();_bonusFade?.Kill();
            Watch(null,false);
            if(_bonusToast!=null) _bonusToast.alpha=0f;
            _bonusVisibleUntil=0;
            if(_inspecting) Inspecting=false;
            _inspecting=false;_inspection.alpha=0f;
        }

        private void LateUpdate()
        {
            var build=_progression.Build;
            Watch(build,true);
            bool show=build!=null && _player.Input.Focused && !_player.Suspended && !_director.RewardSelection && _director.HasLivingPlayer
                && (Keyboard.current?.tabKey.isPressed==true || Gamepad.current?.selectButton.isPressed==true);
            bool opening=show && !_inspecting;
            if(show!=_inspecting) SetInspecting(show);
            if(show) _dossier.Show(build,_player,_director,opening);
        }

        private void ShowAcquired(RunUpgradeDefinition definition)
        {
            var build=_progression.Build;
            if(_observed!=build)
            {
                // Initialization can grant a first pair before the first HUD LateUpdate.
                Watch(build,false);
                foreach(var b in build.BonusPerks) if(b.A==definition.Id || b.B==definition.Id) ShowBonus(b);
            }
            if(Time.unscaledTimeAsDouble<_bonusVisibleUntil) return;
            int rank=build.Level(definition.Id);
            _noticeText.text=$"{definition.Title}   /   RANK {rank}";
            _noticeFade?.Kill();_notice.alpha=1f;
            _noticeFade=DOTween.Sequence().SetUpdate(true).AppendInterval(1.7f)
                .Append(DOTween.To(()=>_notice.alpha,v=>_notice.alpha=v,0f,_player.ReducedMotion ? 0f:.2f));
        }

        private void BuildBonusToast()
        {
            var panel=new GameObject("Bonus perk granted",typeof(RectTransform)).AddComponent<Image>();
            var rt=panel.rectTransform;
            rt.SetParent(_notice.transform.parent,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.one*.5f;
            rt.anchoredPosition=new Vector2(0,-267);rt.sizeDelta=new Vector2(462,76);
            panel.color=new Color32(15,27,32,244);panel.raycastTarget=false;
            _bonusToast=rt.gameObject.AddComponent<CanvasGroup>();_bonusToast.alpha=0f;
            _bonusToast.blocksRaycasts=_bonusToast.interactable=false;
            var edge=new GameObject("Award edge",typeof(RectTransform)).AddComponent<Image>();
            edge.rectTransform.SetParent(rt,false);ProtocolInk.Place(edge.rectTransform,0,0,5,76);
            edge.raycastTarget=false;edge.color=ProtocolInk.Power;
            _bonusStamp=new GameObject("Award emblem",typeof(RectTransform)).AddComponent<Image>();
            _bonusStamp.rectTransform.SetParent(rt,false);ProtocolInk.Place(_bonusStamp.rectTransform,15,9,58,58);
            _bonusStamp.preserveAspect=true;_bonusStamp.raycastTarget=false;_bonusStamp.color=ProtocolInk.Power;
            var heading=ProtocolInk.Label("Granted",rt,_noticeText);
            ProtocolInk.Place(heading.rectTransform,88,40,362,28);
            ProtocolInk.Style(heading,16,ProtocolInk.Power,FontStyles.Bold);heading.text="BONUS PERK UNLOCKED";
            _bonusName=ProtocolInk.Label("Bonus name",rt,_noticeText);
            ProtocolInk.Place(_bonusName.rectTransform,88,5,363,38);
            ProtocolInk.Style(_bonusName,27,ProtocolInk.Paper,FontStyles.Bold,minimum:19);
        }

        private void ShowBonus(ProtocolLink bonus)
        {
            if(bonus==null || !_announced.Add(bonus.Id))return;
            _noticeFade?.Kill();_notice.alpha=0f;
            _bonusStamp.sprite=bonus.Icon;_bonusStamp.enabled=bonus.Icon!=null;
            _bonusName.text=bonus.Title;
            _bonusVisibleUntil=Time.unscaledTimeAsDouble+2.6;
            _bonusFade?.Kill();_bonusToast.alpha=1f;
            _bonusToast.transform.SetAsLastSibling();
            if(_inspecting)_inspection.transform.SetAsLastSibling();
            _bonusFade=DOTween.Sequence().SetUpdate(true).AppendInterval(2.6f)
                .Append(DOTween.To(()=>_bonusToast.alpha,v=>_bonusToast.alpha=v,0f,_player.ReducedMotion ? 0f:.18f));
        }

        private void SetInspecting(bool show)
        {
            _inspecting = Inspecting = show;
            if (show)
            {
                _inspection.transform.SetAsLastSibling();
            }
            _inspectFade?.Kill();
            if (_player.ReducedMotion)
            {
                _inspection.alpha = show ? 1f : 0f;
                return;
            }

            _inspectFade = DOTween.To(() => _inspection.alpha, value => _inspection.alpha = value, show ? 1f : 0f, 0.16f).SetUpdate(true);
        }
    }
}

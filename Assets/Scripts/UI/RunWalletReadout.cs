using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // Belongs to the live visor, NOT the kiosk: available in every gameplay room.
    internal sealed class RunWalletReadout
    {
        private readonly RectTransform _root;
        private readonly Image _icon;
        private readonly TMP_Text _balance,_delta;
        private RunUpgradeState _build;
        private int _shown=int.MinValue,_batch;
        private double _last=double.NegativeInfinity;
        private const float Duration=1.2f;
        private static readonly Color32 s_mint=new(149,248,204,255);
        private static readonly Vector2 s_rest=new(-53,-46);

        internal RunWalletReadout(RectTransform canvas,TMP_Text body,Material rim)
        {
            _root=new GameObject("Wallet",typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(canvas,false);
            _root.pivot=_root.anchorMin=_root.anchorMax=Vector2.one;
            _root.sizeDelta=new Vector2(158,58);_root.anchoredPosition=s_rest;
            var icon=new GameObject("Credit glyph",typeof(RectTransform)).AddComponent<Image>();
            icon.rectTransform.SetParent(_root,false);ProtocolInk.Place(icon.rectTransform,3,14,39,39);
            _icon=icon;
            icon.raycastTarget=false;icon.preserveAspect=true;icon.color=Color.white;
            icon.sprite=Resources.Load<Sprite>("Vending/MeridianCreditGlyph");icon.enabled=icon.sprite!=null;
            var outline=icon.gameObject.AddComponent<Shadow>();outline.effectDistance=new Vector2(1.2f,-1.2f);
            outline.effectColor=new Color32(4,11,15,235);
            _balance=ProtocolInk.Label("Credits",_root,body);
            ProtocolInk.Place(_balance.rectTransform,47,10,109,48);
            ProtocolInk.Style(_balance,33,ProtocolInk.Paper,FontStyles.Bold,minimum:24);_balance.fontSharedMaterial=rim;
            _balance.alignment=TextAlignmentOptions.MidlineRight;_balance.richText=true;
            _delta=ProtocolInk.Label("Received",_root,body);
            ProtocolInk.Place(_delta.rectTransform,40,-20,116,29);
            ProtocolInk.Style(_delta,21,s_mint,FontStyles.Bold,minimum:17);_delta.fontSharedMaterial=rim;
            _delta.alignment=TextAlignmentOptions.MidlineRight;_delta.enabled=false;
            if(!icon.enabled)
            {
                // Honest text fallback for a missing import. The art test still requires the real sprite.
                var label=ProtocolInk.Label("Credit unit",_root,body);ProtocolInk.Place(label.rectTransform,0,15,48,30);
                ProtocolInk.Style(label,14,ProtocolInk.Muted,FontStyles.Bold,minimum:11);label.text="COINS";label.fontSharedMaterial=rim;
            }
        }

        internal void Tick(RunUpgradeState build,Vector2 inertia,float roll,bool reduced,double now)
        {
            if(!ReferenceEquals(_build,build))
            {
                Unbind();_build=build;
                if(build!=null)build.CoinCollected+=Collect;
                _shown=int.MinValue;_batch=0;_last=double.NegativeInfinity;_delta.enabled=false;
            }
            if(build==null){_root.gameObject.SetActive(false);return;}
            if(!_root.gameObject.activeSelf)_root.gameObject.SetActive(true);
            if(_shown!=build.Coins)
            {
                _shown=build.Coins;_balance.SetText("{0:0}",_shown);
                float width=_balance.GetPreferredValues(_shown.ToString(),109,48).x;
                _icon.rectTransform.anchoredPosition=new Vector2(Mathf.Clamp(156-width-46,3,111),14);
            }
            _root.anchoredPosition=s_rest+(reduced?Vector2.zero:inertia*.70f);
            _root.localRotation=reduced?Quaternion.identity:Quaternion.Euler(0,0,roll*.66f);
            double age=now-_last;bool live=age>=0 && age<Duration;
            if(_delta.enabled!=live)_delta.enabled=live;
            if(live)
            {
                // No pulsing/Strobe; marker stays attached to the amount.
                _delta.alpha=Mathf.Clamp01((Duration-(float)age)/.22f);
                _delta.rectTransform.anchoredPosition=new Vector2(40,-20+(reduced?0:Mathf.Min(1f,(float)age/.8f)*3f));
            }
        }
        private void Collect(int credited)
        {
            if(credited<=0)return;
            double now=Time.unscaledTimeAsDouble;
            _batch=(now-_last<.32d?_batch:0)+credited;_last=now;
            _delta.SetText("+{0:0}",_batch);_delta.alpha=1;_delta.enabled=true;
        }
        internal void Unbind()
        {
            if(_build!=null)_build.CoinCollected-=Collect;
            _build=null;
        }
    }
}

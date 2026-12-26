using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Overtime.ProtocolInk;

namespace Overtime
{
    // The kiosk owns stock, payments and pausing. This is a read-only projection
    // except for explicit purchase, refresh and dismiss commands.
    internal sealed partial class VendingShopHud : MonoBehaviour
    {
        private static VendingShopHud s_current;
        private static int s_closeFrame=-1;
        internal static bool BlocksPause => s_closeFrame==Time.frameCount ||
            (s_current!=null && s_current._session?.Opened==true);

        private IVendingShopSession _session;
        private TemporalDirector _director;
        private RunProgression _run;
        private RectTransform _worldHint,_replacePlate;
        private Image _otherArt;
        private TMP_Text _worldText;
        private RectTransform _screen,_paper,_list,_detail,_buyBox;
        private TMP_Text _stationTitle, _font,_credit,_caption,_selectionKind,_selectionName,_selectionCopy,_pair,_compare,
            _price,_buyLabel,_hint,_receipt,_exit;
        private Image _bigArt,_buyPlate,_rerollPlate;
        private TMP_Text _rerollLabel;
        private int _quotedReroll;
        private AudioSource _shopVoice;
        private AudioClip _selectCue,_purchaseCue,_deniedCue,_rerollCue;
        private enum ShopCue { Select, Purchase, Denied, Reroll }
        private VendingServiceGlyph _bigService;
        private readonly List<Row> _rows=new(8);
        private ControllerNavigation _nav;
        private int _selected,_lastBuyFrame=-1;
        private bool _armed,_focusWasGood,_pad;
        private float _refresh;
        private string _message;
        private float _messageUntil;
        private static readonly Color32 s_blue=new(113,200,255,255),s_green=new(142,239,180,255),
            s_coral=new(246,149,127,255),s_purple=new(202,166,255,255),s_cream=new(255,215,146,255);
        private static readonly Color32 s_dark=new(12,24,23,253),s_black=new(7,15,17,234);
        private sealed class Row
        {
            internal RectTransform Rect;internal Image Plate,Edge,Art;
            internal VendingServiceGlyph Service;
            internal TMP_Text Kicker,Name,Price;
            internal int Index;
        }

        internal static void Attach(PlaygroundHud canvas, TemporalDirector director)
        {
            if(canvas==null || director==null)return;
            var view=canvas.GetComponent<VendingShopHud>()??canvas.gameObject.AddComponent<VendingShopHud>();
            view._director=director;
            view._run=director.GetComponent<RunProgression>()??Object.FindAnyObjectByType<RunProgression>();
            if(view._worldHint==null)
            {
                view._font=canvas.transform.Find("Combat Vitals/Health")?.GetComponent<TMP_Text>()
                    ?? canvas.GetComponentInChildren<TMP_Text>(true);
                var hint=Plate((RectTransform)canvas.transform,"Shift Supply interact",54,141,347,55,new Color32(11,25,26,232));
                view._worldHint=hint.rectTransform;
                Plate(view._worldHint,"Prompt edge",0,0,4,55,Power);
                view._worldText=view.T(view._worldHint,"Interaction",15,5,320,45,20,Paper,"",true);
                view._worldHint.gameObject.SetActive(false);
            }
        }

        internal static void Open(PlaygroundHud canvas, IVendingShopSession session)
        {
            if(canvas==null || session?.Opened!=true) return;
            var view=canvas.GetComponent<VendingShopHud>()??canvas.gameObject.AddComponent<VendingShopHud>();
            if(s_current!=null && s_current!=view) s_current.Dismiss();
            if(view._session!=null && !ReferenceEquals(view._session,session)) view.Dismiss();
            if(view._screen==null) view.Construct((RectTransform)canvas.transform);
            if(ReferenceEquals(view._session,session) && view._screen.gameObject.activeSelf)return;
            view._session=session;s_current=view;
            if(view._worldHint!=null)view._worldHint.gameObject.SetActive(false);
            if(view._run==null)view._run=Object.FindAnyObjectByType<RunProgression>();view._selected=0;
            view._armed=false;view._focusWasGood=false;view._lastBuyFrame=-1;view._message="";
            view._messageUntil=0;view._nav.Reset();
            view.SetDeluxeMode(view.IsDeluxe);
            view._screen.gameObject.SetActive(true);view._screen.SetAsLastSibling();
            view.Paint();view.Resize();
        }

        internal static void CloseView(IVendingShopSession session)
        {
            if(s_current!=null && ReferenceEquals(s_current._session,session)) s_current.Hide();
        }

        private void Hide()
        {
            if(s_current==this)s_current=null;
            s_closeFrame=Time.frameCount;
            _session=null;_armed=false;_focusWasGood=false;
            if(_screen!=null)_screen.gameObject.SetActive(false);
        }

        private void Dismiss()
        {
            var owner=_session;
            Hide(); // Close callbacks may call CloseView again.
            if(owner?.Opened==true)owner.Close();
        }
        private void OnDestroy() { if(_session!=null) Dismiss(); }

        private void Construct(RectTransform canvas)
        {
            _font=canvas.Find("Combat Vitals/Health")?.GetComponent<TMP_Text>();
            if(_font==null)_font=canvas.GetComponentInChildren<TMP_Text>(true);
            var scrim=Plate(canvas,"Vending exchange",0,0,0,0,s_black,true);
            _screen=scrim.rectTransform;
            _screen.anchorMin=Vector2.zero;_screen.anchorMax=Vector2.one;_screen.pivot=Vector2.one*.5f;
            _screen.offsetMin=_screen.offsetMax=Vector2.zero;
            _paper=Plate(_screen,"Terminal sheet",0,0,1424,790,s_dark).rectTransform;
            _paper.anchorMin=_paper.anchorMax=_paper.pivot=Vector2.one*.5f;_paper.anchoredPosition=Vector2.zero;
            Plate(_paper,"Station header edge",0,782,1424,8,Power);
            T(_paper,"Equipment office",34,739,850,30,17,Power,"MERIDIAN     /     AUTOMATED REQUISITIONS",true);
            _stationTitle=T(_paper,"Station title",32,661,920,78,53,Paper,"SHIFT SUPPLY",true);
            var wallet=Plate(_paper,"Wallet",1007,674,385,83,Chassis).rectTransform;
            Plate(wallet,"Wallet edge",0,0,5,83,Power);
            T(wallet,"Wallet label",21,45,338,28,16,Muted,"AVAILABLE BALANCE",true);
            _credit=T(wallet,"Coin balance",21,5,343,43,31,Paper,"",true);
            Plate(_paper,"Header rule",32,647,1360,2,Seam);
            _caption=T(_paper,"Stock",32,589,834,52,27,Paper,"STATION STOCK",true);
            _rerollPlate=Plate(_paper,"Reroll",905,592,487,47,Chassis,true);
            _rerollLabel=T(_rerollPlate.rectTransform,"Reroll action",6,2,475,43,21,Power,"",true);
            _rerollLabel.alignment=TextAlignmentOptions.Center;
            Pointer(_rerollPlate.rectTransform,Reroll).IgnoreRepeatClicks=true;
            _list=Plate(_paper,"Cabinet",32,146,855,438,Inset).rectTransform;
            _detail=Plate(_paper,"Item detail",905,113,487,472,Chassis).rectTransform;
            Plate(_detail,"Readout edge",0,0,487,3,Power);
            _bigArt=Plate(_detail,"Focused item icon",20,363,86,86,Paper);_bigArt.preserveAspect=true;
            _bigService=Service(_detail,20,363,86,86);
            _selectionKind=T(_detail,"Classification",122,414,346,35,17,Power,"",true);
            _selectionName=T(_detail,"Product",122,357,346,63,29,Paper,"",true,false,true);
            Plate(_detail,"Detail seam",19,350,450,1,Seam);
            _selectionCopy=T(_detail,"Use",20,236,448,108,22,Paper,"",false,false,true);
            _pair=T(_detail,"Perk bonus or mods",20,157,448,76,19,Power,"",false,false,true);
            _replacePlate=Plate(_detail,"Collection comparison",13,65,461,88,Inset).rectTransform;
            _otherArt=Plate(_replacePlate,"Equipped weapon",10,10,75,63,Paper);_otherArt.preserveAspect=true;
            _compare=T(_replacePlate,"Delivery or pair",101,7,348,74,17,Muted,"",false,false,true);
            _price=T(_detail,"Price",20,14,446,42,23,Paper,"",true);
            _receipt=T(_paper,"Response",34,85,843,50,21,Power,"",true,false,true);
            var buy=Plate(_paper,"Purchase",905,26,307,64,Power,true);_buyPlate=buy;_buyBox=buy.rectTransform;
            _buyLabel=T(_buyBox,"Buy action",10,8,287,49,22,Inset,"",true);_buyLabel.alignment=TextAlignmentOptions.Center;
            Pointer(_buyBox,Buy);
            var exit=Plate(_paper,"Leave",1221,26,171,64,Inset,true).rectTransform;
            _exit=T(exit,"Leave action",5,8,161,49,21,Paper,"LEAVE",true);_exit.alignment=TextAlignmentOptions.Center;
            Pointer(exit,()=>{if(CanInput) Dismiss();});
            _hint=T(_paper,"Input legend",32,26,848,52,17,Muted,"");
        }

        private void Resize()
        {
            var size=_screen.rect.size;
            _paper.localScale=Vector3.one*Mathf.Max(.01f,Mathf.Min(1f,Mathf.Min(size.x/1480f,size.y/860f)));
        }

        private Row AddRow(int i, RectTransform parent, List<Row> rows)
        {
            var p=Plate(parent,"Offer "+(i+1),0,0,264,180,Chassis,true);
            var t=p.rectTransform;
            var row=new Row{Index=i,Rect=t,Plate=p,Edge=Plate(t,"Selection edge",0,0,4,180,Seam),
                Art=Plate(t,"Product icon",12,94,58,58,Paper),Service=Service(t,12,94,58,58),
                Kicker=T(t,"Kind",12,145,241,26,14,Muted,"",true),
                Name=T(t,"Product",12,41,241,47,24,Paper,"",true,false,true),
                Price=T(t,"Cost and status",12,5,241,33,18,Power,"",true)};
            row.Art.preserveAspect=true;
            Pointer(t,()=>{if(CanInput) SelectShelf(i,false);});
            rows.Add(row);return row;
        }

        private void LayoutRow(Row r,int count)
        {
            int i=r.Index;bool goods=i<3;
            float w=270f;
            int services=Mathf.Max(0,count-3);
            int lines=Mathf.Max(1,(services+2)/3);
            float h=goods?222f:Mathf.Min(111f,(184f-(lines-1)*8f)/lines);
            float x=8+(i%3)*282;
            float y=goods?208f:194f-h-(i-3)/3*(h+8f);
            Place(r.Rect,x,y,w,h);
            Place(r.Edge.rectTransform,0,0,4,h);
            if(goods)
            {
                Place(r.Kicker.rectTransform,12,h-40,244,28);
                Place(r.Art.rectTransform,16,h-121,96,78);Place(r.Service.rectTransform,16,h-121,96,78);
                Place(r.Name.rectTransform,12,48,246,52);
                Place(r.Price.rectTransform,12,8,246,38);
            }
            else
            {
                Place(r.Kicker.rectTransform,65,h-30,199,24);
                Place(r.Art.rectTransform,12,31,47,47);Place(r.Service.rectTransform,12,31,47,47);
                Place(r.Name.rectTransform,64,h-64,201,35);
                Place(r.Price.rectTransform,12,4,245,30);
            }
        }

        private bool CanInput=>_armed && _session?.Opened==true && _session.Player!=null && _session.Player.Input.Focused;
        private static bool Busy()
        {
            var k=Keyboard.current;var g=Gamepad.current;
            if(k?.rKey.isPressed==true || g?.buttonNorth.isPressed==true || k?.enterKey.isPressed==true || k?.numpadEnterKey.isPressed==true || k?.eKey.isPressed==true ||
                k?.escapeKey.isPressed==true || g?.buttonSouth.isPressed==true || g?.buttonEast.isPressed==true ||
                g?.buttonWest.isPressed==true || g?.startButton.isPressed==true || g?.leftTrigger.isPressed==true ||
                g?.rightTrigger.isPressed==true) return true;
            foreach(var d in InputSystem.devices)
                if(d is Mouse m && (m.leftButton.isPressed || m.leftButton.wasReleasedThisFrame)) return true;
            return false;
        }

        private void Update()
        {
            WorldPrompt();
            if(_session==null)return;
            if(!_session.Opened || _session.Player==null){Hide();return;}
            Resize();
            if(Time.unscaledTime>=_refresh){Paint();_refresh=Time.unscaledTime+.12f;}
            if(!_session.Player.Input.Focused){_focusWasGood=_armed=false;_nav.Reset();return;}
            if(!_focusWasGood){_focusWasGood=true;return;}
            var k=Keyboard.current;var g=Gamepad.current;
            if(k?.escapeKey.wasPressedThisFrame==true || g?.buttonEast.wasPressedThisFrame==true || g?.startButton.wasPressedThisFrame==true){Dismiss();return;}
            if(!_armed){if(!Busy())_armed=true;return;}
            var stick=_nav.Read(g?.leftStick.ReadValue()??Vector2.zero);
            if (IsDeluxe) DeluxeInput(k, g, stick);
            else
            {
                if(k?.leftArrowKey.wasPressedThisFrame==true || g?.dpad.left.wasPressedThisFrame==true || stick.x<0) Pick(_selected-1);
                if(k?.rightArrowKey.wasPressedThisFrame==true || g?.dpad.right.wasPressedThisFrame==true || stick.x>0) Pick(_selected+1);
                if(k?.upArrowKey.wasPressedThisFrame==true || g?.dpad.up.wasPressedThisFrame==true || stick.y>0) Pick(_selected-3);
                if(k?.downArrowKey.wasPressedThisFrame==true || g?.dpad.down.wasPressedThisFrame==true || stick.y<0) Pick(_selected+3);
            }
            if(k?.rKey.wasPressedThisFrame==true || g?.buttonNorth.wasPressedThisFrame==true) { Reroll(); return; }
            if(k?.enterKey.wasPressedThisFrame==true || k?.numpadEnterKey.wasPressedThisFrame==true || g?.buttonSouth.wasPressedThisFrame==true)Buy();
        }

        private void WorldPrompt()
        {
            if(_worldHint==null || _director==null)return;
            var player=_director.ControlledPlayer;
            string hint=(_session==null && player!=null && !player.Suspended && !_director.RewardSelection && _director.HasLivingPlayer
                && player.Input.Focused && !RunBuildHud.Inspecting && !_director.VendingOpen) ? _director.VendingHint : null;
            bool show=!string.IsNullOrWhiteSpace(hint);
            if(_worldHint.gameObject.activeSelf!=show)_worldHint.gameObject.SetActive(show);
            if(show)
            {
                string key=player.Input.OrientationLabel("Interact");
                if(_hintLast!=hint || _keyLast!=key)
                {
                    _keyLast=key;_hintLast=hint;_worldText.text=$"[{key}]   {hint}";
                }
            }
        }
        private string _hintLast,_keyLast;

        private void Pick(int index) => SelectShelf(index, true);

        private void SelectShelf(int index, bool follow)
        {
            if(_session==null || _session.Count==0)return;
            int next=Mathf.Clamp(index,0,_session.Count-1);
            if(next!=_selected){_selected=next;PlayCue(ShopCue.Select);Paint();}
            if(follow && IsDeluxe) RevealDeluxeSelection();
        }

        private void Reroll()
        {
            if(!CanInput || _lastBuyFrame==Time.frameCount)return;
            _lastBuyFrame=Time.frameCount;
            bool refreshed=_session.TryReroll(_quotedReroll,out var result);
            PlayCue(refreshed?ShopCue.Reroll:ShopCue.Denied);
            SetMessage(result);
            Paint();
        }

        private void Buy()
        {
            if(!CanInput || _lastBuyFrame==Time.frameCount)return;
            _lastBuyFrame=Time.frameCount;
            if(_session.Count<=0){PlayCue(ShopCue.Denied);return;}
            var session=_session;var row=session.GetRow(_selected);
            string reason=IsDeluxe ? DeluxeReason(row,session.Coins) : Reason(row,session.Coins);
            if(reason.Length>0){PlayCue(ShopCue.Denied);SetMessage(reason);Paint();return;}
            bool purchased=session.TryBuy(_selected,out var result);
            PlayCue(purchased?ShopCue.Purchase:ShopCue.Denied);
            if(!ReferenceEquals(session,_session))return;
            if(!session.Opened || session.Player==null){Hide();return;}
            SetMessage(!string.IsNullOrWhiteSpace(result)?result:(purchased?"Purchase confirmed.":"Purchase unavailable."));
            Paint();
        }

        private void PlayCue(ShopCue cue)
        {
            if (_shopVoice == null)
            {
                _shopVoice = gameObject.AddComponent<AudioSource>();
                _shopVoice.playOnAwake = false;
                _shopVoice.ignoreListenerPause = true;
                _shopVoice.outputAudioMixerGroup = Resources.Load<AudioMixer>("Meridian SFX").FindMatchingGroups("UI")[0];
                _selectCue = Resources.Load<AudioClip>("Meridian Score/Select");
                _purchaseCue = Resources.Load<AudioClip>("Meridian Score/Commit");
                _deniedCue = Resources.Load<AudioClip>("Vending/MeridianVendorDenied");
                _rerollCue = Resources.Load<AudioClip>("Meridian Audio/CreditPickup");
            }

            // Use one 2D voice so rapid actions replace the previous cue rather than stacking it.
            (var clip, var volume) = cue switch
            {
                ShopCue.Select => (_selectCue, .36f),
                ShopCue.Purchase => (_purchaseCue, .55f),
                ShopCue.Reroll => (_rerollCue, .36f),
                _ => (_deniedCue, .45f)
            };
            _shopVoice.clip = clip;
            _shopVoice.volume = volume;
            _shopVoice.Play();
        }

        private void SetMessage(string text){_message=text;_messageUntil=Time.unscaledTime+3f;}
        internal static string Reason(VendingShopRow row,int coins)
        {
            if(row.Sold)return "SOLD OUT";
            if(!string.IsNullOrWhiteSpace(row.Unavailable))return row.Unavailable;
            if(coins<row.Price)return $"NEED {row.Price-coins} MORE {(row.Price-coins==1?"COIN":"COINS")}";
            return string.Empty;
        }

        private void Paint()
        {
            if(_session==null)return;
            int count=_session.Count,coins=_session.Coins;
            _credit.SetText("{0:0}  COINS",coins);
            _pad=_session.Player!=null && _session.Player.Input.UsingGamepad;
            _quotedReroll=_session.RerollCost;
            var canRefresh=_session.HasRerollableStock;
            _rerollLabel.text=canRefresh?$"{(_pad?"Y":"R")}   REROLL EQUIPMENT   /   {_quotedReroll} COINS":"NO EQUIPMENT TO REROLL";
            _rerollLabel.color=canRefresh && coins>=_quotedReroll?Power:Muted;
            _receipt.text=Time.unscaledTime<_messageUntil?_message:"One purchase per item. Other stock stays available.";
            _selected=Mathf.Clamp(_selected,0,Mathf.Max(0,count-1));
            if (IsDeluxe) PaintDeluxe(count,coins);
            else
            {
                _hint.text=_pad?"D-PAD  INSPECT     /     A  PURCHASE     /     B  LEAVE":"CLICK / ARROWS  INSPECT     /     ENTER  PURCHASE     /     ESC  LEAVE";
                for(int i=0;i<Mathf.Max(count,_rows.Count);i++)
                {
                    var cell=i<_rows.Count?_rows[i]:AddRow(i,_list,_rows);
                    cell.Rect.gameObject.SetActive(i<count);if(i>=count)continue;
                    LayoutRow(cell,count);
                    var row=_session.GetRow(i);
                    bool selected=i==_selected;
                    string kind=row.Kind.ToString();
                    Color accent=Tint(row.Rarity,kind);
                    cell.Plate.color=selected?new Color32(41,58,64,255):Chassis;
                    cell.Edge.color=selected?Power:Seam;
                    cell.Kicker.text=(selected?">   ":"")+(i<3?kind.ToUpperInvariant()+"   /   "+(row.Rarity??"").ToUpperInvariant():kind=="Revive"?"SERVICE   /   "+(row.Rarity??"").ToUpperInvariant():"SERVICE");
                    cell.Kicker.color=selected?Power:Muted;cell.Name.text=row.Title;
                    string reason=Reason(row,coins);
                    cell.Price.text=row.Sold?$"{row.Price} COINS   /   SOLD":coins<row.Price?$"{row.Price} COINS   /   {row.Price-coins} SHORT":reason.Length>0?$"{row.Price} COINS   /   UNAVAILABLE":$"{row.Price} COINS";
                    cell.Price.color=row.Sold?Muted:reason.Length>0?s_coral:Power;
                    SetArt(cell.Art,cell.Service,row,accent,i>=3);
                    if(selected)Detail(row,coins,reason,kind,accent);
                }
            }
            if(count==0)
            {
                _selectionName.text="No stock";_selectionKind.text=_selectionCopy.text=_compare.text=_pair.text=_price.text="";
                _buyLabel.text="UNAVAILABLE";_bigArt.enabled=_bigService.enabled=false;_buyPlate.color=Seam;
                LegendaryShopSeal.Bind(_bigArt,null);
            }
        }

        private void Detail(VendingShopRow row,int coins,string reason,string kind,Color accent)
        {
            _selectionKind.text=kind.ToUpperInvariant()+(string.IsNullOrWhiteSpace(row.Rarity)?"":"   /   "+row.Rarity.ToUpperInvariant());
            _selectionKind.color=accent;_selectionName.text=row.Title;_selectionCopy.text=row.Description;
            SetArt(_bigArt,_bigService,row,accent,row.Weapon==null && row.Perk==null);
            _pair.text=_compare.text="";
            _otherArt.sprite=null;_otherArt.enabled=false;_replacePlate.gameObject.SetActive(false);
            LegendaryShopSeal.Bind(_otherArt,null);
            Place(_compare.rectTransform,10,7,439,74);
            if(row.Weapon!=null)
            {
                var gun=_session.Player.Combat.Weapon;
                var item=row.Weapon;
                if(!string.IsNullOrWhiteSpace(item.Definition.Description))_selectionCopy.text=item.Definition.Description;
                int slot=gun.HasSecondary?gun.ActiveSlot:1;
                var magLabel = item.UnlimitedMagazine ? WeaponReadout.UnlimitedDisplay : item.Definition.Tuning.Magazine.ToString();
                _pair.text=$"{gun.CompareDirect(item):0.#} {CombatWeapon.DisplayDamageLabel(item.Definition.Id)}   /   {magLabel} BASE MAG" +
                    (item.HasGlyph?"   /   GLYPH":"");
                if(item.Signature != WeaponSignature.None)
                    _selectionCopy.text=$"{LegendaryArmory.Name(item.Signature)} · {LegendaryArmory.Detail(item.Signature)}";
                if(item.Affixes.Count>0)
                {
                    string mods="";
                    foreach(var affix in item.Affixes) mods+=(mods.Length>0?"   /   ":"")+WeaponModCatalog.Name(affix);
                    _pair.text+="\n"+mods;
                }
                _replacePlate.gameObject.SetActive(true);
                if(gun.HasSecondary)
                {
                    _otherArt.sprite=gun.Definition(slot)?.Icon;_otherArt.enabled=_otherArt.sprite!=null;
                    LegendaryShopSeal.Bind(_otherArt,gun.Instance(slot));
                    if(_otherArt.enabled)Place(_compare.rectTransform,101,7,348,74);
                }
                _compare.text=gun.HasSecondary
                    ? $"Dispenses on the floor. If picked up: VS SLOT {slot+1:00}  /  {gun.Name(slot)}."
                    : "Dispenses on the floor. Picking it up fills empty slot 02; your current weapon stays.";
            }
            else if(row.Perk!=null)
            {
                _replacePlate.gameObject.SetActive(true);_compare.text="Installs the perk immediately.";
                var build=_run?.Build;
                if(build!=null)
                {
                    int rank=build.Level(row.Perk.Id),next=Mathf.Min(row.Perk.MaxLevel,rank+1);
                    _pair.text=rank>=row.Perk.MaxLevel?"MAX RANK":$"RANK {next} / {row.Perk.MaxLevel}   /   {row.Perk.ValueTextAt(next)}";
                    if(RunLinkPresentation.Read(build,row.Perk.Id,out var perk,out var partner)==LinkDisplay.Available)
                    {
                        _replacePlate.gameObject.SetActive(true);_otherArt.sprite=perk.Icon;_otherArt.enabled=_otherArt.sprite!=null;
                        if(_otherArt.enabled)Place(_compare.rectTransform,101,7,348,74);
                        _compare.text=$"ALSO INSTALLS: {perk.Title}   /   With {partner}\n{perk.Effect}";
                    }
                }
            }
            if(kind=="Health" || kind=="Chrono")
            {
                _replacePlate.gameObject.SetActive(true);
                _compare.text=kind=="Health" ? "Dispenses a physical health pickup. Collect it to recover HP." : "Dispenses a physical chrono orb. Collect it to restore energy.";
            }
            if(kind=="Revive" && _run?.Build!=null)
            {
                _pair.text=$"IN RESERVE    {_run.Build.ReviveCharges} CHARGES";
                _replacePlate.gameObject.SetActive(true);
                _compare.text="Adds one charge, even if you already have one. Charges are used one at a time.";
            }
            _price.text=reason.Length>0?$"{row.Price} COINS   /   {reason}":$"{row.Price} COINS   /   {coins-row.Price} LEFT AFTER PURCHASE";
            _price.color=reason.Length>0?s_coral:Paper;
            _buyPlate.color=reason.Length>0?Seam:Power;
            _buyLabel.color=reason.Length>0?Paper:Inset;_buyLabel.text=reason.Length>0?"UNAVAILABLE":"PURCHASE";
        }

        private static void SetArt(Image art,VendingServiceGlyph service,VendingShopRow row,Color ink,bool generic)
        {
            art.sprite=row.Icon??row.Weapon?.Definition.Icon??row.Perk?.Icon;
            art.color=ink;art.enabled=art.sprite!=null;
            LegendaryShopSeal.Bind(art,row.Weapon);
            service.enabled=!art.enabled && generic;
            if(service.enabled)service.Set(row.Kind.ToString(),ink);
        }

        private static Color Tint(string rarity,string kind)
        {
            if(kind=="Health")return s_green;if(kind=="Chrono")return Power;
            if(kind=="Revive")return s_coral;
            return (rarity??"").ToUpperInvariant() switch { "RARE"=>s_blue,"EPIC"=>s_purple,"LEGENDARY"=>s_cream,
                "UNCOMMON"=>s_green,_=>Paper };
        }

        private TMP_Text T(RectTransform parent,string name,float x,float y,float w,float h,float size,Color ink,string text,bool bold=false,bool right=false,bool wraps=false)
        {
            TMP_Text label;
            if(_font!=null)label=Label(name,parent,_font);
            else {label=new GameObject(name,typeof(RectTransform)).AddComponent<TextMeshProUGUI>();label.rectTransform.SetParent(parent,false);label.font=TMP_Settings.defaultFontAsset;}Place(label.rectTransform,x,y,w,h);
            Style(label,size,ink,bold?FontStyles.Bold:FontStyles.Normal,wraps,size*.76f);
            label.alignment=right?TextAlignmentOptions.MidlineRight:TextAlignmentOptions.MidlineLeft;
            label.overflowMode=TextOverflowModes.Ellipsis;label.text=text;
            return label;
        }

        private static Image Plate(RectTransform parent,string name,float x,float y,float w,float h,Color ink,bool hit=false)
        {
            var image=new GameObject(name,typeof(RectTransform)).AddComponent<Image>();
            image.rectTransform.SetParent(parent,false);Place(image.rectTransform,x,y,w,h);
            image.raycastTarget=hit;image.color=ink;return image;
        }
        private static VendingServiceGlyph Service(RectTransform parent,float x,float y,float w,float h)
        {
            var glyph=new GameObject("Service symbol",typeof(RectTransform)).AddComponent<VendingServiceGlyph>();
            glyph.rectTransform.SetParent(parent,false);Place(glyph.rectTransform,x,y,w,h);
            glyph.raycastTarget=false;glyph.enabled=false;return glyph;
        }
        private static VendingShopPointer Pointer(RectTransform rect,System.Action press)
        {
            var hit=rect.gameObject.AddComponent<VendingShopPointer>();hit.Press=press;return hit;
        }
    }
}

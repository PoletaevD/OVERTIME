using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Overtime.ProtocolInk;

namespace Overtime
{
    // One persistent canvas tree: build cards on revision/selection, live numbers only while open.
    internal sealed class RunDossier
    {
        private const int Page = 4, BonusPage = 3;
        private readonly RectTransform _root;
        private readonly TMP_Text _font, _page, _count, _headline, _tag, _body, _rank, _current, _next, _link, _partner, _help;
        private readonly TMP_Text _life, _chrono, _shield, _coins;
        private readonly Image _lifeBar,_chargeBar,_shieldBar,_stamp;
        private readonly List<RunUpgradeDefinition> _owned = new(26);
        private readonly Cell[] _cells = new Cell[Page];
        private readonly Cell[] _bonuses = new Cell[BonusPage];
        private readonly TMP_Text _bonusCount,_bonusHint;
        private readonly Slot[] _slots = new Slot[2];
        private readonly StringBuilder _detail = new(120);
        private int _revision = -1, _selected;
        private Vector2 _lastMouse;

        private sealed class Cell
        {
            internal RectTransform Rect;
            internal Image Plate, Icon, Marker;
            internal TMP_Text Title, Section, Rank;
        }
        private sealed class Slot
        {
            internal Image Art;
            internal TMP_Text Name, Label, Stats, Mods;
            internal WeaponInstance Item;
            internal int Capacity, Active=-1;
            internal TemporalMode Mode;
            internal bool Populated;
        }

        internal RunDossier(RectTransform root,TMP_Text font)
        {
            _root=root; _font=font;
            _root.anchorMin=_root.anchorMax=_root.pivot=Vector2.one*.5f;
            _root.anchoredPosition=Vector2.zero;
            _root.sizeDelta=new Vector2(1456,830);
            var background=root.GetComponent<Image>() ?? root.gameObject.AddComponent<Image>();
            background.color=new Color32(11,18,23,250);
            background.raycastTarget=false;
            Plate(root,"Masthead edge",0,822,1456,8,Power);
            T(root,"Issue",32,781,800,26,17,Power,"MERIDIAN     /     OPERATIONS DIVISION");
            T(root,"Masthead",32,720,930,63,46,Paper,"FIELD LOADOUT",true);
            T(root,"Document code",1070,747,350,34,18,Muted,"PERSONNEL FILE   /   LIVE",true,true);
            for (int i=0;i<2;i++)
            {
                var slot=Plate(root,"Weapon "+(i+1),32+i*478,568,462,139,Chassis).rectTransform;
                _slots[i]=new Slot {
                    Art=Plate(slot,"Silhouette",12,40,89,63,Paper),
                    Label=T(slot,"Slot",114,103,333,28,15,Power,""),
                    Name=T(slot,"Name",114,71,333,35,24,Paper,"",true),
                    Stats=T(slot,"Performance",114,35,332,34,17,Muted,""),
                    Mods=T(slot,"Modules",14,3,436,29,16,Muted,"") };
                _slots[i].Art.preserveAspect=true;
            }
            var vitals=Plate(root,"Run telemetry",988,568,436,139,Inset).rectTransform;
            _life=Vital(vitals,"Health",12,96,Paper,out _lifeBar);
            _chrono=Vital(vitals,"Chrono",12,55,new Color32(118,235,216,255),out _chargeBar);
            _shield=Vital(vitals,"Shield",12,14,new Color32(113,181,255,255),out _shieldBar);
            _coins=T(vitals,"Wallet",271,46,146,62,20,Paper,"",true,true);
            Plate(root,"Section rule",32,546,1392,2,Seam);
            T(root,"Collection",32,493,474,48,30,Paper,"INSTALLED PERKS",true);
            _count=T(root,"Collection count",481,493,461,41,17,Muted,"",false,true);
            for (int i=0;i<Page;i++)
            {
                float x=32+(i%2)*464, y=344-(i/2)*139;
                var plate=Plate(root,"Perk "+(i+1),x,y,448,128,Chassis);
                var tile=plate.rectTransform;
                var c=_cells[i]=new Cell {Rect=tile,Plate=plate};
                c.Marker=Plate(tile,"Selected edge",0,0,5,128,Seam);
                c.Icon=Plate(tile,"Perk stamp",18,51,60,60,Paper); c.Icon.preserveAspect=true;
                c.Section=T(tile,"Class",92,85,343,28,15,Muted,"");
                c.Title=T(tile,"Perk",92,45,343,42,26,Paper,"",true);
                c.Rank=T(tile,"Rank",19,9,409,30,16,Power,"");
            }
            T(root,"Bonus section",32,150,510,43,26,Power,"BONUS PERKS",true);
            _bonusCount=T(root,"Bonus count",543,155,400,34,16,Muted,"",false,true);
            _bonusHint=T(root,"Bonus hint",32,72,886,64,18,Muted,"Pair matching perks to unlock an additional perk automatically.");
            for(int i=0;i<BonusPage;i++)
            {
                var plate=Plate(root,"Bonus "+(i+1),32+i*309,65,298,80,Chassis);
                var tile=plate.rectTransform;
                var c=_bonuses[i]=new Cell {Rect=tile,Plate=plate};
                c.Marker=Plate(tile,"Selected edge",0,0,4,80,Seam);
                c.Icon=Plate(tile,"Bonus stamp",11,15,51,51,Power);c.Icon.preserveAspect=true;
                c.Section=T(tile,"Class",70,47,218,23,14,Power,"BONUS PERK");
                c.Title=T(tile,"Name",70,11,220,35,20,Paper,"",true);
            }
            var info=Plate(root,"Inspection",974,64,450,470,Inset).rectTransform;
            Plate(info,"Copper edge",0,463,450,4,Seam);
            _stamp=Plate(info,"Selected stamp",20,379,68,67,Power); _stamp.preserveAspect=true;
            _tag=T(info,"Type",104,418,328,30,15,Muted,"");
            _headline=T(info,"Perk name",104,371,328,47,29,Paper,"",true);
            _rank=T(info,"Installed rank",20,330,410,32,18,Power,"",true);
            _body=T(info,"Description",20,245,410,84,21,Paper,"",false,false,true);
            Plate(info,"Rank rule",20,237,410,1,Seam);
            _current=T(info,"Current effect",20,185,410,49,19,Paper,"",false,false,true);
            _next=T(info,"Next effect",20,135,410,49,19,Muted,"",false,false,true);
            Plate(info,"Pair rule",20,126,410,1,Seam);
            _link=T(info,"Link label",20,88,410,31,18,Power,"",true);
            _partner=T(info,"Link detail",20,12,410,76,19,Paper,"",false,false,true);
            _help=T(root,"Input help",32,12,1010,36,17,Muted,"");
            _page=T(root,"Page",1100,12,324,36,18,Power,"",true,true);
        }

        private TMP_Text Vital(RectTransform parent,string name,float x,float y, Color color, out Image bar)
        {
            var t=T(parent,name,x,y+4,253,26,19,color,"",true);
            Plate(parent,name+" track",x,y,242,3,Seam);
            bar=Plate(parent,name+" level",x,y,242,3,color);
            return t;
        }

        internal void Show(RunUpgradeState build,PlaygroundPlayer player,TemporalDirector director,bool opened)
        {
            var parent=(RectTransform)_root.parent;
            var size=parent.rect.size;
            _root.localScale=Vector3.one*Mathf.Min(1f,Mathf.Min(size.x/1506f,size.y/865f));
            bool rebuild=opened || _revision!=build.Revision;
            if(rebuild)
            {
                _revision=build.Revision;
                _owned.Clear();
                for(int i=0;i<(int)UpgradeId.Count;i++)
                {
                    if(build.Level((UpgradeId)i)>0 && build.CatalogDefinition((UpgradeId)i) is { } def)
                        _owned.Add(def);
                }
                _owned.Sort((a,b)=>{int category=a.Category.CompareTo(b.Category);return category!=0?category:a.Id.CompareTo(b.Id);});
                _selected=Mathf.Clamp(_selected,0,Mathf.Max(0,_owned.Count+build.BonusPerks.Count-1));
            }
            var keyboard=Keyboard.current;var pad=Gamepad.current;
            int delta=0;
            if(keyboard?.leftArrowKey.wasPressedThisFrame==true || pad?.leftStickButton.wasPressedThisFrame==true) delta=-1;
            if(keyboard?.rightArrowKey.wasPressedThisFrame==true || pad?.rightStickButton.wasPressedThisFrame==true) delta=1;
            if(keyboard?.upArrowKey.wasPressedThisFrame==true) delta=-2;
            if(keyboard?.downArrowKey.wasPressedThisFrame==true) delta=2;
            if(keyboard?.pageUpKey.wasPressedThisFrame==true) delta=-Page;
            if(keyboard?.pageDownKey.wasPressedThisFrame==true) delta=Page;
            int total=_owned.Count+build.BonusPerks.Count;
            int selected=Mathf.Clamp(_selected+delta,0,Mathf.Max(0,total-1));
            if(keyboard?.homeKey.wasPressedThisFrame==true) selected=0;
            if(keyboard?.endKey.wasPressedThisFrame==true && build.BonusPerks.Count>0) selected=_owned.Count;
            if(!opened && delta==0 && Cursor.lockState!=CursorLockMode.Locked && Mouse.current!=null)
            {
                var pointer=Mouse.current.position.ReadValue();
                if ((_lastMouse-pointer).sqrMagnitude>1f)
                {
                    int basePage=Mathf.Min(_selected,Mathf.Max(0,_owned.Count-1))/Page;
                    int bonusPage=Mathf.Max(0,_selected-_owned.Count)/BonusPage;
                    for(int i=0;i<Page;i++)
                    {
                        int n=basePage*Page+i;
                        if(n<_owned.Count && RectTransformUtility.RectangleContainsScreenPoint(_cells[i].Rect,pointer)) selected=n;
                    }
                    for(int i=0;i<BonusPage;i++)
                    {
                        int n=bonusPage*BonusPage+i;
                        if(n<build.BonusPerks.Count && RectTransformUtility.RectangleContainsScreenPoint(_bonuses[i].Rect,pointer)) selected=_owned.Count+n;
                    }
                }
                _lastMouse=pointer;
            }
            if(rebuild || selected!=_selected)
            {
                _selected=selected; Paint(build);
            }
            _help.text=player.Input.UsingGamepad ? "HOLD VIEW   /   L3 PREVIOUS    R3 NEXT" : "HOLD TAB    /    ARROWS  INSPECT    /    PGUP, PGDN  PAGE    /    END  BONUS PERKS";
            var health=player.Combat.Health;
            _life.SetText("HP    {0:0} / {1:0}",health.Current,health.Maximum);
            _lifeBar.rectTransform.localScale=new Vector3(ChronoReserveArc.Ratio(health.Current,health.Maximum),1,1);
            var energy=director.Energy;
            _chrono.SetText("CHRONO    {0:0} / {1:0}",Mathf.Ceil(energy.Current),energy.Maximum);
            _chargeBar.rectTransform.localScale=new Vector3(ChronoReserveArc.Ratio(energy.Current,energy.Maximum),1,1);
            int shield=player.Combat.ShieldCurrent, max=player.Combat.ShieldMaximum;
            _shield.SetText("SHIELD    {0:0} / {1:0}",shield,max);
            _shieldBar.rectTransform.localScale=new Vector3(ChronoReserveArc.Ratio(shield,max),1,1);
            _coins.SetText("COINS\n{0:0}",build.Coins);
            var gun=player.Combat.Weapon;
            for(int i=0;i<2;i++) ShowSlot(gun,i,director.Mode,rebuild);
        }

        private void ShowSlot(CombatWeapon gun,int i,TemporalMode mode,bool force)
        {
            var view=_slots[i];
            var item=i==0 || gun.HasSecondary ? gun.Instance(i) : null;
            int cap=item==null?0:gun.Capacity(i);
            if(!force && view.Populated && view.Item==item && view.Active==gun.ActiveSlot && view.Capacity==cap && view.Mode==mode) return;
            view.Item=item;view.Active=gun.ActiveSlot;view.Capacity=cap;view.Mode=mode;view.Populated=true;
            bool active=i==gun.ActiveSlot && item!=null;
            view.Label.text=$"SLOT {i+1:00}  /  "+(item==null?"AVAILABLE":active?"IN HAND":"HOLSTERED")+(item==null?"":"   /   "+item.Rarity.ToString().ToUpperInvariant());
            view.Label.color=active?Power:Muted;
            view.Name.text=item?.Definition.DisplayName ?? "Empty weapon slot";
            view.Art.sprite=item?.Definition.Icon;view.Art.enabled=view.Art.sprite!=null;
            view.Stats.text=item==null?"":$"{gun.CompareDirect(item):0.#} {CombatWeapon.DisplayDamageLabel(item.Definition.Id)}   /   {cap} MAG   /   {gun.ReloadFor(i):0.##}s RELOAD";
            if(item==null) {view.Mods.text="Pick up a weapon to fill this slot";return;}
            _detail.Clear();
            if(item.HasGlyph) _detail.Append(GlyphModule.ModifierName);
            foreach(var mod in item.Affixes)
            {
                if(_detail.Length>0) _detail.Append("    /    ");
                _detail.Append(WeaponModCatalog.Name(mod));
            }
            view.Mods.text=_detail.Length>0?_detail.ToString():"STANDARD ISSUE";
        }

        private void Paint(RunUpgradeState build)
        {
            var bonuses=build.BonusPerks;
            bool onBonus=_selected>=_owned.Count && bonuses.Count>0;
            int page=Mathf.Min(_selected,Mathf.Max(0,_owned.Count-1))/Page;
            int pages=Mathf.Max(1,(_owned.Count+Page-1)/Page);
            int bonusPage=onBonus?(_selected-_owned.Count)/BonusPage:0;
            int bonusPages=Mathf.Max(1,(bonuses.Count+BonusPage-1)/BonusPage);
            _count.text=$"{_owned.Count} INSTALLED";
            _page.text=onBonus?$"BONUSES   {bonusPage+1:00}  /  {bonusPages:00}":$"PERKS   {page+1:00}  /  {pages:00}";
            _bonusCount.text=$"{bonuses.Count} UNLOCKED";
            _bonusHint.gameObject.SetActive(bonuses.Count==0);
            for (int i=0;i<BonusPage;i++)
            {
                int n=bonusPage*BonusPage+i;var c=_bonuses[i];
                c.Rect.gameObject.SetActive(n<bonuses.Count);
                if(n>=bonuses.Count) continue;
                var perk=bonuses[n];
                bool chosen=_selected==_owned.Count+n;
                c.Plate.color=chosen?new Color32(37,56,60,255):Chassis;
                c.Marker.color=chosen?Power:Seam;c.Title.text=perk.Title;
                c.Section.text=chosen?">  BONUS PERK":"BONUS PERK";
                c.Icon.sprite=perk.Icon;c.Icon.enabled=perk.Icon!=null;
            }
            for(int i=0;i<Page;i++)
            {
                int n=page*Page+i;var c=_cells[i];
                c.Rect.gameObject.SetActive(n<_owned.Count);
                if(n>=_owned.Count) continue;
                var def=_owned[n];var ink=ProtocolCard.CategoryColor(def.Category);
                c.Plate.color=_selected==n ? new Color32(37,56,60,255):Chassis;
                c.Marker.color=_selected==n ? Power:Seam;
                c.Icon.sprite=def.Icon;c.Icon.enabled=def.Icon!=null;c.Icon.color=ink;
                c.Section.text=ProtocolCard.CategoryName(def.Category)+"   /   "+def.Rarity.ToString().ToUpperInvariant();
                c.Title.text=def.Title;
                c.Rank.text=(_selected==n ? ">    " : "")+$"RANK  {build.Level(def.Id)} / {def.MaxLevel}";
            }
            if (onBonus)
            {
                var award=bonuses[_selected-_owned.Count];
                _stamp.sprite=award.Icon;_stamp.enabled=award.Icon!=null;_stamp.color=Power;
                _tag.text="BONUS PERK";_headline.text=award.Title;_rank.text="UNLOCKED   /   ONE PER RUN";
                _body.text=award.Effect;_current.text=_next.text="";
                _link.text="GRANTED BY";_link.color=Power;
                _partner.text=(build.CatalogDefinition(award.A)?.Title ?? award.A.ToString())+"   +   "+
                    (build.CatalogDefinition(award.B)?.Title ?? award.B.ToString());
                return;
            }
            if (_owned.Count==0)
            {
                _stamp.enabled=false;_tag.text="FIELD INTEL";_headline.text="No perks yet";
                _body.text="Clear a room and choose a perk. Its rank, next upgrade and possible synergy will appear here.";
                _rank.text=_current.text=_next.text=_link.text=_partner.text="";
                return;
            }
            var selected=_owned[_selected];int rank=build.Level(selected.Id);
            _stamp.sprite=selected.Icon;_stamp.enabled=selected.Icon!=null;_stamp.color=ProtocolCard.CategoryColor(selected.Category);
            _tag.text=ProtocolCard.CategoryName(selected.Category)+"  /  "+selected.Rarity.ToString().ToUpperInvariant();
            _headline.text=selected.Title;_rank.text=$"INSTALLED  /  RANK {rank} OF {selected.MaxLevel}";_body.text=selected.Description;
            _current.text="NOW     "+ selected.ValueTextAt(rank);
            _next.text=rank>=selected.MaxLevel ? "MAX RANK" : "NEXT     "+selected.ValueTextAt(rank+1);
            var status=RunLinkPresentation.Read(build,selected.Id,out var awardLink,out var partner);
            _link.text=status==LinkDisplay.None ? "":status==LinkDisplay.Active ? "BONUS PERK UNLOCKED":"PAIR TO UNLOCK A BONUS";
            _link.color=status==LinkDisplay.Active?Power:Muted;
            _partner.text=status==LinkDisplay.None ? "" : $"{awardLink.Title}   /   {(status==LinkDisplay.Active ? "with" : "needs")} {partner}\n{awardLink.Effect}";

        }

        private TMP_Text T(RectTransform parent,string name,float x,float y,float w,float h,float size,Color ink,string content,bool bold=false,bool right=false,bool wraps=false)
        {
            var text=Label(name,parent,_font);
            Place(text.rectTransform,x,y,w,h);
            Style(text,size,ink,bold?FontStyles.Bold:FontStyles.Normal,wraps,size*.77f);
            text.alignment=right?TextAlignmentOptions.MidlineRight:TextAlignmentOptions.MidlineLeft;
            text.overflowMode=TextOverflowModes.Ellipsis;text.text=content;
            return text;
        }

        private static Image Plate(RectTransform parent,string name,float x,float y,float w,float h,Color ink)
        {
            var img=new GameObject(name,typeof(RectTransform)).AddComponent<Image>();
            img.rectTransform.SetParent(parent,false);Place(img.rectTransform,x,y,w,h);
            img.raycastTarget=false;img.color=ink;
            return img;
        }
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Overtime.ProtocolInk;

namespace Overtime
{
    // The building already carries section names, route signs and equipment badges.
    // Only the information required to act now stays in the player's sight.
    [DefaultExecutionOrder(122)]
    internal sealed class MeridianReadouts : MonoBehaviour
    {
        private static readonly Color s_white = new Color32(255,251,239,255);
        private static readonly Color s_ice = new Color32(131,250,248,255);
        private static readonly Color s_orange = new Color32(255,166,91,255);
        private static readonly Color s_ink = new Color32(5,12,18,236);

        private TMP_Text _source;
        private Material _letterpress;
        private TemporalDirector _director;
        private SectorRoute _route;
        private PlaygroundInput _input;
        private Transform _canvas;
        private ShiftArc _dial;
        private RectTransform _hpRoot,_ammoRoot,_arcRoot,_tiles;
        private TMP_Text _hp,_ammo,_mode,_event,_warning,_folio;
        private Image _registrarHealth;
        private bool _unlimited;
        private int _folioRoom = -1, _folioHealth = -1;
        private MeridianRegistrar.Beat _folioBeat = (MeridianRegistrar.Beat)255;
        private Image _health,_supply,_remaining,_reload;
        private RectTransform _shieldDock, _glass, _peripheral;
        private Canvas _hudCanvas, _glassCanvas;
        private TMP_Text _shieldLabel;
        private ChronoReserveArc _reserveArc;
        private RunWalletReadout _wallet;
        private int _lastShield = -1, _lastCapacity = -1;
        private CanvasGroup _group,_share,_announce;
        private readonly RawImage[] _sigil = new RawImage[4];
        private readonly TMP_Text[] _keys = new TMP_Text[4];
        private WeaponInstance _last;
        private double _expires;
        private bool _edge,_pad;
        private int _life=-1,_mag=-1,_capacity=-1;
        private int _clock=-1;
        private TemporalMode _old=(TemporalMode)255;

        internal static MeridianReadouts Active { get; private set; }
        internal bool Edge => _edge;

        internal void Bind(PlaygroundHud display,TemporalDirector director,SectorRoute route)
        {
            _director=director;
            _route=route;
            _canvas=display.transform;
            _hudCanvas=display.GetComponent<Canvas>();
            _input=director.ControlledPlayer.GetComponent<PlaygroundInput>();
            _source=_canvas.Find("Combat Vitals/Health").GetComponent<TMP_Text>();
        }

        private void Start()
        {
            if(_canvas == null) return;
            Active=this;
            _letterpress = new Material(_source.fontSharedMaterial) { name="MERIDIAN / lifted type" };
            _letterpress.SetColor(ShaderUtilities.ID_OutlineColor,s_ink);
            _letterpress.SetFloat(ShaderUtilities.ID_OutlineWidth,.24f);
            _letterpress.EnableKeyword("UNDERLAY_ON");
            _letterpress.SetColor(ShaderUtilities.ID_UnderlayColor,new Color32(4,10,15,246));
            _letterpress.SetFloat(ShaderUtilities.ID_UnderlayDilate,.42f);
            _letterpress.SetFloat(ShaderUtilities.ID_UnderlayOffsetY,-.4f);
            _letterpress.SetFloat(ShaderUtilities.ID_UnderlaySoftness,.25f);
            var original = _canvas.Find("Temporal Timeline");
            if(original!=null) original.gameObject.SetActive(false);
            var vitals=_canvas.Find("Combat Vitals");
            if (!vitals.TryGetComponent<CanvasGroup>(out var hidden)) hidden=vitals.gameObject.AddComponent<CanvasGroup>();
            hidden.alpha=0f;
            hidden.blocksRaycasts=false;
            var sector=_canvas.Find("Sector Encounter");
            sector.GetComponent<Image>().enabled=false;
            foreach(var text in sector.GetComponentsInChildren<TMP_Text>(true))
                if(text.name!="Exit Direction") text.enabled=false;
            var arrow=(RectTransform)sector.Find("Exit Direction");
            arrow.SetParent(_canvas,false);
            arrow.anchorMin=arrow.anchorMax=new Vector2(.5f,.87f);
            arrow.anchoredPosition=Vector2.zero;
            arrow.pivot=new Vector2(.5f,.5f);
            GiveShade(arrow.GetComponent<TMP_Text>());
            var announcement=_canvas.Find("Room Announcement")?.GetComponent<TMP_Text>();
            if(announcement!=null)
            {
                Style(announcement,23,s_white,FontStyles.Bold,false,18);
                announcement.characterSpacing=7;
                announcement.alignment=TextAlignmentOptions.Center;
                announcement.rectTransform.anchoredPosition=new Vector2(0,307);
                GiveShade(announcement);
            }
            var hit=_canvas.Find("Hit Feedback/Hit Detail")?.GetComponent<TMP_Text>();
            if(hit!=null)
            {
                hit.fontSize=17;
                hit.characterSpacing=2.8f;
                hit.rectTransform.anchoredPosition=new Vector2(0,-88);
                GiveShade(hit);
            }
            var root=Dock(_canvas,"Live indicators",Vector2.zero,Vector2.zero,0,0);
            root.anchorMax=Vector2.one;
            root.SetSiblingIndex(vitals.GetSiblingIndex()+1);
            _group=root.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts=false;

            var viewmodel=_director.ControlledPlayer.WeaponView;
            var view=viewmodel.VisorCamera;
            _glass=Dock(view.transform,"Visor glass",Vector2.one*.5f,Vector2.zero,0,0);
            _glassCanvas=_glass.gameObject.AddComponent<Canvas>();
            _glassCanvas.renderMode=RenderMode.WorldSpace;
            _glassCanvas.worldCamera=view;
            _glassCanvas.sortingOrder=30;
            _glassCanvas.additionalShaderChannels=_hudCanvas.additionalShaderChannels;
            _peripheral=Dock(_glass,"Peripheral",Vector2.zero,Vector2.zero,0,0);
            _peripheral.anchorMax=Vector2.one;

            var folio = Dock(_peripheral,"Deck folio",Vector2.up,new Vector2(56,-53),374,56);
            _folio = Text(folio,"Current deck",0,28,366,31,20,s_white);
            _registrarHealth = Bar("Registrar record",folio,2,23,276,4,s_orange);
            _registrarHealth.enabled = false;

            _hpRoot=Dock(_peripheral,"Condition",Vector2.zero,new Vector2(60,46),300,70);
            _hp=Text(_hpRoot,"Life",0,10,140,60,51,s_white);
            var reserve = Dock(_peripheral,"Chrono reserve",new Vector2(.5f,0),new Vector2(0,ChronoReserveArc.DockOffset),
                ChronoReserveArc.DockWidth,ChronoReserveArc.DockHeight);
            _reserveArc=reserve.gameObject.AddComponent<ChronoReserveArc>();
            _reserveArc.raycastTarget=false;
            Bar("Health shadow",_hpRoot,0,0,247,8,s_ink);
            _health=Bar("Vital pulse",_hpRoot,1.5f,1.5f,244,5,s_white);
            _shieldDock=Dock(_hpRoot,"Shield",Vector2.zero,new Vector2(0,-12),248,52);
            var shieldBlue=new Color32(102,179,255,255);
            Bar("Shield track",_shieldDock,0,1,247,6,s_ink);
            _supply=Bar("Shield fill",_shieldDock,1.5f,2,244,4,shieldBlue);
            _shieldLabel=Text(_shieldDock,"Shield count",129,20,118,30,19,shieldBlue);
            _shieldLabel.alignment=TextAlignmentOptions.Right;
            _shieldDock.gameObject.SetActive(false);

            _ammoRoot=Dock(_peripheral,"Magazine",Vector2.right,new Vector2(-60,46),279,80);
            _ammo=Text(_ammoRoot,"Inventory",0,5,279,70,53,s_white);
            _ammo.alignment=TextAlignmentOptions.Right;
            _reload=Bar("Cycle",_ammoRoot,48,0,228,5,s_white);

            _arcRoot=Dock(root,"Recordable time",Vector2.one*.5f,Vector2.zero,284,155);
            _dial=_arcRoot.gameObject.AddComponent<ShiftArc>();
            _dial.raycastTarget=false;
            _share=_arcRoot.gameObject.AddComponent<CanvasGroup>();
            _tiles=Dock(_arcRoot,"Powers",Vector2.one*.5f,Vector2.zero,270,44);
            var marks=Resources.Load<Texture2D>("Temporal Glyphs");
            for(int i=0;i<4;i++)
            {
                var mark=new GameObject("Power",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                mark.rectTransform.SetParent(_tiles,false);
                Place(mark.rectTransform,17+i*68,5,35,35);
                mark.rectTransform.pivot=Vector2.one*.5f;
                mark.rectTransform.anchoredPosition=new Vector2(34+i*67,22);
                mark.raycastTarget=false;
                mark.texture=marks;
                mark.uvRect=new Rect(i%2*.5f,i<2?.5f:0f,.5f,.5f);
                mark.enabled=marks!=null;
                var outline=mark.gameObject.AddComponent<Outline>();
                outline.effectColor=s_ink;
                outline.effectDistance=new Vector2(1.5f,-1.5f);
                _sigil[i]=mark;
                _keys[i]=Text(_tiles,"Control",i*67,-38,68,31,18,s_white);
                _keys[i].alignment=TextAlignmentOptions.Center;
            }

            _mode=Text(root,"Temporal status",0,0,461,37,23,s_white);
            AtCentre(_mode.rectTransform,-90);
            _mode.alignment=TextAlignmentOptions.Center;
            _warning=Text(root,"Timed floor",0,0,398,31,22,s_orange);
            _warning.alignment=TextAlignmentOptions.Center;
            AtCentre(_warning.rectTransform,112);
            _remaining=Bar("Release",_warning.rectTransform,91,-4,216,4,s_orange);
            _event=Text(_peripheral,"On issue",0,0,477,72,20,s_white);
            _event.alignment=TextAlignmentOptions.Right;
            _event.rectTransform.anchorMin=_event.rectTransform.anchorMax=Vector2.right;
            _event.rectTransform.pivot=Vector2.right;
            _event.rectTransform.anchoredPosition=new Vector2(-59,135);
            _announce=_event.gameObject.AddComponent<CanvasGroup>();
            _last=_route.Weapon?.Instance(_route.Weapon.ActiveSlot);
            _wallet=new RunWalletReadout(_peripheral,_source,_letterpress);
            SelectDisplay(ShiftSettings.EdgeHud);
            foreach(var child in _glass.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer=viewmodel.VisorLayer;
        }

        internal void SelectDisplay(bool edge)
        {
            _edge=edge;
            _old=(TemporalMode)255;
            _hpRoot.anchoredPosition=edge ? new Vector2(56,47) : new Vector2(52,42);
            // The center dial is an aiming aid. Only its EDGE layout belongs on the moving glass.
            _arcRoot.SetParent(edge ? _peripheral : _group.transform,false);
            foreach(var child in _arcRoot.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer=edge ? _director.ControlledPlayer.WeaponView.VisorLayer : _canvas.gameObject.layer;
            _arcRoot.anchorMin=_arcRoot.anchorMax=edge ? new Vector2(.5f,0) : Vector2.one*.5f;
            _arcRoot.anchoredPosition=edge ? new Vector2(0,85) : Vector2.zero;
            _tiles.gameObject.SetActive(edge);
            _ammoRoot.gameObject.SetActive(edge);

            _warning.rectTransform.anchorMin=_warning.rectTransform.anchorMax=edge ? new Vector2(.5f,.94f) : Vector2.one*.5f;
            _warning.rectTransform.anchoredPosition=edge ? Vector2.zero : new Vector2(0,112);
            // EDGE's mode text sits above the reserve and shares its visor motion.
            _mode.rectTransform.SetParent(edge ? _peripheral : _group.transform,false);
            _mode.gameObject.layer=_arcRoot.gameObject.layer;
            _mode.rectTransform.anchorMin=_mode.rectTransform.anchorMax=edge ? new Vector2(.5f,0) : Vector2.one*.5f;
            float statusOffset=ChronoReserveArc.DockOffset+ChronoReserveArc.DockHeight+_mode.rectTransform.rect.height*.5f+9f;
            _mode.rectTransform.anchoredPosition=new Vector2(0,edge ? statusOffset : -101);

            _event.rectTransform.anchoredPosition=new Vector2(-59,edge ? 135 : 50);
            UpdateKeys();
        }

        private void UpdateKeys()
        {
            _pad = _input != null && _input.UsingGamepad;
            for (var i = 0; i < _keys.Length; i++)
            {
                var key = _input != null ? _input.TemporalLabel((TemporalMode)(i + 1)) : string.Empty;
                _keys[i].text = _edge && _pad ? EdgePadLabel(key) : key;
            }
        }

        // The EDGE rail has 67 units per binding. Shorten the actual control,
        // not the power: a rebind must still identify the right direction.
        internal static string EdgePadLabel(string key)
        {
            return key switch
            {
                "D-PAD RIGHT" or "D-PAD/RIGHT" or "DPAD RIGHT" or "DPAD/RIGHT" => "D-RIGHT",
                "D-PAD UP" or "D-PAD/UP" or "DPAD UP" or "DPAD/UP" => "D-UP",
                "D-PAD DOWN" or "D-PAD/DOWN" or "DPAD DOWN" or "DPAD/DOWN" => "D-DOWN",
                "D-PAD LEFT" or "D-PAD/LEFT" or "DPAD LEFT" or "DPAD/LEFT" => "D-LEFT",
                _ => key
            };
        }

        private void LateUpdate()
        {
            if (!_arcRoot || !_director || !_route || _director.PlayerTimeline == null || _director.WorldTimeline == null) return;
            _group.alpha = !_director.RewardSelection && !_route.Transferring && _director.HasLivingPlayer ? 1f : 0f;
            if (_group.alpha==0f) { ApplyHelmet(true); return; }
            ApplyHelmet(false);
            UpdateFolio();
            if(_input != null && _pad != _input.UsingGamepad) UpdateKeys();
            var combat=_director.ControlledPlayer.Combat;
            var gun=_route.Weapon;
            var energy=_director.Energy;
            var mode=_director.Mode;
            var life=combat.Health;
            var ratio=Mathf.Clamp01((float)life.Current/life.Maximum);
            var supply=Mathf.Clamp01(energy.Current/energy.Maximum);
            var low=ratio<=.25f;
            if(_life!=life.Current)
            {
                _life=life.Current;
                _hp.SetText("<size=57%>+ </size>{0:0}",_life);
                _hp.color=_health.color=low?s_orange:s_white;
            }
            _reserveArc.Read(energy.Current,energy.Maximum);
            _health.rectTransform.localScale=new Vector3(ratio,1,1);
            int shield=combat.ShieldCurrent, shieldMax=combat.ShieldMaximum;
            if (_lastShield!=shield || _lastCapacity!=shieldMax)
            {
                _lastShield=shield; _lastCapacity=shieldMax;
                _shieldDock.gameObject.SetActive(shieldMax>0);
                _shieldLabel.SetText("SHIELD   {0:0}",shield);
                _supply.rectTransform.localScale=new Vector3(ChronoReserveArc.Ratio(shield,shieldMax),1,1);
            }

            // DIAL's in-world projection disappears behind a full-screen sight.
            // Hand off to the same corner used by EDGE, never show two counters.
            bool corner = !gun.HasBeatGun && (_edge || DeadlineScope.CoversReadout(gun));
            if (_ammoRoot.gameObject.activeSelf != corner) _ammoRoot.gameObject.SetActive(corner);
            var capacity = gun.MagazineCapacity;
            var unlimited=!gun.HasBeatGun && gun.Instance(gun.ActiveSlot)?.UnlimitedMagazine==true;
            if (_unlimited!=unlimited || _mag != gun.Magazine || _capacity != capacity)
            {
                _unlimited=unlimited;
                _mag = gun.Magazine;
                _capacity = capacity;
                if (unlimited) _ammo.SetText(WeaponReadout.UnlimitedDisplay);
                else _ammo.SetText(WeaponReadout.MagazineFormat, _mag, _capacity);
            }
            _ammo.color=!unlimited && _mag<=1?s_orange:s_white;
            _reload.enabled=!unlimited && (gun.IsReloading||gun.IsCharging);
            if(_reload.enabled)_reload.rectTransform.localScale=new Vector3(gun.IsCharging?gun.ChargeProgress:gun.ReloadProgress,1,1);
            var equipped=gun.Instance(gun.ActiveSlot);
            if (equipped!=_last)
            {
                _last=equipped;
                // The loan's timing rail occupies the issue line. Cancel any
                // outgoing toast as well, then announce the restored kit normally.
                if (gun.HasBeatGun)
                {
                    _expires = 0d;
                }
                else if(equipped!=null)
                {
                    var details=LegendaryArmory.Name(equipped.Signature);
                    if (equipped.HasGlyph) details+=(details.Length>0?"  /  ":"")+GlyphModule.ModifierName;
                    foreach(var a in equipped.Affixes) details+=(details.Length>0?"  /  ":"")+WeaponModCatalog.Name(a);
                    _event.text=equipped.Definition.DisplayName.ToUpperInvariant()+"\n<size=80%>"+details+"</size>";
                    _expires=Time.unscaledTimeAsDouble+1.9d;
                }
            }
            _announce.alpha = Mathf.Clamp01((float)(_expires-Time.unscaledTimeAsDouble)*3.5f)*(1-gun.AimBlend);
            float player=Available(_director.PlayerTimeline),world=Available(_director.WorldTimeline);
            _dial.Show(_edge,player/Window(_director.PlayerTimeline),world/Window(_director.WorldTimeline),ratio,supply,mode);
            _share.alpha = _edge ? 1f : Mathf.Lerp(mode==TemporalMode.Normal?.83f:1f,0f,gun.AimBlend);
            // RESET keeps going after the shorter timeline runs out.
            var left = mode switch
            {
                TemporalMode.Reset => Mathf.Max(player, world),
                TemporalMode.Recall => player,
                _ => world
            };
            int tenths=Mathf.RoundToInt(left*10f);
            if(_old!=mode || tenths!=_clock)
            {
                _old=mode;
                _clock=tenths;
                _mode.color=TemporalEffects.ModeColor(mode);
                switch(mode)
                {
                    case TemporalMode.Reset: _mode.SetText("RESET   {0:1} s", left); break;
                    case TemporalMode.Override: _mode.SetText("WORLD   <<   {0:1} s",world); break;
                    case TemporalMode.Recall: _mode.SetText("SELF   <<   {0:1} s",player); break;
                    case TemporalMode.BulletTime: _mode.SetText("SLOW   /   {0:0}%",_director.WorldTimeline.Rate*100f); break;
                    default: _mode.text=""; break;
                }
                for(int i=0;i<4;i++)
                {
                    bool active=(int)mode==i+1;
                    _sigil[i].color=active?_mode.color:s_white;
                    _sigil[i].rectTransform.localScale=Vector3.one*(active?1.31f:1f);
                    _keys[i].color=active?_mode.color:s_white;
                }
            }
            if(mode==TemporalMode.Normal) _mode.text=energy.Empty?"CHRONO DEPLETED":"";
            var stamp = _route.ActiveRoom == null ? null : _route.ActiveRoom.Punch;
            bool warning=stamp!=null && (stamp.Refunded || stamp.State.Phase is HazardPhase.Warning or HazardPhase.Active);
            if (_warning.gameObject.activeSelf!=warning) _warning.gameObject.SetActive(warning);
            if(!warning)return;
            var state=stamp.State;
            var reversing=_director.WorldTimeline.Direction==TemporalDirection.Reverse;
            var atRisk=stamp.OnTarget && !reversing;
            _warning.color=atRisk?s_orange:s_white;
            _warning.text=stamp.Refunded?"TRANSFER    +5":reversing?"STAMP   <<":atRisk?"JUMP OR MOVE":"STAMP CLEAR";
            _remaining.color=atRisk?s_orange:s_ice;
            _remaining.rectTransform.localScale=new Vector3(stamp.Refunded?1:Mathf.Clamp01(state.Remaining/(state.Phase==HazardPhase.Active?ClockPunch.Pulse:ClockPunch.Telegraph)),1,1);
        }

        private void ApplyHelmet(bool hidden)
        {
            var player=_director.ControlledPlayer;
            var camera=player.CameraRig;
            bool steady=hidden || player.Suspended || _input==null || !_input.Focused || Time.timeScale==0f || player.ReducedMotion ||
                        camera.ReducedMotion || camera.IsRewinding || RunBuildHud.Inspecting;
            var viewmodel=player.WeaponView;
            // A fullscreen scope masks world geometry. Put the same readouts above it, without a duplicate.
            bool scoped=_route.Weapon != null && DeadlineScope.CoversReadout(_route.Weapon);
            var parent=scoped ? _group.transform : _glass;
            if(_peripheral.parent!=parent) _peripheral.SetParent(parent,false);
            _glassCanvas.enabled=!hidden && !scoped && _hudCanvas.isActiveAndEnabled;
            _wallet?.Tick(_route.Progression?.Build,steady,Time.unscaledTimeAsDouble);
            if(!_glassCanvas.enabled) return;

            var view=_glassCanvas.worldCamera;
            var layout=((RectTransform)_canvas).rect.size;
            if(layout.y<=0f) return;
            float depth=view.nearClipPlane*2.7f;
            float halfHeight=depth*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            float unit=halfHeight*2f/layout.y;
            // Keep the entire visor inside the frame even at full tilt. Text keeps its design scale.
            _glass.sizeDelta=layout*.90f;
            _glass.localScale=Vector3.one*unit;
            var motion=steady ? Pose.identity : viewmodel.VisorMotion;
            var pose=GlassPose(motion,view.aspect,_route.Weapon?.AimBlend ?? 0f);
            _glass.SetLocalPositionAndRotation(new Vector3(pose.position.x*unit,pose.position.y*unit,depth),pose.rotation);
        }

        // Camera-space degrees; constrain wide-aspect perspective and keep type readable even during a swap.
        internal static Pose GlassPose(Pose weapon,float aspect,float aim)
        {
            var p=weapon.position;
            var e=weapon.rotation.eulerAngles;
            float weight=Mathf.Lerp(1f,.42f,Mathf.Clamp01(aim));
            float yawLimit=3.4f/Mathf.Max(1f,aspect/1.78f);
            float pitch=Mathf.Clamp(Mathf.DeltaAngle(0f,e.x)*.55f-p.y*29f,-3.6f,3.6f);
            float yaw=Mathf.Clamp(Mathf.DeltaAngle(0f,e.y)*.85f+p.x*28f,-yawLimit,yawLimit);
            float rollLimit=2f/Mathf.Max(1f,aspect/1.78f);
            float roll=Mathf.Clamp(Mathf.DeltaAngle(0f,e.z)*.42f,-rollLimit,rollLimit);
            return new Pose(new Vector3(Mathf.Clamp(p.x*490f,-17f,17f),Mathf.Clamp(p.y*420f+p.z*60f,-17f,17f),0f)*weight,
                Quaternion.Euler(pitch*weight,yaw*weight,roll*weight));
        }

        private void UpdateFolio()
        {
            var node = _route.CurrentNode;
            int page = _route.RoomIndex;
            if (_route.Current.Registrar is { } registrar && _route.Current.State == EncounterState.Active)
            {
                int health = registrar.Health.Current;
                var beat = registrar.State.Beat;
                if (_folioRoom == page && _folioHealth == health && _folioBeat == beat) return;
                _folioRoom = page;
                _folioHealth = health;
                _folioBeat = beat;
                _folio.text = beat == MeridianRegistrar.Beat.Open ? "RG-02    /    PORT OPEN" : "RG-02    /    REGISTRAR";
                _registrarHealth.enabled = true;
                _registrarHealth.rectTransform.localScale = new Vector3((float)health / registrar.Health.Maximum,1,1);
                return;
            }
            if (_folioRoom == page && _folioHealth == -1) return;
            _folioRoom = page;
            _folioHealth = -1;
            _registrarHealth.enabled = false;
            if (node.Deck == 0) { _folio.text = ""; return; }
            int sector = page + 1 - (node.Deck == 2 ? MeridianCampaign.SecurityLength : 0);
            _folio.text = node.Deck == 2 ? $"02    /    RECORDS ANNEX     {sector:00}/09" : $"01    /    SECURITY     {sector:00}/09";
        }

        private static float Available(TemporalTimeline t) => Mathf.Max(0f,(float)(t.Duration-t.Depth));
        private static float Window(TemporalTimeline t) => Mathf.Max(.01f,(float)((t.Capacity-1)*TemporalTimeline.TickDuration));

        private static void AtCentre(RectTransform r,float y)
        {
            r.pivot=r.anchorMin=r.anchorMax=Vector2.one*.5f;
            r.anchoredPosition=Vector2.up*y;
        }

        private static RectTransform Dock(Transform parent, string id, Vector2 anchor, Vector2 point,float width,float height)
        {
            var rt=new GameObject(id,typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=anchor;
            rt.sizeDelta=new Vector2(width,height);
            rt.anchoredPosition=point;
            return rt;
        }

        private static Image Bar(string id,Transform parent,float x,float y,float width,float height,Color tint)
        {
            var b=Dock(parent,id,Vector2.zero,new Vector2(x,y),width,height).gameObject.AddComponent<Image>();
            b.color=tint;
            b.raycastTarget=false;
            return b;
        }

        private void GiveShade(TMP_Text label)
        {
            label.fontSharedMaterial=_letterpress;
            label.UpdateMeshPadding();
        }

        private TMP_Text Text(Transform parent,string name,float x,float y,float width,float height,float size,Color tint)
        {
            var t=Label(name,parent,_source);
            Place(t.rectTransform,x,y,width,height);
            Style(t,size,tint,FontStyles.Bold,false,size*.78f);
            GiveShade(t);
            t.text="";
            return t;
        }

        private void OnDestroy()
        {
            _wallet?.Unbind();
            if(_glass) Destroy(_glass.gameObject);
            if(Active==this) Active=null;
            if(_letterpress!=null) Destroy(_letterpress);
        }
    }
}

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Overtime
{
    // One opt-in shift. The schedule owns which rooms use it; this component
    // owns only the latched room look, local live shot cues and entry notice.
    [DisallowMultipleComponent]
    internal sealed class NightShiftPilot : MonoBehaviour
    {
        private const float PulseLife = .58f;
        private const float PulseReach = 3.2f;
        private const float MergeRadiusSqr = .95f * .95f;
        private const float NoticeLife = 4.2f;
        private const int Geometry = 1;
        private static bool s_requested;
        private static readonly Color s_hostile = new(1f, .52f, .29f);
        private static readonly Color s_player = new(.54f, .81f, 1f);

        private sealed class Pulse
        {
            internal Light Light;
            internal bool Hostile;
            internal float Left;
            internal float Age;
        }

        private readonly Pulse[] _pulses = new Pulse[4];
        private readonly List<(Light light,float normal,float night)> _practicals = new();
        private readonly HashSet<int> _announced = new();
        private SectorRoute _route;
        private TemporalDirector _director;
        private CombatWeapon _weapon;
        private WeaponPresentation _viewModel;
        private RoomRuntime _room;
        private bool _chosen;
        private bool _seenInitialRoom;
        private Volume _volume;
        private VolumeProfile _volumeProfile;
        private ColorAdjustments _exposure;
        private TMP_Text _hint;
        private float _blend;
        private float _notice;
        private bool _bound;
        internal bool Active { get; private set; }
        internal int AnnouncedRooms => _announced.Count;
        internal int LiveLamps
        {
            get
            {
                var count=0;
                foreach(var pulse in _pulses) if(pulse?.Light.enabled == true) count++;
                return count;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRequest() => s_requested = false;
        internal static void RequestNext(bool night) => s_requested = night;
        internal static bool TakeRequest()
        {
            bool result = s_requested;
            s_requested = false;
            return result;
        }

        internal static bool IsOptedIn(SectorRoute route) => route && route.TryGetComponent<NightShiftPilot>(out var pilot) && pilot._bound;

        internal static NightShiftPilot Attach(SectorRoute route, TemporalDirector director)
        {
            if (!route || director == null || !route.Generated || route.Orientation != null) return null;
            var pilot = route.gameObject.AddComponent<NightShiftPilot>();
            pilot.Bind(route,director);
            return pilot;
        }

        internal static bool CombatOnly(EncounterController encounter)
        {
            return encounter != null && encounter.Boss == null && encounter.Registrar == null && encounter.DeadAir == null;
        }

        internal static bool AudibleShot(FieldCue cue) =>
            cue is FieldCue.GuardFire or FieldCue.DroneFire or FieldCue.AuditorFire or FieldCue.EnforcerFire;

        internal static float PulseEnvelope(float age,float left) =>
            Mathf.SmoothStep(0f,1f,Mathf.Clamp01(age / .045f)) *
            Mathf.SmoothStep(0f,1f,Mathf.Clamp01(left / .26f));

        internal static bool ClearSight(Vector3 near,Vector3 shooter,int geometry) =>
            (shooter-near).sqrMagnitude <= .01f || !Physics.Linecast(near,shooter,geometry,QueryTriggerInteraction.Ignore);

        private void Bind(SectorRoute route,TemporalDirector director)
        {
            _route=route; _director=director;
            _weapon=route.Weapon;
            _viewModel=director.ControlledPlayer.GetComponentInChildren<WeaponPresentation>(true);
            _director.FieldSound+=Hear;
            _director.GuardWeaponSound+=GuardSound;
            if(_weapon!=null) _weapon.ShotFired+=PlayerShot;
            _bound=true;

            // Standalone additive room grade, touching neither source PP asset nor the
            // existing temporal/boss blends. When weight is zero it does not contribute.
            foreach (var volume in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (volume.name!="PP" || volume.gameObject.scene!=gameObject.scene) continue;
                var host=new GameObject("NIGHT SHIFT / localized exposure");
                host.layer=volume.gameObject.layer;
                host.transform.SetParent(transform,false);
                _volumeProfile=ScriptableObject.CreateInstance<VolumeProfile>();
                _volumeProfile.name="NIGHT SHIFT / room contrast";
                _exposure=_volumeProfile.Add<ColorAdjustments>(false);
                _exposure.postExposure.Override(-1.28f);
                _volume=host.AddComponent<Volume>();
                _volume.isGlobal=true;
                _volume.priority=volume.priority+20f;
                _volume.weight=0f;
                _volume.sharedProfile=_volumeProfile;
                break;
            }

            var lamps=new GameObject("NIGHT SHIFT / shot lights");
            lamps.transform.SetParent(transform,false);
            for (var i=0;i<_pulses.Length;i++)
            {
                var node=new GameObject(i==0 ? "Player muzzle bounce" : "Hostile muzzle bounce "+i);
                node.transform.SetParent(lamps.transform,false);
                var light=node.AddComponent<Light>();
                light.type=LightType.Point;
                light.range=PulseReach;
                light.shadows=LightShadows.Hard;
                light.renderMode=LightRenderMode.Auto;
                light.bounceIntensity=0f;
                light.intensity=0f;
                light.enabled=false;
                _pulses[i]=new Pulse { Light=light };
            }
            MakeHint();
        }

        private void MakeHint()
        {
            var obj=new GameObject("NIGHT SHIFT / room briefing",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            obj.transform.SetParent(transform,false);
            var canvas=obj.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=22000;
            var scale=obj.GetComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1920f,1080f);
            scale.matchWidthOrHeight=1f;
            var label=new GameObject("Briefing text",typeof(RectTransform),typeof(TextMeshProUGUI));
            label.transform.SetParent(obj.transform,false);
            var rect=label.GetComponent<RectTransform>();
            rect.anchorMin=rect.anchorMax=new Vector2(.5f,1f);
            rect.pivot=new Vector2(.5f,1f);
            rect.anchoredPosition=new Vector2(0f,-112f);
            rect.sizeDelta=new Vector2(840f,56f);
            _hint=label.GetComponent<TMP_Text>();
            _hint.font=TMP_Settings.defaultFontAsset;
            _hint.alignment=TextAlignmentOptions.Center;
            _hint.fontSize=22f;
            _hint.raycastTarget=false;
            _hint.text="<b>NIGHT SHIFT</b>   /   Shots reveal their source";
            _hint.color=new Color(.83f,.90f,.99f,1f);
            _hint.enabled=false;
        }

        private void UpdateRoom()
        {
            var next=_route.ActiveRoom;
            if(_seenInitialRoom && _room==next) return;
            _seenInitialRoom=true;
            RestoreRoom();
            _room=next;
            _chosen=next && CombatOnly(next.Encounter) &&
                ShiftRuleSchedule.ForRoute(_route,_route.RoomIndex,ShiftRule.NightShift).Rule==ShiftRule.NightShift;
            _blend=0f;
            if(!_chosen) return;

            // These are the authored practicals, never hazard/pickup/muzzle lights
            // or adjoining corridor lights. Keep a working guide well above black.
            foreach(var light in next.GetComponentsInChildren<Light>(true))
            {
                if(!light) continue;
                var factor=light.name switch
                {
                    "Overhead work lamp" => .57f,
                    "Wall contact wash" => .21f,
                    "Far task light" => .52f,
                    "Bounce Lighting" => .72f,
                    _ => 1f
                };
                if(factor<1f) _practicals.Add((light,light.intensity,factor));
            }
        }

        private void RestoreRoom()
        {
            foreach(var (light,intensity,_) in _practicals) if(light)light.intensity=intensity;
            _practicals.Clear();
            _notice=0f;
            DarkLamps(clear:true);
        }

        private void LateUpdate()
        {
            if(!_bound) return;
            UpdateRoom();
            var player=_director.ControlledPlayer;
            bool reduced=ShiftSettings.ReduceMotion || player.ReducedMotion;
            // The chosen rule is deliberately invisible in the corridor and while
            // Waiting. It starts when the encounter itself changes to Active.
            Active=_chosen && _route.Orientation==null && !_route.Transferring && !_route.Finished &&
                _room && !_route.InPassage && _room.Encounter.State==EncounterState.Active;
            float dt=Mathf.Min(.075f,Time.unscaledDeltaTime);
            var goal=Active?1f:0f;
            _blend=Mathf.MoveTowards(_blend,goal,dt*(Active?1.75f:2.4f));
            var eased=Mathf.SmoothStep(0f,1f,_blend)*(reduced?.65f:1f);
            foreach(var (light,intensity,factor) in _practicals) if(light)light.intensity=intensity*Mathf.Lerp(1f,factor,eased);
            if(_volume) _volume.weight=eased;

            if(Active && _announced.Add(_route.CurrentNode.Id))_notice=NoticeLife;
            if(!player.Suspended) _notice=Mathf.Max(0f,_notice-dt);
            if(_hint)
            {
                _hint.enabled=Active && _notice>0f && !player.Suspended && !_director.RewardSelection && !_route.VendingOpen;
                var tint=_hint.color;
                tint.a=reduced?1f:Mathf.Clamp01(_notice/.28f);
                _hint.color=tint;
            }

            if(!Active || player.Suspended || _director.IsRewinding || !_director.HasLivingPlayer || _director.RewardSelection || _route.VendingOpen)
            {
                DarkLamps(clear:true);
                return;
            }
            var eye=_director.PlayerAim.origin;
            foreach(var pulse in _pulses)
            {
                pulse.Age+=dt;
                pulse.Left=Mathf.Max(0f,pulse.Left-dt);
                if(pulse.Left<=0f || pulse.Hostile && !ClearSight(eye,pulse.Light.transform.position,Geometry))
                {
                    pulse.Light.enabled=false;
                    continue;
                }
                pulse.Light.enabled=true;
                pulse.Light.intensity=PulseEnvelope(pulse.Age,pulse.Left)*(pulse.Hostile?3.5f:2.0f)*(reduced?.48f:1f);
            }
        }

        private void Hear(FieldCue cue,Vector3 point)
        {
            if(AudibleShot(cue)) Reveal(point,hostile:true);
        }

        private void GuardSound(WeaponDefinition weapon,Vector3 point,bool reload)
        {
            if(!reload)Reveal(point,hostile:true);
        }

        private void PlayerShot()
        {
            var player=_director.ControlledPlayer;
            var source=_director.PlayerAim;
            var sight=source;
            var at=source.origin+source.direction*.30f;
            if(_viewModel && _weapon.ActiveDefinition != null)
                at=_viewModel.SampleShot(_weapon.ActiveDefinition.Id,ref sight,player.AimUp) ?? at;
            if(!ClearSight(source.origin,at,Geometry))at=source.origin;
            Reveal(at,hostile:false);
        }

        private void Reveal(Vector3 point,bool hostile)
        {
            if(!Active || !_director.CanAffectWorld || _director.IsRewinding || !_director.HasLivingPlayer) return;
            var eye=_director.PlayerAim.origin;
            if((point-eye).sqrMagnitude > 32f*32f || hostile && !ClearSight(eye,point,Geometry))return;
            int first=hostile?1:0;
            int last=hostile?_pulses.Length:1;
            var selected=_pulses[first];
            for(int i=first;i<last;i++)
            {
                var candidate=_pulses[i];
                if(candidate.Left>0f && (candidate.Light.transform.position-point).sqrMagnitude<MergeRadiusSqr)
                {
                    selected=candidate;
                    break;
                }
                if(candidate.Left<selected.Left)selected=candidate;
            }
            // Refresh nearby automatic fire rather than flashing in its fire rate.
            var fresh=selected.Left<=0f || (selected.Light.transform.position-point).sqrMagnitude>=MergeRadiusSqr;
            if(fresh)selected.Age=0f;
            selected.Left=PulseLife;
            selected.Hostile=hostile;
            selected.Light.transform.position=point;
            selected.Light.color=hostile?s_hostile:s_player;
        }

        private void DarkLamps(bool clear)
        {
            foreach(var pulse in _pulses)
            {
                if(pulse==null || !pulse.Light) continue;
                pulse.Light.enabled=false;
                if(clear)pulse.Left=0f;
            }
        }

        private void OnDestroy()
        {
            RestoreRoom();
            if(_director)
            {
                _director.FieldSound-=Hear;
                _director.GuardWeaponSound-=GuardSound;
            }
            if(_weapon!=null)_weapon.ShotFired-=PlayerShot;
            if(_volumeProfile)
            {
                foreach(var component in _volumeProfile.components) if(component)Destroy(component);
                Destroy(_volumeProfile);
            }
        }
    }
}

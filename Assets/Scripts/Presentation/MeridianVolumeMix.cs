
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace Overtime
{
    internal enum MeridianLook { Security, RecordsAnnex, Executor, Registrar, DeadAir }

    // One room-grade system. Actual editable Unity profiles bind to ordered
    // Volumes, and URP evaluates one blended stack on the existing final camera.
    // The highest-priority instance contributes only transient temporal values.
    internal sealed class MeridianVolumeMix : IDisposable
    {
        private static readonly string[] Assets=
        {
            "Post Processing/01 SECURITY Post Process",
            "Post Processing/02 RECORDS ANNEX Post Process",
            "Post Processing/EX-01 EXECUTOR Post Process",
            "Post Processing/REGISTRAR Post Process",
            "DeadAir/DEAD AIR Post Process"
        };
        private readonly float[] _blend=new float[Assets.Length];
        private readonly ColorAdjustments[] _color=new ColorAdjustments[Assets.Length];
        private readonly WhiteBalance[] _temperature=new WhiteBalance[Assets.Length];
        private readonly Bloom[] _bloom=new Bloom[Assets.Length];
        private readonly Volume[] _grade=new Volume[Assets.Length];
        private readonly Volume _transient;
        private readonly VolumeProfile _transientProfile;
        private readonly ColorAdjustments _timeColor;
        private readonly WhiteBalance _timeTemperature;
        private readonly Bloom _timeBloom;
        private readonly GameObject _root;

        internal static MeridianVolumeMix Create(Transform owner,Volume production,SectorRoute route)
        {
            var profiles=new VolumeProfile[Assets.Length];
            for(int i=0;i<profiles.Length;i++)
            {
                profiles[i]=Resources.Load<VolumeProfile>(Assets[i]);
                if(!profiles[i] || !profiles[i].TryGet<ColorAdjustments>(out _) ||
                    !profiles[i].TryGet<WhiteBalance>(out _) || !profiles[i].TryGet<Bloom>(out _))return null;
            }
            return new MeridianVolumeMix(owner,production,profiles,Deck(route));
        }

        private MeridianVolumeMix(Transform owner,Volume anchor,VolumeProfile[] profiles,MeridianLook initial)
        {
            _root=new GameObject("MERIDIAN / shift and arena profiles");
            _root.transform.SetParent(owner,false);
            _root.layer=anchor.gameObject.layer;
            for(int i=0;i<profiles.Length;i++)
            {
                var asset=profiles[i];
                asset.TryGet(out _color[i]);asset.TryGet(out _temperature[i]);asset.TryGet(out _bloom[i]);
                _grade[i]=Add(asset.name,anchor.priority+1f+i,asset);
            }
            _transientProfile=ScriptableObject.CreateInstance<VolumeProfile>();
            _transientProfile.name="MERIDIAN / temporal-only color offsets";
            _timeColor=_transientProfile.Add<ColorAdjustments>();
            _timeTemperature=_transientProfile.Add<WhiteBalance>();
            _timeBloom=_transientProfile.Add<Bloom>();
            _transient=Add(_transientProfile.name,anchor.priority+1f+profiles.Length,_transientProfile);
            _transient.weight=1f;
            _blend[(int)initial]=1f;
            Submit();
        }

        private Volume Add(string label,float priority,VolumeProfile asset)
        {
            var node=new GameObject(label);
            node.SetActive(false);
            node.transform.SetParent(_root.transform,false);
            node.layer=_root.layer;
            var volume=node.AddComponent<Volume>();
            volume.sharedProfile=asset;
            volume.isGlobal=true;
            volume.priority=priority;
            volume.weight=0f;
            node.SetActive(true);
            return volume;
        }

        internal static MeridianLook Deck(SectorRoute route)=>route && route.Generated && route.ActiveRoom &&
            route.CurrentNode.Deck==2?MeridianLook.RecordsAnnex:MeridianLook.Security;

        internal static (MeridianLook, float) Destination(SectorRoute route)
        {
            var deck=Deck(route);
            if(!route || route.Finished || !route.ActiveRoom)return (deck,0f);
            var room=route.Current;
            if(room.State!=EncounterState.Active)return (deck,0f);
            if(room.DeadAir is { } air && air.OwnsArenaLook && !air.FinishingArenaLook)
            {
                float weight=air.InBridge?.76f:air.Phase==DeadAirPhase.Reprise?1f:
                    air.Phase==DeadAirPhase.Blackout?.83f:.94f;
                return (MeridianLook.DeadAir,weight);
            }
            if(room.Boss is { } ex && ex.isActiveAndEnabled && ex.Health.Alive && !ex.VictoryReady)
                return (MeridianLook.Executor,1f);
            if(room.Registrar is { } reg && reg.isActiveAndEnabled && reg.Health.Alive && !reg.VictoryReady)
                return (MeridianLook.Registrar,1f);
            return (deck,0f);
        }

        internal static void Advance(float[] blend,MeridianLook deck,MeridianLook boss,float amount,float step)
        {
            // About 0.75 seconds to reach 95%. Interrupted entries keep blending
            // from the visible mix, including on a low-frame-rate transition.
            float gain=1f-Mathf.Exp(-Mathf.Clamp(step,0f,.085f)*4f);
            float sum=0;
            for(int i=0;i<blend.Length;i++)
            {
                float target=(i==(int)deck?1f-amount:0f)+(i==(int)boss?amount:0f);
                blend[i]=Mathf.Lerp(blend[i],target,gain);
                if(blend[i]<.0001f)blend[i]=0f;
                sum+=blend[i];
            }
            if(sum>.0001f) for(int i=0;i<blend.Length;i++)blend[i]/=sum;
        }

        internal static float OrderedWeight(float accumulated,float absolute)=>
            absolute<=0f?0f:Mathf.Clamp01(absolute/(accumulated+absolute));

        private void Submit()
        {
            float below=0f;
            for(int i=0;i<_grade.Length;i++)
            {
                _grade[i].weight=OrderedWeight(below,_blend[i]);
                below+=_blend[i];
            }
        }

        internal void Step(SectorRoute route,float step,float slow,float reverse,bool reduced,
            float sourceContrast,float sourceSaturation,float sourceTemperature,float sourceTint,float sourceBloom)
        {
            var (boss,weight)=Destination(route);
            if(step>0f)Advance(_blend,Deck(route),boss,weight,step);
            Submit();

            float contrast=sourceContrast,saturation=sourceSaturation,temperature=sourceTemperature,
                tint=sourceTint,bloom=sourceBloom;
            for(int i=0;i<_grade.Length;i++)
            {
                float q=_grade[i].weight;
                if(q<=0f)continue;
                // Read authored overrides live: making an Inspector edit or disabling
                // a parameter still affects stock and temporally animated variants.
                var c=_color[i];var w=_temperature[i];var b=_bloom[i];
                if(c.active && c.contrast.overrideState)contrast=Mathf.Lerp(contrast,c.contrast.value,q);
                if(c.active && c.saturation.overrideState)saturation=Mathf.Lerp(saturation,c.saturation.value,q);
                if(w.active && w.temperature.overrideState)temperature=Mathf.Lerp(temperature,w.temperature.value,q);
                if(w.active && w.tint.overrideState)tint=Mathf.Lerp(tint,w.tint.value,q);
                if(b.active && b.intensity.overrideState)bloom=Mathf.Lerp(bloom,b.intensity.value,q);
            }
            bool altering=slow>.0005f || reverse>.0005f;
            _timeColor.contrast.overrideState=_timeColor.saturation.overrideState=altering;
            _timeTemperature.temperature.overrideState=_timeTemperature.tint.overrideState=altering;
            _timeBloom.intensity.overrideState=reduced || slow>.0005f;
            if(altering)
            {
                _timeColor.contrast.value=contrast+slow*2f-reverse*4f;
                _timeColor.saturation.value=saturation-reverse*15f-slow*5f;
                _timeTemperature.temperature.value=temperature-slow*6f+reverse*6f;
                _timeTemperature.tint.value=tint+reverse*5f;
            }
            if(_timeBloom.intensity.overrideState)
                _timeBloom.intensity.value=(bloom+slow*.025f)*(reduced?.81f:1f);
        }

        internal void SetVisible(bool visible){if(_root)_root.SetActive(visible);}
        public void Dispose()
        {
            SetVisible(false);
            if(_root)Object.Destroy(_root);
            if(_transientProfile)
            {
                foreach(var c in _transientProfile.components) if(c)Object.Destroy(c);
                Object.Destroy(_transientProfile);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;

namespace Overtime
{
    // A combat drop owns its original reward; only its presentation follows world time.
    internal sealed partial class EncounterLoot
    {
        private int _dropSequence;
        private AudioMixerGroup _dropBus;
        private const float DropDuration = .58f;

        private static Vector3 ArcPoint(Vector3 from, Vector3 to, Vector3 lift, float t) =>
            Vector3.LerpUnclamped(from,to,t) + lift * (4f*t*(1f-t));

        private static bool ClearArc(Vector3 from, Vector3 to, Vector3 lift)
        {
            const float radius = .28f;
            if (Physics.CheckSphere(from,radius,1,QueryTriggerInteraction.Ignore)) return false;
            var last = from;
            for (int i=1;i<=10;i++)
            {
                var next = ArcPoint(from,to,lift,i*.1f);
                var delta = next-last;
                if (Physics.SphereCast(last,radius,delta.normalized,out _,delta.magnitude,1,QueryTriggerInteraction.Ignore))
                    return false;
                last=next;
            }
            return true;
        }

        private void EmitDrop(Supply item, Vector3 from, Vector3 safePoint, Vector3 up, bool fixedPad=false)
        {
            up=up.normalized;
            var axis=Vector3.ProjectOnPlane(Mathf.Abs(up.y)<.8f ? Vector3.up : Vector3.forward,up).normalized;
            if (item.FlightId==0) item.FlightId=++_dropSequence;
            var seq=item.FlightId;
            var landing=safePoint;
            Vector3 start=from, lift=default;
            bool found=false;
            // Keep the certified pickup socket when requested; vary the take-off instead.
            _room.TryGetComponent<DepartmentRoom>(out var room);
            for (int i=0;i<8;i++)
            {
                var side=Quaternion.AngleAxis(seq*137.508f+i*47f,up)*axis*(i<4 ? 1.24f : .65f);
                if (fixedPad) start=i==0 && (from-safePoint).sqrMagnitude>.36f ? from : safePoint-side;
                else if (TryRewardSocket(safePoint+side,up,from,false,out var pad)) landing=pad;
                else continue;
                if (!fixedPad && room!=null && !room.ContainsFootprint(landing)) continue;
                var hump=up*(.85f+.28f*Mathf.Max(0f,Vector3.Dot(start-landing,up)));
                if (!ClearArc(start,landing,hump)) continue;
                lift=hump; found=true; break;
            }
            if (!found)
            {
                // In a narrow recess a straight pop is preferable to throwing a reward through a wall.
                start=landing=safePoint;
                if (!fixedPad && !Physics.Raycast(start,-up,1.3f,1,QueryTriggerInteraction.Ignore))
                {
                    if (TryRewardSocket(_room.Entry.position+_room.Entry.forward*2f,up,from,false,out var rescue))
                        start=landing=rescue;
                }
                var small=up*.34f;
                if (ClearArc(start,landing,small)) lift=small;
            }

            var model=item.Model;
            model.SetPositionAndRotation(start,Quaternion.FromToRotation(Vector3.up,up));
            item.From=start; item.To=landing; item.Lift=lift;
            item.SpawnTime=_director.WorldTimeline.Position;
            item.LastTime=item.SpawnTime;
            StartDropEffects(item);
        }

        private void StartDropEffects(Supply item)
        {
            var model=item.Model;
            if (item.Streak==null)
            {
                var trail=item.Streak=model.gameObject.AddComponent<TrailRenderer>();
                trail.sharedMaterial=_emitter;
                _colorBlock.SetColor(s_color,item.Coin ? new Color(1.7f,1.42f,.17f) :
                    item.Chrono ? new Color(.15f,2.1f,3.8f) : new Color(.25f,2.9f,.85f));
                trail.SetPropertyBlock(_colorBlock);
                trail.shadowCastingMode=ShadowCastingMode.Off; trail.receiveShadows=false;
                trail.time=.19f; trail.minVertexDistance=.026f; trail.startWidth=.105f; trail.endWidth=0f;
                trail.numCapVertices=3;
                var audio=model.gameObject.AddComponent<AudioSource>();
                audio.playOnAwake=false; audio.spatialBlend=.85f; audio.dopplerLevel=0f;
                audio.minDistance=2.8f; audio.maxDistance=27f; audio.rolloffMode=AudioRolloffMode.Linear;
                audio.clip=Resources.Load<AudioClip>(item.Coin ? "Meridian Audio/CreditPickup" : "Meridian Audio/Pickup");
                audio.pitch=item.Coin ? 1.30f : item.Chrono ? 1.10f : .84f;
                audio.volume=.5f;
                if (_dropBus==null)
                {
                    var groups=Resources.Load<AudioMixer>("Meridian SFX")?.FindMatchingGroups("Environment");
                    if (groups!=null && groups.Length>0) _dropBus=groups[0];
                }
                audio.outputAudioMixerGroup=_dropBus;
                if (audio.clip!=null) _director.SoundTransport.Play(audio, false);
            }
            item.Streak.emitting=true;
            item.Streak.Clear();
        }

        private void PresentDrop(Supply item)
        {
            if (item.Streak==null) return;
            if (item.Ejection!=null) { item.Streak.emitting=!item.Ejection.Settled; return; }
            var clock=_director.WorldTimeline;
            var now=clock.Position;
            // A service checkpoint can rebase the world clock; the pickup is still owned.
            if (now < item.LastTime && clock.Direction==TemporalDirection.Forward)
                item.SpawnTime=now-DropDuration;
            item.LastTime=now;
            var t=Mathf.Clamp01((float)(now-item.SpawnTime)/DropDuration);
            item.Model.position=ArcPoint(item.From,item.To,item.Lift,t);
            item.Streak.emitting=t<1f && clock.Direction==TemporalDirection.Forward;
            if (clock.Direction==TemporalDirection.Reverse && item.Streak.positionCount>0) item.Streak.Clear();
        }
    }
}

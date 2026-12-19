
#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirChevronPaintPlayTests
    {
        [Test]
        public void ActualWarningAndActiveMeshesFaceMovingSupportOnFloorWallAndCeiling()
        {
            var room=new GameObject("Highway witness / offset & tilted");
            room.transform.SetPositionAndRotation(new Vector3(13.2f,9.1f,-34f),Quaternion.Euler(12,64,31));
            var center=room.transform.position;
            var look=new DeadAirClubLook(room.transform);
            try
            {
                var host=room.GetComponentInChildren<MeshFilter>(true);
                foreach(var gravity in new[]{-room.transform.up,room.transform.right,room.transform.up})
                foreach(var kind in new[]{DeadAirThreat.NeedleSweep,DeadAirThreat.AmpGate,DeadAirThreat.DropCells})
                {
                    var phase=kind==DeadAirThreat.NeedleSweep?DeadAirPhase.Carrier:
                        kind==DeadAirThreat.AmpGate?DeadAirPhase.Blackout:DeadAirPhase.Reprise;
                    var view=room.transform.forward;
                    var map=DeadAirHighway.Make(gravity,view,room.transform.right,18.128f,phase,false,1,3,
                        center+new Vector3(-4,1,9),center+new Vector3(4,0,9));
                    var f=new DeadAirThreatFrame{Kind=kind,Club=map,Age=.18f,Origin=center+view*13f};
                    var edge=DeadAirHighway.LongEdge(map);
                    float poles=DeadAirHighway.PoleEdge(map)-.005f;
                    var p=kind==DeadAirThreat.DropCells
                        ?new Vector2(-edge+2*edge/DeadAirHighway.Cells*11.5f-.31f,-poles+1.75f+2*4.13f)
                        :new Vector2(-edge+(kind==DeadAirThreat.AmpGate?.38f:0f)+14*4.2f+.29f,
                            (kind==DeadAirThreat.AmpGate && map.GateHand<0?DeadAirHighway.SafeHalf:-poles)+1.10f+2*3.8f);
                    var stamp=map.Unit(p.x,p.y);
                    foreach(var offset in new[]{-1f,1f})
                    {
                        var here=map.Unit(p.x+offset*11.4f,p.y+offset*3.15f);
                        // Vary the eye position independently; only the right-hand
                        // position is the actual simulated gameplay support.
                        foreach(bool warning in new[]{true,false})
                        {
                            var eye=center+here*17f+room.transform.right*.85f;
                            var physical=center+here*map.Radius;
                            look.Show(f,warning,.65f,center,19f,eye,physical,f.Origin,3,true);
                            var w=FindGlyphDirection(host,center,stamp);
                            var target=Vector3.ProjectOnPlane(here,stamp).normalized;
                            Assert.That(Vector3.Dot(w,target),Is.GreaterThan(.985f),$"{kind} warning={warning} side={offset}");
                            Assert.That(f.Club.Zero,Is.EqualTo(map.Zero));
                            Assert.That(f.Club.Pole,Is.EqualTo(map.Pole));
                        }
                    }
                }
            }
            finally{look.Dispose();Object.DestroyImmediate(room);}
        }

        private static Vector3 FindGlyphDirection(MeshFilter host,Vector3 center,Vector3 stamp)
        {
            // Recover the apex and two tails from real submitted stroke quads,
            // not a call to the helper being tested. The contiguous wing apex is
            // algebraically unchanged even when their thickness faces the camera.
            var v=host.sharedMesh.vertices;
            var tx=host.transform;
            float best=.99996f;
            Vector3 result=default;
            for(int i=0;i+7<v.Length;i+=4)
            {
                var left=(v[i]+v[i+3])*.5f;
                var tip=(v[i+1]+v[i+2])*.5f;
                var tipB=(v[i+4]+v[i+7])*.5f;
                var right=(v[i+5]+v[i+6])*.5f;
                if((tip-tipB).sqrMagnitude>.000001f)continue;
                var a=left-tip;var b=right-tip;
                if(a.magnitude<.22f || b.magnitude<.22f || a.magnitude>1.3f || b.magnitude>1.3f)continue;
                if(Mathf.Abs(Vector3.Dot(a.normalized,b.normalized))>.92f)continue;
                var baseCentre=.5f*(left+right);
                var glyphCentre=(tx.TransformPoint(.5f*(tip+baseCentre))-center).normalized;
                var close=Vector3.Dot(glyphCentre,stamp);
                if(close<best)continue;
                best=close;
                result=Vector3.ProjectOnPlane(tx.TransformDirection(tip-baseCentre),stamp).normalized;
            }
            Assert.That(result.sqrMagnitude,Is.GreaterThan(.99f),"No two contiguous readable wings near the original anchored stamp.");
            return result;
        }
    }
}
#endif


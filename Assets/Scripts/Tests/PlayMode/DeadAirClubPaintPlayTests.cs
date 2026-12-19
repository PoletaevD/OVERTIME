using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    internal sealed class DeadAirClubPaintPlayTests
    {
        // This is an independent geometric witness: ray/triangle contact with the
        // actual submitted tell mesh, not a second call into Unit()/Footprint().
        private static bool Marked(Mesh mesh,Transform host,Vector3 center,Vector3 unit,float opacity)
        {
            var vertices=mesh.vertices;var ids=mesh.triangles;var colors=mesh.colors;
            var ray=new Ray(center,unit);
            for(int i=0;i<ids.Length;i+=3)
            {
                var id=ids[i];if(Mathf.Abs(colors[id].a-opacity)>.012f)continue;
                var a=host.TransformPoint(vertices[id]);var ab=host.TransformPoint(vertices[ids[i+1]])-a;
                var ac=host.TransformPoint(vertices[ids[i+2]])-a;var cross=Vector3.Cross(ray.direction,ac);
                var det=Vector3.Dot(ab,cross);if(Mathf.Abs(det)<1e-6f)continue;
                var p=ray.origin-a;float x=Vector3.Dot(p,cross)/det;if(x<0||x>1)continue;
                var q=Vector3.Cross(p,ab);float y=Vector3.Dot(ray.direction,q)/det;if(y<0||x+y>1)continue;
                var d=Vector3.Dot(ac,q)/det;if(d>18 && d<19.05f)return true;
            }
            return false;
        }
        [Test]
        public void GateCompassUsesTheLiveProjectingPodNotAnOnscreenDJOrCutSource()
        {
            var go=new GameObject("World lens witness", typeof(Camera));
            try{
                var cam=go.GetComponent<Camera>();cam.fieldOfView=60;cam.aspect=1.3f;
                var dj=Vector3.forward*12f;var center=Vector3.zero;
                var map=DeadAirClubScore.Make(DeadAirThreat.AmpGate,Vector3.down,Vector3.forward,Vector3.up,Vector3.right,18.12f,0,3,
                    new Vector3(-11,0,8),new Vector3(1,0,11));
                var f=new DeadAirThreatFrame{Kind=DeadAirThreat.AmpGate,Club=map};
                var unsafeSupport=map.Unit(0,map.Lane(0))*map.Radius;
                Assert.That(DeadAirClubCompass.Bearing(cam,dj,center,unsafeSupport,f,3,out var viewport),Is.EqualTo(0));
                Assert.That(viewport.x,Is.LessThan(.05f));
                Assert.That(DeadAirClubCompass.Bearing(cam,dj,center,unsafeSupport,f,2,out _),Is.EqualTo(-1),"No bearing for destroyed pod.");
                var centerGap=map.Unit(0,map.GateShift)*map.Radius;
                Assert.That(DeadAirClubCompass.Bearing(cam,dj,center,centerGap,f,3,out _),Is.EqualTo(0));
                Assert.That(DeadAirClubCompass.Bearing(cam,dj,center,centerGap,f,0,out _),Is.EqualTo(-1));
            }finally{Object.DestroyImmediate(go);}
        }

        [UnityTest]
        public IEnumerator ForecastGeometryContainsDamageAndLeavesDarkExitOnFloorWallCeiling()
        {
            var go=new GameObject("Rotated room rendering witness");
            go.transform.SetPositionAndRotation(new Vector3(20,4,-80),Quaternion.Euler(25,70,15));
            var look=new DeadAirClubLook(go.transform);
            try
            {
                Assert.That(Resources.Load<Shader>("DeadAir/DA_ClubScore").isSupported,Is.True);
                var draw=go.GetComponentInChildren<MeshFilter>(true);
                foreach(var pole in new[]{Vector3.down,Vector3.right,Vector3.up})
                foreach(var kind in new[]{DeadAirThreat.NeedleSweep,DeadAirThreat.AmpGate,DeadAirThreat.DropCells})
                {
                    var center=go.transform.position;var target=new Vector3(.3f,.5f,.77f).normalized;
                    var m=DeadAirClubScore.Make(kind,pole,target,-pole,go.transform.right,18.13f,1,3,center+new Vector3(-4,1,9),center+new Vector3(4,0,9));
                    var f=new DeadAirThreatFrame{Kind=kind,Club=m,Age=.16f};
                    look.Show(f,true,.67f,center,19f,center+pole*17,center+pole*m.Radius,center+target*12,3);
                    var y=kind==DeadAirThreat.AmpGate?m.Lane(0):0f;
                    var inside=m.Unit(.43f,y+.16f);
                    var outside=m.Unit(.43f,kind==DeadAirThreat.AmpGate?m.GateShift:(kind==DeadAirThreat.DropCells?DeadAirClubScore.CellY:DeadAirClubScore.NeedleHalf)+.72f);
                    var opacity=kind==DeadAirThreat.AmpGate?.09f:kind==DeadAirThreat.NeedleSweep?.105f:.12f;
                    Assert.That(Marked(draw.sharedMesh,draw.transform,center,inside,opacity),Is.True,kind+" missing tell at support");
                    Assert.That(Marked(draw.sharedMesh,draw.transform,center,outside,opacity),Is.False,kind+" paints the escape");
                    f.Age=DeadAirClubScore.End(f);
                    Assert.That(DeadAirClubScore.Touches(f,0,inside*m.Radius,3,out _),Is.True);
                    Assert.That(DeadAirClubScore.Touches(f,0,outside*m.Radius,3,out _),Is.False);
                    if(kind==DeadAirThreat.AmpGate){
                        look.Show(f,true,.67f,center,19f,center+pole*17,center+pole*m.Radius,center+target*12,2);
                        Assert.That(Marked(draw.sharedMesh,draw.transform,center,inside,opacity),Is.False);
                    }
                }
                Assert.That(go.GetComponentsInChildren<Collider>(true),Is.Empty);
                Assert.That(go.GetComponentsInChildren<Light>(true),Is.Empty);
            }
            finally{look.Dispose();Object.Destroy(go);}
            yield return null;
        }
    }
}

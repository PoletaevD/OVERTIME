using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    // Tests instantiated production rooms at a non-identity placement and route APIs.
    // Analytic connectivity alone cannot detect a sealed threshold, a missing floor, an
    // old prefab collider still active in a cut-out or a machine isolated in its wing.
    public sealed class DepartmentPhysicalPlayTests
    {
        [UnityTest]
        public IEnumerator ModularKitsFitPhysicalAperturesAndTraversablePlans()=>CheckRooms(true);

        [UnityTest]
        public IEnumerator StructuralPreviewHasRealFloorAndOpenThresholds()=>CheckRooms(false);

        private IEnumerator CheckRooms(bool requireVisualKit)
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route=Object.FindAnyObjectByType<SectorRoute>();
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            if(requireVisualKit)
            {
                Assert.That(DepartmentKit.Ready,Is.True,"The 78 production module resources must all import.");
                Assert.That(DepartmentKit.TryEnvelope(DepartmentFamily.Workfloor,RoomKitPiece.WallA,out var socket));
                Assert.That(socket.min.z,Is.EqualTo(-.15f).Within(.009f),"Rear backing must go behind the wall socket, not hide its interior detailing.");
                Assert.That(socket.max.z,Is.EqualTo(.08f).Within(.009f));
            }
            var names=new[]{"cargo","tactical","inspection-maze","power","junction","transit"};
            for(int f=0;f<6;f++)
            {
                var def=route.DebugLibrary.Single(x=>x.Id==names[f]);
                var n=new RouteNode(77+f,4,def,0,RoomReward.AmmunitionCache,1+f/3);
                n.Interior=new DepartmentRecipe((DepartmentFamily)f,RoomRandom.Mix(82741,f,604));
                var room=Object.Instantiate(def.Prefab,new Vector3(150+100*f,12,80),Quaternion.Euler(0,90,0));
                try
                {
                    MeridianHall.Fit(room,n,82741,director,f<3?-1f:.73f);
                    room.Encounter.Gate.SetOpen(true,true);room.SetArrivalSeal(false);
                    Physics.SyncTransforms();yield return null;
                    var d=room.GetComponent<DepartmentRoom>();var p=n.Interior.Plan;var basis=room.transform;
                    Assert.That(d,Is.Not.Null);
                    if(requireVisualKit)
                    {
                        var kit=room.GetComponentInChildren<MeridianOfficeInterior>();
                        Assert.That(kit,Is.Not.Null);
                        Assert.That(kit.Modules("FloorTile"),Is.GreaterThanOrEqualTo(p.CoreCount));
                        Assert.That(kit.Modules("WindowBay"),Is.GreaterThan(0));
                        Assert.That(kit.Modules("CeilingTile"),Is.GreaterThanOrEqualTo(p.CoreCount));
                        Assert.That(kit.Placements,Is.GreaterThan(p.CoreCount*2));
                        // SubmitRenderRequest can differ from the actual presented Game View. A
                        // transient graphics command is not acceptable: real, bounded, materialized
                        // Renderers must exist in the scene and follow staging transforms.
                        var chunks=kit.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Office finish ")).ToArray();
                        Assert.That(chunks.Length,Is.InRange(4,90));
                        Assert.That(chunks.All(r=>r.enabled && r.gameObject.activeInHierarchy && r.sharedMaterial!=null
                            && r.sharedMaterial.shader.isSupported && r.GetComponent<MeshFilter>().sharedMesh.vertexCount>0));
                        Assert.That(chunks.All(r=>r.bounds.size.sqrMagnitude>1f));
                        var move=new Vector3(2f,-1f,3f);var old=basis.position;
                        var before=chunks[0].bounds.center;
                        basis.position=old+move;
                        Assert.That((chunks[0].bounds.center-before-move).magnitude,Is.LessThan(.015f));
                        basis.position=old;Physics.SyncTransforms();
                    }
                    Assert.That(basis.InverseTransformPoint(room.Exit.position).z,Is.EqualTo(p.Length).Within(.002));
                    var doorPos=basis.InverseTransformPoint(room.Encounter.Gate.transform.position);
                    Assert.That(doorPos.z, Is.EqualTo(p.Length).Within(1.0));
                    var exitZone=room.Encounter.ExitZone;
                    var actualCrossing=basis.InverseTransformPoint(exitZone.transform.TransformPoint(exitZone.center));
                    Assert.That(actualCrossing.z,Is.InRange(p.Length+.7f,p.Length+6.5f),"Exit trigger stayed behind in the old prefab");
                    Assert.That(Mathf.Abs(actualCrossing.x),Is.LessThan(1.1f));
                    Assert.That(room.HasEntered(basis.TransformPoint(new Vector3(0,1.1f,4.2f))),Is.True);
                    // Capsule sweep out through both opened thresholds.
                    foreach(var z in new[]{.72f,p.Length-.72f})
                    {
                        var dir=z<2?-basis.forward:basis.forward;var q=basis.TransformPoint(new Vector3(0,0,z));
                        Assert.That(Physics.CapsuleCast(q+basis.up*.50f,q+basis.up*1.52f,.36f,dir,1.5f,1,QueryTriggerInteraction.Ignore),Is.False,"Blocked doorway "+f+" z="+z);
                    }
                    var enter=p.Entrance;var exit=p.Exit;var visited=new HashSet<int>{enter};
                    var queue=new Queue<int>();queue.Enqueue(enter);
                    while(queue.Count>0)
                    {
                        var c=queue.Dequeue();var point=basis.TransformPoint(new Vector3(p.X(c),0,p.Z(c)));
                        Assert.That(Physics.Raycast(point+basis.up*.7f,-basis.up,out var hit,1,1,QueryTriggerInteraction.Ignore),Is.True);
                        Assert.That(Vector3.Dot(point-hit.point,basis.up),Is.EqualTo(0f).Within(.025f));
                        for(int k=0;k<4;k++)
                        {
                            int next=p.Neighbor(c,k);
                            if(!p.IsOpen(c,next)||visited.Contains(next)||p.Occupied.Contains(next)||d.MachineSeats.Contains(next))continue;
                            if(Physics.CapsuleCast(point+basis.up*.42f,point+basis.up*1.57f,.34f,basis.TransformDirection(DepartmentRoom.Direction(k)),4,1,QueryTriggerInteraction.Ignore))continue;
                            visited.Add(next);queue.Enqueue(next);
                        }
                    }
                    Assert.That(visited,Does.Contain(exit),"No real standing route to exit for "+p.Shape);
                    foreach(var s in d.AlternateSockets)
                    {
                        var q=basis.InverseTransformPoint(s);Assert.That(visited,Does.Contain(p.At(q.x,q.z)),"No standing route to enemy socket");
                    }
                    foreach(var t in room.AmmoSockets)
                    {
                        var q=basis.InverseTransformPoint(t.position);Assert.That(visited,Does.Contain(p.At(q.x,q.z)),"Loot outside walkable space");
                    }
                    var actual=room.ArenaBounds(new Pose(basis.position,basis.rotation));
                    var pred=n.Interior.Bounds(new Pose(basis.position,basis.rotation));
                    Assert.That((actual.size-pred.size).magnitude,Is.LessThan(.25f));
                }
                finally{Object.Destroy(room.gameObject);}
                yield return null;
            }
        }
    }
}

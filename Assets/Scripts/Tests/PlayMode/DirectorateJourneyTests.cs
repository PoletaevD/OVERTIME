using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DirectorateJourneyTests
    {
        [UnityTest]
        public IEnumerator LoungeIsAnOpenConcourseNotCheckpointCover()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var template = route.DebugLibrary.Single(def=>def.Id=="checkpoint");
            var lobby = template.CampaignRoom("orientation","Orientation Lobby","Rest",true);
            var room = Object.Instantiate(lobby.Prefab,Vector3.right*150f,Quaternion.identity);
            try
            {
                MeridianHall.Fit(room,new RouteNode(1,1,lobby,0,RoomReward.None),225,director);
                Assert.That(room.transform.Find("Arena Fixtures").gameObject.activeSelf,Is.False);
                var hall=FindHall(room, lobby);
                var boxes=hall.GetComponentsInChildren<BoxCollider>();
                Assert.That(boxes.Count(c=>c.name=="Concourse / bench"),Is.EqualTo(3));
                Assert.That(boxes.Count(c=>c.name=="Concourse / clock plinth"),Is.EqualTo(1));
                foreach(var c in boxes)
                    Assert.That(Mathf.Abs(c.transform.localPosition.x)-c.size.x*.5f,Is.GreaterThan(.94f));
                Assert.That(room.GetComponent<MeridianHall>().InvertedPaths,Is.Zero);
                Assert.That(room.transform.Find("Architecture/Room Deck").GetComponent<Collider>().enabled,Is.True);
            }
            finally
            {
                Object.Destroy(room.gameObject);
                Object.Destroy(lobby);
            }
        }

        [UnityTest]
        public IEnumerator BothFloorsReceiveSeededCeilingRoutesWithAFreeLowerLane()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            director.ControlledPlayer.enabled = false;
            var library = route.DebugLibrary;
            var security = library.Single(def=>def.Id=="checkpoint");
            var annex = library.Single(def=>def.Id=="junction").CampaignRoom("annex-relay","Recall Relay","Route",false);
            try
            {
                foreach (var def in new[] {security,annex})
                {
                    var names = new HashSet<string>();
                    for (int seed=0;seed<12;seed++)
                    {
                        var room=Object.Instantiate(def.Prefab, Vector3.right*150f,Quaternion.Euler(0,90,0));
                        try
                        {
                            MeridianHall.Fit(room,new RouteNode(6,5,def,0,RoomReward.None,def==security?1:2),seed,director);
                            var hall=room.GetComponent<MeridianHall>();
                            var body=FindHall(room, def);
                            var batch=body.Find("Architectural shell").GetComponent<MeshRenderer>();
                            Assert.That(batch.sharedMaterial.shader.isSupported,Is.True);
                            var block=new MaterialPropertyBlock();
                            batch.GetPropertyBlock(block);
                            Assert.That(block.GetFloat("_Directorate"), Is.EqualTo(1f));
                            Assert.That(batch.sharedMaterial.GetTexture("_Aggregate"),Is.Not.Null);
                            var pieces=body.GetComponentsInChildren<BoxCollider>().Where(c=>c.name.StartsWith("Directorate /")).ToArray();
                            Assert.That(pieces.Length, Is.EqualTo(hall.InvertedPaths));
                            foreach (var c in pieces)
                            {
                                names.Add(c.name);
                                var box=new Bounds(c.transform.localPosition,c.size);
                                Assert.That(box.min.y,Is.GreaterThan(2.4f));
                                Assert.That(box.min.z,Is.GreaterThanOrEqualTo(4.79f));
                                Assert.That(box.max.z,Is.LessThan(room.transform.InverseTransformPoint(room.Exit.position).z-3.49f));
                                foreach (var marker in room.Markers)
                                    Assert.That(box.Intersects(new Bounds(room.transform.InverseTransformPoint(marker.Point.position),
                                        new Vector3(1.5f,2f,1.5f))),Is.False);
                            }
                        }
                        finally { Object.Destroy(room.gameObject); }
                        yield return null;
                    }
                    Assert.That(names.Count,Is.GreaterThanOrEqualTo(2),def.Id);
                }
            }
            finally { Object.Destroy(annex); }
        }

        [UnityTest]
        public IEnumerator MovingCarriagesAreSingleBatchesLockedToAuthoredColliders()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var library = route.DebugLibrary;
            var annex = library.Single(def => def.Id == "transit").CampaignRoom("annex-cold", "Cold Storage", "Route", false);
            var tested = 0;
            try
            {
                foreach (var def in library.Where(d => d.Id is "cargo" or "processing" or "junction" or "transit" or "lockdown" or "containment").Concat(new[] { annex }))
                {
                    var room = Object.Instantiate(def.Prefab, Vector3.right * 150f, Quaternion.Euler(0, 90, 0));
                    try
                    {
                        var movers = room.WorldActors.OfType<ArenaMechanism>().ToArray();
                        var obstacles = movers.SelectMany(m => m.GetComponentsInChildren<Collider>(true)).ToArray();
                        MeridianHall.Fit(room, new RouteNode(6, 5, def, 0, RoomReward.None, def == annex ? 2 : 1), 225, director);
                        var material = FindHall(room, def).Find("Architectural shell").GetComponent<MeshRenderer>().sharedMaterial;
                        CollectionAssert.AreEqual(obstacles, movers.SelectMany(m => m.GetComponentsInChildren<Collider>(true)).ToArray());
                        foreach (var mover in movers)
                        {
                            var fixture = mover.transform.Find("Armoured Moving Housing").GetComponent<BoxCollider>();
                            var skin = mover.transform.Find("MERIDIAN carriage").GetComponent<MeshRenderer>();
                            Assert.That(skin.sharedMaterial, Is.SameAs(material));
                            Assert.That(skin.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0), Is.LessThan(8400u));
                            Assert.That(fixture.enabled && !fixture.isTrigger, Is.True);
                            Assert.That(mover.transform.Find("Motion Warning Strip").GetComponent<MeshRenderer>().enabled, Is.False);
                            Assert.That(fixture.GetComponent<MeshRenderer>().shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly));
                            mover.Bind(director, room.Encounter);
                            mover.Initialize(2);
                            mover.Capture(0);
                            var start = skin.bounds.center;
                            mover.transform.localPosition += new Vector3(.7f, 1.2f, .4f);
                            Physics.SyncTransforms();
                            Assert.That(Vector3.Distance(start, skin.bounds.center), Is.GreaterThan(1f));
                            Assert.That(Vector3.Distance(fixture.bounds.center, skin.bounds.center), Is.LessThan(.001f));
                            Assert.That(Vector3.Distance(fixture.bounds.size, skin.bounds.size), Is.LessThan(.06f));
                            mover.Restore(0);
                            Assert.That(Vector3.Distance(start, skin.bounds.center), Is.LessThan(.001f));
                            tested++;
                        }
                    }
                    finally { Object.Destroy(room.gameObject); }
                    yield return null;
                }
                Assert.That(tested, Is.EqualTo(10), "Eight Security housings plus the two Cold Storage cars");
            }
            finally { Object.Destroy(annex); }
        }

        // The slash is part of the node's name, not a Unity hierarchy separator.
        private static Transform FindHall(RoomRuntime room, RoomDefinition definition) =>
            room.transform.Cast<Transform>().Single(child => child.name == "MERIDIAN / " + definition.Id.ToUpperInvariant());
    }
}

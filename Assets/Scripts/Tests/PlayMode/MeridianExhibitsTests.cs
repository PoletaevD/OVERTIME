using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class MeridianExhibitsTests
    {
        [TestCase(-1)]
        [TestCase(1)]
        public void RaysMustCrossTheSelectedWindowFromTheSameRoom(int side)
        {
            var room = new Vector4(9.4f, 8.25f, 24f, .5f);
            var gate = new Vector4(side * 9.4f, .71f, 7.08f, 12f);
            var face = new Vector3(side * 11.38f, 3.51f, 12f);
            Assert.That(MeridianExhibitGallery.Visible(new Vector3(0, 1.72f, 12), face, room, gate, 2.12f), Is.True);
            Assert.That(MeridianExhibitGallery.Visible(new Vector3(side * 8.9f, 3.5f, 18), face, room, gate, 2.12f), Is.False);
            Assert.That(MeridianExhibitGallery.Visible(new Vector3(side * 10.2f, 1.72f, 12), face, room, gate, 2.12f), Is.False);
            Assert.That(MeridianExhibitGallery.Visible(new Vector3(0, 1.72f, 0), face, room, gate, 2.12f), Is.False);

            var close = new Vector3(side * 9.05f, 8.1f, 12f);
            Assert.That(MeridianExhibitGallery.Visible(close, face, room, gate, 2.12f), Is.False);
            close.y = .23f;
            Assert.That(MeridianExhibitGallery.Visible(close, face, room, gate, 2.12f), Is.False);
            close.y = 1.25f;
            Assert.That(MeridianExhibitGallery.Visible(close, face, room, gate, 2.12f), Is.True);
        }

        [Test]
        public void ExhibitPlacementFitsADepthBufferAndRejectsTooSmallApertures()
        {
            Assert.That(MeridianHall.ObjectPlacement(9.4f, 7.4f, 24f, -1, 12, 2.21f, 6.36f, out var transform),
                Is.True);
            var pos = transform.Position;
            var size = Vector3.Scale(new Vector3(1.59f, 2.52f, 1.9f), transform.Scale);
            Assert.That(-pos.x - size.x, Is.GreaterThanOrEqualTo(9.8f));
            Assert.That(-pos.x + size.x, Is.LessThanOrEqualTo(13f));
            Assert.That(pos.y - size.y, Is.GreaterThanOrEqualTo(.95f - 1e-5f));
            Assert.That(pos.y + size.y, Is.LessThanOrEqualTo(6.18f));
            Assert.That(pos.z - size.z, Is.GreaterThanOrEqualTo(.7f));
            Assert.That(pos.z + size.z, Is.LessThanOrEqualTo(23.3f));
            Assert.That(MeridianHall.ObjectPlacement(9.4f, 7.4f, 24f, 1, 12, .52f, 6.36f, out _), Is.False);
            Assert.That(MeridianHall.ObjectPlacement(9.4f, 7.4f, 24f, 1, .83f, 2.2f, 6.36f, out _), Is.False);
        }

        [UnityTest]
        public IEnumerator ARealGalleryUsesSharedArtBehindItsMagneticWallsAtAnyOrientation()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            Assert.That(MeridianExhibitLibrary.Finish(), Is.Not.Null);
            var tracked = new[] { "atrium", "surveillance-center", "containment" };
            var label = new[] { "Epoch Anchor", "Record Stack", "Pause Register" };
            for (var i = 0; i < tracked.Length; i++)
            {
                var def = route.DebugLibrary.Single(entry => entry.Id == tracked[i]);
                var room = Object.Instantiate(def.Prefab, new Vector3(120, 30, -22), Quaternion.Euler(0, 64 + i * 36, 0));
                try
                {
                    var node = new RouteNode(113, 5, def, 0, RoomReward.None);
                    MeridianHall.Fit(room, node, 9347, director);
                    var gallery = room.GetComponentInChildren<MeridianExhibitGallery>();
                    Assert.That(gallery, Is.Not.Null, tracked[i]);
                    var displays = gallery.transform.Cast<Transform>().Where(t => t.name.StartsWith("Exhibit / ")).ToArray();
                    Assert.That(displays.Length, Is.InRange(1, 2));
                    var obj = displays.Single(t => t.name == "Exhibit / " + label[i]);
                    Assert.That(obj.GetComponentsInChildren<Collider>(true), Is.Empty);
                    Assert.That(obj.GetComponentsInChildren<Light>(true), Is.Empty);

                    var meshes = obj.GetComponentsInChildren<MeshRenderer>();
                    Assert.That(meshes.All(m => m.shadowCastingMode == ShadowCastingMode.Off && !m.receiveShadows), Is.True);
                    Assert.That(meshes[0].GetComponent<MeshFilter>().sharedMesh, Is.SameAs(MeridianExhibitLibrary.Read(label[i])[0].Mesh));
                    var block = new MaterialPropertyBlock();
                    meshes[0].GetPropertyBlock(block);
                    var actual = block.GetMatrix("_ExhibitRoomFromWorld");
                    Assert.That(actual.MultiplyPoint3x4(room.transform.position).sqrMagnitude, Is.LessThan(1e-6f));
                    var portal = block.GetVector("_ExhibitPortal");
                    var bounds = block.GetVector("_ExhibitRoomBox");
                    var half = block.GetVector("_ExhibitExposure").x;
                    Assert.That(Mathf.Abs(obj.localPosition.x) - bounds.x, Is.EqualTo(1.97f).Within(.002f));
                    Assert.That(MeridianExhibitGallery.Visible(new Vector3(0, 2f, portal.w), obj.localPosition, bounds, portal, half), Is.True);

                    if (i == 2)
                    {
                        var digit = obj.Find("Register right digit").GetComponent<MeshFilter>().sharedMesh;
                        Assert.That(digit, Is.SameAs(MeridianExhibitLibrary.Digit(5)));
                    }
                }
                finally
                {
                    Object.Destroy(room.gameObject);
                }
                yield return null;
            }
        }
    }
}

using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class WallCrawlerNavigationTests
    {
        private static readonly Vector3 s_origin = new(1010f, 505f, 1020f);
        private readonly List<GameObject> _objects = new();

        [TearDown]
        public void RemoveGeometry()
        {
            foreach (var item in _objects)
            {
                Object.DestroyImmediate(item);
            }
            _objects.Clear();
        }

        [Test]
        public void RunsFromFloorAlongWallOntoCeiling()
        {
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(10f, 1f, 12f));
            Box(new Vector3(0f, 5.5f, 0f), new Vector3(10f, 1f, 12f));
            Box(new Vector3(4.5f, 2.5f, 0f), new Vector3(1f, 5f, 12f));
            var body = Create().transform;
            body.position = s_origin + new Vector3(2f, WallCrawlerNavigation.Clearance, 0f);
            var target = s_origin + new Vector3(2f, 4.12f, 3f);
            var sawWall = false;
            Drive(body, Vector3.up, target, Vector3.down, up => sawWall |= Vector3.Dot(up, Vector3.left) > 0.94f);

            Assert.That(sawWall, Is.True);
            Assert.That(Vector3.Dot(body.up, Vector3.down), Is.GreaterThan(0.94f));
            Assert.That(Vector3.Distance(body.position, target), Is.LessThan(0.95f));
        }

        [Test]
        public void WrapsAroundOutsideLipOntoVerticalFace()
        {
            Box(new Vector3(0f, -1.5f, 0f), new Vector3(5f, 3f, 6f));
            var body = Create().transform;
            body.position = s_origin + new Vector3(1.7f, WallCrawlerNavigation.Clearance, 0f);
            var target = s_origin + new Vector3(3.34f, -1.5f, 0f);
            Drive(body, Vector3.up, target, Vector3.right);

            Assert.That(Vector3.Dot(body.up, Vector3.right), Is.GreaterThan(0.94f));
            Assert.That(Vector3.Distance(body.position, target), Is.LessThan(0.95f));
        }

        [Test]
        public void FindsRoutePastObstacleWithoutLineOfSight()
        {
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(14f, 1f, 12f));
            Box(new Vector3(0f, 2.1f, 0f), new Vector3(4f, 4.2f, 1.4f));
            var body = Create().transform;
            body.position = s_origin + new Vector3(0f, WallCrawlerNavigation.Clearance, -4f);
            var target = s_origin + new Vector3(0f, 0.89f, 4f);
            Physics.SyncTransforms();
            Assert.That(Physics.Linecast(body.position, target, 1, QueryTriggerInteraction.Ignore), Is.True);
            Drive(body, Vector3.up, target, Vector3.up);

            Assert.That(Vector3.Distance(body.position, target), Is.LessThan(0.95f));
        }

        private static void Drive(Transform body, Vector3 up, Vector3 target, Vector3 targetUp, System.Action<Vector3> record = null)
        {
            Physics.SyncTransforms();
            body.rotation = Quaternion.LookRotation(Vector3.forward, up);
            var navigation = new WallCrawlerNavigation();
            navigation.Reset();
            for (var index = 0; index < 600; index++)
            {
                navigation.Advance(body, ref up, target, targetUp, 3.8f, 620f, 0.02f, 1);
                record?.Invoke(up);
            }
        }

        private GameObject Create()
        {
            var item = new GameObject("WallCrawler test");
            _objects.Add(item);
            return item;
        }

        private void Box(Vector3 center, Vector3 size)
        {
            var box = Create();
            box.transform.position = s_origin + center;
            box.AddComponent<BoxCollider>().size = size;
        }
    }
}


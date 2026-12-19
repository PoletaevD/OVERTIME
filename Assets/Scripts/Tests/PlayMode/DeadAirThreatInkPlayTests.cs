using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    internal sealed class DeadAirThreatInkPlayTests
    {
        private static Transform ChildNamed(Transform parent, string literal)
        {
            // GameObject names may contain '/'; Transform.Find treats it as a separator.
            foreach (Transform child in parent)
                if (child.name == literal) return child;
            Assert.Fail("Did not find our literal child: " + literal);
            return null;
        }

        [UnityTest]
        public IEnumerator LiveShaderProducesIndependentBatchesAndNoUnsafeObjects()
        {
            var room = new GameObject("Hazard ink transient test");
            var shader = Resources.Load<Shader>("DeadAir/DA_HazardInk");
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.isSupported, Is.True);
            DeadAirThreatInk tester = null;
            try
            {
                tester = new DeadAirThreatInk(room.transform);
                var frame = new DeadAirThreatFrame { Kind = DeadAirThreat.Sector, Pole = Vector3.up, Gap = Vector3.right,
                    Radius = 18.128f, Target = Vector3.forward * 18.128f };
                Assert.That(tester.Warn(frame, Vector3.zero, 19f, .64f), Is.True);
                Assert.That(tester.Show(default, Vector3.zero, 19f, Vector3.forward * 16.9f), Is.False);
                Assert.That(tester.ForecastVisible, Is.True, "Absent active attack cannot clear current forecast");
                var hint = ChildNamed(room.transform, "Hazard ink / prefire").GetComponent<MeshFilter>().sharedMesh;
                Assert.That(hint.vertexCount, Is.InRange(500, 5300));
                frame.Age = .37f;
                Assert.That(tester.Show(frame, Vector3.zero, 19f, Vector3.forward * 16.9f), Is.True);
                var actual = ChildNamed(room.transform, "Hazard ink / front").GetComponent<MeshFilter>().sharedMesh;
                Assert.That(actual, Is.Not.SameAs(hint));
                Assert.That(actual.vertexCount, Is.InRange(500, 5300));
                var large = actual.vertexCount;
                var echo = new DeadAirThreatFrame { Kind = DeadAirThreat.Echo, Echo = Vector3.right,
                    Radius = 18.128f, Age = DeadAirCounterplay.EchoStrike + .12f };
                // Sector fill and Echo residue have different counts and use the exact same mesh.
                Assert.That(tester.Show(echo, Vector3.zero, 19f, Vector3.forward * 16.9f), Is.True);
                Assert.That(tester.ActiveVisible, Is.True);
                Assert.That(tester.ForecastVisible, Is.True, "Shrinking the front must not disable prefire");
                Assert.That(ChildNamed(room.transform, "Hazard ink / front").GetComponent<MeshFilter>().sharedMesh,
                    Is.SameAs(actual));
                Assert.That(actual.vertexCount, Is.InRange(12, large / 2));
                Assert.That(actual.GetIndexCount(0), Is.EqualTo((uint)actual.vertexCount));
                foreach (var index in actual.GetIndices(0))
                    Assert.That(index, Is.LessThan(actual.vertexCount));
                Assert.That(tester.Show(frame, Vector3.zero, 19f, Vector3.forward * 16.9f), Is.True);
                Assert.That(actual.vertexCount, Is.EqualTo(large), "Same front can grow again without stale geometry");
                Assert.That(hint.vertexCount, Is.GreaterThan(500));
                tester.HideWarning();
                Assert.That(tester.ForecastVisible, Is.False);
                Assert.That(tester.ActiveVisible, Is.True);
                Assert.That(room.GetComponentsInChildren<Collider>(true), Is.Empty);
                Assert.That(room.GetComponentsInChildren<Light>(true), Is.Empty);
                Assert.That(room.GetComponentsInChildren<MeshRenderer>(true).Length, Is.EqualTo(2));
            }
            finally
            {
                tester?.Dispose();
                Object.Destroy(room);
            }
            yield return null;
        }
    }
}


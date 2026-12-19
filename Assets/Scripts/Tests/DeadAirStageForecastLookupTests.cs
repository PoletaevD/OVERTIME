using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirStageForecastLookupTests
    {
        [Test]
        public void WarnOnlyDimsStageEvenWhenTheInstrumentNameContainsLiteralSlash()
        {
            var room = new GameObject("Forecast lookup test");
            try
            {
                var stage = room.AddComponent<DeadAirArena>();
                var instruments = new GameObject("DEAD AIR / Firing instruments");
                instruments.transform.SetParent(room.transform, false);
                var mesh = new GameObject("Forecast shell 1", typeof(LineRenderer));
                mesh.transform.SetParent(instruments.transform, false);
                var forecast = mesh.GetComponent<LineRenderer>();
                var detect = typeof(DeadAirArena).GetMethod("CurrentAttackSharesTheStage",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(detect, Is.Not.Null);
                bool ReadState() => (bool)detect.Invoke(stage, null);

                // Directly exercise the actual production hook, with no attack in flight.
                forecast.enabled = false;
                Assert.That(ReadState(), Is.False);
                forecast.enabled = true;
                Assert.That(ReadState(), Is.True);
                instruments.SetActive(false);
                Assert.That(ReadState(), Is.False);
                instruments.SetActive(true);
                Assert.That(ReadState(), Is.True);
                forecast.enabled = false;
                Assert.That(ReadState(), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(room);
            }
        }
    }
}

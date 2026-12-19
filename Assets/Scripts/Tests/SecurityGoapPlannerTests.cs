#if UNITY_INCLUDE_TESTS
using NUnit.Framework;

namespace Overtime.Tests
{
    internal sealed class SecurityGoapPlannerTests
    {
        [TestCase(true, true, 3f, 4f, SecurityIntent.Fire)]
        [TestCase(false, true, 3f, 4f, SecurityIntent.Reload)]
        [TestCase(true, false, 1f, 2f, SecurityIntent.FloorLine)]
        [TestCase(true, false, 4f, 1.7f, SecurityIntent.SurfaceLine)]
        [TestCase(true, false, float.PositiveInfinity, 2f, SecurityIntent.SurfaceLine)]
        [TestCase(true, false, 1f, float.PositiveInfinity, SecurityIntent.FloorLine)]
        [TestCase(true, false, float.PositiveInfinity, float.PositiveInfinity, SecurityIntent.None)]
        public void ChoosesFirstExecutableActionInTheEngagementPlan(bool loaded, bool lineHere,
            float floorCost, float surfaceCost, SecurityIntent expected)
        {
            using var planner = new SecurityGoapPlanner();
            Assert.That(planner.Resolve(loaded, lineHere, .55f, floorCost, surfaceCost), Is.EqualTo(expected));
        }

        [Test]
        public void ReusingPlannerDoesNotLeakPreviousAgentsRouteOrMagazine()
        {
            using var planner = new SecurityGoapPlanner();
            Assert.That(planner.Resolve(true, false, .6f, 4f, 2f), Is.EqualTo(SecurityIntent.SurfaceLine));
            Assert.That(planner.Resolve(false, true, .6f, float.PositiveInfinity, float.PositiveInfinity),
                Is.EqualTo(SecurityIntent.Reload));
            Assert.That(planner.Resolve(true, false, .6f, float.PositiveInfinity, float.PositiveInfinity),
                Is.EqualTo(SecurityIntent.None));
        }
    }
}
#endif

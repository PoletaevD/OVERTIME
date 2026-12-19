using NUnit.Framework;
using UnityEngine;
using static Overtime.MeridianRegistrar;

namespace Overtime.Tests
{
    public sealed class RegistrarRulesTests
    {
        [Test]
        public void SeededOpeningAlternatesAndLowerHealthAddsAuditWithoutRepeating()
        {
            for (int seed=0; seed<6; seed++)
            {
                Assert.That(SelectPattern(0,seed,1f), Is.Not.EqualTo(Pattern.Audit));
                Assert.That(SelectPattern(0,seed,1f), Is.Not.EqualTo(SelectPattern(1,seed,1f)));
                var seen=new System.Collections.Generic.HashSet<Pattern>();
                for(int cycle=0;cycle<3;cycle++) seen.Add(SelectPattern(cycle,seed,.6f));
                Assert.That(seen.Count,Is.EqualTo(3));
            }
        }

        [Test]
        public void IndexSpareLaneAndGravityOfferRealAlternatives()
        {
            const float ceiling=9;
            const float reach=.45f;
            Assert.That(Exposed(Pattern.Index,new Vector3(2,.8f,0),reach,2,ceiling),Is.True);
            Assert.That(Exposed(Pattern.Index,new Vector3(4,.8f,0),reach,2,ceiling),Is.False);
            Assert.That(Exposed(Pattern.Index,new Vector3(2,8,0),reach,2,ceiling),Is.False);
        }

        [Test]
        public void DivideMarksBothSurfacesWithASafeMiddleAndAuditHasASafeGap()
        {
            const float ceiling=9;
            const float reach=.45f;
            Assert.That(Exposed(Pattern.Divide,new Vector3(4,.8f,2),reach,2,ceiling),Is.True);
            Assert.That(Exposed(Pattern.Divide,new Vector3(4,8.3f,2),reach,2,ceiling),Is.True);
            Assert.That(Exposed(Pattern.Divide,new Vector3(4,3,2),reach,2,ceiling),Is.False);
            Assert.That(Exposed(Pattern.Divide,new Vector3(4,8.3f,-2),reach,2,ceiling),Is.False);
            Assert.That(Exposed(Pattern.Audit,new Vector3(2,.8f,7),reach,2,ceiling),Is.False);
            Assert.That(Exposed(Pattern.Audit,new Vector3(4,.8f,7),reach,2,ceiling),Is.True);
        }
    }
}

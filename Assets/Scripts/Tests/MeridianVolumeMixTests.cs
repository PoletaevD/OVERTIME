
using NUnit.Framework;
using UnityEngine;
using System.Collections;
using System.Linq;

namespace Overtime.Tests
{
    public sealed class MeridianVolumeMixTests
    {
        [Test]
        public void ActualVolumeOrderConservesCrossfadeAndRetargetsWithoutOneFrameChanges()
        {
            var blend=new[] { 1f,0f,0f,0f,0f };
            var authored=new[] { .26f,.26f,.315f,.315f,.42f };
            float prev=.26f;
            for(int frame=0;frame<205;frame++)
            {
                var deck=frame<8?MeridianLook.Security:MeridianLook.RecordsAnnex;
                var boss=frame<8?MeridianLook.Executor:frame<39?MeridianLook.DeadAir:frame<42?MeridianLook.Registrar:deck;
                float amount=frame<42?.91f:0f;
                bool pause=frame is >=20 and <31;
                MeridianVolumeMix.Advance(blend,deck,boss,amount,pause?0f:1f/60f);
                float below=0f,expected=0f,stack=.05f;
                for(int i=0;i<blend.Length;i++)
                {
                    stack=Mathf.Lerp(stack,authored[i],MeridianVolumeMix.OrderedWeight(below,blend[i]));
                    below+=blend[i];
                    expected+=blend[i]*authored[i];
                }
                Assert.That(below,Is.EqualTo(1f).Within(.00001f));
                Assert.That(stack,Is.EqualTo(expected).Within(.00001f));
                if(pause)Assert.That(stack,Is.EqualTo(prev).Within(.00001f));
                else Assert.That(Mathf.Abs(stack-prev),Is.LessThan(.019f),"No change of target can snap/blend twice.");
                prev=stack;
            }
            Assert.That(blend[1],Is.EqualTo(1f).Within(.0002f));
            Assert.That(prev,Is.EqualTo(.26f).Within(.0002f));
        }

        [TestCase("Post Processing/01 SECURITY Post Process",.16f,.26f,1.35f,.37f)]
        [TestCase("Post Processing/02 RECORDS ANNEX Post Process",.11f,.26f,1.35f,.37f)]
        [TestCase("Post Processing/EX-01 EXECUTOR Post Process",.21f,.315f,1.35f,.37f)]
        [TestCase("Post Processing/REGISTRAR Post Process",.16f,.315f,1.35f,.37f)]
        [TestCase("DeadAir/DEAD AIR Post Process",.11f,.42f,1.16f,.41f)]
        public void RealEditableResourcesHaveExactAuthoredBaseline(string asset,float ev,float strength,float threshold,float scatter)
        {
            var f=Resources.Load(asset);
            Assert.That(f,Is.Not.Null);
            Assert.That(f.GetType().FullName,Is.EqualTo("UnityEngine.Rendering.VolumeProfile"));
            var parts=((IEnumerable)f.GetType().GetField("components").GetValue(f)).Cast<object>().ToArray();
            Assert.That(parts.Select(p=>p.GetType().Name),Is.EquivalentTo(new[]{"Bloom","ColorAdjustments","WhiteBalance","LiftGammaGain"}));
            var b=parts.Single(p=>p.GetType().Name=="Bloom");
            var c=parts.Single(p=>p.GetType().Name=="ColorAdjustments");
            float Value(object o,string label)
            {
                var field=o.GetType().GetField(label).GetValue(o);
                return (float)field.GetType().GetProperty("value").GetValue(field);
            }
            Assert.That(Value(b,"intensity"),Is.EqualTo(strength));
            Assert.That(Value(b,"threshold"),Is.EqualTo(threshold));Assert.That(Value(b,"scatter"),Is.EqualTo(scatter));
            Assert.That(Value(b,"clamp"),Is.EqualTo(8f));
            Assert.That(Value(c,"postExposure"),Is.EqualTo(ev));
#if UNITY_EDITOR
            var path="Assets/Resources/"+asset+".asset";
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<Object>(path),Is.SameAs(f));
#endif
        }
    }
}

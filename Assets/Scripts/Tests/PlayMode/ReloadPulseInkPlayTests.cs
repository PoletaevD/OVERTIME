#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class ReloadPulseInkPlayTests
    {
        [TestCase(false)] [TestCase(true)]
        public void IndependentCommitEventsKeepTheirPaletteRadiusAndDisappearOnRewind(bool reduced)
        {
            var room=new GameObject("Reload QA / rotated observer");
            try
            {
                var ink=ReloadPulseInk.Create(room.transform);
                Vector3 c=new(3f,4f,-7f),up=Vector3.right;
                var eye=c+up*.62f;
                ink.Trigger(new ReloadPulseCue(ReloadPulseKind.Detonation,c,up,3.40f),14d);
                ink.Show(14.20d,eye,reduced);
                var mesh=ink.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh.colors.All(a=>a.r>a.b),Is.True);
                ink.Trigger(new ReloadPulseCue(ReloadPulseKind.Kickback,c,up,3.65f),14d);
                ink.Show(14.23d,eye,reduced);
                Assert.That(mesh.colors.Any(a=>a.r>a.b),Is.True);
                Assert.That(mesh.colors.Any(a=>a.b>a.r),Is.True);
                Assert.That(mesh.vertexCount,Is.LessThanOrEqualTo(ReloadPulseInk.MaximumVertices));
                Assert.That(mesh.vertices.All(v=>Vector3.ProjectOnPlane(v-c,up).magnitude<3.66f),Is.True);
                ink.Show(13.9d,eye,reduced);
                Assert.That(ink.GetComponent<MeshRenderer>().enabled,Is.False);
            }
            finally{Object.DestroyImmediate(room);}
        }
    }
}
#endif

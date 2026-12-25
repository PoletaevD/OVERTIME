using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    // One rigid overlay on the authored transfer collider hull. Moving doors, reward signs and
    // branch-selection triggers remain the only actionable geometry.
    internal sealed class MeridianCrossing : MonoBehaviour
    {
        private Material _material;

        internal void Build(RectTransform[] boards, bool annex)
        {
            if(MeridianOfficeInterior.Transfer(transform,boards.Length,annex))return;
            var shader = Resources.Load<Shader>("Meridian Structure");
            if (shader == null || !shader.isSupported) return;
            _material = new Material(shader) { name = "MERIDIAN / Changeover" };
            _material.SetVector("_Extent",new Vector4(13.4f,3.6f,16f,-.21f));
            _material.SetFloat("_DeckProfile", annex ? 2f : 1f);
            var tracer = annex ? Plum : Cyan;
            var shell = new MeridianMesh();
            shell.Shell(new Vector3(0,1.79f,6.736f),new Vector3(4.783f,3.52f,.108f),.044f,Iron);
            shell.Shell(new Vector3(0,1.85f,6.655f),new Vector3(4.35f,2.38f,.085f),.031f,Ivory);
            shell.Box(new Vector3(0,1.85f,6.599f),new Vector3(.033f,2.13f,.043f),Zinc);
            shell.Box(new Vector3(0,3.23f,6.65f),new Vector3(3.87f,.081f,.07f),Cyan,Surface.Luminous,1.51f);
            shell.Panel(new Vector3(0,.01f,3.4f),Vector3.right*4.8f,Vector3.forward*6.79f,Iron,Surface.Deck);
            for (var i = 0; i < 2; i++)
            {
                var sign=i==0?-1f:1f;
                shell.Box(new Vector3(sign*2.35f,1.8f,1.00f),new Vector3(.089f,3.53f,1.96f),Zinc);
                shell.Box(new Vector3(sign*2.26f,1.84f,1.81f),new Vector3(.145f,3.47f,.20f),Graphite);
                shell.Box(new Vector3(sign*2.18f,1.84f,1.81f),new Vector3(.035f,3.23f,.077f),Pearl,Surface.Luminous,1.33f);
                shell.Box(new Vector3(sign*.97f,3.54f,3.4f),new Vector3(.27f,.071f,6.38f),Pearl,Surface.Luminous,1.35f);
                if (i >= boards.Length) continue;
                Mount(shell, boards[i], tracer);
                // Removable cassettes line the two plain walls on the way to the turn.
                // Each face is a 55 mm skin on the existing collider hull.
                Cassettes(shell, new Vector3(sign * 2.43f, 0f, 2f), new Vector3(sign * 13.35f, 0f, 2f), Vector3.forward, 5, tracer);
                Cassettes(shell, new Vector3(sign * 2.43f, 0f, 6.8f), new Vector3(sign * 8.57f, 0f, 6.8f), -Vector3.forward, 3, tracer);
                // The two waymarks refer to physical turns. They never promise a reward not on the door.
                for (var j=0; j<2; j++)
                {
                    var p=new Vector3(sign*(.71f+j*.67f),1.85f,6.563f);
                    for (var e=-1; e<=1; e+=2)
                        shell.Beam(p+new Vector3(-sign*.20f,e*.53f,0),p+Vector3.right*sign*.24f,.05f,.135f,Graphite);
                }
                shell.Panel(new Vector3(sign*7.9f,.01f,4.4f),Vector3.right*11f,Vector3.forward*4.8f,Iron,Surface.Deck);
                shell.Panel(new Vector3(sign*11f,.01f,11.4f),Vector3.right*4.8f,Vector3.forward*9.2f,Iron,Surface.Deck);
                shell.Box(new Vector3(sign*7.9f,3.535f,4.4f),new Vector3(10.82f,.12f,2.72f),Graphite);
                shell.Box(new Vector3(sign*11f,3.535f,11.4f),new Vector3(2.72f,.12f,9.12f),Graphite);
                for (var j=0; j<8; j++)
                {
                    var x=sign*(3.28f+j*1.29f);
                    var z=6.94f+j*1.14f;
                    var value = j % 4 == 0 ? tracer : Pearl;
                    shell.Panel(new Vector3(x,.026f,4.4f),Vector3.right*.46f,Vector3.forward*.09f,value,Surface.Luminous,1.13f);
                    shell.Panel(new Vector3(sign*11f,.026f,z),Vector3.right*.09f,Vector3.forward*.54f,value,Surface.Luminous,1.13f);
                }

                // Recessed edge lights keep the matte sign clear of the old bright crossbars.
                for (var side = -1; side <= 1; side += 2)
                {
                    shell.Box(new Vector3(sign * 8.16f, 3.465f, 4.4f + side * 1.05f), new Vector3(8.65f,.033f,.095f), Pearl, Surface.Luminous, .92f);
                    shell.Box(new Vector3(sign * 11f + side * 1.05f, 3.465f, 11.18f), new Vector3(.095f,.033f,8.29f), Pearl, Surface.Luminous, .92f);
                }
                for (var j=0; j<7; j++)
                {
                    var z=3f+j*1.99f;
                    var center=new Vector3(sign*13.321f,1.78f,z);
                    shell.Shell(center,new Vector3(.123f,3.46f,1.95f),.06f,j%4==0?Zinc:Iron);
                    shell.Box(center+new Vector3(-sign*.078f,-.54f,0),new Vector3(.025f,.38f,1.95f),Ink);
                    shell.Box(center+new Vector3(-sign*.086f,-.54f,0),new Vector3(.019f,.046f,1.62f),tracer,Surface.Luminous,.96f);
                }
                for (var e=-1;e<=1;e+=2)
                {
                    shell.Panel(new Vector3(sign*5.61f,.021f,4.4f+e*.54f),Vector3.right*10.34f,Vector3.forward*.062f,Ivory);
                    shell.Panel(new Vector3(sign*11f+e*.54f,.021f,10f),Vector3.right*.062f,Vector3.forward*10.83f,Ivory);
                    shell.Beam(new Vector3(sign*.59f,.024f,4.4f+e*.31f),new Vector3(sign*.94f,.024f,4.4f),.121f,.013f,Cyan,Surface.Luminous,1.14f);
                }
            }
            shell.Bake(transform,"Transfer / wayfinding",_material);
        }

        private static void Mount(MeridianMesh shell, RectTransform board, Color32 tracer)
        {
            var face = board.localPosition;
            var rotation = board.localRotation;
            var inward = rotation * Vector3.forward;
            var axis = rotation * Vector3.right;
            var width = board.sizeDelta.x * board.localScale.x;
            var height = board.sizeDelta.y * board.localScale.y;
            shell.Shell(face + inward * .078f, new Vector3(width + .17f, height + .16f, .14f), .045f, Iron, .021f, rotation);
            shell.Box(face + inward * .031f, new Vector3(width + .076f, height + .072f, .034f), Alloy, rotation: rotation);
            shell.Box(face + inward * .010f, new Vector3(width + .012f, height + .012f, .014f), Ink, rotation: rotation);
            for (var side = -1; side <= 1; side += 2)
            {
                var post = face + inward * .083f + axis * (side * (width * .5f - .16f)) + Vector3.up * .583f;
                shell.Box(post, new Vector3(.133f,.46f,.13f), Iron, rotation: rotation);
                var index = face + inward * .006f + axis * (side * (width * .5f - .115f)) - Vector3.up * (height * .5f + .022f);
                shell.Panel(index, axis * .125f, Vector3.up * .022f, tracer, Surface.Luminous, .95f);
            }
        }

        private static void Cassettes(MeridianMesh shell, Vector3 start, Vector3 end, Vector3 inside, int count, Color32 tracer)
        {
            var bay = (end - start) / count;
            var span = bay.magnitude;
            var rotation = Quaternion.LookRotation(-inside, Vector3.up);
            var axis = rotation * Vector3.right;
            for (var i = 0; i < count; i++)
            {
                var basePoint = start + (i + .5f) * bay;
                shell.Shell(basePoint - inside * .005f + Vector3.up * 1.79f, new Vector3(span - .055f,3.49f,.11f), .042f, Iron, .021f, rotation);
                var face = basePoint + inside * .055f;
                shell.Panel(face + Vector3.up * 2.41f, axis * (span - .27f), Vector3.up * 1.78f, (i & 1) == 0 ? Alloy : Iron);
                shell.Panel(face + Vector3.up * 1.39f, axis * (span - .13f), Vector3.up * .18f, Ink);
                shell.Panel(face + inside * .004f + Vector3.up * 1.39f - axis * (span * .30f), axis * .31f, Vector3.up * .028f, tracer, Surface.Luminous, .78f);
                shell.Panel(face + Vector3.up * .28f, axis * (span - .13f), Vector3.up * .095f, Graphite);
            }
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}

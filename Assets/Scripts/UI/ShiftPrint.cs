using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // Geometry is ink, not a rescaled typeface: corners line up with the machining on Calibre's bezel.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ShiftPrint : MaskableGraphic
    {
        internal enum Cut { Field, Wordmark, Emblem, Strip, Selection, Badge }
        internal Cut Shape;
        private VertexHelper _output;

        protected override void OnPopulateMesh(VertexHelper output)
        {
            _output = output;
            _output.Clear();
            switch (Shape)
            {
                case Cut.Field:
                    var ink = new Color32(9,12,19,255);
                    Band(0,390,ink,ink);
                    Band(390,745,ink,new Color32(9,12,19,248));
                    Band(745,928,new Color32(9,12,19,248),new Color32(9,12,19,176));
                    Band(928,1280,new Color32(9,12,19,176),new Color32(9,12,19,0));
                    break;
                case Cut.Wordmark:
                    // Eight letterforms cut on a common 17:100 rake.
                    Stroke(0, 16, 20, 66);
                    Stroke(70, 16, 20, 66);
                    Stroke(17, 0, 56, 20);
                    Stroke(17, 80, 56, 20);
                    Slant(0,16, 0,82, 20,82, 20,0);
                    Slant(70,0, 70,82, 90,82, 90,16);
                    Slant(0,80, 17,100, 25,100, 25,80);
                    Slant(66,80, 66,100, 73,100, 90,80);
                    Slant(94,100, 118,100, 143,0, 120,0);
                    Slant(134,0, 162,100, 185,100, 157,0);
                    E(191);
                    Stroke(280, 0, 21, 100);
                    Stroke(297, 81, 52, 19);
                    Stroke(297, 41, 52, 18);
                    Slant(343,41, 343,100, 366,82, 366,55);
                    Slant(316,42, 340,42, 370,0, 344,0);
                    Stroke(376, 80, 79, 20);
                    Stroke(405, 0, 22, 89);
                    Stroke(466, 0, 22, 100);
                    Stroke(503, 0, 20, 100);
                    Slant(518,100, 531,100, 559,45, 547,23);
                    Slant(548,23, 578,100, 592,100, 564,23);
                    Stroke(582, 0, 20, 100);
                    E(616);
                    break;
                case Cut.Emblem:
                    Quad(new Vector2(0,0), new Vector2(22,39), new Vector2(35,39), new Vector2(13,0), color);
                    Quad(new Vector2(24,30), new Vector2(35,39), new Vector2(58,0), new Vector2(42,0), color);
                    Quad(new Vector2(34,12), new Vector2(49,39), new Vector2(62,39), new Vector2(43,5), color);
                    Quad(new Vector2(52,30), new Vector2(62,39), new Vector2(84,0), new Vector2(69,0), color);
                    break;
                case Cut.Strip:
                    for (var i = 0; i < 50; i++)
                    {
                        var x = i * 11;
                        var h = i % 10 == 0 ? 21 : i % 5 == 0 ? 14 : 6;
                        Rect(x, 0, i % 10 == 0 ? 3f : 1.6f, h, i == 30 ? ProtocolInk.Power : color);
                    }
                    break;
                case Cut.Badge:
                    var width = rectTransform.rect.width;
                    var height = rectTransform.rect.height;
                    const float nick = 15f;
                    Quad(new Vector2(0,0),new Vector2(0,height),new Vector2(width-nick,height),new Vector2(width-nick,0),color);
                    Quad(new Vector2(width-nick,0),new Vector2(width-nick,height),new Vector2(width,height),new Vector2(width,nick),color);
                    break;
                case Cut.Selection:
                    // Split minute hand: one physical detail moves between lines of type.
                    Quad(new Vector2(1,17), new Vector2(10,50), new Vector2(19,50), new Vector2(10,17), color);
                    Quad(new Vector2(16,17), new Vector2(25,50), new Vector2(31,50), new Vector2(22,17), color);
                    break;
            }
            _output = null;
        }

        private void E(float x)
        {
            Stroke(x, 0, 20, 100);
            Stroke(x+17, 81, 59, 19);
            Stroke(x+17, 41, 48, 18);
            Stroke(x+17, 0, 59, 19);
        }

        private void Stroke(float x, float y, float w, float h) =>
            Slant(x, y, x, y+h, x+w, y+h, x+w, y);

        private void Slant(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
        {
            Vector2 Point(float x, float y) => new Vector2(x+y*.17f, y);
            Quad(Point(ax,ay),Point(bx,by),Point(cx,cy),Point(dx,dy),color);
        }

        private void Rect(float x, float y, float w, float h, Color32 tint) =>
            Quad(new Vector2(x,y),new Vector2(x,y+h),new Vector2(x+w,y+h),new Vector2(x+w,y),tint);

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            var start = _output.currentVertCount;
            _output.AddVert(a,tint,Vector2.zero);
            _output.AddVert(b,tint,Vector2.zero);
            _output.AddVert(c,tint,Vector2.zero);
            _output.AddVert(d,tint,Vector2.zero);
            _output.AddTriangle(start,start+1,start+2);
            _output.AddTriangle(start,start+2,start+3);
        }

        private void Band(float left, float right, Color32 from, Color32 to)
        {
            var start = _output.currentVertCount;
            _output.AddVert(new Vector2(left,0),from,Vector2.zero);
            _output.AddVert(new Vector2(left,1080),from,Vector2.zero);
            _output.AddVert(new Vector2(right,1080),to,Vector2.zero);
            _output.AddVert(new Vector2(right,0),to,Vector2.zero);
            _output.AddTriangle(start,start+1,start+2);
            _output.AddTriangle(start,start+2,start+3);
        }
    }
}

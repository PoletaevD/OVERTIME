using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // The two tracks occupy opposite sides of the sight or opposite ends of the rail.
    // Thirty-two segments per arc; edge transparency keeps fine strokes readable at 720p.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ShiftArc : MaskableGraphic
    {
        private VertexHelper _mesh;
        private float _left, _right, _vital, _charge;
        private Color32 _ink;
        private bool _edge;
        private int _mode;
        private static readonly Color32 s_shadow = new(6,13,18,204);
        private static readonly Color32 s_paper = new(255,248,232,255);
        private static readonly Color32 s_cyan = new(102,243,244,255);

        internal void Show(bool edge, float personal, float world, float hp, float energy, TemporalMode mode)
        {
            if (_edge == edge && _mode == (int)mode && _left == personal && _right == world && _vital == hp && _charge == energy) return;
            _edge=edge;
            _mode=(int)mode;
            _left=personal;
            _right=world;
            _vital=hp;
            _charge=energy;
            _ink=TemporalEffects.ModeColor(mode);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            _mesh=vh;
            _mesh.Clear();
            Color32 left=_mode is 1 or 3 ? _ink : s_paper;
            Color32 right=_mode is 1 or 2 or 4 ? _ink : s_cyan;
            if (_edge)
            {
                Rail(-133,-25,129,_left,left);
                Rail(4,-25,129,_right,right);
            }
            else
            {
                Scale(-1,_left,left);
                Scale(1,_right,right);

            }
            _mesh=null;
        }

        private void Scale(int side,float amount, Color32 ink)
        {
            var start= side<0 ? 222f : -42f;
            var end=start+side*84f;
            Arc(58,start,end,6.3f,s_shadow);
            Arc(58,start,start+side*84f*amount,3.3f,ink);
            for(int i=0;i<=4;i++)
            {
                var a=start+side*21f*i;
                Arc(64,a-.92f,a+.92f,i==2?7:4,s_shadow);
                Arc(64,a-.61f,a+.61f,i==2?5:2,i*.25f<=amount?ink:s_shadow);
            }
        }

        private void Arc(float radius,float start,float end,float thickness,Color32 ink)
        {
            var angle=end-start;
            if(Mathf.Abs(angle)<.13f) return;
            int count=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(angle)*.31f));
            var clear=ink;
            clear.a=0;
            for(int i=0;i<=count;i++)
            {
                var a=(start+angle*i/count)*Mathf.Deg2Rad;
                Vector2 normal=new(Mathf.Cos(a),Mathf.Sin(a));
                var r=thickness*.5f;
                var index=_mesh.currentVertCount;
                _mesh.AddVert(normal*(radius-r-.9f),clear,Vector2.zero);
                _mesh.AddVert(normal*(radius-r+.3f),ink,Vector2.zero);
                _mesh.AddVert(normal*(radius+r-.3f),ink,Vector2.zero);
                _mesh.AddVert(normal*(radius+r+.9f),clear,Vector2.zero);
                if(i<=0) continue;
                for(int lane=0;lane<3;lane++)
                {
                    int p=index+lane;
                    _mesh.AddTriangle(p-4,p,p+1);
                    _mesh.AddTriangle(p-4,p+1,p-3);
                }
            }
        }

        private void Rail(float x,float y,float w,float value,Color32 ink)
        {
            Stroke(x-1.25f,y-1.5f,w+2.5f,6,s_shadow);
            Stroke(x,y,w*value,3,ink);
            for(int i=1;i<4;i++) Stroke(x+i*w*.25f,y-.5f,2,4,s_shadow);
        }

        private void Stroke(float x,float y,float w,float h,Color32 ink)
        {
            var s=_mesh.currentVertCount;
            _mesh.AddVert(new Vector2(x,y),ink,Vector2.zero);
            _mesh.AddVert(new Vector2(x,y+h),ink,Vector2.zero);
            _mesh.AddVert(new Vector2(x+w,y+h),ink,Vector2.zero);
            _mesh.AddVert(new Vector2(x+w,y),ink,Vector2.zero);
            _mesh.AddTriangle(s,s+1,s+2);
            _mesh.AddTriangle(s,s+2,s+3);
        }
    }
}

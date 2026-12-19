using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // One observer of the camera's *input*, never the resulting recoil or post FX.
    // Time-normalized turning and the same grounded gait phase as the viewmodel.
    internal struct HelmetInertia
    {
        internal Vector2 Offset { get; private set; }
        internal float Roll { get; private set; }

        internal void Step(Vector2 lookDegrees, float phase, float speed, float strafe, float aim, float dt, bool steady)
        {
            if (steady || dt <= 0f || dt > .18f)
            {
                this = default;
                return;
            }

            var yaw = Mathf.Clamp(lookDegrees.x / dt / 170f, -1f, 1f);
            var pitch = Mathf.Clamp(lookDegrees.y / dt / 130f, -1f, 1f);
            var gait = Mathf.Clamp01(speed);
            var side = Mathf.Clamp(strafe, -1f, 1f);
            var weight = Mathf.Lerp(1f, .43f, Mathf.Clamp01(aim));
            var target = new Vector2(-4.6f*yaw - 2.1f*side + 2.3f*Mathf.Sin(phase)*gait,
                -3.2f*pitch + 1.8f*Mathf.Cos(2f*phase)*gait) * weight;
            float k = 1f - Mathf.Exp(-dt * 13f);
            Offset = Vector2.Lerp(Offset, target, k);
            Roll = Mathf.Lerp(Roll, (-.44f*yaw - .24f*side)*weight, k);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ChronoReserveArc : MaskableGraphic
    {
        private float _charge = -1;
        internal float Charge => _charge;
        internal static float Ratio(float current,float maximum) => maximum > 0 ? Mathf.Clamp01(current/maximum) : 0f;
        internal static Color Ink(float fraction) => fraction < .32f
            ? Color.Lerp(new Color32(255,111,85,255), new Color32(255,195,104,255), fraction/.32f)
            : Color.Lerp(new Color32(255,195,104,255), new Color32(113,245,222,255), Mathf.InverseLerp(.32f,.65f,fraction));

        internal void Read(float current,float maximum)
        {
            float next=Ratio(current,maximum);
            if (_charge == next) return;
            _charge=next;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_charge < 0f) return;
            // Black outer keyline remains visible even against emissive scenery.
            Band(mesh,0,1,7.5f,new Color32(3,10,14,230));
            Band(mesh,0,1,4,new Color32(71,90,94,255));
            Band(mesh,0,_charge,4.3f,Ink(_charge));
            for (int i=0;i<=4;i++) Band(mesh,Mathf.Max(0,i*.25f-.0025f),Mathf.Min(1,i*.25f+.0025f),8,
                i*.25f<=_charge ? new Color32(217,243,235,255):new Color32(132,152,152,255));
        }

        private void Band(VertexHelper mesh,float start,float end,float width,Color tint)
        {
            if(end<=start) return;
            var rect=rectTransform.rect;
            float rx=rect.width*.5f-6f, ry=rect.height-9f;
            Vector2 origin= new(rect.center.x,rect.yMin+4.5f);
            int steps=Mathf.Max(1,Mathf.CeilToInt((end-start)*58f));
            for (int i=0;i<=steps;i++)
            {
                float a=Mathf.PI*(1f-Mathf.Lerp(start,end,i/(float)steps));
                float sin=Mathf.Sin(a), cos=Mathf.Cos(a);
                var pt=origin+new Vector2(rx*cos,ry*sin);
                var normal=new Vector2(ry*cos,rx*sin).normalized*width*.5f;
                int at=mesh.currentVertCount;
                mesh.AddVert(pt-normal,tint,Vector2.zero);
                mesh.AddVert(pt+normal,tint,Vector2.zero);
                if (i==0) continue;
                mesh.AddTriangle(at-2,at-1,at+1);
                mesh.AddTriangle(at-2,at+1,at);
            }
        }
    }
}

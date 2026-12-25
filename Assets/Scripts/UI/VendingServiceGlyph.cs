using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class VendingServiceGlyph : MaskableGraphic
    {
        private string _kind="";
        internal void Set(string kind,Color ink) { if(_kind==kind && color==ink)return; _kind=kind;color=ink;SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();var r=rectTransform.rect;var center=r.center;
            float size=Mathf.Min(r.width,r.height)*.5f;
            void Line(float x,float y,float a,float b,float w)
            {
                Vector2 v=center+new Vector2(x,y)*size,u=center+new Vector2(a,b)*size;
                Vector2 d=(u-v).normalized,p=new Vector2(-d.y,d.x)*(.5f*w*size);
                int i=m.currentVertCount;m.AddVert(v-p,color,Vector2.zero);m.AddVert(v+p,color,Vector2.zero);
                m.AddVert(u+p,color,Vector2.zero);m.AddVert(u-p,color,Vector2.zero);
                m.AddTriangle(i,i+1,i+2);m.AddTriangle(i+2,i+3,i);
            }
            switch(_kind)
            {
                case "Health":
                    Line(-.74f,0,.74f,0,.48f);Line(0,-.74f,0,.74f,.48f);
                    break;
                case "Chrono":
                    Line(-.65f,.73f,.65f,.73f,.16f); Line(-.65f,-.73f,.65f,-.73f,.16f);
                    Line(-.52f,.65f,.48f,-.65f,.15f);Line(.52f,.65f,-.48f,-.65f,.15f);
                    Line(-.33f,-.49f,.33f,-.49f,.18f);
                    break;
                case "Revive":
                    Line(-.8f,-.16f,-.46f,-.16f,.16f);Line(-.46f,-.16f,-.16f,.57f,.16f);
                    Line(-.16f,.57f,.12f,-.62f,.16f);Line(.12f,-.62f,.38f,.17f,.16f);Line(.38f,.17f,.8f,.17f,.16f);
                    break;
                default:
                    Line(-.65f,.37f,.55f,.37f,.18f);Line(.55f,.37f,.27f,.65f,.18f);
                    Line(.65f,-.37f,-.55f,-.37f,.18f);Line(-.55f,-.37f,-.27f,-.65f,.18f);
                    break;
            }
        }
    }
}

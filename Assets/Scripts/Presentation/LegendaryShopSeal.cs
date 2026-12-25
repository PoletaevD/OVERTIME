using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // Merch is sold through 2D offer rows, not a second preview camera. The same
    // print function is sampled in a small swatch; keep original icon/selection readable.
    internal sealed class LegendaryShopSeal : MaskableGraphic
    {
        private static readonly Material[] s_swatch = new Material[10];
        private static readonly int s_id=Shader.PropertyToID("_CoatProfile");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPool()
        {
            for(int i=0;i<s_swatch.Length;i++){if(s_swatch[i]!=null) Destroy(s_swatch[i]);s_swatch[i]=null;}
        }
        internal static void Bind(Image host, WeaponInstance item)
        {
            if(host==null) return;
            int id= item==null?-1:LegendarySkinRig.Profile(item.Signature);
            var seal=host.transform.Find("Signature finish sample");
            if(id<0 || !host.enabled){if(seal!=null && seal.gameObject.activeSelf)seal.gameObject.SetActive(false);return;}
            if(s_swatch[id]==null)
            {
                var sh=Resources.Load<Shader>("MERIDIAN Signature Swatch");
                if(sh==null || !sh.isSupported)return;
                s_swatch[id]=new Material(sh){hideFlags=HideFlags.HideAndDontSave};
                s_swatch[id].SetFloat(s_id,id);
            }
            LegendaryShopSeal g;
            if(seal==null)
            {
                var go=new GameObject("Signature finish sample",typeof(RectTransform),typeof(CanvasRenderer),typeof(LegendaryShopSeal));
                go.layer=host.gameObject.layer;
                g=go.GetComponent<LegendaryShopSeal>();g.raycastTarget=false;
                var r=g.rectTransform;r.SetParent(host.rectTransform,false);
                r.anchorMin=new Vector2(.03f,0);r.anchorMax=new Vector2(.97f,.18f);
                r.offsetMin=r.offsetMax=Vector2.zero;
            }
            else{g=seal.GetComponent<LegendaryShopSeal>();if(!seal.gameObject.activeSelf)seal.gameObject.SetActive(true);}
            if(g.material!=s_swatch[id])g.material=s_swatch[id];
        }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();var r=GetPixelAdjustedRect();Color32 c=color;
            v.AddVert(new Vector3(r.xMin,r.yMin),c,new Vector2(0,0));
            v.AddVert(new Vector3(r.xMin,r.yMax),c,new Vector2(0,1));
            v.AddVert(new Vector3(r.xMax,r.yMax),c,new Vector2(1,1));
            v.AddVert(new Vector3(r.xMax,r.yMin),c,new Vector2(1,0));
            v.AddTriangle(0,1,2);v.AddTriangle(2,3,0);
        }
    }
}

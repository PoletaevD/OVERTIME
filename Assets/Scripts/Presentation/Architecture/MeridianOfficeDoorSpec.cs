using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One static aperture description per imported DoorPair; runtime inputs are the
    // renderer and its real animated leaf transforms. Never draw per-door cameras.
    [DefaultExecutionOrder(11000)]
    internal sealed class MeridianOfficeDoorSpec : MonoBehaviour
    {
        private const int Capacity=4;
        private const float ClearHalfWidth=1.50f;
        private static readonly int CountId=Shader.PropertyToID("_MeridianDoorPaneCount");
        private static readonly int CentreId=Shader.PropertyToID("_MeridianDoorPaneCentre");
        private static readonly int FrameId=Shader.PropertyToID("_MeridianDoorPaneFrame");
        private static Mesh cachedMesh;
        private static Matrix4x4 cachedKit;
        private static bool cacheValid;
        private static Bounds left,right;
        private static float facing;

        private struct Pane
        {
            public Renderer Leaf;
            public Transform Doorway;
            public Vector3 Centre;
            public Vector2 Half;
            public float Face;
            public bool Hinged;
        }

        private readonly Pane[] panes=new Pane[Capacity];
        private readonly Vector4[] centres=new Vector4[Capacity],frames=new Vector4[Capacity];
        private readonly Matrix4x4[] priorTransforms=new Matrix4x4[Capacity];
        private int count, priorMask=-1;
        private Matrix4x4 priorBasis;
        private Material finish;
        internal bool HasPanes=>count!=0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache(){cachedMesh=null;cacheValid=false;}

        private static bool ReadPaneTemplate(Mesh mesh,Matrix4x4 localToKit,out Bounds a,out Bounds b,out float direction)
        {
            a=left;b=right;direction=facing;
            if(cachedMesh==mesh && cachedKit==localToKit)return cacheValid;
            cachedMesh=mesh;cachedKit=localToKit;cacheValid=false;
            if(!mesh || !mesh.isReadable)return false;
            var verts=mesh.vertices;
            var uv=mesh.uv;
            if(verts.Length==0 || verts.Length!=uv.Length)return false;
            bool anyL=false,anyR=false,hasBody=false;
            Bounds all=default;a=default;b=default;
            for(int i=0;i<verts.Length;i++)
            {
                var p=localToKit.MultiplyPoint3x4(verts[i]);
                if(!hasBody){all=new Bounds(p,Vector3.zero);hasBody=true;} else all.Encapsulate(p);
                if(Mathf.FloorToInt(uv[i].x*32f+.0001f)!=18)continue;
                if(p.x<0){if(!anyL){a=new Bounds(p,Vector3.zero);anyL=true;}else a.Encapsulate(p);}
                else {if(!anyR){b=new Bounds(p,Vector3.zero);anyR=true;}else b.Encapsulate(p);}
            }
            if(!anyL || !anyR || !IsWindow(a.size) || !IsWindow(b.size))return false;
            float paneZ=(a.center.z+b.center.z)*.5f;
            float offset=paneZ-all.center.z;
            if(Mathf.Abs(offset)<.017f || Mathf.Abs(a.center.z-b.center.z)>.039f)return false;
            facing=direction=Mathf.Sign(offset);
            left=a;right=b;cacheValid=true;
            return true;
        }

        private static bool IsWindow(Vector3 size)
            =>size.x>.045f && size.x<.6f && size.y>.25f && size.y<1.6f && size.z<.09f;

        // Only called by ApproachDoors for its actual open aisle, never for a guessed
        // opaque door or another layout. Its scale is the same known build-time leaf matrix.
        internal static void Track(Transform owner, Material material, Mesh authoredDoor, Matrix4x4 toKit,
                                   Renderer leaf, Transform fixedDoorway, int index, float scaleX, float scaleY, bool hinged=false)
        {
            if(!owner || !material || !leaf || !fixedDoorway || index<0 || index>1 ||
               !owner.GetComponentInParent<RoutePassage>() || QualitySettings.activeColorSpace!=ColorSpace.Linear)return;
            if((Application.platform!=RuntimePlatform.WindowsPlayer && Application.platform!=RuntimePlatform.WindowsEditor) ||
               (SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D12 && SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11))return;
            if(!ReadPaneTemplate(authoredDoor,toKit,out var a,out var b,out var normal))return;
            var ob=owner.GetComponent<MeridianOfficeDoorSpec>();
            if(!ob)ob=owner.gameObject.AddComponent<MeridianOfficeDoorSpec>();
            if(ob.count>=Capacity)return;
            ob.finish=material;
            material.EnableKeyword("_MERIDIAN_DOOR_GLINT");
            var uv=index==0?a:b;
            var centre=uv.center+normal*uv.extents.z*Vector3.forward;
            ob.panes[ob.count++]=new Pane{
                Leaf=leaf,Doorway=fixedDoorway,Face=normal,Hinged=hinged,
                Centre=new Vector3(centre.x*scaleX,centre.y*scaleY,centre.z),
                Half=new Vector2(uv.extents.x*scaleX,uv.extents.y*scaleY)
            };
            ob.priorMask=-1;
        }

        private void LateUpdate()
        {
            if(!finish)return;
            int mask=0;bool changed=false;
            var inverse=transform.worldToLocalMatrix;
            for(int i=0;i<count;i++)
            {
                var leaf=panes[i].Leaf;
                if(!leaf || !leaf.enabled || !leaf.gameObject.activeInHierarchy || !panes[i].Doorway)continue;
                mask|=1<<i;
                var mat=leaf.transform.localToWorldMatrix;
                if(mat!=priorTransforms[i])changed=true;
                priorTransforms[i]=mat;
            }
            if(!changed && priorMask==mask && inverse==priorBasis)return;
            priorMask=mask;priorBasis=inverse;
            int n=0;
            for(int i=0;i<count;i++)
            {
                if((mask&(1<<i))==0)continue;
                var pane=panes[i];
                var mat=inverse*priorTransforms[i];
                var opening=inverse*pane.Doorway.localToWorldMatrix;
                Vector3 c=mat.MultiplyPoint3x4(pane.Centre);
                Vector3 axis=opening.MultiplyVector(Vector3.right);
                Vector3 outward=mat.MultiplyVector(Vector3.forward*pane.Face);
                if(Mathf.Abs(outward.y)>.05f || axis.sqrMagnitude<.5f)continue;
                axis.Normalize();outward.y=0;outward.Normalize();
                if(pane.Hinged)
                {
                    // The pane remains rectangular in its own moving plane, not in the
                    // old doorway's X projection. Give the shader the real reflected plane.
                    // Near-fully-open leaves are edge-on to the threshold/look-through.
                    Vector3 closedNormal=opening.MultiplyVector(Vector3.forward*pane.Face).normalized;
                    float visibilityOfSwing=Mathf.SmoothStep(0f,1f,
                        Mathf.InverseLerp(.08f,.30f,Vector3.Dot(outward,closedNormal)));
                    if(visibilityOfSwing<=.001f)continue;
                    centres[n]=new Vector4(c.x,c.y,c.z,pane.Half.x);
                    frames[n]=new Vector4(outward.x,outward.z,pane.Half.y,visibilityOfSwing);
                    n++;
                    continue;
                }
                float d=Vector3.Dot(c-opening.MultiplyPoint3x4(Vector3.zero),axis);
                float leftEdge=Mathf.Max(-ClearHalfWidth,d-pane.Half.x);
                float rightEdge=Mathf.Min(ClearHalfWidth,d+pane.Half.x);
                float w=(rightEdge-leftEdge)*.5f;
                if(w<.001f)continue;
                // Hide the real insert behind its pocket frame instead of leaving a
                // ghost band. Taper before the last sliver's exact disappearance.
                c+=axis*((leftEdge+rightEdge)*.5f-d);
                float visibility=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(w/Mathf.Max(.014f,.52f*pane.Half.x)));
                centres[n]=new Vector4(c.x,c.y,c.z,w);
                frames[n]=new Vector4(outward.x,outward.z,pane.Half.y,visibility);
                n++;
            }
            finish.SetFloat(CountId,n);
            if(n!=0){finish.SetVectorArray(CentreId,centres);finish.SetVectorArray(FrameId,frames);}
        }
    }
}

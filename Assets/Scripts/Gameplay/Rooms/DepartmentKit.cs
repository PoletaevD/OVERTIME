using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Overtime
{
    // Persistent, spatially culled renderers visible to the normal player camera and every URP render pass.
    // Keep shader-specific materials, import scale and child transforms; never mutate source assets.
    internal sealed class DepartmentKit : MonoBehaviour
    {
        private sealed class Part
        {
            internal Mesh Mesh;internal Material Material;internal Matrix4x4 Matrix;internal int Sub;
        }
        private sealed class Chunk
        {
            internal Material Material;
            internal Vector3 Origin;
            internal int VertexBudget;
            internal readonly List<CombineInstance> Parts = new();
        }
        private const float ChunkSpan = 12f;
        private static readonly Dictionary<(DepartmentFamily,RoomKitPiece),Part[]> Catalog=new();
        private static readonly Dictionary<(DepartmentFamily,RoomKitPiece),Bounds> Envelope=new();
        internal static bool TryEnvelope(DepartmentFamily family,RoomKitPiece piece,out Bounds bounds)
        {
            Get(family,piece);return Envelope.TryGetValue((family,piece),out bounds);
        }
        private static bool ValidSize(RoomKitPiece key,Bounds b)
        {
            var s=b.size;
            if(float.IsNaN(s.sqrMagnitude)||s.x<.01f||s.z<.01f||s.y<.001f)return false;
            if(key is RoomKitPiece.WallA or RoomKitPiece.WallB or RoomKitPiece.Portal)
                return s.x>3.6f && s.x<4.2f && s.y>3.7f && s.y<4.3f && s.z<1.6f;
            if(key is RoomKitPiece.Floor or RoomKitPiece.FloorB or RoomKitPiece.Ceiling or RoomKitPiece.CeilingB)return s.x>3.7f&&s.x<4.3f&&s.z>3.7f&&s.z<4.3f&&s.y<1.4f;
            return s.x<=4.2f && s.z<=3.9f && s.y<=4.3f;
        }
        // Actual Unity ModelImporter cache flips authored front. Use a proper yaw (determinant +1),
        // not negative scale: the latter breaks culling/normals on instanced source meshes.
        // Workfloor/WallA source front spans Z [-.15,+.08], native asset [-.08,+.15].
        private static readonly Matrix4x4 FbxToSocket=Matrix4x4.Rotate(Quaternion.Euler(0,180,0));
        private static bool? _ready;
        internal static bool Ready
        {
            get
            {
                if(_ready.HasValue)return _ready.Value;
                var shader=Resources.Load<Shader>("Meridian Structure");
                if(shader==null||!shader.isSupported)return (_ready=false).Value;
                for(int f=0;f<6;f++)for(int k=0;k<=((int)RoomKitPiece.AnchorC);k++)
                {
                    if(!TryEnvelope((DepartmentFamily)f,(RoomKitPiece)k,out var b) || !ValidSize((RoomKitPiece)k,b))
                    {
                        Debug.LogWarning("Department kits incomplete; using authored halls: "+(DepartmentFamily)f+"/"+(RoomKitPiece)k);
                        return (_ready=false).Value;
                    }
                }
                return (_ready=true).Value;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset(){Catalog.Clear();Envelope.Clear();_ready=null;}
        private static Part[] Get(DepartmentFamily family,RoomKitPiece piece)
        {
            if(Catalog.TryGetValue((family,piece),out var found))return found;
            var model=Resources.Load<GameObject>("RoomKits/"+family+"/"+piece);
            var parts=new List<Part>();bool haveBounds=false;Bounds bounds=default;
            if(model!=null)foreach(var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if(mf.sharedMesh==null || !mf.TryGetComponent<MeshRenderer>(out var r))continue;
                // Refuse the full grammar before instantiating rooms if an old/import-in-flight
                // kit is non-readable. Do not silently hide that part in a player build.
                if(!mf.sharedMesh.isReadable)
                {
                    Envelope.Remove((family,piece));
                    return Catalog[(family,piece)]=System.Array.Empty<Part>();
                }
                var root=model.transform;
                var matrix=FbxToSocket*Matrix4x4.TRS(root.localPosition,root.localRotation,root.localScale)*root.worldToLocalMatrix*mf.transform.localToWorldMatrix;
                var b=mf.sharedMesh.bounds;
                for(int bit=0;bit<8;bit++)
                {
                    var q=matrix.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((bit&1)==0?-1:1,(bit&2)==0?-1:1,(bit&4)==0?-1:1)));
                    if(!haveBounds){bounds=new Bounds(q,Vector3.zero);haveBounds=true;}else bounds.Encapsulate(q);
                }
                var mats=r.sharedMaterials;
                for(int i=0;i<Mathf.Min(mats.Length,mf.sharedMesh.subMeshCount);i++)
                    if(mats[i]!=null && mats[i].shader!=null && mats[i].shader.isSupported)
                        parts.Add(new Part {Mesh=mf.sharedMesh,Sub=i,Material=mats[i],Matrix=matrix});
            }
            if(haveBounds&&parts.Count>0)Envelope[(family,piece)]=bounds;
            return Catalog[(family,piece)]=parts.ToArray();
        }
        private readonly Dictionary<(int,int,Material),Chunk> _chunks=new();
        private readonly List<Mesh> _ownedMeshes=new();
        private readonly Dictionary<Material,Material> _materials=new();
        private Transform _frame;
        private Color _finish;
        private float _roughness;
        private static readonly int ColorId=Shader.PropertyToID("_BaseColor"),TintId=Shader.PropertyToID("_Color"),SmoothnessId=Shader.PropertyToID("_Smoothness");
        private void TuneFinish(Material m)
        {
            // Keep canonical emission/branding but vary the room's non-emissive substrate
            // as a coherent finish set, not independently noisy colours per floor tile.
            int id=m.HasProperty(ColorId)?ColorId:TintId;
            if(m.HasProperty(id))
            {
                var old=m.GetColor(id);m.SetColor(id,new Color(old.r*_finish.r,old.g*_finish.g,old.b*_finish.b,old.a));
            }
            if(m.HasProperty(SmoothnessId))m.SetFloat(SmoothnessId,Mathf.Clamp01(m.GetFloat(SmoothnessId)*_roughness));
        }
        // The render batches use these actual, room-owned copies of their source materials.
        internal IReadOnlyDictionary<Material, Material> RenderedSurfaces => _materials;
        internal int Placements {get;private set;}
        internal void Begin(Transform frame,DepartmentPlan p,float nightMood)
        {
            _frame=frame;
            _finish=(p.IsAnnex,p.FloorVariant) switch
            {
                (false,0)=>new Color(.98f,.97f,.99f), (false,1)=>new Color(.89f,.98f,1),
                (false,2)=>new Color(.93f,1,.91f), (true,0)=>new Color(.85f,.80f,.99f),
                (true,1)=>new Color(.75f,.91f,.93f), (true,2)=>new Color(.88f,.84f,.94f), _=>Color.white
            };
            // Only independent material instances belonging to this room are graded.
            // Reuse the canonical campaign grade; gameplay targets, weapon, UI and skull are external.
            if(p.IsAnnex && nightMood>0f)_finish*=Color.Lerp(Color.white,new Color(.43f,.57f,.74f,1f),nightMood);
            _roughness=.80f+p.CeilingVariant*.12f;
        }
        internal void Place(DepartmentFamily family,RoomKitPiece piece,Vector3 position,Quaternion rotation,Vector3 scale)
        {
            var parts=Get(family,piece);if(parts.Length==0)return;
            Placements++;
            // Combine in room-local coordinates once. The entire room may subsequently move,
            // rotate, be staged or become active; its Renderer bounds follow by parenting.
            int x = Mathf.FloorToInt(position.x / ChunkSpan), z = Mathf.FloorToInt(position.z / ChunkSpan);
            var origin = new Vector3((x + .5f) * ChunkSpan, 0f, (z + .5f) * ChunkSpan);
            var relative = Matrix4x4.TRS(position - origin, rotation, scale);
            foreach (var part in parts)
            {
                if (!_materials.TryGetValue(part.Material, out var surface))
                {
                    surface = new Material(part.Material);
                    TuneFinish(surface);
                    _materials.Add(part.Material, surface);
                }
                var key = (x,z,part.Material);
                if (!_chunks.TryGetValue(key, out var chunk))
                {
                    chunk = new Chunk { Material = surface, Origin = origin };
                    _chunks.Add(key, chunk);
                }
                chunk.VertexBudget += part.Mesh.vertexCount;
                chunk.Parts.Add(new CombineInstance { mesh=part.Mesh, subMeshIndex=part.Sub, transform=relative*part.Matrix });
            }
        }

        internal void Finish()
        {
            foreach (var pair in _chunks)
            {
                var chunk=pair.Value;
                var mesh = new Mesh { name="Department surface "+pair.Key.Item1+":"+pair.Key.Item2 };
                _ownedMeshes.Add(mesh);
                if(chunk.VertexBudget>65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.CombineMeshes(chunk.Parts.ToArray(),true,true,false);
                mesh.RecalculateBounds();
                var draw=new GameObject(mesh.name);
                draw.layer=gameObject.layer;
                draw.transform.SetParent(_frame,false);
                draw.transform.localPosition=chunk.Origin;
                draw.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=draw.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=chunk.Material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                // CPU access to the *generated* surface is not used after assembly.
                mesh.UploadMeshData(true);
            }
            _chunks.Clear();
        }
        private void OnDestroy()
        {
            foreach(var mesh in _ownedMeshes)if(mesh!=null)Destroy(mesh);
            foreach(var m in _materials.Values)if(m!=null)Destroy(m);
        }
    }
}

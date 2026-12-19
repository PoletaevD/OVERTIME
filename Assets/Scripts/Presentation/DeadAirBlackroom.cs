using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Overtime
{
    // The matte black pressure drum of MERIDIAN's old broadcast archive. Visual architecture only:
    // keep the exact live ingress and collision hull, escape path, props and target positions.
    internal sealed class DeadAirBlackroom : IDisposable
    {
        private static readonly int s_lamp = Shader.PropertyToID("_HouseLamp");
        private static readonly int s_gel = Shader.PropertyToID("_HouseGel");
        private static readonly int s_order = Shader.PropertyToID("_HouseOrder");
        private static readonly int s_night = Shader.PropertyToID("_NightWeights");
        private static readonly int[] s_poolAxis = {
            Shader.PropertyToID("_StagePoolA"), Shader.PropertyToID("_StagePoolB"),
            Shader.PropertyToID("_StagePoolC"), Shader.PropertyToID("_StagePoolD")
        };
        private static readonly int s_kind = Shader.PropertyToID("_VenueKind");
        private readonly Transform _anchor;
        private readonly GameObject _shell, _throat;
        private readonly Material _finish, _rib, _ingress, _structure;
        private readonly Mesh _open, _closed, _ribs, _gates, _relief;
        private readonly MeshFilter _shellFilter;
        private readonly MeshRenderer _shellView, _ribView, _throatView, _reliefView;
        private readonly MaterialPropertyBlock _ink = new();

        internal static Vector3 HousePosition(int slot) => slot switch
        {
            0 => new(-10.2f,-1.7f,12.4f), 1 => new(10.2f,-1.7f,12.4f),
            2 => new(-11.8f,6f,-6.8f), 3 => new(11.8f,6f,-6.8f),
            4 => new(-5.3f,-11f,-8.6f), _ => new(5.3f,-11f,-8.6f)
        };

        internal static void HideLegacyHorizon(Transform venue)
        {
            if(venue==null)return;
            foreach(var renderer in venue.GetComponentsInChildren<Renderer>(true))
                if(IsLegacyHorizon(renderer.name)) renderer.enabled=false;
        }

        internal static bool IsLegacyHorizon(string name) =>
            !string.IsNullOrEmpty(name) &&
            name.StartsWith("Single_Static_Meridian_Horizon",StringComparison.Ordinal);

        internal static void HideDetachedVenueDressing(Transform venue)
        {
            if (venue == null) return;
            foreach (var renderer in venue.GetComponentsInChildren<Renderer>(true))
                if (IsDetachedVenueDressing(renderer.name)) renderer.enabled = false;
        }

        // Exact standalone FBX parts (including Blender's numerical instance suffix).
        // Keep the gallery jambs, stage truss, wayfinding, doors and all authority objects.
        internal static bool IsDetachedVenueDressing(string name) =>
            MatchesDecoration(name,"Suspended_reflector_geometry") ||
            MatchesDecoration(name,"Transmit_reflector_geometry") ||
            name is "Closed_Redundant_Service_Blade_1" or "Closed_Redundant_Service_Blade_2";

        private static bool MatchesDecoration(string name, string root)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (string.Equals(name,root,StringComparison.Ordinal)) return true;
            if (!name.StartsWith(root+".",StringComparison.Ordinal) || name.Length != root.Length+4) return false;
            for (var i=root.Length+1;i<name.Length;i++)
                if (name[i]<'0' || name[i]>'9') return false;
            return true;
        }

        internal static DeadAirBlackroom Attach(Transform anchor,Transform room,Transform venue,float radius)
        {
            var shader = Resources.Load<Shader>("DeadAir/DA_Blackroom");
            if (anchor == null || room == null || venue == null || shader == null || !shader.isSupported) return null;
            var stage = new DeadAirBlackroom(anchor,room,radius,shader);
            // Replace the single authored monolithic plaster body. The physical
            // approach reveal, both moving hatch leaves, galleries and all real art stay.
            foreach(var renderer in venue.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer.name.StartsWith("Monolithic_Cast_Sphere",StringComparison.Ordinal)) continue;
                var materials = renderer.sharedMaterials;
                if (materials.Length == 0) continue;
                bool onlyPlaster = true;
                foreach(var m in materials)
                    if (m == null || !DeadAirReadabilityLighting.IsAsh(m.name)) {onlyPlaster=false; break;}
                if(onlyPlaster) renderer.enabled = false;
            }
            return stage;
        }

        private DeadAirBlackroom(Transform anchor,Transform room,float radius,Shader shader)
        {
            _anchor=anchor;
            _shell=Child(anchor,"DEAD AIR / pressure rotunda");
            _throat=Child(room,"DEAD AIR / underground club throat");
            _finish=Finish(shader,0f,"Blackroom: blue-black ceramic");
            _rib=Finish(shader,1f,"Blackroom: anodised exposed ribs");
            _ingress=Finish(shader,2f,"Blackroom: folded entry carbon");
            _structure=Finish(shader,3f,"Blackroom: blackened cast pressure assembly");
            // The surveyed animated skull/glass anchors extend beyond R19.027.
            // Keep the new visual liner behind them, including its mesh chords.
            _open=DeadAirHull.Build(radius+.088f,true);
            _closed=DeadAirHull.Build(radius+.088f,false);
            _shellView=Draw("Decorated pressure vessel",_shell.transform,_open,_finish);
            _shellFilter=_shellView.GetComponent<MeshFilter>();
            _ribs=Architecture(radius);_ribView=Draw("Main bafflers and structural ribs",_shell.transform,_ribs,_rib);
            _gates=EntryFrames();_throatView=Draw("Copper-black entry frames",_throat.transform,_gates,_ingress);
            _relief=Scenography(radius);_reliefView=Draw("DEAD AIR / stepped acoustic gallery and stage rakers",_shell.transform,_relief,_structure);
            Present(DeadAirNightclub.Sample(DeadAirPhase.Carrier,0d,true,0f,default));
        }

        private static GameObject Child(Transform p,string name)
        {
            var o=new GameObject(name);o.transform.SetParent(p,false);return o;
        }

        private static Material Finish(Shader shader,float kind,string name)
        {
            var m = new Material(shader){name=name,hideFlags=HideFlags.DontSave};
            m.SetFloat(s_kind,kind);
            return m;
        }

        private static MeshRenderer Draw(string label,Transform parent,Mesh mesh,Material mat)
        {
            var o=Child(parent,label);
            o.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=o.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return r;
        }

        internal void Hatch(bool open)
        {
            if (_shellFilter != null) _shellFilter.sharedMesh=open?_open:_closed;
        }

        internal void Present(in DeadAirNightclub.Look phase)
        {
            if(_shellView==null)return;
            _ink.SetColor(s_lamp,phase.Key);
            _ink.SetColor(s_gel,phase.Echo);
            _ink.SetVector(s_night,new Vector4(phase.Themes.x,phase.Themes.y,phase.Themes.z,0f));
            _ink.SetVector(s_order,new Vector4(phase.Breath,0f,0f,phase.Release));
            for(var i=0;i<4;i++)
            {
                var n=phase.Seat(i+2);
                _ink.SetVector(s_poolAxis[i],new Vector4(n.x,n.y,n.z,phase.WallKey(i+2)));
            }
            _shellView.SetPropertyBlock(_ink);
            _ribView.SetPropertyBlock(_ink);
            _reliefView.SetPropertyBlock(_ink);
            // The approach is a fixed light reference, not a phase/strobe source.
        }

        internal static Mesh Architecture(float radius)
        {
            // Every solid is beyond the collision skin. Their lips all meet the
            // analytic shell: no misleading ledge or blocker in sphere gravity.
            var g=new Sculpture();
            var root=radius+.013f;
            for(var spoke=0;spoke<12;++spoke)
            {
                var a=spoke*30f+15f;
                for(var ring=0;ring<7;++ring)
                {
                    var y0=-70f+ring*19.5f;
                    var y1=y0+17.9f;
                    var hue=spoke%3==0 ? new Color(.25f,.31f,.43f,0f) : new Color(.15f,.18f,.28f,0f);
                    PoleStrip(g,root,a,y0,y1,1.12f,root+.098f,hue,5,false);
                    PoleStrip(g,root-.006f,a-.79f,y0+.38f,y1-.42f,.11f,root+.006f,
                        new Color(.22f,.36f,.56f,1f),5,false);
                }
            }

            // The broad gallery belts and intact imported stage arch carry the
            // silhouette; do not hang the old segmented trim as floating plaques.
            return g.Finish("DEAD AIR / pressure ribs");
        }

        // A more articulate theatre object behind the navigable sphere. All actual
        // traversal and stage actors are still on the same analytic surface, unmodified.
        internal static Mesh Scenography(float radius)
        {
            var g=new Sculpture();
            var rim=radius-.014f;
            var iron=new Color(.18f,.22f,.30f,0f);
            // Architectural bands, not an array of individual plaques. Keep four quiet
            // continuous spherical profiles except at real doors and the surveyed glass.
            // Their thickness still catches the same moving light as the hull and ribs.
            for (var ring=0;ring<4;ring++)
            {
                var lat=ring switch {0=>-53f,1=>-22f,2=>15f,_=>48f};
                var band=ring==1?1.52f:1.32f;
                PoleStrip(g,rim,lat,-180f,180f,band,rim+.18f,iron,192,true);
            }
            return g.Finish("DEAD AIR / stepped gallery mouldings");
        }

        private static Vector3 At(float lat,float yaw,float r)
        {
            var l=lat*Mathf.Deg2Rad;var a=yaw*Mathf.Deg2Rad;
            var horizontal = Mathf.Cos(l)*r;
            return new Vector3(Mathf.Sin(a)*horizontal,Mathf.Sin(l)*r,Mathf.Cos(a)*horizontal);
        }

        private static bool Throat(Vector3 p) => p.y < 0f && Mathf.Abs(p.x) < DeadAirIngress.CutHalfWidth + .27f &&
            p.z > -DeadAirIngress.CutBehind-.28f && p.z < DeadAirIngress.CutAhead+.32f;

        internal static bool SkullGlass(Vector3 p)
        {
            // Imported convex glass is surveyed in venue coordinates: radial 19.006–19.024,
            // latitude -56.79..-14.36, yaw +/-16.92. A broader angular aperture covers
            // expression arcs and oblique views. Do not rely on a front face center.
            var n = p.normalized;
            return n.z>0f && n.y is > -.875f and < -.196f && Mathf.Abs(n.x)<n.z*.384f;
        }

        private static void PoleStrip(Sculpture m,float front,float fixedAngle,float a,float b,float w,float back,
            Color tint,int slices,bool around)
        {
            for(int i=0;i<slices;++i)
            {
                var u=Mathf.Lerp(a,b,i/(float)slices);var v=Mathf.Lerp(a,b,(i+1f)/slices);
                Vector3 P(float s,float t,float radius)=>around?At(fixedAngle+t,s,radius):At(s,fixedAngle+t,radius);
                var a0=P(u,-w,front);var a1=P(v,-w,front);
                var b0=P(u,w,front);var b1=P(v,w,front);
                if (Throat(a0)||Throat(a1)||Throat(b0)||Throat(b1)) continue;
                var bevelA=P(u,-w*1.25f,back);var bevelB=P(v,-w*1.25f,back);
                var bevelC=P(v,w*1.18f,back);var bevelD=P(u,w*1.18f,back);
                // Discard the whole sector if the face or its expanded bevel touches the aperture.
                if (SkullGlass(a0)||SkullGlass(a1)||SkullGlass(b0)||SkullGlass(b1)||
                    SkullGlass(bevelA)||SkullGlass(bevelB)||SkullGlass(bevelC)||SkullGlass(bevelD)||
                    SkullGlass((a0+a1+b0+b1)*.25f)) continue;
                m.Quad(a0,a1,b1,b0,tint);
                if(tint.a>0f)continue;
                var dark=new Color(tint.r*.52f,tint.g*.55f,tint.b*.62f,0f);
                var btrim=new Color(tint.r*1.19f,tint.g*1.23f,tint.b*1.25f,0f);
                m.Quad(bevelA,bevelB,a1,a0,dark);
                m.Quad(b0,b1,bevelC,bevelD,btrim);
            }
        }

        private static Mesh EntryFrames()
        {
            var g=new Sculpture();
            for(var i=0;i<5;++i)
            {
                // In the existing service tunnel, outside body clearance.
                var z=2.65f+i*2.33f;
                var main=new Color(.13f,.179f,.28f,0f);
                var face=new Color(.21f,.31f,.40f,0f);
                var prism=new Color(.34f,.25f,.44f,1f);
                var warm=new Color(.77f,.56f,.36f,1f);
                for(var sign=-1;sign<=1;sign+=2)
                {
                    g.Cube(new Vector3(sign*2.56f,1.59f,z),new Vector3(.26f,3.18f,.22f),main);
                    g.Cube(new Vector3(sign*2.42f,2.55f,z+.015f),new Vector3(.071f,.70f,.094f),face);
                    g.Cube(new Vector3(sign*2.409f,2.43f,z-.102f),new Vector3(.035f,.46f,.045f),prism);
                    g.Cube(new Vector3(sign*2.414f,.34f,z-.095f),new Vector3(.030f,.19f,.048f),warm);
                    g.Cube(new Vector3(sign*2.48f,1.12f,z+.24f),new Vector3(.085f,1.17f,.11f),main);
                }
                g.Cube(new Vector3(0,3.151f,z),new Vector3(5.15f,.23f,.27f),main);
                g.Cube(new Vector3(0,3.029f,z+.048f),new Vector3(3.92f,.031f,.056f),face);
                g.Cube(new Vector3(0,3.011f,z+.059f),new Vector3(3.41f,.013f,.04f),i%2==0?prism:warm);
                g.Cube(new Vector3(0,3.020f,z-.17f),new Vector3(.72f,.027f,.15f),face);
            }
            return g.Finish("DEAD AIR / service throat architectural frames");
        }

        private sealed class Sculpture
        {
            private readonly List<Vector3> _v=new(7000);
            private readonly List<Vector2> _uv=new(7000);
            private readonly List<Color> _c=new(7000);
            private readonly List<int> _ix=new(10000);
            internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint)
            {
                var i=_v.Count;
                _v.Add(a);_v.Add(b);_v.Add(c);_v.Add(d);
                _uv.Add(Vector2.zero);_uv.Add(Vector2.right);_uv.Add(Vector2.one);_uv.Add(Vector2.up);
                _c.Add(tint);_c.Add(tint);_c.Add(tint);_c.Add(tint);
                _ix.Add(i);_ix.Add(i+1);_ix.Add(i+2);_ix.Add(i);_ix.Add(i+2);_ix.Add(i+3);
            }
            internal void Cube(Vector3 at,Vector3 size,Color tint)
            {
                Vector3 P(float x,float y,float z)=>at+Vector3.Scale(size,new Vector3(x,y,z))*.5f;
                Quad(P(-1,-1,-1),P(1,-1,-1),P(1,1,-1),P(-1,1,-1),tint);
                Quad(P(-1,-1,1),P(-1,1,1),P(1,1,1),P(1,-1,1),tint*.76f);
                Quad(P(-1,-1,-1),P(-1,1,-1),P(-1,1,1),P(-1,-1,1),tint*.82f);
                Quad(P(1,-1,-1),P(1,-1,1),P(1,1,1),P(1,1,-1),tint);
                Quad(P(-1,-1,-1),P(-1,-1,1),P(1,-1,1),P(1,-1,-1),tint*.88f);
                Quad(P(-1,1,-1),P(1,1,-1),P(1,1,1),P(-1,1,1),tint*1.08f);
            }
            internal Mesh Finish(string label)
            {
                var m=new Mesh{name=label,hideFlags=HideFlags.DontSave};
                m.SetVertices(_v);m.SetUVs(0,_uv);m.SetColors(_c);m.SetTriangles(_ix,0);
                m.RecalculateNormals();
                m.UploadMeshData(true);
                return m;
            }
        }

        public void Dispose()
        {
            foreach(var o in new Object[]{_shell,_throat,_finish,_rib,_ingress,_structure,_open,_closed,_ribs,_gates,_relief})
                if(o!=null)Object.Destroy(o);
        }
    }
}

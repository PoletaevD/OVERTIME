using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Overtime.MeridianPalette;

namespace Overtime
{
    // Calibre M-60: six Blender-authored rigid assemblies. Each part is a single draw call;
    // bevel normals and finish tags are baked, while the escapement is animated here in Unity.
    internal sealed class MeridianCalibre : MonoBehaviour
    {
        private readonly Transform[] _gears = new Transform[6];
        private Vector3 _center;
        private Material _material;
        private Transform _clock;
        private Camera _lens;
        private VolumeProfile _profile;
        private float _elapsed;
        private float _advance;

        internal void Setup()
        {
            _material = new Material(Resources.Load<Shader>("Meridian Structure")) { name = "M-60 / ceramic" };
            _material.SetVector("_Extent", new Vector4(18,12,25,-.85f));
            var cameraObject = new GameObject("Lobby / long lens", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(transform,false);
            cameraObject.tag = "MainCamera";
            _lens = cameraObject.GetComponent<Camera>();
            _lens.clearFlags = CameraClearFlags.SolidColor;
            _lens.backgroundColor = Ink;
            _lens.allowHDR = true;
            _lens.fieldOfView = 42f;
            _lens.farClipPlane = 64;
            var data = _lens.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            data.renderShadows = false;
            var volume = cameraObject.AddComponent<Volume>();
            volume.isGlobal = true;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = _profile;
            var bloom = _profile.Add<Bloom>();
            bloom.threshold.Override(1.03f);
            bloom.intensity.Override(.45f);
            _profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var vignette = _profile.Add<Vignette>();
            vignette.intensity.Override(.29f);
            vignette.smoothness.Override(.41f);
            var grade = _profile.Add<ColorAdjustments>();
            grade.contrast.Override(12);
            grade.saturation.Override(1);
            _clock = new GameObject("MERIDIAN / Calibre M-60").transform;
            _clock.SetParent(transform,false);
            var asset = Resources.Load<TextAsset>("Meridian Works/Calibre");
            using (var stream = new BinaryReader(new MemoryStream(asset.bytes,false)))
            {
                if (stream.ReadUInt32()!=0x314d564f || stream.ReadInt32()!=_gears.Length)
                    throw new InvalidDataException("M-60 assembly does not match the game importer.");
                for (var i=0;i<_gears.Length;i++) _gears[i]=Import(stream,i);
            }
            Lobby();
            Frame(0f);
        }

        private Transform Import(BinaryReader stream, int index)
        {
            var vertexCount = stream.ReadInt32();
            var indexCount = stream.ReadInt32();
            if (vertexCount < 1 || vertexCount > 300000 || indexCount < 3 || indexCount > 900000)
                throw new InvalidDataException("M-60 mesh range is invalid.");
            var vertices = new Vector3[vertexCount];
            var normals = new Vector3[vertexCount];
            var colors = new Color32[vertexCount];
            var modes = new Vector2[vertexCount];
            var indices = new int[indexCount];
            for (var i=0; i<vertexCount; i++)
            {
                vertices[i] = new Vector3(stream.ReadSingle(),stream.ReadSingle(),stream.ReadSingle());
                normals[i] = new Vector3(stream.ReadSingle(),stream.ReadSingle(),stream.ReadSingle());
                colors[i] = new Color32(stream.ReadByte(),stream.ReadByte(),stream.ReadByte(),stream.ReadByte());
                var brightness = stream.ReadSingle();
                modes[i] = new Vector2(brightness>0f ? 1f : 0f,brightness);
            }
            for (var i=0; i<indexCount; i++) indices[i] = stream.ReadInt32();
            var go = new GameObject($"M-60 / {index:00}");
            go.transform.SetParent(_clock,false);
            var mesh = new Mesh { name = go.name, indexFormat = vertexCount > 65534 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.colors32 = colors;
            mesh.uv = modes;
            mesh.triangles = indices;
            mesh.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeridianGeometryOwner>().Mesh = mesh;
            return go.transform;
        }

        private void Lobby()
        {
            var mesh = new MeridianMesh();
            // The lobby is shot across the tower's crown. All geometry is in room-local space.
            mesh.Panel(new Vector3(12,5,0),Vector3.back*68,Vector3.up*40,Ivory,Surface.Skyline);
            for (var i = -7; i <= 7; i++)
            {
                var z = i * 4.1f;
                mesh.Box(new Vector3(11.9f,5,z),new Vector3(.35f,24,.24f),Iron);
                mesh.Box(new Vector3(11.68f,5,z),new Vector3(.09f,24,.08f),Zinc);
                if (i%2==0)
                {
                    mesh.Beam(new Vector3(11.24f,-3,z),new Vector3(11.26f,16,z+5.9f),.32f,.22f,Graphite);
                    mesh.Beam(new Vector3(11.02f,-3,z),new Vector3(11.04f,16,z+5.9f),.13f,.08f,Zinc);
                }
            }
            for (var j=0; j<3; j++)
            {
                var y = j*7.9f-2;
                mesh.Box(new Vector3(11.77f,y,0),new Vector3(.31f,.20f,50),Iron);
                mesh.Box(new Vector3(11.39f,y+.023f,0),new Vector3(.43f,.045f,50),Zinc);
            }
            for (var index=0; index<9; index++)
            {
                var x = 1.43f+index*1.23f;
                mesh.Box(new Vector3(x,9,0),new Vector3(1.195f,.43f,38),index%3==1?Iron:Graphite);
                mesh.Box(new Vector3(x-.53f,8.781f,0),new Vector3(.055f,.021f,38),index%2==0?Zinc:Pearl,Surface.Luminous,index%2==0?.33f:1.04f);
                mesh.Box(new Vector3(x,.371f,0),new Vector3(1.201f,.066f,38),index%3==1?Alloy:Zinc);
                mesh.Box(new Vector3(x-.51f,.406f,0),new Vector3(.08f,.013f,38),index%2==0?Iron:Graphite);
            }
            mesh.Shell(new Vector3(6,.25f,0),new Vector3(12.8f,.2f,40),.15f,Zinc);
            mesh.Box(new Vector3(10,1.38f,0),new Vector3(2,.14f,40),Graphite);
            for (var j=0; j<8; j++)
            {
                var z = j*1.63f+2.17f;
                mesh.Shell(new Vector3(.12f,4.6f,z),new Vector3(.49f,14,.68f),.17f,Iron);
                mesh.Shell(new Vector3(-.2f,4.6f,z),new Vector3(.44f,14,.63f),.09f,j%4==0?Graphite:Ink);
                mesh.Box(new Vector3(-.421f,6,z),new Vector3(.02f,3.8f,.052f),Cyan,Surface.Luminous,.81f);
            }
            // Counterweights and guide rails continue above the crop.
            for (var i=-1; i<=1; i+=2)
            {
                var z=-3.1f+i*3.47f;
                mesh.Shell(new Vector3(4.62f,4.6f,z),new Vector3(.74f,22f,.49f),.12f,Graphite);
                mesh.Box(new Vector3(4.22f,4.6f,z+.14f),new Vector3(.092f,22,.061f),Zinc);
                mesh.Box(new Vector3(4.21f,4.6f,z-.13f),new Vector3(.06f,22,.053f),Pearl,Surface.Luminous,1.17f);
                for (var j=-4; j<=4; j++)
                    mesh.Shell(new Vector3(4.55f,4.5f+j*1.15f,z),new Vector3(.92f,.079f,.67f),.055f,Alloy);
                mesh.Beam(new Vector3(4.6f,7.3f,z),new Vector3(3.21f,4.25f,-3.1f),.25f,.31f,Zinc);
                mesh.Beam(new Vector3(4.6f,1.1f,z),new Vector3(3.21f,4.25f,-3.1f),.25f,.31f,Zinc);
            }
            mesh.Bake(transform,"MERIDIAN / Upper concourse",_material);
        }

        internal void Frame(float advance)
        {
            _advance = advance;
            var reduced = ShiftSettings.ReduceMotion;
            var t = reduced ? 0f : _elapsed;
            _material.SetFloat("_Clock", t);
            var wide = Mathf.Clamp(_lens.aspect,1.24f,2.4f);
            _center = new Vector3(2.54f,4.2f,-3.03f);
            var yaw = 90f+Mathf.Sin(t*.19f)*1.3f;
            _lens.transform.SetLocalPositionAndRotation(new Vector3(-4.33f+advance*1.48f,3.98f+Mathf.Sin(t*.29f)*.075f,-3.03f+wide*1.77f+Mathf.Cos(t*.11f)*.114f),
                Quaternion.Euler(-.4f,yaw,reduced?0f:-1.85f));
            _clock.SetLocalPositionAndRotation(_center,Quaternion.Euler(-12f+Mathf.Sin(t*.39f)*2.1f,116f+Mathf.Cos(t*.2f)*3.2f,-16f));
            _gears[1].localRotation=Quaternion.Euler(0,0,t*3.95f);
            _gears[2].localRotation=Quaternion.Euler(21f+Mathf.Sin(t*.29f)*6f,34f+Mathf.Cos(t*.32f)*5f,-27f-t*12f);
            _gears[3].localRotation=Quaternion.Euler(0,0,Mathf.Sin(t*4.3f)*41f);
            _gears[4].localRotation=Quaternion.Euler(0,0,-t*.1f);
            // Seconds jump back every eighth tick. The two main hands keep moving forwards.
            var tick = t-Mathf.Floor(t/8f)*8f;
            var second = tick < 7f ? Mathf.Floor(tick)+Mathf.SmoothStep(0f,1f,Mathf.Repeat(tick,1f)*7f) : 7f*Mathf.SmoothStep(1f,0f,tick-7f);
            _gears[5].localRotation=Quaternion.Euler(0,0,208f-second*6f);
        }

        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            Frame(_advance);
        }

        private void OnDestroy()
        {
            if (_material!=null) Destroy(_material);
            if (_profile == null) return;
            foreach (var component in _profile.components) Destroy(component);
            Destroy(_profile);
        }
    }
}

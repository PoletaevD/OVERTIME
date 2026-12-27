using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Overtime.Editor
{
    // Standalone playable encounter: the campaign is deliberately not changed by this authoring recipe.
    public static class AuditorHallBuilder
    {
        public const string ScenePath = "Assets/Scenes/A01 - Audit Hall.unity";
        public const string BossPrefab = "Assets/Prefabs/Security/The Auditor V2.prefab";
        private const string Art = "Assets/Art/The Auditor/";
        private const string Restore = "OT.A01.PreviousStartScene";
        [MenuItem("Tools/OVERTIME/Prototypes/Play The Auditor (A01)")]
        public static void Play()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            var prior = EditorSceneManager.playModeStartScene;
            SessionState.SetString(Restore, prior ? AssetDatabase.GetAssetPath(prior) : "");
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Listen() => EditorApplication.playModeStateChanged += state =>
        {
            var prior = SessionState.GetString(Restore,"#");
            if (state != PlayModeStateChange.EnteredEditMode || prior == "#") return;
            EditorSceneManager.playModeStartScene = prior == "" ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(prior);
            SessionState.EraseString(Restore);
        };

        // Authoring-only: re-bake stage without modifying the loaded scene, shared player, or build list.
        [MenuItem("Tools/OVERTIME/Prototypes/Rebake The Auditor art stage (A01)")]
        public static void Bake()
        {
            var original = SceneManager.GetActiveScene();
            if (SceneManager.GetSceneByPath(ScenePath).isLoaded) throw new InvalidOperationException("Close Audit Hall before re-baking it.");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Art+"The Auditor V2.fbx");
            if (!model) throw new InvalidOperationException("Import The Auditor V2.fbx first.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var stage = new Hall();
                stage.Architecture();
                var boss = (GameObject)PrefabUtility.InstantiatePrefab(model,scene);
                var kit = new Dictionary<string,Material> {
                    {"A01 Ceramic",Surface("A01 Ceramic","CFD7DF",.40f,.53f)},{"A01 Polar silver",Surface("A01 Polar silver","95A8BB",.72f,.60f)},
                    {"A01 Graphite",Surface("A01 Graphite","344052",.60f,.48f)},{"A01 Black gasket",Surface("A01 Black gasket","141B23",.17f,.36f)},
                    {"A01 Copper",Surface("A01 Copper","D47735",.59f,.57f)},{"A01 Cyan",Surface("A01 Cyan","35CFE4",.23f,.65f,1.65f)},
                    {"A01 Amber",Surface("A01 Amber","FF9634",.20f,.57f,2.1f)},{"A01 Ice",Surface("A01 Ice","A6F8FF",.30f,.65f,1.75f)},
                    {"A01 Blue glass",Surface("A01 Blue glass","1E7894",.56f,.76f,.30f)} };
                foreach(var renderer in boss.GetComponentsInChildren<MeshRenderer>())
                {
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(m=>kit.TryGetValue(m.name,out var known) ? known : throw new InvalidOperationException("Unexpected material "+m.name)).ToArray();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                var saved = PrefabUtility.SaveAsPrefabAsset(boss,BossPrefab);
                Object.DestroyImmediate(boss);
                boss=(GameObject)PrefabUtility.InstantiatePrefab(saved,scene);
                // Blender's -Y optical face imports on +Z; point it toward the entrance on -Z.
                var prism=boss.GetComponentsInChildren<Transform>().First(t=>t.name.Contains("Audit prism"));
                var face=Vector3.ProjectOnPlane(prism.position-boss.transform.position,Vector3.up);
                if (face.sqrMagnitude>.0001f) boss.transform.rotation=Quaternion.AngleAxis(Vector3.SignedAngle(face,Vector3.back,Vector3.up),Vector3.up)*boss.transform.rotation;
                boss.transform.position=new Vector3(0,3.8f,3.7f); PrefabUtility.RecordPrefabInstancePropertyModifications(boss.transform);
                var art = new PlaygroundArt(); var room = art.Root; room.name="MERIDIAN | Inspection systems";
                PlaygroundSceneBuilder.AddLighting(art,AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Art/Gravity Playground/Facility Volume.asset"));
                var sun = room.GetComponentInChildren<Light>(); sun.transform.rotation=Quaternion.Euler(38,28,0);sun.color=new Color(.91f,.95f,1f);sun.intensity=1.05f;
                RenderSettings.ambientSkyColor=new Color(.72f,.80f,.91f);RenderSettings.ambientEquatorColor=new Color(.48f,.54f,.65f);RenderSettings.ambientGroundColor=new Color(.27f,.32f,.41f);
                for(int s=-1;s<=1;s+=2)
                {
                    Wash(room,new Vector3(11.4f*s,.38f,9f),new Vector3(11.6f*s,3.5f,12f),new Color(.97f,.88f,.76f),19,11,52);
                    Wash(room,new Vector3(5.1f*s,4.35f,9.3f),new Vector3(5.1f*s,8.1f,12f),new Color(.84f,.91f,1f),23,10,57);
                }
                Wash(room,new Vector3(-3.3f,7.3f,-1.2f),boss.transform.position,Color.white,25,11,60);
                var chamber = new CombatPlaygroundBuilder.Chamber(art,room);
                var machine = PlaygroundSceneBuilder.Child("Inspection timeline",room).gameObject;
                var director=machine.AddComponent<TemporalDirector>();var energy=machine.AddComponent<ChronoEnergy>();
                var station=chamber.BuildStation();station.position=new Vector3(-14.9f,4.8f,8.6f);
                PlaygroundSceneBuilder.Wire(director,"_energy",energy,"_rechargeStation",station,"_worldActors",Array.Empty<TemporalActor>());
                var player=CombatPlaygroundBuilder.BuildPlayer(scene,director,new Vector3(0,.92f,-9));
                chamber.BuildImpact(director,player);
                var rig=player.GetComponent<GravityCamera>();var movement=player.GetComponentInChildren<PlaygroundHud>();
                var hud=new PlaygroundHudBuilder(PlaygroundSceneBuilder.TMPAsset());var pulse=hud.BuildTemporal(movement,director,rig);
                hud.BuildCombat(movement,director,player);chamber.BuildTemporalEffects(director,rig,pulse);
                WireEncounter(scene, boss, director, movement);
                if (!EditorSceneManager.SaveScene(scene,ScenePath)) throw new IOException("Could not save A01.");
                var probe=PlaygroundSceneBuilder.Child("Inspection hall | localized reflection",room).gameObject.AddComponent<ReflectionProbe>();
                probe.transform.position=new Vector3(0f,4.7f,0f); probe.size=new Vector3(33,14,32);
                probe.boxProjection=true; probe.resolution=128; probe.mode=ReflectionProbeMode.Baked;
                probe.nearClipPlane=.1f; probe.farClipPlane=100; probe.cullingMask=~(1<<30);
                const string reflection=Art+"H01 inspection hall reflection.exr";
                if(!Lightmapping.BakeReflectionProbe(probe,reflection)) throw new IOException("Unable to capture reflection probe.");
                AssetDatabase.ImportAsset(reflection,ImportAssetOptions.ForceSynchronousImport);
                probe.mode=ReflectionProbeMode.Custom;probe.customBakedTexture=AssetDatabase.LoadAssetAtPath<Cubemap>(reflection);
                if(!probe.customBakedTexture) throw new IOException("Inspection hall probe is not a cubemap.");
                EditorSceneManager.SaveScene(scene,ScenePath);
                AssetDatabase.SaveAssets();
            }
            finally {SceneManager.SetActiveScene(original);EditorSceneManager.CloseScene(scene,true);}
        }

        // Upgrade the checked-in hall without re-baking its authored meshes or reflection probe.
        public static void WireCurrentHall()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Audit Hall in Edit mode first.");
            var model = scene.GetRootGameObjects().Single(r => r.name == "The Auditor V2");
            if (model.TryGetComponent<AuditorEncounter>(out var existing))
            {
                if (GameObject.Find("Audit clearance sign")) return;
                FinishExit(existing.ExitSeal);
            }
            else WireEncounter(scene, model, Object.FindFirstObjectByType<TemporalDirector>(), Object.FindFirstObjectByType<PlaygroundHud>());
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Audit Hall encounter.");
        }

        private static void WireEncounter(Scene scene, GameObject model, TemporalDirector director, PlaygroundHud movement)
        {
            var rifle = movement.GetComponentInParent<PlaygroundPlayer>().GetComponent<CombatWeapon>();
            var loadout = new SerializedObject(rifle);
            loadout.FindProperty("_campaignReserve").boolValue = true;
            loadout.ApplyModifiedPropertiesWithoutUndo();
            var health = model.AddComponent<CombatHealth>();
            var data = new SerializedObject(health);
            data.FindProperty("_maximum").intValue = 2850;
            data.ApplyModifiedPropertiesWithoutUndo();
            var boss = model.AddComponent<AuditorEncounter>();
            var pool = PlaygroundSceneBuilder.Child("Audit pearl bank", director.transform).gameObject.AddComponent<TemporalProjectileEmitter>();
            // Barrier is at the far vestibule, not inside the arena or the two accessible ramps.
            var shutter = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shutter.name = "Audit exit shutter"; shutter.transform.position = new Vector3(0, 5.67f, 15.7f);
            shutter.transform.localScale = new Vector3(4.44f, 3.34f, .18f);
            shutter.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art+"H01 Enamel navy.mat");
            FinishExit(shutter.transform);
            PlaygroundSceneBuilder.Wire(boss,"Director",director,"Pearls",pool,"ExitSeal",shutter.transform);
            PlaygroundSceneBuilder.Wire(director,"_worldActors",new TemporalActor[]{boss,pool});
            var hud = movement.GetComponentInParent<Canvas>().rootCanvas;
            PlaygroundSceneBuilder.Wire(hud.gameObject.AddComponent<ExecutorBossHud>(),"Auditor",boss);
            PrefabUtility.RecordPrefabInstancePropertyModifications(boss);
        }

        // An ordinary diegetic sign inside the lift; the shutter physically hides it until the encounter is clear.
        private static void FinishExit(Transform shutter)
        {
            shutter.position = new Vector3(0, 5.67f, 12.35f);
            var sign = new GameObject("Audit clearance sign").transform;
            sign.position = new Vector3(0, 5.80f, 15.97f);
            var label = PlaygroundArt.Label(sign, "AUDIT CLEARED", new Vector3(0,.15f,0), .51f, new Color(.52f,1f,.88f));
            var lift = PlaygroundArt.Label(sign, "EXIT  /  LIFT 02", new Vector3(0,-.31f,-.01f), .26f, new Color(.78f,.89f,.92f));
            label.fontStyle = TMPro.FontStyles.Bold;
            lift.characterSpacing = 7f;
        }

        private static void Wash(Transform root,Vector3 point,Vector3 target,Color color,float intensity,float range,float angle)
        {
            var t=PlaygroundSceneBuilder.Child("Recessed wash",root);t.position=point;t.rotation=Quaternion.LookRotation(target-point);
            var light=t.gameObject.AddComponent<Light>();light.type=LightType.Spot;light.color=color;light.intensity=intensity;
            light.range=range;light.spotAngle=angle;light.innerSpotAngle=angle*.48f;light.shadows=LightShadows.None;
        }

        private static Material Surface(string name,string hex,float metal,float smooth,float light=0)
        {
            var path=Art+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
            ColorUtility.TryParseHtmlString("#"+hex,out var c);m.SetColor("_BaseColor",c);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);
            if(light>0){m.SetColor("_EmissionColor",c.linear*light);m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;m.EnableKeyword("_EMISSION");}
            EditorUtility.SetDirty(m);return m;
        }

        private sealed class Hall
        {
            private readonly Transform root=new GameObject("A01 | Hall of reconciliation").transform;
            private readonly Transform collisions;
            private readonly Mesh cube;
            private readonly Dictionary<Material,List<CombineInstance>> batches=new();
            private readonly Material stone=Surface("H01 Ceramic limestone","CAD2DD",.08f,.51f);
            private readonly Material pale=Surface("H01 Chamfer","EFF1F0",.20f,.48f);
            private readonly Material floor=Surface("H01 Blue terrazzo","1F2937",.38f,.76f);
            private readonly Material joint=Surface("H01 Shadow joint","283343",.36f,.42f);
            private readonly Material alloy=Surface("H01 Brushed rail","7C91A4",.62f,.60f);
            private readonly Material ink=Surface("H01 Enamel navy","253C52",.35f,.48f);
            private readonly Material glass=Surface("H01 Balcony glass","334F62",.35f,.78f);
            private readonly Material lamp=Surface("H01 Cold light","DAF2FF",.04f,.36f,2f);
            private readonly Material cyan=Surface("H01 Status light","67D1DF",.10f,.45f,.85f);
            internal Hall(){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);cube=g.GetComponent<MeshFilter>().sharedMesh;Object.DestroyImmediate(g);collisions=PlaygroundSceneBuilder.Child("Real contact surfaces",root);}
            private void Box(Material m,Vector3 p,Vector3 d,string solid=null,float pitch=0,float yaw=0,float roll=0)
            {
                var q=Quaternion.Euler(pitch,yaw,roll);
                if(!batches.TryGetValue(m,out var list)) batches[m]=list=new List<CombineInstance>();
                list.Add(new CombineInstance{mesh=cube,transform=Matrix4x4.TRS(p,q,d)});
                if(solid==null) return;
                var t=PlaygroundSceneBuilder.Child(solid,collisions);t.localPosition=p;t.localRotation=q;t.gameObject.AddComponent<BoxCollider>().size=d;
            }
            private void B(Material m,float x,float y,float z,float w,float h,float l,string solid=null)
                =>Box(m,new Vector3(x,y,z),new Vector3(w,h,l),solid);
            private void RailX(float x,float z,float len)
            {
                B(glass,x,4.42f,z,len,.72f,.055f,"Balustrade");B(alloy,x,4.85f,z,len,.085f,.105f);
                for(float s=-len/2+.24f;s<len/2;s+=2.2f)B(joint,x+s,4.49f,z,.055f,.91f,.09f);
            }
            private void RailZ(float x,float z,float len)
            {
                B(glass,x,4.42f,z,.055f,.72f,len,"Balustrade");B(alloy,x,4.85f,z,.105f,.085f,len);
                for(float s=-len/2+.24f;s<len/2;s+=2.2f)B(joint,x,4.49f,z+s,.09f,.91f,.055f);
            }

            internal void Architecture()
            {
                // 32 x 24 m clear hall. Entrance and exit are literal openings in the walls.
                B(floor,0,-.17f,0,32.4f,.34f,24.4f,"Lower floor");
                B(stone,-16.24f,6,0,.48f,12,24.8f,"West gravity wall");
                B(stone,0,12.22f,0,32.9f,.44f,24.8f,"Gravity ceiling");
                for(int s=-1;s<=1;s+=2)
                {
                    B(stone,s*9.15f,6,-12.20f,13.7f,12,.40f,"Entrance return");
                    B(stone,s*9.15f,6,12.2f,13.7f,12,.4f,"Exit return");
                }
                B(stone,0,7.63f,-12.2f,4.64f,8.74f,.4f,"Entry lintel");
                B(stone,0,1.9f,12.2f,4.64f,3.8f,.4f,"Rear plinth");
                B(stone,0,9.71f,12.2f,4.64f,4.58f,.4f,"Exit lintel");
                Vestibule(-1,0);Vestibule(1,4);
                // Continuous side glazing: contact pane is transparent; no opaque collider renderer.
                var pane=PlaygroundSceneBuilder.Child("East structural glass",collisions);pane.position=new Vector3(16.22f,6,0);pane.gameObject.AddComponent<BoxCollider>().size=new Vector3(.3f,12,24.2f);
                for(int z=-12;z<=12;z+=3)B(ink,16.05f,6,z,.26f,12,.18f);
                for(float y=.18f;y<12;y+=3.8f)B(alloy,16.06f,y,0,.12f,.078f,24);
                B(ink,16,.20f,0,.38f,.40f,24);B(alloy,15.95f,11.8f,0,.35f,.40f,24);
                // The L-shaped gallery is accessible from the west and east floor ramps.
                B(floor,-13.7f,3.74f,5.08f,4.55f,.52f,10.16f,"West gallery");
                B(floor,0,3.74f,10.6f,32,.52f,2.8f,"North gallery");
                B(pale,-11.43f,3.61f,4.61f,.1f,.30f,9.22f);B(lamp,-11.43f,3.44f,4.61f,.07f,.05f,9.22f);
                B(pale,0,3.61f,9.19f,32,.30f,.10f);B(lamp,0,3.44f,9.19f,32,.05f,.07f);
                RailZ(-11.49f,4.56f,9.1f);RailX(.20f,9.31f,22.95f);
                Ramp(-13.68f,-9.6f,0);Ramp(13.45f,-.45f,9.2f);
                // Architectural rhythm; no piles of loose cover in the future projectile lanes.
                for(int z=-11;z<=11;z+=3)B(alloy,-15.99f,6,z,.024f,12,.028f);
                for(int x=-15;x<=15;x+=3){B(alloy,x,8,11.99f,.03f,7.9f,.024f);B(joint,x,.003f,0,.025f,.012f,24);}
                for(int z=-12;z<=12;z+=3)B(joint,0,.003f,z,32,.012f,.025f);
                for(int x=-12;x<=12;x+=8)for(int z=-9;z<=9;z+=6)
                {
                    B(ink,x,11.96f,z,1.2f,.11f,3.5f);B(lamp,x,11.88f,z,1.03f,.05f,3.30f);
                    for(int i=-1;i<=1;i++)B(alloy,x,11.84f,z+i*.84f,1.05f,.027f,.035f);
                }
                foreach(int s in new[]{-1,1})
                {
                    B(ink,7.6f*s,1.58f,11.86f,6.1f,2.74f,.31f);B(alloy,7.6f*s,2.95f,11.65f,6.18f,.09f,.12f);
                    for(int i=-2;i<=2;i++)
                    {
                        float x=7.6f*s+i*1.08f;B(glass,x,1.58f,11.65f,1.03f,2.43f,.12f);
                        for(int j=0;j<7;j++){B(joint,x, .62f+j*.29f,11.56f,.78f,.11f,.07f);B(cyan,x+.29f,.62f+j*.29f,11.51f,.11f,.036f,.02f);}
                    }
                    B(alloy,3.9f*s,.015f,3.7f,.06f,.018f,6.6f);
                    B(alloy,0,.015f,3.7f+3.3f*s,7.8f,.018f,.06f);
                    Box(pale,new Vector3(.33f*s,.026f,3.7f),new Vector3(.37f,.018f,1.6f),null,0,28);
                    for(int i=0;i<2;i++)Box(ink,new Vector3(-15.965f,7.95f,-6.7f+i*.65f),new Vector3(.035f,1.70f,.35f),null,-22);
                }
                // One cantilevered light bridge well above the arena, never overlapping the boss at spawn.
                B(ink,0,9.89f,-5.7f,31.9f,.38f,1.28f,"Inspection gantry");
                B(alloy,0,9.69f,-6.18f,31.8f,.09f,.11f);
                for(int i=-12;i<=12;i+=6)B(lamp,i,9.66f,-5.73f,3.15f,.05f,.23f);
                PlaygroundArt.Label(root,"M E R I D I A N     /     A U D I T   D I V I S I O N",
                    new Vector3(0,8.48f,11.93f),.28f,new Color(.12f,.18f,.25f));
                City();
                foreach(var pair in batches)
                {
                    var path=Art+pair.Key.name+" - hall mesh.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
                    mesh.name=Path.GetFileNameWithoutExtension(path);mesh.indexFormat=IndexFormat.UInt32;mesh.CombineMeshes(pair.Value.ToArray(),true,true);EditorUtility.SetDirty(mesh);
                    var t=PlaygroundSceneBuilder.Child(pair.Key.name,root);
                    t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=pair.Key;r.shadowCastingMode=ShadowCastingMode.Off;
                }
            }
            private void Ramp(float x,float z0,float z1)
            {
                var run=z1-z0;float a=-Mathf.Atan2(4,run)*Mathf.Rad2Deg;var len=Mathf.Sqrt(run*run+16);
                Box(floor,new Vector3(x,1.87f,(z0+z1)/2),new Vector3(3.35f,.26f,len), "Gallery incline",a);
                for(int i=1;i<16;i++)
                {
                    float f=i/16f;Box(alloy,new Vector3(x,4*f+.014f,Mathf.Lerp(z0,z1,f)),new Vector3(3.28f,.027f,.07f),null,a);
                }
                for(int s=-1;s<=1;s+=2)
                {
                    Box(alloy,new Vector3(x+1.6f*s,2.8f,(z0+z1)/2),new Vector3(.065f,.08f,len),null,a);
                    for(int i=0;i<=4;i++)B(ink,x+1.6f*s,4*i/4f+.40f,Mathf.Lerp(z0,z1,i/4f),.055f,.8f,.055f);
                }
            }
            private void Vestibule(int side,float y)
            {
                float z=14.1f*side;
                B(floor,0,y-.16f,z,4.66f,.32f,4.2f,"Vestibule floor");
                for(int s=-1;s<=1;s+=2){B(joint,2.38f*s,y+1.8f,z,.20f,3.6f,4.2f,"Vestibule jamb");B(alloy,2.28f*s,y+1.68f,11.94f*side,.11f,3.36f,.15f);}
                B(ink,0,y+1.75f,16.2f*side,4.8f,3.5f,.28f,"Inner security door");
                B(ink,0,y+3.61f,z,4.8f,.22f,4.2f,"Vestibule ceiling");
                B(lamp,0,y+3.41f,12.05f*side,3.82f,.06f,.13f);
                for(int i=0;i<3;i++)B(cyan,1.76f,y+2.10f-i*.15f,16f*side,.25f,.044f,.05f);
            }
            private void City()
            {
                // Three physical layers of buildings give true parallax through the glass.
                var dusk=Surface("H01 Skyline dusk","72869D",.07f,.44f,.14f);
                var middle=Surface("H01 Skyline middle","415975",.14f,.55f,.11f);
                var near=Surface("H01 Skyline near","273B52",.20f,.53f,.07f);
                var sky=Surface("H01 Winter horizon","99B2CA",0,.25f,.68f);
                var lit=Surface("H01 Occupied windows","D6CAAD",.08f,.45f,.7f);
                B(sky,77,18,0,.50f,108,170);
                var rng=new System.Random(27101);
                for(int layer=0;layer<3;layer++)
                {
                    var m=layer==0?near:layer==1?middle:dusk;
                    for(float z=-53;z<57;z+=4.4f+layer*1.1f)
                    {
                        float x=30+layer*14+(float)rng.NextDouble()*4, w=2.2f+(float)rng.NextDouble()*2.2f;
                        float h=4+(float)rng.NextDouble()*(11+layer*3); B(m,x,(h-20)/2,z,4,h+20,w);
                        B(m,x+.2f,h+.46f,z,3.25f,.92f,w*.72f);
                        if(rng.Next(3)==0)B(m,x+.4f,h+1.8f,z,.06f,2.7f,.06f);
                        if(layer==2)continue;
                        for(float y=-8;y<h-.5f;y+=1.05f)for(int c=-1;c<=1;c++)
                        {
                            if(rng.NextDouble()<.55f) continue;
                            B(rng.NextDouble()<.18f?lit:dusk,x-2.025f,y,z+c*w*.29f,.032f,.30f,.39f);
                        }
                    }
                }
            }
        }
    }
}
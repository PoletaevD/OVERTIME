using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Overtime.Tests
{
    // Import/EditMode smoke gate. Does not substitute for viewing a shot/reload/pickup in motion.
    public sealed class LegendarySkinIntakeTests
    {
        [Test] public void TenPrintsExistAndClaimDistinctShaderModes()
        {
            var ids=new HashSet<int>();
            foreach(WeaponSignature s in Enum.GetValues(typeof(WeaponSignature)))
                if(s!=WeaponSignature.None) Assert.That(ids.Add(LegendarySkinRig.Profile(s)),Is.True,s.ToString());
            Assert.That(ids,Is.EquivalentTo(Enumerable.Range(0,10)));
            Assert.That(LegendarySkinRig.Profile(WeaponSignature.None),Is.EqualTo(-1));
            foreach(var name in new[]{"MERIDIAN Signature Foil","MERIDIAN Signature Swatch"})
            {
                var shader=Resources.Load<Shader>(name);
                Assert.That(shader,Is.Not.Null,name);
                Assert.That(ShaderUtil.ShaderHasError(shader),Is.False,name);
            }
        }

        [TestCase((int)WeaponId.Directive,"Directive")]
        [TestCase((int)WeaponId.Compliance,"Compliance")]
        [TestCase((int)WeaponId.Termination,"Termination")]
        [TestCase((int)WeaponId.Deadline,"Deadline")]
        [TestCase((int)WeaponId.Micromanagement,"Arc04")]
        [TestCase((int)WeaponId.Restructuring,"Arc06")]
        [TestCase((int)WeaponId.ChainOfCommand,"Arc07")]
        [TestCase((int)WeaponId.Severance,"Arc09")]
        [TestCase((int)WeaponId.Overtime,"Arc13")]
        [TestCase((int)WeaponId.SeveranceMkII,"MK II")]
        public void ActualPickupGeometryHasCoatableBodyWithoutReplacingSourceMaterial(int value,string art)
        {
            var id=(WeaponId)value;
            var def=AssetDatabase.FindAssets("t:WeaponDefinition")
                .Select(g=>AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .First(d=>d!=null && d.Id==id);
            var root=new GameObject("QA");
            try
            {
                var model=new GameObject("World Model").transform;model.SetParent(root.transform,false);
                if(art.StartsWith("Arc",StringComparison.Ordinal))
                {
                    foreach(var part in FieldMesh.Read(art))FieldMesh.Draw(model,part,new MaterialPropertyBlock());
                }
                else
                {
                    var path=art=="MK II"?"Assets/Resources/Weapons/SeveranceMkII/SeveranceMkII.fbx"
                        :"Assets/Prefabs/Security Route/Loot/"+art+" World Pickup.prefab";
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    Assert.That(prefab,Is.Not.Null,path);Object.Instantiate(prefab,model,false);
                }
                var renderers=model.GetComponentsInChildren<MeshRenderer>(true);
                var originals=renderers.Select(r=>r.sharedMaterials).ToArray();
                var epic=new WeaponInstance(1023,def,WeaponRarity.Epic,Array.Empty<WeaponAffix>());
                LegendarySkinRig.Pickup(root.transform,epic,false);
                Assert.That(model.GetComponent<LegendarySkinRig>(),Is.Null);
                var legendary=new WeaponInstance(1024,def,WeaponRarity.Legendary,Array.Empty<WeaponAffix>());
                LegendarySkinRig.Pickup(root.transform,legendary,false);
                var rig=model.GetComponent<LegendarySkinRig>();Assert.That(rig,Is.Not.Null);
                Assert.That(rig.PlateCount,Is.InRange(1,4),id.ToString());
                for(int i=0;i<renderers.Length;i++)Assert.That(renderers[i].sharedMaterials,Is.EqualTo(originals[i]));
            }
            finally{ Object.DestroyImmediate(root); }
        }
    }
}

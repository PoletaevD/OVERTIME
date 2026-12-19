using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class SecurityAssetTests
    {
        [Test]
        public void DirectiveSightsRideTheCarriageAndFlashUsesTheEmitterSocket()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ARC-00 Directive Viewmodel.prefab");
            Assert.That(prefab, Is.Not.Null);
            var model = prefab.GetComponent<WeaponViewmodel>();
            Assert.That(model, Is.Not.Null);
            var parts = prefab.GetComponentsInChildren<Transform>(true);
            var frontSight = parts.Single(part => part.name == "ADS Front");
            var rearSight = parts.Single(part => part.name == "ADS Rear");
            var emitter = parts.Single(part => part.name == "Socket_Emitter");
            var bodyDetails = parts.Single(part => part.name == "BodyDetails_DarkMetal");
            var decals = parts.Where(part => part.name.StartsWith("MERIDIAN_ReferenceDecal_", StringComparison.Ordinal)).ToArray();
            var definition = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/ARC-00 Directive.asset");

            Assert.That(frontSight.IsChildOf(model.Slide), Is.True);
            Assert.That(rearSight.IsChildOf(model.Slide), Is.True);
            Assert.That(bodyDetails.IsChildOf(model.Slide), Is.False);
            Assert.That(decals, Has.Length.EqualTo(2));
            foreach (var decal in decals)
            {
                Assert.That(decal.IsChildOf(model.Slide), Is.True);
                Assert.That(decal.GetComponent<Renderer>().sharedMaterial.IsKeywordEnabled("_ALPHATEST_ON"), Is.True);
            }
            Assert.That(emitter.IsChildOf(model.Slide), Is.False);
            Assert.That(emitter.position.z, Is.GreaterThan(frontSight.position.z));
            Assert.That(model.Flash.parent, Is.SameAs(emitter));
            Assert.That(model.Flash.localPosition.sqrMagnitude, Is.LessThan(0.000001f));
            Assert.That(Vector3.Dot(model.Flash.forward, prefab.transform.forward), Is.GreaterThan(0.999f));
            Assert.That(Vector3.Distance(frontSight.position, prefab.transform.TransformPoint(definition.Aim.FrontSight)), Is.LessThan(0.0001f));
            Assert.That(Vector3.Distance(rearSight.position, prefab.transform.TransformPoint(definition.Aim.RearSight)), Is.LessThan(0.0001f));
            Assert.That(model.ChargeRails, Is.Not.Empty);
            foreach (var guide in model.ChargeRails)
            {
                var material = guide.sharedMaterial;
                Assert.That(material.IsKeywordEnabled("_EMISSION"), Is.True, guide.name);
                Assert.That(material.GetTexture("_EmissionMap"), Is.Not.Null, guide.name);
                Assert.That(model.BoostEmission.maxColorComponent, Is.GreaterThan(material.GetColor("_EmissionColor").maxColorComponent));
            }
        }

        [TestCase("Security Unit", (int)SecurityEnemyKind.Guard, 70)]
        [TestCase("Surveillance Drone", (int)SecurityEnemyKind.Drone, 45)]
        [TestCase("Laser Auditor", (int)SecurityEnemyKind.Auditor, 90)]
        public void EnemyPrefabContainsItsHealthHitboxesAndPresentation(string name, int kind, int maximum)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Security/{name}.prefab");
            Assert.That(root, Is.Not.Null);
            var enemy = root.GetComponent<SecurityEnemy>();
            var presentation = root.GetComponent<SecurityEnemyPresentation>();
            Assert.That(enemy, Is.Not.Null);
            Assert.That(presentation, Is.Not.Null);
            Assert.That(enemy.Health, Is.SameAs(root.GetComponent<CombatHealth>()));
            Assert.That(enemy.Health.Maximum, Is.EqualTo(maximum));
            Assert.That((int)enemy.Kind, Is.EqualTo(kind));
            Assert.That(enemy.Body.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("Security Enemy")));

            var visual = new SerializedObject(presentation);
            foreach (var field in new[] { "_model", "_rupture", "_shell" })
            {
                Assert.That(visual.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
            }

            var armor = (Renderer)visual.FindProperty("_shell").objectReferenceValue;
            if (enemy.Kind == SecurityEnemyKind.Guard)
            {
                Assert.That(armor, Is.TypeOf<SkinnedMeshRenderer>());
                var rig = enemy.GetComponentInChildren<SecurityGuardRig>();
                Assert.That(presentation.GuardRig, Is.SameAs(rig));
                var rigData = new SerializedObject(rig);
                var animator = (Animator)rigData.FindProperty("_animator").objectReferenceValue;
                Assert.That(animator.avatar.isHuman, Is.True);
                Assert.That(animator.applyRootMotion, Is.False);
                Assert.That(rig.WeaponCount, Is.EqualTo(3));
                CollectionAssert.AreEquivalent(new[] { WeaponId.Directive, WeaponId.Compliance, WeaponId.Termination },
                    Enumerable.Range(0, rig.WeaponCount).Select(index => rig.Weapon(index).Id));
                var loadout = rigData.FindProperty("_loadout");
                for (var index = 0; index < loadout.arraySize; index++)
                {
                    var mount = loadout.GetArrayElementAtIndex(index);
                    var weapon = (Transform)mount.FindPropertyRelative("Root").objectReferenceValue;
                    var muzzle = (Transform)mount.FindPropertyRelative("Muzzle").objectReferenceValue;
                    Assert.That(muzzle.IsChildOf(weapon), Is.True);
                    Assert.That(Vector3.Dot(muzzle.forward, weapon.forward), Is.GreaterThan(0.999f));
                    foreach (var field in new[] { "TriggerHand", "SupportHand", "ReloadHand" })
                    {
                        var target = (Transform)mount.FindPropertyRelative(field).objectReferenceValue;
                        Assert.That(target.parent, Is.SameAs(weapon), field);
                    }
                }
                return;
            }

            foreach (var field in new[] { "_aimPivot", "_recoilPivot", "_wreck", "_lens" })
            {
                Assert.That(visual.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
            }
            Assert.That(armor.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(24));
            if (enemy.Kind == SecurityEnemyKind.Auditor)
            {
                Assert.That(visual.FindProperty("_beam").objectReferenceValue, Is.Not.Null);
                Assert.That(new SerializedObject(enemy).FindProperty("_weakPoint").objectReferenceValue, Is.Not.Null);
            }
        }

        [Test]
        public void SecurityPlaygroundIsEnabledAlongsideAllPreviousPlaygrounds()
        {
            foreach (var name in new[] { "Gravity Playground", "Temporal Playground", "Combat Playground", "Security Playground" })
            {
                var path = $"Assets/Scenes/{name}.unity";
                Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), Is.Not.Null);
                Assert.That(Array.Exists(EditorBuildSettings.scenes, scene => scene.path == path && scene.enabled), Is.True, path);
            }
        }
    }
}

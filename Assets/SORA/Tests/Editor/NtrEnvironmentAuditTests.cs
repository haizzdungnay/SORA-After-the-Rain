using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Sora.AfterTheRain.Demo.Tests
{
    public sealed class NtrEnvironmentAuditTests
    {
        private const string StagingAssetRoot = "Assets/SORA/Environment/LocalImported/NTRMaster";
        private static readonly string[] ProhibitedExtensions =
        {
            ".cs", ".dll", ".so", ".dylib", ".asmdef", ".unity", ".shader"
        };

        [Test]
        public void LocalStagingContainsNoSourceScriptsOrPlugins()
        {
            string fullPath = Path.GetFullPath(StagingAssetRoot);
            if (!Directory.Exists(fullPath))
                Assert.Pass("Local NTR environment staging directory does not exist yet.");

            string[] leaks = Directory.EnumerateFiles(fullPath, "*", SearchOption.AllDirectories)
                .Where(path => ProhibitedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                .ToArray();

            Assert.That(leaks, Is.Empty, "Source scripts, plugins, shaders or scenes must never enter SORA staging.");
        }

        [Test]
        public void V05RemainsOnlyReplacementOverlayAndV06RemainsAdditive()
        {
            TextAsset colliders = Resources.Load<TextAsset>("SoraCity/V05_COLLIDERS");
            Assert.That(colliders, Is.Not.Null);
            Assert.That(colliders.text.Split(new[] { "\"id\"" }, StringSplitOptions.None).Length - 1, Is.EqualTo(122));

            var ownerObject = new GameObject("NTR audit owner");
            var world = new GameObject("NTR audit world");
            try
            {
                var owner = ownerObject.AddComponent<SoraDemoCore>();
                Assert.That(SoraCityRuntimeWorld.TryBuild(world.transform, owner), Is.True);

                Transform city = world.transform.Find("SORA_CITY_V05_REAL_ASSETS - 9 blocks - 42 Kenney vehicles");
                Assert.That(city, Is.Not.Null);

                Transform[] children = city.Cast<Transform>().ToArray();
                Assert.That(children.Count(t => t.name.StartsWith("V05 ", StringComparison.Ordinal)), Is.EqualTo(1));
                Assert.That(children.Count(t => t.name.StartsWith("V06 ", StringComparison.Ordinal)), Is.EqualTo(1));
                Assert.That(children.Count(t => t.name.StartsWith("V04", StringComparison.Ordinal)), Is.Zero);
                Transform collisions = children.FirstOrDefault(
                    t => t.name == "REAL CITY COLLISIONS - 60 buildings / 42 cars / 4 walls / 16 ends");
                Assert.That(collisions, Is.Not.Null);
                int proxyCount = collisions.Cast<Transform>()
                    .Count(t => t.name != "Continuous safety floor under 171m map");
                Assert.That(proxyCount, Is.EqualTo(122));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(world);
                UnityEngine.Object.DestroyImmediate(ownerObject);
            }
        }

        [Test]
        public void SoraMartAndPosAnchorsRemainUnique()
        {
            var root = new GameObject("NTR audit store uniqueness");
            try
            {
                var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                marker.transform.SetParent(root.transform, false);
                var register = marker.AddComponent<SoraInteractable>();
                register.kind = InteractKind.Register;

                Assert.That(SoraMartVisuals.TryBuild(root.transform), Is.True);

                int storeRoots = root.transform.Cast<Transform>().Count(t => t.name == SoraMartVisuals.RootName);
                int registerAnchors = root.GetComponentsInChildren<SoraInteractable>(true)
                    .Count(item => item.kind == InteractKind.Register);

                Assert.That(storeRoots, Is.EqualTo(1));
                Assert.That(registerAnchors, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StagedNtrEnvironmentPrefabsUseUrpLitWithoutColliders()
        {
            string prefabFolder = StagingAssetRoot + "/Prefabs";
            if (!AssetDatabase.IsValidFolder(prefabFolder))
                Assert.Ignore("Local NTR environment staging not populated yet.");

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { prefabFolder });
            Assert.That(guids.Length, Is.GreaterThanOrEqualTo(10));

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(prefab, Is.Not.Null, "Failed to load staged prefab: " + path);
                Assert.That(prefab.name, Does.StartWith("NTR_VS"), "Staged prefab must carry a source ID: " + path);
                Assert.That(prefab.GetComponentsInChildren<Collider>(true), Is.Empty,
                    "Staged environment prop must remain collider-free: " + path);

                MeshRenderer[] renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
                Assert.That(renderers, Is.Not.Empty, "Missing MeshRenderer on staged prefab: " + path);
                foreach (MeshRenderer renderer in renderers)
                {
                    Assert.That(renderer.sharedMaterials, Is.Not.Empty, path);
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        Assert.That(material, Is.Not.Null, path);
                        Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"), path);
                        Assert.That(material.shader.isSupported, Is.True, path);
                        Assert.That(material.GetTexture("_BaseMap"), Is.Not.Null, path + " missing _BaseMap on " + material.name);
                    }
                }
            }
        }

        [Test]
        public void RuntimeWorldFallsBackCleanlyWhenLocalNtrOverrideDisabled()
        {
            bool prev = SoraNtrRuntimeDistrict.AllowLocalOverride;
            var ownerObject = new GameObject("NTR fallback test owner");
            var world = new GameObject("NTR fallback test world");
            try
            {
                SoraNtrRuntimeDistrict.AllowLocalOverride = false;
                var owner = ownerObject.AddComponent<SoraDemoCore>();
                Assert.That(SoraCityRuntimeWorld.TryBuild(world.transform, owner), Is.True);

                Transform city = world.transform.Find("SORA_CITY_V05_REAL_ASSETS - 9 blocks - 42 Kenney vehicles");
                Assert.That(city, Is.Not.Null);
                Assert.That(city.Find(SoraNtrRuntimeDistrict.RootName), Is.Null);
                var portable = city.Find("SORA Three.js District");
                Assert.That(portable, Is.Not.Null, "The authored alley kit must work without local imports.");
                Assert.That(portable.Cast<Transform>().Count(t => t.name.Contains("_Lot_")), Is.EqualTo(75));
                Assert.That(portable.Cast<Transform>().Count(t => t.name == "Car"), Is.EqualTo(3));
                Assert.That(portable.Cast<Transform>().Count(t => t.name == "WireSpan"), Is.EqualTo(112));
                var kit = Resources.LoadAll<GameObject>("Alley/Prefabs");
                Assert.That(kit.Length, Is.GreaterThanOrEqualTo(35));
                foreach (var prefab in kit)
                {
                    Assert.That(prefab.GetComponentsInChildren<Collider>(), Is.Empty, prefab.name);
                    var meshes = prefab.GetComponentsInChildren<MeshFilter>();
                    Assert.That(meshes, Is.Not.Empty, prefab.name);
                    foreach (var mesh in meshes)
                    {
                        Assert.That(mesh.sharedMesh, Is.Not.Null, prefab.name);
                        Assert.That(mesh.GetComponent<Renderer>().sharedMaterial, Is.Not.Null, prefab.name);
                    }
                }
                Assert.That(city.GetComponentsInChildren<MeshCollider>()
                    .Count(m => m.name.StartsWith("V04/ASPHALT/")), Is.EqualTo(15));

                int enabledCityRenderers = city.GetComponentsInChildren<MeshRenderer>(true).Count(r => r.enabled);
                Assert.That(enabledCityRenderers, Is.GreaterThan(50));

                Transform collisions = city.Cast<Transform>()
                    .FirstOrDefault(t => t.name == "REAL CITY COLLISIONS - 60 buildings / 42 cars / 4 walls / 16 ends");
                Assert.That(collisions, Is.Not.Null);
                Assert.That(collisions.Cast<Transform>().Count(t => t.name != "Continuous safety floor under 171m map"), Is.EqualTo(122));
            }
            finally
            {
                SoraNtrRuntimeDistrict.AllowLocalOverride = prev;
                UnityEngine.Object.DestroyImmediate(world);
                UnityEngine.Object.DestroyImmediate(ownerObject);
            }
        }

        [Test]
        public void RuntimeWorldAppliesLocalNtrDistrictWithoutBreakingCollisionsOrVehicles()
        {
            if (!SoraNtrRuntimeDistrict.IsAvailable())
                Assert.Ignore("Local NTR runtime kit not staged in Resources/SoraNtrEnvironment yet.");

            bool prev = SoraNtrRuntimeDistrict.AllowLocalOverride;
            var ownerObject = new GameObject("NTR runtime test owner");
            var world = new GameObject("NTR runtime test world");
            try
            {
                SoraNtrRuntimeDistrict.AllowLocalOverride = true;
                var owner = ownerObject.AddComponent<SoraDemoCore>();
                Assert.That(SoraCityRuntimeWorld.TryBuild(world.transform, owner), Is.True);

                Transform city = world.transform.Find("SORA_CITY_V05_REAL_ASSETS - 9 blocks - 42 Kenney vehicles");
                Assert.That(city, Is.Not.Null);

                Transform district = city.Find(SoraNtrRuntimeDistrict.RootName);
                Assert.That(district, Is.Not.Null, "Local NTR district root should be mounted under city.");
                Assert.That(district.childCount, Is.GreaterThanOrEqualTo(100));

                int buildings = district.Cast<Transform>()
                    .Count(t => t.name.Contains("_Lot_"));
                Assert.That(buildings, Is.GreaterThanOrEqualTo(75));

                Transform v02 = city.Find("V02 original building collisions");
                Assert.That(v02, Is.Not.Null);
                Assert.That(v02.childCount, Is.EqualTo(15));

                Transform collisions = city.Cast<Transform>()
                    .FirstOrDefault(t => t.name == "REAL CITY COLLISIONS - 60 buildings / 42 cars / 4 walls / 16 ends");
                Assert.That(collisions, Is.Not.Null);
                Assert.That(collisions.Cast<Transform>().Count(t => t.name != "Continuous safety floor under 171m map"), Is.EqualTo(122));

                MeshRenderer[] cityRenderers = city.GetComponentsInChildren<MeshRenderer>(true);
                int enabledVehicles = cityRenderers
                    .Where(r => r.enabled && r.name.StartsWith("V05/KENNEY_CAR/", StringComparison.Ordinal))
                    .Select(r =>
                    {
                        string[] parts = r.name.Split('/');
                        return parts.Length >= 3 ? parts[2] : r.name;
                    })
                    .Distinct()
                    .Count();
                Assert.That(enabledVehicles, Is.EqualTo(42));

                MeshRenderer[] ntrRenderers = district.GetComponentsInChildren<MeshRenderer>(true);
                Assert.That(ntrRenderers, Is.Not.Empty);
                foreach (MeshRenderer mr in ntrRenderers)
                {
                    Assert.That(mr.enabled, Is.True);
                    Assert.That(mr.sharedMaterials, Is.Not.Empty);
                    foreach (Material mat in mr.sharedMaterials)
                    {
                        Assert.That(mat, Is.Not.Null, "Null material on " + mr.name);
                        Assert.That(mat.shader.isSupported, Is.True, "Unsupported shader on " + mr.name);
                    }
                }
            }
            finally
            {
                SoraNtrRuntimeDistrict.AllowLocalOverride = prev;
                UnityEngine.Object.DestroyImmediate(world);
                UnityEngine.Object.DestroyImmediate(ownerObject);
            }
        }
    }
}

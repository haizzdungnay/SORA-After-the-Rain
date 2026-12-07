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
    }
}

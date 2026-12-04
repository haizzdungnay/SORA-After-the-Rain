using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sora.AfterTheRain.Demo.Tests
{
    public sealed class DemoSceneTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void OutsideUmbrellaRackIsReachableAndKeepsTheDoorwayClear(bool authoredArt)
        {
            var root = new GameObject("Rack placement test");
            var core = root.AddComponent<SoraDemoCore>();
            var worldType = typeof(SoraDemoWorld);
            var fields = new[] { "world", "game", "metal" }.Select(name => worldType.GetField(name,
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)).ToArray();
            var previous = fields.Select(f => f.GetValue(null)).ToArray();
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            try
            {
                fields[0].SetValue(null, root.transform);
                fields[1].SetValue(null, core);
                fields[2].SetValue(null, material);
                if (authoredArt) Assert.That(SoraMartVisuals.TryBuild(root.transform), Is.True);
                worldType.GetMethod("SetupUmbrellaStand", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, null);
                var rack = core.Interactables.Single(t => t.kind == InteractKind.UmbrellaStand);
                Assert.That(rack.transform.position.z, Is.LessThan(-5.5f));
                var renderers = root.GetComponentsInChildren<Renderer>().Where(r => r.name == "Umbrella stand" ||
                    r.name.StartsWith("IMPORTED | umbrella_stand | ")).ToArray();
                Assert.That(renderers, Is.Not.Empty);
                Assert.That(renderers.All(r => r.enabled && r.bounds.center.z < -5.5f), Is.True);
                Physics.SyncTransforms();
                foreach (var point in new[] { new Vector3(-1.9f, 0, -7.35f), new Vector3(0, 0, -6.15f) })
                    Assert.That(Physics.OverlapCapsule(point + Vector3.up * .32f, point + Vector3.up * 1.55f, .28f),
                        Is.Empty, "Rack approach and central entrance must remain walkable.");
            }
            finally
            {
                for (int i = 0; i < fields.Length; i++) fields[i].SetValue(null, previous[i]);
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void AuthoredStoreRetainsInteractionColliderAndHasTransparentGlassAndRoofShelter()
        {
            var root = new GameObject("Store art regression");
            try
            {
                var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                marker.transform.SetParent(root.transform, false);
                var register = marker.AddComponent<SoraInteractable>();
                register.kind = InteractKind.Register;
                var oldShelf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                oldShelf.name = "Grocery shelf base";
                oldShelf.transform.SetParent(root.transform, false);
                var lamp = new GameObject("Warm store lamp 0").AddComponent<Light>();
                lamp.transform.SetParent(root.transform, false);
                Assert.That(SoraMartVisuals.TryBuild(root.transform), Is.True);
                Assert.That(lamp.isActiveAndEnabled && lamp.range > lamp.transform.localPosition.y, Is.True,
                    "Ceiling fixture must reach the store floor.");
                Assert.That(lamp.transform.localPosition.y, Is.LessThan(3.0f), "Store light must be below the acoustic ceiling.");
                Assert.That(oldShelf.GetComponent<Collider>().enabled, Is.False, "Old wide shelf collider must be disabled.");
                Assert.That(marker.GetComponent<Renderer>().enabled, Is.False);
                Assert.That(marker.GetComponent<Collider>().enabled, Is.True);
                Assert.That(root.GetComponentsInChildren<SoraInteractable>(), Has.Length.EqualTo(1));
                var store = root.transform.Find(SoraMartVisuals.RootName);
                Assert.That(store, Is.Not.Null);
                Assert.That(store.localPosition, Is.EqualTo(Vector3.zero));
                Assert.That(store.localScale, Is.EqualTo(Vector3.one));
                var materials = store.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials).ToArray();
                Assert.That(materials.All(m => m != null && m.shader.isSupported), Is.True);
                Assert.That(materials.Any(m => m.name.Contains("clear storefront glass") && m.renderQueue >= 3000), Is.True);
                Assert.That(store.Find("Store roof shelter").GetComponent<BoxCollider>().bounds.Contains(new Vector3(0, 4.4f, 0)), Is.True);
                Assert.That(store.Find("Store canopy shelter").GetComponent<BoxCollider>().bounds.Contains(new Vector3(0, 3.83f, -6)), Is.True);
                Assert.That(store.GetComponentsInChildren<BoxCollider>().Any(c =>
                    c.bounds.Contains(new Vector3(0, 1, -5.25f))), Is.False, "Doorway must remain clear.");
                var renderers = store.GetComponentsInChildren<MeshRenderer>();
                foreach (string source in new[] { "gondola", "endcap", "checkout", "back_fixture", "pos", "stock_shelf", "goods",
                    "chilled_food", "bakery_rack", "magazine_rack", "basket_stack", "hot_food", "microwave",
                    "coffee_brewer", "card_reader", "receipt_printer", "scanner", "register_console", "cash_tray", "packaged_goods" })
                    Assert.That(renderers.Any(r => r.name.StartsWith("IMPORTED | " + source + " | ")), Is.True,
                        "Imported source missing from the actual runtime GLB: " + source);
                var packaged = renderers.Where(r => r.name.StartsWith("IMPORTED | packaged_goods | "))
                    .SelectMany(r => r.sharedMaterials).Distinct().ToArray();
                Assert.That(packaged.Length, Is.InRange(10, 24), "Shared retail atlases must not create one material per product.");
                Assert.That(packaged.All(m => m.GetTexturePropertyNames().Any(property =>
                    m.GetTexture(property) != null && m.GetTexture(property).width > 4)), Is.True,
                    "Retail packaging must retain actual source textures.");
                Assert.That(store.GetComponentsInChildren<MeshCollider>().Length, Is.GreaterThan(12));
                Physics.SyncTransforms();
                Assert.That(Physics.SphereCast(new Vector3(0, 1.75f, -2), .18f, Vector3.up, out var ceilingHit, 3), Is.True);
                Assert.That(ceilingHit.collider.name, Is.EqualTo("Interior ceiling shelter"), "Camera must stop below the visible ceiling.");
                for (int z = -5; z <= 4; z++)
                    Assert.That(Physics.OverlapCapsule(new Vector3(0, .32f, z), new Vector3(0, 1.55f, z), .28f)
                        .Any(c => c.transform.IsChildOf(store)), Is.False, "Blocked main aisle at z=" + z);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PlayableSceneContainsOneEnabledBootstrapAndIsInBuild()
        {
            const string path = "Assets/SORA/Scenes/SORA_Prototype.unity";
            Assert.That(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path), Is.True);
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedForTest = !scene.isLoaded;
            if (openedForTest) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var cores = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<SoraDemoCore>(true)).ToArray();
                Assert.That(cores.Length, Is.EqualTo(1));
                Assert.That(cores[0].isActiveAndEnabled, Is.True);
            }
            finally
            {
                if (openedForTest) EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void SelectiveStoreShadowsAvoidAllPointLightsAndKeepGlassNonCasting()
        {
            var root = new GameObject("Store shadow policy test");
            try
            {
                var lamps = new Light[6];
                for (int i = 0; i < lamps.Length; i++)
                {
                    lamps[i] = new GameObject("Warm store lamp " + i).AddComponent<Light>();
                    lamps[i].transform.SetParent(root.transform, false);
                }
                var neon = new GameObject("Front neon").AddComponent<Light>();
                neon.transform.SetParent(root.transform, false);

                Assert.That(SoraMartVisuals.TryBuild(root.transform), Is.True);
                Assert.That(lamps.Count(l => l.shadows == LightShadows.Soft), Is.EqualTo(1),
                    "Enable soft shadow on one key store lamp only, not all six point lights.");
                Assert.That(lamps[1].shadows, Is.EqualTo(LightShadows.Soft));
                Assert.That(neon.shadows, Is.EqualTo(LightShadows.None));

                var spill = root.GetComponentsInChildren<Light>().Single(l => l.name == "SORA storefront rain spill");
                Assert.That(spill.shadows, Is.EqualTo(LightShadows.Soft));

                var store = root.transform.Find(SoraMartVisuals.RootName);
                var renderers = store.GetComponentsInChildren<MeshRenderer>();
                var glass = renderers.Where(r => r.sharedMaterials.Length > 0 &&
                    r.sharedMaterials.All(m => m != null && m.renderQueue >= 3000)).ToArray();
                Assert.That(glass, Is.Not.Empty);
                Assert.That(glass.All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off), Is.True);

                var roof = renderers.Single(r => r.name == "SORA MART | SORA | acoustic ceiling");
                var ceiling = renderers.Single(r => r.name == "SORA MART | SORA | interior acoustic panels");
                Assert.That(roof.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.TwoSided));
                Assert.That(ceiling.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.TwoSided));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}

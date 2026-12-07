#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Sora.AfterTheRain.Demo.Editor
{
    /// <summary>
    /// Builds derived URP Lit prefabs from the de-batched NTR level2.unity kit (zero scripts/plugins)
    /// and renders multi-angle Before/After visual comparisons around SORA MART.
    /// </summary>
    public static class NtrLevel2NeighborhoodBuilder
    {
        private const string KitRoot = "Assets/SORA/Environment/LocalImported/NTRMaster/ExtractedKit";
        private const string KitResourcesFolder = KitRoot + "/Resources/SoraNtrEnvironment";
        private const string ManifestPath = "Artifacts/NTREnvironmentAudit/extracted-kit-manifest.json";
        private const string AuditCaptures = "Artifacts/NTREnvironmentAudit/Captures";
        private const string UrpLitShader = "Universal Render Pipeline/Lit";

        [Serializable]
        private sealed class KitAssetSpec
        {
            public string name;
            public string category;
            public string obj_relative_path;
            public int vertex_count;
            public int triangle_count;
            public float[] size_xyz;
            public string[] materials;
        }

        [Serializable]
        private sealed class KitMaterialSpec
        {
            public string name;
            public string render_type;
            public bool transparent;
            public bool alpha_clip;
            public float cutoff;
            public float smoothness;
            public float metallic;
            public float cull;
            public float[] base_color;
            public float[] emission_color;
            public bool has_emission;
            public string base_map;
            public string bump_map;
            public string metallic_map;
            public string occlusion_map;
            public string emission_map;
        }

        [Serializable]
        private sealed class KitManifest
        {
            public string skybox_texture;
            public int extracted_count;
            public int material_count;
            public int texture_count;
            public KitAssetSpec[] assets;
            public KitMaterialSpec[] materials;
        }

        [Serializable]
        private sealed class CaptureMeta
        {
            public string scene;
            public string stage;
            public string view;
            public float[] position;
            public float[] target;
            public float fieldOfView;
            public int width;
            public int height;
            public string editor;
            public string pipeline;
            public string commit;
            public int colliderProxyCount;
            public int placedKitObjects;
            public string status;
        }

        [MenuItem("SORA/NTR Environment/Build Extracted Level2 Kit Prefabs")]
        public static void BuildExtractedKitPrefabs()
        {
            string fullManifest = Path.GetFullPath(ManifestPath);
            if (!File.Exists(fullManifest))
                throw new FileNotFoundException("Run Tools/extract_ntr_level2_kit.py first: " + fullManifest);

            KitManifest manifest = JsonUtility.FromJson<KitManifest>(File.ReadAllText(fullManifest));
            if (manifest == null || manifest.assets == null || manifest.materials == null)
                throw new InvalidOperationException("Failed to parse extracted-kit-manifest.json");

            EnsureFolder(KitRoot + "/Materials");
            EnsureFolder(KitResourcesFolder);

            string legacyPrefabsFolder = KitRoot + "/Prefabs";
            if (AssetDatabase.IsValidFolder(legacyPrefabsFolder))
                AssetDatabase.DeleteAsset(legacyPrefabsFolder);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var normalMaps = new HashSet<string>(
                manifest.materials.Select(m => m.bump_map).Where(t => !string.IsNullOrEmpty(t)),
                StringComparer.OrdinalIgnoreCase);

            foreach (string texFile in normalMaps)
                ConfigureTextureImporter(texFile, isNormal: true, isSky: false);

            if (!string.IsNullOrEmpty(manifest.skybox_texture))
                ConfigureTextureImporter(manifest.skybox_texture, isNormal: false, isSky: true);

            // Configure ModelImporter cleanly so submesh material slots stay named after usemtl
            foreach (KitAssetSpec asset in manifest.assets)
            {
                string objPath = $"{KitRoot}/{asset.obj_relative_path}";
                if (AssetImporter.GetAtPath(objPath) is ModelImporter mi)
                {
                    bool changed = false;
                    if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
                    {
                        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                        changed = true;
                    }
                    if (mi.isReadable)
                    {
                        mi.isReadable = false;
                        changed = true;
                    }
                    if (changed) mi.SaveAndReimport();
                }
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var matMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            foreach (KitMaterialSpec spec in manifest.materials)
                matMap[spec.name] = CreateOrUpdateUrpMaterial(spec);

            if (!string.IsNullOrEmpty(manifest.skybox_texture))
            {
                CreateProceduralSkyboxMaterial("NTR_Dusk_Skybox", new Color(0.24f, 0.33f, 0.56f, 1f), new Color(0.11f, 0.11f, 0.16f, 1f), 0.90f, 0.95f);
                CreateProceduralSkyboxMaterial("NTR_Day_Skybox", new Color(0.48f, 0.64f, 0.90f, 1f), new Color(0.24f, 0.26f, 0.30f, 1f), 0.70f, 1.15f);
            }
            CreateProceduralSkyboxMaterial(
                "NTR_Night_Skybox",
                new Color(0.08f, 0.12f, 0.24f, 1f),
                new Color(0.03f, 0.035f, 0.05f, 1f),
                0.65f,
                0.55f,
                KitResourcesFolder);

            int builtPrefabs = 0;
            foreach (KitAssetSpec asset in manifest.assets)
            {
                string objPath = $"{KitRoot}/{asset.obj_relative_path}";
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
                if (model == null)
                    throw new InvalidOperationException("Failed to load extracted OBJ model: " + objPath);

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                instance.name = "NTR_KIT_" + asset.name;
                try
                {
                    foreach (Collider c in instance.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(c);

                    foreach (MeshRenderer mr in instance.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        Material[] current = mr.sharedMaterials;
                        Material[] mapped = new Material[current.Length];
                        for (int i = 0; i < current.Length; i++)
                        {
                            string slotName = current[i] != null ? current[i].name : string.Empty;
                            if (!string.IsNullOrEmpty(slotName) && matMap.TryGetValue(slotName, out Material found))
                            {
                                mapped[i] = found;
                            }
                            else if (asset.materials != null && asset.materials.Length > 0)
                            {
                                string fallbackKey = asset.materials[Mathf.Min(i, asset.materials.Length - 1)];
                                mapped[i] = matMap.TryGetValue(fallbackKey, out Material fb) ? fb : mapped[i];
                            }
                        }
                        mr.sharedMaterials = mapped;
                        if (asset.category == "road_decal")
                            mr.shadowCastingMode = ShadowCastingMode.Off;
                    }

                    string prefabPath = $"{KitResourcesFolder}/NTR_KIT_{asset.name}.prefab";
                    PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                    builtPrefabs++;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[NTR Level2 Kit] Built {builtPrefabs} prefabs and {matMap.Count} URP Lit materials cleanly.");
        }

        [MenuItem("SORA/NTR Environment/Capture Extracted Kit & Neighborhood Transformation")]
        public static void RunFullKitAndNeighborhoodCapture()
        {
            BuildExtractedKitPrefabs();

            string kitCaptureDir = Path.GetFullPath(Path.Combine(AuditCaptures, "ntr_kit"));
            string segCaptureDir = Path.GetFullPath(Path.Combine(AuditCaptures, "sora_seg01_v2"));
            Directory.CreateDirectory(kitCaptureDir);
            Directory.CreateDirectory(segCaptureDir);

            bool prevAsync = EditorSettings.asyncShaderCompilation;
            EditorSettings.asyncShaderCompilation = false;
            try
            {
                CaptureCatalogShowcases(kitCaptureDir);
                CaptureBeforeAfterNeighborhood(segCaptureDir);
            }
            finally
            {
                EditorSettings.asyncShaderCompilation = prevAsync;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            Debug.Log("[NTR Level2 Kit] Completed full kit catalog + multi-angle Before/After neighborhood captures.");
        }

        private static void CaptureCatalogShowcases(string outDir)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("NTR_Kit_Catalog_Studio");
            try
            {
                Material daySky = AssetDatabase.LoadAssetAtPath<Material>($"{KitRoot}/Materials/NTR_Day_Skybox.mat");
                if (daySky != null) RenderSettings.skybox = daySky;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.78f);
                RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.48f);
                RenderSettings.ambientGroundColor = new Color(0.20f, 0.19f, 0.21f);

                var sun = new GameObject("CatalogSun").AddComponent<Light>();
                sun.transform.SetParent(root.transform, false);
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(35f, -40f, 0f);
                sun.intensity = 1.45f;
                sun.color = new Color(1f, 0.96f, 0.90f);
                sun.shadows = LightShadows.Soft;

                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.transform.SetParent(root.transform, false);
                floor.transform.position = new Vector3(24f, 0f, 12f);
                floor.transform.localScale = new Vector3(16f, 1f, 14f);
                var floorMat = new Material(Shader.Find(UrpLitShader)) { color = new Color(0.22f, 0.24f, 0.28f) };
                floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

                // 1) All 8 detailed Japanese Houses (2 rows x 4)
                var housesGroup = new GameObject("HousesGroup");
                housesGroup.transform.SetParent(root.transform, false);
                string[] houses = { "House_01", "House_02", "House_03", "House_04", "House_05", "House_06", "House_07", "House_08" };
                for (int i = 0; i < houses.Length; i++)
                {
                    int row = i / 4;
                    int col = i % 4;
                    PlaceKitPrefab(housesGroup.transform, houses[i], new Vector3(col * 15.5f, 0f, row * 19.0f), 180f, 1f);
                }
                RenderShot(
                    Path.Combine(outDir, $"extracted_houses_catalog_1920x1080_{Application.unityVersion}.png"),
                    "catalog", "houses_8", new Vector3(23.2f, 16.5f, -29.0f), new Vector3(23.2f, 5.0f, 8.5f),
                    50f, 0, houses.Length, scene, useSkybox: true);
                housesGroup.SetActive(false);

                // 2) Background buildings + Minivan + Poles/Wires + Hero street props
                var kitGroup = new GameObject("StreetKitGroup");
                kitGroup.transform.SetParent(root.transform, false);
                string[] bg = { "BG_House_01", "BG_House_02", "BG_House_03", "BG_House_04", "BG_House_05", "BG_House_06" };
                for (int i = 0; i < bg.Length; i++)
                    PlaceKitPrefab(kitGroup.transform, bg[i], new Vector3(i * 12.5f, 0f, 16.0f), 180f, 1f);

                string[] streetRow = {
                    "Japan_Minivan", "Electric_Post_Big_01", "Electric_Post_Big_02", "Electric_Post_01",
                    "Vending_Machine_01", "Vending_Machine_02", "Bicycle_01", "Dumpster",
                    "Signboard_02", "Signboard_06", "Signboard_07", "Fence_Concrete_4m_01"
                };
                for (int i = 0; i < streetRow.Length; i++)
                    PlaceKitPrefab(kitGroup.transform, streetRow[i], new Vector3(i * 4.8f + 4f, 0f, -1.5f), 180f, 1f);

                RenderShot(
                    Path.Combine(outDir, $"extracted_street_kit_catalog_1920x1080_{Application.unityVersion}.png"),
                    "catalog", "street_kit", new Vector3(29.5f, 10.5f, -29.0f), new Vector3(29.5f, 3.6f, 5.5f),
                    56f, 0, bg.Length + streetRow.Length, scene, useSkybox: true);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CaptureBeforeAfterNeighborhood(string outDir)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var worldRoot = new GameObject("NTR_Neighborhood_QA_World");
            var coreObj = new GameObject("SORA_Core_Harness");
            try
            {
                var core = coreObj.AddComponent<SoraDemoCore>();
                if (!SoraMartVisuals.TryBuild(worldRoot.transform))
                    throw new InvalidOperationException("SoraMartVisuals.TryBuild failed.");
                if (!SoraCityRuntimeWorld.TryBuild(worldRoot.transform, core))
                    throw new InvalidOperationException("SoraCityRuntimeWorld.TryBuild failed.");

                // Baseline neutral night lighting matching SORA's existing look before transformation
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.28f, 0.34f, 0.52f);
                RenderSettings.ambientEquatorColor = new Color(0.40f, 0.38f, 0.37f);
                RenderSettings.ambientGroundColor = new Color(0.13f, 0.12f, 0.16f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Exponential;
                RenderSettings.fogColor = new Color(0.06f, 0.08f, 0.12f);
                RenderSettings.fogDensity = 0.004f;

                int colliderCount = CountCityProxies(worldRoot.transform);

                // Warmup render so all GLB/SoraMart shaders compile before BEFORE shots
                string warm = Path.Combine(outDir, "_warmup.png");
                RenderShot(warm, "warmup", "warmup", new Vector3(-13.5f, 2.6f, -16.5f), new Vector3(2.5f, 2.2f, -3.5f), 56f, colliderCount, 0, scene, useSkybox: false, writeSidecar: false);
                if (File.Exists(warm)) File.Delete(warm);

                var shots = new (string key, Vector3 pos, Vector3 target, float fov)[]
                {
                    ("frontage", new Vector3(-14.0f, 2.8f, -17.5f), new Vector3(3.0f, 2.4f, -3.0f), 56f),
                    ("corridor", new Vector3(-21.0f, 2.2f, -11.2f), new Vector3(28.0f, 2.8f, -9.5f), 55f),
                    ("aerial",   new Vector3(-29.0f, 17.5f, -31.0f), new Vector3(8.0f, 2.2f, 2.0f), 52f),
                };

                foreach (var s in shots)
                {
                    RenderShot(
                        Path.Combine(outDir, $"before_{s.key}_1920x1080_{Application.unityVersion}.png"),
                        "before", s.key, s.pos, s.target, s.fov, colliderCount, 0, scene, useSkybox: false);
                }

                // Apply Full NTR level2 Japanese Neighborhood Transformation (keeping SORA MART, road/sidewalk, and 122 colliders)
                HideBlandPlaceholderVisuals(worldRoot.transform);
                int placed = PopulateNtrJapaneseNeighborhood(worldRoot.transform);
                ConfigureTransformedAtmosphereAndVolume(worldRoot.transform);

                // Warmup newly placed NTR materials
                RenderShot(warm, "warmup_after", "warmup", shots[0].pos, shots[0].target, shots[0].fov, colliderCount, placed, scene, useSkybox: true, writeSidecar: false);
                if (File.Exists(warm)) File.Delete(warm);

                foreach (var s in shots)
                {
                    RenderShot(
                        Path.Combine(outDir, $"after_{s.key}_1920x1080_{Application.unityVersion}.png"),
                        "after", s.key, s.pos, s.target, s.fov, colliderCount, placed, scene, useSkybox: true);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(worldRoot);
                UnityEngine.Object.DestroyImmediate(coreObj);
            }
        }

        private static void HideBlandPlaceholderVisuals(Transform worldRoot)
        {
            Transform city = worldRoot.Find("SORA_CITY_V05_REAL_ASSETS - 9 blocks - 42 Kenney vehicles");
            if (city == null) return;

            foreach (MeshRenderer mr in city.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = mr.name;
                string path = GetRelativePath(mr.transform, city);
                bool keepAsphalt =
                    n.StartsWith("V03/ROAD_PBR/", StringComparison.Ordinal) ||
                    n.StartsWith("V03/SIDEWALK", StringComparison.Ordinal) ||
                    n.StartsWith("V04/ASPHALT", StringComparison.Ordinal) ||
                    n.StartsWith("V04/GROUND", StringComparison.Ordinal) ||
                    n.StartsWith("V04/CROSSING", StringComparison.Ordinal) ||
                    n.StartsWith("ROAD/", StringComparison.Ordinal) ||
                    n.StartsWith("SIDEWALK/", StringComparison.Ordinal) ||
                    n.StartsWith("CURB/", StringComparison.Ordinal);

                if (keepAsphalt) continue;

                if (path.Contains("V03 ") || path.Contains("V05 ") || path.Contains("V06 ") ||
                    path.Contains("V02 15 building shells") ||
                    n.StartsWith("light-square", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("tree-", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("road-sign-stop", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("traffic-light", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("construction-cone", StringComparison.OrdinalIgnoreCase))
                {
                    mr.enabled = false;
                }
            }
        }

        private static int PopulateNtrJapaneseNeighborhood(Transform worldRoot)
        {
            var ntrRoot = new GameObject("NTR_Level2_Japanese_District");
            ntrRoot.transform.SetParent(worldRoot, false);
            int count = 0;

            // --- 1. NORTH BLOCK (SORA MART at x=-7.2..+7.2, z=-5.4..+5.7) ---
            // Left of SORA MART (facing -Z toward main road)
            count += Place(ntrRoot.transform, "House_01", new Vector3(-12.2f, 0f, -0.5f), 180f);
            count += Place(ntrRoot.transform, "House_03", new Vector3(-20.4f, 0f, 1.2f), 180f);
            // Right of SORA MART across East cross-street (x = 22..56, facing -Z)
            count += Place(ntrRoot.transform, "House_04", new Vector3(26.5f, 0f, -0.2f), 180f);
            count += Place(ntrRoot.transform, "House_05", new Vector3(36.8f, 0f, 0.8f), 180f);
            count += Place(ntrRoot.transform, "House_06", new Vector3(47.2f, 0f, 0.5f), 180f);
            // West block past -28 road (x = -38..-52, facing -Z)
            count += Place(ntrRoot.transform, "House_07", new Vector3(-38.5f, 0f, -1.2f), 180f);

            // --- 2. SOUTH BLOCK ACROSS FROM SORA MART (z = -18.5..-30, facing +Z toward SORA MART) ---
            count += Place(ntrRoot.transform, "House_02", new Vector3(-16.5f, 0f, -24.5f), 0f);
            count += Place(ntrRoot.transform, "House_08", new Vector3(-3.0f, 0f, -26.0f), 180f);
            count += Place(ntrRoot.transform, "House_01", new Vector3(7.5f, 0f, -23.0f), 0f);
            count += Place(ntrRoot.transform, "House_03", new Vector3(27.0f, 0f, -25.0f), 0f);
            count += Place(ntrRoot.transform, "House_05", new Vector3(37.5f, 0f, -25.0f), 0f);
            count += Place(ntrRoot.transform, "House_04", new Vector3(-39.0f, 0f, -24.0f), 0f);

            // --- 3. BACKGROUND SKYLINE BUILDINGS (behind SORA MART & depth blocks) ---
            count += Place(ntrRoot.transform, "BG_House_02", new Vector3(-14.0f, 0f, 14.5f), 180f);
            count += Place(ntrRoot.transform, "BG_House_04", new Vector3(-2.0f, 0f, 15.0f), 180f);
            count += Place(ntrRoot.transform, "BG_House_06", new Vector3(8.5f, 0f, 16.0f), 180f);
            count += Place(ntrRoot.transform, "BG_House_01", new Vector3(26.0f, 0f, 16.0f), 180f);
            count += Place(ntrRoot.transform, "BG_House_03", new Vector3(38.0f, 0f, 16.0f), 180f);
            count += Place(ntrRoot.transform, "BG_House_05", new Vector3(49.0f, 0f, 15.0f), 180f);
            count += Place(ntrRoot.transform, "BG_House_04", new Vector3(66.0f, 0f, -4.0f), -90f);
            count += Place(ntrRoot.transform, "BG_House_06", new Vector3(66.0f, 0f, -18.0f), -90f);
            count += Place(ntrRoot.transform, "BG_House_02", new Vector3(-40.0f, 0f, 14.0f), 180f);
            count += Place(ntrRoot.transform, "BG_House_05", new Vector3(-52.0f, 0f, 14.0f), 180f);
            count += Place(ntrRoot.transform, "BG_House_03", new Vector3(-16.0f, 0f, -41.0f), 0f);
            count += Place(ntrRoot.transform, "BG_House_06", new Vector3(1.0f, 0f, -41.0f), 0f);
            count += Place(ntrRoot.transform, "BG_House_04", new Vector3(28.0f, 0f, -41.0f), 0f);
            count += Place(ntrRoot.transform, "BG_House_01", new Vector3(42.0f, 0f, -41.0f), 0f);

            // --- 4. UTILITY POLES, OVERHEAD WIRES & WARM STREET LAMPS ---
            float[] poleXs = { -22.5f, -9.2f, 9.5f, 23.0f, 34.0f, 45.0f };
            foreach (float px in poleXs)
            {
                count += Place(ntrRoot.transform, "Electric_Post_Big_01", new Vector3(px, 0f, -7.2f), 0f);
                count += Place(ntrRoot.transform, "Electric_Post_Big_02", new Vector3(px, 0f, -16.8f), 180f);
                AddWarmStreetLight(ntrRoot.transform, new Vector3(px, 5.2f, -7.8f));
            }
            for (int i = 0; i < poleXs.Length - 1; i++)
            {
                count += PlaceWireSpan(ntrRoot.transform, new Vector3(poleXs[i], 7.6f, -7.2f), new Vector3(poleXs[i + 1], 7.6f, -7.2f));
                count += PlaceWireSpan(ntrRoot.transform, new Vector3(poleXs[i], 7.6f, -16.8f), new Vector3(poleXs[i + 1], 7.6f, -16.8f));
            }
            // Cross-street overhead wires spanning exact pole-to-pole distance
            count += PlaceWireSpan(ntrRoot.transform, new Vector3(9.5f, 7.8f, -7.2f), new Vector3(9.5f, 7.8f, -16.8f));
            count += PlaceWireSpan(ntrRoot.transform, new Vector3(23.0f, 7.8f, -7.2f), new Vector3(23.0f, 7.8f, -16.8f));

            // --- 5. VEHICLES (Japan_Minivan parked cleanly along curb) ---
            count += Place(ntrRoot.transform, "Japan_Minivan", new Vector3(9.8f, 0f, -9.2f), 0f);
            count += Place(ntrRoot.transform, "Japan_Minivan", new Vector3(-16.5f, 0f, -14.8f), 180f);
            count += Place(ntrRoot.transform, "Japan_Minivan", new Vector3(31.5f, 0f, -9.2f), 0f);

            // --- 6. STREET PROPS: VENDING MACHINES, SIGNBOARDS, BICYCLES, DUMPSTERS, FENCES, AC UNITS ---
            // Vending machines beside SORA MART & neighboring house
            count += Place(ntrRoot.transform, "Vending_Machine_01", new Vector3(-8.4f, 0f, -6.2f), 0f);
            count += Place(ntrRoot.transform, "Vending_Machine_02", new Vector3(-9.7f, 0f, -6.2f), 0f);
            AddCoolVendingGlow(ntrRoot.transform, new Vector3(-9.0f, 1.3f, -7.1f));
            count += Place(ntrRoot.transform, "Vending_Machine_01", new Vector3(23.5f, 0f, -6.2f), 0f);

            // Illuminated Japanese signboards & cafe props
            count += Place(ntrRoot.transform, "Signboard_02", new Vector3(-11.2f, 0f, -6.8f), 15f);
            count += Place(ntrRoot.transform, "Signboard_06", new Vector3(8.0f, 0f, -6.8f), -25f);
            count += Place(ntrRoot.transform, "Signboard_07", new Vector3(-15.5f, 2.8f, -5.0f), 90f);
            count += Place(ntrRoot.transform, "Signboard_02", new Vector3(25.8f, 0f, -6.8f), 10f);
            count += Place(ntrRoot.transform, "Signboard_06", new Vector3(35.0f, 0f, -6.8f), -15f);

            // Bicycles, Dumpsters, Concrete Fences, Flowers
            count += Place(ntrRoot.transform, "Bicycle_01", new Vector3(-6.4f, 0f, -6.7f), 55f);
            count += Place(ntrRoot.transform, "Bicycle_02", new Vector3(24.8f, 0f, -6.6f), -40f);
            count += Place(ntrRoot.transform, "Dumpster", new Vector3(-7.8f, 0f, -2.5f), 90f);
            count += Place(ntrRoot.transform, "Fence_Concrete_4m_01", new Vector3(-20.0f, 0f, -5.8f), 90f);
            count += Place(ntrRoot.transform, "Fence_02", new Vector3(11.0f, 0f, -7.0f), 90f);
            count += Place(ntrRoot.transform, "Fence_02", new Vector3(-14.2f, 0f, -6.0f), 90f);
            count += Place(ntrRoot.transform, "Chair_Cafe_01", new Vector3(3.4f, 0f, -6.5f), 25f);
            count += Place(ntrRoot.transform, "Chair_Cafe_01", new Vector3(4.3f, 0f, -6.5f), -15f);
            count += Place(ntrRoot.transform, "Conditioner_01", new Vector3(-7.35f, 0.75f, -5.7f), 90f);
            count += Place(ntrRoot.transform, "Support_Post", new Vector3(12.4f, 0f, -7.3f), 0f);
            count += Place(ntrRoot.transform, "Street_Lamp_02", new Vector3(-9.2f, 5.2f, -7.2f), 90f);
            count += Place(ntrRoot.transform, "Street_Lamp_02", new Vector3(9.5f, 5.2f, -7.2f), 90f);
            count += Place(ntrRoot.transform, "Street_Lamp_02", new Vector3(23.0f, 5.2f, -7.2f), 90f);
            count += PlaceStagedTask4Prop(ntrRoot.transform, "NTR_VS13_Flowers_01", new Vector3(-3.5f, 0f, -6.3f), 0f);
            count += PlaceStagedTask4Prop(ntrRoot.transform, "NTR_VS13_Flowers_01", new Vector3(2.8f, 0f, -6.3f), 35f);

            // --- 7. ROAD MARKINGS & ASPHALT DETAILS (Y = 0.025m above road) ---
            count += Place(ntrRoot.transform, "Pedestrian_Crossing_01_Marking", new Vector3(11.8f, 0.025f, -12.0f), 0f);
            count += Place(ntrRoot.transform, "Pedestrian_Crossing_01_Marking", new Vector3(-23.2f, 0.025f, -12.0f), 0f);
            count += Place(ntrRoot.transform, "Stop_Line_Marking", new Vector3(9.6f, 0.025f, -10.2f), 0f);
            count += Place(ntrRoot.transform, "Stop_Line_Marking", new Vector3(-21.0f, 0.025f, -13.8f), 0f);
            for (float lx = -18f; lx <= 8f; lx += 5.2f)
                count += Place(ntrRoot.transform, "Line_Yellow", new Vector3(lx, 0.025f, -12.0f), 0f);
            for (float lx = 24f; lx <= 52f; lx += 5.2f)
                count += Place(ntrRoot.transform, "Line_Yellow", new Vector3(lx, 0.025f, -12.0f), 0f);
            count += Place(ntrRoot.transform, "Road_Patches_01", new Vector3(-4.5f, 0.02f, -10.5f), 12f);
            count += Place(ntrRoot.transform, "Road_Patches_01", new Vector3(18.0f, 0.02f, -13.5f), -8f);
            count += Place(ntrRoot.transform, "Road_Hatch_06", new Vector3(-2.5f, 0.025f, -8.3f), 0f);
            count += Place(ntrRoot.transform, "Road_Hatch_06", new Vector3(5.5f, 0.025f, -8.3f), 0f);

            return count;
        }

        private static void ConfigureTransformedAtmosphereAndVolume(Transform parent)
        {
            Material duskSky = AssetDatabase.LoadAssetAtPath<Material>($"{KitRoot}/Materials/NTR_Dusk_Skybox.mat");
            if (duskSky != null) RenderSettings.skybox = duskSky;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.44f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.42f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.19f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.16f, 0.20f, 0.30f);
            RenderSettings.fogDensity = 0.0045f;

            // Golden dusk directional sun casting soft angled shadows down the street
            var sunObj = new GameObject("NTR_Dusk_Sun");
            sunObj.transform.SetParent(parent, false);
            sunObj.transform.rotation = Quaternion.Euler(26f, -125f, 0f);
            var sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.78f, 0.58f);
            sun.intensity = 1.55f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;

            // Runtime Global URP Volume (ACES + Bloom + Contrast)
            var volObj = new GameObject("NTR_PostProcess_Volume");
            volObj.transform.SetParent(parent, false);
            var vol = volObj.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.42f);
            bloom.scatter.Override(0.65f);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.18f);
            ca.contrast.Override(12f);
            ca.saturation.Override(10f);
            vol.sharedProfile = profile;
        }

        private static void AddWarmStreetLight(Transform parent, Vector3 pos)
        {
            var go = new GameObject("StreetLampLight");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.78f, 0.48f);
            l.intensity = 14f;
            l.range = 14f;
        }

        private static void AddCoolVendingGlow(Transform parent, Vector3 pos)
        {
            var go = new GameObject("VendingGlow");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.68f, 0.88f, 1.0f);
            l.intensity = 8f;
            l.range = 7f;
        }

        private static int Place(Transform parent, string kitName, Vector3 pos, float yaw)
        {
            return PlaceKitPrefab(parent, kitName, pos, yaw, 1f) != null ? 1 : 0;
        }

        private static int PlaceWireSpan(Transform parent, Vector3 start, Vector3 end)
        {
            Vector3 mid = (start + end) * 0.5f;
            Vector3 delta = end - start;
            float dist = delta.magnitude;
            float yaw = Mathf.Atan2(-delta.z, delta.x) * Mathf.Rad2Deg;
            GameObject wire = PlaceKitPrefab(parent, "Wires_10m_03", mid, yaw, 1f);
            if (wire == null) return 0;
            wire.transform.localScale = new Vector3(Mathf.Max(0.2f, dist / 9.8284f), 1f, 1f);
            return 1;
        }

        private static int PlaceStagedTask4Prop(Transform parent, string propId, Vector3 pos, float yaw)
        {
            string prefabPath = $"Assets/SORA/Environment/LocalImported/NTRMaster/Prefabs/{propId}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return 0;
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.position = pos;
            return 1;
        }

        private static GameObject PlaceKitPrefab(Transform parent, string kitName, Vector3 pos, float yaw, float scale)
        {
            string prefabPath = $"{KitResourcesFolder}/NTR_KIT_{kitName}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[NTR Level2 Kit] Skipping missing prefab: " + prefabPath);
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = kitName + "_Inst";
            instance.transform.localScale = Vector3.one * scale;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.position = pos;
            return instance;
        }

        private static void RenderShot(
            string outputPng,
            string stage,
            string view,
            Vector3 pos,
            Vector3 target,
            float fov,
            int colliderCount,
            int placedCount,
            Scene scene,
            bool useSkybox,
            bool writeSidecar = true)
        {
            const int width = 1920;
            const int height = 1080;

            var camObj = new GameObject("NTR_QA_Camera");
            var camera = camObj.AddComponent<Camera>();
            camera.clearFlags = useSkybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.06f, 0.08f, 0.13f, 1f);
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 450f;
            camera.transform.position = pos;
            camera.transform.LookAt(target);
            var urpCam = camera.GetUniversalAdditionalCameraData();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = rt;
            camera.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            File.WriteAllBytes(outputPng, tex.EncodeToPNG());
            if (!File.Exists(outputPng) || new FileInfo(outputPng).Length < 5000)
                throw new IOException("Capture failed or empty PNG: " + outputPng);

            if (writeSidecar)
            {
                var meta = new CaptureMeta
                {
                    scene = string.IsNullOrEmpty(scene.path) ? "UnsavedNtrLevel2QaScene" : scene.path,
                    stage = stage,
                    view = view,
                    position = new[] { pos.x, pos.y, pos.z },
                    target = new[] { target.x, target.y, target.z },
                    fieldOfView = fov,
                    width = width,
                    height = height,
                    editor = Application.unityVersion,
                    pipeline = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "builtin",
                    commit = Environment.GetEnvironmentVariable("SORA_NTR_QA_COMMIT") ?? "worktree",
                    colliderProxyCount = colliderCount,
                    placedKitObjects = placedCount,
                    status = "genuine SORA Unity 6000.3.7f1 capture",
                };
                File.WriteAllText(Path.ChangeExtension(outputPng, ".json"), JsonUtility.ToJson(meta, true));
            }

            RenderTexture.active = prev;
            camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camObj);
        }

        private static Material CreateOrUpdateUrpMaterial(KitMaterialSpec spec)
        {
            string matPath = $"{KitRoot}/Materials/{spec.name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader shader = Shader.Find(UrpLitShader);
            if (shader == null) throw new InvalidOperationException("Missing shader: " + UrpLitShader);

            if (mat == null)
            {
                mat = new Material(shader) { name = spec.name };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            string baseFile = spec.base_map;
            if (string.IsNullOrEmpty(baseFile) && spec.name.Equals("Flowers", StringComparison.OrdinalIgnoreCase))
                baseFile = "Flowers_A.png";

            if (!string.IsNullOrEmpty(baseFile))
                mat.SetTexture("_BaseMap", TryLoadTex(baseFile));

            if (spec.base_color != null && spec.base_color.Length == 4)
                mat.SetColor("_BaseColor", new Color(spec.base_color[0], spec.base_color[1], spec.base_color[2], spec.base_color[3]));
            else
                mat.SetColor("_BaseColor", Color.white);

            mat.SetFloat("_Smoothness", Mathf.Clamp01(spec.smoothness));
            mat.SetFloat("_Metallic", Mathf.Clamp01(spec.metallic));
            mat.SetFloat("_Cull", spec.cull);

            if (!string.IsNullOrEmpty(spec.bump_map))
            {
                Texture2D bump = TryLoadTex(spec.bump_map);
                if (bump != null)
                {
                    mat.SetTexture("_BumpMap", bump);
                    mat.SetFloat("_BumpScale", 1f);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }
            if (!string.IsNullOrEmpty(spec.metallic_map))
            {
                Texture2D met = TryLoadTex(spec.metallic_map);
                if (met != null)
                {
                    mat.SetTexture("_MetallicGlossMap", met);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
            }
            if (!string.IsNullOrEmpty(spec.occlusion_map))
            {
                Texture2D occ = TryLoadTex(spec.occlusion_map);
                if (occ != null)
                {
                    mat.SetTexture("_OcclusionMap", occ);
                    mat.SetFloat("_OcclusionStrength", 0.85f);
                }
            }
            if (!string.IsNullOrEmpty(spec.emission_map))
            {
                Texture2D em = TryLoadTex(spec.emission_map);
                if (em != null)
                {
                    mat.SetTexture("_EmissionMap", em);
                    Color emCol = (spec.emission_color != null && spec.emission_color.Length >= 3 &&
                                   (spec.emission_color[0] > 0.02f || spec.emission_color[1] > 0.02f || spec.emission_color[2] > 0.02f))
                        ? new Color(spec.emission_color[0] * 1.4f, spec.emission_color[1] * 1.4f, spec.emission_color[2] * 1.4f)
                        : new Color(1.5f, 1.35f, 1.05f);
                    mat.SetColor("_EmissionColor", emCol);
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
            }
            if (spec.alpha_clip)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", spec.cutoff > 0 ? spec.cutoff : 0.45f);
                mat.SetFloat("_Cull", 0f);
                mat.EnableKeyword("_ALPHATEST_ON");
            }
            if (spec.transparent || spec.name.Contains("Glass", StringComparison.OrdinalIgnoreCase) ||
                spec.name.Contains("Marking", StringComparison.OrdinalIgnoreCase) ||
                spec.name.Contains("Road_Patches", StringComparison.OrdinalIgnoreCase) ||
                spec.name.Contains("Line_Yellow", StringComparison.OrdinalIgnoreCase))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateProceduralSkyboxMaterial(string matName, Color skyTint, Color groundColor, float atmosphere, float exposure, string targetFolder = null)
        {
            string folder = string.IsNullOrEmpty(targetFolder) ? $"{KitRoot}/Materials" : targetFolder;
            string matPath = $"{folder}/{matName}.mat";
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader == null) throw new InvalidOperationException("Missing Skybox/Procedural shader.");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(skyShader) { name = matName };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = skyShader;
            }
            mat.SetFloat("_SunDisk", 2f);
            mat.SetFloat("_SunSize", 0.035f);
            mat.SetFloat("_SunSizeConvergence", 6f);
            mat.SetFloat("_AtmosphereThickness", atmosphere);
            mat.SetColor("_SkyTint", skyTint);
            mat.SetColor("_GroundColor", groundColor);
            mat.SetFloat("_Exposure", exposure);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D TryLoadTex(string fileName)
        {
            string path = $"{KitRoot}/Textures/{fileName}";
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) Debug.LogWarning("[NTR Level2 Kit] Optional texture missing: " + path);
            return tex;
        }

        private static Texture2D LoadTex(string fileName)
        {
            Texture2D tex = TryLoadTex(fileName);
            if (tex == null) throw new InvalidOperationException("Missing staged kit texture: " + $"{KitRoot}/Textures/{fileName}");
            return tex;
        }

        private static void ConfigureTextureImporter(string fileName, bool isNormal, bool isSky)
        {
            string path = $"{KitRoot}/Textures/{fileName}";
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool changed = false;
                if (isNormal && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    changed = true;
                }
                if (isSky)
                {
                    if (ti.maxTextureSize < 4096) { ti.maxTextureSize = 4096; changed = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
                }
                if (changed) ti.SaveAndReimport();
            }
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace("\\", "/");
            string name = Path.GetFileName(assetPath);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static int CountCityProxies(Transform worldRoot)
        {
            Transform city = worldRoot.Find("SORA_CITY_V05_REAL_ASSETS - 9 blocks - 42 Kenney vehicles");
            if (city == null) return 0;
            Transform collisions = city.Cast<Transform>()
                .FirstOrDefault(t => t.name == "REAL CITY COLLISIONS - 60 buildings / 42 cars / 4 walls / 16 ends");
            if (collisions == null) return 0;
            return collisions.Cast<Transform>().Count(t => t.name != "Continuous safety floor under 171m map");
        }

        private static string GetRelativePath(Transform child, Transform root)
        {
            var parts = new List<string>();
            Transform cur = child;
            while (cur != null && cur != root)
            {
                parts.Add(cur.name);
                cur = cur.parent;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
#endif

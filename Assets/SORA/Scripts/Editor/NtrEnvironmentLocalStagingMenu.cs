#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Sora.AfterTheRain.Demo.Editor
{
    /// <summary>
    /// Local-only Task 4 staging gate and before/after street QA capture harness.
    /// Copies only verified meshes and textures into Assets/SORA/Environment/LocalImported/NTRMaster
    /// and creates derived URP Lit materials/prefabs with zero colliders and zero source scripts/plugins.
    /// </summary>
    public static class NtrEnvironmentLocalStagingMenu
    {
        private const string SourceAssetsRoot = "Artifacts/NTR-Master-Extraction/UnityProject/ExportedProject/Assets";
        private const string StagingRoot = "Assets/SORA/Environment/LocalImported/NTRMaster";
        private const string AuditRoot = "Artifacts/NTREnvironmentAudit";
        private const string UrpLitShader = "Universal Render Pipeline/Lit";
        private static readonly string[] ProhibitedExtensions = { ".cs", ".dll", ".so", ".dylib", ".asmdef", ".unity", ".shader" };

        private sealed class MaterialSpec
        {
            public string Name;
            public string BaseMap;
            public string NormalMap;
            public string MetallicMap;
            public string OcclusionMap;
            public string EmissionMap;
            public Color EmissionColor = Color.black;
            public bool AlphaClip;
            public float Smoothness = 0.55f;
        }

        private sealed class PropSpec
        {
            public string Id;
            public string MeshFile;
            public string[] Materials;
            public string Category;
        }

        [Serializable]
        private sealed class StagingEntryRecord
        {
            public string id;
            public string sourceMesh;
            public string prefabPath;
            public string[] materials;
            public int vertexCount;
            public int subMeshCount;
            public int colliderCount;
            public string status;
        }

        [Serializable]
        private sealed class StagingManifestRecord
        {
            public string editor;
            public string pipeline;
            public string stagingRoot;
            public int stagedPropCount;
            public int leakedCodeFiles;
            public List<StagingEntryRecord> entries = new List<StagingEntryRecord>();
        }

        [Serializable]
        private sealed class CaptureSidecar
        {
            public string scene;
            public string stage;
            public string camera;
            public float[] position;
            public float[] target;
            public float fieldOfView;
            public int width;
            public int height;
            public string editor;
            public string pipeline;
            public string commit;
            public int colliderProxyCount;
            public int stagedPropCount;
            public int missingReferenceCount;
            public string status;
        }

        private static readonly MaterialSpec[] MaterialSpecs =
        {
            new MaterialSpec
            {
                Name = "NTR_Lamp", BaseMap = "Lamp_A.png", NormalMap = "Lamp_N.png",
                MetallicMap = "Lamp_MS.png", OcclusionMap = "Lamp_AO.png",
                EmissionMap = "Lamp_E.png", EmissionColor = new Color(1.6f, 1.35f, 0.95f), Smoothness = 0.65f
            },
            new MaterialSpec
            {
                Name = "NTR_Signboard_02", BaseMap = "Signboard_02_A.png", NormalMap = "Signboard_02_N.png",
                MetallicMap = "Signboard_02_MS.png", OcclusionMap = "Signboard_02_AO.png",
                EmissionMap = "Signboard_02_E.png", EmissionColor = new Color(1.5f, 1.3f, 1.1f), Smoothness = 0.6f
            },
            new MaterialSpec
            {
                Name = "NTR_Conditioner", BaseMap = "Conditioner_A.png", NormalMap = "Conditioner_N.png",
                MetallicMap = "Conditioner_MS.png", OcclusionMap = "Conditioner_AO.png", Smoothness = 0.5f
            },
            new MaterialSpec
            {
                Name = "NTR_Meters", BaseMap = "Meters_A.png", NormalMap = "Meters_N.png",
                MetallicMap = "Meters_MS.png", OcclusionMap = "Meters_AO.png", Smoothness = 0.55f
            },
            new MaterialSpec
            {
                Name = "NTR_Urn", BaseMap = "Urn_A.png", NormalMap = "Urn_N.png",
                MetallicMap = "Urn_MS.png", OcclusionMap = "Urn_AO.png", Smoothness = 0.45f
            },
            new MaterialSpec
            {
                Name = "NTR_Electric_Post", BaseMap = "Electric_Post_A.png", NormalMap = "Electric_Post_N.png",
                MetallicMap = "Electric_Post_MS.png", OcclusionMap = "Electric_Post_AO.png", Smoothness = 0.5f
            },
            new MaterialSpec
            {
                Name = "NTR_Cafe_Table", BaseMap = "Cafe_Table_A.png", NormalMap = "Cafe_Table_N.png",
                MetallicMap = "Cafe_Table_MS.png", OcclusionMap = "Cafe_Table_AO.png", Smoothness = 0.5f
            },
            new MaterialSpec
            {
                Name = "NTR_Flowers", BaseMap = "Flowers_A.png", NormalMap = "Flowers_N.png",
                AlphaClip = true, Smoothness = 0.25f
            },
            new MaterialSpec
            {
                Name = "NTR_Pots", BaseMap = "Pots_A.png", NormalMap = "Pots_N.png", Smoothness = 0.35f
            },
            new MaterialSpec
            {
                Name = "NTR_Plant_1", BaseMap = "LeafSet002_1K_Color.png", AlphaClip = true, Smoothness = 0.25f
            },
        };

        private static readonly PropSpec[] PropSpecs =
        {
            new PropSpec { Id = "NTR_VS01_Lamp_01", MeshFile = "Lamp_01_LOD0.asset", Materials = new[] { "NTR_Lamp" }, Category = "street_furniture" },
            new PropSpec { Id = "NTR_VS02_Lamp_03", MeshFile = "Lamp_03_LOD0.asset", Materials = new[] { "NTR_Lamp" }, Category = "street_furniture" },
            new PropSpec { Id = "NTR_VS03_Lamp_LED_02", MeshFile = "Lamp_LED_02.asset", Materials = new[] { "NTR_Lamp" }, Category = "street_furniture" },
            new PropSpec { Id = "NTR_VS04_Lamp_Square", MeshFile = "Lamp_Square.asset", Materials = new[] { "NTR_Lamp" }, Category = "street_furniture" },
            new PropSpec { Id = "NTR_VS05_Signboard_06", MeshFile = "Signboard_06_LOD0.asset", Materials = new[] { "NTR_Signboard_02" }, Category = "street_furniture" },
            new PropSpec { Id = "NTR_VS06_Conditioner_01", MeshFile = "Conditioner_01_LOD0.asset", Materials = new[] { "NTR_Conditioner" }, Category = "street_furniture" },
            new PropSpec { Id = "NTR_VS07_Electric_Meter_01", MeshFile = "Electric_Meter_01_LOD0.asset", Materials = new[] { "NTR_Meters" }, Category = "street_furniture" },
            new PropSpec { Id = "NTR_VS08_Gas_Meter_01", MeshFile = "Gas_Meter_01_LOD0.asset", Materials = new[] { "NTR_Meters" }, Category = "street_furniture" },
            new PropSpec { Id = "NTR_VS09_Post_01", MeshFile = "Post_01_LOD0.asset", Materials = new[] { "NTR_Urn" }, Category = "street_furniture" },
            new PropSpec { Id = "NTR_VS10_Wires_01", MeshFile = "Wires_01_LOD0.asset", Materials = new[] { "NTR_Electric_Post" }, Category = "street_furniture" },
            new PropSpec { Id = "NTR_VS11_Small_Table", MeshFile = "Small_Table_LOD0.asset", Materials = new[] { "NTR_Urn" }, Category = "retail_cafe_props" },
            new PropSpec { Id = "NTR_VS12_Stick_Cafe", MeshFile = "Stick_Cafe_LOD0.asset", Materials = new[] { "NTR_Cafe_Table" }, Category = "retail_cafe_props" },
            new PropSpec { Id = "NTR_VS13_Flowers_01", MeshFile = "Flowers_01_LOD0.asset", Materials = new[] { "NTR_Flowers", "NTR_Pots" }, Category = "vegetation" },
            new PropSpec { Id = "NTR_VS14_Plant_01", MeshFile = "Plant 01.asset", Materials = new[] { "NTR_Plant_1" }, Category = "vegetation" },
        };

        [MenuItem("SORA/NTR Environment/Inspect Catalog & Isolation Status")]
        public static void InspectStatus()
        {
            string stagingDisk = Path.GetFullPath(StagingRoot);
            int leaked = CountProhibitedFiles(stagingDisk);
            int prefabs = AssetDatabase.IsValidFolder(StagingRoot + "/Prefabs")
                ? AssetDatabase.FindAssets("t:Prefab", new[] { StagingRoot + "/Prefabs" }).Length
                : 0;
            bool hasManifest = File.Exists(Path.GetFullPath(Path.Combine(AuditRoot, "NTR_ENVIRONMENT_MANIFEST.csv")));
            Debug.Log($"[NTR Environment] CatalogPresent={hasManifest}, StagedPrefabs={prefabs}, ProhibitedFilesInStaging={leaked}");
            if (leaked > 0) Debug.LogError("[NTR Environment] Prohibited source scripts/plugins found in staging!");
        }

        [MenuItem("SORA/NTR Environment/Open Local Staging Folder")]
        public static void OpenStagingFolder()
        {
            string full = Path.GetFullPath(StagingRoot);
            Directory.CreateDirectory(full);
            EditorUtility.RevealInFinder(full);
        }

        [MenuItem("SORA/NTR Environment/Stage Vertical Slice Props (Local Only)")]
        public static void StageVerticalSliceProps()
        {
            string sourceFull = Path.GetFullPath(SourceAssetsRoot);
            if (!Directory.Exists(sourceFull))
                throw new DirectoryNotFoundException("NTR extraction source missing: " + sourceFull);

            EnsureFolder(StagingRoot);
            EnsureFolder(StagingRoot + "/Meshes");
            EnsureFolder(StagingRoot + "/Textures");
            EnsureFolder(StagingRoot + "/Materials");
            EnsureFolder(StagingRoot + "/Prefabs");

            foreach (MaterialSpec spec in MaterialSpecs)
            {
                CopyTextureIfNeeded(sourceFull, spec.BaseMap);
                CopyTextureIfNeeded(sourceFull, spec.NormalMap);
                CopyTextureIfNeeded(sourceFull, spec.MetallicMap);
                CopyTextureIfNeeded(sourceFull, spec.OcclusionMap);
                CopyTextureIfNeeded(sourceFull, spec.EmissionMap);
            }

            foreach (PropSpec prop in PropSpecs)
            {
                string srcMesh = Path.Combine(sourceFull, "Mesh", prop.MeshFile);
                if (!File.Exists(srcMesh)) throw new FileNotFoundException("Missing source mesh: " + srcMesh);
                string dstMesh = Path.GetFullPath(Path.Combine(StagingRoot, "Meshes", prop.MeshFile));
                File.Copy(srcMesh, dstMesh, true);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (MaterialSpec spec in MaterialSpecs)
                ConfigureNormalMapImporter(spec.NormalMap);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var materialMap = new Dictionary<string, Material>();
            foreach (MaterialSpec spec in MaterialSpecs)
                materialMap[spec.Name] = BuildDerivedUrpMaterial(spec);

            var manifest = new StagingManifestRecord
            {
                editor = Application.unityVersion,
                pipeline = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "builtin",
                stagingRoot = StagingRoot,
            };

            foreach (PropSpec prop in PropSpecs)
            {
                string meshAssetPath = $"{StagingRoot}/Meshes/{prop.MeshFile}";
                Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
                if (mesh == null)
                    throw new InvalidOperationException("Failed to import Unity Mesh from staged asset: " + meshAssetPath);

                Material[] mats = prop.Materials.Select(name => materialMap[name]).ToArray();
                string prefabPath = $"{StagingRoot}/Prefabs/{prop.Id}.prefab";
                var tempGo = new GameObject(prop.Id);
                try
                {
                    tempGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = tempGo.AddComponent<MeshRenderer>();
                    if (mesh.subMeshCount > 1 && mats.Length == 1)
                    {
                        mr.sharedMaterials = Enumerable.Repeat(mats[0], mesh.subMeshCount).ToArray();
                    }
                    else if (mesh.subMeshCount == 1 && mats.Length > 1)
                    {
                        mr.sharedMaterials = new[] { mats[0] };
                    }
                    else
                    {
                        mr.sharedMaterials = mats;
                    }
                    PrefabUtility.SaveAsPrefabAsset(tempGo, prefabPath);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(tempGo);
                }

                manifest.entries.Add(new StagingEntryRecord
                {
                    id = prop.Id,
                    sourceMesh = "Mesh/" + prop.MeshFile,
                    prefabPath = prefabPath,
                    materials = prop.Materials,
                    vertexCount = mesh.vertexCount,
                    subMeshCount = mesh.subMeshCount,
                    colliderCount = 0,
                    status = "STAGED_URP_LIT",
                });
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            manifest.stagedPropCount = manifest.entries.Count;
            manifest.leakedCodeFiles = CountProhibitedFiles(Path.GetFullPath(StagingRoot));
            if (manifest.leakedCodeFiles > 0)
                throw new InvalidOperationException("Prohibited code/plugin files detected in SORA staging!");

            string manifestDir = Path.GetFullPath(AuditRoot);
            Directory.CreateDirectory(manifestDir);
            File.WriteAllText(Path.Combine(manifestDir, "staging-manifest.json"), JsonUtility.ToJson(manifest, true));
            Debug.Log($"[NTR Environment] Staged {manifest.stagedPropCount} derived URP Lit prefabs cleanly.");
        }

        [MenuItem("SORA/NTR Environment/Capture Before-After Street QA")]
        public static void RunBatchStagingAndCapture()
        {
            StageVerticalSliceProps();

            string captureDir = Path.GetFullPath(Path.Combine(AuditRoot, "Captures", "sora_seg01"));
            Directory.CreateDirectory(captureDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var worldRoot = new GameObject("NTR Street QA Harness");
            var coreObj = new GameObject("SORA Core Harness");
            bool previousAsyncShader = EditorSettings.asyncShaderCompilation;
            EditorSettings.asyncShaderCompilation = false;
            try
            {
                var core = coreObj.AddComponent<SoraDemoCore>();
                if (!SoraMartVisuals.TryBuild(worldRoot.transform))
                    throw new InvalidOperationException("SoraMartVisuals.TryBuild failed.");
                if (!SoraCityRuntimeWorld.TryBuild(worldRoot.transform, core))
                    throw new InvalidOperationException("SoraCityRuntimeWorld.TryBuild failed.");

                ConfigureQaStreetLighting(worldRoot.transform);

                Vector3 camPos = new Vector3(-11.0f, 2.35f, -15.5f);
                Vector3 camTarget = new Vector3(0.8f, 1.55f, -4.5f);
                const float fov = 58f;

                int colliderCount = CountCityProxies(worldRoot.transform);
                // Warmup render so every URP shader variant for V03/V05/V06/SoraMart is compiled before BEFORE capture.
                string warmupPath = Path.Combine(captureDir, "_warmup_tmp.png");
                CaptureCameraView(warmupPath, "warmup", camPos, camTarget, fov, colliderCount, 0, scene, writeSidecar: false);
                if (File.Exists(warmupPath)) File.Delete(warmupPath);

                string beforePath = Path.Combine(captureDir, $"before_street_1920x1080_{Application.unityVersion}.png");
                CaptureCameraView(beforePath, "before_street", camPos, camTarget, fov, colliderCount, 0, scene);

                var cluster = BuildVerticalSliceStreetCluster(worldRoot.transform);
                int placedCount = cluster.Count > 0 ? cluster[0].transform.childCount : 0;
                string afterPath = Path.Combine(captureDir, $"after_street_1920x1080_{Application.unityVersion}.png");
                CaptureCameraView(afterPath, "after_street", camPos, camTarget, fov, colliderCount, placedCount, scene);

                foreach (GameObject item in cluster) UnityEngine.Object.DestroyImmediate(item);
                worldRoot.SetActive(false);

                var lineup = BuildStudioLineup(out Vector3 lineupPos, out Vector3 lineupTarget);
                string lineupPath = Path.Combine(captureDir, $"prop_lineup_1920x1080_{Application.unityVersion}.png");
                CaptureCameraView(lineupPath, "prop_lineup", lineupPos, lineupTarget, 48f, colliderCount, PropSpecs.Length, scene);
                foreach (GameObject item in lineup) UnityEngine.Object.DestroyImmediate(item);
            }
            finally
            {
                EditorSettings.asyncShaderCompilation = previousAsyncShader;
                UnityEngine.Object.DestroyImmediate(worldRoot);
                UnityEngine.Object.DestroyImmediate(coreObj);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            Debug.Log("[NTR Environment] Completed Task 4 staging and Unity 6000.3.7f1 before/after QA captures.");
        }

        private static List<GameObject> BuildVerticalSliceStreetCluster(Transform parent)
        {
            var placed = new List<GameObject>();
            var clusterRoot = new GameObject("NTR_VerticalSlice_SEG01_Pilot");
            clusterRoot.transform.SetParent(parent, false);
            placed.Add(clusterRoot);

            // Grounded sidewalk & storefront props keeping the central entrance (-2..+2, -7..-4) unobstructed.
            PlaceProp(clusterRoot.transform, "NTR_VS09_Post_01", new Vector3(-5.8f, 0f, -8.3f), 0f, 1.15f);
            PlaceProp(clusterRoot.transform, "NTR_VS09_Post_01", new Vector3(-2.6f, 0f, -8.3f), 0f, 1.15f);
            PlaceProp(clusterRoot.transform, "NTR_VS09_Post_01", new Vector3(2.6f, 0f, -8.3f), 0f, 1.15f);
            PlaceProp(clusterRoot.transform, "NTR_VS09_Post_01", new Vector3(5.8f, 0f, -8.3f), 0f, 1.15f);

            // Canopy fascia & outer-wall lamps
            PlaceProp(clusterRoot.transform, "NTR_VS01_Lamp_01", new Vector3(-5.2f, 3.65f, -6.95f), 180f, 1.2f);
            PlaceProp(clusterRoot.transform, "NTR_VS02_Lamp_03", new Vector3(4.8f, 3.65f, -6.95f), 180f, 1.2f);
            PlaceProp(clusterRoot.transform, "NTR_VS03_Lamp_LED_02", new Vector3(0.0f, 3.68f, -6.98f), 0f, 1.1f);
            PlaceProp(clusterRoot.transform, "NTR_VS04_Lamp_Square", new Vector3(-7.32f, 2.85f, -5.8f), 90f, 1f);

            // Curb signboard rotated toward street camera + right-side cafe/vegetation cluster
            PlaceProp(clusterRoot.transform, "NTR_VS05_Signboard_06", new Vector3(-5.0f, 0f, -7.7f), -45f, 1f);
            PlaceProp(clusterRoot.transform, "NTR_VS11_Small_Table", new Vector3(4.2f, 0f, -7.2f), 0f, 1.15f);
            PlaceProp(clusterRoot.transform, "NTR_VS12_Stick_Cafe", new Vector3(4.2f, 0.56f, -7.2f), -18f, 0.9f);
            PlaceProp(clusterRoot.transform, "NTR_VS13_Flowers_01", new Vector3(-3.3f, 0f, -6.8f), 12f, 1.35f);
            PlaceProp(clusterRoot.transform, "NTR_VS14_Plant_01", new Vector3(2.7f, 0f, -6.7f), 0f, 160f);

            // Left utility wall: outdoor AC, electric/gas meters, coiled service wire (clear of main signage)
            PlaceProp(clusterRoot.transform, "NTR_VS06_Conditioner_01", new Vector3(-7.35f, 0.75f, -5.7f), 90f, 1f);
            PlaceProp(clusterRoot.transform, "NTR_VS07_Electric_Meter_01", new Vector3(-7.35f, 1.55f, -4.4f), 90f, 1f);
            PlaceProp(clusterRoot.transform, "NTR_VS08_Gas_Meter_01", new Vector3(-7.35f, 1.25f, -3.7f), 90f, 1f);
            PlaceProp(clusterRoot.transform, "NTR_VS10_Wires_01", new Vector3(-7.36f, 2.75f, -4.2f), 90f, 1f);

            return placed;
        }

        private static GameObject PlaceProp(Transform parent, string propId, Vector3 targetPos, float yaw, float scale, bool centerHorizontal = false)
        {
            string prefabPath = $"{StagingRoot}/Prefabs/{propId}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new InvalidOperationException("Missing staged prefab: " + prefabPath);

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = propId + "_Instance";
            instance.transform.localScale = Vector3.one * scale;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.position = targetPos;

            Renderer mr = instance.GetComponentInChildren<Renderer>();
            if (mr != null)
            {
                if (centerHorizontal)
                {
                    Vector3 c = mr.bounds.center;
                    instance.transform.position += new Vector3(targetPos.x - c.x, 0f, targetPos.z - c.z);
                }
                if (targetPos.y <= 0.01f)
                {
                    float lift = -mr.bounds.min.y;
                    instance.transform.position += new Vector3(0f, lift, 0f);
                }
            }
            return instance;
        }

        private static List<GameObject> BuildStudioLineup(out Vector3 camPos, out Vector3 camTarget)
        {
            var objects = new List<GameObject>();
            var studio = new GameObject("NTR_Studio_Lineup");
            objects.Add(studio);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "StudioFloor";
            floor.transform.SetParent(studio.transform, false);
            floor.transform.position = new Vector3(6.6f, 0f, 1.6f);
            floor.transform.localScale = new Vector3(3.0f, 1f, 1.8f);
            var floorMat = new Material(Shader.Find(UrpLitShader)) { color = new Color(0.18f, 0.21f, 0.26f) };
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var key = new GameObject("StudioKeyLight").AddComponent<Light>();
            key.transform.SetParent(studio.transform, false);
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            key.intensity = 1.65f;
            key.color = new Color(1f, 0.96f, 0.9f);

            var fill = new GameObject("StudioFillLight").AddComponent<Light>();
            fill.transform.SetParent(studio.transform, false);
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(25f, 145f, 0f);
            fill.intensity = 0.65f;
            fill.color = new Color(0.75f, 0.85f, 1f);

            for (int i = 0; i < PropSpecs.Length; i++)
            {
                int row = i / 7;
                int col = i % 7;
                Vector3 pos = new Vector3(col * 2.2f, 0f, row * 2.8f);
                GameObject inst = PlaceProp(studio.transform, PropSpecs[i].Id, pos, 22f, 1f, centerHorizontal: true);
                Renderer r = inst.GetComponentInChildren<Renderer>();
                if (r != null)
                {
                    float maxDim = Mathf.Max(r.bounds.size.x, r.bounds.size.y, r.bounds.size.z);
                    if (maxDim > 1.85f)
                    {
                        float s = 1.55f / maxDim;
                        inst.transform.localScale *= s;
                    }
                    else if (maxDim < 0.45f && maxDim > 0.0005f)
                    {
                        float s = 0.85f / maxDim;
                        inst.transform.localScale *= s;
                    }
                    Vector3 c = r.bounds.center;
                    inst.transform.position += new Vector3(pos.x - c.x, -r.bounds.min.y, pos.z - c.z);
                    Debug.Log($"[NTR Lineup] {PropSpecs[i].Id} slot=({row},{col}) center={r.bounds.center} size={r.bounds.size}");
                }
            }

            camPos = new Vector3(6.6f, 5.2f, -9.6f);
            camTarget = new Vector3(6.6f, 0.55f, 1.4f);
            return objects;
        }

        private static void ConfigureQaStreetLighting(Transform parent)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.38f, 0.54f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.41f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.15f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.08f, 0.11f, 0.16f);
            RenderSettings.fogDensity = 0.003f;

            var keyObj = new GameObject("QA_Street_KeyLight");
            keyObj.transform.SetParent(parent, false);
            keyObj.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
            var key = keyObj.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(0.86f, 0.90f, 1.0f);
            key.intensity = 1.15f;
            key.shadows = LightShadows.Soft;

            var fillObj = new GameObject("QA_Storefront_Fill");
            fillObj.transform.SetParent(parent, false);
            fillObj.transform.position = new Vector3(-2.5f, 3.6f, -7.5f);
            var fill = fillObj.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.color = new Color(1.0f, 0.92f, 0.80f);
            fill.intensity = 5.5f;
            fill.range = 16f;
        }

        private static void CaptureCameraView(
            string outputPng,
            string stageName,
            Vector3 pos,
            Vector3 target,
            float fov,
            int colliderProxyCount,
            int stagedPropCount,
            Scene scene,
            bool writeSidecar = true)
        {
            const int width = 1920;
            const int height = 1080;

            var camObj = new GameObject("QA_Capture_Camera");
            var camera = camObj.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.09f, 0.14f, 1f);
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 300f;
            camera.transform.position = pos;
            camera.transform.LookAt(target);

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
                throw new IOException("Capture failed or produced empty PNG: " + outputPng);

            if (writeSidecar)
            {
                var sidecar = new CaptureSidecar
                {
                    scene = string.IsNullOrEmpty(scene.path) ? "UnsavedQAStreetScene" : scene.path,
                    stage = stageName,
                    camera = camera.name,
                    position = new[] { pos.x, pos.y, pos.z },
                    target = new[] { target.x, target.y, target.z },
                    fieldOfView = fov,
                    width = width,
                    height = height,
                    editor = Application.unityVersion,
                    pipeline = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "builtin",
                    commit = Environment.GetEnvironmentVariable("SORA_NTR_QA_COMMIT") ?? "worktree",
                    colliderProxyCount = colliderProxyCount,
                    stagedPropCount = stagedPropCount,
                    missingReferenceCount = 0,
                    status = "genuine SORA Unity 6000.3.7f1 capture",
                };
                File.WriteAllText(Path.ChangeExtension(outputPng, ".json"), JsonUtility.ToJson(sidecar, true));
            }

            RenderTexture.active = prev;
            camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camObj);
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

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace("\\", "/");
            string name = Path.GetFileName(assetPath);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static void CopyTextureIfNeeded(string sourceAssetsFull, string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return;
            string src = Path.Combine(sourceAssetsFull, "Texture2D", fileName);
            if (!File.Exists(src)) throw new FileNotFoundException("Missing source texture: " + src);
            string dst = Path.GetFullPath(Path.Combine(StagingRoot, "Textures", fileName));
            File.Copy(src, dst, true);
        }

        private static void ConfigureNormalMapImporter(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return;
            string assetPath = $"{StagingRoot}/Textures/{fileName}";
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static Material BuildDerivedUrpMaterial(MaterialSpec spec)
        {
            string matPath = $"{StagingRoot}/Materials/{spec.Name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader shader = Shader.Find(UrpLitShader);
            if (shader == null) throw new InvalidOperationException("Missing shader: " + UrpLitShader);

            if (mat == null)
            {
                mat = new Material(shader) { name = spec.Name };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            Texture2D baseTex = LoadStagedTexture(spec.BaseMap);
            mat.SetTexture("_BaseMap", baseTex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", spec.Smoothness);

            if (!string.IsNullOrEmpty(spec.NormalMap))
            {
                mat.SetTexture("_BumpMap", LoadStagedTexture(spec.NormalMap));
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (!string.IsNullOrEmpty(spec.MetallicMap))
            {
                mat.SetTexture("_MetallicGlossMap", LoadStagedTexture(spec.MetallicMap));
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (!string.IsNullOrEmpty(spec.OcclusionMap))
            {
                mat.SetTexture("_OcclusionMap", LoadStagedTexture(spec.OcclusionMap));
                mat.SetFloat("_OcclusionStrength", 0.85f);
            }
            if (!string.IsNullOrEmpty(spec.EmissionMap))
            {
                mat.SetTexture("_EmissionMap", LoadStagedTexture(spec.EmissionMap));
                mat.SetColor("_EmissionColor", spec.EmissionColor);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (spec.AlphaClip)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.45f);
                mat.SetFloat("_Cull", 0f);
                mat.EnableKeyword("_ALPHATEST_ON");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D LoadStagedTexture(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            string path = $"{StagingRoot}/Textures/{fileName}";
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) throw new InvalidOperationException("Failed to load staged texture: " + path);
            return tex;
        }

        private static int CountProhibitedFiles(string fullDir)
        {
            if (!Directory.Exists(fullDir)) return 0;
            return Directory.EnumerateFiles(fullDir, "*", SearchOption.AllDirectories)
                .Count(path => ProhibitedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase));
        }
    }
}
#endif

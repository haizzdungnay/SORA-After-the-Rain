using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Sora.AfterTheRain.Demo
{
    /// <summary>Editor-only entry point for inspecting the ignored NTR Master local import.</summary>
    public static class NtrMasterLocalPreviewMenu
    {
        private const string Root = "Assets/SORA/Characters/LocalImported/NTRMaster/";
        private const string PreviewScene = Root + "Preview/NTRMasterLocalPreview.unity";
        private const string GameplayScene = "Assets/SORA/Scenes/SORA_Prototype.unity";

        private enum Finish { Face, Skin, Hair, Cloth, Coated, Atlas }

        [MenuItem("SORA/NTR Master/Prepare local character materials")]
        public static void PrepareMaterials()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/SORA/Characters/SoraCharacterToon.shader");
            if (!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Character Toon shader unavailable");

            T Load<T>(string file) where T : Object
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(Root + file);
                if (!asset) throw new FileNotFoundException("Missing local NTR asset", Root + file);
                return asset;
            }

            var changes = new List<Action>();
            void Prepare(string name, Finish finish, float bump, params (string property, string file)[] maps)
            {
                var mat = Load<Material>("Materials/" + name + ".mat");
                if (!mat.GetTexture("_BaseMap") || (bump > 0 && !mat.GetTexture("_BumpMap")))
                    throw new InvalidOperationException("Incomplete local material " + name);
                var textures = Array.ConvertAll(maps, map => Load<Texture2D>("Textures/" + map.file + ".png"));
                changes.Add(() =>
                {
                    // Preserve the importer’s culling, draw order and alpha cutout on the inner layers.
                    int queue = mat.renderQueue;
                    bool overlay = queue >= (int)RenderQueue.Transparent;
                    bool cutout = queue == (int)RenderQueue.AlphaTest;
                    mat.shader = shader;
                    mat.shaderKeywords = new[] { "_FINISH_" + finish.ToString().ToUpperInvariant() };
                    if (cutout) mat.EnableKeyword("_ALPHATEST_ON");
                    mat.SetFloat("_Finish", (int)finish);
                    mat.SetFloat("_BumpScale", bump);
                    mat.SetFloat("_SrcBlend", (float)(overlay ? BlendMode.SrcAlpha : BlendMode.One));
                    mat.SetFloat("_DstBlend", (float)(overlay ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                    mat.SetFloat("_ZWrite", overlay ? 0 : 1);
                    mat.renderQueue = queue;
                    foreach (string pass in new[] { "ShadowCaster", "DepthOnly", "DepthNormals" })
                        mat.SetShaderPassEnabled(pass, !overlay);
                    for (int i = 0; i < maps.Length; i++) mat.SetTexture(maps[i].property, textures[i]);
                    EditorUtility.SetDirty(mat);
                    AssetDatabase.SaveAssetIfDirty(mat);
                });
            }

            Prepare("Shinano_face_eye_kikyo", Finish.Face, 0, ("_ShadowMask", "Shinano_face_Shadow_mask1"),
                ("_StrengthMask", "Shinano_face_Shadow_mask2"), ("_AccentMask", "Shinano_face_emission_mask"),
                ("_TintMask", "Shinano_face_color_mask"));
            Prepare("Shinano_face_alpha", Finish.Face, 0);
            Prepare("Shinano_body_clip", Finish.Skin, 0, ("_ClipMask", "Shinano_mask"),
                ("_ShadowMask", "Shinano_body_Shadow_mask"), ("_RimMask", "Shinano_body_lim_mask"));
            Prepare("Shinano_hair_white", Finish.Hair, .5f, ("_RimMask", "Shinano_hair_lim_mask"),
                ("_AccentMask", "Shinano_hair_emission_mask"), ("_TintMask", "Shinano_hair_mesh_mask1"), ("_MatCap", "Matcap"));
            Prepare("Shinano_costume", Finish.Cloth, .5f, ("_RimMask", "Shinano_costume_lim_mask"));
            Prepare("Shinano_body_LatexServant", Finish.Coated, 1.5f, ("_AccentMask", "Shinano_LatexServant_Bodytex_Metallic"),
                ("_MatCap", "LatexServant_Matcap"), ("_RimMask", "Shinano_body_lim_mask"));
            Prepare("_SS_Shinano_LatexServant", Finish.Coated, 1.2f, ("_AccentMask", "LatexServant_Metallic"), ("_MatCap", "LatexServant_Matcap"));
            Prepare("M_Ren_Top", Finish.Atlas, 0);
            Prepare("M_Ren_Bottom", Finish.Atlas, 0);
            Prepare("M_Kevin_Head", Finish.Atlas, 0);
            Prepare("M_Kevin_HeadAlpha", Finish.Atlas, 0);
            Prepare("M_Kevin_Expressions", Finish.Atlas, 0);
            Prepare("M_Kevin_BodyAlpha", Finish.Skin, .5f);
            Prepare("M_Kevin_Hair1_Dark", Finish.Hair, 0);
            Prepare("M_Kevin_Costume1", Finish.Cloth, .6f);
            Prepare("M_Kevin_Costume2", Finish.Cloth, .6f);
            foreach (var apply in changes) apply();
        }

        [MenuItem("SORA/NTR Master/Prepare local gameplay gaits")]
        public static void PrepareGaits()
        {
            foreach (int twin in new[] { 0, 1 })
            {
                var controller = SoraCharacterModels.LoadLocalNtrController(twin) as AnimatorController;
                if (!controller) throw new InvalidOperationException("Missing NTR gameplay controller for twin " + twin);
                if (controller.layers[0].stateMachine.defaultState.motion is not BlendTree tree ||
                    tree.children.Length != 4 || !AssetDatabase.GetAssetPath(tree).StartsWith(Root))
                    throw new InvalidOperationException("Unexpected locomotion tree in " + controller.name);
                var children = tree.children;
                if (children[1].motion is not AnimationClip walk || children[3].motion is not AnimationClip run ||
                    walk.name != (twin == 0 ? "Walking" : "KA_Walk04") ||
                    run.name != (twin == 0 ? "Running" : "KA_Run01") ||
                    !AssetDatabase.GetAssetPath(walk).StartsWith(Root) || !AssetDatabase.GetAssetPath(run).StartsWith(Root))
                    throw new InvalidOperationException("Unexpected NTR gait clips in " + controller.name);
                children[1].timeScale = twin == 0 ? .88f : 1.38f;
                children[2].motion = run;
                children[2].timeScale = .92f;
                children[3].timeScale = 1.4f;
                tree.children = children;
                EditorUtility.SetDirty(tree);

                // Heel strikes in the original 30 Hz clips. The two rigs lead with opposite feet.
                void Contacts(AnimationClip clip, int first, int second)
                {
                    var events = new List<AnimationEvent>(clip.events);
                    events.RemoveAll(e => e.functionName == "Footstep");
                    events.Add(new AnimationEvent { functionName = "Footstep", time = first / 30f, intParameter = 1 - twin, messageOptions = SendMessageOptions.DontRequireReceiver });
                    events.Add(new AnimationEvent { functionName = "Footstep", time = second / 30f, intParameter = twin, messageOptions = SendMessageOptions.DontRequireReceiver });
                    AnimationUtility.SetAnimationEvents(clip, events.ToArray());
                    EditorUtility.SetDirty(clip);
                    AssetDatabase.SaveAssetIfDirty(clip);
                }
                if (twin == 0) Contacts(walk, 23, 8);
                else Contacts(walk, 30, 10);
                Contacts(run, 1, 12);
                AssetDatabase.SaveAssetIfDirty(controller);
            }
        }

        [MenuItem("SORA/NTR Master/Open and Play SORA gameplay")]
        public static void OpenGameplay()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(GameplayScene))
            {
                Debug.LogWarning("SORA: gameplay scene is missing. Use SORA > 1. Generate Demo Scene first.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(GameplayScene);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("SORA/NTR Master/Open local preview scene")]
        public static void OpenPreviewScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("SORA: stop Play Mode before opening the NTR Master preview scene.");
                return;
            }

            var servant = AssetDatabase.LoadAssetAtPath<GameObject>(
                Root + "Prefabs/Preview/Shinano_Servant_NeutralPreview.prefab");
            var cloth = AssetDatabase.LoadAssetAtPath<GameObject>(
                Root + "Prefabs/Preview/Shinano_Cloth_NeutralPreview.prefab");
            var ren = AssetDatabase.LoadAssetAtPath<GameObject>(
                Root + "Prefabs/Preview/Ren_NeutralPreview.prefab");
            var kevin = AssetDatabase.LoadAssetAtPath<GameObject>(
                Root + "Prefabs/Preview/Kevin_NeutralPreview.prefab");
            if (servant == null || cloth == null)
            {
                Debug.LogWarning("SORA: NTR Master local preview assets are not imported. Run python Tools/import_ntr_master_local.py first.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rootObject = new GameObject("NTR Master Local Preview - neutral clips");
            InstantiatePreview(cloth, rootObject.transform, new Vector3(-1.95f, 0f, 0f));
            InstantiatePreview(servant, rootObject.transform, new Vector3(-0.65f, 0f, 0f));
            if (ren != null) InstantiatePreview(ren, rootObject.transform, new Vector3(0.65f, 0f, 0f));
            if (kevin != null) InstantiatePreview(kevin, rootObject.transform, new Vector3(1.95f, 0f, 0f));
            CreatePreviewCamera(rootObject.transform);
            CreatePreviewLight(rootObject.transform, new Vector3(25f, -25f, 15f), 1.4f);
            CreatePreviewLight(rootObject.transform, new Vector3(-25f, 20f, -10f), 0.8f);

            Directory.CreateDirectory(Path.GetDirectoryName(PreviewScene));
            EditorSceneManager.SaveScene(scene, PreviewScene);
            Selection.activeGameObject = rootObject;
            Debug.Log("SORA: NTR Master local preview opened (Shinano Cloth, Shinano Servant, Ren, Kevin).");
        }

        [MenuItem("SORA/NTR Master/Select local preview prefabs")]
        private static void SelectPreviewPrefabs()
        {
            var prefabs = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Preview/Shinano_Cloth_NeutralPreview.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Preview/Shinano_Servant_NeutralPreview.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Preview/Ren_NeutralPreview.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Preview/Kevin_NeutralPreview.prefab"),
            };
            Selection.objects = System.Array.FindAll(prefabs, prefab => prefab != null);
            if (Selection.objects.Length == 0)
                Debug.LogWarning("SORA: NTR Master local preview assets are not imported in this checkout.");
            else
                EditorGUIUtility.PingObject(Selection.activeObject);
        }

        private static void InstantiatePreview(GameObject prefab, Transform parent, Vector3 position)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            instance.transform.localRotation = Quaternion.identity;
            instance.name = prefab.name;
        }

        private static void CreatePreviewCamera(Transform parent)
        {
            var cameraObject = new GameObject("NTR Master Preview Camera");
            cameraObject.transform.SetParent(parent, false);
            cameraObject.transform.position = new Vector3(0f, 1.15f, 5.4f);
            cameraObject.transform.LookAt(new Vector3(0f, 0.85f, 0f));
            var camera = cameraObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 32f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.13f, 0.17f, 0.23f);
            cameraObject.AddComponent<AudioListener>();
        }

        private static void CreatePreviewLight(Transform parent, Vector3 euler, float intensity)
        {
            var lightObject = new GameObject("NTR Master Preview Light");
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.rotation = Quaternion.Euler(euler);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.color = Color.white;
            light.shadows = LightShadows.Soft;
        }

        [MenuItem("SORA/NTR Master/Select local neutral controller")]
        private static void SelectNeutralController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                Root + "Controllers/SoraNtrNeutralLocomotion.controller");
            Selection.activeObject = controller;
            if (controller == null)
                Debug.LogWarning("SORA: NTR Master local neutral controller is not imported in this checkout.");
            else
                EditorGUIUtility.PingObject(controller);
        }

        [MenuItem("SORA/NTR Master/Select local gameplay controller")]
        private static void SelectGameplayController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                Root + "Resources/SoraCharacters/SoraNtrGameplay.controller");
            Selection.activeObject = controller;
            if (controller == null)
                Debug.LogWarning("SORA: NTR Master local gameplay controller is not imported in this checkout.");
            else
                EditorGUIUtility.PingObject(controller);
        }

        [MenuItem("SORA/NTR Master/Validate local complete models")]
        private static void ValidateLocalCompleteModels()
        {
            var controller = SoraCharacterModels.LoadLocalNtrController();
            Debug.Log("SORA NTR: SoraNtrGameplay loaded=" + (controller != null));
            foreach (var model in SoraCharacterModels.LocalOnly)
            {
                var prefab = model.Prefab;
                if (prefab == null)
                {
                    Debug.LogWarning("SORA NTR: missing prefab for " + model.Id);
                    continue;
                }
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                try
                {
                    var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    var shaders = new System.Collections.Generic.HashSet<string>();
                    foreach (var renderer in renderers)
                        foreach (var mat in renderer.sharedMaterials)
                            if (mat != null && mat.shader != null) shaders.Add(mat.shader.name);
                    var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds();
                    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                    Debug.Log($"SORA NTR: {model.Id} renderers={renderers.Length} height={bounds.size.y:F3} shaders=[{string.Join(", ", shaders)}]");
                }
                finally { Object.DestroyImmediate(instance); }
            }
        }

        [Serializable]
        private sealed class PreviewReport
        {
            public List<ModelPreviewInfo> models = new List<ModelPreviewInfo>();
        }

        [Serializable]
        private sealed class ModelPreviewInfo
        {
            public string id;
            public int renderers;
            public int missingBaseMaps;
            public int blendShapes;
            public bool hasBlinkBinding;
            public bool hasSmileBinding;
            public float height;
            public string[] shaders;
        }

        [MenuItem("SORA/NTR Master/Capture complete model preview PNG")]
        public static void CapturePreview()
        {
            var clothPrefab = SoraCharacterModels.Find("ShinanoClothNTR")?.Prefab;
            var servantPrefab = SoraCharacterModels.Find("ShinanoServantNTR")?.Prefab;
            var renPrefab = SoraCharacterModels.Find("RenNTR")?.Prefab;
            var kevinPrefab = SoraCharacterModels.Find("KevinNTR")?.Prefab;
            if (clothPrefab == null || servantPrefab == null || renPrefab == null || kevinPrefab == null)
                throw new InvalidOperationException("Missing one or more NTR local prefabs (ShinanoClothNTR, ShinanoServantNTR, RenNTR, KevinNTR). Run python Tools/import_ntr_master_local.py first.");

            const string outDir = "Artifacts/NTRMasterPreview";
            Directory.CreateDirectory(outDir);
            var scene = EditorSceneManager.NewPreviewScene();
            RenderTexture target = null;
            Texture2D image = null;
            var report = new PreviewReport();

            try
            {
                var entries = new[]
                {
                    (Id: "ShinanoClothNTR", Prefab: clothPrefab, X: -1.95f),
                    (Id: "ShinanoServantNTR", Prefab: servantPrefab, X: -0.65f),
                    (Id: "RenNTR", Prefab: renPrefab, X: 0.65f),
                    (Id: "KevinNTR", Prefab: kevinPrefab, X: 1.95f),
                };

                foreach (var entry in entries)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(entry.Prefab, scene);
                    var info = PreparePreviewInstance(entry.Id, instance, entry.X);
                    report.models.Add(info);
                }

                foreach (var angles in new[] { new Vector3(24f, 160f, 0f), new Vector3(18f, -30f, 0f) })
                {
                    var light = new GameObject("NTR Preview Light").AddComponent<Light>();
                    SceneManager.MoveGameObjectToScene(light.gameObject, scene);
                    light.type = LightType.Directional;
                    light.intensity = angles.y > 0f ? 1.4f : 0.7f;
                    light.color = Color.white;
                    light.transform.rotation = Quaternion.Euler(angles);
                }

                var camera = new GameObject("NTR Preview Camera").AddComponent<Camera>();
                SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                camera.fieldOfView = 35f;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 100f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.16f, 0.20f, 0.26f);

                target = new RenderTexture(1920, 1080, 24);
                image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                camera.targetTexture = target;

                RenderShot(camera, target, image, new Vector3(0f, 0.96f, 5.2f), new Vector3(0f, 0.90f, 0f),
                    Path.Combine(outDir, "ntr-models-fullbody.png"));
                RenderShot(camera, target, image, new Vector3(-1.30f, 0.92f, 3.25f), new Vector3(-1.30f, 0.85f, 0f),
                    Path.Combine(outDir, "shinano-fullbody.png"));
                RenderShot(camera, target, image, new Vector3(-1.30f, 1.40f, 1.65f), new Vector3(-1.30f, 1.38f, 0f),
                    Path.Combine(outDir, "shinano-closeup.png"));
                RenderShot(camera, target, image, new Vector3(1.30f, 1.54f, 1.75f), new Vector3(1.30f, 1.52f, 0f),
                    Path.Combine(outDir, "male-closeup.png"));

                camera.targetTexture = null;
                File.WriteAllText(Path.Combine(outDir, "preview-report.json"), JsonUtility.ToJson(report, true));
                Debug.Log("SORA NTR: rendered 4-model preview PNGs to " + outDir);
            }
            finally
            {
                RenderTexture.active = null;
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (image != null) Object.DestroyImmediate(image);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static ModelPreviewInfo PreparePreviewInstance(string id, GameObject instance, float xPos)
        {
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            var modelDef = SoraCharacterModels.Find(id);
            float targetHeight = modelDef != null ? modelDef.Height : 1.65f;

            var animator = instance.GetComponentInChildren<Animator>();
            int blendShapes = 0;
            bool hasBlink = false;
            bool hasSmile = false;
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.Rebind();
                animator.Update(0.05f);
                var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var toes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
                if (foot != null && toes != null && toes.position.z < foot.position.z)
                    instance.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

                var expr = animator.GetComponent<SoraCharacterExpression>() ?? animator.gameObject.AddComponent<SoraCharacterExpression>();
                expr.Initialize(null);
                expr.SetExpression(CharacterExpression.Happy);
                blendShapes = expr.BlendShapeCount;
                hasBlink = expr.HasBlinkBinding;
                hasSmile = expr.HasSmileBinding;
            }

            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var shaders = new HashSet<string>();
            int missingBaseMaps = 0;
            var points = new List<Vector3>();

            foreach (var smr in renderers)
            {
                smr.updateWhenOffscreen = true;
                foreach (var mat in smr.sharedMaterials)
                {
                    if (mat == null) continue;
                    if (mat.shader != null) shaders.Add(mat.shader.name);
                    if (!mat.HasProperty("_BaseMap") || mat.GetTexture("_BaseMap") == null) missingBaseMaps++;
                }
                if (smr.sharedMesh == null) continue;
                var baked = new Mesh();
                try
                {
                    smr.BakeMesh(baked, true);
                    foreach (var v in baked.vertices)
                        points.Add(smr.transform.TransformPoint(v));
                }
                finally { Object.DestroyImmediate(baked); }
            }

            float measuredHeight = targetHeight;
            if (points.Count > 0)
            {
                var bounds = new Bounds(points[0], Vector3.zero);
                for (int i = 1; i < points.Count; i++) bounds.Encapsulate(points[i]);
                if (bounds.size.y > 0.5f && bounds.size.y < 3.0f)
                {
                    float scale = targetHeight / bounds.size.y;
                    instance.transform.localScale = Vector3.one * scale;
                    instance.transform.position = new Vector3(xPos - bounds.center.x * scale, -bounds.min.y * scale, -bounds.center.z * scale);
                    measuredHeight = bounds.size.y * scale;
                }
                else
                {
                    instance.transform.position = new Vector3(xPos, 0f, 0f);
                }
            }
            else
            {
                instance.transform.position = new Vector3(xPos, 0f, 0f);
            }

            var shaderArray = new string[shaders.Count];
            shaders.CopyTo(shaderArray);
            return new ModelPreviewInfo
            {
                id = id,
                renderers = renderers.Length,
                missingBaseMaps = missingBaseMaps,
                blendShapes = blendShapes,
                hasBlinkBinding = hasBlink,
                hasSmileBinding = hasSmile,
                height = measuredHeight,
                shaders = shaderArray,
            };
        }

        private static void RenderShot(Camera camera, RenderTexture target, Texture2D image, Vector3 position, Vector3 lookAt, string path)
        {
            camera.transform.position = position;
            camera.transform.LookAt(lookAt);
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }

    }
}

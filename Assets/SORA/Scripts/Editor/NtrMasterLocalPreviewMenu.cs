using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sora.AfterTheRain.Demo
{
    /// <summary>Editor-only entry point for inspecting the ignored NTR Master local import.</summary>
    public static class NtrMasterLocalPreviewMenu
    {
        private const string Root = "Assets/SORA/Characters/LocalImported/NTRMaster/";
        private const string PreviewScene = Root + "Preview/NTRMasterLocalPreview.unity";
        private const string GameplayScene = "Assets/SORA/Scenes/SORA_Prototype.unity";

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
            if (servant == null || cloth == null)
            {
                Debug.LogWarning("SORA: NTR Master local preview assets are not imported. Run python Tools/import_ntr_master_local.py first.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rootObject = new GameObject("NTR Master Local Preview - neutral clips");
            InstantiatePreview(servant, rootObject.transform, new Vector3(-0.95f, 0f, 0f));
            InstantiatePreview(cloth, rootObject.transform, new Vector3(0.95f, 0f, 0f));
            CreatePreviewCamera(rootObject.transform);
            CreatePreviewLight(rootObject.transform, new Vector3(25f, -25f, 15f), 1.4f);
            CreatePreviewLight(rootObject.transform, new Vector3(-25f, 20f, -10f), 0.8f);

            Directory.CreateDirectory(Path.GetDirectoryName(PreviewScene));
            EditorSceneManager.SaveScene(scene, PreviewScene);
            Selection.activeGameObject = rootObject;
            Debug.Log("SORA: NTR Master local preview opened. Left = Shinano Servant, right = Shinano Cloth.");
        }

        [MenuItem("SORA/NTR Master/Select local preview prefabs")]
        private static void SelectPreviewPrefabs()
        {
            var prefabs = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Preview/Shinano_Servant_NeutralPreview.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Preview/Shinano_Cloth_NeutralPreview.prefab"),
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
                Root + "Controllers/SoraNtrGameplay.controller");
            Selection.activeObject = controller;
            if (controller == null)
                Debug.LogWarning("SORA: NTR Master local gameplay controller is not imported in this checkout.");
            else
                EditorGUIUtility.PingObject(controller);
        }

    }
}

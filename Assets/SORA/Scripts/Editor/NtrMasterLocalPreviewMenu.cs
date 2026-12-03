using UnityEditor;
using UnityEngine;

namespace Sora.AfterTheRain.Demo
{
    /// <summary>Editor-only entry point for inspecting the ignored NTR Master local import.</summary>
    public static class NtrMasterLocalPreviewMenu
    {
        private const string Root = "Assets/SORA/Characters/LocalImported/NTRMaster/";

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

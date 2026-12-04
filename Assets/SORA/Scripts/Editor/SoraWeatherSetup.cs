#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Sora.AfterTheRain.Demo.Editor
{
    public static class SoraWeatherSetup
    {
        private const string Folder = "Assets/SORA/Resources/Weather/";

        [MenuItem("SORA/Weather/Prepare Saltline Weather Assets")]
        public static void Prepare()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string name in new[] { "detail", "detail-normal" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + name + ".png");
                if (importer == null) throw new InvalidOperationException("Missing Saltline weather texture " + name);
                importer.textureType = name == "detail-normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.isReadable = name == "detail";
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.maxTextureSize = 512;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            var puddle = Material("Puddle", "SORA/Weather/Puddle");
            puddle.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "detail.png"));
            puddle.SetTexture("_DetailNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "detail-normal.png"));
            var rain = Material("Rain", "SORA/Weather/RainSplash");
            rain.SetFloat("_Splash", 0);
            var splash = Material("Splash", "SORA/Weather/RainSplash");
            splash.SetFloat("_Splash", 1);
            EditorUtility.SetDirty(rain);
            EditorUtility.SetDirty(splash);
            foreach (string name in new[] { "rain-v0", "rain_interior-v0", "wind-v0", "thunder-v0", "thunder-v1" })
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(Folder + name + ".wav");
                if (importer == null) throw new InvalidOperationException("Missing weather audio " + name);
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = .7f;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Folder + "NightVolume.asset");
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, Folder + "NightVolume.asset");
                profile.Add<Bloom>(true);
                profile.Add<Tonemapping>(true);
                profile.Add<ColorAdjustments>(true);
                foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            }
            if (profile.TryGet(out Bloom bloom))
            {
                bloom.intensity.Override(.18f);
                bloom.threshold.Override(1.4f);
                EditorUtility.SetDirty(bloom);
            }
            if (profile.TryGet(out Tonemapping tone)) tone.mode.Override(TonemappingMode.Neutral);
            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(.2f);
                color.contrast.Override(8);
                color.saturation.Override(4);
                EditorUtility.SetDirty(color);
            }
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/SORA/Settings/SoraPipeline.asset");
            if (pipeline != null)
            {
                pipeline.maxAdditionalLightsCount = 8;
                var settings = new SerializedObject(pipeline);
                settings.FindProperty("m_MainLightShadowsSupported").boolValue = true;
                settings.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
                settings.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
                settings.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 2048;
                settings.FindProperty("m_AdditionalLightsShadowResolutionTierLow").intValue = 256;
                settings.FindProperty("m_AdditionalLightsShadowResolutionTierMedium").intValue = 512;
                settings.FindProperty("m_AdditionalLightsShadowResolutionTierHigh").intValue = 1024;
                settings.FindProperty("m_ShadowDistance").floatValue = 35f;
                settings.FindProperty("m_SoftShadowsSupported").boolValue = true;
                settings.FindProperty("m_SoftShadowQuality").intValue = 2;
                settings.FindProperty("m_ReflectionProbeBlending").boolValue = true;
                settings.FindProperty("m_ReflectionProbeBoxProjection").boolValue = true;
                settings.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pipeline);
            }
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/SORA/Settings/SoraRenderer.asset");
            if (renderer != null)
            {
                var serialized = new SerializedObject(renderer);
                var post = serialized.FindProperty("postProcessData");
                if (post.objectReferenceValue == null)
                {
                    post.objectReferenceValue = AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                        "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                    if (post.objectReferenceValue == null) throw new InvalidOperationException("URP PostProcessData missing");
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                ScreenSpaceAmbientOcclusion ssao = null;
                foreach (var feature in renderer.rendererFeatures)
                {
                    if (feature is ScreenSpaceAmbientOcclusion existing)
                    {
                        ssao = existing;
                        break;
                    }
                }
                if (ssao == null)
                {
                    ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                    ssao.name = "ScreenSpaceAmbientOcclusion";
                    AssetDatabase.AddObjectToAsset(ssao, renderer);
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long localId);
                    var features = serialized.FindProperty("m_RendererFeatures");
                    var featureMap = serialized.FindProperty("m_RendererFeatureMap");
                    int index = features.arraySize;
                    features.arraySize++;
                    features.GetArrayElementAtIndex(index).objectReferenceValue = ssao;
                    featureMap.arraySize++;
                    featureMap.GetArrayElementAtIndex(index).longValue = localId;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                var ssaoSerialized = new SerializedObject(ssao);
                var ssaoSettings = ssaoSerialized.FindProperty("m_Settings");
                if (ssaoSettings != null)
                {
                    ssaoSettings.FindPropertyRelative("AOMethod").enumValueIndex = 0; // BlueNoise
                    ssaoSettings.FindPropertyRelative("Source").enumValueIndex = 1; // DepthNormals
                    ssaoSettings.FindPropertyRelative("Downsample").boolValue = false;
                    ssaoSettings.FindPropertyRelative("AfterOpaque").boolValue = false;
                    ssaoSettings.FindPropertyRelative("Intensity").floatValue = 0.95f;
                    ssaoSettings.FindPropertyRelative("DirectLightingStrength").floatValue = 0.15f;
                    ssaoSettings.FindPropertyRelative("Radius").floatValue = 0.28f;
                    ssaoSettings.FindPropertyRelative("Falloff").floatValue = 35f;
                    ssaoSettings.FindPropertyRelative("Samples").enumValueIndex = 1; // Medium (8 samples)
                    ssaoSettings.FindPropertyRelative("BlurQuality").enumValueIndex = 0; // High (Bilateral)
                    ssaoSerialized.ApplyModifiedPropertiesWithoutUndo();
                }
                ssao.SetActive(true);
                EditorUtility.SetDirty(ssao);
                renderer.SetDirty();
                EditorUtility.SetDirty(renderer);
            }
            EditorUtility.SetDirty(puddle);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            Debug.Log("SORA WEATHER SETUP: textures/audio, materials, night Volume and renderer post-process prepared.");
        }

        private static Material Material(string name, string shaderName)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Weather shader missing: " + shaderName);
            material = new Material(shader) { name = "SORA Weather " + name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
#endif

using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Sora.AfterTheRain.Demo.Editor
{
    // Only the local material refers to the maps. GLBs are never copied into Assets.
    public sealed class SoraCitySurfaces : AssetPostprocessor
    {
        const string Root = "Assets/SORA/Environment/LocalImported/City/";
        const string Active = Root + "Resources/CitySurfaces/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root, StringComparison.Ordinal)) return;
            var texture = (TextureImporter)assetImporter;
            bool decal = Path.GetFileName(assetPath).StartsWith("DEC-", StringComparison.Ordinal);
            bool print = Path.GetFileName(assetPath).StartsWith("ANH-", StringComparison.Ordinal);
            bool normal = assetPath.EndsWith("_NormalGL.png", StringComparison.Ordinal);
            bool height = assetPath.EndsWith("_Height.png", StringComparison.Ordinal);
            texture.sRGBTexture = decal || print || assetPath.EndsWith("_BaseColor.png", StringComparison.Ordinal);
            texture.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.wrapMode = decal || print ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.maxTextureSize = 4096;
            texture.mipmapEnabled = true;
            texture.anisoLevel = 4;
            var platform = texture.GetPlatformTextureSettings("Standalone");
            platform.overridden = true;
            platform.maxTextureSize = 4096;
            platform.format = decal || print ? TextureImporterFormat.Automatic :
                height ? TextureImporterFormat.R16 : normal ? TextureImporterFormat.BC5 :
                texture.sRGBTexture ? TextureImporterFormat.BC7 : TextureImporterFormat.BC4;
            texture.SetPlatformTextureSettings(platform);
        }

        [MenuItem("SORA/Alley/Prepare local city surfaces")]
        public static void Prepare()
        {
            // Metres per tile and peak-to-valley relief in mm from each local source graph.
            float[] metres = { 2, 1.8f, 2.4f, 2, 3, 1.6f, 1.2f, .8f, 1, 3 };
            float[] relief = { 1.9485f, 5.2198f, 68.157f, 4.0499f, 2.2043f, 19.3482f, 2.325f, 10.0973f, 1.6342f, 1.9108f };
            for (int i = 1; i <= metres.Length; i++)
            {
                if (i != 1 && !File.Exists($"LocalReferenceAssets/CityInbox/Files/MAT-{i:D2}/MAT-{i:D2}_BaseColor.png")) continue;
                PrepareTile($"MAT-{i:D2}", metres[i-1], relief[i-1], i == 1 || i == 10);
            }
            foreach (string id in new[] { "DEC-02", "DEC-03", "DEC-04", "ANH-05", "ANH-06" })
            {
                string file = id + ".png";
                string source = Path.Combine("LocalReferenceAssets/CityInbox/Files", id, file);
                string path = (id.StartsWith("ANH-") ? Active : Root) + file;
                if (!File.Exists(source) || File.Exists(path)) continue;
                File.Copy(source, path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        static void PrepareTile(string tile, float metres, float relief, bool active)
        {
            string path = (active ? Active : Root) + tile + ".mat";
            if (File.Exists(path)) return;
            var shader = Shader.Find("SORA/City Plaster");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("City plaster shader unavailable");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.Refresh();
            var mat = new Material(shader) { enableInstancing = true };
            try
            {
                mat.SetFloat("_TileMetres", metres);
                mat.SetFloat("_Relief", relief * .001f);
                mat.SetFloat("_Runoff", tile == "MAT-01" ? 1 : 0);
                foreach (string channel in new[] { "BaseColor", "NormalGL", "Roughness", "AO", "Height", "Metallic", "Stain" })
                {
                    if (channel == "Stain" && tile != "MAT-01") continue;
                    string id = channel == "Stain" ? "DEC-01" : tile;
                    string file = id + (channel == "Stain" ? "" : "_" + channel) + ".png";
                    string source = Path.Combine("LocalReferenceAssets/CityInbox/Files", id, file);
                    string copy = Root + file;
                    if (!File.Exists(copy)) File.Copy(source, copy);
                    AssetDatabase.ImportAsset(copy, ImportAssetOptions.ForceSynchronousImport);
                    var map = AssetDatabase.LoadAssetAtPath<Texture2D>(copy);
                    if (!map || (channel != "Stain" && (map.width != 4096 || map.height != 4096)))
                        throw new InvalidDataException(copy);
                    mat.SetTexture(channel == "BaseColor" ? "_BaseMap" : "_" + channel, map);
                    Debug.Log($"SORA surface {file} {map.width}x{map.height} {map.graphicsFormat}");
                }
                AssetDatabase.CreateAsset(mat, path);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if (!AssetDatabase.Contains(mat)) UnityEngine.Object.DestroyImmediate(mat);
            }
        }
    }
}

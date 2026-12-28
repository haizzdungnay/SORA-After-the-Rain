using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Sora.AfterTheRain.Demo.Editor
{
    // Build missing Unity assets from the same color factors and PNGs as the Blender GLBs.
    public static class SoraAlleyImport
    {
        const string Art = "Assets/SORA/Alley/";
        const string Kit = "Assets/SORA/Resources/Alley/";

#pragma warning disable CS0649
        [Serializable] class Library { public Finish[] materials; }
        [Serializable] class Finish
        {
            public string name, texture, emissionMap, normalMap;
            public float[] baseColor, emissive;
            public float metallic, roughness, alphaCutoff;
            public bool doubleSided, transparent;
        }
#pragma warning restore CS0649

        static Texture2D Map(string name) => string.IsNullOrEmpty(name) ? null :
            AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/" + name + ".png") ?? throw new FileNotFoundException(name);

        static Material Create(Finish source)
        {
            var path = Art + "Materials/" + source.name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            float[] c = source.baseColor, e = source.emissive;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            mat.SetColor("_BaseColor", new Color(c[0], c[1], c[2], c[3]).gamma);
            mat.SetTexture("_BaseMap", Map(source.texture));
            mat.SetFloat("_Smoothness", 1 - source.roughness);
            mat.SetFloat("_Metallic", source.metallic);
            if (source.doubleSided) mat.SetFloat("_Cull", (int)CullMode.Off);
            if (source.alphaCutoff > 0)
            {
                mat.SetFloat("_AlphaClip", 1);
                mat.SetFloat("_Cutoff", source.alphaCutoff);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (source.transparent)
            {
                mat.SetFloat("_Surface", 1);
                mat.SetFloat("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetShaderPassEnabled("ShadowCaster", false);
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            if (e.Max() > 0)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(e[0], e[1], e[2]));
                mat.SetTexture("_EmissionMap", Map(source.emissionMap));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            if (!string.IsNullOrEmpty(source.normalMap))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", Map(source.normalMap));
                mat.SetFloat("_Smoothness", .42f);
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        [MenuItem("SORA/Alley/Build missing materials and prefabs")]
        public static void Build()
        {
            const string manifest = "Artifacts/AlleyExport/materials.json";
            if (!File.Exists(manifest))
                throw new FileNotFoundException("Run Tools/StreetExterior/ThreeJS/export.py first. See Docs/StreetExterior/ThreeJS-Alley.md", manifest);
            var data = JsonUtility.FromJson<Library>(File.ReadAllText(manifest));
            foreach (var m in data.materials)
                foreach (string id in new[] { m.name, m.texture, m.normalMap, m.emissionMap })
                    if (!string.IsNullOrEmpty(id) && !id.All(char.IsLetterOrDigit))
                        throw new InvalidDataException("Unexpected asset name in " + manifest);
            foreach (var name in new[] { "AsphaltNormal", "AsphaltRoughness", "AsphaltMetallicRoughness", "AsphaltNoise" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(Art + "Textures/" + name + ".png");
                if (!importer.sRGBTexture && (name != "AsphaltNormal" || importer.textureType == TextureImporterType.NormalMap)) continue;
                if (name == "AsphaltNormal") importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
            Directory.CreateDirectory(Art + "Materials");
            Directory.CreateDirectory(Kit + "Prefabs");
            AssetDatabase.Refresh();
            var materials = data.materials.ToDictionary(s => s.name, Create);
            string[] directions = { "North", "East", "Pavers", "Plaster", "Cedar", "Block" };
            string[] images = { "AsphaltBaseColor", "AsphaltBaseColor", "DrainGrit", "Plaster", "Siding", "BlockWall" };
            for (int i = 0; i < directions.Length; i++)
            {
                string path = Kit + directions[i] + ".mat";
                if (File.Exists(path)) continue;
                var ground = new Material(Shader.Find("SORA/Alley Paving"));
                ground.SetFloat("_Axis", i);
                ground.SetTexture("_BaseMap", Map(images[i]));
                ground.SetTexture("_Roughness", Map("AsphaltRoughness"));
                ground.SetTexture("_BumpMap", Map("AsphaltNormal"));
                AssetDatabase.CreateAsset(ground, path);
            }
            string[] effects = { "LightHalo", "HeadlightHalo", "CarShadow" };
            for (int i = 0; i < effects.Length; i++)
            {
                string path = Kit + effects[i] + ".mat";
                if (File.Exists(path)) continue;
                var effect = new Material(Shader.Find("SORA/Alley Glow"));
                effect.SetFloat("_Mode", i);
                effect.mainTexture = Map(i == 2 ? "CarShadow" : "Halo");
                AssetDatabase.CreateAsset(effect, path);
            }
            int built = 0;
            foreach (string file in Directory.GetFiles(Art + "Models", "*.glb"))
            {
                string id = Path.GetFileNameWithoutExtension(file);
                string path = Kit + "Prefabs/" + id + ".prefab";
                if (File.Exists(path)) continue;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(file.Replace('\\', '/'));
                if (!model) throw new InvalidDataException("glTFast could not load " + file);
                var instance = Object.Instantiate(model);
                try
                {
                    instance.name = id;
                    var renderers = instance.GetComponentsInChildren<MeshRenderer>();
                    if (renderers.Length == 0) throw new InvalidDataException(id);
                    foreach (var renderer in renderers)
                        renderer.sharedMaterials = renderer.sharedMaterials.Select(m => materials[m.name]).ToArray();
                    if (!PrefabUtility.SaveAsPrefabAsset(instance, path)) throw new IOException(path);
                    built++;
                }
                finally { Object.DestroyImmediate(instance); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"SORA ALLEY: {built} new prefabs, {materials.Count} shared materials.");
        }
    }
}

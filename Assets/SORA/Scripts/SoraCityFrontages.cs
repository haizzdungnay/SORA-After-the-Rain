using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using GLTFast;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Sora.AfterTheRain.Demo
{
    // Owner-local GLBs stay outside Assets. Each site is staged off-screen, then enabled as a unit.
    public sealed class SoraCityFrontages : MonoBehaviour
    {
        [Serializable] class Layout { public Site[] sites; }
        [Serializable] internal class Site { public string id; public Model[] models; public Box[] boxes; public Vector3 service, lamp; }
        [Serializable] internal class Model { public string id, replace; public float x, y, z, yaw; }
        [Serializable] internal class Box { public string name, finish; public float x, y, z, width, height, depth; public bool cover; }

        readonly List<GltfImport> imports = new();
        readonly List<Material> copies = new();
        readonly List<Mesh> combined = new();
        readonly List<Renderer> parked = new();
        readonly List<Light> headlights = new();
        readonly List<Light> porchLights = new();
        readonly List<(GameObject model, float range)> visuals = new();
        Vector3 lastEye = Vector3.positiveInfinity;
        float lastWet = -1f;
        readonly List<(Material material, float dry)> finishes = new();
        readonly Dictionary<string, GameObject> templates = new();
        static readonly int Roughness = Shader.PropertyToID("roughnessFactor");
        static readonly int Emission = Shader.PropertyToID("emissiveFactor");
        static string Files => Path.Combine(Path.GetDirectoryName(Application.dataPath), "LocalReferenceAssets", "CityInbox", "Files");
        public bool Ready { get; private set; }
        public int ModelCount => templates.Count;
        public int EmissionCount => copies.Count;
        internal static bool Available => Application.isPlaying && SoraNtrRuntimeDistrict.AllowLocalOverride &&
            SoraZoningRuntime.ActiveOptions?.AllowPrivateGlbLoading != false && Directory.Exists(Files);

        internal static bool Complete(SoraZoningPackage package, string root)
        {
            foreach (var m in package.Models.Values)
                if (m.Source.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) &&
                    (!SoraZoningMath.TryResolveSafeRelativePath(root, m.Source, out var file) || !File.Exists(file)))
                    return false;
            var layout = JsonUtility.FromJson<Layout>(Resources.Load<TextAsset>("Alley/CityFrontages").text);
            var models = layout.sites.Concat(package.Layouts.Values.Where(l => l.Sites != null).SelectMany(l => l.Sites))
                .SelectMany(s => s.models).Select(m => m.id).Distinct();
            return models.All(id => package.Models.ContainsKey(id) ||
                Regex.IsMatch(id, @"\A(?:NHA|SAN|CAY|DO|XE|HT|NEN)-[0-9]{2}\z") && File.Exists(Path.Combine(Files,id,id + ".glb")));
        }

        internal static void Mount(Transform city)
        {
            var root = new GameObject("SORA local frontages");
            root.transform.SetParent(city, true); // World X/Z already include the city offset.
            root.AddComponent<SoraCityFrontages>();
        }

        async void Start()
        {
            var token = destroyCancellationToken;
            try
            {
                var zoning = transform.parent != null ? transform.parent.GetComponent<SoraZoningAppliedMarker>() : null;
                var layout = JsonUtility.FromJson<Layout>(Resources.Load<TextAsset>("Alley/CityFrontages").text);
                var sites = layout.sites.AsEnumerable();
                if (zoning != null && zoning.Sites.Count > 0)
                    sites = sites.Where(s => !zoning.Sites.ContainsKey(s.id)).Concat(zoning.Sites.Values);
                foreach (var site in sites)
                {
                    token.ThrowIfCancellationRequested();
                    if (zoning != null && zoning.ShouldSkipFrontageSite(site.id))
                        continue;
                    var group = new GameObject(site.id);
                    group.SetActive(false);
                    group.transform.SetParent(transform, false);
                    try
                    {
                        foreach (var model in site.models)
                        {
                            if (zoning != null && zoning.ShouldSkipFrontageModel(site.id, new Vector3(model.x, model.y, model.z)))
                                continue;
                            await Place(group.transform, model, token);
                        }
                        foreach (var box in site.boxes)
                        {
                            if (zoning != null && zoning.ShouldSkipFrontageBox(site.id, box.name, new Vector3(box.x, box.y, box.z)))
                                continue;
                            AddBox(group.transform, box);
                        }
                        if (site.service != Vector3.zero) Connect(group.transform, site.service);
                        if (site.lamp != Vector3.zero)
                        {
                            var lamp = new GameObject("Porch light").AddComponent<Light>();
                            lamp.transform.SetParent(group.transform, false);
                            lamp.transform.position = site.lamp;
                            lamp.color = new Color(1f, .56f, .28f);
                            lamp.intensity = 1.26f;
                            lamp.range = 4.1f;
                            porchLights.Add(lamp);
                        }
                        // Never activate a new solid around a player who entered the empty plot during loading.
                        if (SoraDemoCore.Instance != null && SoraDemoCore.Instance.Characters.Exists(actor => actor && Array.Exists(site.boxes,
                            b => !b.cover && string.IsNullOrEmpty(b.finish) &&
                            Mathf.Abs(actor.transform.position.x - b.x) < b.width / 2 + .31f &&
                            Mathf.Abs(actor.transform.position.z - b.z) < b.depth / 2 + .31f)))
                            throw new InvalidOperationException("Frontage already occupied by a twin");
                        // D0130's crown crosses the roof of NHA-05 at its surveyed scale.
                        if (site.id == "H1-2-N")
                        {
                            var tree = transform.parent.GetComponentsInChildren<Transform>().FirstOrDefault(t =>
                                t.name == "Broadleaf" && Vector3.Distance(t.position, new Vector3(-7.18f, 0, -49.83f)) < .02f);
                            if (tree) tree.localScale *= .70f;
                        }
                        foreach (var item in site.models)
                            if (!string.IsNullOrEmpty(item.replace))
                                ReplaceVehicle(item);
                        if (site.id.StartsWith("XE-", StringComparison.Ordinal))
                        {
                            var car = site.boxes.Single();
                            SoraAlleyDistrict.ParkingShadow(group.transform, new Vector3(car.x, car.y - car.height * .5f + .009f, car.z), car.width, car.depth);
                        }
                        group.SetActive(true);
                        Physics.SyncTransforms();
                        if (site.boxes.Length > 0) transform.root.GetComponentInChildren<SoraWetSurfaces>()?.RefreshGround();
                        Debug.Log($"SORA frontage {site.id}: {site.models.Length} models, {site.boxes.Length} boxes");
                    }
                    catch (Exception ex) when (!token.IsCancellationRequested)
                    {
                        Destroy(group);
                        Debug.LogWarning($"SORA frontage {site.id} skipped: {ex.Message}");
                    }
                }
                // Optional local GLB visual upgrade for zoning new lots / parked vehicles.
                if (zoning != null && zoning.PendingGlbUpgrades.Count > 0)
                {
                    var upgradeGroup = new GameObject("ZoningGlbUpgrades");
                    upgradeGroup.transform.SetParent(transform, false);
                    foreach (var up in zoning.PendingGlbUpgrades)
                    {
                        token.ThrowIfCancellationRequested();
                        try
                        {
                            await Place(upgradeGroup.transform, new Model
                            {
                                id = up.ModelId, x = up.Position.x, y = up.Position.y, z = up.Position.z, yaw = up.Yaw
                            }, token);
                            if (up.FallbackObject != null) up.FallbackObject.SetActive(false);
                        }
                        catch (Exception ex) when (!token.IsCancellationRequested)
                        {
                            Debug.LogWarning($"SORA zoning GLB upgrade '{up.ModelId}' kept fallback: {ex.Message}");
                        }
                    }
                }
#if SORA_CITY_REVIEW
                if (Application.isBatchMode && Environment.GetCommandLineArgs().Contains("-cityProfile"))
                    StartCoroutine(ProfilePlayer(layout.sites.Length));
#endif
            }
            catch (Exception) when (token.IsCancellationRequested) { }
            catch (Exception ex) { Debug.LogException(ex); }
            finally { Ready = true; }
        }

        void ReplaceVehicle(Model item)
        {
            var city = transform.parent;
            if (item.replace == "Car")
            {
                var car = city.GetComponentsInChildren<BoxCollider>().Single(c => c.name == "Car" &&
                    Vector3.Distance(c.transform.position, new Vector3(item.x, item.y, item.z)) < .01f);
                parked.AddRange(car.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.name != "CarShadow"));
                headlights.AddRange(car.GetComponentsInChildren<Light>().Where(l => l.enabled));
                SetParked(false);
                return;
            }
            string prefix = "V05/KENNEY_CAR/" + item.replace + "/";
            var parts = city.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (parts.Length == 0) throw new InvalidDataException("No parked vehicle " + item.replace);
            parked.AddRange(parts.Where(r => r.enabled));
            SetParked(false);
        }

        void OnEnable() => SetParked(false);
        void OnDisable() => SetParked(true);

        void SetParked(bool visible)
        {
            var zoning = transform.parent != null ? transform.parent.GetComponent<SoraZoningAppliedMarker>() : null;
            foreach (var part in parked)
            {
                if (!part) continue;
                if (visible && zoning != null && zoning.IsObjectOwnedByWithdrawnVehicle(part.gameObject)) continue;
                part.enabled = visible;
            }
            foreach (var lamp in headlights)
            {
                if (!lamp) continue;
                if (visible && zoning != null && zoning.IsObjectOwnedByWithdrawnVehicle(lamp.gameObject)) continue;
                lamp.enabled = visible;
            }
        }

        async Task Place(Transform group, Model model, CancellationToken token)
        {
            string id = model.id;
            string local = null;
            var zoning = transform.parent.GetComponent<SoraZoningAppliedMarker>();
            if (zoning != null) zoning.GlbFiles.TryGetValue(id, out local);
            if ((local == null && !Regex.IsMatch(id, @"\A(?:NHA|SAN|CAY|DO|XE|HT|NEN)-[0-9]{2}\z")) ||
                !float.IsFinite(model.x) || !float.IsFinite(model.y) || !float.IsFinite(model.z) || !float.IsFinite(model.yaw))
                throw new InvalidDataException("Invalid frontage model");
            if (!templates.TryGetValue(id, out var template) || !template)
            {
                string file = local ?? Path.Combine(Files, id, id + ".glb");
                if (new FileInfo(file).Length > 64 * 1024 * 1024) throw new InvalidDataException(id);
                var bytes = await File.ReadAllBytesAsync(file, token);
                token.ThrowIfCancellationRequested();
                var materials = ReadMaterials(bytes);
                var gltf = new GltfImport();
                try
                {
                    var settings = new ImportSettings { GenerateMipMaps = true, AnisotropicFilterLevel = 4, TexturesReadable = true };
                    if (!await gltf.Load(bytes, importSettings: settings, cancellationToken: token))
                        throw new InvalidDataException("Cannot load " + id);
                    token.ThrowIfCancellationRequested();
                    template = new GameObject(id);
                    template.transform.SetParent(transform, false);
                    template.SetActive(false);
                    if (!await gltf.InstantiateMainSceneAsync(template.transform, token))
                        throw new InvalidDataException("Cannot instantiate " + id);
                    token.ThrowIfCancellationRequested();
                    Prepare(id, template, gltf, materials);
                    templates[id] = template;
                    imports.Add(gltf);
                }
                catch
                {
                    if (template) Destroy(template);
                    gltf.Dispose();
                    throw;
                }
            }
            var item = Instantiate(template, group, false);
            item.name = id;
            item.transform.SetPositionAndRotation(new Vector3(model.x, model.y, model.z), Quaternion.Euler(0, model.yaw, 0));
            item.SetActive(true);
            // No gameplay colliders live on visual instances. Retain parked vehicles and all nearby detail.
            if (string.IsNullOrEmpty(model.replace) && !group.name.StartsWith("XE-", StringComparison.Ordinal))
            {
                float range = id.StartsWith("NEN-") ? 73 : local != null || id.StartsWith("NHA-") ? 78 :
                    id is "CAY-02" or "CAY-06" ? 68 : id is "CAY-01" or "CAY-03" or "SAN-01" ? 50 : 36;
                visuals.Add((item, range));
                lastEye = Vector3.positiveInfinity;
            }
        }

        static JArray ReadMaterials(byte[] bytes)
        {
            if (bytes.Length < 28 || BitConverter.ToUInt32(bytes, 0) != 0x46546C67 ||
                BitConverter.ToUInt32(bytes, 4) != 2 || BitConverter.ToUInt32(bytes, 8) != bytes.Length ||
                BitConverter.ToUInt32(bytes, 16) != 0x4E4F534A)
                throw new InvalidDataException("Expected GLB 2.0");
            int length = BitConverter.ToInt32(bytes, 12);
            if (length <= 0 || length > bytes.Length - 28) throw new InvalidDataException("Invalid GLB header");
            var json = JObject.Parse(Encoding.UTF8.GetString(bytes, 20, length));
            if (json.SelectTokens("$..uri").Any() || json["cameras"] != null ||
                json["animations"] != null || json["extensions"]?["KHR_lights_punctual"] != null)
                throw new InvalidDataException("Only self-contained static GLBs are supported");
            return json["materials"] as JArray ?? throw new InvalidDataException("Missing materials");
        }

        void Prepare(string id, GameObject template, GltfImport gltf, JArray materials)
        {
            if (gltf.MaterialCount != materials.Count) throw new InvalidDataException(id + " material count");
            // Compress imported GLB textures in-place before substituting Resources materials.
            var seenTextures = new HashSet<Texture2D>();
            void CompressTexture(Texture2D tex)
            {
                if (!tex || !seenTextures.Add(tex) || !tex.isReadable) return;
                if ((tex.format == TextureFormat.RGBA32 || tex.format == TextureFormat.RGB24) &&
                    tex.width >= 4 && tex.height >= 4 && (tex.width & 3) == 0 && (tex.height & 3) == 0)
                    tex.Compress(false);
                tex.Apply(false, true);
            }
            for (int i = 0; i < gltf.TextureCount; i++)
                CompressTexture(gltf.GetTexture(i));
            for (int i = 0; i < gltf.MaterialCount; i++)
            {
                var mat = gltf.GetMaterial(i);
                if (!mat) continue;
                foreach (int propId in mat.GetTexturePropertyNameIDs())
                    CompressTexture(mat.GetTexture(propId) as Texture2D);
            }
            var replacements = new Dictionary<Material, Material>();
            for (int i = 0; i < materials.Count; i++)
            {
                var source = gltf.GetMaterial(i);
                if (!source || !source.shader.isSupported || source.shader.name == "Hidden/InternalErrorShader")
                    throw new InvalidDataException(id + " shader " + i);
                if (id == "NHA-01" && source.name == "Ivory" || id == "NHA-07" && source.name == "Enamel - cloud grey")
                {
                    var wall = Resources.Load<Material>(id == "NHA-01" ? "CitySurfaces/MAT-01" : "CitySurfaces/MAT-10");
                    if (wall && wall.shader.isSupported) replacements[source] = wall;
                }
                // East-facing facades receive direct sunset. Keep the blinds and reflective panes readable.
                if ((id is "NHA-03" or "NHA-04") && source.HasProperty("baseColorFactor"))
                {
                    var tint = source.GetColor("baseColorFactor");
                    source.SetColor("baseColorFactor", new Color(tint.r * .84f, tint.g * .85f, tint.b * .86f, tint.a));
                    if (source.HasProperty(Roughness) && (source.name.Contains("Glass") || source.name == "Glow.Dawn"))
                        source.SetFloat(Roughness, source.GetFloat(Roughness) * 2.2f);
                }
                var strength = materials[i]["extensions"]?["KHR_materials_emissive_strength"]?["emissiveStrength"];
                if (strength != null)
                {
                    float factor = (float)strength;
                    if (!source.HasProperty(Emission) || !float.IsFinite(factor) || factor < 0)
                        throw new InvalidDataException(id + " emission " + i);
                    var copy = new Material(source) { name = source.name };
                    copies.Add(copy);
                    var color = source.GetColor(Emission);
                    copy.SetColor(Emission, new Color(color.r * factor, color.g * factor, color.b * factor, color.a));
                    replacements[source] = copy;
                }
                if (source.HasProperty(Roughness) && (source.name == "Kawara" || source.name == "Enamel - cloud grey" ||
                    source.name == "Rain-aged copper" || source.name == "Folded graphite - zinc wash" ||
                    source.name == "ceramic" || source.name == "copper" || source.name == "mortar"))
                    finishes.Add((source, source.GetFloat(Roughness)));
            }
            var meshes = template.GetComponentsInChildren<MeshRenderer>(true);
            if (meshes.Length == 0) throw new InvalidDataException(id + " has no meshes");
            foreach (var r in meshes)
            {
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (replacements.TryGetValue(slots[i], out var replacement)) slots[i] = replacement;
                r.sharedMaterials = slots;
            }
            CombineOpaque(template, meshes);
            if (id.StartsWith("NEN-") || id.StartsWith("CAY-") || id.StartsWith("DO-") ||
                id.StartsWith("HT-") || id.StartsWith("SAN-") || id.StartsWith("XE-"))
            {
                // Keep directional shadow casting on buildings. Props, foliage and vehicles (which already have CarShadow quads) skip it.
                foreach (var r in template.GetComponentsInChildren<MeshRenderer>(true))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (id.StartsWith("DO-") || id.StartsWith("SAN-") || id.StartsWith("HT-") || id is "XE-04" or "XE-05")
            {
                // Small clutter and bikes skip wet-road reflection and use camera layerCullDistances.
                foreach (var r in template.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.GetComponent<Collider>() == null)
                        r.gameObject.layer = SoraRainReflection.DetailVisualLayer;
            }
            if (id.StartsWith("DO-") || id.StartsWith("HT-") || id.StartsWith("SAN-") || id.StartsWith("CAY-") || id.StartsWith("XE-"))
            {
                // Calibrated for QualitySettings.lodBias = 2.0 (Ultra) so distant high-poly props/cars cull while activeInHierarchy stays true.
                var lod = template.AddComponent<LODGroup>();
                float limit = id is "XE-01" or "XE-02" or "XE-03" ? .125f :
                    id is "XE-04" or "XE-05" ? .095f :
                    id == "HT-03" ? .105f :
                    id is "CAY-04" or "CAY-05" ? .11f :
                    id.StartsWith("DO-") || id.StartsWith("SAN-") || id.StartsWith("CAY-") ? .085f : .075f;
                lod.SetLODs(new[] { new LOD(limit, template.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).ToArray()) });
                lod.RecalculateBounds();
            }
        }

        // Keep glass and foliage sortable. Each opaque material stays within one swappable model.
        void CombineOpaque(GameObject root, MeshRenderer[] renderers)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            foreach (var r in renderers)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var slots = r.sharedMaterials;
                if (!mesh.isReadable || slots.Length != mesh.subMeshCount ||
                    Array.Exists(slots, m => m.renderQueue >= 2450)) continue;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (!groups.TryGetValue(slots[i], out var group)) groups.Add(slots[i], group = new());
                    group.Add(new CombineInstance { mesh = mesh, subMeshIndex = i,
                        transform = root.transform.worldToLocalMatrix * r.localToWorldMatrix });
                }
                r.enabled = false;
            }
            foreach (var pair in groups)
            {
                var mesh = new Mesh { name = pair.Key.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                combined.Add(mesh);
                mesh.CombineMeshes(pair.Value.ToArray());
                if (mesh.vertexCount == 0) throw new InvalidDataException("Empty mesh " + mesh.name);
                bool noren = root.name == "NHA-10" && mesh.name == "noren";
                bool disc = root.name == "HT-04" && mesh.name.EndsWith("enamel disc", StringComparison.Ordinal);
                if (noren || disc)
                {
                    var print = Resources.Load<Texture2D>(noren ? "CitySurfaces/ANH-05" : "CitySurfaces/ANH-06");
                    if (print)
                    {
                        var points = mesh.vertices;
                        var uv = new Vector2[points.Length];
                        for (int j = 0; j < points.Length; j++)
                        {
                            var p = points[j];
                            uv[j] = noren ? new Vector2((p.z - p.x + .624f) / 2.202f, (p.y - 1.766f) / .647f) :
                                new Vector2(.5f + p.x * (mesh.name.StartsWith("Front") ? -1 : 1) / .41f, .5f + (p.y - 2.15f) / .41f);
                        }
                        mesh.uv = uv;
                        pair.Key.SetTexture("baseColorTexture", print);
                        pair.Key.SetColor("baseColorFactor", Color.white);
                        pair.Key.SetTextureScale("baseColorTexture", Vector2.one);
                        pair.Key.SetTextureOffset("baseColorTexture", Vector2.zero);
                    }
                }
                mesh.UploadMeshData(true);
                var part = new GameObject(mesh.name);
                part.transform.SetParent(root.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = pair.Key;
            }
        }

        void Connect(Transform group, Vector3 end)
        {
            var cable = Resources.Load<GameObject>("Alley/Prefabs/ServiceDrop");
            if (!cable) return;
            Vector3 nearest = default;
            float distance = 19;
            foreach (var pole in transform.parent.GetComponentsInChildren<Transform>())
            {
                if (pole.name != "Pole") continue;
                var top = pole.TransformPoint(0, 6.841f, 0);
                if (Vector3.Distance(top, end) >= distance) continue;
                nearest = top;
                distance = Vector3.Distance(top, end);
            }
            var span = end - nearest;
            span.y = 0;
            if (distance >= 19 || span.sqrMagnitude < .01f) return;
            var drop = Instantiate(cable, nearest, Quaternion.LookRotation(span), group);
            drop.transform.localScale = new Vector3(1, (nearest.y - end.y) / 1.372f, span.magnitude / 5);
        }

        static void AddBox(Transform parent, Box b)
        {
            if (!(b.width > 0 && b.height > 0 && b.depth > 0) ||
                !float.IsFinite(b.width + b.height + b.depth + b.x + b.y + b.z))
                throw new InvalidDataException(b.name);
            var box = new GameObject(b.name).AddComponent<BoxCollider>();
            box.transform.SetParent(parent, false);
            box.center = new Vector3(b.x, b.y, b.z);
            box.size = new Vector3(b.width, b.height, b.depth);
            if (!string.IsNullOrEmpty(b.finish))
            {
                box.transform.localPosition = box.center;
                box.center = Vector3.zero;
                box.transform.localScale = box.size;
                box.size = Vector3.one;
                box.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                box.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Alley/" + b.finish);
                if (b.name == "Beyond boundary") box.enabled = false;
                if (b.name.EndsWith(" bed", StringComparison.Ordinal))
                {
                    var shrub = Resources.Load<GameObject>("Alley/Prefabs/Shrub");
                    if (!shrub) return;
                    int plants = Mathf.FloorToInt(b.width / .44f);
                    for (int i = 0; i < plants; i++)
                    {
                        float x = b.x - b.width / 2 + (i + .5f) * b.width / plants;
                        var at = new Vector3(x, b.y + b.height / 2, b.z - .35f + .06f * (i % 3));
                        var plant = Instantiate(shrub, at, Quaternion.Euler(0, i * 137, 0), parent);
                        plant.transform.localScale = Vector3.one * (.15f + .035f * (i % 3));
                    }
                }
            }
            if (!b.cover) return;
            box.gameObject.layer = SoraWeather.RainCoverLayer;
            box.excludeLayers = ~0;
            box.layerOverridePriority = 1;
        }

        void LateUpdate()
        {
            float wet = Shader.GetGlobalFloat("_SoraWetness");
            if (Mathf.Abs(wet - lastWet) >= 0.002f)
            {
                lastWet = wet;
                foreach (var finish in finishes)
                    if (finish.material) finish.material.SetFloat(Roughness, finish.dry * Mathf.Lerp(1, .66f, wet));
            }
            var cam = Camera.main;
            if (!cam) return;
            var eye = cam.transform.position;
            if ((lastEye - eye).sqrMagnitude < 1) return;
            lastEye = eye;
            foreach (var (model, range) in visuals)
            {
                if (!model) continue;
                float limit = model.activeSelf ? range + 3 : range;
                bool visible = (model.transform.position - eye).sqrMagnitude < limit * limit;
                if (visible != model.activeSelf) model.SetActive(visible);
            }
            bool overhead = eye.y > 30f;
            foreach (var lamp in porchLights)
            {
                if (!lamp) continue;
                if (overhead)
                {
                    if (!lamp.enabled) lamp.enabled = true;
                    continue;
                }
                Vector3 p = lamp.transform.position;
                float dx = p.x - eye.x;
                float dz = p.z - eye.z;
                float limit = lamp.enabled ? 36f : 32f;
                bool visible = dx * dx + dz * dz < limit * limit;
                if (visible != lamp.enabled) lamp.enabled = visible;
            }
        }

        void OnDestroy()
        {
            foreach (var m in copies) Destroy(m);
            foreach (var mesh in combined) Destroy(mesh);
            foreach (var gltf in imports) gltf.Dispose();
        }

#if SORA_CITY_REVIEW
        // Only in BuildCityReview. Use a rendered camera and unscaled time, never video capture timing.
        System.Collections.IEnumerator ProfilePlayer(int siteCount)
        {
            if (ModelCount != 40 || EmissionCount != 25 || transform.Cast<Transform>().Count(t => t.gameObject.activeSelf) != siteCount)
                throw new InvalidDataException("City review requires the full local package");
            var game = SoraDemoCore.Instance;
            game.SetModelSelectionOpen(false);
            game.enabled = false;
            foreach (var actor in game.Characters) actor.enabled = false;
            var twin = game.ActiveCharacter;
            var cc = twin.GetComponent<CharacterController>();
            var weather = FindFirstObjectByType<SoraWeather>();
            var cam = Camera.main;
            var rig = cam.GetComponent<SoraThirdPersonCamera>();
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            rig.SetTarget(twin.transform);
            rig.SetFirstPerson(true);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            int frames = 0;
            void Count(UnityEngine.Rendering.ScriptableRenderContext context, Camera c) { if (c == cam) frames++; }
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Count;
            // A batch player has a D3D device but no automatic presentation loop.
            for (int i = 0; i < 4; i++)
            {
                bool street = i >= 2;
                cc.enabled = false;
                twin.transform.SetPositionAndRotation(street ? new Vector3(-27,.04f,4) : new Vector3(-18,.04f,-12), Quaternion.Euler(0,90,0));
                cc.enabled = true;
                twin.ResetMotion();
                Physics.SyncTransforms();
                weather.AfterRain();
                if (i % 2 != 0) weather.Restore(new SoraWeatherState { kind = SoraWeatherKind.HeavyRain,
                    rain = 1, wetness = 1, puddles = .9f, automaticCycle = false });
                rig.SetLook(street ? 49 : 89, street ? -6 : 1);
                for (int j = 0; j < 75; j++)
                {
                    yield return null;
                    cam.Render();
                }
                if (frames == 0 || cam.pixelWidth != 1920 || cam.pixelHeight != 1080)
                    throw new InvalidOperationException($"No 1080p player frames ({frames}, {cam.pixelWidth}x{cam.pixelHeight})");
                string label = (street ? "B05-" : "MART-") + weather.State.kind;
                var image = new Texture2D(1920,1080,TextureFormat.RGB24,false);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0,0,1920,1080),0,0);
                RenderTexture.active = prev;
                File.WriteAllBytes(label + "-" + DateTime.UtcNow.Ticks + ".png", image.EncodeToPNG());
                Destroy(image);
                yield return null;
                var times = new List<double>();
                double start = Time.realtimeSinceStartupAsDouble, previous = start;
                frames = 0;
                while (previous - start < 14)
                {
                    float seconds = (float)(previous - start);
                    float yaw = street ? Mathf.Atan2(8, 11 - twin.transform.position.z) * Mathf.Rad2Deg :
                        89 - 91 * Mathf.SmoothStep(0, 1, (seconds - 7.45f) / 4.05f);
                    rig.SetLook(yaw, street ? -6 : 1 + 3.2f * Mathf.Sin(seconds * .94f));
                    twin.Move(street || seconds >= 11.25f ? Vector3.forward : Vector3.right,
                        street ? 1.08f : 1.62f, false, 0, Time.deltaTime, false, Quaternion.Euler(0,yaw,0) * Vector3.forward);
                    yield return null;
                    cam.Render();
                    double now = Time.realtimeSinceStartupAsDouble;
                    times.Add((now - previous) * 1000);
                    previous = now;
                }
                times.Sort();
                if (Math.Abs(frames - times.Count) > 1) throw new InvalidOperationException("Missing camera frames");
                Debug.Log(FormattableString.Invariant($"SORA PLAYER {label} 1920x1080 {frames} frames in {previous-start:F3}s, {frames/(previous-start):F2} FPS, median {times[times.Count/2]:F2} ms, p95 {times[times.Count*95/100]:F2} ms. End {twin.transform.position}"));
            }
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Count;
            cam.targetTexture = null;
            rt.Release();
            Application.Quit(0);
        }
#endif
    }
}

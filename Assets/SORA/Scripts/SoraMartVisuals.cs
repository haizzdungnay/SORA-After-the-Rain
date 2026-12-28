using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sora.AfterTheRain.Demo
{
    public static class SoraMartVisuals
    {
        public const string ResourcePath = "SoraStore/SoraMart";
        public const string RootName = "SORA MART - licensed model store";
        internal const string FrontageName = "SORA MART entrance paving";
        internal const string PaversName = "SIDEWALK/SORA MART pavers";
        internal const string CanopyName = "Store canopy shelter";
        private const string CurbsName = "CURB/SORA MART concrete blocks";
        public static readonly Bounds Interior = new Bounds(new Vector3(0, 2, .1f), new Vector3(13.6f, 3.6f, 10.6f));

        public static bool TryBuild(Transform world)
        {
            var asset = Resources.Load<GameObject>(ResourcePath);
            if (world == null || asset == null || asset.GetComponentsInChildren<MeshRenderer>().Length == 0)
            {
                Debug.LogWarning("SORA MART: authored model unavailable; keeping prototype store visuals.");
                return false;
            }

            // Keep interaction markers and lights; match fixture colliders to the new art.
            var previous = world.GetComponentsInChildren<Renderer>();
            var store = Object.Instantiate(asset, world, false);
            store.name = RootName;
            store.transform.localPosition = Vector3.zero;
            store.transform.localRotation = Quaternion.identity;
            store.transform.localScale = Vector3.one;
            foreach (var renderer in previous)
            {
                renderer.enabled = false;
                if (renderer.name == "Grocery shelf base" || renderer.name == "POS checkout counter")
                    renderer.GetComponent<Collider>().enabled = false;
            }

            // Static fixture meshes keep collision aligned when the source layout changes.
            var solids = new[] { "gondola", "endcap", "checkout", "back_fixture", "stock_shelf",
                "chilled_food", "bakery_rack", "magazine_rack", "basket_stack", "umbrella_stand",
                "hot_food", "delivery_boxes" };
            foreach (var filter in store.GetComponentsInChildren<MeshFilter>())
                if (solids.Any(key => filter.name.StartsWith("IMPORTED | " + key + " | ")))
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;

            foreach (var meshRenderer in store.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = meshRenderer.sharedMaterials;
                if (mats != null && mats.Length > 0 && mats.All(m => m != null && m.renderQueue >= 3000))
                    meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                else if (meshRenderer.name.StartsWith("SORA MART | "))
                    meshRenderer.shadowCastingMode = ShadowCastingMode.TwoSided;
                else if (meshRenderer.name.StartsWith("IMPORTED | ") && meshRenderer.GetComponent<Collider>() == null)
                {
                    meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    meshRenderer.gameObject.layer = SoraRainReflection.DetailVisualLayer;
                }
            }

            Solid(store.transform, "Store roof shelter", new Vector3(0, 4.4f, .1f), new Vector3(14.45f, .2f, 11.1f));
            Solid(store.transform, "Interior ceiling shelter", new Vector3(0, 3.12f, .1f), new Vector3(13.8f, .06f, 10.7f));
            Solid(store.transform, CanopyName, new Vector3(0, 3.83f, -5.95f), new Vector3(14.5f, .2f, 1.95f));
            Solid(store.transform, "Chilled drinks cabinet", new Vector3(6.35f, 1.45f, -.85f), new Vector3(.85f, 2.9f, 5.95f));
            Solid(store.transform, "Coffee service counter", new Vector3(-6.25f, .55f, 1.6f), new Vector3(1.05f, 1.1f, 2.6f));
            Solid(store.transform, "Vending machine", new Vector3(-6.15f, .95f, -6.05f), new Vector3(1.02f, 1.9f, .85f));
            Solid(store.transform, "Recycling bins", new Vector3(5.15f, .45f, -6.25f), new Vector3(.95f, .9f, .6f));

            foreach (var lamp in world.GetComponentsInChildren<Light>())
            {
                if (lamp.name.StartsWith("Warm store lamp "))
                {
                    if (!int.TryParse(lamp.name.Substring("Warm store lamp ".Length), out int index)) continue;
                    // Keep the till fixture behind the CHECKOUT sign.
                    float z = index == 0 ? -2.2f : index < 3 ? -3.15f : 2.5f;
                    lamp.transform.localPosition = new Vector3((index % 3 - 1) * 4.4f, 2.87f, z);
                    lamp.type = LightType.Point;
                    lamp.color = new Color(1f, .86f, .57f);
                    lamp.intensity = index == 1 ? 7f : 9f;
                    lamp.range = 8.5f;
                    if (index == 1)
                    {
                        lamp.type = LightType.Spot;
                        lamp.transform.localRotation = Quaternion.Euler(90, 0, 0);
                        lamp.spotAngle = 115;
                        lamp.innerSpotAngle = 75;
                        SetContactShadows(lamp, .55f);
                    }
                }
                else if (lamp.name == "Front neon")
                {
                    // Indirect light from the bright threshold lifts the ceiling visible in the reflection.
                    lamp.transform.localPosition = new Vector3(0, 1.8f, -5.7f);
                    lamp.transform.localRotation = Quaternion.Euler(-75, 0, 0);
                    lamp.type = LightType.Spot;
                    lamp.spotAngle = 155;
                    lamp.innerSpotAngle = 105;
                    lamp.color = new Color(1f, .91f, .76f);
                    lamp.intensity = 5.5f;
                    lamp.range = 8;
                }
            }
            // Wide light from the front window bays reaches vertical surfaces below the ceiling grid.
            WindowFill(new Vector3(-4.6f, 2.1f, -4.9f), 4.5f);
            WindowFill(new Vector3(3.7f, 2.1f, -5.85f), 6.5f);
            void WindowFill(Vector3 position, float intensity)
            {
                var window = new GameObject("SORA window fill").AddComponent<Light>();
                window.transform.SetParent(store.transform, false);
                window.transform.localPosition = position;
                window.type = LightType.Point;
                window.color = new Color(1f, .85f, .57f);
                window.intensity = intensity;
                window.range = 7f;
            }
            var spill = new GameObject("SORA storefront rain spill").AddComponent<Light>();
            spill.transform.SetParent(store.transform, false);
            spill.transform.localPosition = new Vector3(0, 3.45f, -6.45f);
            spill.transform.localRotation = Quaternion.Euler(48, 180, 0);
            spill.type = LightType.Spot;
            spill.spotAngle = 125;
            spill.innerSpotAngle = 68;
            spill.color = new Color(1, .85f, .62f);
            spill.intensity = 26f;
            spill.range = 16;
            SetContactShadows(spill, .72f);
            // Light returning from the wet apron reaches faces below the umbrella brim.
            var bounce = new GameObject("SORA entrance bounce").AddComponent<Light>();
            bounce.transform.SetParent(store.transform, false);
            bounce.transform.localPosition = new Vector3(0, 1.05f, -11.1f);
            bounce.transform.localRotation = Quaternion.Euler(-10, 0, 0);
            bounce.type = LightType.Spot;
            bounce.spotAngle = 116;
            bounce.innerSpotAngle = 72;
            bounce.color = new Color(1f, .81f, .63f);
            bounce.intensity = 9f;
            bounce.range = 8f;
            if (Application.isPlaying)
                store.AddComponent<SoraMartLightCuller>().Initialize(world);
            // ponytail: decorative stock; bind individual displays when inventory gains per-SKU state.
            Debug.Log("SORA MART: authored exterior/interior loaded; existing POS, stock and save anchors retained.");
            return true;
        }

        private sealed class SoraMartLightCuller : MonoBehaviour
        {
            private Light warmLamp1;
            private Light rainSpill;
            private readonly System.Collections.Generic.List<Light> otherLights = new();
            private Vector3 lastEye = Vector3.positiveInfinity;
            private static readonly Vector2 StoreOrigin = new Vector2(0f, -5.5f);

            public void Initialize(Transform world)
            {
                otherLights.Clear();
                warmLamp1 = null;
                rainSpill = null;
                foreach (var l in world.GetComponentsInChildren<Light>(true))
                {
                    if (!l) continue;
                    string n = l.name;
                    if (n == "Warm store lamp 1") warmLamp1 = l;
                    else if (n == "SORA storefront rain spill") rainSpill = l;
                    else if (n.StartsWith("Warm store lamp ") || n == "Front neon" || n == "Stockroom lamp" ||
                             n == "SORA window fill" || n == "SORA entrance bounce")
                        otherLights.Add(l);
                }
                lastEye = Vector3.positiveInfinity;
            }

            private void LateUpdate()
            {
                var cam = Camera.main;
                if (!cam) return;
                Vector3 eye = cam.transform.position;
                if ((lastEye - eye).sqrMagnitude < 4f) return;
                lastEye = eye;
                bool overhead = eye.y > 30f;
                float dx = eye.x - StoreOrigin.x;
                float dz = eye.z - StoreOrigin.y;
                float distSq = dx * dx + dz * dz;

                if (warmLamp1 != null)
                {
                    if (overhead)
                    {
                        warmLamp1.enabled = true;
                        warmLamp1.shadows = LightShadows.Soft;
                    }
                    else
                    {
                        float shadowLimit = warmLamp1.shadows != LightShadows.None ? 18f : 16f;
                        float lightLimit = warmLamp1.enabled ? 31f : 28f;
                        var targetShadow = distSq < shadowLimit * shadowLimit ? LightShadows.Soft : LightShadows.None;
                        bool targetEnabled = distSq < lightLimit * lightLimit;
                        if (warmLamp1.shadows != targetShadow) warmLamp1.shadows = targetShadow;
                        if (warmLamp1.enabled != targetEnabled) warmLamp1.enabled = targetEnabled;
                    }
                }
                if (rainSpill != null)
                {
                    if (overhead)
                    {
                        rainSpill.enabled = true;
                        rainSpill.shadows = LightShadows.Soft;
                    }
                    else
                    {
                        float shadowLimit = rainSpill.shadows != LightShadows.None ? 25f : 22f;
                        float lightLimit = rainSpill.enabled ? 37f : 34f;
                        var targetShadow = distSq < shadowLimit * shadowLimit ? LightShadows.Soft : LightShadows.None;
                        bool targetEnabled = distSq < lightLimit * lightLimit;
                        if (rainSpill.shadows != targetShadow) rainSpill.shadows = targetShadow;
                        if (rainSpill.enabled != targetEnabled) rainSpill.enabled = targetEnabled;
                    }
                }
                for (int i = 0; i < otherLights.Count; i++)
                {
                    Light l = otherLights[i];
                    if (!l) continue;
                    if (overhead)
                    {
                        if (!l.enabled) l.enabled = true;
                        continue;
                    }
                    float lightLimit = l.enabled ? 37f : 34f;
                    bool targetEnabled = distSq < lightLimit * lightLimit;
                    if (l.enabled != targetEnabled) l.enabled = targetEnabled;
                }
            }
        }

        private static void SetContactShadows(Light lamp, float strength)
        {
            lamp.shadows = LightShadows.Soft;
            lamp.shadowStrength = strength;
            lamp.shadowBias = .022f;
            lamp.shadowNormalBias = .15f;
            lamp.shadowNearPlane = .2f;
        }

        public static void FitCityNeighbors(GameObject v03, GameObject v05, Transform store)
        {
            var prefab = Resources.Load<GameObject>("SoraStore/SoraMartFrontage");
            if (prefab != null)
            {
                var frontage = Object.Instantiate(prefab, store, false).transform;
                frontage.name = FrontageName;
                foreach (var filter in frontage.GetComponentsInChildren<MeshFilter>())
                    if (filter.name == PaversName || filter.name == CurbsName)
                        filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                ClipCityStrip(v03, frontage, "SIDEWALK/NE/S", PaversName);
                ClipCityStrip(v03, frontage, "CURB/NE/S", CurbsName);
            }
            var bay = v03.GetComponentsInChildren<MeshRenderer>().Where(r =>
                r.name.StartsWith("V03/CC0_FACADE/NE-02/0/")).ToArray();
            if (bay.Length > 0)
            {
                Bounds bounds = bay[0].bounds;
                foreach (var renderer in bay) bounds.Encapsulate(renderer.bounds);
                if (bounds.Intersects(Interior))
                {
                    // NE-02 is centered at -15.3 m; its first 4.85 m bay belongs beside the store.
                    Vector3 offset = new Vector3(-12.875f - bounds.center.x, 0, -5.25f - bounds.center.z);
                    foreach (var renderer in bay) renderer.transform.position += offset;
                }
            }
            foreach (var renderer in v05.GetComponentsInChildren<MeshRenderer>())
            {
                bool courtyard = renderer.name.StartsWith("V04/CLOSE_GAPS/OLD-04/courtyard_") ||
                                 renderer.name.StartsWith("V04/COURTYARD/B05/");
                if (!courtyard || renderer.bounds.size.y < 2 || !renderer.bounds.Intersects(Interior)) continue;
                bool end = renderer.bounds.size.x > renderer.bounds.size.z;
                Vector3 min = renderer.bounds.min, max = renderer.bounds.max;
                if (end) max.x = Mathf.Min(max.x, -7.25f);
                else min.z = Mathf.Max(min.z, 5.7f);
                renderer.enabled = false;
                if (min.x >= max.x || min.z >= max.z) continue;
                var remainder = GameObject.CreatePrimitive(PrimitiveType.Cube);
                remainder.name = "Store boundary remainder - " + (end ? "west" : "rear");
                remainder.transform.SetParent(v05.transform, true);
                remainder.transform.position = (min + max) * .5f;
                remainder.transform.localScale = max - min;
                remainder.GetComponent<MeshRenderer>().sharedMaterial = renderer.sharedMaterial;
                var collider = remainder.GetComponent<Collider>();
                collider.enabled = false;
                if (Application.isPlaying) Object.Destroy(collider); else Object.DestroyImmediate(collider);
            }
        }

        private static void ClipCityStrip(GameObject city, Transform frontage, string original, string replacement)
        {
            var strip = city.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.name == original);
            var section = frontage.GetComponentsInChildren<MeshCollider>().FirstOrDefault(r => r.name == replacement);
            if (strip == null || section == null || !strip.TryGetComponent<Collider>(out var collider)) return;
            Bounds bounds = strip.bounds;
            Bounds cut = section.bounds;
            if (!bounds.Intersects(cut)) return;
            strip.enabled = false;
            collider.enabled = false;
            AddStripRemainder(city.transform, strip, bounds.min.x, Mathf.Min(cut.min.x, bounds.max.x));
            AddStripRemainder(city.transform, strip, Mathf.Max(cut.max.x, bounds.min.x), bounds.max.x);
        }

        private static void AddStripRemainder(Transform parent, MeshRenderer strip, float minX, float maxX)
        {
            if (minX >= maxX) return;
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = strip.name + " remainder";
            block.transform.SetParent(parent, false);
            Bounds bounds = strip.bounds;
            block.transform.position = new Vector3((minX + maxX) * .5f, bounds.center.y, bounds.center.z);
            block.transform.localScale = new Vector3(maxX - minX, bounds.size.y, bounds.size.z);
            block.GetComponent<MeshRenderer>().sharedMaterial = strip.sharedMaterial;
        }

        private static void Solid(Transform root, string name, Vector3 center, Vector3 size)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(root, false);
            obj.transform.localPosition = center;
            obj.AddComponent<BoxCollider>().size = size;
        }
    }
}

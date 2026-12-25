using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sora.AfterTheRain.Demo
{
    /// <summary>
    /// Fit the local district or the portable alley kit to the same 75 existing lots.
    /// Roads, SORA MART, all 42 Kenney vehicles and the 122 collision proxies stay in place.
    /// </summary>
    public static class SoraNtrRuntimeDistrict
    {
        public const string ResourcePrefix = "SoraNtrEnvironment/";
        public const string RootName = "NTR_Level2_Japanese_District";
        public const string SkyboxResource = ResourcePrefix + "NTR_Night_Skybox";

        /// <summary>
        /// Allows EditMode tests and runtime toggles to deterministically verify the clean fallback path.
        /// </summary>
        public static bool AllowLocalOverride = true;

        private static readonly string[] HouseKitPool =
        {
            "House_01", "House_02", "House_03", "House_04",
            "House_05", "House_06", "House_07", "House_08"
        };

        private static readonly string[] InnerBgKitPool =
        {
            "BG_House_01", "BG_House_02", "BG_House_03",
            "BG_House_04", "BG_House_05", "BG_House_06"
        };

        private static readonly Dictionary<string, GameObject> PrefabCache =
            new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Vector2> NativeFootprintCache =
            new Dictionary<string, Vector2>(StringComparer.OrdinalIgnoreCase);

        public static bool IsAvailable()
        {
            return Resources.Load<GameObject>(ResourcePrefix + "NTR_KIT_House_01") != null;
        }

        public static bool TryApply(Transform world, Transform city, out int placedCount)
        {
            placedCount = 0;
            if (world == null || city == null) return false;
            bool local = AllowLocalOverride && IsAvailable();
            var alley = SoraAlleyDistrict.Load(local);
            if (!local && alley == null) return false;

            PrefabCache.Clear();
            NativeFootprintCache.Clear();

            var disabledRenderers = new List<MeshRenderer>();
            Transform ntrRoot = null;
            Material previousSkybox = RenderSettings.skybox;

            try
            {
                HidePlaceholderVisuals(city, disabledRenderers);

                var rootGo = new GameObject(local ? RootName : SoraAlleyDistrict.RootName);
                rootGo.transform.position = Vector3.zero;
                rootGo.transform.rotation = Quaternion.identity;
                rootGo.transform.localScale = Vector3.one;
                rootGo.transform.SetParent(city, true);
                ntrRoot = rootGo.transform;

                int buildingCount = PlaceAllDistrictBuildings(city, ntrRoot, alley);
                if (alley != null)
                {
                    alley.Finish(city, ntrRoot);
                    if (local) PlaceStoreNeighbors(ntrRoot);
                }
                else PlaceStreetCorridorAndProps(ntrRoot);
                placedCount = ntrRoot.childCount;

                if (buildingCount < 70 || placedCount < 100)
                {
                    throw new InvalidOperationException(
                        $"Insufficient NTR runtime district placement: buildings={buildingCount}, total={placedCount}.");
                }

                Material nightSky = local ? Resources.Load<Material>(SkyboxResource) : null;
                if (nightSky != null)
                    RenderSettings.skybox = nightSky;

                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("SORA NTR DISTRICT: fallback triggered (" + e.Message + ").");
                RenderSettings.skybox = previousSkybox;
                if (ntrRoot != null)
                {
                    ntrRoot.gameObject.SetActive(false);
                    if (Application.isPlaying) UnityEngine.Object.Destroy(ntrRoot.gameObject);
                    else UnityEngine.Object.DestroyImmediate(ntrRoot.gameObject);
                }
                for (int i = 0; i < disabledRenderers.Count; i++)
                {
                    if (disabledRenderers[i] != null)
                        disabledRenderers[i].enabled = true;
                }
                placedCount = 0;
                return false;
            }
        }

        private static void HidePlaceholderVisuals(Transform city, List<MeshRenderer> disabledRenderers)
        {
            foreach (MeshRenderer mr in city.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null || !mr.enabled) continue;

                string n = mr.name;
                if (ShouldKeepCityRenderer(n)) continue;

                string path = GetRelativePath(mr.transform, city);
                if (path.Contains("V03 ") || path.Contains("V05 ") || path.Contains("V06 ") ||
                    path.Contains("V02 15 building shells") ||
                    n.StartsWith("light-square", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("tree-", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("road-sign-stop", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("traffic-light", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("construction-cone", StringComparison.OrdinalIgnoreCase))
                {
                    mr.enabled = false;
                    disabledRenderers.Add(mr);
                }
            }
        }

        private static bool ShouldKeepCityRenderer(string rendererName)
        {
            return rendererName.StartsWith("V03/ROAD_PBR/", StringComparison.Ordinal) ||
                   rendererName.StartsWith("V03/SIDEWALK", StringComparison.Ordinal) ||
                   rendererName.StartsWith("V04/ASPHALT", StringComparison.Ordinal) ||
                   rendererName.StartsWith("V04/GROUND", StringComparison.Ordinal) ||
                   rendererName.StartsWith("V04/CROSSING", StringComparison.Ordinal) ||
                   rendererName.StartsWith("V04/ENV/", StringComparison.Ordinal) ||
                   rendererName.StartsWith("ROAD/", StringComparison.Ordinal) ||
                   rendererName.StartsWith("SIDEWALK/", StringComparison.Ordinal) ||
                   rendererName.StartsWith("CURB/", StringComparison.Ordinal) ||
                   rendererName.StartsWith("BLOCK_LAND/", StringComparison.Ordinal) ||
                   rendererName.StartsWith("OUTER_PATH/", StringComparison.Ordinal) ||
                   rendererName.StartsWith("V05/KENNEY_CAR/", StringComparison.Ordinal);
        }

        private static int PlaceAllDistrictBuildings(Transform city, Transform ntrRoot, SoraAlleyDistrict alley)
        {
            int count = 0;

            // 1) All 15 V02 original shop lots (NE-01 is SORA MART and already excluded from V02 colliders)
            Transform v02Root = city.Find("V02 original building collisions");
            if (v02Root != null)
            {
                var v02Boxes = new List<BoxCollider>();
                for (int i = 0; i < v02Root.childCount; i++)
                {
                    var box = v02Root.GetChild(i).GetComponent<BoxCollider>();
                    if (box != null) v02Boxes.Add(box);
                }
                v02Boxes.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

                for (int i = 0; i < v02Boxes.Count; i++)
                {
                    BoxCollider box = v02Boxes[i];
                    string kitName = SelectHeroOrCycledHouse(box.name, i);
                    Vector3 center = box.transform.TransformPoint(box.center);
                    center.y = 0f;
                    Vector3 faceDir = -box.transform.forward;
                    if (string.Equals(kitName, "House_08", StringComparison.Ordinal))
                        faceDir = -faceDir;
                    faceDir.y = 0f;
                    if (faceDir.sqrMagnitude < 0.001f) faceDir = Vector3.back;

                    if (PlaceFittedBuilding(ntrRoot, kitName, "Lot_" + box.name, center, faceDir.normalized, box.size.x, box.size.z, alley))
                        count++;
                }
            }

            // 2) All 60 V05 outer-block building lots from REAL CITY COLLISIONS
            Transform collisions = FindDirectChild(city, "REAL CITY COLLISIONS - 60 buildings / 42 cars / 4 walls / 16 ends");
            if (collisions != null)
            {
                var v05Boxes = new List<BoxCollider>();
                for (int i = 0; i < collisions.childCount; i++)
                {
                    Transform child = collisions.GetChild(i);
                    if (!child.name.StartsWith("BUILDING - ", StringComparison.Ordinal)) continue;
                    var box = child.GetComponent<BoxCollider>();
                    if (box != null) v05Boxes.Add(box);
                }
                v05Boxes.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

                int streetIndex = 0;
                int innerIndex = 0;
                for (int i = 0; i < v05Boxes.Count; i++)
                {
                    BoxCollider box = v05Boxes[i];
                    string id = box.name.Substring("BUILDING - ".Length);
                    Vector3 center = box.transform.TransformPoint(box.center);
                    center.y = 0f;

                    Vector3 faceDir;
                    float lotW;
                    float lotD;
                    string kitName;

                    if (id.Contains("-INNER-"))
                    {
                        kitName = InnerBgKitPool[innerIndex % InnerBgKitPool.Length];
                        faceDir = (innerIndex % 2 == 0) ? Vector3.back : Vector3.forward;
                        lotW = box.size.x;
                        lotD = box.size.z;
                        innerIndex++;
                    }
                    else
                    {
                        int phase = id.StartsWith("B09-", StringComparison.Ordinal) && (SoraCityFrontages.Available || SoraZoningRuntime.Placement(id) != null)
                            ? (id.Contains("-W-") ? 5 : 3) : 0;
                        kitName = HouseKitPool[(streetIndex + phase) % HouseKitPool.Length];
                        if (id.Contains("-S-"))
                        {
                            faceDir = Vector3.back;
                            lotW = box.size.x;
                            lotD = box.size.z;
                        }
                        else if (id.Contains("-N-"))
                        {
                            faceDir = Vector3.forward;
                            lotW = box.size.x;
                            lotD = box.size.z;
                        }
                        else if (id.Contains("-W-"))
                        {
                            faceDir = Vector3.right;
                            lotW = box.size.z;
                            lotD = box.size.x;
                        }
                        else if (id.Contains("-E-"))
                        {
                            faceDir = Vector3.left;
                            lotW = box.size.z;
                            lotD = box.size.x;
                        }
                        else
                        {
                            faceDir = Vector3.back;
                            lotW = box.size.x;
                            lotD = box.size.z;
                        }

                        if (string.Equals(kitName, "House_08", StringComparison.Ordinal))
                            faceDir = -faceDir;
                        streetIndex++;
                    }

                    if (PlaceFittedBuilding(ntrRoot, kitName, "Lot_" + id, center, faceDir, lotW, lotD, alley))
                        count++;
                }
            }

            return count;
        }

        private static string SelectHeroOrCycledHouse(string shopId, int fallbackIndex)
        {
            switch (shopId)
            {
                case "NE-02": return "House_01";
                case "SE-01": return "House_04";
                case "SE-02": return "House_02";
                case "NW-02": return "House_03";
                case "NW-01": return "House_05";
                case "SW-02": return "House_06";
                case "SW-01": return "House_07";
                case "NE-03": return "House_08";
                default: return HouseKitPool[fallbackIndex % HouseKitPool.Length];
            }
        }

        private static bool PlaceFittedBuilding(
            Transform parent,
            string kitName,
            string instanceLabel,
            Vector3 worldCenter,
            Vector3 faceDir,
            float lotW,
            float lotD, SoraAlleyDistrict alley)
        {
            if (alley != null && (!alley.Local || kitName.StartsWith("BG_", StringComparison.Ordinal)))
            {
                alley.House(parent, instanceLabel, worldCenter, kitName == "House_08" ? -faceDir : faceDir, lotW, lotD);
                return true;
            }
            GameObject prefab = LoadKitPrefab(kitName);
            if (prefab == null) return false;

            Vector2 nativeSize = GetNativeFootprint(kitName, prefab);
            float sx = (lotW * 0.96f) / Mathf.Max(0.5f, nativeSize.x);
            float sz = (lotD * 0.96f) / Mathf.Max(0.5f, nativeSize.y);
            float uniform = Mathf.Clamp(Mathf.Min(sx, sz), 0.62f, 1.08f);
            float finalX = Mathf.Clamp(sx, uniform * 0.85f, uniform * 1.15f);
            float finalZ = Mathf.Clamp(sz, uniform * 0.80f, uniform * 1.12f);
            float finalY = Mathf.Clamp((finalX + finalZ) * 0.5f, 0.72f, 1.08f);

            GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = $"{kitName}_{instanceLabel}";
            go.transform.position = new Vector3(worldCenter.x, 0f, worldCenter.z);
            go.transform.rotation = Quaternion.LookRotation(faceDir, Vector3.up);
            go.transform.localScale = new Vector3(finalX, finalY, finalZ);
            if (instanceLabel.StartsWith("Lot_", StringComparison.Ordinal))
                SoraZoningTag.AttachLot(go, instanceLabel.Substring(4));
            StripColliders(go);
            // Fit the original kit before deriving wall trim, service drops and roof heights.
            var pkg = SoraZoningRuntime.ActivePackage;
            if (pkg != null && instanceLabel.StartsWith("Lot_", StringComparison.Ordinal))
            {
                string id = instanceLabel.Substring(4);
                string block = SoraZoningMath.InferBlockForLotId(id);
                if (block != null && SoraZoningRuntime.ActiveOptions.AllowsBlock(block) && pkg.Layouts.TryGetValue(block, out var layout))
                {
                    var lot = layout.Lots.Find(l => l.Id == id && l.Model == kitName && l.ScaleY > 0);
                    if (lot != null)
                    {
                        pkg.Anchors.TryGetValue(id, out var anchor);
                        SoraZoningRuntime.FitLot(go.transform, lot, anchor);
                        faceDir = Quaternion.Euler(0, SoraZoningMath.FaceToYaw(lot.Face), 0) * Vector3.forward;
                        if (kitName == "House_08") faceDir = -faceDir;
                    }
                }
            }
            alley?.Dress(go.transform, kitName == "House_08" ? -faceDir : faceDir, lotW, lotD, worldCenter);
            return true;
        }

        private static int PlaceStreetCorridorAndProps(Transform ntrRoot)
        {
            int count = 0;

            // Violet street lights separate the road from the warm store entrance.
            // Note: keep X in [-7.2..+7.2], Z in [-8.0..-5.0] clear of SORA MART frontage & fixtures.
            float[] poleXs = { -22.5f, -9.2f, 9.5f, 23.0f, 34.0f, 45.0f };
            foreach (float px in poleXs)
            {
                count += PlaceProp(ntrRoot, "Electric_Post_Big_01", new Vector3(px, 0f, -7.2f), 0f);
                count += PlaceProp(ntrRoot, "Electric_Post_Big_02", new Vector3(px, 0f, -16.8f), 180f);
                count += PlaceProp(ntrRoot, "Street_Lamp_02", new Vector3(px, 5.2f, -7.2f), 90f);
                AddPointLight(ntrRoot, "NTR_StreetLampLight", new Vector3(px, 5.2f, -7.8f),
                    new Color(.52f, .49f, 1f), 23f, 16f);
            }

            // The opposite pole lights the back of a pedestrian approaching the entrance.
            count += PlaceProp(ntrRoot, "Street_Lamp_02", new Vector3(-9.2f, 5.2f, -16.8f), -90f);
            AddPointLight(ntrRoot, "NTR_StreetLampLight", new Vector3(-9.2f, 5.2f, -16.2f),
                new Color(.63f, .74f, 1f), 21f, 13f);

            for (int i = 0; i < poleXs.Length - 1; i++)
            {
                count += PlaceWireSpan(ntrRoot, new Vector3(poleXs[i], 7.6f, -7.2f), new Vector3(poleXs[i + 1], 7.6f, -7.2f));
                count += PlaceWireSpan(ntrRoot, new Vector3(poleXs[i], 7.6f, -16.8f), new Vector3(poleXs[i + 1], 7.6f, -16.8f));
            }
            count += PlaceWireSpan(ntrRoot, new Vector3(9.5f, 7.8f, -7.2f), new Vector3(9.5f, 7.8f, -16.8f));
            count += PlaceWireSpan(ntrRoot, new Vector3(23.0f, 7.8f, -7.2f), new Vector3(23.0f, 7.8f, -16.8f));

            // Extra neighborhood utility poles down the cross-street (x = +17) and further west
            count += PlaceProp(ntrRoot, "Electric_Post_01", new Vector3(11.6f, 0f, 10.0f), 90f);
            count += PlaceProp(ntrRoot, "Electric_Post_01", new Vector3(22.4f, 0f, 10.0f), -90f);
            count += PlaceProp(ntrRoot, "Electric_Post_01", new Vector3(11.6f, 0f, -26.0f), 90f);
            count += PlaceProp(ntrRoot, "Electric_Post_01", new Vector3(22.4f, 0f, -26.0f), -90f);

            // Curb-parked Japan_Minivans (positioned clear of crosswalks & SORA MART frontage [-7.25..7.25])
            count += PlaceParkedMinivan(ntrRoot, new Vector3(8.5f, 0f, -9.2f), 0f);
            count += PlaceParkedMinivan(ntrRoot, new Vector3(-16.5f, 0f, -14.8f), 180f);
            count += PlaceParkedMinivan(ntrRoot, new Vector3(31.5f, 0f, -9.2f), 0f);

            return count + PlaceStoreNeighbors(ntrRoot);
        }

        private static int PlaceStoreNeighbors(Transform ntrRoot)
        {
            int count = 0;
            // Vending machines & cool night glow beside SORA MART west edge and east block
            count += PlaceProp(ntrRoot, "Vending_Machine_01", new Vector3(-8.4f, 0f, -6.2f), 0f);
            count += PlaceProp(ntrRoot, "Vending_Machine_02", new Vector3(-9.7f, 0f, -6.2f), 0f);
            AddPointLight(ntrRoot, "NTR_VendingGlow", new Vector3(-9.0f, 1.3f, -7.1f),
                new Color(.35f, .83f, 1f), 11f, 8f);
            count += PlaceProp(ntrRoot, "Vending_Machine_01", new Vector3(23.5f, 0f, -6.2f), 0f);

            // Illuminated Japanese signboards outside SORA MART frontage
            count += PlaceProp(ntrRoot, "Signboard_02", new Vector3(-11.2f, 0f, -6.8f), 15f);
            AddPointLight(ntrRoot, "NTR_SignGlow", new Vector3(-11.7f, 1.6f, -6.6f),
                new Color(1f, .38f, .16f), 12f, 6f);
            count += PlaceProp(ntrRoot, "Signboard_06", new Vector3(8.0f, 0f, -6.8f), -25f);
            count += PlaceProp(ntrRoot, "Signboard_07", new Vector3(-15.5f, 2.8f, -5.0f), 90f);
            count += PlaceProp(ntrRoot, "Signboard_02", new Vector3(25.8f, 0f, -6.8f), 10f);
            count += PlaceProp(ntrRoot, "Signboard_06", new Vector3(35.0f, 0f, -6.8f), -15f);

            // Street details along neighboring lots (bicycles, dumpster, fences, AC units, downpipes, canopy bases)
            count += PlaceProp(ntrRoot, "Bicycle_01", new Vector3(-8.0f, 0f, -6.8f), 55f);
            count += PlaceProp(ntrRoot, "Bicycle_02", new Vector3(24.8f, 0f, -6.6f), -40f);
            count += PlaceProp(ntrRoot, "Dumpster", new Vector3(-7.8f, 0f, -2.5f), 90f);
            count += PlaceProp(ntrRoot, "Fence_Concrete_4m_01", new Vector3(-20.0f, 0f, -5.8f), 90f);
            count += PlaceProp(ntrRoot, "Fence_02", new Vector3(11.0f, 0f, -7.0f), 90f);
            count += PlaceProp(ntrRoot, "Fence_02", new Vector3(-14.2f, 0f, -6.0f), 90f);
            count += PlaceProp(ntrRoot, "Conditioner_01", new Vector3(-7.55f, 0.75f, -5.2f), 90f);
            count += PlaceProp(ntrRoot, "Conditioner_01", new Vector3(28.5f, 0.75f, -5.8f), 0f);
            count += PlaceProp(ntrRoot, "Downpipes_v1_3m_01", new Vector3(-8.2f, 0f, -5.2f), 180f);
            count += PlaceProp(ntrRoot, "Downpipes_v1_3m_01", new Vector3(26.0f, 0f, -5.8f), 180f);
            count += PlaceProp(ntrRoot, "Support_Post", new Vector3(12.2f, 0f, -7.3f), 0f);
            count += PlaceProp(ntrRoot, "Canopy_Base", new Vector3(-10.5f, 0f, -6.3f), 0f);

            // Collider-free road markings. Ground queries must hit the road MeshCollider.
            count += PlaceProp(ntrRoot, "Pedestrian_Crossing_01_Marking", new Vector3(11.8f, 0.025f, -12.0f), 0f);
            count += PlaceProp(ntrRoot, "Pedestrian_Crossing_01_Marking", new Vector3(-23.2f, 0.025f, -12.0f), 0f);
            count += PlaceProp(ntrRoot, "Stop_Line_Marking", new Vector3(9.6f, 0.025f, -10.2f), 0f);
            count += PlaceProp(ntrRoot, "Stop_Line_Marking", new Vector3(-21.0f, 0.025f, -13.8f), 0f);
            for (float lx = -18f; lx <= 8f; lx += 5.2f)
                count += PlaceProp(ntrRoot, "Line_Yellow", new Vector3(lx, 0.025f, -12.0f), 0f);
            for (float lx = 24f; lx <= 52f; lx += 5.2f)
                count += PlaceProp(ntrRoot, "Line_Yellow", new Vector3(lx, 0.025f, -12.0f), 0f);
            Physics.SyncTransforms();
            count += PlaceProp(ntrRoot, "Road_Patches_01", new Vector3(-4.5f, 0, -10.5f), 12f);
            count += PlaceProp(ntrRoot, "Road_Patches_01", new Vector3(18f, 0, -13.5f), -8f);
            count += PlaceProp(ntrRoot, "Road_Hatch_06", new Vector3(-2.5f, 0.025f, -8.3f), 0f);
            count += PlaceProp(ntrRoot, "Road_Hatch_06", new Vector3(5.5f, 0.025f, -8.3f), 0f);

            return count;
        }

        private static int PlaceProp(Transform parent, string kitName, Vector3 worldPos, float yaw)
        {
            GameObject prefab = LoadKitPrefab(kitName);
            if (prefab == null) return 0;

            GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = kitName + "_Inst";
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one;
            StripColliders(go);
            // Transparent repairs sit between the asphalt and the 4 mm wet film, and must draw first.
            if (kitName == "Road_Patches_01")
            {
                if (SoraWetSurfaces.TryGround(worldPos, out var road))
                    go.transform.position = road.point + Vector3.up * .002f;
                foreach (var patch in go.GetComponentsInChildren<MeshRenderer>()) patch.sortingOrder = -1;
            }
            return 1;
        }

        private static int PlaceParkedMinivan(Transform parent, Vector3 worldPos, float yaw)
        {
            GameObject prefab = LoadKitPrefab("Japan_Minivan");
            if (prefab == null) return 0;

            GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = "Japan_Minivan_Inst";
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one;
            StripColliders(go);

            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.center = new Vector3(0f, 0.925f, 0f);
            box.size = new Vector3(3.6f, 1.85f, 1.95f);
            SoraZoningTag.AttachVehicle(go, SoraZoningMath.ResolveMinivanId(worldPos.x, worldPos.z));
            return 1;
        }

        private static int PlaceWireSpan(Transform parent, Vector3 start, Vector3 end)
        {
            GameObject prefab = LoadKitPrefab("Wires_10m_03");
            if (prefab == null) return 0;

            Vector3 mid = (start + end) * 0.5f;
            Vector3 delta = end - start;
            float dist = delta.magnitude;
            float yaw = Mathf.Atan2(-delta.z, delta.x) * Mathf.Rad2Deg;

            GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = "Wires_10m_03_Span";
            go.transform.position = mid;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = new Vector3(Mathf.Max(0.2f, dist / 9.8284f), 1f, 1f);
            StripColliders(go);
            return 1;
        }

        private static void AddPointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        internal static GameObject TryLoadKitPrefab(string kitName) => LoadKitPrefab(kitName);

        private static GameObject LoadKitPrefab(string kitName)
        {
            if (PrefabCache.TryGetValue(kitName, out GameObject cached))
                return cached;

            GameObject loaded = Resources.Load<GameObject>(ResourcePrefix + "NTR_KIT_" + kitName);
            PrefabCache[kitName] = loaded;
            return loaded;
        }

        private static Vector2 GetNativeFootprint(string kitName, GameObject prefab)
        {
            if (NativeFootprintCache.TryGetValue(kitName, out Vector2 cached))
                return cached;

            Bounds combined = default;
            bool hasBounds = false;
            Matrix4x4 rootWorldToLocal = prefab.transform.worldToLocalMatrix;

            foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds meshBounds = mf.sharedMesh.bounds;
                Matrix4x4 m = rootWorldToLocal * mf.transform.localToWorldMatrix;
                Vector3 c = meshBounds.center;
                Vector3 e = meshBounds.extents;

                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 pt = m.MultiplyPoint3x4(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z));
                    if (!hasBounds)
                    {
                        combined = new Bounds(pt, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(pt);
                    }
                }
            }

            Vector2 size = hasBounds
                ? new Vector2(Mathf.Max(0.5f, combined.size.x), Mathf.Max(0.5f, combined.size.z))
                : new Vector2(9f, 9f);
            NativeFootprintCache[kitName] = size;
            return size;
        }

        private static void StripColliders(GameObject go)
        {
            foreach (Collider col in go.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }
        }

        private static Transform FindDirectChild(Transform parent, string childName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == childName) return child;
            }
            return null;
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

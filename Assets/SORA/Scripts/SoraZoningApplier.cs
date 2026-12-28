using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sora.AfterTheRain.Demo
{
    /// <summary>
    /// Lightweight provenance tag attached to existing city/district objects so zoning
    /// can locate lots, vehicles, shadows and lights without altering names or hierarchy counts.
    /// </summary>
    public sealed class SoraZoningTag : MonoBehaviour
    {
        public string LotId;
        public string VehicleId;
        public string PropKind;

        public static void AttachLot(GameObject target, string lotId)
        {
            if (target == null || string.IsNullOrEmpty(lotId)) return;
            var tag = target.GetComponent<SoraZoningTag>();
            if (tag == null) tag = target.AddComponent<SoraZoningTag>();
            tag.LotId = lotId;
        }

        public static void AttachVehicle(GameObject target, string vehicleId)
        {
            if (target == null || string.IsNullOrEmpty(vehicleId)) return;
            var tag = target.GetComponent<SoraZoningTag>();
            if (tag == null) tag = target.AddComponent<SoraZoningTag>();
            tag.VehicleId = vehicleId;
        }
    }

    public sealed class SoraZoningOptionalVanHandle
    {
        public string VehicleId;
        public bool Enabled;
        public readonly List<Renderer> Renderers = new List<Renderer>();
        public readonly List<Light> Lights = new List<Light>();
        public readonly List<Collider> Colliders = new List<Collider>();

        public void SetActive(bool active)
        {
            Enabled = active;
            for (int i = 0; i < Renderers.Count; i++)
                if (Renderers[i] != null) Renderers[i].enabled = active;
            for (int i = 0; i < Lights.Count; i++)
                if (Lights[i] != null) Lights[i].enabled = active;
            for (int i = 0; i < Colliders.Count; i++)
                if (Colliders[i] != null) Colliders[i].enabled = active;
        }
    }

    public sealed class SoraZoningGlbUpgrade
    {
        public string ModelId;
        public Vector3 Position;
        public float Yaw;
        public GameObject FallbackObject;
    }

    /// <summary>
    /// Guards against double-application on the same city root and coordinates with
    /// SoraCityFrontages and optional H2 van toggles.
    /// </summary>
    public sealed class SoraZoningAppliedMarker : MonoBehaviour
    {
        public string PackageId;
        internal readonly Dictionary<string, SoraCityFrontages.Site> Sites = new();
        internal readonly Dictionary<string, string> GlbFiles = new();
        public bool OwnsVehicles;
        public readonly HashSet<string> ActiveBlocks = new HashSet<string>(StringComparer.Ordinal);
        public readonly HashSet<string> WithdrawnVehicleIds = new HashSet<string>(StringComparer.Ordinal);
        public readonly HashSet<string> SuppressedFrontageSites = new HashSet<string>(StringComparer.Ordinal);
        public readonly HashSet<string> SuppressedPropIds = new HashSet<string>(StringComparer.Ordinal);
        public readonly List<SoraZoningGlbUpgrade> PendingGlbUpgrades = new List<SoraZoningGlbUpgrade>();
        private readonly Dictionary<string, SoraZoningOptionalVanHandle> optionalVans =
            new Dictionary<string, SoraZoningOptionalVanHandle>(StringComparer.Ordinal);

        public ICollection<string> OptionalVanIds => optionalVans.Keys;

        internal void RegisterOptionalVan(SoraZoningOptionalVanHandle handle)
        {
            if (handle == null || string.IsNullOrEmpty(handle.VehicleId)) return;
            optionalVans[handle.VehicleId] = handle;
        }

        public bool TryGetOptionalVanState(string vehicleId, out bool enabled)
        {
            enabled = false;
            SoraZoningOptionalVanHandle handle;
            if (string.IsNullOrEmpty(vehicleId) || !optionalVans.TryGetValue(vehicleId, out handle))
                return false;
            enabled = handle.Enabled;
            return true;
        }

        public bool SetOptionalVanEnabled(string vehicleId, bool enabled)
        {
            SoraZoningOptionalVanHandle handle;
            if (string.IsNullOrEmpty(vehicleId) || !optionalVans.TryGetValue(vehicleId, out handle))
                return false;
            handle.SetActive(enabled);
            if (enabled) WithdrawnVehicleIds.Remove(vehicleId);
            else WithdrawnVehicleIds.Add(vehicleId);
            Physics.SyncTransforms();
            var wet = transform.root.GetComponentInChildren<SoraWetSurfaces>();
            if (wet != null) wet.RefreshGround();
            return true;
        }

        internal bool ShouldSkipFrontageSite(string siteId)
        {
            return !string.IsNullOrEmpty(siteId) && SuppressedFrontageSites.Contains(siteId);
        }

        internal bool ShouldSkipFrontageBox(string siteId, string boxName, Vector3 pos)
        {
            foreach (string propId in SuppressedPropIds)
            {
                CanonicalPropSource src = SoraZoningMath.FindCanonicalProp(propId);
                if (src == null) continue;
                if (src.Cluster != siteId) continue;
                if (src.ObjectName != boxName) continue;
                if (Mathf.Abs(pos.x - src.X) < 0.25f && Mathf.Abs(pos.z - src.Z) < 0.25f)
                    return true;
            }
            return false;
        }

        internal bool ShouldSkipFrontageModel(string siteId, Vector3 pos)
        {
            foreach (string propId in SuppressedPropIds)
            {
                CanonicalPropSource src = SoraZoningMath.FindCanonicalProp(propId);
                if (src == null) continue;
                if (src.Cluster != siteId) continue;
                if (Mathf.Abs(pos.x - src.X) < 0.25f && Mathf.Abs(pos.z - src.Z) < 0.25f)
                    return true;
            }
            return false;
        }

        internal bool IsVehicleWithdrawn(string vehicleId)
        {
            return !string.IsNullOrEmpty(vehicleId) && WithdrawnVehicleIds.Contains(vehicleId);
        }

        internal bool IsObjectOwnedByWithdrawnVehicle(GameObject go)
        {
            if (go == null) return false;
            var tag = go.GetComponentInParent<SoraZoningTag>();
            if (tag != null && IsVehicleWithdrawn(tag.VehicleId)) return true;
            string n = go.name;
            if (n.StartsWith("V05/KENNEY_CAR/", StringComparison.Ordinal))
            {
                int start = "V05/KENNEY_CAR/".Length;
                int slash = n.IndexOf('/', start);
                string vid = slash > start ? n.Substring(start, slash - start) : n.Substring(start);
                if (IsVehicleWithdrawn(vid)) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Opt-in runtime loader/applier for SORA zoning packages (schema = 1).
    /// When ActivePackage is null and no -soraZoningPath CLI flag is passed,
    /// the game runs 100% identically to the legacy 75-lot / 42-car / 3-van neighborhood.
    /// </summary>
    public static class SoraZoningRuntime
    {
        public const string OverlayRootName = "SORA_ZONING_OVERLAY";
        public const string VisualsName = "Visuals";
        public const string CollidersName = "Colliders";
        public const string RainCoversName = "RainCovers";
        public const string SurfacesName = "Surfaces";

        public static SoraZoningPackage ActivePackage { get; private set; }
        public static SoraZoningLoadOptions ActiveOptions { get; private set; }
        public static SoraZoningApplyReport LastReport { get; private set; }

        public static void Configure(SoraZoningPackage package, SoraZoningLoadOptions options = null)
        {
            ActivePackage = package;
            ActiveOptions = options ?? new SoraZoningLoadOptions();
        }

        public static bool ConfigureFromPath(string path, out SoraZoningValidationResult validation, SoraZoningLoadOptions options = null)
        {
            options = options ?? new SoraZoningLoadOptions();
            SoraZoningPackage pkg;
            bool ok = Directory.Exists(path)
                ? SoraZoningLoader.LoadFromDirectory(path, out pkg, out validation, options)
                : SoraZoningLoader.LoadFromFiles(new[] { path }, out pkg, out validation, options);
            if (ok)
            {
                if (pkg.Layouts.Count == 9 && options.AllowPrivateGlbLoading &&
                    !SoraCityFrontages.Complete(pkg, options.AllowedAssetRoot ?? Path.GetDirectoryName(Path.GetFullPath(pkg.SourceFiles[0]))))
                {
                    Debug.LogWarning("SORA ZONING: incomplete frontage pack, using district fallback.");
                    options.AllowPrivateGlbLoading = false;
                }
                ActivePackage = pkg;
                ActiveOptions = options;
            }
            return ok;
        }

        public static void ResetActiveConfiguration()
        {
            ActivePackage = null;
            ActiveOptions = null;
            LastReport = null;
        }

        internal static void ReadCommandLine()
        {
            if (ActivePackage != null) return;
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-soraZoningPath");
            if (index < 0 || index + 1 >= args.Length) return;
            if (!ConfigureFromPath(args[index + 1], out var validation, ParseCliOptions(args)))
                Debug.LogError("SORA ZONING: " + string.Join("; ", validation.Errors));
        }

        private static SoraZoningLoadOptions ParseCliOptions(string[] args)
        {
            var opts = new SoraZoningLoadOptions();
            int blkIdx = Array.IndexOf(args, "-soraZoningBlocks");
            if (blkIdx >= 0 && blkIdx + 1 < args.Length)
            {
                opts.BlockFilter = new HashSet<string>(StringComparer.Ordinal);
                string[] parts = args[blkIdx + 1].Split(',');
                for (int i = 0; i < parts.Length; i++)
                {
                    string b = parts[i].Trim();
                    if (!string.IsNullOrEmpty(b)) opts.BlockFilter.Add(b);
                }
            }
            if (Array.IndexOf(args, "-soraKeepH2Vans") >= 0)
                opts.IncludeOptionalH2Vans = true;
            return opts;
        }

        public static bool TryApply(
            Transform world,
            Transform city,
            SoraDemoCore owner,
            SoraZoningPackage package,
            SoraZoningLoadOptions options,
            out SoraZoningApplyReport report)
        {
            report = new SoraZoningApplyReport();
            LastReport = report;
            if (world == null || city == null || package == null)
            {
                report.Errors.Add("Missing world, city or zoning package.");
                return false;
            }
            if (!package.Validation.IsValid)
            {
                report.Errors.AddRange(package.Validation.Errors);
                Debug.LogError("SORA ZONING: refusing invalid package '" + package.Id + "': " + string.Join("; ", report.Errors));
                return false;
            }

            // Prevent double application on the same city root.
            if (city.GetComponent<SoraZoningAppliedMarker>() != null || city.Find(OverlayRootName) != null)
            {
                report.AlreadyApplied = true;
                report.Warnings.Add("Zoning overlay already applied to city root; skipping duplicate apply.");
                Debug.LogWarning("SORA ZONING: already applied on '" + city.name + "'; ignoring second call.");
                return false;
            }

            options = options ?? new SoraZoningLoadOptions();
            report.Warnings.AddRange(package.Validation.Warnings);

            // Mount overlay at Unity world origin (0,0,0) so CityToGameOffset (17,0,-12) is never applied twice.
            var overlayGo = new GameObject(OverlayRootName);
            overlayGo.transform.SetParent(city, false);
            overlayGo.transform.position = Vector3.zero;
            overlayGo.transform.rotation = Quaternion.identity;
            overlayGo.transform.localScale = Vector3.one;

            Transform visualsRoot = MakeChild(overlayGo.transform, VisualsName);
            Transform collidersRoot = MakeChild(overlayGo.transform, CollidersName);
            Transform rainCoversRoot = MakeChild(overlayGo.transform, RainCoversName);
            Transform surfacesRoot = MakeChild(overlayGo.transform, SurfacesName);

            var marker = city.gameObject.AddComponent<SoraZoningAppliedMarker>();
            marker.PackageId = package.Id;

            try
            {
                foreach (var kv in package.Layouts)
                {
                    if (options.AllowsBlock(kv.Key))
                        marker.ActiveBlocks.Add(kv.Key);
                }
                report.ActiveBlockCount = marker.ActiveBlocks.Count;

                // 1) Withdraw old vehicles synchronously (renderers, shadows, lights, halos, colliders).
                if (package.Vehicles != null)
                    ApplyVehicleWithdrawals(city, marker, package.Vehicles, options, report);

                // 2) Apply block layouts (lots, lanes, yards, props, extraProps).
                foreach (var kv in package.Layouts)
                {
                    if (!marker.ActiveBlocks.Contains(kv.Key)) continue;
                    ApplyBlockLayout(city, marker, owner, package, kv.Value, visualsRoot, collidersRoot, rainCoversRoot, surfacesRoot, options, report);
                }

                // 3) Apply any standalone anchors not already handled inside an active layout.
                ApplyRemainingAnchors(city, owner, package, marker, options, visualsRoot, collidersRoot, rainCoversRoot, report);

                // 4) Place new parking spots (XE-01..03 or fallback Alley/Prefabs/Car).
                if (package.Vehicles != null)
                    ApplyParkingSpots(marker, owner, package.Vehicles, visualsRoot, collidersRoot, options, report);

                // 5) Place street corridor and rim items (without moving HARD_BOUNDARY or ROAD_BLOCK).
                if (package.Streets != null)
                    ApplyStreets(owner, package.Streets, visualsRoot, collidersRoot, rainCoversRoot, surfacesRoot, options, report);
                if (package.Rim != null)
                    ApplyRim(owner, package.Rim, visualsRoot, collidersRoot, rainCoversRoot, options, report);

                ApplyDistrictClearanceAndObstacleColliders(city, marker, owner, collidersRoot, report);

                Physics.SyncTransforms();
                var wet = world.GetComponentInChildren<SoraWetSurfaces>();
                if (wet != null) wet.RefreshGround();

                report.Applied = true;
                Debug.Log("SORA ZONING: applied '" + package.Id + "' (blocks=" + report.ActiveBlockCount +
                    ", lotsUpdated=" + report.LotsUpdated + ", lotsCreated=" + report.LotsCreated +
                    ", lanes=" + report.LanesCreated + ", vehiclesWithdrawn=" + report.VehiclesWithdrawn +
                    ", optionalVansOff=" + report.OptionalVansDisabled + ", parking=" + report.ParkingSpotsCreated +
                    ", skippedOccupied=" + report.SkippedOccupiedIds.Count + ", fallbacks=" + report.FallbackModelsUsed + ").");
                return true;
            }
            catch (Exception ex)
            {
                report.Errors.Add(ex.Message);
                Debug.LogException(ex);
                UnityEngine.Object.DestroyImmediate(marker);
                if (Application.isPlaying) UnityEngine.Object.Destroy(overlayGo);
                else UnityEngine.Object.DestroyImmediate(overlayGo);
                return false;
            }
        }

        private static void ApplyVehicleWithdrawals(
            Transform city,
            SoraZoningAppliedMarker marker,
            SoraZoningVehicles vehicles,
            SoraZoningLoadOptions options,
            SoraZoningApplyReport report)
        {
            marker.OwnsVehicles = vehicles.Old.Count > 0 || vehicles.Parking.Count > 0;
            foreach (var v in vehicles.Old)
            {
                if (v.Id == "Car--16.5") marker.SuppressedFrontageSites.Add("H2-2-S");
                if (v.Id == "B06-PARK-0") marker.SuppressedFrontageSites.Add("H3-2-N");
                if (v.Id == "EDGE_EAST_3") marker.SuppressedFrontageSites.Add("V1-2-W");
            }

            var allRenderers = city.GetComponentsInChildren<MeshRenderer>(true);
            var allLights = city.GetComponentsInChildren<Light>(true);
            var allColliders = city.GetComponentsInChildren<BoxCollider>(true);

            foreach (var old in vehicles.Old)
            {
                if (old.Action == "optionalVan")
                {
                    bool enable = options.IsOptionalVehicleEnabled(old.Id);
                    var handle = CollectVehicleHandle(old.Id, allRenderers, allLights, allColliders);
                    handle.SetActive(enable);
                    marker.RegisterOptionalVan(handle);
                    if (enable)
                    {
                        report.OptionalVansEnabled++;
                    }
                    else
                    {
                        marker.WithdrawnVehicleIds.Add(old.Id);
                        report.OptionalVansDisabled++;
                    }
                    continue;
                }

                // remove or move: disable every matching renderer, shadow, light, halo and collider (never delete 122-box manifest).
                var withdrawn = CollectVehicleHandle(old.Id, allRenderers, allLights, allColliders);
                withdrawn.SetActive(false);
                marker.WithdrawnVehicleIds.Add(old.Id);
                report.VehiclesWithdrawn++;
            }
        }

        private static SoraZoningOptionalVanHandle CollectVehicleHandle(
            string vehicleId,
            MeshRenderer[] allRenderers,
            Light[] allLights,
            BoxCollider[] allColliders)
        {
            var handle = new SoraZoningOptionalVanHandle { VehicleId = vehicleId, Enabled = true };
            Vector3? anchorPos = null;

            // Match colliders first (both "VEHICLE - <id>" in 122-box manifest and tagged Car/Japan_Minivan_Inst).
            for (int i = 0; i < allColliders.Length; i++)
            {
                BoxCollider col = allColliders[i];
                if (col == null) continue;
                bool match = col.name == "VEHICLE - " + vehicleId;
                if (!match)
                {
                    var tag = col.GetComponent<SoraZoningTag>();
                    if (tag != null && tag.VehicleId == vehicleId) match = true;
                }
                if (!match && vehicleId.StartsWith("Car-", StringComparison.Ordinal))
                {
                    string byPos = SoraZoningMath.ResolveMinivanId(col.transform.position.x, col.transform.position.z);
                    if (byPos == vehicleId && (col.name == "Car" || col.name == "Japan_Minivan_Inst"))
                        match = true;
                }
                if (match)
                {
                    if (!anchorPos.HasValue) anchorPos = col.bounds.center;
                    handle.Colliders.Add(col);
                    foreach (var r in col.GetComponentsInChildren<MeshRenderer>(true))
                        if (!handle.Renderers.Contains(r)) handle.Renderers.Add(r);
                    foreach (var l in col.GetComponentsInChildren<Light>(true))
                        if (!handle.Lights.Contains(l)) handle.Lights.Add(l);
                }
            }

            // Match Kenney renderers, tagged shadows/halos, and fallback proximity shadows.
            string kenneyPrefix = "V05/KENNEY_CAR/" + vehicleId + "/";
            for (int i = 0; i < allRenderers.Length; i++)
            {
                MeshRenderer r = allRenderers[i];
                if (r == null) continue;
                bool match = r.name.StartsWith(kenneyPrefix, StringComparison.Ordinal);
                if (!match)
                {
                    var tag = r.GetComponentInParent<SoraZoningTag>();
                    if (tag != null && tag.VehicleId == vehicleId) match = true;
                }
                if (!match && anchorPos.HasValue && r.name == "CarShadow")
                {
                    Vector3 p = r.transform.position;
                    if (Mathf.Abs(p.x - anchorPos.Value.x) < 0.25f && Mathf.Abs(p.z - anchorPos.Value.z) < 0.25f)
                        match = true;
                }
                if (match && !handle.Renderers.Contains(r))
                {
                    handle.Renderers.Add(r);
                    if (!anchorPos.HasValue) anchorPos = r.bounds.center;
                }
            }

            // Match tagged lights even if detached from collider hierarchy.
            for (int i = 0; i < allLights.Length; i++)
            {
                Light l = allLights[i];
                if (l == null) continue;
                var tag = l.GetComponentInParent<SoraZoningTag>();
                if (tag != null && tag.VehicleId == vehicleId && !handle.Lights.Contains(l))
                    handle.Lights.Add(l);
            }

            return handle;
        }

        private static void ApplyBlockLayout(
            Transform city,
            SoraZoningAppliedMarker marker,
            SoraDemoCore owner,
            SoraZoningPackage package,
            SoraZoningLayout layout,
            Transform visualsRoot,
            Transform collidersRoot,
            Transform rainCoversRoot,
            Transform surfacesRoot,
            SoraZoningLoadOptions options,
            SoraZoningApplyReport report)
        {
            var handledAnchors = new HashSet<string>(StringComparer.Ordinal);

            bool local = layout.Sites != null && options.AllowPrivateGlbLoading && SoraCityFrontages.Available;
            if (local)
            {
                foreach (var site in layout.Sites)
                    marker.Sites.Add(site.id, site);
            }
            // Lots
            foreach (var lot in layout.Lots)
            {
                if (lot.Id == "NE-01")
                {
                    report.LotsSkippedMart++;
                    continue;
                }

                SoraZoningAnchor anchor;
                package.Anchors.TryGetValue(lot.Id, out anchor);
                if (anchor != null) handledAnchors.Add(lot.Id);

                if (!local && layout.Sites != null && (lot.Id.StartsWith("NHA-") || SoraZoningMath.NewLotIdRegex.IsMatch(lot.Id)))
                {
                    var house = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Alley/Prefabs/HouseA"), visualsRoot).transform;
                    house.name = "HouseA_Lot_" + lot.Id;
                    FitPortable(house, lot);
                    OpenGate(house, lot);
                    Wall(house, lot, collidersRoot, owner, report);
                    report.FallbackModelsUsed++;
                    report.LotsCreated++;
                }
                else if (SoraZoningMath.NewLotIdRegex.IsMatch(lot.Id))
                {
                    SoraZoningModelSpec modelSpec;
                    package.Models.TryGetValue(lot.Model, out modelSpec);
                    if (marker.Sites.ContainsKey(lot.Id) && modelSpec != null)
                    {
                        // Local sites stage the GLB and collider together, including reuse of NHA-05.
                        if (modelSpec.Source.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
                        {
                            string root = options.AllowedAssetRoot;
                            if (string.IsNullOrEmpty(root) && package.SourceFiles.Count > 0)
                                root = Path.GetDirectoryName(Path.GetFullPath(package.SourceFiles[0]));
                            if (!SoraZoningMath.TryResolveSafeRelativePath(root, modelSpec.Source, out string file))
                                throw new InvalidDataException(lot.Id);
                            marker.GlbFiles.Add(lot.Id, file);
                        }
                    }
                    else CreateNewLot(lot, modelSpec, anchor, owner, visualsRoot, collidersRoot, rainCoversRoot, marker, options, report);
                    report.LotsCreated++;
                }
                else
                {
                    if (!lot.Id.StartsWith("NHA-", StringComparison.Ordinal))
                        UpdateExistingLot(city, lot, anchor, owner, visualsRoot, collidersRoot, rainCoversRoot, report);
                    report.LotsUpdated++;
                }
            }

            // Lanes (walkable surfaces recognized by SoraWetSurfaces)
            foreach (var lane in layout.Lanes)
            {
                for (int i = 0; i < lane.Points.Count - 1; i++)
                {
                    var a = lane.Points[i];
                    var b = lane.Points[i + 1];
                    Vector3 delta = new Vector3(b.X - a.X, 0f, b.Z - a.Z);
                    float len = delta.magnitude;
                    if (len < 0.05f) continue;
                    Vector3 mid = new Vector3((a.X + b.X) * 0.5f, -0.105f, (a.Z + b.Z) * 0.5f);
                    if (i > 0)
                    {
                        mid -= delta.normalized * (lane.Width * .25f);
                        len += lane.Width * .5f;
                    }
                    float yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                    CreateSurfaceSlab(surfacesRoot, "BLOCK_LAND/Alley", mid, yaw,
                        new Vector3(lane.Width, 0.22f, len), "Alley/Pavers", false);
                }
                report.LanesCreated++;
            }

            // Yards
            foreach (var yard in layout.Yards)
            {
                if (local && (yard.Id == "B05-PORCH" || yard.Id == "B05-H3")) continue;
                bool garden = yard.Use != null && (yard.Use.Contains("xanh") || yard.Use.Contains("Vườn") ||
                    yard.Use.Contains("Bồn") || yard.Use.Contains("Bụi") || yard.Use.Contains("Thông"));
                CreateSurfaceSlab(surfacesRoot, "BLOCK_LAND/Courtyard",
                    new Vector3(yard.X, -0.105f, yard.Z), 0f,
                    new Vector3(yard.Dx, 0.22f, yard.Dz), "Alley/Pavers", false, garden);
                report.YardsCreated++;
            }

            // Props (P001..P050)
            foreach (var prop in layout.Props)
            {
                if (prop.Action == "keep")
                {
                    report.PropsKept++;
                    continue;
                }
                if (layout.Sites != null) { if (prop.Action == "remove") report.PropsRemoved++; else report.PropsMoved++; continue; } // paired boxes and models are in the replacement sites
                marker.SuppressedPropIds.Add(prop.Id);
                SuppressExistingPropObject(city, prop.Id);
                if (prop.Action == "remove")
                {
                    report.PropsRemoved++;
                    continue;
                }
                PlacePropVisualAndOptionalCollider(owner, visualsRoot, collidersRoot,
                    prop.Id, prop.Model, new Vector3(prop.X, prop.Y, prop.Z), prop.Yaw,
                    new Vector3(prop.Dx, 1.0f, prop.Dz), true, report);
                report.PropsMoved++;
            }

            // Extra props (distinct from P001..P050)
            var district = city.GetComponentsInChildren<Transform>(true);
            foreach (var ep in layout.ExtraProps)
            {
                if (ep.Origin != null)
                {
                    var item = Array.Find(district, t => t.name == ep.Model &&
                        (ep.Lot != null ? t.GetComponent<SoraZoningTag>()?.LotId == ep.Lot :
                        Mathf.Abs(t.position.x - ep.Origin.X) < .005f && Mathf.Abs(t.position.z - ep.Origin.Z) < .005f));
                    if (ep.Action == "remove")
                    {
                        if (item) item.gameObject.SetActive(false);
                        continue;
                    }
                    if (!item && ep.Model == "NoticeBoard")
                        item = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Alley/Prefabs/NoticeBoard"), visualsRoot).transform;
                    if (!item && !local)
                    {
                        if (!SoraZoningMath.SafeIdRegex.IsMatch(ep.Model)) continue;
                        var prefab = Resources.Load<GameObject>("Alley/Prefabs/" + ep.Model);
                        if (!prefab) continue;
                        item = UnityEngine.Object.Instantiate(prefab, visualsRoot).transform;
                        item.name = ep.Model;
                    }
                    if (!item) { Debug.LogWarning("SORA ZONING missing " + ep.Id); continue; }
                    item.gameObject.SetActive(true);
                    item.SetPositionAndRotation(new Vector3(ep.X, ep.Y, ep.Z), Quaternion.Euler(0, ep.Yaw, 0));
                    if (ep.Scale > 0) item.localScale = Vector3.one * ep.Scale;
                    report.ExtraPropsCreated++;
                    continue;
                }
                if (ep.Action == "remove") continue;
                if (ep.Model == "CedarRail")
                {
                    CreateSurfaceSlab(surfacesRoot, ep.Id, new Vector3(ep.X,ep.Y+ep.Dy/2,ep.Z), 0,
                        new Vector3(ep.Dx,ep.Dy,ep.Dz), "Alley/Cedar", false);
                    report.ExtraPropsCreated++;
                    continue;
                }
                bool solid = ep.Collision == "solid";
                PlacePropVisualAndOptionalCollider(owner, visualsRoot, collidersRoot,
                    ep.Id, ep.Model, new Vector3(ep.X, ep.Y, ep.Z), ep.Yaw,
                    new Vector3(ep.Dx, ep.Dy, ep.Dz), solid, report, ep.Scale);
                report.ExtraPropsCreated++;
            }

            foreach (string id in handledAnchors)
                report.AnchorsApplied++;
        }

        private static void ApplyRemainingAnchors(
            Transform city,
            SoraDemoCore owner,
            SoraZoningPackage package,
            SoraZoningAppliedMarker marker,
            SoraZoningLoadOptions options,
            Transform visualsRoot,
            Transform collidersRoot,
            Transform rainCoversRoot,
            SoraZoningApplyReport report)
        {
            foreach (var kv in package.Anchors)
            {
                string lotId = kv.Key;
                if (lotId == "NE-01") continue;
                string block = SoraZoningMath.InferBlockForLotId(lotId);
                if (options.ScopeAnchorsToActiveBlocks && marker.ActiveBlocks.Count > 0 && !marker.ActiveBlocks.Contains(block))
                    continue;
                SoraZoningLayout layout;
                if (package.Layouts.TryGetValue(block ?? string.Empty, out layout) &&
                    layout.Lots.Exists(l => l.Id == lotId))
                    continue;

                UpdateExistingLot(city, null, kv.Value, owner, visualsRoot, collidersRoot, rainCoversRoot, report);
                report.AnchorsApplied++;
            }
        }

        private static void CreateNewLot(
            SoraZoningLot lot,
            SoraZoningModelSpec spec,
            SoraZoningAnchor anchor,
            SoraDemoCore owner,
            Transform visualsRoot,
            Transform collidersRoot,
            Transform rainCoversRoot,
            SoraZoningAppliedMarker marker,
            SoraZoningLoadOptions options,
            SoraZoningApplyReport report)
        {
            string localFront = anchor != null && !string.IsNullOrEmpty(anchor.Front)
                ? anchor.Front
                : spec != null && !string.IsNullOrEmpty(spec.Front)
                    ? spec.Front
                    : SoraZoningMath.DefaultLocalFrontForModel(lot.Model);
            float yawFix = anchor != null ? anchor.YawFix : 0f;
            float yaw = SoraZoningMath.ComputeWorldYaw(lot.Face, localFront, yawFix);
            float height = spec != null ? spec.SizeY : 6.2f;
            float groundY = spec != null ? spec.GroundY : 0f;
            float baseY = anchor != null ? anchor.BaseY : 0f;
            float posY = SoraZoningMath.ComputeAnchoredWorldY(groundY, baseY, 1f);

            var visualHost = new GameObject("NewLot_" + lot.Id);
            visualHost.transform.SetParent(visualsRoot, false);
            visualHost.transform.position = new Vector3(lot.X, posY, lot.Z);
            visualHost.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            SoraZoningTag.AttachLot(visualHost, lot.Id);

            bool built = false;
            if (spec != null && spec.Parts.Count > 0)
            {
                for (int i = 0; i < spec.Parts.Count; i++)
                {
                    var part = spec.Parts[i];
                    GameObject prefab = TryLoadAllowedPrefab(part.Source);
                    if (prefab == null) continue;
                    var go = UnityEngine.Object.Instantiate(prefab, visualHost.transform, false);
                    go.name = part.Name;
                    go.transform.localPosition = new Vector3(part.LocalX, part.LocalY, part.LocalZ);
                    go.transform.localRotation = Quaternion.Euler(part.RotX, part.RotY, part.RotZ);
                    go.transform.localScale = new Vector3(part.ScaleX, part.ScaleY, part.ScaleZ);
                    StripColliders(go);
                    built = true;
                }
            }

            if (!built && spec != null && !string.IsNullOrEmpty(spec.Source))
            {
                if (spec.Source.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
                {
                    if (options.AllowPrivateGlbLoading && Application.isPlaying &&
                        SoraCityFrontages.Available && spec.Source.StartsWith("NHA-", StringComparison.Ordinal))
                    {
                        marker.PendingGlbUpgrades.Add(new SoraZoningGlbUpgrade
                        {
                            ModelId = Path.GetFileNameWithoutExtension(spec.Source),
                            Position = new Vector3(lot.X, posY, lot.Z),
                            Yaw = yaw,
                            FallbackObject = visualHost
                        });
                        report.PendingGlbUpgrades++;
                    }
                }
                else
                {
                    GameObject prefab = TryLoadAllowedPrefab(spec.Source);
                    if (prefab != null)
                    {
                        var go = UnityEngine.Object.Instantiate(prefab, visualHost.transform, false);
                        go.name = lot.Id + "_Model";
                        go.transform.localPosition = Vector3.zero;
                        go.transform.localRotation = Quaternion.identity;
                        FitPrefabXZ(go, lot.Dx, lot.Dz, yaw);
                        StripColliders(go);
                        built = true;
                    }
                }
            }

            if (!built)
            {
                // Safe built-in fallback shell (visual only, collider-free).
                BuildFallbackBuildingShell(visualHost.transform, lot.Id, lot.Dx, height, lot.Dz);
                report.FallbackModelsUsed++;
            }

            // Separate colliders and rain covers; never trap a twin standing inside the lot.
            if (anchor != null && anchor.Boxes.Count > 0)
            {
                EmitAnchorBoxes(lot.Id, new Vector3(lot.X, posY, lot.Z), yaw, Vector3.one, anchor, owner, collidersRoot, rainCoversRoot, report);
            }
            else
            {
                if (IsOccupiedByTwin(owner, lot.X, lot.Z, lot.Dx, lot.Dz))
                {
                    report.SkippedOccupiedIds.Add(lot.Id);
                    report.Warnings.Add("Skipped solid collider for '" + lot.Id + "' because a twin occupies the plot.");
                }
                else
                {
                    CreateBoxCollider(collidersRoot, "LotWall_" + lot.Id,
                        new Vector3(lot.X, height * 0.5f, lot.Z),
                        new Vector3(lot.Dx, height, lot.Dz), 0f, false);
                    report.SolidCollidersCreated++;
                }
            }
        }

        internal static SoraZoningLot Placement(string id)
        {
            if (id == null || ActivePackage == null) return null;
            string block = SoraZoningMath.InferBlockForLotId(id);
            return block != null && ActiveOptions.AllowsBlock(block) && ActivePackage.Layouts.TryGetValue(block, out var layout)
                ? layout.Lots.Find(l => l.Id == id && l.ScaleY > 0) : null;
        }

        internal static void OpenGate(Transform house, SoraZoningLot lot)
        {
            bool garden = lot.Id.StartsWith("B09-INNER-");
            float door = house.InverseTransformPoint(new Vector3(lot.DoorX,0,lot.DoorZ)).x;
            foreach (var part in house.GetComponentsInChildren<Transform>())
            {
                if (lot.Id == "B07-INNER-2" && house.name.StartsWith("HouseC_"))
                {
                    if (part.name == "Gateposts_EnamelCaaa699R43M0") part.gameObject.SetActive(false);
                    continue;
                }
                if (part.name == "Gate" || !garden && part.name is "Gateposts" or "Mailbox" or "Plaque" or "Fence" ||
                    lot.BlockId == "B06" && part.name is "Ground" or "Boundary")
                    part.gameObject.SetActive(false);
                else if (garden && part.name is "Gateposts" or "Mailbox" or "Plaque")
                {
                    var p = part.localPosition;
                    p.x = door + (p.x - door) * 1.26f;
                    part.localPosition = p;
                    var scale = part.localScale;
                    scale.x *= 1.26f;
                    part.localScale = scale;
                }
            }
        }

        internal static void FitPortable(Transform house, SoraZoningLot lot)
        {
            house.SetPositionAndRotation(new Vector3(lot.X,-.001f,lot.Z), Quaternion.Euler(0,SoraZoningMath.FaceToYaw(lot.Face),0));
            house.localScale = Vector3.one;
            var bounds = new Bounds(house.position, Vector3.zero);
            foreach (var r in house.GetComponentsInChildren<MeshRenderer>()) bounds.Encapsulate(r.bounds);
            float x = lot.Dx / Mathf.Max(.1f, bounds.size.x), z = lot.Dz / Mathf.Max(.1f, bounds.size.z);
            bool turn = lot.Face is "W" or "E";
            house.localScale = new Vector3(turn ? z : x, 1, turn ? x : z) * .96f;
        }

        // Only active ground-floor walls participate. Fences, balconies and roof edges cannot block a lane.
        static void Wall(Transform house, SoraZoningLot lot, Transform solids, SoraDemoCore owner, SoraZoningApplyReport report)
        {
            Bounds bounds = default;
            foreach (var r in house.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.name.StartsWith("LowerWall") && !r.name.Contains("House_Wall")) continue;
                if (bounds.size == Vector3.zero) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
            }
            if (bounds.size == Vector3.zero) throw new InvalidDataException("No walls for " + lot.Id);
            var at = bounds.center;
            var size = bounds.size;
            at.y = size.y / 2 - .001f;
            if (IsOccupiedByTwin(owner, at.x, at.z, size.x, size.z)) report.SkippedOccupiedIds.Add(lot.Id);
            else
            {
                CreateBoxCollider(solids, lot.Id, at, size, 0, false);
                report.SolidCollidersCreated++;
            }
        }

        internal static void FitLot(Transform house, SoraZoningLot lot, SoraZoningAnchor anchor)
        {
            var front = anchor?.Front ?? lot.Front ?? SoraZoningMath.DefaultLocalFrontForModel(lot.Model);
            float yaw = SoraZoningMath.ComputeWorldYaw(lot.Face, front, anchor?.YawFix ?? 0);
            float y = -.001f - (anchor?.BaseY ?? 0) * lot.ScaleY;
            house.SetPositionAndRotation(new Vector3(lot.Origin?.X ?? lot.X, y, lot.Origin?.Z ?? lot.Z), Quaternion.Euler(0, yaw, 0));
            house.localScale = new Vector3(lot.ScaleX, lot.ScaleY, lot.ScaleZ);
        }

        private static void UpdateExistingLot(
            Transform city,
            SoraZoningLot lot,
            SoraZoningAnchor anchor,
            SoraDemoCore owner,
            Transform visualsRoot,
            Transform collidersRoot,
            Transform rainCoversRoot,
            SoraZoningApplyReport report)
        {
            string lotId = lot != null ? lot.Id : anchor.Id;
            if (anchor != null && anchor.Decision == "keep" && lot == null)
                return;

            // Find the placed district building GameObject and its existing colliders.
            GameObject buildingGo = null;
            var attachedDecor = new List<GameObject>();
            foreach (var tag in city.GetComponentsInChildren<SoraZoningTag>(true))
            {
                if (tag == null || tag.LotId != lotId) continue;
                if (tag.name.Contains("_Lot_")) buildingGo = tag.gameObject;
                else attachedDecor.Add(tag.gameObject);
            }

            Vector3 targetCenter = lot != null
                ? new Vector3(lot.X, 0f, lot.Z)
                : (buildingGo != null ? new Vector3(buildingGo.transform.position.x, 0f, buildingGo.transform.position.z) : Vector3.zero);
            Vector3 scale = buildingGo != null ? buildingGo.transform.localScale : Vector3.one;
            float yaw = buildingGo != null ? buildingGo.transform.eulerAngles.y : 0f;

            if (lot != null)
            {
                string modelId = !string.IsNullOrEmpty(lot.Model) ? lot.Model : (anchor != null ? anchor.Model : null);
                string localFront = anchor != null && !string.IsNullOrEmpty(anchor.Front)
                    ? anchor.Front
                    : SoraZoningMath.DefaultLocalFrontForModel(modelId);
                float yawFix = anchor != null ? anchor.YawFix : 0f;
                yaw = SoraZoningMath.ComputeWorldYaw(lot.Face, localFront, yawFix);
            }

            float targetY = 0f;
            if (anchor != null && anchor.Decision == "adjust")
                targetY = SoraZoningMath.ComputeAnchoredWorldY(0f, anchor.BaseY, scale.y);

            if (lot != null && lot.ScaleY > 0)
            {
                if (!buildingGo) throw new InvalidDataException("Missing lot " + lot.Id);
                if (!buildingGo.name.StartsWith(lot.Model + "_Lot_", StringComparison.Ordinal))
                {
                    FitPortable(buildingGo.transform, lot);
                    DisableLegacyLotCollider(city, lotId);
                    Wall(buildingGo.transform, lot, collidersRoot, owner, report);
                    report.FallbackModelsUsed++;
                    return;
                }
                targetCenter.x = lot.Origin?.X ?? lot.X;
                targetCenter.z = lot.Origin?.Z ?? lot.Z;
                FitLot(buildingGo.transform, lot, anchor);
                scale = buildingGo.transform.localScale;
                targetY = buildingGo.transform.position.y;
                yaw = buildingGo.transform.eulerAngles.y;
            }
            if (buildingGo != null)
            {
                buildingGo.transform.position = new Vector3(targetCenter.x, targetY, targetCenter.z);
                if (lot != null) buildingGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            if (anchor == null && lot != null && lot.ScaleY > 0)
            {
                DisableLegacyLotCollider(city, lotId);
                Wall(buildingGo.transform, lot, collidersRoot, owner, report);
                foreach (var item in attachedDecor)
                    if (item.name is "Fence" or "Gate" || item.name == "Window" && item.transform.position.y < 2.2f)
                        item.SetActive(false);
            }
            // If anchor replaces collision boxes or adjusts height, hide old plinths/fences tagged to this lot.
            if (anchor != null && anchor.Decision == "adjust")
            {
                for (int i = 0; i < attachedDecor.Count; i++)
                {
                    GameObject d = attachedDecor[i];
                    if (d != null && (d.name == "Masonry plinth" || d.name == "Fence" || d.name == "Gate" || d.name == "Window" && d.transform.position.y < 2.2f))
                        d.SetActive(false);
                }
            }

            if (anchor != null && anchor.Boxes.Count > 0)
            {
                // Disable legacy coarse lot collider only when anchor defines replacement boxes.
                bool blockedByTwin = EmitAnchorBoxes(lotId, new Vector3(targetCenter.x, targetY, targetCenter.z), yaw, scale, anchor, owner, collidersRoot, rainCoversRoot, report);
                if (!blockedByTwin) DisableLegacyLotCollider(city, lotId);
            }
        }

        private static bool EmitAnchorBoxes(
            string lotId,
            Vector3 rootPos,
            float rootYaw,
            Vector3 rootScale,
            SoraZoningAnchor anchor,
            SoraDemoCore owner,
            Transform collidersRoot,
            Transform rainCoversRoot,
            SoraZoningApplyReport report)
        {
            Quaternion rot = Quaternion.Euler(0f, rootYaw, 0f);
            bool anyOccupied = false;
            foreach (var b in anchor.Boxes)
            {
                Vector3 localCenter = new Vector3(b.CenterX * rootScale.x, b.CenterY * rootScale.y, b.CenterZ * rootScale.z);
                Vector3 worldCenter = rootPos + rot * localCenter;
                Vector3 worldSize = new Vector3(b.SizeX * rootScale.x, b.SizeY * rootScale.y, b.SizeZ * rootScale.z);
                if (!b.Cover)
                {
                    if (IsOccupiedByTwin(owner, worldCenter.x, worldCenter.z, worldSize.x, worldSize.z))
                    {
                        anyOccupied = true;
                        report.SkippedOccupiedIds.Add(lotId + "/" + b.Name);
                        continue;
                    }
                    CreateBoxCollider(collidersRoot, lotId + "_" + b.Name, worldCenter, worldSize, rootYaw, false);
                    report.SolidCollidersCreated++;
                }
                else
                {
                    CreateBoxCollider(rainCoversRoot, lotId + "_Cover_" + b.Name, worldCenter, worldSize, rootYaw, true);
                    report.RainCoversCreated++;
                }
            }
            return anyOccupied;
        }

        private static void DisableLegacyLotCollider(Transform city, string lotId)
        {
            foreach (var col in city.GetComponentsInChildren<BoxCollider>(true))
            {
                if (col == null) continue;
                if (col.name == lotId || col.name == "BUILDING - " + lotId ||
                    col.transform.parent?.name == "CC0 storefront underlay " + lotId)
                    col.enabled = false;
            }
        }

        private static void ApplyParkingSpots(
            SoraZoningAppliedMarker marker,
            SoraDemoCore owner,
            SoraZoningVehicles vehicles,
            Transform visualsRoot,
            Transform collidersRoot,
            SoraZoningLoadOptions options,
            SoraZoningApplyReport report)
        {
            GameObject fallbackCar = Resources.Load<GameObject>("Alley/Prefabs/Car");
            Material shadowMat = Resources.Load<Material>("Alley/CarShadow");

            foreach (var spot in vehicles.Parking)
            {
                if (marker.Sites.ContainsKey(spot.Id)) { report.ParkingSpotsCreated++; continue; }
                var go = new GameObject("Parking_" + spot.Id);
                go.transform.SetParent(visualsRoot, false);
                go.transform.position = new Vector3(spot.X, spot.Y, spot.Z);
                go.transform.rotation = Quaternion.Euler(0f, spot.Yaw, 0f);
                SoraZoningTag.AttachVehicle(go, spot.Id);

                if (fallbackCar != null)
                {
                    var car = UnityEngine.Object.Instantiate(fallbackCar, go.transform, false);
                    car.name = spot.Model;
                    bool turn = Mathf.Abs(Mathf.Sin(spot.Yaw * Mathf.Deg2Rad)) > .5f;
                    float width = turn ? spot.Dz : spot.Dx, length = turn ? spot.Dx : spot.Dz;
                    var bounds = new Bounds(go.transform.position, Vector3.zero);
                    foreach (var r in car.GetComponentsInChildren<MeshRenderer>()) bounds.Encapsulate(r.bounds);
                    var size = bounds.size;
                    car.transform.localScale = new Vector3(width / (turn ? size.z : size.x), spot.Dy / size.y, length / (turn ? size.x : size.z));
                    report.FallbackModelsUsed++;
                    StripColliders(car);
                }
                else
                {
                    BuildFallbackBox(go.transform, spot.Model, new Vector3(spot.Dx, spot.Dy, spot.Dz), new Color(0.25f, 0.30f, 0.38f));
                    report.FallbackModelsUsed++;
                }

                if (shadowMat != null)
                {
                    var shade = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    shade.name = "CarShadow";
                    shade.transform.SetParent(go.transform, false);
                    shade.transform.localPosition = new Vector3(0f, 0.01f, 0f);
                    shade.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    shade.transform.localScale = new Vector3(spot.Dx * 1.15f, spot.Dz * 1.15f, 1f);
                    shade.GetComponent<MeshRenderer>().sharedMaterial = shadowMat;
                    StripColliders(shade);
                }

                if (options.AllowPrivateGlbLoading && Application.isPlaying &&
                    SoraCityFrontages.Available && spot.Model.StartsWith("XE-", StringComparison.Ordinal))
                {
                    marker.PendingGlbUpgrades.Add(new SoraZoningGlbUpgrade
                    {
                        ModelId = spot.Model,
                        Position = new Vector3(spot.X, spot.Y, spot.Z),
                        Yaw = spot.Yaw,
                        FallbackObject = go
                    });
                    report.PendingGlbUpgrades++;
                }

                if (IsOccupiedByTwin(owner, spot.X, spot.Z, spot.Dx, spot.Dz))
                {
                    report.SkippedOccupiedIds.Add(spot.Id);
                }
                else
                {
                    CreateBoxCollider(collidersRoot, "VEHICLE - " + spot.Id,
                        new Vector3(spot.X, spot.Y + spot.Dy * 0.5f, spot.Z),
                        new Vector3(spot.Dx, spot.Dy, spot.Dz), 0f, false);
                    report.SolidCollidersCreated++;
                }
                report.ParkingSpotsCreated++;
            }
        }

        private static void ApplyStreets(
            SoraDemoCore owner,
            SoraZoningStreets streets,
            Transform visualsRoot,
            Transform collidersRoot,
            Transform rainCoversRoot,
            Transform surfacesRoot,
            SoraZoningLoadOptions options,
            SoraZoningApplyReport report)
        {
            bool full = streets.Segments.Count == 40;
            var materials = new Dictionary<string, Material>();
            foreach (var seg in streets.Segments)
            {
                bool h2 = seg.Id == "H2-2" && seg.Items.Exists(i => i.Type == "pole" && i.Origin != null);
                foreach (var item in seg.Items)
                {
                    if (h2 || full)
                        PlaceStreet(item, surfacesRoot, collidersRoot, materials, full);
                    else PlaceGenericItem(owner, item, visualsRoot, collidersRoot, rainCoversRoot, surfacesRoot, report);
                    report.StreetItemsCreated++;
                }
            }
            foreach (var node in streets.Nodes)
            {
                foreach (var item in node.Items)
                {
                    if (full) PlaceStreet(item, surfacesRoot, collidersRoot, materials, true);
                    else PlaceGenericItem(owner, item, visualsRoot, collidersRoot, rainCoversRoot, surfacesRoot, report);
                    report.StreetItemsCreated++;
                }
            }
        }

        // V03/V04 already provide continuous asphalt. PHO gives world extents, not local box sizes.
        static void PlaceStreet(SoraZoningPlacedItem item, Transform surfaces, Transform solids,
            Dictionary<string, Material> materials, bool full)
        {
            if (item.Type == "road") return;
            if (item.Type == "wire")
            {
                if (!full || item.Sag == 0) return;
                var line = MakeChild(surfaces, item.Id).gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial = Resources.Load<Material>("Alley/Block");
                line.generateLightingData = true;
                line.widthMultiplier = Mathf.Min(item.Dx, item.Dz);
                line.positionCount = 17;
                for (int i = 0; i <= 16; i++)
                {
                    float t = i / 16f;
                    line.SetPosition(i, Vector3.Lerp(item.A, item.B, t) - Vector3.up * (4 * item.Sag * t * (1 - t)));
                }
                return;
            }
            var at = new Vector3(item.X, item.Y, item.Z);
            if (full && item.Type == "pole")
            {
                CreateBoxCollider(solids, item.Id, at + Vector3.up * item.Dy / 2,
                    new Vector3(item.Dx, item.Dy, item.Dz), 0, false);
                return;
            }
            bool walk = item.Type is "sidewalk" or "ramp" or "landing";
            bool post = item.Type == "pole";
            var go = GameObject.CreatePrimitive(post ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            go.name = walk ? "SIDEWALK/" + item.Id : item.Id;
            go.transform.SetParent(surfaces, false);
            var r = go.GetComponent<MeshRenderer>();
            if (walk)
            {
                bool alongZ = item.Side is "W" or "E";
                float run = alongZ ? item.Dz : item.Dx;
                float length = Mathf.Sqrt(run * run + item.Rise * item.Rise);
                float angle = Mathf.Atan2(item.Rise, run) * Mathf.Rad2Deg;
                var slope = alongZ ? Quaternion.Euler(-angle,0,0) : Quaternion.Euler(0,0,angle);
                go.transform.SetPositionAndRotation(at - slope * Vector3.up * .06f, slope);
                go.transform.localScale = alongZ ? new Vector3(item.Dx,.12f,length) : new Vector3(length,.12f,item.Dz);
                r.sharedMaterial = Resources.Load<Material>("Alley/Pavers");
                return;
            }
            go.GetComponent<Collider>().enabled = false;
            bool paint = item.Type is "centerLine" or "stopLine" or "crosswalk";
            string key = item.Material ?? item.Type;
            if (!materials.TryGetValue(key, out var mat))
                materials[key] = mat = MakeFallbackLitMaterial(key, item.Type == "centerLine" ?
                    new Color(.96f,.55f,.12f) : paint ? Color.white : new Color(.19f,.21f,.23f));
            r.sharedMaterial = mat;
            if (post)
            {
                at.y += item.Dy / 2;
                go.transform.position = at;
                go.transform.localScale = new Vector3(.14f, item.Dy / 2, .14f);
                CreateBoxCollider(solids, item.Id, at, new Vector3(item.Dx, item.Dy, item.Dz), 0, false);
                return;
            }
            go.transform.position = at + Vector3.up * (paint ? 0 : .002f);
            go.transform.localScale = new Vector3(item.Dx, .002f, item.Dz);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (item.Type == "crosswalk")
            {
                bool alongX = item.Dx > item.Dz;
                var step = (alongX ? Vector3.right : Vector3.forward) * .8f;
                go.transform.localScale = new Vector3(alongX ? .4f : item.Dx,.002f,alongX ? item.Dz : .4f);
                go.transform.position = at - 3 * step;
                for (int n = -2; n <= 3; n++)
                    UnityEngine.Object.Instantiate(go, at + n * step, Quaternion.identity, surfaces);
            }
        }

        private static void ApplyRim(
            SoraDemoCore owner,
            SoraZoningRim rim,
            Transform visualsRoot,
            Transform collidersRoot,
            Transform rainCoversRoot,
            SoraZoningLoadOptions options,
            SoraZoningApplyReport report)
        {
            var groups = new List<SoraZoningRimGroup>();
            groups.AddRange(rim.Sides);
            groups.AddRange(rim.Ends);
            groups.AddRange(rim.Corners);
            foreach (var group in groups)
            {
                bool local = options.AllowPrivateGlbLoading && SoraCityFrontages.Available;
                foreach (var mark in group.Marks)
                {
                    bool bed = mark.Type == "bed";
                    if (!bed && !local) continue;
                    var face = MakeChild(visualsRoot, mark.Id);
                    face.SetPositionAndRotation(new Vector3(mark.X,mark.Y + .002f,mark.Z), Quaternion.Euler(90,0,0));
                    face.localScale = new Vector3(mark.Dx,mark.Dz,1);
                    face.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                    var r = face.gameObject.AddComponent<MeshRenderer>();
                    r.sharedMaterial = Resources.Load<Material>(bed ? "Alley/Pavers" : "Alley/Plaster");
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (bed)
                    {
                        var tint = new MaterialPropertyBlock();
                        tint.SetVector("_PavingTint", new Vector4(.59f,.91f,.59f,1));
                        r.SetPropertyBlock(tint);
                    }
                }
                foreach (var item in group.Items)
                {
                    if (item.Type == "frontage" || !local && item.Type == "endPost") continue; // GLB and its trunk, legs and rain cover belong to one site.
                    if (item.Source != null && item.Source.StartsWith("Alley/Prefabs/", StringComparison.Ordinal))
                    {
                        var prefab = TryLoadAllowedPrefab(item.Source);
                        if (!prefab) throw new InvalidDataException(item.Source);
                        var pivot = new Vector3(item.Origin?.X ?? item.X, item.Y, item.Origin?.Z ?? item.Z);
                        var instance = UnityEngine.Object.Instantiate(prefab, pivot, Quaternion.Euler(0,item.Yaw,0),visualsRoot);
                        instance.name = item.Id;
                        instance.transform.localScale = Vector3.one * item.Scale;
                        StripColliders(instance);
                        if (item.Collision == "solid" && !IsOccupiedByTwin(owner,item.X,item.Z,item.Dx,item.Dz))
                            CreateBoxCollider(collidersRoot,item.Id,new Vector3(item.X,item.Y + item.Dy/2,item.Z),
                                new Vector3(item.Dx,item.Dy,item.Dz),0,false);
                    }
                    else if (item.Type is "endPost" or "handoverMark")
                    {
                        if (item.Type == "endPost" && IsOccupiedByTwin(owner,item.X,item.Z,item.Dx,item.Dz)) continue;
                        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        cube.name = item.Id;
                        cube.transform.SetParent(visualsRoot,false);
                        cube.transform.position = new Vector3(item.X,item.Y + item.Dy/2,item.Z);
                        cube.transform.localScale = new Vector3(item.Dx,item.Dy,item.Dz);
                        cube.GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>(item.Type == "endPost" ? "Alley/Block" : "Alley/Plaster");
                        cube.GetComponent<Collider>().enabled = item.Type == "endPost";
                    }
                    else PlaceGenericItem(owner, item, visualsRoot, collidersRoot, rainCoversRoot, visualsRoot, report);
                    report.RimItemsCreated++;
                }
            }
        }

        private static void PlaceGenericItem(
            SoraDemoCore owner,
            SoraZoningPlacedItem item,
            Transform visualsRoot,
            Transform collidersRoot,
            Transform rainCoversRoot,
            Transform surfacesRoot,
            SoraZoningApplyReport report)
        {
            if (item.Type == "sidewalk" || item.Type == "ramp" || item.Type == "paving")
            {
                CreateSurfaceSlab(surfacesRoot, "SIDEWALK/Zoning",
                    new Vector3(item.X, item.Y, item.Z), item.Yaw,
                    new Vector3(item.Dx, item.Dy, item.Dz), item.Material ?? "Alley/Pavers", false);
                return;
            }

            PlacePropVisualAndOptionalCollider(owner, visualsRoot, collidersRoot,
                item.Id, item.Source, new Vector3(item.X, item.Y, item.Z), item.Yaw,
                new Vector3(item.Dx, item.Dy, item.Dz), item.Collision == "solid", report);

            if (item.Collision == "cover")
            {
                CreateBoxCollider(rainCoversRoot, "Cover_" + item.Id,
                    new Vector3(item.X, item.Y + item.Dy * 0.5f, item.Z),
                    new Vector3(item.Dx, item.Dy, item.Dz), item.Yaw, true);
                report.RainCoversCreated++;
            }
        }

        private static void PlacePropVisualAndOptionalCollider(
            SoraDemoCore owner,
            Transform visualsRoot,
            Transform collidersRoot,
            string id,
            string source,
            Vector3 worldPos,
            float yaw,
            Vector3 size,
            bool solidCollider,
            SoraZoningApplyReport report, float scale = 1)
        {
            var host = new GameObject("Prop_" + id);
            host.transform.SetParent(visualsRoot, false);
            host.transform.position = worldPos;
            host.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            GameObject prefab = TryLoadAllowedPrefab(source);
            if (prefab != null)
            {
                var inst = UnityEngine.Object.Instantiate(prefab, host.transform, false);
                inst.name = source;
                if (scale > 0) inst.transform.localScale = source == "Planter" ? new Vector3(scale,.8f,scale) : Vector3.one * scale;
                StripColliders(inst);
            }
            else
            {
                BuildFallbackBox(host.transform, id, size, new Color(0.45f, 0.50f, 0.52f));
                report.FallbackModelsUsed++;
            }

            if (!solidCollider) return;
            if (IsOccupiedByTwin(owner, worldPos.x, worldPos.z, size.x, size.z))
            {
                report.SkippedOccupiedIds.Add(id);
                return;
            }
            CreateBoxCollider(collidersRoot, "Col_" + id,
                worldPos + Vector3.up * (size.y * 0.5f), size, yaw, false);
            report.SolidCollidersCreated++;
        }

        private static void SuppressExistingPropObject(Transform city, string propId)
        {
            CanonicalPropSource src = SoraZoningMath.FindCanonicalProp(propId);
            if (src == null) return;
            foreach (var t in city.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == city) continue;
                if (t.name != src.ObjectName && !t.name.StartsWith(src.ObjectName + "_", StringComparison.Ordinal))
                    continue;
                Vector3 p = t.position;
                if (Mathf.Abs(p.x - src.X) < 0.35f && Mathf.Abs(p.z - src.Z) < 0.35f)
                    t.gameObject.SetActive(false);
            }
        }

        private static GameObject TryLoadAllowedPrefab(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) return null;
            if (source.StartsWith("Alley/Prefabs/", StringComparison.Ordinal))
                return Resources.Load<GameObject>(source);
            if (source.StartsWith("SoraNtrEnvironment/", StringComparison.Ordinal))
                return SoraNtrRuntimeDistrict.AllowLocalOverride ? Resources.Load<GameObject>(source) : null;
            if (source.StartsWith("SoraCity/Props/", StringComparison.Ordinal))
                return Resources.Load<GameObject>(source);
            if (SoraNtrRuntimeDistrict.AllowLocalOverride)
            {
                GameObject ntr = SoraNtrRuntimeDistrict.TryLoadKitPrefab(source);
                if (ntr != null) return ntr;
            }
            return Resources.Load<GameObject>("Alley/Prefabs/" + source);
        }

        private static void FitPrefabXZ(GameObject go, float lotDx, float lotDz, float yaw)
        {
            var renderers = go.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0) return;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            bool swapped = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.707f;
            float targetX = swapped ? lotDz : lotDx;
            float targetZ = swapped ? lotDx : lotDz;
            float sx = targetX / Mathf.Max(0.5f, b.size.x);
            float sz = targetZ / Mathf.Max(0.5f, b.size.z);
            float sy = Mathf.Clamp((sx + sz) * 0.5f, 0.7f, 1.15f);
            go.transform.localScale = new Vector3(sx, sy, sz);
        }

        private static void BuildFallbackBuildingShell(Transform parent, string label, float dx, float height, float dz)
        {
            Material mat = Resources.Load<Material>("Alley/Plaster");
            if (mat == null) mat = MakeFallbackLitMaterial("ZoningFallbackWall", new Color(0.56f, 0.58f, 0.60f));
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "FallbackShell_" + label;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            go.transform.localScale = new Vector3(dx, height, dz);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            StripColliders(go);
        }

        private static void BuildFallbackBox(Transform parent, string label, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Fallback_" + label;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = MakeFallbackLitMaterial("ZoningFallbackProp", color);
            StripColliders(go);
        }

        private static Material MakeFallbackLitMaterial(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var m = new Material(shader) { name = name, color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            return m;
        }

        private static void CreateSurfaceSlab(
            Transform parent,
            string surfaceName,
            Vector3 worldPos,
            float yaw,
            Vector3 size,
            string materialResource,
            bool trigger, bool garden = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = surfaceName;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = size;
            var mat = !string.IsNullOrEmpty(materialResource) ? Resources.Load<Material>(materialResource) : null;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            else go.GetComponent<MeshRenderer>().sharedMaterial = MakeFallbackLitMaterial("ZoningSurface", new Color(0.32f, 0.34f, 0.36f));
            if (surfaceName == "BLOCK_LAND/Alley" || garden)
            {
                // Preserve the common wet paving projection, with lighter stone on walking routes.
                var tint = new MaterialPropertyBlock();
                tint.SetVector("_PavingTint", garden ? new Vector4(.59f,.91f,.59f,1) : new Vector4(2.1f,1.83f,1.48f,1));
                go.GetComponent<MeshRenderer>().SetPropertyBlock(tint);
            }
            var col = go.GetComponent<Collider>();
            if (col != null) col.isTrigger = trigger;
        }

        private static BoxCollider CreateBoxCollider(
            Transform parent,
            string name,
            Vector3 worldCenter,
            Vector3 worldSize,
            float yaw,
            bool rainCover)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldCenter;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var box = go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = worldSize;
            box.isTrigger = false;
            if (rainCover)
            {
                go.layer = SoraWeather.RainCoverLayer;
                box.excludeLayers = ~0;
                box.layerOverridePriority = 1;
            }
            return box;
        }

        private static bool IsOccupiedByTwin(SoraDemoCore owner, float bx, float bz, float bdx, float bdz)
        {
            if (owner == null || owner.Characters == null) return false;
            for (int i = 0; i < owner.Characters.Count; i++)
            {
                var actor = owner.Characters[i];
                if (actor == null) continue;
                Vector3 p = actor.transform.position;
                if (SoraZoningMath.IsPointInsideSolidXZ(p.x, p.z, bx, bz, bdx, bdz, SoraZoningMath.DefaultTwinPadding))
                    return true;
            }
            return false;
        }

        private static void StripColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(c);
                else UnityEngine.Object.DestroyImmediate(c);
            }
        }

        private static bool NearXZ(Vector3 p, float x, float z, float tol = 0.2f)
        {
            return Mathf.Abs(p.x - x) < tol && Mathf.Abs(p.z - z) < tol;
        }

        private static bool TryComputeWorldBounds(Transform root, out Bounds worldBounds)
        {
            worldBounds = default;
            bool hasBounds = false;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!mr || !mr.enabled) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                Bounds local = mf.sharedMesh.bounds;
                Matrix4x4 m = mr.transform.localToWorldMatrix;
                Vector3 min = local.min;
                Vector3 max = local.max;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? min.x : max.x,
                        (i & 2) == 0 ? min.y : max.y,
                        (i & 4) == 0 ? min.z : max.z);
                    Vector3 wp = m.MultiplyPoint3x4(corner);
                    if (!hasBounds)
                    {
                        worldBounds = new Bounds(wp, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        worldBounds.Encapsulate(wp);
                    }
                }
            }
            return hasBounds;
        }

        private static void ApplyDistrictClearanceAndObstacleColliders(
            Transform city,
            SoraZoningAppliedMarker marker,
            SoraDemoCore owner,
            Transform collidersRoot,
            SoraZoningApplyReport report)
        {
            var roots = new List<Transform>();
            for (int i = 0; i < city.childCount; i++)
            {
                Transform child = city.GetChild(i);
                if (child.name == SoraNtrRuntimeDistrict.RootName || child.name == SoraAlleyDistrict.RootName)
                    roots.Add(child);
            }
            Transform visuals = city.Find(OverlayRootName + "/" + VisualsName);

            bool hasB06 = marker.ActiveBlocks.Contains("B06");
            bool hasB08 = marker.ActiveBlocks.Contains("B08");
            bool hasB09 = marker.ActiveBlocks.Contains("B09");

            // Pass A: Relocate/resize obstructing trees, shrubs and garage-blocking notice boards.
            for (int r = 0; r < roots.Count; r++)
            {
                Transform root = roots[r];
                for (int i = 0; i < root.childCount; i++)
                {
                    Transform t = root.GetChild(i);
                    if (!t || !t.gameObject.activeInHierarchy) continue;
                    string n = t.name;

                    if (hasB08)
                    {
                        if (n == "Pine" && NearXZ(t.position, -67.98f, 9.595f) && t.localScale.x > 0.4f)
                        {
                            t.SetPositionAndRotation(new Vector3(-67.65f, 0f, 9.85f), Quaternion.Euler(0f, -90f, 0f));
                            t.localScale = Vector3.one * 0.28f;
                        }
                        else if (n == "Shrub" && NearXZ(t.position, -68.18f, 9.595f) && t.localScale.x > 0.4f)
                        {
                            t.SetPositionAndRotation(new Vector3(-67.85f, 0f, 9.85f), Quaternion.Euler(0f, -90f, 0f));
                            t.localScale = Vector3.one * 0.30f;
                        }
                        else if (n == "Broadleaf" && NearXZ(t.position, -67.98f, 11.405f) && t.localScale.x > 0.4f)
                        {
                            t.SetPositionAndRotation(new Vector3(-67.65f, 0f, 11.20f), Quaternion.Euler(0f, -90f, 0f));
                            t.localScale = Vector3.one * 0.30f;
                        }
                        else if (n == "Shrub" && NearXZ(t.position, -68.18f, 11.405f) && t.localScale.x > 0.4f)
                        {
                            t.SetPositionAndRotation(new Vector3(-67.85f, 0f, 11.20f), Quaternion.Euler(0f, -90f, 0f));
                            t.localScale = Vector3.one * 0.32f;
                        }
                    }

                    if (hasB09)
                    {
                        if (n == "Broadleaf" && NearXZ(t.position, -67.98f, 56.405f))
                        {
                            t.SetPositionAndRotation(new Vector3(-67.85f, 0f, 62.35f), Quaternion.Euler(0f, -90f, 0f));
                            t.localScale = Vector3.one * 0.30f;
                        }
                        else if (n == "Shrub" && NearXZ(t.position, -68.18f, 56.405f))
                        {
                            t.SetPositionAndRotation(new Vector3(-68.05f, 0f, 62.35f), Quaternion.Euler(0f, -90f, 0f));
                            t.localScale = Vector3.one * 0.32f;
                        }
                    }

                    if (n == "NoticeBoard" || n == "NoticeBoard(Clone)")
                    {
                        if (hasB08 && NearXZ(t.position, -61.55f, 28.08f))
                            t.SetPositionAndRotation(new Vector3(-58.45f, 0f, 27.55f), Quaternion.Euler(0f, 0f, 0f));
                        else if (hasB06 && NearXZ(t.position, -23.08f, 51.24f))
                            t.SetPositionAndRotation(new Vector3(-22.85f, 0f, 47.05f), Quaternion.Euler(0f, 270f, 0f));
                        else if (hasB09 && NearXZ(t.position, -62.68f, 38.00f))
                            t.SetPositionAndRotation(new Vector3(-65.80f, 0f, 38.45f), Quaternion.Euler(0f, 180f, 0f));
                    }
                }
            }

            Physics.SyncTransforms();

            // Pass B: Emit solid colliders under overlay/Colliders (prefixed Col_ so lot anchor counts stay exact).
            var scanRoots = new List<Transform>(roots);
            if (visuals != null) scanRoots.Add(visuals);

            int dumpsterIdx = 0;
            int boardIdx = 0;
            int trunkIdx = 0;

            for (int r = 0; r < scanRoots.Count; r++)
            {
                Transform root = scanRoots[r];
                for (int i = 0; i < root.childCount; i++)
                {
                    Transform t = root.GetChild(i);
                    if (!t || !t.gameObject.activeInHierarchy) continue;
                    string n = t.name;

                    if (n == "Dumpster_Inst" || n == "Dumpster")
                    {
                        Bounds wb;
                        if (!TryComputeWorldBounds(t, out wb))
                            wb = new Bounds(t.position + Vector3.up * 0.433f, new Vector3(0.546f, 0.867f, 1.183f));
                        if (!IsOccupiedByTwin(owner, wb.center.x, wb.center.z, wb.size.x, wb.size.z))
                        {
                            CreateBoxCollider(collidersRoot, "Col_Dumpster_" + (++dumpsterIdx), wb.center, wb.size, 0f, false);
                            report.SolidCollidersCreated++;
                        }
                    }
                    else if (n == "NoticeBoard" || n == "NoticeBoard(Clone)")
                    {
                        Vector3 size = new Vector3(1.36f, 1.24f, 0.24f);
                        float yaw = t.eulerAngles.y;
                        bool swapped = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.707f;
                        float wx = swapped ? size.z : size.x;
                        float wz = swapped ? size.x : size.z;
                        if (!IsOccupiedByTwin(owner, t.position.x, t.position.z, wx, wz))
                        {
                            CreateBoxCollider(collidersRoot, "Col_NoticeBoard_" + (++boardIdx),
                                t.position + Vector3.up * 0.62f, size, yaw, false);
                            report.SolidCollidersCreated++;
                        }
                    }
                    else if (n == "Broadleaf" || n == "Pine")
                    {
                        if (Mathf.Abs(t.position.x + 5.5f) > 74f || Mathf.Abs(t.position.z - 10.5f) > 74f)
                            continue;
                        float w = Mathf.Clamp(0.36f * t.localScale.x, 0.22f, 0.40f);
                        float h = Mathf.Clamp(2.2f * t.localScale.y, 1.1f, 2.4f);
                        if (!IsOccupiedByTwin(owner, t.position.x, t.position.z, w, w))
                        {
                            CreateBoxCollider(collidersRoot, "Col_Trunk_" + (++trunkIdx),
                                t.position + Vector3.up * (h * 0.5f), new Vector3(w, h, w), 0f, false);
                            report.SolidCollidersCreated++;
                        }
                    }
                }
            }
        }

        private static Transform MakeChild(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            return t;
        }
    }
}

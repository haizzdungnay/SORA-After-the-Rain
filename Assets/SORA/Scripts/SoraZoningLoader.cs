using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Sora.AfterTheRain.Demo
{
    /// <summary>
    /// Strict schema-1 parser and validator for SORA zoning JSON packages.
    /// Supports single bundle JSON (mau.json) and multi-file outputs from B01-B09,
    /// N01-N05, THANG, NEN, VA, XE, PHO and RIA without mutating source files.
    /// </summary>
    public static class SoraZoningLoader
    {
        public static bool LoadBundleJson(
            string json,
            out SoraZoningPackage package,
            out SoraZoningValidationResult validation,
            SoraZoningLoadOptions options = null)
        {
            package = new SoraZoningPackage();
            validation = package.Validation;
            options = options ?? new SoraZoningLoadOptions();
            MergeJsonDocument(package, json, "bundle", validation, options);
            return validation.IsValid;
        }

        public static bool LoadFromFiles(
            IEnumerable<string> filePaths,
            out SoraZoningPackage package,
            out SoraZoningValidationResult validation,
            SoraZoningLoadOptions options = null)
        {
            package = new SoraZoningPackage();
            validation = package.Validation;
            options = options ?? new SoraZoningLoadOptions();
            if (filePaths == null)
            {
                validation.AddError("No zoning input files provided.");
                return false;
            }

            foreach (string path in filePaths)
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    validation.AddError("Missing zoning file: " + path);
                    continue;
                }
                string text;
                try
                {
                    text = File.ReadAllText(path);
                }
                catch (Exception ex)
                {
                    validation.AddError("Cannot read zoning file '" + path + "': " + ex.Message);
                    continue;
                }
                package.SourceFiles.Add(path);
                MergeJsonDocument(package, text, Path.GetFileName(path), validation, options);
            }

            if (package.SourceFiles.Count == 0 && validation.IsValid)
                validation.AddError("No readable zoning JSON files found.");
            return validation.IsValid;
        }

        public static bool LoadFromDirectory(
            string rootDirectory,
            out SoraZoningPackage package,
            out SoraZoningValidationResult validation,
            SoraZoningLoadOptions options = null)
        {
            package = new SoraZoningPackage();
            validation = package.Validation;
            options = options ?? new SoraZoningLoadOptions();

            if (string.IsNullOrWhiteSpace(rootDirectory) || !Directory.Exists(rootDirectory))
            {
                validation.AddError("Zoning directory not found: " + rootDirectory);
                return false;
            }

            string[] files = Directory.EnumerateFiles(rootDirectory, "*.json", SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (files.Length == 0)
            {
                validation.AddError("Zoning directory contains no JSON files: " + rootDirectory);
                return false;
            }

            return LoadFromFiles(files, out package, out validation, options);
        }

        public static void MergeJsonDocument(
            SoraZoningPackage target,
            string json,
            string sourceLabel,
            SoraZoningValidationResult validation,
            SoraZoningLoadOptions options = null)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (validation == null) throw new ArgumentNullException(nameof(validation));
            options = options ?? new SoraZoningLoadOptions();

            if (string.IsNullOrWhiteSpace(json))
            {
                validation.AddError(sourceLabel + ": empty JSON payload.");
                return;
            }

            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (Exception ex)
            {
                validation.AddError(sourceLabel + ": invalid JSON syntax (" + ex.Message + ").");
                return;
            }

            int schema;
            if (!TryReadInt(root, "schema", out schema) || schema != SoraZoningMath.ExpectedSchema)
            {
                validation.AddError(sourceLabel + ": schema must equal 1.");
                return;
            }

            string docId = ReadString(root, "id");
            if (string.IsNullOrWhiteSpace(docId) || !SoraZoningMath.SafeIdRegex.IsMatch(docId))
            {
                validation.AddError(sourceLabel + ": invalid or missing root id.");
                return;
            }

            if (target.Schema == 0) target.Schema = schema;
            if (string.IsNullOrEmpty(target.Id)) target.Id = docId;

            bool recognized = false;

            // Bundle format: layouts[] or layouts{}
            JToken layoutsTok = root["layouts"];
            if (layoutsTok != null)
            {
                recognized = true;
                if (layoutsTok is JArray arr)
                {
                    for (int i = 0; i < arr.Count; i++)
                    {
                        var lobj = arr[i] as JObject;
                        if (lobj == null)
                        {
                            validation.AddError(sourceLabel + ": layouts[" + i + "] must be an object.");
                            continue;
                        }
                        string blockId = ReadString(lobj, "id");
                        ParseLayoutObject(target, lobj, blockId, sourceLabel + ".layouts[" + i + "]", validation, options);
                    }
                }
                else if (layoutsTok is JObject map)
                {
                    foreach (var prop in map.Properties())
                    {
                        var lobj = prop.Value as JObject;
                        if (lobj == null)
                        {
                            validation.AddError(sourceLabel + ": layouts." + prop.Name + " must be an object.");
                            continue;
                        }
                        ParseLayoutObject(target, lobj, prop.Name, sourceLabel + ".layouts." + prop.Name, validation, options);
                    }
                }
                else
                {
                    validation.AddError(sourceLabel + ": layouts must be an array or object.");
                }
            }

            // Single-block layout.json format: lots / lanes / props / extraProps / yards
            if (root["lots"] != null || root["lanes"] != null || root["props"] != null || root["extraProps"] != null || root["yards"] != null)
            {
                recognized = true;
                ParseLayoutObject(target, root, docId, sourceLabel, validation, options);
            }

            if (root["models"] != null)
            {
                recognized = true;
                ParseModels(target, root["models"] as JArray, sourceLabel, validation, options);
            }

            if (root["anchors"] != null)
            {
                recognized = true;
                ParseAnchors(target, root["anchors"] as JArray, sourceLabel, validation, options);
            }

            if (root["vehicles"] is JObject vehObj)
            {
                recognized = true;
                ParseVehicles(target, vehObj, sourceLabel + ".vehicles", validation, options);
            }
            else if (root["old"] != null || root["parking"] != null)
            {
                recognized = true;
                ParseVehicles(target, root, sourceLabel, validation, options);
            }

            if (root["streets"] is JObject stObj)
            {
                recognized = true;
                ParseStreets(target, stObj, sourceLabel + ".streets", validation, options);
            }
            else if (root["segments"] != null || root["nodes"] != null)
            {
                recognized = true;
                ParseStreets(target, root, sourceLabel, validation, options);
            }

            if (root["rim"] is JObject rimObj)
            {
                recognized = true;
                ParseRim(target, rimObj, sourceLabel + ".rim", validation, options);
            }
            else if (root["sides"] != null || root["ends"] != null || root["corners"] != null)
            {
                recognized = true;
                ParseRim(target, root, sourceLabel, validation, options);
            }

            if (!recognized)
                validation.AddWarning(sourceLabel + ": no recognized zoning sections found.");

            // Cross-collection duplicate lot check when multiple blocks are loaded.
            if (validation.IsValid)
                ValidateCrossFileUniqueness(target, validation);
        }

        public static List<KeyValuePair<string, string>> ExtractNegativeCases(string bundleJson)
        {
            var result = new List<KeyValuePair<string, string>>();
            if (string.IsNullOrWhiteSpace(bundleJson)) return result;
            var root = JObject.Parse(bundleJson);
            var arr = root["negativeCases"] as JArray;
            if (arr == null) return result;
            for (int i = 0; i < arr.Count; i++)
            {
                var item = arr[i] as JObject;
                if (item == null) continue;
                string name = ReadString(item, "name") ?? ("case_" + i);
                JToken payload = item["payload"];
                if (payload != null)
                    result.Add(new KeyValuePair<string, string>(name, payload.ToString()));
            }
            return result;
        }

        private static void ParseLayoutObject(
            SoraZoningPackage target,
            JObject obj,
            string blockId,
            string label,
            SoraZoningValidationResult validation,
            SoraZoningLoadOptions options)
        {
            if (string.IsNullOrWhiteSpace(blockId) || !SoraZoningMath.BlockIdRegex.IsMatch(blockId))
            {
                validation.AddError(label + ": invalid block id '" + blockId + "'. Expected B01..B09.");
                return;
            }
            if (target.Layouts.ContainsKey(blockId))
            {
                validation.AddError(label + ": duplicate layout for block '" + blockId + "'.");
                return;
            }

            var layout = new SoraZoningLayout { BlockId = blockId, SourceId = ReadString(obj, "id") ?? blockId };
            bool activeBlock = options.AllowsBlock(blockId);
            if (obj["sites"] != null)
            {
                if (obj["sites"] is not JArray sites) { validation.AddError(label + ": invalid sites."); return; }
                try { layout.Sites = sites.ToObject<SoraCityFrontages.Site[]>(); }
                catch (Newtonsoft.Json.JsonException e) { validation.AddError(label + ": " + e.Message); return; }
                var ids = new HashSet<string>(target.Layouts.Values.Where(l => l.Sites != null)
                    .SelectMany(l => l.Sites).Select(s => s.id));
                foreach (var site in layout.Sites)
                {
                    if (site == null || string.IsNullOrEmpty(site.id) || !SoraZoningMath.SafeIdRegex.IsMatch(site.id) ||
                        !ids.Add(site.id) || site.models == null || site.boxes == null ||
                        site.models.Any(m => m == null || string.IsNullOrEmpty(m.id) ||
                            !float.IsFinite(m.x + m.y + m.z + m.yaw)) ||
                        site.boxes.Any(b => b == null || string.IsNullOrWhiteSpace(b.name) ||
                            !float.IsFinite(b.x + b.y + b.z + b.width + b.height + b.depth) ||
                            b.width <= 0 || b.height <= 0 || b.depth <= 0 ||
                            !string.IsNullOrEmpty(b.finish) && !SoraZoningMath.SafeIdRegex.IsMatch(b.finish)))
                    {
                        validation.AddError(label + ": invalid or duplicate frontage site.");
                        return;
                    }
                }
            }

            // Lots
            var seenLots = new HashSet<string>(StringComparer.Ordinal);
            JArray lots = obj["lots"] as JArray;
            if (obj["lots"] != null && lots == null)
                validation.AddError(label + ": lots must be an array.");
            if (lots != null)
            {
                for (int i = 0; i < lots.Count; i++)
                {
                    var lo = lots[i] as JObject;
                    string pl = label + ".lots[" + i + "]";
                    if (lo == null) { validation.AddError(pl + ": expected object."); continue; }
                    string id = ReadString(lo, "id");
                    if (string.IsNullOrWhiteSpace(id) || (options.EnforceStrictCanonicalIds && !SoraZoningMath.LotIdRegex.IsMatch(id)))
                    {
                        validation.AddError(pl + ": invalid lot id '" + id + "'.");
                        continue;
                    }
                    if (!seenLots.Add(id))
                    {
                        validation.AddError(pl + ": duplicate lot id '" + id + "'.");
                        continue;
                    }
                    string inferredBlock = SoraZoningMath.InferBlockForLotId(id);
                    if (inferredBlock != null && inferredBlock != blockId)
                        validation.AddError(pl + ": lot '" + id + "' belongs to block " + inferredBlock + ", not " + blockId + ".");

                    float x, z, dx, dz, doorX, doorZ;
                    if (!TryReadFinite(lo, "x", out x) || !TryReadFinite(lo, "z", out z) ||
                        !TryReadPositiveFinite(lo, "dx", out dx) || !TryReadPositiveFinite(lo, "dz", out dz))
                    {
                        validation.AddError(pl + " (" + id + "): x/z must be finite and dx/dz > 0.");
                        continue;
                    }
                    string face = ReadString(lo, "face");
                    float unusedYaw;
                    if (!SoraZoningMath.TryFaceToYaw(face, out unusedYaw))
                    {
                        validation.AddError(pl + " (" + id + "): face must be N, E, S or W.");
                        continue;
                    }
                    if (!TryReadVec2(lo, "door", out doorX, out doorZ))
                    {
                        validation.AddError(pl + " (" + id + "): door must be [x,z] finite numbers.");
                        continue;
                    }
                    string model = ReadString(lo, "model");
                    if (string.IsNullOrWhiteSpace(model))
                    {
                        validation.AddError(pl + " (" + id + "): missing model.");
                        continue;
                    }
                    if (id == "NE-01" && (Math.Abs(x) > 0.05f || Math.Abs(z) > 0.05f))
                    {
                        validation.AddError(pl + ": NE-01 (SORA MART) must remain anchored at (0,0).");
                        continue;
                    }
                    float sx = 0, sy = 0, sz = 0;
                    string front = ReadString(lo, "front");
                    if (lo["scale"] != null && (!TryReadVec3(lo, "scale", out sx, out sy, out sz) ||
                        sx <= 0 || sy <= 0 || sz <= 0) || front != null && !SoraZoningMath.TryLocalFrontToYaw(front, out _))
                    {
                        validation.AddError(pl + ": invalid lot placement.");
                        continue;
                    }
                    layout.Lots.Add(new SoraZoningLot
                    {
                        Id = id, X = x, Z = z, Dx = dx, Dz = dz,
                        Face = face, DoorX = doorX, DoorZ = doorZ,
                        Origin = ReadOrigin(lo, pl, validation), Model = model, BlockId = blockId, Front = front, ScaleX = sx, ScaleY = sy, ScaleZ = sz
                    });
                }
            }

            // Lanes
            var seenLanes = new HashSet<string>(StringComparer.Ordinal);
            JArray lanes = obj["lanes"] as JArray;
            if (obj["lanes"] != null && lanes == null)
                validation.AddError(label + ": lanes must be an array.");
            if (lanes != null)
            {
                for (int i = 0; i < lanes.Count; i++)
                {
                    var ln = lanes[i] as JObject;
                    string pl = label + ".lanes[" + i + "]";
                    if (ln == null) { validation.AddError(pl + ": expected object."); continue; }
                    string id = ReadString(ln, "id");
                    if (string.IsNullOrWhiteSpace(id) || !SoraZoningMath.LaneIdRegex.IsMatch(id))
                    {
                        validation.AddError(pl + ": invalid lane id '" + id + "'.");
                        continue;
                    }
                    if (!seenLanes.Add(id))
                    {
                        validation.AddError(pl + ": duplicate lane id '" + id + "'.");
                        continue;
                    }
                    string lnBlock = SoraZoningMath.InferBlockForLaneId(id);
                    if (lnBlock != null && lnBlock != blockId)
                        validation.AddError(pl + ": lane '" + id + "' does not match block " + blockId + ".");

                    float width;
                    if (!TryReadPositiveFinite(ln, "width", out width))
                    {
                        validation.AddError(pl + " (" + id + "): width must be > 0.");
                        continue;
                    }
                    JArray pts = ln["points"] as JArray;
                    if (pts == null || pts.Count < 2)
                    {
                        validation.AddError(pl + " (" + id + "): points must have at least 2 coordinates.");
                        continue;
                    }
                    var lane = new SoraZoningLane { Id = id, Width = width, BlockId = blockId };
                    bool ptsOk = true;
                    for (int p = 0; p < pts.Count; p++)
                    {
                        float px, pz;
                        if (!TryReadPair(pts[p], out px, out pz))
                        {
                            validation.AddError(pl + " (" + id + "): invalid point at index " + p + ".");
                            ptsOk = false;
                            break;
                        }
                        lane.Points.Add(new SoraZoningPoint2(px, pz));
                    }
                    if (ptsOk) layout.Lanes.Add(lane);
                }
            }

            // Props (P001..P050)
            var seenProps = new HashSet<string>(StringComparer.Ordinal);
            JArray props = obj["props"] as JArray;
            if (obj["props"] != null && props == null)
                validation.AddError(label + ": props must be an array.");
            if (props != null)
            {
                for (int i = 0; i < props.Count; i++)
                {
                    var pr = props[i] as JObject;
                    string pl = label + ".props[" + i + "]";
                    if (pr == null) { validation.AddError(pl + ": expected object."); continue; }
                    string id = ReadString(pr, "id");
                    if (string.IsNullOrWhiteSpace(id) || !SoraZoningMath.PropIdRegex.IsMatch(id))
                    {
                        validation.AddError(pl + ": invalid prop id '" + id + "'. Expected P001..P050.");
                        continue;
                    }
                    if (!seenProps.Add(id))
                    {
                        validation.AddError(pl + ": duplicate prop id '" + id + "'.");
                        continue;
                    }
                    string action = ReadString(pr, "action");
                    if (action != "keep" && action != "move" && action != "remove")
                    {
                        validation.AddError(pl + " (" + id + "): action must be keep, move or remove.");
                        continue;
                    }
                    float x, z, yaw, dx, dz, y = 0f;
                    if (!TryReadFinite(pr, "x", out x) || !TryReadFinite(pr, "z", out z) ||
                        !TryReadFinite(pr, "yaw", out yaw) ||
                        !TryReadPositiveFinite(pr, "dx", out dx) || !TryReadPositiveFinite(pr, "dz", out dz))
                    {
                        validation.AddError(pl + " (" + id + "): x/z/yaw must be finite and dx/dz > 0.");
                        continue;
                    }
                    if (pr["y"] != null && !TryReadFinite(pr, "y", out y))
                    {
                        validation.AddError(pl + " (" + id + "): y must be finite.");
                        continue;
                    }
                    if (activeBlock && action != "remove" && SoraZoningMath.IsInMartNoBuildZone(x, z, dx, dz))
                    {
                        validation.AddError(pl + " (" + id + "): encroaches SORA MART protected strip X[-7.2,7.2] Z[-8,-5].");
                        continue;
                    }
                    layout.Props.Add(new SoraZoningProp
                    {
                        Id = id, Action = action, X = x, Y = y, Z = z,
                        Yaw = yaw, Dx = dx, Dz = dz, Model = ReadString(pr, "model"), BlockId = blockId
                    });
                }
            }

            // Extra props (must NOT reuse P001..P050)
            var seenExtra = new HashSet<string>(StringComparer.Ordinal);
            JArray extraProps = obj["extraProps"] as JArray;
            if (obj["extraProps"] != null && extraProps == null)
                validation.AddError(label + ": extraProps must be an array.");
            if (extraProps != null)
            {
                for (int i = 0; i < extraProps.Count; i++)
                {
                    var ep = extraProps[i] as JObject;
                    string pl = label + ".extraProps[" + i + "]";
                    if (ep == null) { validation.AddError(pl + ": expected object."); continue; }
                    string id = ReadString(ep, "id");
                    if (string.IsNullOrWhiteSpace(id) || !SoraZoningMath.SafeIdRegex.IsMatch(id))
                    {
                        validation.AddError(pl + ": invalid extraProp id '" + id + "'.");
                        continue;
                    }
                    if (SoraZoningMath.PropIdRegex.IsMatch(id))
                    {
                        validation.AddError(pl + ": extraProp id '" + id + "' collides with reserved P001..P050 range.");
                        continue;
                    }
                    if (!seenExtra.Add(id))
                    {
                        validation.AddError(pl + ": duplicate extraProp id '" + id + "'.");
                        continue;
                    }
                    float x, z, yaw, dx, dz, y = 0f, dy = 0.8f;
                    if (!TryReadFinite(ep, "x", out x) || !TryReadFinite(ep, "z", out z) ||
                        !TryReadFinite(ep, "yaw", out yaw) ||
                        !TryReadPositiveFinite(ep, "dx", out dx) || !TryReadPositiveFinite(ep, "dz", out dz))
                    {
                        validation.AddError(pl + " (" + id + "): x/z/yaw must be finite and dx/dz > 0.");
                        continue;
                    }
                    if (ep["y"] != null && !TryReadFinite(ep, "y", out y))
                    {
                        validation.AddError(pl + " (" + id + "): y must be finite.");
                        continue;
                    }
                    if (ep["dy"] != null && !TryReadPositiveFinite(ep, "dy", out dy))
                    {
                        validation.AddError(pl + " (" + id + "): dy must be > 0.");
                        continue;
                    }
                    string action = ReadString(ep, "action") ?? "add";
                    if (activeBlock && action != "remove" && SoraZoningMath.IsInMartNoBuildZone(x, z, dx, dz))
                    {
                        validation.AddError(pl + " (" + id + "): encroaches SORA MART protected strip X[-7.2,7.2] Z[-8,-5].");
                        continue;
                    }
                    float scale = 0;
                    if (ep["scale"] != null && !TryReadPositiveFinite(ep, "scale", out scale))
                        validation.AddError(pl + ": invalid scale.");
                    layout.ExtraProps.Add(new SoraZoningExtraProp
                    {
                        Origin = ReadOrigin(ep, pl, validation), Lot = ReadString(ep, "lot"), Scale = scale,
                        Id = id, Action = action, Model = ReadString(ep, "model"),
                        X = x, Y = y, Z = z, Yaw = yaw, Dx = dx, Dy = dy, Dz = dz,
                        Collision = ReadString(ep, "collision") ?? "none", BlockId = blockId
                    });
                }
            }

            // Yards
            var seenYards = new HashSet<string>(StringComparer.Ordinal);
            JArray yards = obj["yards"] as JArray;
            if (obj["yards"] != null && yards == null)
                validation.AddError(label + ": yards must be an array.");
            if (yards != null)
            {
                for (int i = 0; i < yards.Count; i++)
                {
                    var yd = yards[i] as JObject;
                    string pl = label + ".yards[" + i + "]";
                    if (yd == null) { validation.AddError(pl + ": expected object."); continue; }
                    string id = ReadString(yd, "id");
                    if (string.IsNullOrWhiteSpace(id) || !SoraZoningMath.SafeIdRegex.IsMatch(id))
                    {
                        validation.AddError(pl + ": invalid yard id '" + id + "'.");
                        continue;
                    }
                    if (!seenYards.Add(id))
                    {
                        validation.AddError(pl + ": duplicate yard id '" + id + "'.");
                        continue;
                    }
                    float x, z, dx, dz;
                    if (!TryReadFinite(yd, "x", out x) || !TryReadFinite(yd, "z", out z) ||
                        !TryReadPositiveFinite(yd, "dx", out dx) || !TryReadPositiveFinite(yd, "dz", out dz))
                    {
                        validation.AddError(pl + " (" + id + "): x/z must be finite and dx/dz > 0.");
                        continue;
                    }
                    layout.Yards.Add(new SoraZoningYard
                    {
                        Id = id, X = x, Z = z, Dx = dx, Dz = dz,
                        Use = ReadString(yd, "use") ?? string.Empty, BlockId = blockId
                    });
                }
            }

            target.Layouts[blockId] = layout;
        }

        private static void ParseModels(
            SoraZoningPackage target,
            JArray arr,
            string label,
            SoraZoningValidationResult validation,
            SoraZoningLoadOptions options)
        {
            if (arr == null) { validation.AddError(label + ": models must be an array."); return; }
            for (int i = 0; i < arr.Count; i++)
            {
                var m = arr[i] as JObject;
                string pl = label + ".models[" + i + "]";
                if (m == null) { validation.AddError(pl + ": expected object."); continue; }
                string id = ReadString(m, "id");
                if (string.IsNullOrWhiteSpace(id) || (options.EnforceStrictCanonicalIds && !SoraZoningMath.NewLotIdRegex.IsMatch(id)))
                {
                    validation.AddError(pl + ": invalid new-lot model id '" + id + "'. Expected B01/B02/B04/B05-A..D.");
                    continue;
                }
                if (target.Models.ContainsKey(id))
                {
                    validation.AddError(pl + ": duplicate model id '" + id + "'.");
                    continue;
                }
                float sx, sy, sz, doorX, doorY, doorZ, groundY;
                if (!TryReadVec3(m, "size", out sx, out sy, out sz) || sx <= 0f || sy <= 0f || sz <= 0f)
                {
                    validation.AddError(pl + " (" + id + "): size must be [dx,dy,dz] > 0.");
                    continue;
                }
                string front = ReadString(m, "front");
                float unused;
                if (!SoraZoningMath.TryLocalFrontToYaw(front, out unused))
                {
                    validation.AddError(pl + " (" + id + "): front must be +X, -X, +Z or -Z.");
                    continue;
                }
                if (!TryReadFinite(m, "groundY", out groundY))
                {
                    validation.AddError(pl + " (" + id + "): groundY must be finite.");
                    continue;
                }
                if (!TryReadVec3(m, "door", out doorX, out doorY, out doorZ))
                {
                    validation.AddError(pl + " (" + id + "): door must be [x,y,z] finite numbers.");
                    continue;
                }
                string source = ReadString(m, "source");
                if (string.IsNullOrWhiteSpace(source))
                {
                    validation.AddError(pl + " (" + id + "): missing source.");
                    continue;
                }
                if (!ValidateModelSource(source, options))
                {
                    validation.AddError(pl + " (" + id + "): unsafe or disallowed source path '" + source + "'.");
                    continue;
                }

                var spec = new SoraZoningModelSpec
                {
                    Id = id, Source = source,
                    SizeX = sx, SizeY = sy, SizeZ = sz,
                    Front = front, GroundY = groundY,
                    DoorX = doorX, DoorY = doorY, DoorZ = doorZ,
                    Rights = ReadString(m, "rights") ?? "unverified"
                };

                JArray parts = m["parts"] as JArray;
                if (parts != null)
                {
                    for (int p = 0; p < parts.Count; p++)
                    {
                        var po = parts[p] as JObject;
                        if (po == null) continue;
                        string pSrc = ReadString(po, "source");
                        if (!string.IsNullOrEmpty(pSrc) && !ValidateModelSource(pSrc, options))
                        {
                            validation.AddError(pl + ".parts[" + p + "]: unsafe source '" + pSrc + "'.");
                            continue;
                        }
                        var part = new SoraZoningModelPart
                        {
                            Name = ReadString(po, "name") ?? ("Part_" + p),
                            Source = pSrc,
                            Material = ReadString(po, "material")
                        };
                        if (po["pos"] != null) TryReadVec3(po, "pos", out part.LocalX, out part.LocalY, out part.LocalZ);
                        else
                        {
                            TryReadFinite(po, "x", out part.LocalX);
                            TryReadFinite(po, "y", out part.LocalY);
                            TryReadFinite(po, "z", out part.LocalZ);
                        }
                        if (po["rot"] != null) TryReadVec3(po, "rot", out part.RotX, out part.RotY, out part.RotZ);
                        else TryReadFinite(po, "yaw", out part.RotY);
                        if (po["scale"] != null) TryReadVec3(po, "scale", out part.ScaleX, out part.ScaleY, out part.ScaleZ);
                        if (!SoraZoningMath.IsFinite(part.LocalX + part.LocalY + part.LocalZ + part.RotX + part.RotY + part.RotZ + part.ScaleX + part.ScaleY + part.ScaleZ) ||
                            part.ScaleX <= 0f || part.ScaleY <= 0f || part.ScaleZ <= 0f)
                        {
                            validation.AddError(pl + ".parts[" + p + "]: invalid transform/scale.");
                            continue;
                        }
                        spec.Parts.Add(part);
                    }
                }

                target.Models[id] = spec;
            }
        }

        private static bool ValidateModelSource(string source, SoraZoningLoadOptions options)
        {
            if (string.IsNullOrWhiteSpace(source)) return false;
            if (source.IndexOf('\0') >= 0) return false;
            string s = source.Replace('\\', '/');
            if (s.Contains("..")) return false;
            if (s.StartsWith("/", StringComparison.Ordinal) || s.StartsWith("~", StringComparison.Ordinal) ||
                s.Contains(":") || Path.IsPathRooted(source))
                return false;

            if (!string.IsNullOrEmpty(options.AllowedAssetRoot) && s.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
            {
                string ignored;
                return SoraZoningMath.TryResolveSafeRelativePath(options.AllowedAssetRoot, source, out ignored);
            }
            return true;
        }

        private static void ParseAnchors(
            SoraZoningPackage target,
            JArray arr,
            string label,
            SoraZoningValidationResult validation,
            SoraZoningLoadOptions options)
        {
            if (arr == null) { validation.AddError(label + ": anchors must be an array."); return; }
            for (int i = 0; i < arr.Count; i++)
            {
                var a = arr[i] as JObject;
                string pl = label + ".anchors[" + i + "]";
                if (a == null) { validation.AddError(pl + ": expected object."); continue; }
                string id = ReadString(a, "id");
                if (string.IsNullOrWhiteSpace(id) || (options.EnforceStrictCanonicalIds && !SoraZoningMath.LotIdRegex.IsMatch(id)))
                {
                    validation.AddError(pl + ": invalid anchor lot id '" + id + "'.");
                    continue;
                }
                if (target.Anchors.ContainsKey(id))
                {
                    validation.AddError(pl + ": duplicate anchor id '" + id + "'.");
                    continue;
                }
                string model = ReadString(a, "model");
                float baseY, yawFix, doorX, doorY, doorZ;
                if (string.IsNullOrWhiteSpace(model) || !TryReadFinite(a, "baseY", out baseY) || !TryReadFinite(a, "yawFix", out yawFix))
                {
                    validation.AddError(pl + " (" + id + "): model, baseY and yawFix are required finite fields.");
                    continue;
                }
                string front = ReadString(a, "front");
                float unused;
                if (!SoraZoningMath.TryLocalFrontToYaw(front, out unused))
                {
                    validation.AddError(pl + " (" + id + "): front must be +X, -X, +Z or -Z.");
                    continue;
                }
                if (!TryReadVec3(a, "door", out doorX, out doorY, out doorZ))
                {
                    validation.AddError(pl + " (" + id + "): door must be [x,y,z] finite numbers.");
                    continue;
                }
                string decision = ReadString(a, "decision");
                if (decision != "keep" && decision != "adjust")
                {
                    validation.AddError(pl + " (" + id + "): decision must be keep or adjust.");
                    continue;
                }

                var anchor = new SoraZoningAnchor
                {
                    Id = id, Model = model, BaseY = baseY,
                    DoorX = doorX, DoorY = doorY, DoorZ = doorZ,
                    Front = front, YawFix = yawFix, Decision = decision,
                    Evidence = ReadString(a, "evidence") ?? string.Empty
                };

                JArray boxes = a["boxes"] as JArray;
                if (boxes != null)
                {
                    for (int b = 0; b < boxes.Count; b++)
                    {
                        var bo = boxes[b] as JObject;
                        if (bo == null) { validation.AddError(pl + ".boxes[" + b + "]: expected object."); continue; }
                        float cx, cy, cz, sx, sy, sz;
                        if (!TryReadVec3(bo, "center", out cx, out cy, out cz) ||
                            !TryReadVec3(bo, "size", out sx, out sy, out sz) ||
                            sx <= 0f || sy <= 0f || sz <= 0f)
                        {
                            validation.AddError(pl + ".boxes[" + b + "]: center must be finite and size > 0.");
                            continue;
                        }
                        bool cover = bo["cover"] != null && bo["cover"].Type == JTokenType.Boolean && bo["cover"].Value<bool>();
                        anchor.Boxes.Add(new SoraZoningAnchorBox
                        {
                            Name = ReadString(bo, "name") ?? ("Box_" + b),
                            CenterX = cx, CenterY = cy, CenterZ = cz,
                            SizeX = sx, SizeY = sy, SizeZ = sz,
                            Cover = cover,
                            Finish = ReadString(bo, "finish")
                        });
                    }
                }

                target.Anchors[id] = anchor;
            }
        }

        private static void ParseVehicles(
            SoraZoningPackage target,
            JObject obj,
            string label,
            SoraZoningValidationResult validation,
            SoraZoningLoadOptions options)
        {
            if (target.Vehicles != null)
            {
                validation.AddError(label + ": duplicate vehicles section.");
                return;
            }
            var vehicles = new SoraZoningVehicles();
            var seenOld = new HashSet<string>(StringComparer.Ordinal);
            JArray oldArr = obj["old"] as JArray;
            if (obj["old"] != null && oldArr == null)
                validation.AddError(label + ": old must be an array.");
            if (oldArr != null)
            {
                for (int i = 0; i < oldArr.Count; i++)
                {
                    var vo = oldArr[i] as JObject;
                    string pl = label + ".old[" + i + "]";
                    if (vo == null) { validation.AddError(pl + ": expected object."); continue; }
                    string id = ReadString(vo, "id");
                    if (string.IsNullOrWhiteSpace(id) || (options.EnforceStrictCanonicalIds && !SoraZoningMath.OldVehicleIdRegex.IsMatch(id)))
                    {
                        validation.AddError(pl + ": invalid old vehicle id '" + id + "'.");
                        continue;
                    }
                    if (!seenOld.Add(id))
                    {
                        validation.AddError(pl + ": duplicate old vehicle id '" + id + "'.");
                        continue;
                    }
                    string action = ReadString(vo, "action");
                    if (action != "remove" && action != "move" && action != "optionalVan")
                    {
                        validation.AddError(pl + " (" + id + "): action must be remove, move or optionalVan.");
                        continue;
                    }
                    var entry = new SoraZoningOldVehicle
                    {
                        Id = id,
                        Model = ReadString(vo, "model") ?? string.Empty,
                        Action = action
                    };
                    if (vo["parts"] is JArray pArr)
                    {
                        for (int p = 0; p < pArr.Count; p++)
                        {
                            string partName = pArr[p].Type == JTokenType.String ? pArr[p].Value<string>() : null;
                            if (!string.IsNullOrEmpty(partName)) entry.Parts.Add(partName);
                        }
                    }
                    vehicles.Old.Add(entry);
                }
            }

            var seenPark = new HashSet<string>(StringComparer.Ordinal);
            JArray parkArr = obj["parking"] as JArray;
            if (obj["parking"] != null && parkArr == null)
                validation.AddError(label + ": parking must be an array.");
            if (parkArr != null)
            {
                for (int i = 0; i < parkArr.Count; i++)
                {
                    var po = parkArr[i] as JObject;
                    string pl = label + ".parking[" + i + "]";
                    if (po == null) { validation.AddError(pl + ": expected object."); continue; }
                    string id = ReadString(po, "id");
                    if (string.IsNullOrWhiteSpace(id) || !SoraZoningMath.SafeIdRegex.IsMatch(id))
                    {
                        validation.AddError(pl + ": invalid parking id '" + id + "'.");
                        continue;
                    }
                    if (seenOld.Contains(id) || SoraZoningMath.OldVehicleIdRegex.IsMatch(id))
                    {
                        validation.AddError(pl + ": parking id '" + id + "' must be distinct from old vehicle IDs.");
                        continue;
                    }
                    if (!seenPark.Add(id))
                    {
                        validation.AddError(pl + ": duplicate parking id '" + id + "'.");
                        continue;
                    }
                    float x, z, yaw, dx, dz, y = 0f, dy = 1.85f;
                    if (!TryReadFinite(po, "x", out x) || !TryReadFinite(po, "z", out z) ||
                        !TryReadFinite(po, "yaw", out yaw) ||
                        !TryReadPositiveFinite(po, "dx", out dx) || !TryReadPositiveFinite(po, "dz", out dz))
                    {
                        validation.AddError(pl + " (" + id + "): x/z/yaw must be finite and dx/dz > 0.");
                        continue;
                    }
                    if (po["y"] != null && !TryReadFinite(po, "y", out y))
                    {
                        validation.AddError(pl + " (" + id + "): y must be finite.");
                        continue;
                    }
                    if (po["dy"] != null && !TryReadPositiveFinite(po, "dy", out dy))
                    {
                        validation.AddError(pl + " (" + id + "): dy must be > 0.");
                        continue;
                    }
                    vehicles.Parking.Add(new SoraZoningParkingSpot
                    {
                        Id = id, Model = ReadString(po, "model") ?? "Car",
                        X = x, Y = y, Z = z, Yaw = yaw, Dx = dx, Dy = dy, Dz = dz
                    });
                }
            }

            target.Vehicles = vehicles;
        }

        private static void ParseStreets(
            SoraZoningPackage target,
            JObject obj,
            string label,
            SoraZoningValidationResult validation,
            SoraZoningLoadOptions options)
        {
            if (target.Streets != null)
            {
                validation.AddError(label + ": duplicate streets section.");
                return;
            }
            var streets = new SoraZoningStreets();
            var seenItems = new HashSet<string>(StringComparer.Ordinal);
            var seenSegs = new HashSet<string>(StringComparer.Ordinal);
            if (obj["segments"] is JArray segArr)
            {
                for (int i = 0; i < segArr.Count; i++)
                {
                    var so = segArr[i] as JObject;
                    string pl = label + ".segments[" + i + "]";
                    if (so == null) { validation.AddError(pl + ": expected object."); continue; }
                    string id = ReadString(so, "id");
                    if (string.IsNullOrWhiteSpace(id) || (options.EnforceStrictCanonicalIds && !SoraZoningMath.StreetSegmentIdRegex.IsMatch(id)))
                    {
                        validation.AddError(pl + ": invalid street segment id '" + id + "'.");
                        continue;
                    }
                    if (!seenSegs.Add(id))
                    {
                        validation.AddError(pl + ": duplicate street segment id '" + id + "'.");
                        continue;
                    }
                    float width, wl, wr;
                    if (!TryReadPositiveFinite(so, "width", out width) ||
                        !TryReadFinite(so, "walkLeft", out wl) || wl < 0f ||
                        !TryReadFinite(so, "walkRight", out wr) || wr < 0f)
                    {
                        validation.AddError(pl + " (" + id + "): width > 0 and walkLeft/walkRight >= 0 required.");
                        continue;
                    }
                    var seg = new SoraZoningStreetSegment { Id = id, Width = width, WalkLeft = wl, WalkRight = wr };
                    ParsePlacedItems(so["items"] as JArray, seg.Items, seenItems, pl, validation, options);
                    streets.Segments.Add(seg);
                }
            }

            var seenNodes = new HashSet<string>(StringComparer.Ordinal);
            if (obj["nodes"] is JArray nodeArr)
            {
                for (int i = 0; i < nodeArr.Count; i++)
                {
                    var no = nodeArr[i] as JObject;
                    string pl = label + ".nodes[" + i + "]";
                    if (no == null) { validation.AddError(pl + ": expected object."); continue; }
                    string id = ReadString(no, "id");
                    if (string.IsNullOrWhiteSpace(id) || (options.EnforceStrictCanonicalIds && !SoraZoningMath.StreetNodeIdRegex.IsMatch(id)))
                    {
                        validation.AddError(pl + ": invalid street node id '" + id + "'.");
                        continue;
                    }
                    if (!seenNodes.Add(id))
                    {
                        validation.AddError(pl + ": duplicate street node id '" + id + "'.");
                        continue;
                    }
                    float x, z;
                    if (!TryReadFinite(no, "x", out x) || !TryReadFinite(no, "z", out z))
                    {
                        validation.AddError(pl + " (" + id + "): x/z must be finite.");
                        continue;
                    }
                    var node = new SoraZoningStreetNode { Id = id, X = x, Z = z };
                    ParsePlacedItems(no["items"] as JArray, node.Items, seenItems, pl, validation, options);
                    streets.Nodes.Add(node);
                }
            }

            target.Streets = streets;
        }

        private static void ParseRim(
            SoraZoningPackage target,
            JObject obj,
            string label,
            SoraZoningValidationResult validation,
            SoraZoningLoadOptions options)
        {
            if (target.Rim != null)
            {
                validation.AddError(label + ": duplicate rim section.");
                return;
            }
            var rim = new SoraZoningRim();
            var seenItems = new HashSet<string>(StringComparer.Ordinal);
            ParseRimGroup(obj["sides"] as JArray, rim.Sides, seenItems, label + ".sides",
                id => !options.EnforceStrictCanonicalIds || SoraZoningMath.RimSideIds.Contains(id), validation, options);
            ParseRimGroup(obj["ends"] as JArray, rim.Ends, seenItems, label + ".ends",
                id => !options.EnforceStrictCanonicalIds || SoraZoningMath.RoadEndIdRegex.IsMatch(id), validation, options);
            ParseRimGroup(obj["corners"] as JArray, rim.Corners, seenItems, label + ".corners",
                id => !options.EnforceStrictCanonicalIds || SoraZoningMath.RimCornerIdRegex.IsMatch(id), validation, options);

            // Warn if any solid rim item overlaps one of the 4 reserved parking pockets.
            var all = rim.Sides.Concat(rim.Ends).Concat(rim.Corners);
            foreach (var group in all)
            {
                foreach (var item in group.Items)
                {
                    if (item.Collision == "none" || item.Collision == "cover") continue;
                    foreach (var pocket in SoraZoningMath.ReservedRimParkingPockets)
                    {
                        if (SoraZoningMath.BoxesOverlapXZ(item.X, item.Z, item.Dx, item.Dz, pocket.X, pocket.Z, pocket.Dx, pocket.Dz))
                            validation.AddWarning(label + ": item '" + item.Id + "' overlaps reserved rim parking pocket " + pocket.Id + ".");
                    }
                }
            }

            target.Rim = rim;
        }

        private static void ParseRimGroup(
            JArray arr,
            List<SoraZoningRimGroup> dest,
            HashSet<string> seenItems,
            string label,
            Func<string, bool> validId,
            SoraZoningValidationResult validation,
            SoraZoningLoadOptions options)
        {
            if (arr == null) return;
            var seenGroups = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < arr.Count; i++)
            {
                var go = arr[i] as JObject;
                string pl = label + "[" + i + "]";
                if (go == null) { validation.AddError(pl + ": expected object."); continue; }
                string id = ReadString(go, "id");
                if (string.IsNullOrWhiteSpace(id) || !validId(id))
                {
                    validation.AddError(pl + ": invalid rim group id '" + id + "'.");
                    continue;
                }
                if (!seenGroups.Add(id))
                {
                    validation.AddError(pl + ": duplicate rim group id '" + id + "'.");
                    continue;
                }
                var group = new SoraZoningRimGroup { Id = id };
                ParsePlacedItems(go["items"] as JArray, group.Items, seenItems, pl, validation, options);
                ParsePlacedItems(go["marks"] as JArray, group.Marks, seenItems, pl, validation, options);
                dest.Add(group);
            }
        }

        private static void ParsePlacedItems(
            JArray arr,
            List<SoraZoningPlacedItem> dest,
            HashSet<string> seenItems,
            string label,
            SoraZoningValidationResult validation,
            SoraZoningLoadOptions options)
        {
            if (arr == null) return;
            for (int i = 0; i < arr.Count; i++)
            {
                var io = arr[i] as JObject;
                string pl = label + ".items[" + i + "]";
                if (io == null) { validation.AddError(pl + ": expected object."); continue; }
                string id = ReadString(io, "id");
                if (string.IsNullOrWhiteSpace(id) || !SoraZoningMath.SafeIdRegex.IsMatch(id))
                {
                    validation.AddError(pl + ": invalid item id '" + id + "'.");
                    continue;
                }
                if (!seenItems.Add(id))
                {
                    validation.AddError(pl + ": duplicate item id '" + id + "'.");
                    continue;
                }
                float x, y, z, yaw, dx, dz, dy = 0.25f;
                if (!TryReadFinite(io, "x", out x) || !TryReadFinite(io, "y", out y) ||
                    !TryReadFinite(io, "z", out z) || !TryReadFinite(io, "yaw", out yaw) ||
                    !TryReadPositiveFinite(io, "dx", out dx) || !TryReadPositiveFinite(io, "dz", out dz))
                {
                    validation.AddError(pl + " (" + id + "): x/y/z/yaw must be finite and dx/dz > 0.");
                    continue;
                }
                if (io["dy"] != null && !TryReadPositiveFinite(io, "dy", out dy))
                {
                    validation.AddError(pl + " (" + id + "): dy must be > 0.");
                    continue;
                }
                string source = ReadString(io, "source");
                if (!string.IsNullOrEmpty(source) && !ValidateModelSource(source, options))
                {
                    validation.AddError(pl + " (" + id + "): unsafe source '" + source + "'.");
                    continue;
                }
                string collision = ReadCollision(io["collision"]);
                float rise = 0;
                if (io["rise"] != null && (!TryReadFinite(io, "rise", out rise) || Math.Abs(rise) > dx))
                    validation.AddError(pl + ": invalid ramp rise.");
                bool walkingSurface = ReadString(io, "collisionRole") == "ground" &&
                    (ReadString(io, "type") is "sidewalk" or "ramp") && y <= .096f &&
                    z + dz / 2 <= -7.585f + .0001f && id.StartsWith("H2-2_", StringComparison.Ordinal);
                if (!walkingSurface && collision != "none" && collision != "cover" && SoraZoningMath.IsInMartNoBuildZone(x, z, dx, dz))
                {
                    validation.AddError(pl + " (" + id + "): solid item encroaches SORA MART protected strip.");
                    continue;
                }
                float scale = 1, sag = 0;
                float ax = 0, ay = 0, az = 0, bx = 0, by = 0, bz = 0;
                if (io["scale"] != null && !TryReadPositiveFinite(io, "scale", out scale))
                    validation.AddError(pl + ": invalid scale.");
                if (io["sag"] != null && (!TryReadPositiveFinite(io, "sag", out sag) ||
                    !TryReadVec3(io, "a", out ax, out ay, out az) || !TryReadVec3(io, "b", out bx, out by, out bz)))
                    validation.AddError(pl + ": invalid cable.");
                dest.Add(new SoraZoningPlacedItem
                {
                    Id = id,
                    Side = ReadString(io, "side"), Scale = scale, Sag = sag, A = new(ax, ay, az), B = new(bx, by, bz),
                    Type = ReadString(io, "type") ?? "prop", Rise = rise, Origin = ReadOrigin(io, pl, validation),
                    X = x, Y = y, Z = z, Yaw = yaw, Dx = dx, Dy = dy, Dz = dz,
                    Source = source,
                    Material = ReadString(io, "material"),
                    Collision = collision
                });
            }
        }

        private static void ValidateCrossFileUniqueness(SoraZoningPackage target, SoraZoningValidationResult validation)
        {
            var lotIds = new HashSet<string>(StringComparer.Ordinal);
            var laneIds = new HashSet<string>(StringComparer.Ordinal);
            var propIds = new HashSet<string>(StringComparer.Ordinal);
            var extraIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in target.Layouts)
            {
                var l = kv.Value;
                foreach (var lot in l.Lots)
                    if (!lotIds.Add(lot.Id)) validation.AddError("Cross-file duplicate lot id: " + lot.Id);
                foreach (var lane in l.Lanes)
                    if (!laneIds.Add(lane.Id)) validation.AddError("Cross-file duplicate lane id: " + lane.Id);
                foreach (var prop in l.Props)
                    if (!propIds.Add(prop.Id)) validation.AddError("Cross-file duplicate prop id: " + prop.Id);
                foreach (var ep in l.ExtraProps)
                    if (!extraIds.Add(ep.Id)) validation.AddError("Cross-file duplicate extraProp id: " + ep.Id);
            }
        }

        static SoraZoningPoint2 ReadOrigin(JObject obj, string label, SoraZoningValidationResult validation)
        {
            if (obj["origin"] == null) return null;
            if (TryReadVec2(obj, "origin", out float x, out float z)) return new SoraZoningPoint2(x, z);
            validation.AddError(label + ": invalid origin.");
            return null;
        }

        private static string ReadString(JObject obj, string key)
        {
            JToken tok = obj[key];
            if (tok == null || tok.Type != JTokenType.String) return null;
            return tok.Value<string>();
        }

        private static string ReadCollision(JToken tok)
        {
            if (tok == null || tok.Type == JTokenType.Null) return "none";
            if (tok.Type == JTokenType.Boolean) return tok.Value<bool>() ? "solid" : "none";
            if (tok.Type == JTokenType.String)
            {
                string s = tok.Value<string>().Trim().ToLowerInvariant();
                if (s == "solid" || s == "true" || s == "box") return "solid";
                if (s == "cover" || s == "raincover" || s == "shelter") return "cover";
                return "none";
            }
            return "none";
        }

        private static bool TryReadInt(JObject obj, string key, out int value)
        {
            value = 0;
            JToken tok = obj[key];
            if (tok == null || tok.Type != JTokenType.Integer) return false;
            value = tok.Value<int>();
            return true;
        }

        private static bool TryReadFinite(JObject obj, string key, out float value)
        {
            value = 0f;
            JToken tok = obj[key];
            if (tok == null) return false;
            return TryParseFiniteToken(tok, out value);
        }

        private static bool TryReadPositiveFinite(JObject obj, string key, out float value)
        {
            return TryReadFinite(obj, key, out value) && value > 0f;
        }

        private static bool TryReadVec2(JObject obj, string key, out float x, out float z)
        {
            x = z = 0f;
            return TryReadPair(obj[key], out x, out z);
        }

        private static bool TryReadPair(JToken tok, out float x, out float z)
        {
            x = z = 0f;
            var arr = tok as JArray;
            if (arr == null || arr.Count != 2) return false;
            return TryParseFiniteToken(arr[0], out x) && TryParseFiniteToken(arr[1], out z);
        }

        private static bool TryReadVec3(JObject obj, string key, out float x, out float y, out float z)
        {
            x = y = z = 0f;
            var arr = obj[key] as JArray;
            if (arr == null || arr.Count != 3) return false;
            return TryParseFiniteToken(arr[0], out x) &&
                   TryParseFiniteToken(arr[1], out y) &&
                   TryParseFiniteToken(arr[2], out z);
        }

        private static bool TryParseFiniteToken(JToken tok, out float value)
        {
            value = 0f;
            if (tok == null) return false;
            if (tok.Type == JTokenType.Integer || tok.Type == JTokenType.Float)
            {
                double d = tok.Value<double>();
                if (double.IsNaN(d) || double.IsInfinity(d)) return false;
                float f = (float)d;
                if (!SoraZoningMath.IsFinite(f)) return false;
                value = f;
                return true;
            }
            if (tok.Type == JTokenType.String)
            {
                float f;
                if (float.TryParse(tok.Value<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out f) &&
                    SoraZoningMath.IsFinite(f))
                {
                    value = f;
                    return true;
                }
            }
            return false;
        }
    }
}

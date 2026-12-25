using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sora.AfterTheRain.Demo.Editor
{
    // Batch-only Play Mode checks. Measure frames separately from video readback and encoding.
    public static class AlleyReview
    {
        static readonly string[] args = Environment.GetCommandLineArgs();
        static string output;
        static SoraDemoCharacter twin;
        static SoraWeather weather;
        static Camera cam;
        static SoraThirdPersonCamera rig;
        static int tick, shot, renders, frame = -1;
        static bool b05, film;
        static SoraCityFrontages additions;
        static readonly bool city = args.Contains("-cityFull");
        static readonly bool survey = args.Contains("-citySurvey");
        static double start, began, previous;
        static readonly List<double> times = new();
        static readonly (string label, float x, float z, float yaw, float pitch, float rain, float wet)[] shots =
        {
            ("east",-12,-12,88,0,0,1), ("store",1,-14,0,1,0,1),
            ("cross",17,-29,0,-4,0,1), ("houses",26,-13,61,2,0,1),
            ("corner",-51,33,105,0,0,1), ("west",7,-11,-89,4,0,1),
            ("storm",-12,-12,88,0,1,1), ("dry",-12,-12,88,0,0,0),
            ("drizzle",0,-14,5,0,.22f,.65f), ("rain",0,-14,0,2,1,1),
            ("shop",0,-4.25f,-10,5,0,1)
        };

        [InitializeOnLoadMethod]
        static void Hook()
        {
            int i = Array.IndexOf(args, "-alleyReview");
            if (!Application.isBatchMode || i < 0) return;
            if (i + 1 == args.Length || !Regex.IsMatch(args[i + 1], @"\A[A-Za-z0-9]+\z") ||
                survey && (city || args.Contains("-cityB05")))
            {
                Debug.LogError("Supply a new alphanumeric capture directory. Run -citySurvey separately from -cityFull/-cityB05.");
                EditorApplication.Exit(1);
                return;
            }
            if (args.Contains("-alleyPortable")) SoraNtrRuntimeDistrict.AllowLocalOverride = false;
            b05 = city || args.Contains("-cityB05");
            int root = Array.IndexOf(args, "-reviewRoot");
            output = Path.Combine(root < 0 ? "Artifacts/ThreeJS" : args[root + 1], args[i + 1]);
            start = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - start > (city ? 1800 : 600)) throw new TimeoutException();
                if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                if (!EditorApplication.isPlaying)
                {
                    if (SessionState.GetBool(nameof(AlleyReview), false)) return;
                    if (Directory.Exists(output)) throw new IOException("Output already exists: " + output);
                    if (city) SoraCitySurfaces.Prepare();
                    Directory.CreateDirectory(output);
                    EditorSceneManager.OpenScene(SoraDevAutomation.DemoScene);
                    SessionState.SetBool(nameof(AlleyReview), true);
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (Time.frameCount == frame) return;
                frame = Time.frameCount;
                if (!twin)
                {
                    var game = SoraDemoCore.Instance;
                    if (!game || !game.ActiveCharacter) return;
                    additions = UnityEngine.Object.FindFirstObjectByType<SoraCityFrontages>();
                    if (additions && !additions.Ready) return;
                    if (b05 && (!additions || !additions.transform.Find("V2-2-E")))
                        throw new InvalidOperationException("Local B05 models failed to load");
                    if (city)
                    {
                        var renderers = additions.transform.Cast<Transform>().Where(t => t.gameObject.activeSelf)
                            .SelectMany(t => t.GetComponentsInChildren<MeshRenderer>(true)).Where(r => r.enabled).ToArray();
                        var materials = renderers.SelectMany(r => r.sharedMaterials).Distinct().ToArray();
                        int off = materials.Count(m => m.name.EndsWith(" OFF") && m.GetColor("emissiveFactor").maxColorComponent == 0);
                        if (additions.ModelCount != 40 || additions.EmissionCount != 25 || off != 12 ||
                            !materials.Any(m => m.name == "MAT-01") || !materials.Any(m => m.name == "MAT-10") ||
                            materials.Any(m => !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader"))
                            throw new InvalidOperationException($"City shaders or vehicle lights failed, OFF={off}");
                        Debug.Log($"SORA catalog {additions.ModelCount} models, {additions.EmissionCount} emission corrections, {off} OFF, {renderers.Length} renderers");
                        File.WriteAllLines(output + "/frontages.tsv", additions.transform.Cast<Transform>().Where(t => t.gameObject.activeSelf)
                            .SelectMany(t => t.Cast<Transform>().Select(m => $"{t.name}\t{m.name}\t{m.position:F3}\t{m.forward:F3}")));
                        File.WriteAllLines(output + "/lots.txt", additions.transform.parent.GetComponentsInChildren<Transform>()
                            .Where(t => t.name.Contains("_Lot_")).Select(t => t.name));
                    }
                    game.SetModelSelectionOpen(false);
                    game.enabled = false;
                    foreach (var character in game.Characters) character.enabled = false;
                    twin = game.ActiveCharacter;
                    weather = UnityEngine.Object.FindFirstObjectByType<SoraWeather>();
                    cam = Camera.main;
                    rig = cam.GetComponent<SoraThirdPersonCamera>();
                    rig.enabled = false;
                    cam.fieldOfView = 64;
                    cam.targetTexture = new RenderTexture(1920, 1080, 24);
                    RenderPipelineManager.endCameraRendering += (_, c) => { if (c == cam) renders++; };
                    Time.captureDeltaTime = 1f / 30;
                    var world = weather.transform.parent;
                    var district = world.Cast<Transform>().First(t => t.name.StartsWith("SORA_CITY_"));
                    if (!district.GetComponentsInChildren<Transform>().Any(t => t.name.Contains("_Lot_")) ||
                        cam.GetComponent<SoraAlleySky>() == null) throw new InvalidOperationException("Alley not mounted");
                    Physics.SyncTransforms();
                    File.WriteAllLines(output + "/colliders.tsv", world.GetComponentsInChildren<Collider>()
                        .Where(c => !survey || c.enabled && !c.isTrigger)
                        .Select(c => $"{c.name}\t{c.bounds.center:F3}\t{c.bounds.size:F3}"));
                    File.WriteAllLines(output + "/interactions.tsv", game.Interactables.Select(t => $"{t.kind}\t{t.transform.position:F3}"));
                }
                if (h2Walk != null)
                {
                    if (!h2Walk.MoveNext()) EditorApplication.Exit(0);
                }
                else if (b05) ReviewB05();
                else if (survey) Survey();
                else if (args.Contains("-alleyProfile") && !film) Walk(true);
                else if (args.Contains("-alleyFilm")) Walk(false);
                else Stills();
            }
            catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }

        static readonly List<(string id, Vector3 at, float yaw, float pitch)> views = new();

        static float originalNearClip;

        static readonly (string label, float x, float z, float yaw, float pitch, float fov)[] frontageViews =
        {
            ("F-V2-2-E", -32.5f, 10.5f, 90, 6, 86),
            ("front", -32.5f, 10.62f, 90, -5, 40),
            ("eye", -29, 11, 90, -5, 64),
            ("approach", -25.5f, 1, 42, -4, 64),
            ("gate", -24.4f, 13.7f, 110, -6, 64),
            ("yard", -12, 6, -52, -8, 64),
            ("third", -26, 10, 88, 4, 64),
            ("storm", -29, 11, 90, -5, 64),
            ("mart", 1, -14, 0, 1, 64),
            ("B04", -32.2f, -34.5f, 90, -6, 43),
            ("B02", 66.1f, 10.35f, -90, -6, 43),
            ("B01", 66.1f, -34.4f, -90, -6, 43),
            ("workshop", -24.6f, -41.8f, 38, -6, 57),
            ("garage", 58.1f, -28.2f, -131, -6, 64),
            ("apartments", -2.6f, 37, 180, -5, 48),
            ("books", 35.2f, 35.8f, 180, -3, 48),
            ("tailor", 36.6f, -58.8f, 0, -5, 48),
            ("tin", -1.4f, -60.5f, 0, -10, 53),
            ("pottery", 15.1f, -30, 90, -4, 48),
            ("corner-shop", 17, -6.4f, 49, -4, 54),
            ("noodles", 20.3f, 6.2f, 118, -7, 58),
            ("lane", -12.68f, 4.86f, 6, -3, 65),
            ("H2-lane", 29.77f, -5.23f, 9, -4, 60),
            ("bus", -11.1f, 81, 0, -5, 46),
            ("H1", -50.5f, -52.8f, 180, -5, 64),
            ("H4", -5.5f, 74, 0, -5, 64),
            ("V1", -69.4f, 10.5f, -90, -4, 64),
            ("V4", 58.1f, 10.5f, 90, -4, 64),
            ("end", -28, 68.5f, 0, -5, 60),
            ("B09", -74, 43, 34, -4, 64),
            ("B03", 44.8f, 29.8f, -20, -4, 64),
            ("kei", -12.6f, -10.1f, -140, 6, 60),
            ("truck", 9.3f, 30.8f, -48, 6, 58),
            ("van", -78.5f, -3.7f, -46, 3, 63),
            ("night-test", -30.5f, 11, 90, -5, 50)
        };

        static void ReviewB05()
        {
            var v = frontageViews[shot / 2];
            bool after = shot % 2 != 0;
            var site = city ? additions.transform : additions.transform.Find("V2-2-E");
            if (tick == 0)
            {
                site.gameObject.SetActive(after);
                Physics.SyncTransforms();
                weather.Surfaces.RefreshGround();
                rig.enabled = false;
                Place(new Vector3(v.x, 0, v.z));
                bool third = v.label == "third", eye = v.label == "eye" || v.label == "storm";
                if (eye || third)
                {
                    rig.enabled = true;
                    rig.SetTarget(twin.transform);
                    rig.SetFirstPerson(eye);
                    rig.SetLook(v.yaw, v.pitch);
                }
                else
                {
                    bool elevation = v.label.StartsWith("F-");
                    var at = new Vector3(v.x, elevation ? 4 : 1.61f, v.z);
                    cam.nearClipPlane = elevation ? 4.5f : .045f;
                    cam.transform.SetPositionAndRotation(at, Quaternion.Euler(v.pitch, v.yaw, 0));
                    Place(new Vector3(v.x, 0, v.z) - cam.transform.forward * 1.6f);
                }
                cam.fieldOfView = v.fov;
                weather.AfterRain();
                if (v.label == "storm")
                    weather.Restore(new SoraWeatherState { kind = SoraWeatherKind.HeavyRain, rain = 1,
                        wetness = 1, puddles = .9f, automaticCycle = false });
            }
            if (++tick < 54) return;
            string label = v.label + (after ? "-after" : "-before");
            var ev = cam.GetComponent<Volume>().profile.components.OfType<UnityEngine.Rendering.Universal.ColorAdjustments>().First();
            ev.postExposure.value = .45f;
            if (v.label == "night-test")
            {
                // Editor-only exposure test. The game has no clock or independent night preset.
                var sun = weather.transform.parent.GetComponentsInChildren<Light>().First(l => l.name == "City night fill");
                var sky = RenderSettings.skybox;
                var intensity = sun.intensity;
                var ambient = RenderSettings.ambientSkyColor;
                float oldStorm = sky.GetFloat("_Storm");
                sky.SetFloat("_Storm", 1);
                RenderSettings.ambientSkyColor = new Color(.09f,.14f,.25f);
                sun.intensity = .06f;
                ev.postExposure.value = -.55f;
                SoraWeatherReview.Capture(label, 1920, 1080, output);
                sky.SetFloat("_Storm", oldStorm);
                RenderSettings.ambientSkyColor = ambient;
                sun.intensity = intensity;
            }
            else SoraWeatherReview.Capture(label, 1920, 1080, output);
            Debug.Log($"SORA B05 {label} position={cam.transform.position:F3} angles={cam.transform.eulerAngles:F2} FOV={cam.fieldOfView} draws={UnityStats.drawCalls} tris={UnityStats.triangles}");
            tick = 0;
            if (++shot < (city ? frontageViews.Length : 9) * 2) return;
            var cc = twin.GetComponent<CharacterController>();
            foreach (float z in new[] { 4.2f, 5f })
            {
                Place(new Vector3(-23, .02f, z));
                for (int i = 0; i < 110; i++) cc.Move(new Vector3(.1f, -.03f, 0));
                if (cc.transform.position.x < -12.2f) throw new InvalidOperationException("B05 passage obstructed");
            }
            if (!weather.IsSheltered(new Vector3(-19.75f, 1, 13.4f)) || weather.IsSheltered(new Vector3(-19, 1, 4.5f)))
                throw new InvalidOperationException("B05 rain cover mismatch");
            if (city)
            {
                Place(new Vector3(31.9f, .02f, -6));
                for (int i = 0; i < 125; i++) cc.Move(new Vector3(0, -.03f, .1f));
                if (cc.transform.position.z < 6.2f) throw new InvalidOperationException("B02 entrance from H2 obstructed");
                Place(new Vector3(0, .02f, -9));
                for (int i = 0; i < 55; i++) cc.Move(new Vector3(0, -.03f, .1f));
                if (cc.transform.position.z < -4) throw new InvalidOperationException("Store entrance obstructed");
                Debug.Log("SORA city H2 and MART passages passed");
            }
            Debug.Log("SORA B05 passage and rain cover passed");
            b05 = false;
            shot = 0;
            if (!args.Contains("-alleyProfile") && !args.Contains("-alleyFilm")) EditorApplication.Exit(0);
        }

        static bool Drawn(MeshRenderer r) =>
            r.enabled && !r.forceRenderingOff && r.shadowCastingMode != ShadowCastingMode.ShadowsOnly;

        static Bounds MeshBounds(IEnumerable<MeshRenderer> parts)
        {
            Bounds? result = null;
            foreach (var r in parts)
            {
                var box = r.bounds;
                // A mounted GLB can be distance-culled. Its cached world bounds can be stale.
                if (!r.gameObject.activeInHierarchy)
                {
                    var local = r.localBounds;
                    box = new Bounds(r.transform.TransformPoint(local.center), Vector3.zero);
                    for (int i = 0; i < 8; i++)
                        box.Encapsulate(r.transform.TransformPoint(new Vector3(
                            (i & 1) == 0 ? local.min.x : local.max.x,
                            (i & 2) == 0 ? local.min.y : local.max.y,
                            (i & 4) == 0 ? local.min.z : local.max.z)));
                }
                var all = result ?? box;
                all.Encapsulate(box);
                result = all;
            }
            return result ?? throw new InvalidDataException("No mesh bounds");
        }

        static void SurveyScene(Transform city)
        {
            using var file = File.CreateText(output + "/scene.tsv");
            file.WriteLine("kind\tid\tmodel\tsite\tposition\tforward\tcenter\tsize");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Write(string kind, string id, string model, string site, Transform t, Vector3 forward, Bounds box)
            {
                file.WriteLine($"{kind}\t{id}\t{model}\t{site}\t{t.position:F3}\t{forward:F3}\t{box.center:F3}\t{box.size:F3}");
            }

            void Building(Transform t, string kind, string id, string model, string site)
            {
                if (!Regex.IsMatch(id, @"\A[A-Za-z0-9_-]+\z") || !ids.Add(id))
                    throw new InvalidDataException("Invalid or duplicate lot ID: " + id);
                var parts = t.GetComponentsInChildren<MeshRenderer>(kind == "glbCulled").Where(Drawn).ToArray();
                var face = model == "House_08" ? -t.forward : t.forward;
                var pkg = SoraZoningRuntime.ActivePackage;
                if (pkg != null && model.StartsWith("House_") && pkg.Anchors.TryGetValue(id, out var anchor))
                    face = t.rotation * Quaternion.Euler(0, SoraZoningMath.LocalFrontToYaw(anchor.Front), 0) * Vector3.forward;
                else if (model.StartsWith("House_") && pkg != null)
                {
                    var block = SoraZoningMath.InferBlockForLotId(id);
                    if (block != null && pkg.Layouts.TryGetValue(block, out var plan) &&
                        plan.Lots.Find(l => l.Id == id)?.Front is string frontAxis)
                        face = t.rotation * Quaternion.Euler(0, SoraZoningMath.LocalFrontToYaw(frontAxis), 0) * Vector3.forward;
                }
                Write(kind, id, model, site, t, face, MeshBounds(parts));
                var walls = parts.Where(r => r.name.Contains("House_Wall") || r.name.StartsWith("LowerWall")).ToArray();
                if (walls.Length == 0)
                    walls = parts.Where(r => r.name.StartsWith("Foundation") || r.name == "Plinth").ToArray();
                if (walls.Length > 0)
                    Write("wall", id, walls[0].name, site, t, face, MeshBounds(walls));
                if (model == "House_04")
                {
                    // Centre of the lowest exterior Trim_Sheet_01 tread, in imported local axes.
                    // Only a camera target. The antenna and the interior Ladder are unrelated.
                    var step = t.TransformPoint(4f, 1.90f, 2.83f);
                    var at = step + face * 2.45f;
                    at.y = Mathf.Max(1.15f, step.y * .5f + .55f);
                    var look = Quaternion.LookRotation(new Vector3(step.x, step.y * .5f, step.z) - at);
                    views.Add(("T-" + id, at, look.eulerAngles.y, look.eulerAngles.x));
                }
            }

            var world = city.parent;
            var floor = world.Find("Store tiled floor").GetComponent<Collider>();
            var store = world.Find(SoraMartVisuals.RootName);
            var back = world.Find("Back wall").GetComponent<Collider>();
            Vector3 front = Vector3.ProjectOnPlane(floor.bounds.center - back.bounds.center, Vector3.up).normalized;
            Write("mart", "NE-01", "SORA MART", store ? store.name : floor.name, store ? store : floor.transform, front,
                store ? MeshBounds(store.GetComponentsInChildren<MeshRenderer>().Where(Drawn)) : floor.bounds);
            ids.Add("NE-01");

            foreach (var t in city.GetComponentsInChildren<Transform>())
            {
                int split = t.name.IndexOf("_Lot_", StringComparison.Ordinal);
                if (split > 0) Building(t, "lot", t.name.Substring(split + 5), t.name.Substring(0, split), t.parent.name);
                if (t.name.StartsWith("Parking_XE-"))
                {
                    var car = t.GetChild(0);
                    Write("vehicle", t.name.Substring(8), "Car", "Alley", t, t.forward,
                        MeshBounds(car.GetComponentsInChildren<MeshRenderer>().Where(Drawn)));
                }
                if (t.name != "Car") continue;
                var body = t.GetComponentsInChildren<MeshRenderer>()
                    .Where(r => Drawn(r) && r.name != "CarShadow" && r.name != "HeadlightHalo").ToArray();
                if (body.Length > 0)
                    Write("vehicle", FormattableString.Invariant($"Car-{t.position.x:0.0##}"), "Car", "", t, t.forward, MeshBounds(body));
            }

            // Templates are inactive direct children. Only a successful site owns instances and solids.
            var sites = additions ? additions.transform.Cast<Transform>() : Enumerable.Empty<Transform>();
            foreach (var site in sites.Where(t => t.gameObject.activeInHierarchy))
            {
                foreach (Transform item in site)
                {
                    if (item.name.StartsWith("NHA-") || Regex.IsMatch(item.name, @"^B\d{2}-[A-Z]$"))
                    {
                        string id = Regex.IsMatch(site.name, @"^B\d{2}-[A-Z]$") ? site.name : item.name;
                        Building(item, item.gameObject.activeSelf ? "glb" : "glbCulled", id, item.name, site.name);
                        foreach (var box in site.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger && c.name == "House"))
                            Write("housebox", id, box.name, site.name, box.transform, box.transform.forward, box.bounds);
                    }
                    // XE-04 and XE-05 are a bicycle and a scooter, outside the car layer.
                    if (item.gameObject.activeInHierarchy && item.name.StartsWith("XE-") && item.name != "XE-04" && item.name != "XE-05")
                        Write("vehicle", site.name + "-" + item.name, item.name, site.name, item, item.forward,
                            MeshBounds(item.GetComponentsInChildren<MeshRenderer>().Where(Drawn)));
                }
            }
            var renderers = city.GetComponentsInChildren<MeshRenderer>().Where(Drawn).ToArray();
            foreach (var car in renderers.Where(r => r.name.StartsWith("V05/KENNEY_CAR/")).GroupBy(r => r.name.Split('/')[2]))
            {
                var part = car.First();
                Write("vehicle", car.Key, part.name.Split('/')[3], "V05", part.transform, part.transform.forward, MeshBounds(car));
            }
            int n = 0;
            foreach (var r in renderers.Where(r => r.name == "CarShadow"))
                Write("shadow", $"Shadow-{++n:D3}", r.name, r.transform.parent.name, r.transform, r.transform.forward, r.bounds);
        }

        static void Survey()
        {
            if (views.Count == 0)
            {
                originalNearClip = cam.nearClipPlane;
                weather.AfterRain();
                var city = weather.transform.parent.Cast<Transform>().Single(t => t.name.StartsWith("SORA_CITY_"));
                var districts = city.Cast<Transform>().Where(t => t.gameObject.activeInHierarchy &&
                    t.Cast<Transform>().Any(c => c.gameObject.activeInHierarchy && c.name.Contains("_Lot_")));
                using var inventory = File.CreateText(output + "/district.tsv");
                foreach (var t in districts.SelectMany(d => d.Cast<Transform>()))
                {
                    if (!t.gameObject.activeInHierarchy) continue;
                    var meshes = t.GetComponentsInChildren<MeshRenderer>().Where(Drawn).ToArray();
                    if (meshes.Length == 0) continue;
                    var bounds = MeshBounds(meshes);
                    inventory.WriteLine($"{t.name}\t{t.position:F3}\t{t.forward:F3}\t{bounds.center:F3}\t{bounds.size:F3}");
                }
                var xs = SoraCityStreetProps.RoadCenters.Select(c => city.position.x - c).Reverse().ToArray();
                var zs = SoraCityStreetProps.RoadCenters.Select(c => city.position.z + c).ToArray();
                for (int i = 0; i < xs.Length; i++)
                for (int j = 0; j < zs.Length; j++)
                {
                    var at = new Vector3(xs[i], 1.61f, zs[j]);
                    views.Add(($"H{j+1}-{i+1}-E", at, 90, -4));
                    views.Add(($"H{j+1}-{i}-W", at, -90, -4));
                    views.Add(($"V{i+1}-{j+1}-N", at, 0, -4));
                    views.Add(($"V{i+1}-{j}-S", at, 180, -4));
                    if (i + 1 < xs.Length)
                    {
                        float x = (xs[i] + xs[i+1]) / 2;
                        views.Add(($"F-H{j+1}-{i+1}-N", new Vector3(x, 4, zs[j] - 4.5f), 0, 6));
                        views.Add(($"F-H{j+1}-{i+1}-S", new Vector3(x, 4, zs[j] + 4.5f), 180, 6));
                    }
                    if (j + 1 < zs.Length)
                    {
                        float z = (zs[j] + zs[j+1]) / 2;
                        views.Add(($"F-V{i+1}-{j+1}-E", new Vector3(xs[i] - 4.5f, 4, z), 90, 6));
                        views.Add(($"F-V{i+1}-{j+1}-W", new Vector3(xs[i] + 4.5f, 4, z), -90, 6));
                    }
                    if (i < xs.Length-1 && j < zs.Length-1)
                        views.Add(($"B{(xs.Length-2-i)*(zs.Length-1)+j+1:D2}",
                            new Vector3((xs[i]+xs[i+1])/2, 42, (zs[j]+zs[j+1])/2), 0, 90));
                }
                SurveyScene(city); // Append close-ups after the original street, facade and block views.
                if (args.Contains("-h2Quick"))
                    views.RemoveAll(v => !(v.id is "H2-2-W" or "F-H2-2-N" or "F-H2-2-S" or "F-V3-2-W" or "B04" or "B05" or "T-SE-01" or "F-V2-2-E"));
                File.WriteAllLines(output + "/views.tsv", views.Select(v =>
                    FormattableString.Invariant($"{v.id}\t{v.at:F3}\t{v.yaw:0.###}\t{v.pitch:0.###}")));
            }
            var view = views[shot];
            // For survey elevations, clip the camera-side balcony, tree and cable at the road centre.
            bool elevation = view.id.StartsWith("F-");
            cam.nearClipPlane = elevation ? 4.5f : view.id.StartsWith("T-") ? .045f : originalNearClip;
            cam.fieldOfView = elevation ? 86 : 64;
            cam.transform.SetPositionAndRotation(view.at, Quaternion.Euler(view.pitch, view.yaw, 0));
            if (++tick < (shot == 0 ? 75 : 6)) return;
            if (renders == 0) throw new InvalidOperationException("No camera frames");
            SoraWeatherReview.Capture(view.id, 1920, 1080, output);
            tick = 0;
            if (++shot == views.Count)
            {
                if (args.Contains("-h2Walk") || args.Contains("-districtWalk")) h2Walk = WalkH2();
                else EditorApplication.Exit(0);
            }
        }

        static IEnumerator<int> h2Walk;

        static IEnumerator<int> WalkH2()
        {
            bool full = args.Contains("-districtWalk");
            bool portable = args.Contains("-alleyPortable");
            var package = SoraZoningRuntime.ActivePackage;
            var report = SoraZoningRuntime.LastReport;
            var body = twin.GetComponent<CharacterController>();
            var failures = new List<string>();
            void Require(bool ok, string label)
            {
                if (!ok) failures.Add(label);
            }
            if (!EditorApplication.isPlaying || !body.enabled || !twin.UsesNtrAnimation ||
                package == null || report == null || !report.Applied || (!portable && !additions))
                throw new InvalidOperationException("Walk requires Play Mode, local actor and applied zoning");
            var district = weather.transform.parent.Cast<Transform>().Single(t => t.name.StartsWith("SORA_CITY_"));
            var houses = district.GetComponentsInChildren<Transform>().Where(t => t.name.Contains("_Lot_"))
                .ToDictionary(t => t.name.Split("_Lot_")[1]);
            var physical = district.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray();
            Require((portable ? !additions && report.FallbackModelsUsed > 0 : report.FallbackModelsUsed == 0)
                && report.SkippedOccupiedIds.Count == 0, "fallback/occupancy");
            if (full)
            {
                int Count(string prefix) => physical.Count(c => c.name.StartsWith(prefix, StringComparison.Ordinal));
                var renderers = district.GetComponentsInChildren<MeshRenderer>().Where(Drawn).ToArray();
                int kenney = renderers.Count(r => r.name.StartsWith("V05/KENNEY_CAR/"));
                int shadows = renderers.Count(r => r.name == "CarShadow");
                int halos = renderers.Count(r => r.name == "HeadlightHalo");
                int lights = district.GetComponentsInChildren<Light>().Count(l => l.enabled && l.GetComponentInParent<SoraZoningTag>()?.VehicleId != null);
                int poles = physical.Count(c => c.name.Contains("_post"));
                int spans = district.GetComponentsInChildren<LineRenderer>().Count(t => t.name.Contains("_wire"));
                int posts = district.Cast<Transform>().SelectMany(root => root.Cast<Transform>()).Count(t => t.name == "Pole");
                int ends = Count("ROAD_BLOCK - ");
                Require(report.ActiveBlockCount == 9 && report.LanesCreated == 19 && report.AnchorsApplied == 51 &&
                    report.PropsMoved + report.PropsRemoved + report.PropsKept == 50, "district");
                Require(package.Streets.Segments.Count == 40 && package.Streets.Nodes.Count == 16 && report.StreetItemsCreated == 1281 &&
                    ends == 16 && posts == 128 && poles == 128 && spans == 239, "corridors");
                Require(kenney == 0 && halos == 0 && lights == 0 && shadows == 6 && Count("VEHICLE - ") == 6 &&
                    report.VehiclesWithdrawn == 43 && report.OptionalVansDisabled == 2, "parked fleet");
                Debug.Log($"SORA GHEP portable={portable} blocks={report.ActiveBlockCount} lanes={report.LanesCreated} props={report.PropsMoved} anchors={report.AnchorsApplied} segments={package.Streets.Segments.Count} nodes={package.Streets.Nodes.Count} items={report.StreetItemsCreated} barriers={ends} poles={posts}/{poles} cables={spans} carBoxes={Count("VEHICLE - ")} shadows={shadows} Kenney={kenney} halos={halos} carLights={lights} fallback={report.FallbackModelsUsed}");
                var flags = new List<string> { "name\tposition\tsize\train" };
                foreach (var c in physical)
                    flags.Add($"{c.name}\t{c.bounds.center:F5}\t{c.bounds.size:F5}\t{c.excludeLayers.value == ~0}");
                File.WriteAllLines(output + "/physical.tsv",flags);
                var inventory = new List<string> { "parent\tmodel\tposition\tforward\tscale" };
                void Measure(Transform t) => inventory.Add($"{t.parent.name}\t{t.name}\t{t.position:F5}\t{t.forward:F5}\t{t.localScale:F5}");
                if (additions)
                    foreach (var site in additions.transform.Cast<Transform>().Where(t => t.gameObject.activeSelf))
                        foreach (Transform t in site)
                            if (t.GetComponentInChildren<MeshRenderer>(true)) Measure(t);
                var overlay = district.Find(SoraZoningRuntime.OverlayRootName);
                foreach (var root in district.Cast<Transform>().Where(r => r.Cast<Transform>().Any(t => t.name.Contains("_Lot_"))))
                    foreach (Transform t in root) if (t.gameObject.activeSelf) Measure(t);
                foreach (Transform t in overlay.Find(SoraZoningRuntime.VisualsName)) if (t.gameObject.activeSelf) Measure(t);
                File.WriteAllLines(output + "/placed.tsv",inventory);
                var walks = physical.Where(c => c.name.StartsWith("SIDEWALK/")).Select(c => c.name.Substring(9)).ToHashSet();
                foreach (var item in package.Streets.Segments.SelectMany(s => s.Items).Concat(package.Streets.Nodes.SelectMany(n => n.Items)))
                    if (item.Type is "sidewalk" or "ramp" or "landing") Require(walks.Contains(item.Id), item.Id);
                if (additions)
                {
                    var covers = physical.Where(c => c.name.StartsWith("RIA-") && c.excludeLayers.value == ~0).ToArray();
                    Require(covers.Length == 16 && covers.All(c => weather.IsSheltered(c.bounds.center + Vector3.down)), "rim roofs");
                }
                var oldFog = RenderSettings.fog;
                var oldPosition = cam.transform.position;
                var oldRotation = cam.transform.rotation;
                var disabled = additions ? additions.transform.Cast<Transform>().Where(t => t.gameObject.activeSelf)
                    .SelectMany(t => t.Cast<Transform>()).Where(t => !t.gameObject.activeSelf).ToArray() : Array.Empty<Transform>();
                foreach (var t in disabled) t.gameObject.SetActive(true);
                RenderSettings.fog = false;
                cam.nearClipPlane = originalNearClip;
                var levels = district.GetComponentsInChildren<LODGroup>();
                foreach (var group in levels) group.ForceLOD(0);
                cam.transform.SetPositionAndRotation(new Vector3(-5.5f,190,10.5f), Quaternion.Euler(90,0,0));
                cam.fieldOfView = 64;
                cam.aspect = 1;
                SoraWeatherReview.Capture("tong-the",3200,3200,output);
                cam.ResetAspect();
                foreach (var group in levels) group.ForceLOD(-1);
                cam.transform.SetPositionAndRotation(oldPosition,oldRotation);
                RenderSettings.fog = oldFog;
                foreach (var t in disabled) t.gameObject.SetActive(false);
            }
            else Require(report.LanesCreated == 6 && report.LotsCreated == 7 && report.AnchorsApplied == 6, "scope");
            var cables = district.GetComponentsInChildren<LineRenderer>().Where(c => c.name.StartsWith("H2-2_wire")).ToArray();
            Require(cables.Length == 5 && !district.GetComponentsInChildren<Transform>().Any(t => t.name == "WireSpan" &&
                Mathf.Abs(t.position.x) < 8 && Mathf.Abs(t.position.z + 7.6f) < .5f), "wiring");
            foreach (var c in cables)
            {
                var mid = c.GetPosition(c.positionCount / 2);
                Require(mid.z < -8 || Mathf.Abs(mid.x) > 7.2f, "cable over MART");
                Debug.Log($"SORA H2 {c.name} from={c.GetPosition(0):F3} mid={mid:F3} to={c.GetPosition(c.positionCount - 1):F3}");
            }
            Debug.Log($"SORA H2 PlayMode={EditorApplication.isPlaying} Unity={Application.unityVersion} model={twin.ModelId} NTR={twin.UsesNtrAnimation} actor={twin.DisplayName} height={body.height:F3} radius={body.radius:F3} step={body.stepOffset:F3}");
            if (!portable) foreach (var kv in package.Anchors)
            {
                var house = houses[kv.Key];
                var a = kv.Value;
                var door = house.TransformPoint(a.DoorX, a.DoorY, a.DoorZ);
                float baseY = house.TransformPoint(0, a.BaseY, 0).y;
                int count = physical.Count(c => c.name.StartsWith(kv.Key + "_", StringComparison.Ordinal));
                Require(count == a.Boxes.Count && Mathf.Abs(baseY + .001f) < .001f && !physical.Any(c =>
                    c.name == kv.Key || c.transform.parent?.name == "CC0 storefront underlay " + kv.Key), "boxes " + kv.Key);
                Debug.Log($"SORA H2 {kv.Key} baseY={baseY:F5} anchorDoor={door:F4} boxes={count} yaw={house.eulerAngles.y:F2} scale={house.localScale:F6}");
            }
            if (!portable) foreach (var id in package.Models.Keys)
            {
                var site = additions.transform.Find(id);
                Require(site && site.gameObject.activeInHierarchy && site.Find("House") &&
                    site.GetComponentsInChildren<MeshRenderer>(true).Any(Drawn), "GLB " + id);
            }
            Require(!physical.Any(c => c.name == "Car") && physical.Count(c => c.name.StartsWith("VEHICLE - XE-B")) == 2, "cars");
            Require((portable || weather.IsSheltered(new Vector3(-19.75f,1,13.4f))) && !weather.IsSheltered(new Vector3(-19,1,4.5f)) &&
                weather.IsSheltered(new Vector3(0,1,-6.15f)) && !weather.IsSheltered(new Vector3(0,1,-10f)), "porch");
            Debug.Log($"SORA H2 porch={weather.IsSheltered(new Vector3(-19.75f,1,13.4f))} lane={weather.IsSheltered(new Vector3(-19,1,4.5f))} canopy={weather.IsSheltered(new Vector3(0,1,-6.15f))} road={weather.IsSheltered(new Vector3(0,1,-10))}");
            weather.Restore(new SoraWeatherState { kind = SoraWeatherKind.Rain, automaticCycle = false, rain = .65f, wetness = 1, puddles = .8f });
            rig.enabled = true;
            cam.fieldOfView = 64;
            cam.nearClipPlane = originalNearClip;
            rig.SetTarget(twin.transform);
            Vector2 At() => new(twin.transform.position.x, twin.transform.position.z);
            var trace = new List<string> { "route\tstep\tposition\tgrounded\tcamera\tfirstPerson" };
            int routes = 0;
            // Only reset between independent routes. Drive the real motor through every intermediate turn.
            IEnumerable<int> Route(string id, bool first, bool record, params (float x, float z)[] path)
            {
                routes++;
                var startAt = new Vector3(path[0].x, .14f, path[0].z);
                Place(startAt);
                var dir = new Vector3(path[1].x, 0, path[1].z) - new Vector3(startAt.x, 0, startAt.z);
                twin.transform.rotation = Quaternion.LookRotation(dir);
                rig.SetTarget(twin.transform);
                rig.SetFirstPerson(first);
                rig.SetLook(twin.transform.eulerAngles.y, first ? 9 : 15);
                for (int i = 0; i < 10; i++) twin.Move(Vector3.zero, 0, false, 0, 1f/30);
                if (record) for (int i = 0; i < 14; i++) yield return 0;
                int steps = 0;
                float peak = twin.transform.position.y;
                float error = 0;
                for (int part = 1; part < path.Length; part++)
                {
                    var target = new Vector2(path[part].x, path[part].z);
                    int limit = Mathf.CeilToInt(Vector2.Distance(target, At()) * 26) + 24;
                    for (int i = 0; i < limit && Vector2.Distance(target, At()) > .035f; i++)
                    {
                        var d = (target - At()).normalized;
                        twin.Move(new Vector3(d.x, 0, d.y), 1.25f, false, 0, 1f/30);
                        peak = Mathf.Max(peak, twin.transform.position.y);
                        steps++;
                        trace.Add(FormattableString.Invariant($"{id}\t{steps}\t{twin.transform.position:F4}\t{body.isGrounded}\t{cam.transform.position:F3}\t{rig.FirstPerson}"));
                        if (record || steps % (full ? 60 : 12) == 0) yield return 0;
                        if (record && steps == 52)
                            SoraWeatherReview.Capture(id + "-walk", 1920, 1080, output);
                    }
                    error = Vector2.Distance(target, At());
                    if (id.StartsWith("Stairs") && part == 1)
                    {
                        Debug.Log($"SORA H2 landing {id} position={twin.transform.position:F4}");
                        SoraWeatherReview.Capture(id + "-landing", 1920, 1080, output);
                    }
                    if (error > .06f) break;
                }
                for (int i = 0; i < 8; i++) twin.Move(Vector3.zero, 0, false, 0, 1f/30);
                if (record || full) for (int i = 0; i < (record ? 8 : 2); i++) yield return 0;
                float eye = Vector3.Distance(cam.transform.position, twin.transform.position + Vector3.up * 1.61f);
                bool reached = error <= .06f && body.isGrounded && twin.transform.position.y > -.15f;
                if (id.StartsWith("SE-01")) reached &= peak > .08f;
                if (id.StartsWith("Stairs")) reached &= peak > 2.45f && twin.transform.position.y < .08f;
                if (record)
                {
                    Require(first == rig.FirstPerson && (first ? eye < .1f : eye > .55f) && weather.Rain.particleCount > 0, "view/rain " + id);
                    SoraWeatherReview.Capture(id, 1920, 1080, output);
                }
                Require(reached, id);
                if (!reached) Debug.LogWarning($"Blocked {id} at {twin.transform.position:F3}: " +
                    string.Join(", ", Physics.OverlapSphere(twin.transform.position + Vector3.up * .65f,.72f).Select(c => c.name)));
                Debug.Log(FormattableString.Invariant($"SORA H2 route={id} ok={reached} from={startAt:F3} end={twin.transform.position:F4} steps={steps} peakY={peak:F4} errXZ={error:F4} grounded={body.isGrounded} first={rig.FirstPerson} eyeDelta={eye:F3} rain={weather.State.rain:F2} particles={weather.Rain.particleCount}"));
            }
            foreach (var first in new[] { false, true })
            {
                string mode = first ? "-1P" : "-3P";
                if (!portable) foreach (var step in Route("SE-01"+mode, first, true, (3.154f,-15.6f), (3.154f,-20.59f))) yield return step;
                if (!portable) foreach (var step in Route("NE-03"+mode, first, true, (12.95f,15.06f), (10.32f,15.06f), (10.32f,15.42f), (9.90f,15.42f))) yield return step;
                foreach (var step in Route("MART"+mode, first, true, (0,-10), (0,-3.7f))) yield return step;
            }
            foreach (float z in new[] { 4.2f, 5f })
                foreach (var step in Route(FormattableString.Invariant($"Z{z}"), false, false, (-23,z), (-12,z))) yield return step;
            foreach (int sign in new[] { -1, 1 })
                foreach (var step in Route("B05-A"+sign, false, false, (-22.4f,20.1f),(-24.5f,20.1f),(-24.5f,20.1f+sign*2))) yield return step;
            foreach (var layout in package.Layouts.Values)
                foreach (var lane in layout.Lanes)
                {
                    var points = lane.Points.Select(p => (p.X,p.Z)).ToArray();
                    foreach (var step in Route(lane.Id,false,false,points)) yield return step;
                    Array.Reverse(points);
                    foreach (var step in Route(lane.Id+"-back",false,false,points)) yield return step;
                }
            foreach (float z in new[] { -8.35f, -15.65f })
                foreach (var step in Route(z < -12 ? "South" : "North",false,false,(-23.4f,z),(12.4f,z))) yield return step;
            if (full)
            {
                // Traverse every segment and every intersection along both axes.
                foreach (int i in Enumerable.Range(0,4))
                {
                    float x = -73 + 45*i, z = -57 + 45*i;
                    foreach (var step in Route($"H{i+1}",true,false,(-87,z),(76,z))) yield return step;
                    foreach (var step in Route($"V{i+1}",false,false,(x,-71),(x,92))) yield return step;
                }
                foreach (var x in new[] { -84f, 73f })
                foreach (var z in new[] { -65f, 87f })
                {
                    float offset = z < 0 ? -3 : 2;
                    foreach (var step in Route($"Corner-{x}-{z}",false,false,(x,z - offset),(x,z),(x,z+offset),
                        (x+(x < 0 ? 3 : -3),z+offset))) yield return step;
                }
                int index = Array.IndexOf(args, "-districtRoutes");
                if (index >= 0)
                {
                    foreach (var line in File.ReadLines(args[index+1]))
                    {
                        string[] fields = line.Split('\t');
                        if (fields.Length < 5 || fields.Length % 2 == 0 || fields.Length > 31 || !Regex.IsMatch(fields[0], @"\A[A-Za-z0-9-]+\z"))
                            throw new InvalidDataException("Invalid walk route");
                        var path = new (float,float)[fields.Length / 2];
                        float Read(int i)
                        {
                            float f = float.Parse(fields[i], System.Globalization.CultureInfo.InvariantCulture);
                            if (!float.IsFinite(f) || Mathf.Abs(f) > 100) throw new InvalidDataException(fields[0]);
                            return f;
                        }
                        for (int i = 0; i < path.Length; i++) path[i] = (Read(2*i+1),Read(2*i+2));
                        foreach (var step in Route(fields[0],false,false,path)) yield return step;
                    }
                }
                if (!portable) foreach (var kv in package.Anchors.Where(a => a.Value.Model == "House_04"))
                {
                    var t = houses[kv.Key];
                    var landing = t.TransformPoint(3.969f,0,-1.85f);
                    var start = t.TransformPoint(3.969f,0,0);
                    if (Mathf.Abs(t.forward.x) > .5f) start.x = -73 + 45 * Mathf.Round((start.x+73)/45) - 3.6f*t.forward.x;
                    else start.z = -57 + 45 * Mathf.Round((start.z+57)/45) - 3.6f*t.forward.z;
                    foreach (var step in Route("Stairs-"+kv.Key,false,false,(start.x,start.z),(landing.x,landing.z),(start.x,start.z))) yield return step;
                }
            }
            if (!portable) for (int i = 0; i < 2; i++)
            {
                if (i == 1)
                {
                    Place(new Vector3(-8.7f,.1f,1));
                    var core = SoraDemoCore.Instance;
                    core.SendMessage("SwitchCharacter", SendMessageOptions.RequireReceiver);
                    Require(twin != core.ActiveCharacter && core.ActiveCharacter.UsesNtrAnimation, "second actor");
                    twin = core.ActiveCharacter;
                    body = twin.GetComponent<CharacterController>();
                    Debug.Log($"SORA H2 second actor={twin.DisplayName} model={twin.ModelId} NTR={twin.UsesNtrAnimation} height={body.height:F3}");
                }
                foreach (var step in Route("Stairs"+i,false,false,(3.154f,-15.6f),(3.154f,-24.2f),(3.154f,-15.6f))) yield return step;
            }
            if (!portable) foreach (var step in Route("Second-NE-03",false,true,(12.95f,15.06f),(10.32f,15.06f),(10.32f,15.42f),(9.9f,15.42f))) yield return step;
            File.WriteAllLines(output + "/walk.tsv", trace);
            if (failures.Count > 0) throw new InvalidOperationException("Walk failed: " + string.Join(", ", failures));
            Debug.Log($"SORA {(full ? "GHEP" : "H2")} PASS {routes} routes, tracked motor steps={trace.Count-1}, draws={UnityStats.drawCalls}, triangles={UnityStats.triangles}");
        }

        static void Place(Vector3 position)
        {
            var cc = twin.GetComponent<CharacterController>();
            cc.enabled = false;
            twin.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 90, 0));
            cc.enabled = true;
            twin.ResetMotion();
            Physics.SyncTransforms();
        }

        static void Stills()
        {
            var view = shots[shot];
            if (tick == 0)
            {
                var position = new Vector3(view.x, 1.61f, view.z);
                cam.transform.SetPositionAndRotation(position, Quaternion.Euler(view.pitch, view.yaw, 0));
                Place(new Vector3(view.x, 0, view.z) - cam.transform.forward * 1.6f);
                weather.Restore(new SoraWeatherState { automaticCycle = false, rain = view.rain,
                    wetness = view.wet, puddles = view.wet * .9f, kind = view.rain > .8f ?
                    SoraWeatherKind.HeavyRain : view.rain > 0 ? SoraWeatherKind.Drizzle : SoraWeatherKind.Clear });
            }
            if (++tick < 75) return;
            SoraWeatherReview.Capture(view.label, 1920, 1080, output);
            var exposure = cam.GetComponent<Volume>().profile.components.OfType<UnityEngine.Rendering.Universal.ColorAdjustments>().First();
            Debug.Log($"SORA QA {view.label} tiles={weather.Surfaces.GroundTiles} draws={UnityStats.drawCalls} tris={UnityStats.triangles} EV={exposure.postExposure.value:F3}");
            tick = 0;
            if (++shot == shots.Length) EditorApplication.Exit(0);
        }

        static void Walk(bool profile)
        {
            const int warmup = 75;
            bool frontage = (city || args.Contains("-cityB05")) && (!profile || shot >= 2);
            bool baseline = profile && frontage && shot >= 4;
            if (tick == 0)
            {
                if (frontage)
                {
                    var site = city ? additions.transform : additions.transform.Find("V2-2-E");
                    site.gameObject.SetActive(!baseline);
                    Physics.SyncTransforms();
                    weather.Surfaces.RefreshGround();
                }
                bool outer = !profile && shot == 1;
                Place(frontage ? new Vector3(-27, .04f, 4) :
                    outer ? new Vector3(-56,.04f,33) : new Vector3(-18,.04f,-12));
                rig.enabled = true;
                rig.SetTarget(twin.transform);
                rig.SetFirstPerson(true);
                if (profile && shot % 2 == 1)
                    weather.Restore(new SoraWeatherState { kind = SoraWeatherKind.HeavyRain, rain = 1,
                        wetness = 1, puddles = .9f, automaticCycle = false });
                else weather.AfterRain();
                if (profile)
                {
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = -1;
                    Time.captureDeltaTime = 0;
                }
            }
            if (tick == warmup)
            {
                if (renders == 0 || cam.pixelWidth != 1920 || cam.pixelHeight != 1080)
                    throw new InvalidOperationException("Requires a live 1920x1080 GPU camera");
                renders = 0;
                began = previous = Time.realtimeSinceStartupAsDouble;
                times.Clear();
            }
            int f = tick++ - warmup;
            double now = Time.realtimeSinceStartupAsDouble;
            float seconds = f < 0 ? 0 : profile ? (float)(now - began) : f / 30f;
            bool sideStreet = !profile && shot == 1;
            float yaw = sideStreet ? 92 + Mathf.Sin(seconds * .65f) * 7 :
                89 - 91 * Mathf.SmoothStep(0, 1, (seconds - 7.45f) / 4.05f);
            if (frontage) yaw = Mathf.Atan2(8, 11 - twin.transform.position.z) * Mathf.Rad2Deg;
            rig.SetLook(yaw, frontage ? -6 : 1 + 3.2f * Mathf.Sin(seconds * .94f));
            var movement = f < 0 ? Vector3.zero : frontage || seconds >= 11.25f ? Vector3.forward : Vector3.right;
            twin.Move(movement, frontage ? 1.08f : 1.62f, false, 0, Time.deltaTime, false, Quaternion.Euler(0,yaw,0) * Vector3.forward);
            if (f < 0) return;
            if (profile)
            {
                if (f != 0) times.Add((now - previous) * 1000);
                previous = now;
                if (seconds < 14) return;
                if (Math.Abs(renders - f) > 1) throw new InvalidOperationException("Missing rendered frames");
                times.Sort();
                Debug.Log(FormattableString.Invariant($"SORA QA {(baseline ? "B05-off" : frontage ? "B05" : "MART")} {weather.State.kind} 1920x1080 {renders} frames in {seconds:F3}s, {renders/seconds:F2} FPS, median {times[times.Count/2]:F2} ms, p95 {times[times.Count*95/100]:F2} ms. End {twin.transform.position}"));
            }
            else
            {
                var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                var old = RenderTexture.active;
                try
                {
                    RenderTexture.active = cam.targetTexture;
                    image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    File.WriteAllBytes($"{output}/{shot}-{f:D3}.jpg", image.EncodeToJPG(96));
                }
                finally { RenderTexture.active = old; UnityEngine.Object.DestroyImmediate(image); }
                if (f + 1 < (frontage ? 360 : sideStreet ? 240 : 450)) return;
            }
            Debug.Log($"SORA QA walk {shot} finish {twin.transform.position}, {weather.Surfaces.FootstepSplashes} splashes");
            tick = 0;
            if (++shot != (city || args.Contains("-cityB05") ? (profile ? 6 : 1) : 2)) return;
            if (profile && args.Contains("-alleyFilm"))
            {
                film = true;
                shot = 0;
                Time.captureDeltaTime = 1f / 30;
            }
            else EditorApplication.Exit(0);
        }
    }
}

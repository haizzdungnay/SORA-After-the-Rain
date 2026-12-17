using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            if (i + 1 == args.Length || !System.Text.RegularExpressions.Regex.IsMatch(args[i + 1], @"^[A-Za-z0-9_-]+$"))
                throw new ArgumentException("Supply a new alphanumeric capture directory name.");
            if (args.Contains("-alleyPortable")) SoraNtrRuntimeDistrict.AllowLocalOverride = false;
            b05 = city || args.Contains("-cityB05");
            output = "Artifacts/ThreeJS/" + args[i + 1];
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
                    if (district.GetComponentsInChildren<Transform>().Count(t => t.name.Contains("_Lot_")) != 75 ||
                        cam.GetComponent<SoraAlleySky>() == null) throw new InvalidOperationException("Alley not mounted");
                    File.WriteAllLines(output + "/colliders.tsv", world.GetComponentsInChildren<Collider>()
                        .Select(c => $"{c.name}\t{c.bounds.center:F3}\t{c.bounds.size:F3}"));
                    File.WriteAllLines(output + "/interactions.tsv", game.Interactables.Select(t => $"{t.kind}\t{t.transform.position:F3}"));
                }
                if (b05) ReviewB05();
                else if (args.Contains("-citySurvey")) Survey();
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

        static void Survey()
        {
            if (views.Count == 0)
            {
                originalNearClip = cam.nearClipPlane;
                weather.AfterRain();
                var city = weather.transform.parent.Cast<Transform>().Single(t => t.name.StartsWith("SORA_CITY_"));
                var district = city.Cast<Transform>().Single(t => t.Cast<Transform>().Any(c => c.name.Contains("_Lot_")));
                using var inventory = File.CreateText(output + "/district.tsv");
                foreach (Transform t in district)
                {
                    var meshes = t.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
                    if (meshes.Length == 0) continue;
                    var bounds = meshes[0].bounds;
                    foreach (var mesh in meshes) bounds.Encapsulate(mesh.bounds);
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
                File.WriteAllLines(output + "/views.tsv", views.Select(v => $"{v.id}\t{v.at:F3}\t{v.yaw}\t{v.pitch}"));
            }
            var view = views[shot];
            // For survey elevations, clip the camera-side balcony, tree and cable at the road centre.
            bool elevation = view.id.StartsWith("F-");
            cam.nearClipPlane = elevation ? 4.5f : originalNearClip;
            cam.fieldOfView = elevation ? 86 : 64;
            cam.transform.SetPositionAndRotation(view.at, Quaternion.Euler(view.pitch, view.yaw, 0));
            if (++tick < (shot == 0 ? 75 : 6)) return;
            if (renders == 0) throw new InvalidOperationException("No camera frames");
            SoraWeatherReview.Capture(view.id, 1920, 1080, output);
            tick = 0;
            if (++shot == views.Count) EditorApplication.Exit(0);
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

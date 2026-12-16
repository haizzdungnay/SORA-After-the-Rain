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
            output = "Artifacts/ThreeJS/" + args[i + 1];
            start = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - start > 600) throw new TimeoutException();
                if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                if (!EditorApplication.isPlaying)
                {
                    if (SessionState.GetBool(nameof(AlleyReview), false)) return;
                    if (Directory.Exists(output)) throw new IOException("Output already exists: " + output);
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
                if (args.Contains("-citySurvey")) Survey();
                else if (args.Contains("-alleyProfile")) Walk(true);
                else if (args.Contains("-alleyFilm")) Walk(false);
                else Stills();
            }
            catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }

        static readonly List<(string id, Vector3 at, float yaw, float pitch)> views = new();

        static float originalNearClip;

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
            if (tick == 0)
            {
                bool outer = !profile && shot == 1;
                Place(outer ? new Vector3(-56,.04f,33) : new Vector3(-18,.04f,-12));
                rig.enabled = true;
                rig.SetTarget(twin.transform);
                rig.SetFirstPerson(true);
                if (profile && shot == 1)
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
            rig.SetLook(yaw, 1 + 3.2f * Mathf.Sin(seconds * .94f));
            var movement = f < 0 ? Vector3.zero : seconds < 11.25f ? Vector3.right : Vector3.forward;
            twin.Move(movement, 1.62f, false, 0, Time.deltaTime, false, Quaternion.Euler(0,yaw,0) * Vector3.forward);
            if (f < 0) return;
            if (profile)
            {
                if (f != 0) times.Add((now - previous) * 1000);
                previous = now;
                if (seconds < 14) return;
                if (Math.Abs(renders - f) > 1) throw new InvalidOperationException("Missing rendered frames");
                times.Sort();
                Debug.Log(FormattableString.Invariant($"SORA QA {weather.State.kind} 1920x1080 {renders} frames in {seconds:F3}s, {renders/seconds:F2} FPS, median {times[times.Count/2]:F2} ms, p95 {times[times.Count*95/100]:F2} ms. End {twin.transform.position}"));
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
                if (f + 1 < (sideStreet ? 240 : 450)) return;
            }
            Debug.Log($"SORA QA walk {shot} finish {twin.transform.position}, {weather.Surfaces.FootstepSplashes} splashes");
            tick = 0;
            if (++shot == 2) EditorApplication.Exit(0);
        }
    }
}

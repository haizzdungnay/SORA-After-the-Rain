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
                if (args.Contains("-alleyProfile")) Walk(true);
                else if (args.Contains("-alleyFilm")) Walk(false);
                else Stills();
            }
            catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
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

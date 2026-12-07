#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Sora.AfterTheRain.Demo.Editor
{
    [InitializeOnLoad]
    public static class NtrRuntimePlayModeReview
    {
        private const string StepKey = "SoraNtrRuntimePlayModeReviewStep";
        private const string OutputFolder = "Artifacts/NTREnvironmentAudit/Captures/playmode_runtime";
        private static double phaseStartedAt;
        private static PlayModeReport report;

        static NtrRuntimePlayModeReview()
        {
            if (Environment.GetCommandLineArgs().Contains("-soraNtrRuntimePlayModeReview"))
                EditorApplication.update += Tick;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static object CallCore(SoraDemoCore core, string methodName, params object[] args)
        {
            var method = typeof(SoraDemoCore).GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Require(method != null, "Missing SoraDemoCore method: " + methodName);
            return method.Invoke(core, args);
        }

        private static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                int step = SessionState.GetInt(StepKey, 0);
                if (step == 0)
                {
                    Directory.CreateDirectory(OutputFolder);
                    SoraNtrRuntimeDistrict.AllowLocalOverride = true;
                    EditorSceneManager.OpenScene(SoraDevAutomation.DemoScene);
                    SessionState.SetInt(StepKey, 1);
                    EditorApplication.EnterPlaymode();
                    return;
                }

                if (!EditorApplication.isPlaying) return;

                if (step == 1)
                {
                    phaseStartedAt = EditorApplication.timeSinceStartup;
                    SessionState.SetInt(StepKey, 2);
                    return;
                }

                var core = SoraDemoCore.Instance;
                var weather = UnityEngine.Object.FindFirstObjectByType<SoraWeather>();

                if (step == 2)
                {
                    if (EditorApplication.timeSinceStartup - phaseStartedAt < 6.0) return;
                    Require(core != null && weather != null && Camera.main != null,
                        "PlayMode runtime world did not finish initializing.");

                    core.SetModelSelectionOpen(false);
                    foreach (var twin in core.Characters) twin.enabled = false;
                    var followCam = Camera.main.GetComponent<SoraThirdPersonCamera>();
                    if (followCam != null) followCam.enabled = false;
                    Camera.main.farClipPlane = 350f;

                    VerifyDistrictAndGameplay(core, weather);

                    weather.Restore(new SoraWeatherState
                    {
                        kind = SoraWeatherKind.HeavyRain,
                        rain = 1f,
                        wetness = 1f,
                        puddles = 0.92f,
                        automaticCycle = false
                    });

                    PlaceTwin(core.ActiveCharacter, new Vector3(-1.4f, 0f, -6.5f));
                    SetCamera(new Vector3(-13.5f, 2.4f, -17.0f), new Vector3(2.5f, 2.2f, -3.5f), 58f);
                    NextStep(3);
                }
                else if (step == 3 && EditorApplication.timeSinceStartup - phaseStartedAt > 3.0)
                {
                    Require(weather.Surfaces != null && weather.Surfaces.GroundTiles > 0,
                        "Outdoor wet ground tiles missing in PlayMode.");
                    report.groundTiles = weather.Surfaces.GroundTiles;
                    report.rainParticles = weather.Rain != null ? weather.Rain.particleCount : 0;

                    CapturePng("playmode_frontage_1920x1080", 1920, 1080);

                    SetCamera(new Vector3(-21.0f, 2.2f, -11.2f), new Vector3(28.0f, 2.8f, -9.5f), 56f);
                    NextStep(4);
                }
                else if (step == 4 && EditorApplication.timeSinceStartup - phaseStartedAt > 0.6)
                {
                    CapturePng("playmode_corridor_1920x1080", 1920, 1080);

                    SetCamera(new Vector3(5.0f, 2.0f, -17.5f), new Vector3(-10.0f, 3.0f, -2.0f), 60f);
                    NextStep(5);
                }
                else if (step == 5 && EditorApplication.timeSinceStartup - phaseStartedAt > 0.6)
                {
                    CapturePng("playmode_across_1920x1080", 1920, 1080);

                    SetCamera(new Vector3(-32.0f, 22.0f, -34.0f), new Vector3(12.0f, 2.0f, 4.0f), 54f);
                    NextStep(6);
                }
                else if (step == 6 && EditorApplication.timeSinceStartup - phaseStartedAt > 0.6)
                {
                    CapturePng("playmode_aerial_1920x1080", 1920, 1080);

                    File.WriteAllText(
                        Path.Combine(OutputFolder, "playmode_report.json"),
                        JsonUtility.ToJson(report, true));
                    Debug.Log("SORA NTR RUNTIME PLAYMODE REVIEW PASS: " + JsonUtility.ToJson(report));
                    SessionState.EraseInt(StepKey);
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(OutputFolder);
                File.WriteAllText(Path.Combine(OutputFolder, "failure.txt"), error.ToString());
                Debug.LogException(error);
                SessionState.EraseInt(StepKey);
                EditorApplication.Exit(1);
            }
        }

        private static void VerifyDistrictAndGameplay(SoraDemoCore core, SoraWeather weather)
        {
            GameObject cityGo = GameObject.Find("SORA_CITY_V05_REAL_ASSETS - 9 blocks - 42 Kenney vehicles");
            Require(cityGo != null, "SoraCityRuntimeWorld root missing in PlayMode.");

            Transform district = cityGo.transform.Find(SoraNtrRuntimeDistrict.RootName);
            Require(district != null, "NTR_Level2_Japanese_District missing in PlayMode.");

            int totalPlaced = district.childCount;
            int buildingCount = district.Cast<Transform>().Count(t => t.name.Contains("_Lot_"));
            Require(totalPlaced >= 100, "Expected >= 100 placed objects in PlayMode, got " + totalPlaced);
            Require(buildingCount >= 75, "Expected >= 75 NTR buildings in PlayMode, got " + buildingCount);

            Transform collisions = null;
            for (int i = 0; i < cityGo.transform.childCount; i++)
            {
                Transform c = cityGo.transform.GetChild(i);
                if (c.name == "REAL CITY COLLISIONS - 60 buildings / 42 cars / 4 walls / 16 ends")
                {
                    collisions = c;
                    break;
                }
            }
            Require(collisions != null, "REAL CITY COLLISIONS missing.");
            int proxyCount = collisions.Cast<Transform>().Count(t => t.name != "Continuous safety floor under 171m map");
            Require(proxyCount == 122, "Collision proxy count changed: " + proxyCount);

            Transform v02 = cityGo.transform.Find("V02 original building collisions");
            Require(v02 != null && v02.childCount == 15, "V02 original building collisions missing or altered.");

            // Verify twins walk both storefront entrance and outdoor street corridor freely
            var routes = new[]
            {
                (new Vector3(0f, 0f, -7.6f), new Vector3(0f, 0f, -3.0f)),
                (new Vector3(0f, 0f, -10.5f), new Vector3(6.0f, 0f, -10.5f))
            };
            Require(core.Characters.Count == 2, "Expected 2 playable twins.");
            foreach (var twin in core.Characters)
            {
                var cc = twin.GetComponent<CharacterController>();
                foreach (var (start, end) in routes)
                {
                    PlaceTwin(twin, start);
                    Vector3 delta = (end - start) / 100f;
                    for (int i = 0; i < 100; i++) cc.Move(delta + Vector3.down * 0.015f);
                    float err = Vector2.Distance(
                        new Vector2(twin.transform.position.x, twin.transform.position.z),
                        new Vector2(end.x, end.z));
                    Require(err < 0.30f, $"Twin walk route blocked ({start} -> {end}), err={err:F2}");
                }
                // Move tested twin clear of the shared route before testing the second twin.
                PlaceTwin(twin, new Vector3(twin == core.Characters[0] ? -1f : 1.2f, 0f, -2.5f));
            }

            // Verify POS draft cancel + sale + twin switch survival
            var register = core.Interactables.Single(t => t.kind == InteractKind.Register);
            int cashBefore = core.State.storeCash;
            int stockBefore = core.State.shelfStock;
            int salesBefore = core.State.sales;
            CallCore(core, "Interact", register);
            CallCore(core, "SwitchCharacter");
            Require(!core.HasPendingSale && core.State.storeCash == cashBefore, "Draft charged or survived twin switch.");
            CallCore(core, "Interact", register);
            CallCore(core, "Interact", register);
            CallCore(core, "SwitchCharacter");
            Require(core.State.storeCash == cashBefore + 380 &&
                    core.State.shelfStock == stockBefore - 1 &&
                    core.State.sales == salesBefore + 1, "POS sale regression after twin switch.");

            // Verify rain shelter checks stay exact
            Require(weather.IsSheltered(new Vector3(0f, 1f, 0f)), "Store interior not sheltered.");
            Require(weather.IsSheltered(new Vector3(0f, 1f, -6.3f)), "Store canopy not sheltered.");
            Require(!weather.IsSheltered(new Vector3(0f, 1f, -10f)), "Street point wrongly marked sheltered.");

            report = new PlayModeReport
            {
                unity = Application.unityVersion,
                placedTotal = totalPlaced,
                buildingCount = buildingCount,
                collisionProxies = proxyCount,
                v02BuildingColliders = v02.childCount,
                walkthroughRoutes = core.Characters.Count * routes.Length,
                posVerified = true,
                shelterVerified = true
            };
        }

        private static void PlaceTwin(SoraDemoCharacter twin, Vector3 pos)
        {
            var cc = twin.GetComponent<CharacterController>();
            cc.enabled = false;
            twin.transform.position = pos;
            cc.enabled = true;
            Physics.SyncTransforms();
        }

        private static void SetCamera(Vector3 pos, Vector3 target, float fov)
        {
            Camera.main.transform.position = pos;
            Camera.main.transform.LookAt(target);
            Camera.main.fieldOfView = fov;
        }

        private static void NextStep(int next)
        {
            phaseStartedAt = EditorApplication.timeSinceStartup;
            SessionState.SetInt(StepKey, next);
        }

        private static void CapturePng(string name, int width, int height)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var img = new Texture2D(width, height, TextureFormat.RGB24, false);
            var prevRt = RenderTexture.active;
            var prevTarget = cam.targetTexture;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                img.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                img.Apply();
                string outPath = Path.Combine(OutputFolder, name + ".png");
                File.WriteAllBytes(outPath, img.EncodeToPNG());
                Require(File.Exists(outPath) && new FileInfo(outPath).Length > 10000,
                    "Empty or failed PlayMode capture: " + outPath);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevRt;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(img);
            }
        }

        [Serializable]
        private sealed class PlayModeReport
        {
            public string unity;
            public int placedTotal;
            public int buildingCount;
            public int collisionProxies;
            public int v02BuildingColliders;
            public int walkthroughRoutes;
            public int groundTiles;
            public int rainParticles;
            public bool posVerified;
            public bool shelterVerified;
        }
    }
}
#endif

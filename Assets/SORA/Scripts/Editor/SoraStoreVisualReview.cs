#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Sora.AfterTheRain.Demo.Editor
{
    // Fixed A/B cameras and an optional scripted walk with the gameplay camera. No player saves.
    public static class SoraStoreVisualReview
    {
        private const string Key = "SoraStoreVisualReview";
        private static readonly string[] Args = Environment.GetCommandLineArgs();
        private static readonly string Folder = OutputFolder();
        private static readonly bool Frontage = Args.Contains("-soraFrontageReview");
        private static readonly bool Walk = !Frontage && Args.Contains("-soraRainWalk");
        private static readonly string[] FrontageShots = { "dry", "rain", "after-rain", "store-interior", "curb-detail" };
        private static readonly Vector3[] Positions = {
            new Vector3(0, 1.65f, -13.5f), new Vector3(.2f, 1.7f, -4.6f),
            new Vector3(-1.8f, 1.7f, -4.6f), new Vector3(-.5f, 1.1f, -12) };
        private static readonly Vector3[] Targets = {
            new Vector3(0, 1.65f, -5.5f), new Vector3(.1f, 1.45f, 2.8f),
            new Vector3(-4.85f, 1.3f, -2.5f), new Vector3(.8f, 1.1f, -7.3f) };
        private static readonly float[] Fovs = { 58, 60, 50, 60 };
        private static int shot = -1, nextFrame, lastFrame = -1;
        private static int startContacts, streetSplashes;
        private static double started;
        private static SoraDemoCore core;
        private static SoraWeather weather;
        private static bool ownsOutput;
        private static ScreenSpaceAmbientOcclusion disabledSsao;

        private static string OutputFolder()
        {
            int index = Array.IndexOf(Args, "-soraVisualOutput");
            return index >= 0 && index + 1 < Args.Length ? Path.GetFullPath(Args[index + 1]) :
                "Artifacts/VisualStyleAcceptance/capture";
        }

        [InitializeOnLoadMethod]
        private static void Bootstrap()
        {
            if (!Args.Contains("-soraVisualReview") && !Frontage) return;
            ownsOutput = SessionState.GetBool(Key, false);
            started = EditorApplication.timeSinceStartup;
            Application.logMessageReceived += Log;
            EditorApplication.update += Tick;
        }

        private static void Log(string message, string stack, LogType type)
        {
            // Unity 6000.3 Search startup can throw in a fresh worktree; retain evidence separately.
            if (stack.Contains("UnityEditor.Search.SearchDatabase") && !stack.Contains("Sora.AfterTheRain.Demo"))
            {
                if (ownsOutput)
                    File.AppendAllText(Path.Combine(Folder, "editor-search.txt"), message + "\n" + stack + "\n");
                return;
            }
            if (EditorApplication.isPlaying && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
                Fail(new InvalidOperationException(message + "\n" + stack));
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - started > 240) throw new TimeoutException("Visual capture timed out.");
                if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                if (!EditorApplication.isPlaying)
                {
                    if (SessionState.GetBool(Key, false)) return;
                    Directory.CreateDirectory(Folder);
                    if (Directory.EnumerateFiles(Folder).Any(path => Path.GetExtension(path) == ".png" || Path.GetExtension(path) == ".json" || Path.GetFileName(path) == "failure.txt"))
                        throw new IOException("Choose a fresh capture folder; existing evidence must not be overwritten.");
                    ownsOutput = true;
                    if (Args.Contains("-soraVisualPrepare")) SoraWeatherSetup.Prepare();
                    EditorSceneManager.OpenScene(SoraDevAutomation.DemoScene);
                    SessionState.SetBool(Key, true);
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (lastFrame == Time.frameCount) return;
                lastFrame = Time.frameCount;
                Time.captureDeltaTime = 1f / 30;
                if (Walk && shot == Positions.Length)
                {
                    CaptureWalk();
                    return;
                }
                if (shot >= 0)
                    foreach (var twin in core.Characters)
                        twin.GetComponentInChildren<SoraCharacterMotion>().Tick(0, true, 0, false, 0, true, 1f / 30);
                if (Time.frameCount < 180 || Time.frameCount < nextFrame) return;
                if (shot < 0)
                {
                    core = SoraDemoCore.Instance;
                    weather = UnityEngine.Object.FindFirstObjectByType<SoraWeather>();
                    if (core == null || core.Characters.Count != 2 || weather == null || Camera.main == null)
                        throw new InvalidOperationException("Store, weather, camera and both twins required.");
                    core.SelectCharacterModel(0, "RenNTR");
                    core.SelectCharacterModel(1, "ShinanoClothNTR");
                    core.SetModelSelectionOpen(false);
                    if (core.Characters[0].ModelId != "RenNTR" || core.Characters[1].ModelId != "ShinanoClothNTR")
                        throw new InvalidOperationException("Ren and Shinano Cloth required for store review.");
                    core.enabled = false;
                    foreach (var twin in core.Characters)
                    {
                        twin.enabled = false;
                        twin.ResetMotion();
                        var animator = twin.GetComponentInChildren<Animator>();
                        animator.Play("Locomotion", 0, .25f);
                        animator.Update(0);
                        animator.speed = 0;
                    }
                    var boundary = UnityEngine.Object.FindFirstObjectByType<SoraCityBoundaryGuard>();
                    if (boundary != null) boundary.enabled = false;
                    Camera.main.GetComponent<SoraThirdPersonCamera>().enabled = false;
                    if (Args.Contains("-soraVisualFxaa"))
                        Camera.main.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                    if (Args.Contains("-soraVisualNoContact"))
                    {
                        foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                            light.shadows = LightShadows.None;
                        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/SORA/Settings/SoraRenderer.asset");
                        if (renderer != null)
                        {
                            disabledSsao = renderer.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault(f => f != null && f.isActive);
                            if (disabledSsao != null) disabledSsao.SetActive(false);
                        }
                    }
                    Time.captureDeltaTime = 1f / 30;
                    weather.Rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    weather.Rain.useAutoRandomSeed = false;
                    weather.Rain.randomSeed = 16112026;
                    weather.Rain.Play();
                    shot = 0;
                    SetShot();
                    return;
                }
                string id = Frontage ? FrontageShots[shot] : "C" + (shot + 1).ToString("D2");
                SoraWeatherReview.Capture(id, 1920, 1080, Folder);
                WriteMetadata(id);
                if (++shot < (Frontage ? FrontageShots.Length : Positions.Length)) SetShot();
                else if (Walk)
                {
                    string walk = Path.Combine(Folder, "Walk");
                    if (Directory.Exists(walk)) throw new IOException("Walk output already exists.");
                    Directory.CreateDirectory(walk);
                    core.State.activeIndex = 1;
                    Place(core.Characters[0], new Vector3(-4.85f, 0, -1.35f), 180);
                    Place(core.ActiveCharacter, new Vector3(-6.4f, 0, -14.9f), 45);
                    core.ActiveCharacter.GetComponentInChildren<Animator>().speed = 1;
                    var follow = Camera.main.GetComponent<SoraThirdPersonCamera>();
                    follow.SetTarget(core.ActiveCharacter.transform);
                    follow.enabled = true;
                    nextFrame = Time.frameCount + 60;
                }
                else
                {
                    if (Frontage) VerifyFrontage();
                    Debug.Log("SORA VISUAL REVIEW: 1920x1080 camera captures with metadata complete.");
                    Finish(0);
                }
            }
            catch (Exception error) { Fail(error); }
        }

        private static void CaptureWalk()
        {
            var twin = core.ActiveCharacter;
            int frame = Time.frameCount - nextFrame;
            if (frame >= 0)
            {
                var umbrella = twin.GetComponentInChildren<SoraCharacterUmbrella>();
                if (frame == 0 && (umbrella == null || umbrella.OpenAmount < .95f))
                    throw new InvalidOperationException("Umbrella did not open before the walk.");
                int splashes = weather.Surfaces.FootstepSplashes;
                if (frame == 0)
                {
                    startContacts = twin.GetComponentInChildren<SoraCharacterMotion>().FootstepCount;
                    streetSplashes = splashes;
                }
                // The scripted route leaves the exposed road for the covered apron after 8 seconds.
                if (frame == 240)
                {
                    int contacts = twin.GetComponentInChildren<SoraCharacterMotion>().FootstepCount - startContacts;
                    if (contacts < 2 || splashes - streetSplashes != contacts)
                        throw new InvalidOperationException($"Wet road produced {splashes - streetSplashes} splashes for {contacts} steps.");
                    Debug.Log($"SORA RAIN WALK: {contacts} wet road steps, one splash per contact.");
                    streetSplashes = splashes;
                }
                if (frame == 420)
                {
                    if (splashes != streetSplashes)
                        throw new InvalidOperationException("Footsteps splashed on the covered apron or in the shop.");
                    if (umbrella == null || umbrella.OpenAmount > .05f ||
                        Vector3.Distance(twin.transform.position, new Vector3(-2.5f, 0, -3.15f)) > .3f)
                        throw new InvalidOperationException("Walk failed to reach the counter with a folded umbrella.");
                    Debug.Log($"SORA RAIN WALK: {frame} frames at 30 fps, counter reached at {twin.transform.position}.");
                    Finish(0);
                    return;
                }
                SoraWeatherReview.Capture($"Walk/{frame:D3}", 1280, 720, Folder);
            }
            // Use the normal Move, IK, shelter and follow-camera code. Only the input is scripted.
            Vector3 direction = frame < 0 ? Vector3.zero :
                frame < 217 ? (Vector3.forward + Vector3.right).normalized :
                frame < 345 ? Vector3.forward : frame < 405 ? Vector3.left : Vector3.zero;
            twin.Move(direction, 1.25f, false, 0, 1f / 30);
        }

        private static void SetShot()
        {
            var camera = Camera.main;
            if (Frontage)
            {
                camera.fieldOfView = shot == 4 ? 52 : 58;
                camera.transform.position = shot == 3 ? new Vector3(.2f, 1.6f, -4.75f) :
                    shot == 4 ? new Vector3(3.1f, 1.21f, -10.6f) : new Vector3(2.2f, 1.7f, -14f);
                camera.transform.LookAt(shot == 3 ? new Vector3(-.7f, 1.25f, 2.8f) :
                    shot == 4 ? new Vector3(.45f, .25f, -6.6f) : new Vector3(.15f, 1.45f, -5.5f));
                weather.Restore(new SoraWeatherState { kind = shot == 1 || shot == 4 ? SoraWeatherKind.HeavyRain : SoraWeatherKind.Clear,
                    rain = shot == 1 || shot == 4 ? 1 : 0, wetness = shot == 0 ? 0 : shot == 3 ? .25f : 1,
                    puddles = shot == 0 || shot == 3 ? 0 : .9f, automaticCycle = false });
                Place(core.Characters[0], shot == 3 ? new Vector3(-1.9f, 0, -1) : new Vector3(-1.8f, .1f, -6.58f), 180);
                Place(core.Characters[1], shot == 3 ? new Vector3(.8f, 0, .3f) : new Vector3(1.15f, 0, -8.8f), 210);
                nextFrame = Time.frameCount + 70;
                return;
            }
            camera.fieldOfView = Fovs[shot];
            camera.transform.position = Positions[shot];
            camera.transform.LookAt(Targets[shot]);
            // Same environment and poses for every A/B. Only C04 explicitly carries an umbrella.
            weather.Restore(new SoraWeatherState { kind = SoraWeatherKind.HeavyRain, rain = 1,
                wetness = 1, puddles = .9f, automaticCycle = false });
            bool inside = shot == 1 || shot == 2;
            Place(core.Characters[0], shot == 1 ? new Vector3(-.8f, 0, -1) : inside ? new Vector3(-4.85f, 0, -1.35f) : new Vector3(-2.4f, 0, -6.9f), shot == 1 ? 0 : 180);
            Place(core.Characters[1], shot == 1 ? new Vector3(.7f, 0, .2f) : inside ? new Vector3(-3.25f, 0, -3.65f) : new Vector3(.8f, 0, -8.2f), shot == 1 ? 0 : inside ? 330 : 210);
            core.Characters[1].SetUmbrellaCarried(shot == 3);
            if (shot == 3)
            {
                var animator = core.Characters[1].GetComponentInChildren<Animator>();
                animator.Play("UmbrellaHold", animator.GetLayerIndex("Umbrella"), 0);
            }
            nextFrame = Time.frameCount + 90;
        }

        private static void Place(SoraDemoCharacter twin, Vector3 position, float yaw)
        {
            var controller = twin.GetComponent<CharacterController>();
            controller.enabled = false;
            twin.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private static void VerifyFrontage()
        {
            var sheltered = new Vector3(0, 0, -6.5f);
            var exposed = new Vector3(0, 0, -7.28f);
            if (!weather.IsSheltered(sheltered + Vector3.up) || weather.IsSheltered(exposed + Vector3.up) ||
                SoraWetSurfaces.TryGround(sheltered, out _) || weather.Surfaces.EmitSplash(sheltered) ||
                !SoraWetSurfaces.TryGround(exposed, out var hit) || !hit.collider.name.StartsWith("SIDEWALK/SORA MART"))
                throw new InvalidOperationException("SORA frontage paving or shelter check failed.");
            foreach (var twin in core.Characters)
            {
                Vector3 before = twin.transform.position;
                float yaw = twin.transform.eulerAngles.y;
                Place(twin, new Vector3(0, 0, -9.5f), 0);
                var controller = twin.GetComponent<CharacterController>();
                foreach (int direction in new[] { 1, -1 })
                {
                    for (int i = 0; i < 130; i++)
                        controller.Move(new Vector3(0, -.015f, direction * .05f));
                    float target = direction == 1 ? -3 : -9.5f;
                    if (Mathf.Abs(twin.transform.position.z - target) > .22f)
                        throw new InvalidOperationException(twin.name + " blocked at the SORA MART entrance.");
                }
                Place(twin, before, yaw);
            }
            Debug.Log("SORA FRONTAGE CHECK: sheltered and exposed paving verified, both twins crossed in and out.");
        }

        private static void WriteMetadata(string id)
        {
            var profile = weather.GetComponent<Volume>().sharedProfile;
            profile.TryGet(out ColorAdjustments color);
            profile.TryGet(out Bloom bloom);
            profile.TryGet(out Tonemapping tone);
            var camera = Camera.main;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/SORA/Settings/SoraRenderer.asset");
            var ssao = renderer != null ? renderer.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault(f => f != null) : null;
            float ssaoIntensity = 0f, ssaoRadius = 0f, ssaoDirect = 0f;
            if (ssao != null)
            {
                var ssaoSettings = new SerializedObject(ssao).FindProperty("m_Settings");
                if (ssaoSettings != null)
                {
                    ssaoIntensity = ssaoSettings.FindPropertyRelative("Intensity").floatValue;
                    ssaoRadius = ssaoSettings.FindPropertyRelative("Radius").floatValue;
                    ssaoDirect = ssaoSettings.FindPropertyRelative("DirectLightingStrength").floatValue;
                }
            }
            var metadata = new CaptureMetadata {
                id = id, unity = Application.unityVersion, gpu = SystemInfo.graphicsDeviceName,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(), colorSpace = QualitySettings.activeColorSpace.ToString(),
                antiAliasing = camera.GetUniversalAdditionalCameraData().antialiasing.ToString(),
                position = camera.transform.position, rotation = camera.transform.eulerAngles, fov = camera.fieldOfView,
                width = 1920, height = 1080, frame = Time.frameCount, weather = weather.State.Copy(),
                ambientMode = RenderSettings.ambientMode.ToString(), sky = RenderSettings.ambientSkyColor,
                equator = RenderSettings.ambientEquatorColor, ground = RenderSettings.ambientGroundColor,
                fog = RenderSettings.fogColor, fogDensity = RenderSettings.fogDensity,
                exposure = color.postExposure.value, contrast = color.contrast.value, saturation = color.saturation.value,
                bloom = bloom.intensity.value, bloomThreshold = bloom.threshold.value, tonemapping = tone.mode.value.ToString(),
                softShadows = urp != null && urp.supportsSoftShadows,
                additionalLightShadows = urp != null && urp.supportsAdditionalLightShadows,
                shadowDistance = urp != null ? urp.shadowDistance : 0f,
                ssaoEnabled = ssao != null && ssao.isActive,
                ssaoIntensity = ssaoIntensity, ssaoRadius = ssaoRadius, ssaoDirectStrength = ssaoDirect,
                privateCity = Resources.Load<GameObject>(SoraCityRuntimeWorld.PrivateV03Path) != null,
                models = core.Characters.Select(c => c.ModelId).ToArray(),
                characters = core.Characters.Select(c => c.transform.position).ToArray(),
                umbrellas = core.Characters.Select(c => c.HasUmbrella).ToArray(),
                lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Select(l => new Lamp {
                    name = l.name, position = l.transform.position, color = l.color, intensity = l.intensity, range = l.range,
                    shadows = l.shadows.ToString() }).ToArray()
            };
            File.WriteAllText(Path.Combine(Folder, id + ".json"), JsonUtility.ToJson(metadata, true));
        }

        private static void Fail(Exception error)
        {
            if (ownsOutput)
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, "failure.txt"), error.ToString());
            }
            Application.logMessageReceived -= Log;
            Debug.LogException(error);
            Finish(1);
        }

        private static void Finish(int code)
        {
            if (disabledSsao != null)
            {
                disabledSsao.SetActive(true);
                disabledSsao = null;
            }
            Time.captureDeltaTime = 0;
            SessionState.EraseBool(Key);
            EditorApplication.Exit(code);
        }

        [Serializable] private class Lamp { public string name, shadows; public Vector3 position; public Color color; public float intensity, range; }
        [Serializable] private class CaptureMetadata
        {
            public string id, unity, gpu, graphicsApi, colorSpace, antiAliasing, ambientMode, tonemapping;
            public string[] models;
            public Vector3 position, rotation;
            public Vector3[] characters;
            public bool[] umbrellas;
            public Color sky, equator, ground, fog;
            public float fov, fogDensity, exposure, contrast, saturation, bloom, bloomThreshold;
            public float shadowDistance, ssaoIntensity, ssaoRadius, ssaoDirectStrength;
            public int width, height, frame;
            public bool privateCity, softShadows, additionalLightShadows, ssaoEnabled;
            public SoraWeatherState weather;
            public Lamp[] lights;
        }
    }
}
#endif

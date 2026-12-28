using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Sora.AfterTheRain.Demo
{
    public sealed class SoraAlleySky : MonoBehaviour
    {
        private Camera view;
        private SoraWeather weather;
        private Light key;
        private Material sky, oldSky;
        private RenderTexture panorama, meter;
        private Color oldSkyLight, oldEquator, oldGround, oldFog;
        private VolumeProfile profile;
        private ColorAdjustments grade;
        private float lastStorm = -1, targetEV, nextReading;
        private bool pending;

        public static void Create(Transform world, SoraWeather weather)
        {
            if (!Application.isPlaying || weather == null || !SystemInfo.supports3DTextures ||
                !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)) return;
            var camera = Camera.main;
            if (camera == null || camera.TryGetComponent<SoraAlleySky>(out _)) return;
            var clouds = Resources.Load<Shader>("Alley/AlleyClouds");
            var background = Resources.Load<Shader>("Alley/AlleySky");
            if (clouds == null || !clouds.isSupported || background == null || !background.isSupported)
            {
                Debug.LogWarning("SORA: alley sky shaders unavailable. Keeping city lighting.");
                return;
            }

            var sky = camera.gameObject.AddComponent<SoraAlleySky>();
            sky.view = camera;
            sky.weather = weather;
            sky.Initialize(world, clouds, background);
        }

        private void Initialize(Transform world, Shader clouds, Shader background)
        {
            panorama = new RenderTexture(2560, 672, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "SORA HDR sunset", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp
            };
            Bake(clouds);
            oldSky = RenderSettings.skybox;
            oldSkyLight = RenderSettings.ambientSkyColor;
            oldEquator = RenderSettings.ambientEquatorColor;
            oldGround = RenderSettings.ambientGroundColor;
            oldFog = RenderSettings.fogColor;
            sky = new Material(background) { name = "SORA dusk", mainTexture = panorama };
            RenderSettings.skybox = sky;
            view.clearFlags = CameraClearFlags.Skybox;
            view.allowHDR = true;
            var probe = weather.Surfaces.GetComponentInChildren<ReflectionProbe>();
            if (probe != null) probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            foreach (var light in world.GetComponentsInChildren<Light>())
            {
                if (light.type != LightType.Directional || light.name != "City night fill") continue;
                key = light;
                key.transform.rotation = Quaternion.LookRotation(new Vector3(-46, -18, -16));
                break;
            }
            UpdateLight();
            DynamicGI.UpdateEnvironment();

            // Weather owns NightVolume. Keep the lens overrides on this camera's runtime profile.
            var volume = gameObject.AddComponent<Volume>();
            volume.priority = 2;
            profile = volume.profile;
            profile.Add<FilmGrain>().intensity.Override(.13f);
            profile.Add<LensDistortion>().intensity.Override(-.082f);
            grade = profile.Add<ColorAdjustments>();
            grade.saturation.Override(4);
            grade.postExposure.Override(targetEV = .45f);
            if (!SystemInfo.supportsAsyncGPUReadback) return;
            meter = new RenderTexture(24, 16, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            CameraCaptureBridge.AddCaptureAction(view, Meter);
        }

        private void Bake(Shader clouds)
        {
            // Match the upper byte of rng(3087) in Three.js without changing Unity's random state.
            var bytes = new byte[64 * 64 * 64];
            uint seed = 3087;
            for (int i = 0; i < bytes.Length; i++)
            {
                seed = unchecked(1664525u * seed + 1013904223u);
                bytes[i] = (byte)(seed >> 24);
            }
            var noise = new Texture3D(64, 64, 64, TextureFormat.R8, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            noise.SetPixelData(bytes, 0);
            noise.Apply(false, true);
            var bake = new Material(clouds);
            bake.SetTexture("_CloudNoise", noise);
            var active = RenderTexture.active;
            try { Graphics.Blit(Texture2D.blackTexture, panorama, bake); }
            finally
            {
                RenderTexture.active = active;
                Destroy(bake);
                Destroy(noise);
            }
        }

        private void UpdateLight()
        {
            var state = weather.State;
            float storm = Mathf.Max(Mathf.SmoothStep(0, 1, state.rain), .18f * (1 - state.wetness));
            if (Mathf.Abs(lastStorm - storm) < .002f) return;
            lastStorm = storm;
            sky.SetFloat("_Storm", storm);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.46f, .57f, .78f), new Color(.27f, .39f, .68f), storm);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.38f, .39f, .47f), new Color(.29f, .33f, .43f), storm);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.26f, .25f, .31f), new Color(.21f, .23f, .31f), storm);
            RenderSettings.fogColor = Color.Lerp(new Color(.47f, .53f, .67f), new Color(.095f, .15f, .27f), storm);
            if (key == null) return;
            key.color = Color.Lerp(new Color(1, .68f, .46f), new Color(.49f, .62f, 1), storm);
            key.intensity = Mathf.Lerp(.89f, .57f, storm);
        }

        private void LateUpdate()
        {
            if (weather == null || sky == null) return;
            if (!panorama.IsCreated()) Bake(Resources.Load<Shader>("Alley/AlleyClouds"));
            UpdateLight();
            grade.postExposure.value = Mathf.Lerp(grade.postExposure.value, targetEV, 1 - Mathf.Exp(-2 * Time.unscaledDeltaTime));
        }

        // Meter the main view after tone mapping, never the auxiliary reflection camera.
        private void Meter(RenderTargetIdentifier source, CommandBuffer commands)
        {
            if (pending || Time.unscaledTime < nextReading || meter == null) return;
            pending = true;
            nextReading = Time.unscaledTime + .25f;
            commands.Blit(source, meter);
            commands.RequestAsyncReadback(meter, 0, TextureFormat.RGBA32, ReadLight);
        }

        private void ReadLight(AsyncGPUReadbackRequest request)
        {
            pending = false;
            if (this == null || grade == null || request.hasError) return;
            var pixels = request.GetData<Color32>();
            float sum = 0;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            foreach (var c in pixels)
            {
                float luminance = (.213f * c.r + .715f * c.g + .072f * c.b) / 255;
                sum += linear ? Mathf.LinearToGammaSpace(luminance) : luminance;
            }
            float measured = Mathf.Max(.08f, sum / pixels.Length);
            targetEV = Mathf.Clamp(grade.postExposure.value + Mathf.Log(.35f / measured, 2), -.4f, .7f);
        }

        private void OnDestroy()
        {
            if (meter != null)
            {
                CameraCaptureBridge.RemoveCaptureAction(view, Meter);
                Destroy(meter);
            }
            if (profile != null)
            {
                foreach (var component in profile.components) Destroy(component);
                Destroy(profile);
            }
            if (sky != null && RenderSettings.skybox == sky)
            {
                RenderSettings.skybox = oldSky;
                RenderSettings.ambientSkyColor = oldSkyLight;
                RenderSettings.ambientEquatorColor = oldEquator;
                RenderSettings.ambientGroundColor = oldGround;
                RenderSettings.fogColor = oldFog;
            }
            if (sky != null) Destroy(sky);
            if (panorama != null) Destroy(panorama);
        }
    }
}

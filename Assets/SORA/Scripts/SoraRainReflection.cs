using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Sora.AfterTheRain.Demo
{
    [DefaultExecutionOrder(100)]
    public sealed class SoraRainReflection : MonoBehaviour
    {
        internal const int DetailVisualLayer = 7;
        public static readonly Vector3 StorefrontRoad = new Vector3(0, 0, -13);
        private static readonly int PlaneId = Shader.PropertyToID("_SoraRainReflectionPlane");
        private static readonly int MatrixId = Shader.PropertyToID("_SoraRainReflectionVP");
        private static readonly int TextureId = Shader.PropertyToID("_SoraRainReflection");
        private readonly UniversalRenderPipeline.SingleCameraRequest request = new();
        private SoraWeather weather;
        private Camera source, mirror;
        private ParticleSystemRenderer rainRenderer;
        private RenderTexture image;
        private float planeY, renderAt;
        private int lastRenderFrame = -10;
        private bool visible;

        public void Initialize(SoraWeather controller, Camera camera, float groundY)
        {
            weather = controller;
            source = camera;
            rainRenderer = weather.Rain.GetComponent<ParticleSystemRenderer>();
            planeY = groundY;
        }

        private void LateUpdate()
        {
            if (source == null || weather == null || Mathf.Max(weather.State.wetness, weather.State.puddles) < .02f ||
                source.transform.position.y <= planeY + .15f)
            {
                SetVisible(false);
                return;
            }

            // Both road grids are level within 1 cm. The wet mesh follows the active twin.
            if (source.transform.position.y > planeY + 25 || source.transform.forward.y > .8f)
            {
                SetVisible(false);
                return;
            }
            if (visible)
            {
                bool slowFrame = Time.unscaledDeltaTime > 0.028f;
                int minFrameGap = slowFrame ? 4 : 3;
                if (Time.frameCount - lastRenderFrame < minFrameGap || Time.unscaledTime < renderAt) return;
                if (weather.Surfaces != null && weather.Surfaces.IsUpdatingThisFrame) return;
            }

            if (mirror == null)
            {
                var rig = new GameObject("SORA street reflection camera");
                rig.transform.SetParent(transform, false);
                mirror = rig.AddComponent<Camera>();
                mirror.enabled = false;
                var options = mirror.GetUniversalAdditionalCameraData();
                options.renderShadows = false;
                options.renderPostProcessing = false;
                options.requiresDepthOption = CameraOverrideOption.Off;
                options.requiresColorOption = CameraOverrideOption.Off;
                if (UniversalRenderPipeline.asset != null && UniversalRenderPipeline.asset.rendererDataList.Length > 1)
                    options.SetRenderer(1);
            }
            if (!RenderPipeline.SupportsRenderRequest(mirror, request)) return;

            // Keep window frames legible on rippled asphalt while capping the extra pass to reduce GPU cost.
            int width = Mathf.Clamp(source.pixelWidth / 4, 320, 480);
            int height = Mathf.Clamp(Mathf.RoundToInt(width / source.aspect), 16, 480);
            if (image == null || image.width != width || image.height != height)
            {
                if (image != null) Destroy(image);
                image = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR)
                {
                    name = "SORA wet road reflection",
                    useMipMap = true,
                    autoGenerateMips = false,
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
            }

            mirror.CopyFrom(source);
            mirror.enabled = false;
            mirror.cameraType = CameraType.Reflection;
            mirror.allowMSAA = false;
            mirror.useOcclusionCulling = false;
            mirror.cullingMask = source.cullingMask & ~((1 << 4) | (1 << 5) | (1 << DetailVisualLayer));
            mirror.farClipPlane = Mathf.Min(source.farClipPlane, 32f);
            mirror.aspect = source.aspect;
            mirror.ResetProjectionMatrix();
            Matrix4x4 reflection = Matrix4x4.identity;
            reflection.m11 = -1;
            reflection.m13 = 2 * planeY;
            Transform pose = source.transform;
            mirror.transform.SetPositionAndRotation(reflection.MultiplyPoint3x4(pose.position),
                Quaternion.LookRotation(reflection.MultiplyVector(pose.forward), reflection.MultiplyVector(pose.up)));
            Matrix4x4 view = source.worldToCameraMatrix * reflection;
            mirror.worldToCameraMatrix = view;

            // Clip the road itself and surfaces below it out of the mirrored camera.
            Vector3 point = view.MultiplyPoint3x4(new Vector3(0, planeY + .018f, 0));
            Vector3 normal = view.MultiplyVector(Vector3.up).normalized;
            mirror.projectionMatrix = mirror.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(normal, point)));
            request.destination = image;
            bool previousCulling = GL.invertCulling;
            bool previousRain = rainRenderer.forceRenderingOff;
            try
            {
                GL.invertCulling = !previousCulling;
                rainRenderer.forceRenderingOff = true;
                RenderPipeline.SubmitRenderRequest(mirror, request);
            }
            finally
            {
                rainRenderer.forceRenderingOff = previousRain;
                GL.invertCulling = previousCulling;
            }
            image.GenerateMips();
            Shader.SetGlobalTexture(TextureId, image);
            Shader.SetGlobalMatrix(MatrixId, GL.GetGPUProjectionMatrix(mirror.projectionMatrix, true) * view);
            SetVisible(true);
            lastRenderFrame = Time.frameCount;
            renderAt = Time.unscaledTime + (Time.unscaledDeltaTime > 0.028f ? 1f / 12f : 1f / 16f);
        }

        private void SetVisible(bool value)
        {
            if (value == visible) return;
            visible = value;
            Shader.SetGlobalVector(PlaneId, new Vector4(planeY, value ? 1 : 0, 0, 0));
        }

        private void OnDisable() => SetVisible(false);

        private void OnDestroy()
        {
            if (image != null)
            {
                Shader.SetGlobalTexture(TextureId, Texture2D.blackTexture);
                Destroy(image);
            }
            if (mirror != null) Destroy(mirror.gameObject);
        }
    }
}

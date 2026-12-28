using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sora.AfterTheRain.Demo
{
    public sealed class SoraWetSurfaces : MonoBehaviour
    {
        private const int Side = 31;
        private const float Cell = 1.6f;
        private const int Refinement = 16;
        private const float SampleSize = Cell / Refinement;
        private const int SamplesPerSide = Side * Refinement;
        private const float GridRadius = Cell * Side * .5f;
        private static readonly RaycastHit[] groundHits = new RaycastHit[32];
        public int GroundTiles { get; private set; }
        public int FootstepSplashes { get; private set; }
        public ParticleSystem Splash { get; private set; }
        internal bool IsUpdatingThisFrame { get; private set; }
        private struct GroundSample { public bool ok; public RaycastHit hit; }
        private SoraDemoCore core;
        private SoraWeather weather;
        private Mesh mesh;
        private Material surfaceMaterial, splashMaterial;
        private ParticleSystem footSpray;
        // ponytail: keep four overlapping impacts for the twins. Match the shader array if adding a crowd.
        private readonly Vector4[] impacts = new Vector4[4];
        private readonly System.Random sprayRandom = new System.Random(42);
        private ReflectionProbe probe;
        private Collider apron;
        private float canopyEdge;
        private Vector4 drain;
        private readonly List<Vector3> vertices = new List<Vector3>(Side * Side * 4);
        private readonly List<int> triangles = new List<int>(Side * Side * 6);
        private readonly List<Vector3> normals = new List<Vector3>(Side * Side * 4);
        private readonly List<Vector2> exposure = new List<Vector2>(Side * Side * 4);
        private Vector3 anchor = new Vector3(float.MaxValue, 0, 0), buildingAt;
        private bool[] wetMask = new bool[SamplesPerSide * SamplesPerSide];
        private bool[] pendingMask = new bool[SamplesPerSide * SamplesPerSide];
        private Vector3 meshAt;
        private int cursor = Side * Side;
        private bool captured;
        private float nextProbe;
        private Texture2D noise;
        private AudioClip[] waterSteps, groundSteps, metalSteps;
        private readonly AudioSource[] feet = new AudioSource[2];
        private readonly Vector3[] lastStep = new Vector3[2];
        private readonly float[] stride = new float[2];

        public void Initialize(SoraDemoCore owner, SoraWeather controller)
        {
            core = owner;
            weather = controller;
            gameObject.layer = 4;
            mesh = new Mesh { name = "SORA outdoor wet surface patches" };
            mesh.MarkDynamic();
            mesh.indexFormat = IndexFormat.UInt32;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            var material = Resources.Load<Material>("Weather/Puddle");
            if (material != null) renderer.sharedMaterial = surfaceMaterial = new Material(material);
            else { renderer.enabled = false; Debug.LogError("SORA WEATHER: Weather/Puddle material missing; run weather setup."); }
            var store = transform.parent?.Find(SoraMartVisuals.RootName);
            var frontage = store == null ? null : store.Find(SoraMartVisuals.FrontageName);
            if (frontage != null)
            {
                foreach (var collider in frontage.GetComponentsInChildren<MeshCollider>())
                    if (collider.name == SoraMartVisuals.PaversName)
                        apron = collider;
                canopyEdge = store.Find(SoraMartVisuals.CanopyName).GetComponent<BoxCollider>().bounds.min.z;
                if (apron != null)
                {
                    Bounds bounds = apron.bounds;
                    drain = new Vector4(bounds.min.x, bounds.max.x, bounds.min.z - .27f, 1);
                    if (surfaceMaterial != null) surfaceMaterial.SetVector("_SoraMartDrain", drain);
                }
            }
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            noise = Resources.Load<Texture2D>("Weather/detail");
            waterSteps = Clips("step_water", 3);
            groundSteps = Clips("step_concrete", 4);
            metalSteps = Clips("step_metal", 3);
            for (int i = 0; i < owner.Characters.Count && i < feet.Length; i++)
            {
                feet[i] = owner.Characters[i].gameObject.AddComponent<AudioSource>();
                feet[i].playOnAwake = false;
                feet[i].spatialBlend = 1;
                feet[i].minDistance = 1;
                feet[i].maxDistance = 14;
                feet[i].dopplerLevel = 0;
                feet[i].volume = .18f;
                lastStep[i] = owner.Characters[i].transform.position;
            }
            var probeObject = new GameObject("SORA Storefront Weather Reflection");
            probeObject.transform.SetParent(transform, false);
            probeObject.transform.position = new Vector3(0, 1.8f, -8);
            probe = probeObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = 64;
            probe.size = new Vector3(45, 18, 45);
            probe.boxProjection = true;
            probe.cullingMask = ~((1 << 4) | (1 << SoraRainReflection.DetailVisualLayer));
            probe.farClipPlane = 45f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(.035f, .055f, .09f);
            if (Camera.main != null && TryGround(SoraRainReflection.StorefrontRoad, out var road))
                gameObject.AddComponent<SoraRainReflection>().Initialize(controller, Camera.main, road.point.y);
            var splashObject = new GameObject("SORA Rain Ground Splashes") { layer = 4 };
            splashObject.transform.SetParent(transform, false);
            Splash = splashObject.AddComponent<ParticleSystem>();
            Splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = Splash.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 128;
            main.startLifetime = .28f;
            main.startSpeed = .35f;
            main.startSize = new ParticleSystem.MinMaxCurve(.06f, .13f);
            main.startColor = new Color(.68f, .78f, .9f, .5f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = .15f;
            var fade = Splash.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
            var emission = Splash.emission;
            emission.enabled = false;
            var shape = Splash.shape;
            shape.enabled = false;
            var splashRenderer = splashObject.GetComponent<ParticleSystemRenderer>();
            var splashSource = Resources.Load<Material>("Weather/Splash");
            splashRenderer.sharedMaterial = splashSource;
            splashRenderer.shadowCastingMode = ShadowCastingMode.Off;
            // Separate gravity and budget so ordinary rain cannot crowd out a footfall.
            footSpray = Instantiate(Splash, transform);
            footSpray.name = "SORA Footstep Spray";
            if (splashSource != null)
            {
                splashMaterial = new Material(splashSource);
                splashMaterial.SetFloat("_Splash", 2);
                footSpray.GetComponent<ParticleSystemRenderer>().sharedMaterial = splashMaterial;
            }
            var spray = footSpray.main;
            spray.gravityModifier = 1;
            spray.startColor = new Color(.82f, .93f, 1, 1);
        }

        private static AudioClip[] Clips(string name, int count)
        {
            var clips = new AudioClip[count];
            for (int i = 0; i < count; i++) clips[i] = Resources.Load<AudioClip>("Weather/" + name + "-v" + i);
            return clips;
        }

        private bool TryWetGround(Vector3 position, out RaycastHit ground)
        {
            ground = default;
            return weather != null && weather.State.puddles > .02f && HasWetPatch(position) &&
                TryGround(position, out ground) && ground.collider != apron;
        }

        public bool IsPuddle(Vector3 position) => TryWetGround(position, out _) && InPool(position);

        private bool InPool(Vector3 position)
        {
            if (noise == null || !noise.isReadable) return false;
            float sample = noise.GetPixelBilinear(position.x * .065f, position.z * .065f).r * .7f +
                noise.GetPixelBilinear(position.x * .19f + .37f, position.z * .19f + .37f).r * .3f;
            float verge = Mathf.Min(position.x - drain.x, drain.y - position.x);
            float runoff = drain.w * Mathf.SmoothStep(0, 1, verge / .6f) *
                Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.06f, .95f, Mathf.Abs(position.z - drain.z)));
            return sample > .67f - weather.State.puddles * .18f - .085f * runoff;
        }

        private void Footsteps()
        {
            // ponytail: unanimated blockouts use distance; rigged models emit clip contact events.
            for (int i = 0; i < core.Characters.Count && i < feet.Length; i++)
            {
                var twin = core.Characters[i];
                Vector3 position = twin.transform.position;
                Vector3 delta = position - lastStep[i];
                lastStep[i] = position;
                delta.y = 0;
                if (twin.HasAnimatedFootsteps) { stride[i] = 0; continue; }
                if (delta.sqrMagnitude > 25) { stride[i] = 0; continue; }
                if (!twin.GetComponent<CharacterController>().isGrounded) continue;
                stride[i] += delta.magnitude;
                if (stride[i] < 1.15f) continue;
                stride[i] %= 1.15f;
                PlayFootstep(twin, position, 1);
            }
        }

        public void PlayFootstep(SoraDemoCharacter twin, Vector3 position, float volume)
        {
            if (core == null || twin == null || !twin.GetComponent<CharacterController>().isGrounded) return;
            int index = core.Characters.IndexOf(twin);
            if (index < 0 || index >= feet.Length || feet[index] == null) return;
            bool water = TryWetGround(position, out var ground) && SplashFootstep(ground.point, volume);
            bool metal = !water && Physics.Raycast(position + Vector3.up * .3f, Vector3.down, out var hit, 1, 1,
                QueryTriggerInteraction.Ignore) && hit.collider.name.IndexOf("metal", StringComparison.OrdinalIgnoreCase) >= 0;
            var clips = water ? waterSteps : metal ? metalSteps : groundSteps;
            if (clips == null || clips.Length == 0) return;
            var clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null) feet[index].PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private bool SplashFootstep(Vector3 point, float volume)
        {
            // Match Puddle.shader's continuous film. Discrete pools still react after rain stops.
            var state = weather.State;
            float film = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, 1, state.wetness)) *
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.05f, .75f, state.puddles));
            float depth = InPool(point) ? Mathf.InverseLerp(.02f, .26f, state.puddles) : .7f * film;
            float force = depth * Mathf.Clamp(volume, 0, 1.25f);
            if (force < .06f) return false;
            impacts[FootstepSplashes % impacts.Length] = new Vector4(point.x, point.z, Time.time, force);
            if (surfaceMaterial != null) surfaceMaterial.SetVectorArray("_SoraFootsteps", impacts);
            FootstepSplashes++;

            if (!footSpray.isPlaying) footSpray.Play();
            int count = Mathf.RoundToInt(24 * force);
            for (int i = 0; i < count; i++)
            {
                float angle = (float)sprayRandom.NextDouble() * Mathf.PI * 2;
                var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float lift = .78f + (float)sprayRandom.NextDouble() * 1.45f * force;
                footSpray.Emit(new ParticleSystem.EmitParams {
                    position = point + radial * .065f + Vector3.up * .025f,
                    velocity = radial * (.55f + (float)sprayRandom.NextDouble() * force) + Vector3.up * lift,
                    startSize = .013f + (float)sprayRandom.NextDouble() * .022f,
                    startLifetime = 2 * lift / Mathf.Max(.1f, -Physics.gravity.y)
                }, 1);
            }
            return true;
        }

        public static bool TryGround(Vector3 near, out RaycastHit hit)
            => ProbeGround(near, out hit, null);

        private static bool ProbeGround(Vector3 near, out RaycastHit hit, Collider dampApron)
        {
            hit = default;
            int count = Physics.RaycastNonAlloc(new Vector3(near.x, near.y + 40, near.z), Vector3.down,
                groundHits, 44, SoraWeather.RainCollisionMask, QueryTriggerInteraction.Ignore);
            if (count == groundHits.Length) return false;
            float closest = float.MaxValue;
            RaycastHit dampHit = default;
            for (int i = 0; i < count; i++)
            {
                if (dampApron != null && groundHits[i].collider == dampApron) dampHit = groundHits[i];
                if (!(groundHits[i].collider is CharacterController) && groundHits[i].distance < closest)
                {
                    hit = groundHits[i];
                    closest = hit.distance;
                }
            }
            if (dampHit.collider != null && hit.collider != null && hit.collider.name == SoraMartVisuals.CanopyName)
                hit = dampHit;
            if (hit.collider == null || hit.normal.y < .98f || Mathf.Abs(hit.point.y - near.y) > .8f) return false;
            string name = hit.collider.name;
            return name.StartsWith("V03/ROAD_PBR/", StringComparison.Ordinal) || name.StartsWith("V03/SIDEWALK", StringComparison.Ordinal) ||
                name.StartsWith("ROAD/", StringComparison.Ordinal) || name.StartsWith("SIDEWALK/", StringComparison.Ordinal) ||
                name.StartsWith("V04/GROUND/", StringComparison.Ordinal) || name.StartsWith("V04/ENV/", StringComparison.Ordinal) ||
                name.StartsWith("OUTER_PATH/", StringComparison.Ordinal) || name.StartsWith("BLOCK_LAND/", StringComparison.Ordinal) ||
                name.IndexOf("asphalt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("sidewalk", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public void RefreshGround()
        {
            anchor = new Vector3(float.MaxValue, 0, 0);
            cursor = Side * Side;
        }

        private void LateUpdate()
        {
            IsUpdatingThisFrame = false;
            if (core == null || core.ActiveCharacter == null) return;
            Footsteps();
            Vector3 focus = core.ActiveCharacter.transform.position;
            Vector3 next = new Vector3(Mathf.Round(focus.x / (Cell * 4)) * Cell * 4, focus.y,
                Mathf.Round(focus.z / (Cell * 4)) * Cell * 4);
            Shader.SetGlobalVector("_SoraWetCenter", new Vector4(focus.x, focus.z, GridRadius - Cell * 3, 0));
            if (cursor >= Side * Side && (next - anchor).sqrMagnitude > Cell * Cell)
            {
                anchor = buildingAt = next;
                vertices.Clear(); triangles.Clear(); normals.Clear(); exposure.Clear();
                Array.Clear(pendingMask, 0, pendingMask.Length);
                cursor = 0;
            }
            if (cursor < Side * Side)
            {
                double budgetEnd = Time.realtimeSinceStartupAsDouble + 0.0012;
                int maxEnd = Mathf.Min(cursor + 24, Side * Side);
                int done = 0;
                while (cursor < maxEnd && (done == 0 || Time.realtimeSinceStartupAsDouble < budgetEnd))
                {
                    AddTile(cursor++);
                    done++;
                }
                if (cursor == Side * Side)
                {
                    IsUpdatingThisFrame = true;
                    mesh.Clear(); mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(1, exposure);
                    mesh.SetTriangles(triangles, 0);
                    mesh.RecalculateBounds();
                    (wetMask, pendingMask) = (pendingMask, wetMask);
                    meshAt = buildingAt;
                    GroundTiles = vertices.Count / 4;
                }
            }
            if (Application.isPlaying && cursor == Side * Side && (!captured || Time.time > nextProbe &&
                (probe.transform.position - focus).sqrMagnitude > 225 && !weather.IsSheltered(focus + Vector3.up)))
            {
                if (captured) probe.transform.position = focus + Vector3.up * 1.8f;
                IsUpdatingThisFrame = true;
                probe.RenderProbe();
                captured = true;
                nextProbe = Time.time + 15;
            }
        }

        private bool HasWetPatch(Vector3 position)
        {
            int x = Mathf.FloorToInt((position.x - meshAt.x + GridRadius) / SampleSize);
            int z = Mathf.FloorToInt((position.z - meshAt.z + GridRadius) / SampleSize);
            return (uint)x < SamplesPerSide && (uint)z < SamplesPerSide && wetMask[z * SamplesPerSide + x];
        }

        private GroundSample ProbeSample(Vector3 near)
        {
            GroundSample sample;
            sample.ok = ProbeGround(near, out sample.hit, apron);
            return sample;
        }

        private void AddTile(int index)
        {
            int x = index % Side * Refinement;
            int z = index / Side * Refinement;
            float half = SampleSize * Refinement * .5f;
            Vector3 center = buildingAt + new Vector3(x * SampleSize + half - GridRadius, 0,
                z * SampleSize + half - GridRadius);
            GroundSample sw = ProbeSample(center + new Vector3(-half, 0, -half));
            GroundSample nw = ProbeSample(center + new Vector3(-half, 0, half));
            GroundSample ne = ProbeSample(center + new Vector3(half, 0, half));
            GroundSample se = ProbeSample(center + new Vector3(half, 0, -half));
            AddPatch(x, z, Refinement, sw, nw, ne, se);
        }

        private void AddPatch(int x, int z, int size, GroundSample sw, GroundSample nw, GroundSample ne, GroundSample se)
        {
            float half = SampleSize * size * .5f;
            Vector3 center = buildingAt + new Vector3(x * SampleSize + half - GridRadius, 0,
                z * SampleSize + half - GridRadius);
            GroundSample middle = ProbeSample(center);
            if (!middle.ok && !sw.ok && !nw.ok && !ne.ok && !se.ok) return;
            var hit = middle.hit;
            var a = sw.hit;
            var b = nw.hit;
            var c = ne.hit;
            var d = se.hit;
            bool paved = apron != null && hit.collider == apron;
            if (!middle.ok || !sw.ok || !nw.ok || !ne.ok || !se.ok ||
                apron != null && ((a.collider == apron) != paved || (b.collider == apron) != paved ||
                                   (c.collider == apron) != paved || (d.collider == apron) != paved) ||
                Mathf.Abs(a.point.y - hit.point.y) > .06f || Mathf.Abs(b.point.y - hit.point.y) > .06f ||
                Mathf.Abs(c.point.y - hit.point.y) > .06f || Mathf.Abs(d.point.y - hit.point.y) > .06f)
            {
                // ponytail: 10 cm leaves at mixed curb/roof edges. Author exact wet meshes for sub-centimeter drainage.
                if (size == 1) return;
                int split = size / 2;
                GroundSample s = ProbeSample(center + new Vector3(0, 0, -half));
                GroundSample n = ProbeSample(center + new Vector3(0, 0, half));
                GroundSample w = ProbeSample(center + new Vector3(-half, 0, 0));
                GroundSample e = ProbeSample(center + new Vector3(half, 0, 0));
                AddPatch(x, z, split, sw, w, middle, s);
                AddPatch(x, z + split, split, w, nw, n, middle);
                AddPatch(x + split, z + split, split, middle, n, ne, e);
                AddPatch(x + split, z, split, s, middle, e, se);
                return;
            }
            for (int row = z; row < z + size; row++)
                Array.Fill(pendingMask, true, row * SamplesPerSide + x, size);
            int start = vertices.Count;
            vertices.Add(a.point + Vector3.up * .004f);
            vertices.Add(b.point + Vector3.up * .004f);
            vertices.Add(c.point + Vector3.up * .004f);
            vertices.Add(d.point + Vector3.up * .004f);
            bool courtyard = !paved && hit.collider.name == "BLOCK_LAND/Courtyard";
            for (int i = 0; i < 4; i++)
            {
                normals.Add(Vector3.up);
                // The secondary UV marks the apron and its distance out from the canopy.
                exposure.Add(paved ? new Vector2(canopyEdge - vertices[start + i].z, 1) :
                    courtyard ? new Vector2(.37f, .65f) : Vector2.zero);
            }
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
        }

        public bool EmitSplash(Vector3 position)
        {
            if (Splash == null || weather == null || Mathf.Max(weather.State.wetness, weather.State.puddles) < .15f ||
                !HasWetPatch(position) || !TryGround(position, out var hit)) return false;
            if (!Splash.isPlaying) Splash.Play();
            Splash.Emit(new ParticleSystem.EmitParams { position = hit.point + Vector3.up * .035f,
                velocity = Vector3.up * .3f, startLifetime = .25f }, 1);
            return true;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (surfaceMaterial != null) Destroy(surfaceMaterial);
            if (splashMaterial != null) Destroy(splashMaterial);
        }
    }
}

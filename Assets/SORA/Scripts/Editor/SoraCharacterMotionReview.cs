#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sora.AfterTheRain.Demo.Editor
{
    public sealed class SoraCharacterMotionReview
    {
        static readonly bool NtrOnly = Environment.GetCommandLineArgs().Contains("-soraNtrReview");
        static readonly string Folder = (NtrOnly ? "Artifacts/NtrStreet/" : "Artifacts/UmbrellaMotion/") + "PlayMode-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        static readonly Vector3 Stage = new Vector3(500, 20, 500);
        private static SoraCharacterMotionReview instance;
        private readonly Stack<IEnumerator> tasks = new Stack<IEnumerator>();
        private float resumeAt;
        private int lastFrame = -1;
        private SoraDemoCore core;
        private SoraDemoCharacter focus;
        private Vector3 direction;
        private float speed, pivot, startedAt;
        private bool jump, running;
        private bool captureVideo;
        private int videoFrames;
        private readonly List<string> checks = new List<string>();
        private readonly List<ContactSample> contacts = new List<ContactSample>();
        private readonly List<UmbrellaSample> umbrellas = new List<UmbrellaSample>();
        private readonly List<string> errors = new List<string>();

        [InitializeOnLoadMethod]
        static void Bootstrap()
        {
            if (!NtrOnly && !Environment.GetCommandLineArgs().Contains("-soraMotionReview")) return;
            EditorApplication.update += StartReview;
        }

        static void StartReview()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!EditorApplication.isPlaying)
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    EditorSceneManager.OpenScene(SoraDevAutomation.DemoScene);
                    EditorApplication.EnterPlaymode();
                }
                return;
            }
            var core = SoraDemoCore.Instance;
            if (core == null || core.Characters.Count != 2) return;
            EditorApplication.update -= StartReview;
            instance = new SoraCharacterMotionReview();
            instance.tasks.Push(instance.Start());
            EditorApplication.update += RunTasks;
        }

        private static void RunTasks()
        {
            if (!EditorApplication.isPlaying || instance.lastFrame == Time.frameCount) return;
            instance.lastFrame = Time.frameCount;
            try
            {
                instance.Update();
                if (instance.captureVideo && instance.running && instance.focus != null && Time.frameCount % 2 == 0)
                    instance.Capture("Frames/" + (instance.videoFrames++).ToString("D4"));
                if (Time.time < instance.resumeAt) return;
                while (instance.tasks.Count > 0)
                {
                    var task = instance.tasks.Peek();
                    if (!task.MoveNext()) { instance.tasks.Pop(); continue; }
                    if (task.Current is IEnumerator nested) { instance.tasks.Push(nested); continue; }
                    instance.resumeAt = Time.time + (task.Current is float seconds ? seconds : 0);
                    return;
                }
            }
            catch (Exception error)
            {
                File.WriteAllText(Folder + "/failure.txt", error.ToString());
                Debug.LogException(error);
                instance.WriteReport();
                EditorApplication.Exit(1);
            }
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            captureVideo = Environment.GetCommandLineArgs().Contains("-soraMotionVideo");
            if (captureVideo) Directory.CreateDirectory(Folder + "/Frames");
            Application.logMessageReceived += Log;
            startedAt = Time.realtimeSinceStartup;
            Debug.Log("SORA motion review folder " + Folder);
            core = SoraDemoCore.Instance;
            if (NtrOnly)
            {
                Require(core.Characters.All(c => SoraCharacterModels.Find(c.ModelId) != null && c.UsesNtrAnimation),
                    "Both twins start with NTR models and controllers");
                Require(SoraCharacterModels.All.All(m => m.Prefab != null), "All local NTR prefabs installed");
                var rig = Camera.main.GetComponent<SoraThirdPersonCamera>();
                rig.SetFirstPerson(true);
                rig.SetTarget(core.Characters[1].transform);
                rig.SetFirstPerson(false);
                rig.SetTarget(core.ActiveCharacter.transform);
                foreach (var c in core.Characters)
                {
                    var skins = c.GetComponentsInChildren<SkinnedMeshRenderer>();
                    Require(skins.Length > 0 && skins.All(s => s.enabled && s.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly),
                        c.ModelId + " restored after first-person switch");
                }
            }
            core.SetModelSelectionOpen(false);
            var boundary = Object.FindFirstObjectByType<SoraCityBoundaryGuard>();
            if (boundary != null) boundary.enabled = false;
            Time.captureDeltaTime = 1f / 30;
            foreach (var twin in core.Characters) twin.enabled = false;
            Camera.main.GetComponent<SoraThirdPersonCamera>().enabled = false;
            running = true;
            yield return RackInteractions();
            Box("Motion review floor", Stage + Vector3.down * .5f, new Vector3(30, 1, 30));
            var ramp = Box("Motion review ramp", Stage + new Vector3(4, .4f, 0), new Vector3(3, .2f, 4));
            ramp.transform.rotation = Quaternion.Euler(10, 0, 0);
            Box("Motion review step", Stage + new Vector3(-4, .08f, 0), new Vector3(2, .16f, 3));
            var key = new GameObject("Motion review key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 2.5f;
            key.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(40, -35, 0);
            key.cullingMask = 1 << 30;
            Camera.main.cullingMask = 1 << 30;
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = new Color(.085f, .12f, .145f);
            Camera.main.farClipPlane = 25;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f, .6f, .65f);
            running = true;
            yield return null;
            foreach (var model in SoraCharacterModels.All)
            {
                if (model.Prefab == null) continue;
                yield return ReviewModel(model);
            }
            yield return ActivityReview();
            direction = Vector3.zero; speed = pivot = 0;
            yield return WetContacts();
            CheckStoreState();
            WriteReport();
            EditorApplication.Exit(errors.Count == 0 ? 0 : 1);
        }

        // Pick the lowest weighted vertex of each lock below the braid in the Z-up source mesh.
        private static int[] HairTips(SkinnedMeshRenderer hair)
        {
            var bones = hair.bones;
            var weights = hair.sharedMesh.boneWeights;
            var vertices = hair.sharedMesh.vertices;
            Transform Root(int i)
            {
                var bone = bones[weights[i].boneIndex0];
                while (bone && bone.parent && bone.parent.name != "Hair_root") bone = bone.parent;
                return bone;
            }
            return Enumerable.Range(0, vertices.Length).GroupBy(Root)
                .Where(g => g.Key && g.Key.name.StartsWith("Hair_backB1", StringComparison.Ordinal))
                .Select(g => g.OrderBy(i => vertices[i].z).First()).ToArray();
        }

        private IEnumerator ReviewModel(SoraCharacterModels.Model model)
        {
            Require(core.SelectCharacterModel(model.TwinIndex, model.Id), model.Id + " model choice");
            focus = core.Characters[model.TwinIndex];
            focus.SetUmbrellaCarried(false);
            foreach (var twin in core.Characters)
            {
                Place(twin, Stage + new Vector3(twin == focus ? 0 : -10, 0, -6));
                foreach (var item in twin.GetComponentsInChildren<Transform>(true)) item.gameObject.layer = 30;
            }
            direction = Vector3.zero; speed = pivot = 0;
            yield return .4f;
            var animator = focus.GetComponentInChildren<Animator>();
            var motion = focus.GetComponentInChildren<SoraCharacterMotion>();
            Require(motion.IsReady && focus.GetComponent<CharacterController>().isGrounded, model.Id + " grounded initialized motion");
            if (model.Id == "ShinanoClothNTR")
            {
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                foreach (var hand in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                {
                    float gap = Vector3.Dot(animator.GetBoneTransform(hand).position - hips.position, focus.transform.right);
                    Require(Mathf.Abs(gap) > .28f, $"Shinano idle {hand} clear of sweater hem ({gap:F3} m)");
                }
                // A bend at the shoulder can hide a perfectly straight lower strip.
                var bones = animator.GetComponentsInChildren<Transform>();
                foreach (var side in new[] { "L", "R" })
                {
                    var sleeve = bones.Single(b => b.name == $"Costume_support2.{side}");
                    var elbow = animator.GetBoneTransform(side == "L" ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                    float gap = Vector3.Dot(sleeve.position - elbow.position, focus.transform.right) * (side == "L" ? -1 : 1);
                    Require(gap > .01f && gap < .044f, $"Shinano {side} sleeve offset from elbow {gap:F3} m");
                    Vector3 Point(int i) => bones.Single(b => b.name == $"BeltB{i}.{side}").position;
                    var start = Point(4);
                    float arc = Vector3.ProjectOnPlane(Point(7) - start, Point(10) - start).magnitude;
                    Require(arc > .033f && arc < .095f, $"Shinano idle strap {side} midpoint offset {arc:F3} m");
                }
            }
            Capture(model.Id + "-idle");
            // Measure local bends below each root. A rigid strand still travels with the actor.
            string[] probes = model.Id switch
            {
                "ShinanoClothNTR" => new[] { "Hair_backA3", "BeltB6.L", "BeltB6.R", "Skirt_BackB3.L",
                    "Skirt_BackB4.L", "Skirt_BackB4.R", "Costume_support2.R", "Costume_support3.R" },
                "ShinanoServantNTR" => new[] { "Hair_backA3", "SS_LS_BackRibbon2.L.006", "SS_LS_BackRibbon2.R.006", "SS_LS_Apron1.002" },
                _ => Array.Empty<string>()
            };
            var links = animator.GetComponentsInChildren<Transform>().Where(b => probes.Contains(b.name)).ToArray();
            var rest = links.Select(b => b.localRotation).ToArray();
            var bend = new float[links.Length];
            var hem = links.Where(b => b.name.StartsWith("Skirt_BackB4.", StringComparison.Ordinal)).ToArray();
            var waist = animator.GetBoneTransform(HumanBodyBones.Hips);
            var travel = new Bounds[hem.Length];
            foreach (var gait in new[] { ("walk", 1.25f), ("jog", 3.05f), ("sprint", 5f) })
            {
                direction = Vector3.forward; speed = gait.Item2;
                int before = motion.FootstepCount;
                if (NtrOnly)
                {
                    var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    var head = animator.GetBoneTransform(HumanBodyBones.Head);
                    bool checkHair = gait.Item1 == "sprint" && model.TwinIndex == 1;
                    var tip = checkHair ? links.Single(b => b.name == "Hair_backA3").Find("Hair_backA4") : null;
                    var hair = checkHair ? animator.GetComponentsInChildren<SkinnedMeshRenderer>().Single(s => s.name == "Hair_back") : null;
                    var tips = checkHair ? HairTips(hair) : null;
                    var baked = checkHair ? new Mesh() : null;
                    var samples = checkHair ? new List<Vector3[]>() : null;
                    float near = float.PositiveInfinity, far = float.NegativeInfinity;
                    float min = float.PositiveInfinity, max = float.NegativeInfinity;
                    for (int i = 0; i < 33; i++)
                    {
                        yield return null;
                        float z = focus.transform.InverseTransformPoint(foot.position).z;
                        min = Mathf.Min(min, z);
                        max = Mathf.Max(max, z);
                        // Exclude acceleration and head bob. The ends must keep moving at full speed.
                        if (tip && i >= 13)
                        {
                            float depth = Vector3.Dot(tip.position - head.position, head.forward);
                            near = Mathf.Min(near, depth);
                            far = Mathf.Max(far, depth);
                            hair.BakeMesh(baked);
                            var vertices = baked.vertices;
                            samples.Add(tips.Select(t => hair.transform.TransformPoint(vertices[t])).ToArray());
                        }
                        for (int j = 0; j < links.Length; j++)
                            bend[j] = Mathf.Max(bend[j], Quaternion.Angle(rest[j], links[j].localRotation));
                        // Subtract the animated hips so a rigid garment cannot pass by following the stride.
                        for (int j = 0; j < hem.Length; j++)
                        {
                            var p = Quaternion.Inverse(waist.rotation) * (hem[j].position - waist.position);
                            if (i == 0) travel[j] = new Bounds(p, Vector3.zero);
                            else travel[j].Encapsulate(p);
                        }
                    }
                    if (checkHair)
                    {
                        Object.DestroyImmediate(baked);
                        Require(tip && far - near > .009f && far - near < .05f,
                            $"{model.Id} sprint hair travel relative to head {(far - near) * 1000:F1} mm");
                        // Pairwise distances reject both head motion and a rigid lock moving as one piece.
                        var ranges = new List<float>();
                        for (int a = 0; a < tips.Length && samples.Count > 0; a++)
                            for (int b = 0; b < a; b++)
                            {
                                var gaps = samples.Select(frame => Vector3.Distance(frame[a], frame[b]));
                                ranges.Add(gaps.Max() - gaps.Min());
                            }
                        ranges.Sort();
                        float median = ranges.Count == 21 ? ranges[10] : 0;
                        Require(median > .003f && ranges[0] > .0005f && ranges[20] < .05f,
                            $"{model.Id} {tips.Length} skinned locks, median spacing change {median * 1000:F1} mm");
                    }
                    Require(max - min > .08f, $"{model.Id} {gait.Item1} foot travel {max - min:F3} m");
                    var clip = animator.GetCurrentAnimatorClipInfo(0).OrderByDescending(c => c.weight).First().clip;
                    bool walk = gait.Item1 == "walk";
                    if (walk)
                        for (int j = 0; j < hem.Length; j++)
                            Require(travel[j].size.x > .02f && travel[j].size.x < .09f,
                                $"{model.Id} {hem[j].name} lateral hem travel at walk {travel[j].size.x:F3} m");
                    string expected = model.TwinIndex == 0 ? (walk ? "Walking" : "Running") : (walk ? "KA_Walk04" : "KA_Run01");
                    Require(clip.name == expected, $"{model.Id} {gait.Item1} plays {clip.name}");
                }
                else yield return 1.1f;
                Require(Mathf.Abs(animator.GetFloat("Speed") - gait.Item2) < .2f,
                    model.Id + " " + gait.Item1 + " actual speed " + animator.GetFloat("Speed") + " dt " + Time.deltaTime);
                Require(motion.FootstepCount > before, model.Id + " " + gait.Item1 + " foot contact events");
                Capture(model.Id + "-" + gait.Item1);
            }
            if (NtrOnly && probes.Length > 0)
            {
                Require(probes.All(name => links.Any(b => b.name == name)), model.Id + " accessory bones present");
                for (int j = 0; j < links.Length; j++)
                    Require(bend[j] > 1 && bend[j] < 45, $"{model.Id} {links[j].name} local bend {bend[j]:F2} degrees");
            }
            direction = Vector3.zero; speed = 0;
            yield return .4f;
            Require(animator.GetFloat("Speed") < .08f, model.Id + " stop");
            pivot = 1;
            yield return .25f;
            Require(State(animator, "TurnRight"), model.Id + " stationary right pivot");
            pivot = 0; jump = true;
            float groundY = focus.transform.position.y;
            yield return .14f;
            Require(State(animator, "Jump") && focus.transform.position.y > groundY + .2f, model.Id + " jump interrupts pivot");
            Capture(model.Id + "-jump");
            jump = true;
            yield return .39f;
            Require(State(animator, "Fall"), model.Id + " physical descent drives fall");
            Require(focus.transform.position.y < groundY + 1.1f, model.Id + " no airborne double jump");
            float deadline = Time.time + 2;
            while (!focus.GetComponent<CharacterController>().isGrounded && Time.time < deadline) yield return null;
            Require(focus.GetComponent<CharacterController>().isGrounded, model.Id + " lands");
            jump = true;
            yield return .13f;
            Require(State(animator, "Jump"), model.Id + " immediate jump on landing");
            yield return .9f;
            Place(focus, Stage);
            yield return .3f;
            motion.Tick(0, true, -2, false, 0, false, 16);
            yield return .7f;
            Require(State(animator, "IdleLookAround") || State(animator, "IdleStretch"), model.Id + " idle variation");
            Capture(model.Id + "-idle-variation");
            direction = Vector3.forward; speed = 1.25f;
            yield return .15f;
            Require(State(animator, "Locomotion") || State(animator, "MoveStart"), model.Id + " movement cancels idle");
            direction = Vector3.zero; speed = 0;
            Place(focus, Stage + new Vector3(4, .6f, 0));
            yield return .6f;
            SampleFeet(model.Id, "ramp", animator);
            Place(focus, Stage + new Vector3(-3.05f, .3f, 0));
            yield return .6f;
            SampleFeet(model.Id, "step", animator);
            Place(focus, Stage + new Vector3(14.9f, 0, 6));
            direction = Vector3.right; speed = 3.05f;
            yield return .65f;
            Require(State(animator, "Fall"), model.Id + " walking off edge enters fall");
            direction = Vector3.zero; speed = 0;
            Place(focus, Stage);
            yield return .25f;
            if (model.Id == "ShinanoClothNTR")
            {
                var tip = animator.GetComponentsInChildren<Transform>().Single(b => b.name == "BeltB10.R");
                // Isolate wall response from the landing transition and the idle arm swing.
                float animationSpeed = animator.speed;
                animator.speed = 0;
                yield return 1f;
                float free = tip.position.x;
                var wall = Box("Side wall", new Vector3(free + .045f, Stage.y + .8f, Stage.z), new Vector3(.1f, 1.6f, 1));
                Physics.IgnoreCollision(focus.GetComponent<CharacterController>(), wall.GetComponent<Collider>());
                Physics.SyncTransforms();
                yield return null;
                float pushed = free - tip.position.x;
                wall.SetActive(false);
                Require(pushed > .005f && pushed < .09f, $"Shinano ribbon deflects at side wall {pushed:F3} m");
                yield return null;
                float residual = Mathf.Abs(tip.position.x - free);
                animator.speed = animationSpeed;
                Require(residual < pushed * .5f, $"Shinano ribbon releases after wall contact {residual:F3} m");
            }
            yield return UmbrellaMotion(model.Id, animator, motion);
        }

        private IEnumerator RackInteractions()
        {
            var rack = core.Interactables.Single(t => t.kind == InteractKind.UmbrellaStand);
            var call = typeof(SoraDemoCore).GetMethod("Interact", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var swap = typeof(SoraDemoCore).GetMethod("SwitchCharacter", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var nearest = typeof(SoraDemoCore).GetMethod("FindNearest", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var restore = typeof(SoraDemoCore).GetMethod("RestoreSave", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var weather = Object.FindFirstObjectByType<SoraWeather>();
            var snapshot = weather.State.Copy();
            string originalSave = File.Exists(core.SavePath) ? File.ReadAllText(core.SavePath) : null;
            try
            {
                focus = core.ActiveCharacter;
                Require(core.Characters.All(c => !c.HasUmbrella), "Both twins start empty-handed");
                Require(rack.transform.position.z < -5.5f && Mathf.Abs(rack.transform.position.x) > 1.2f,
                    "Umbrella rack is outside the shop and clear of the entrance");
                var stand = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
                    .Where(m => m.name.StartsWith("IMPORTED | umbrella_stand | ")).ToArray();
                Require(stand.Length > 0 && stand.All(m => m.GetComponent<Renderer>().bounds.center.z < -5.5f),
                    "Existing rack art and collision moved outside");
                Place(focus, rack.transform.position + Vector3.back * 1.2f);
                weather.Restore(new SoraWeatherState { kind = SoraWeatherKind.Rain, automaticCycle = false, rain = .65f });
                yield return .5f;
                Require(focus.GetComponent<CharacterController>().isGrounded, "Rack approach has physical ground support");
                Require((SoraInteractable)nearest.Invoke(core, new object[] { focus.transform.position, 2.45f }) == rack, "Rack wins existing nearest E interaction from outside");
                var umbrella = focus.GetComponentInChildren<SoraCharacterUmbrella>();
                Require(!umbrella.Prop.gameObject.activeSelf && !umbrella.WantsOpen, "Rain leaves empty hands before pickup");
                Require(rack.PromptFor(focus) == "Lấy ô từ giá", "Rack offers take prompt");
                Capture("rack-empty-hands", true);
                call.Invoke(core, new object[] { rack });
                yield return .2f;
                Require(focus.HasUmbrella && umbrella.Prop.gameObject.activeSelf, "E interaction takes umbrella");
                Require(rack.PromptFor(focus) == "Cất ô vào giá", "Rack offers return prompt");
                Capture("rack-taken-folded", true);
                // The rack sits beneath the storefront canopy; opening is exercised on the street.
                Place(focus, new Vector3(-1.9f, 0, -8.2f));
                yield return 1.1f;
                Require(umbrella.WantsOpen && umbrella.OpenAmount > .99f, "Taken umbrella opens beyond storefront canopy");
                Capture("rack-taken-open", true);
                core.Save();
                var saved = JsonUtility.FromJson<SoraSaveData>(File.ReadAllText(core.SavePath));
                Require(saved.toshiharuHasUmbrella && !saved.akikoHasUmbrella, "F5 serializes per-twin umbrella choice");
                swap.Invoke(core, null);
                Require(!core.ActiveCharacter.HasUmbrella, "Switching does not grant umbrella to other twin");
                swap.Invoke(core, null);
                Require(core.ActiveCharacter.HasUmbrella, "Switching retains original twin umbrella");
                core.SetModelSelectionOpen(true);
                Require(focus.HasUmbrella, "Opening model menu preserves umbrella choice");
                core.SetModelSelectionOpen(false);
                Require(core.SelectCharacterModel(0, "KevinNTR"), "Rack choice survives real model replacement");
                yield return null;
                Require(focus.HasUmbrella && focus.GetComponentInChildren<SoraCharacterUmbrella>().Prop.gameObject.activeSelf,
                    "Replacement model retains umbrella prop");
                restore.Invoke(core, new object[] { saved });
                Require(focus.HasUmbrella && focus.ModelId == saved.toshiharuModel, "Load restores model and carried umbrella");
                restore.Invoke(core, new object[] { saved });
                Require(focus.HasUmbrella, "Same-model load retains carried umbrella");
                Place(focus, rack.transform.position + Vector3.back * 1.2f);
                yield return .3f;
                call.Invoke(core, new object[] { rack });
                umbrella = focus.GetComponentInChildren<SoraCharacterUmbrella>();
                var animator = focus.GetComponentInChildren<Animator>();
                Require(!focus.HasUmbrella && !umbrella.Prop.gameObject.activeSelf && !umbrella.WantsOpen,
                    "E return immediately releases umbrella");
                Require(animator.GetLayerWeight(1) == 0 && animator.GetLayerWeight(2) == 0, "Return releases arm and finger overrides");
                yield return .5f;
                Capture("rack-returned-empty-hands", true);
                core.Save();
                core.Load();
                Require(!focus.HasUmbrella, "F5/F9 keeps returned umbrella off");
                saved.toshiharuHasUmbrella = saved.akikoHasUmbrella = false;
                restore.Invoke(core, new object[] { saved });
                Require(core.Characters.All(c => !c.HasUmbrella), "Restore clears previous umbrella choices");
                var register = core.Interactables.Single(t => t.kind == InteractKind.Register);
                int cash = core.State.storeCash, stock = core.State.shelfStock;
                call.Invoke(core, new object[] { register });
                call.Invoke(core, new object[] { rack });
                Require(!core.HasPendingSale && core.State.storeCash == cash && core.State.shelfStock == stock,
                    "Rack interaction cancels POS draft without charging");
                call.Invoke(core, new object[] { rack });
            }
            finally
            {
                weather.Restore(snapshot);
                if (originalSave == null) File.Delete(core.SavePath); else File.WriteAllText(core.SavePath, originalSave);
            }
        }

        private IEnumerator UmbrellaMotion(string model, Animator animator, SoraCharacterMotion motion)
        {
            var weather = Object.FindFirstObjectByType<SoraWeather>();
            var umbrella = animator.GetComponent<SoraCharacterUmbrella>();
            Require(umbrella != null && umbrella.IsReady, model + " umbrella bound");
            var snapshot = weather.State.Copy();
            weather.Restore(new SoraWeatherState { kind = SoraWeatherKind.Rain, automaticCycle = false, rain = .65f });
            Place(focus, Stage);
            direction = Vector3.zero; speed = 0;
            focus.SetUmbrellaCarried(false);
            yield return .3f;
            Require(!umbrella.WantsOpen && !umbrella.Prop.gameObject.activeSelf, model + " rain never auto-equips umbrella");
            focus.SetUmbrellaCarried(true);
            yield return 1.1f;
            Require(umbrella.WantsOpen && umbrella.OpenAmount > .99f, model + " opens in rain");
            SampleUmbrella(model, "open", animator, umbrella, motion);
            Capture(model + "-umbrella-open");
            var roof = Box("Umbrella shelter review", focus.transform.position + Vector3.up * 2.7f, new Vector3(4, .1f, 4));
            roof.layer = 8;
            Physics.SyncTransforms();
            yield return 1.1f;
            Require(!umbrella.WantsOpen && umbrella.OpenAmount < .01f, model + " folds under roof on layer 8");
            SampleUmbrella(model, "folded", animator, umbrella, motion);
            Capture(model + "-umbrella-folded");
            roof.SetActive(false); Object.Destroy(roof); Physics.SyncTransforms();
            yield return 1.1f;
            Require(umbrella.WantsOpen && umbrella.OpenAmount > .99f, model + " reopens outside");
            direction = Vector3.forward; speed = 1.25f;
            yield return .85f;
            SampleUmbrella(model, "walk", animator, umbrella, motion);
            Capture(model + "-umbrella-walk");
            direction = Vector3.right;
            yield return .3f;
            Require(animator.GetFloat("Turn") == 0, model + " steering leaves stationary turn contract intact");
            Capture(model + "-steer");
            direction = Vector3.zero; speed = 0;
            yield return .07f;
            Require(State(animator, "StopLeft") || State(animator, "StopRight"), model + " phase-selected stop");
            Capture(model + "-stop");
            yield return .1f;
            SampleUmbrella(model, "stop", animator, umbrella, motion);
            jump = true;
            yield return .13f;
            Require(State(animator, "Jump"), model + " jump interrupts stop with umbrella");
            SampleUmbrella(model, "jump", animator, umbrella, motion);
            yield return .95f;
            umbrella.enabled = false;
            Require(!umbrella.WantsOpen && umbrella.Lift == 0 && !umbrella.Prop.gameObject.activeSelf, model + " disable clears transient umbrella");
            yield return .1f;
            Require(umbrella.Lift == 0, model + " disabled umbrella ignores owner ticks");
            umbrella.enabled = true;
            yield return 1.1f;
            Require(umbrella.WantsOpen && umbrella.OpenAmount > .99f, model + " re-enable resamples rain");
            direction = Vector3.forward; speed = 1.25f;
            yield return .4f;
            direction = Vector3.zero; speed = 0;
            yield return .13f;
            var closingFoot = animator.GetBoneTransform(State(animator, "StopLeft") ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
            Vector3 closingAt = closingFoot.position;
            yield return .17f;
            if (model.StartsWith("Shinano", StringComparison.Ordinal))
                Require(State(animator, "StopLeft") || State(animator, "StopRight"), model + " closing stop state remains active");
            else
                Require(Vector3.Distance(closingAt, closingFoot.position) > .005f, model + " closing foot moves after root braking");
            yield return .4f;
            Require(State(animator, "Locomotion"), model + " stop settles back to idle");
            umbrella.AdjustGrip();
            yield return .25f;
            Require(animator.GetCurrentAnimatorStateInfo(1).IsName("UmbrellaAdjust") || animator.GetNextAnimatorStateInfo(1).IsName("UmbrellaAdjust"), model + " idle grip adjustment");
            Capture(model + "-umbrella-adjust");
            focus.ResetMotion();
            Require(umbrella.OpenAmount == 0, model + " load reset folds transient prop");
            yield return 1.1f;
            Require(umbrella.WantsOpen, model + " environment restored after motion reset");
            focus.SetUmbrellaCarried(false);
            yield return .2f;
            Require(!umbrella.Prop.gameObject.activeSelf && animator.GetLayerWeight(1) == 0 && animator.GetLayerWeight(2) == 0,
                model + " returning open umbrella releases prop and both overrides");
            Require(!umbrella.WantsOpen, model + " returned umbrella stays off in rain");
            weather.Restore(snapshot);
        }

        private IEnumerator ActivityReview()
        {
            foreach (var model in SoraCharacterModels.All)
            {
                if (!model.Prefab) continue;
                string modelId = model.Id;
                Require(core.SelectCharacterModel(model.TwinIndex, model.Id), modelId + " activity model choice");
                focus = core.Characters[model.TwinIndex];
                focus.SetUmbrellaCarried(false);
                foreach (var twin in core.Characters)
                {
                    Place(twin, Stage + new Vector3(twin == focus ? 0 : -10, 0, -6));
                    foreach (var item in twin.GetComponentsInChildren<Transform>(true)) item.gameObject.layer = 30;
                }
                direction = Vector3.zero; speed = pivot = 0;
                yield return .3f;
                var animator = focus.GetComponentInChildren<Animator>();
                var motion = focus.GetComponentInChildren<SoraCharacterMotion>();
                string capturePrefix = modelId + "-activity-";
                foreach (var pair in new[] {
                    (CharacterActivity.PosScan, "PosScan"),
                    (CharacterActivity.HandOver, "HandOver"),
                    (CharacterActivity.PickUp, "PickUp"),
                    (CharacterActivity.OpenDoor, "OpenDoor") })
                {
                    focus.PerformActivity(pair.Item1);
                    yield return .28f;
                    Require(State(animator, pair.Item2), modelId + " activity " + pair.Item2);
                    Capture(capturePrefix + pair.Item2.ToLowerInvariant());
                    yield return .95f;
                    Require(State(animator, "Locomotion"), modelId + " " + pair.Item2 + " returns to locomotion");
                }
                foreach (var pair in new[] {
                    (CharacterGesture.Wave, "Wave"),
                    (CharacterGesture.Nod, "Nod"),
                    (CharacterGesture.Shake, "Shake") })
                {
                    focus.PerformGesture(pair.Item1);
                    yield return .22f;
                    Require(LayerState(animator, 3, pair.Item2) && animator.GetLayerWeight(3) > .9f, modelId + " gesture " + pair.Item2);
                    Capture(capturePrefix + pair.Item2.ToLowerInvariant());
                    yield return 1.15f;
                    Require(LayerState(animator, 3, "GestureIdle") && animator.GetLayerWeight(3) < .05f, modelId + " " + pair.Item2 + " settles");
                }
                focus.SitAt(Stage, Vector3.forward);
                yield return .9f;
                Require(focus.IsSitting && State(animator, "SitIdle"), modelId + " seated idle");
                Capture(capturePrefix + "sit");
                focus.StandUp();
                yield return .5f;
                if (NtrOnly)
                {
                    Require(animator.GetCurrentAnimatorStateInfo(0).IsName("StandUp"), modelId + " stand up continues past 0.35s");
                    Capture(capturePrefix + "stand");
                }
                yield return .45f;
                Require(!focus.IsSitting && State(animator, "Locomotion"), modelId + " stand up returns to locomotion");

                var weather = Object.FindFirstObjectByType<SoraWeather>();
                var snapshot = weather.State.Copy();
                weather.Restore(new SoraWeatherState { kind = SoraWeatherKind.Rain, automaticCycle = false, rain = .65f });
                focus.SetUmbrellaCarried(true);
                yield return 1.0f;
                var umbrella = animator.GetComponent<SoraCharacterUmbrella>();
                Require(umbrella.WantsOpen && umbrella.ArmWeight > .95f, modelId + " umbrella raised before activity");
                focus.PerformActivity(CharacterActivity.PosScan);
                yield return .25f;
                Require(umbrella.ArmWeight < .1f && umbrella.Prop.gameObject.activeSelf, modelId + " umbrella yields arm during PosScan");
                yield return 1.0f;
                Require(umbrella.ArmWeight > .95f && umbrella.Prop.gameObject.activeSelf, modelId + " umbrella restores arm after PosScan");
                focus.SetUmbrellaCarried(false);
                weather.Restore(snapshot);
                Require(motion.ActivityCount >= 5 && motion.GestureCount >= 3, modelId + " activity and gesture counts tracked");
            }

            var bench = core.Interactables.FirstOrDefault(t => t.kind == InteractKind.Seat && t.transform.position.z > -10f);
            Require(bench != null, "Storefront rest bench interactable present");
            var call = typeof(SoraDemoCore).GetMethod("Interact", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            focus = core.ActiveCharacter;
            Place(focus, bench.transform.position + bench.transform.forward * 1.1f);
            yield return .2f;
            call.Invoke(core, new object[] { bench });
            yield return .9f;
            var seatAnim = focus.GetComponentInChildren<Animator>();
            Require(focus.IsSitting && State(seatAnim, "SitIdle"), "Storefront bench E interaction sits character");
            Capture("storefront-bench-sit", true);
            direction = Vector3.forward; speed = 1.25f;
            yield return .9f;
            direction = Vector3.zero; speed = 0f;
            Require(!focus.IsSitting && State(seatAnim, "Locomotion"), "Movement stands character up from bench");

            var worker = core.Characters.First(c => c != core.ActiveCharacter);
            var workerMotion = worker.GetComponentInChildren<SoraCharacterMotion>();
            int beforeAct = workerMotion.ActivityCount + workerMotion.GestureCount;
            Place(worker, new Vector3(-2.1f, 0f, -0.35f));
            worker.SetPlayerControlled(false);
            worker.enabled = true;
            yield return 3.2f;
            worker.enabled = false;
            Require(workerMotion.ActivityCount + workerMotion.GestureCount > beforeAct, "Inactive twin performs store station work animation");
        }

        private void SampleUmbrella(string model, string action, Animator animator, SoraCharacterUmbrella umbrella, SoraCharacterMotion motion)
        {
            float grip = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.RightHand).position, umbrella.GripPosition);
            float top = umbrella.Prop.TransformPoint(new Vector3(0, .84f, 0)).y - focus.transform.position.y;
            float head = animator.GetBoneTransform(HumanBodyBones.Head).position.y - focus.transform.position.y;
            umbrellas.Add(new UmbrellaSample { model = model, action = action, gripError = grip, canopyTop = top, headHeight = head, secondaryBones = motion.SecondaryBoneCount });
            umbrella.ApplyLateVisuals();
            grip = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.RightHand).position, umbrella.GripPosition);
            Require(grip < .045f, model + " " + action + " hand grip error " + grip);
            if (model == "ShinanoClothNTR" && action == "folded")
                Require(focus.transform.InverseTransformPoint(umbrella.Prop.position).x > .30f, "Folded umbrella clears sweater");
            if (umbrella.OpenAmount > .9f) Require(top > head + .12f, model + " " + action + " umbrella clears head");
        }

        private IEnumerator WetContacts()
        {
            var weather = Object.FindFirstObjectByType<SoraWeather>();
            Require(weather != null, "Weather integration present");
            weather.Restore(new SoraWeatherState { kind = SoraWeatherKind.Clear, automaticCycle = false, rain = 0, wetness = 1, puddles = 1 });
            var motion = focus.GetComponentInChildren<SoraCharacterMotion>();
            var animator = focus.GetComponentInChildren<Animator>();
            Vector3 wetPoint = default;
            bool found = false;
            for (int x = -5; x <= 5 && !found; x++)
                for (int z = -16; z <= -10 && !found; z++)
                {
                    var p = new Vector3(x, 0, z);
                    if (weather.Surfaces.IsPuddle(p) && weather.Surfaces.IsPuddle(p + Vector3.left * .2f) &&
                        weather.Surfaces.IsPuddle(p + Vector3.right * .2f)) { wetPoint = p; found = true; }
                }
            Require(found, "After-rain puddle contact point found");
            // Fit a real closing foot to a small irregular puddle. Actor center is not its contact point.
            Place(focus, wetPoint);
            direction = Vector3.zero; speed = 0;
            yield return .6f;
            animator.Play("StopLeft", 0, .79f); animator.Update(0);
            Vector3 offset = animator.GetBoneTransform(HumanBodyBones.RightFoot).position - focus.transform.position;
            offset.y = 0;
            Place(focus, wetPoint - offset);
            yield return .6f;
            Require(focus.GetComponent<CharacterController>().isGrounded, "Puddle contact fixture has physical support");
            int splashes = weather.Surfaces.FootstepSplashes;
            int before = motion.FootstepCount;
            animator.Play("StopLeft", 0, .79f);
            yield return .18f;
            Require(focus.GetComponentInChildren<SoraCharacterMotion>().FootstepCount > before, "Street animation emits foot contacts");
            string evidence = " root=" + focus.transform.position + " grounded=" + focus.GetComponent<CharacterController>().isGrounded +
                " last=" + motion.LastFootstepPosition + " water=" + weather.Surfaces.IsPuddle(motion.LastFootstepPosition) +
                " contactGrounded=" + motion.LastFootstepPhysicalGrounded +
                " left=" + animator.GetBoneTransform(HumanBodyBones.LeftFoot).position + " right=" + animator.GetBoneTransform(HumanBodyBones.RightFoot).position;
            Require(weather.Surfaces.FootstepSplashes > splashes, "Animation contact splashes after-rain puddle" + evidence);
            Require(focus.GetComponents<AudioSource>().Any(a => a.spatialBlend == 1 && a.volume > 0), "Spatial footstep audio configured");
            direction = Vector3.zero; speed = 0;
        }

        private void Update()
        {
            if (!running) return;
            if (Time.realtimeSinceStartup - startedAt > 600)
            { File.WriteAllText(Folder + "/failure.txt", "Timed out"); EditorApplication.Exit(1); return; }
            foreach (var twin in core.Characters)
            {
                if (twin.enabled) continue;
                twin.Move(twin == focus ? direction : Vector3.zero, twin == focus ? speed : 0,
                    twin == focus && jump, twin == focus ? pivot : 0, Time.deltaTime);
            }
            jump = false;
        }

        private void Require(bool value, string message)
        {
            if (!value)
            {
                errors.Add(message);
                File.WriteAllText(Folder + "/failure.txt", string.Join("\n", errors));
                Debug.LogError("SORA MOTION REVIEW: " + message);
                WriteReport();
                EditorApplication.Exit(1);
                throw new InvalidOperationException(message);
            }
            checks.Add(message);
        }

        private static bool State(Animator animator, string name) => LayerState(animator, 0, name);
        private static bool LayerState(Animator animator, int layer, string name) => animator.GetCurrentAnimatorStateInfo(layer).IsName(name) ||
            animator.IsInTransition(layer) && animator.GetNextAnimatorStateInfo(layer).IsName(name);

        private static GameObject Box(string name, Vector3 at, Vector3 size)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name; box.layer = 30;
            box.transform.position = at; box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                { color = new Color(.23f, .29f, .3f) };
            return box;
        }

        private static void Place(SoraDemoCharacter twin, Vector3 at)
        {
            var cc = twin.GetComponent<CharacterController>();
            cc.enabled = false; twin.transform.position = at; twin.transform.rotation = Quaternion.identity;
            cc.enabled = true; twin.ResetMotion(); Physics.SyncTransforms();
        }

        private void SampleFeet(string model, string terrain, Animator animator)
        {
            foreach (var pair in new[] { (HumanBodyBones.LeftFoot, animator.leftFeetBottomHeight), (HumanBodyBones.RightFoot, animator.rightFeetBottomHeight) })
            {
                Vector3 foot = animator.GetBoneTransform(pair.Item1).position;
                var hit = Physics.RaycastAll(foot + Vector3.up * .4f, Vector3.down, 1, 1 << 30, QueryTriggerInteraction.Ignore)
                    .Where(h => !(h.collider is CharacterController)).OrderBy(h => h.distance).First();
                float error = foot.y - pair.Item2 - hit.point.y;
                contacts.Add(new ContactSample { model = model, terrain = terrain, foot = pair.Item1.ToString(), clearance = error });
                Require(error > -.065f && error < .15f, model + " " + terrain + " " + pair.Item1 + " bounded foot placement");
            }
        }

        private void CheckStoreState()
        {
            var register = core.Interactables.Single(t => t.kind == InteractKind.Register);
            var call = typeof(SoraDemoCore).GetMethod("Interact", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var swap = typeof(SoraDemoCore).GetMethod("SwitchCharacter", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int cash = core.State.storeCash, stock = core.State.shelfStock, sales = core.State.sales;
            call.Invoke(core, new object[] { register }); swap.Invoke(core, null);
            Require(!core.HasPendingSale && core.State.storeCash == cash, "POS draft cancels on switch");
            call.Invoke(core, new object[] { register }); call.Invoke(core, new object[] { register });
            for (int i = 0; i < 100; i++) swap.Invoke(core, null);
            Require(core.State.storeCash == cash + 380 && core.State.shelfStock == stock - 1 && core.State.sales == sales + 1,
                "100 switches preserve a single POS commit");
        }

        private void Capture(string name, bool storefront = false)
        {
            var camera = Camera.main;
            var at = focus.transform.position;
            camera.transform.position = at + new Vector3(2.4f, 1.3f, 4.7f);
            camera.transform.LookAt(at + Vector3.up * .9f);
            camera.fieldOfView = 29;
            if (storefront)
            {
                camera.transform.position = new Vector3(-5.4f, 2.15f, -11.2f);
                camera.transform.LookAt(new Vector3(-1.1f, 1.2f, -5.95f));
                camera.fieldOfView = 48;
            }
            var target = new RenderTexture(1280, 960, 24);
            var image = new Texture2D(1280, 960, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            try
            {
                RenderSettings.fog = false;
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 960), 0, 0); image.Apply();
                File.WriteAllBytes(Folder + "/" + name + ".png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget; RenderTexture.active = previous;
                Object.DestroyImmediate(target); Object.DestroyImmediate(image);
            }
        }

        private void WriteReport() => File.WriteAllText(Folder + "/report.json", JsonUtility.ToJson(new Report
        { unity = Application.unityVersion, checks = checks, contacts = contacts, umbrellas = umbrellas, errors = errors, videoFrames = videoFrames, fixedDeltaTime = 1f / 30 }, true));
        public static void BuildWindows()
        {
            var report = UnityEditor.BuildPipeline.BuildPlayer(new[] { SoraDevAutomation.DemoScene },
                "Builds/Windows/SORA_After_the_Rain.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("Motion Windows build failed.");
            Debug.Log("SORA MOTION: Windows build succeeded using existing prototype scene.");
        }
        private void Log(string text, string stack, LogType type)
        { if (type == LogType.Exception || type == LogType.Error) errors.Add(text); }
        [Serializable] private class ContactSample { public string model, terrain, foot; public float clearance; }
        [Serializable] private class UmbrellaSample { public string model, action; public float gripError, canopyTop, headHeight; public int secondaryBones; }
        [Serializable] private class Report { public string unity; public List<string> checks, errors; public List<ContactSample> contacts; public List<UmbrellaSample> umbrellas; public int videoFrames; public float fixedDeltaTime; }
    }
}
#endif

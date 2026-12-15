using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sora.AfterTheRain.Demo
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class SoraDemoCharacter : MonoBehaviour
    {
        public string DisplayName;
        private const float JumpSpeed = 4.2f;
        private CharacterController controller;
        private Animator animator;
        private SoraCharacterMotion motion;
        private SoraCharacterExpression expression;
        private bool isPlayer;
        private Vector3 aiTarget;
        private float aiRetargetAt;
        private Vector3 fallVelocity;
        private Vector3 planarVelocity;
        private Vector3 standExitPosition;
        private float motionTime, lastGroundedAt = -10, jumpBufferedUntil = -10;
        private float aiTimer, aiTravelDeadline;
        private int aiStationIndex;
        private bool jumpConsumed, walking, sitting, aiWorking;
        private int twinIndex;
        private GameObject[] defaultVisuals;
        private GameObject selectedVisual;
        private RuntimeAnimatorController baseController;
        private bool preferLocalNtrAnimations;
        private float defaultHeight;
        public string ModelId { get; private set; }
        public bool HasUmbrella { get; private set; }
        public SoraCharacterExpression Expression => expression;
        public bool UsesNtrAnimation => animator != null && animator.runtimeAnimatorController != null &&
            (animator.runtimeAnimatorController.name == "SoraNtrGameplay" ||
             animator.runtimeAnimatorController.name == "SoraNtrMaleGameplay");
        public bool IsSitting => motion != null && motion.IsReady ? motion.IsSitting : sitting;
        public float Height => controller != null ? controller.height : 1.72f;
        public bool HasAnimatedFootsteps => motion != null && motion.enabled && motion.IsReady && motion.HasGaitContacts;

        private readonly struct WorkStation
        {
            public readonly Vector3 Position;
            public readonly Vector3 LookAt;
            public readonly CharacterActivity Activity;
            public readonly CharacterGesture Gesture;
            public WorkStation(Vector3 position, Vector3 lookAt, CharacterActivity activity, CharacterGesture gesture)
            {
                Position = position;
                LookAt = lookAt;
                Activity = activity;
                Gesture = gesture;
            }
        }

        private static readonly WorkStation[] WorkStations =
        {
            new WorkStation(new Vector3(-1.45f, 0f, -0.35f), new Vector3(-2.6f, 0f, -0.35f), CharacterActivity.HandOver, CharacterGesture.None),
            new WorkStation(new Vector3(-3.0f, 0f, -2.5f), new Vector3(-4.85f, 0f, -2.5f), CharacterActivity.PosScan, CharacterGesture.None),
            new WorkStation(new Vector3(3.6f, 0f, 3.15f), new Vector3(5.0f, 0f, 3.15f), CharacterActivity.PickUp, CharacterGesture.None),
            new WorkStation(new Vector3(4.9f, 0f, 1.6f), new Vector3(6.3f, 0f, 1.6f), CharacterActivity.None, CharacterGesture.Nod)
        };

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            animator = GetComponentInChildren<Animator>(); // rigged models only; blockouts have none
            baseController = animator != null ? animator.runtimeAnimatorController : null;
            BindMotion();
        }
        public void SetPlayerControlled(bool enabled)
        {
            if (isPlayer != enabled)
            {
                jumpBufferedUntil = -10;
                motion?.CancelIdle();
            }
            isPlayer = enabled;
            aiRetargetAt = 0;
            aiWorking = false;
            aiTimer = 0f;
            aiTravelDeadline = 0f;
        }

        private void BindMotion()
        {
            motion = animator != null ? animator.GetComponent<SoraCharacterMotion>() : null;
            if (animator == null)
            {
                expression = null;
                return;
            }
            if (motion == null) motion = animator.gameObject.AddComponent<SoraCharacterMotion>();
            motion.Initialize(this);
            expression = animator.GetComponent<SoraCharacterExpression>() ?? animator.gameObject.AddComponent<SoraCharacterExpression>();
            expression.Initialize(this);
        }

        public void ResetMotion()
        {
            planarVelocity = fallVelocity = Vector3.zero;
            lastGroundedAt = jumpBufferedUntil = -10;
            jumpConsumed = false;
            sitting = false;
            aiWorking = false;
            aiTimer = 0f;
            aiTravelDeadline = 0f;
            motion?.ResetMotion();
        }

        public void PerformActivity(CharacterActivity activity, Vector3? faceTarget = null)
        {
            if (faceTarget.HasValue) FacePoint(faceTarget.Value);
            motion?.PlayActivity(activity);
        }

        public void PerformGesture(CharacterGesture gesture, Vector3? faceTarget = null)
        {
            if (faceTarget.HasValue) FacePoint(faceTarget.Value);
            motion?.PlayGesture(gesture);
        }

        public void SitAt(Vector3 seatPosition, Vector3 seatForward)
        {
            if (controller == null) controller = GetComponent<CharacterController>();
            bool wasEnabled = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            transform.position = seatPosition;
            seatForward.y = 0f;
            if (seatForward.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(seatForward.normalized, Vector3.up);
            if (controller != null) controller.enabled = wasEnabled;
            planarVelocity = fallVelocity = Vector3.zero;
            jumpBufferedUntil = -10;
            standExitPosition = transform.position + transform.forward * 0.55f;
            sitting = true;
            motion?.SetSitting(true);
        }

        public void StandUp()
        {
            if (!IsSitting) return;
            sitting = false;
            motion?.SetSitting(false);
            if (controller != null && controller.enabled)
            {
                Vector3 stepOut = standExitPosition - transform.position;
                stepOut.y = 0f;
                if (stepOut.sqrMagnitude > 0.001f && stepOut.sqrMagnitude < 1.5f)
                    controller.Move(stepOut);
            }
        }

        private void FacePoint(Vector3 worldPoint)
        {
            Vector3 look = worldPoint - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }

        private int NearestStationIndex()
        {
            int best = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < WorkStations.Length; i++)
            {
                Vector3 d = WorkStations[i].Position - transform.position;
                d.y = 0f;
                float sqr = d.sqrMagnitude;
                if (sqr < bestDist) { bestDist = sqr; best = i; }
            }
            return best;
        }

        public void SetUmbrellaCarried(bool carried)
        {
            if (HasUmbrella == carried) return;
            HasUmbrella = carried;
            if (animator != null) animator.GetComponent<SoraCharacterUmbrella>()?.ResetMotion();
        }

        public void InitializeAppearance(int index)
        {
            controller = GetComponent<CharacterController>();
            twinIndex = index;
            defaultHeight = controller.height;
            defaultVisuals = new GameObject[transform.childCount];
            for (int i = 0; i < defaultVisuals.Length; i++) defaultVisuals[i] = transform.GetChild(i).gameObject;
        }

        public bool SetUseLocalNtrAnimations(bool enabled)
        {
            preferLocalNtrAnimations = enabled;
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman) return false;
            if (baseController == null && animator.runtimeAnimatorController != null &&
                animator.runtimeAnimatorController.name != "SoraNtrGameplay" &&
                animator.runtimeAnimatorController.name != "SoraNtrMaleGameplay")
                baseController = animator.runtimeAnimatorController;

            bool isLocalNtrModel = SoraCharacterModels.IsLocalNtr(ModelId);
            if (enabled || isLocalNtrModel)
            {
                var ntrController = SoraCharacterModels.LoadLocalNtrController(twinIndex);
                if (ntrController == null) return false;
                if (animator.runtimeAnimatorController != ntrController)
                {
                    animator.runtimeAnimatorController = ntrController;
                    animator.Rebind();
                    BindMotion();
                    ResetMotion();
                }
                return true;
            }

            if (baseController != null && animator.runtimeAnimatorController != baseController)
            {
                animator.runtimeAnimatorController = baseController;
                animator.Rebind();
                BindMotion();
                ResetMotion();
            }
            return false;
        }

        public bool TrySetModel(string id)
        {
            if (defaultVisuals == null || !SoraCharacterModels.IsAllowed(twinIndex, id)) return false;
            if (ModelId == id) return true;
            var definition = SoraCharacterModels.Find(id);
            var prefab = definition.Prefab;
            if (prefab == null) return false;
            var visual = Instantiate(prefab, transform, false);
            NormalizeLocalVisual(id, visual, definition.Height);
            var nextAnimator = visual.GetComponentInChildren<Animator>();
            if (nextAnimator == null || !nextAnimator.enabled || nextAnimator.avatar == null || !nextAnimator.avatar.isValid ||
                !nextAnimator.avatar.isHuman || nextAnimator.runtimeAnimatorController == null ||
                (SoraCharacterModels.IsLocalNtr(id) && nextAnimator.runtimeAnimatorController != SoraCharacterModels.LoadLocalNtrController(twinIndex)))
            {
                Debug.LogWarning("SORA: invalid avatar or controller for " + id);
                ReleaseVisual(visual);
                return false;
            }
            ReleaseVisual(selectedVisual);
            foreach (var child in defaultVisuals) child.SetActive(false);
            selectedVisual = visual;
            animator = nextAnimator;
            animator.applyRootMotion = false;
            baseController = animator.runtimeAnimatorController;
            controller.height = definition.Height;
            controller.center = Vector3.up * (definition.Height * 0.5f);
            ModelId = id;
            BindMotion();
            if (preferLocalNtrAnimations) SetUseLocalNtrAnimations(true);
            return true;
        }

        private static void NormalizeLocalVisual(string id, GameObject visual, float targetHeight)
        {
            if (!SoraCharacterModels.IsLocalNtr(id)) return;
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            var points = new List<Vector3>();
            foreach (var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null) continue;
                var baked = new Mesh();
                try
                {
                    skin.BakeMesh(baked, true);
                    var verts = baked.vertices;
                    for (int i = 0; i < verts.Length; i++)
                        points.Add(visual.transform.InverseTransformPoint(skin.transform.TransformPoint(verts[i])));
                }
                finally
                {
                    if (Application.isPlaying) Destroy(baked); else DestroyImmediate(baked);
                }
            }
            if (points.Count == 0) return;
            var bounds = new Bounds(points[0], Vector3.zero);
            for (int i = 1; i < points.Count; i++) bounds.Encapsulate(points[i]);
            if (bounds.size.y <= 0.5f || bounds.size.y >= 3.0f) return;
            float scale = targetHeight / bounds.size.y;
            visual.transform.localScale = Vector3.one * scale;
            visual.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z) * scale;
        }

        public void RestoreDefaultAppearance()
        {
            if (defaultVisuals == null) return;
            ReleaseVisual(selectedVisual);
            selectedVisual = null;
            foreach (var child in defaultVisuals) child.SetActive(true);
            animator = GetComponentInChildren<Animator>();
            baseController = animator != null ? animator.runtimeAnimatorController : null;
            controller.height = defaultHeight;
            controller.center = Vector3.up * (defaultHeight * 0.5f);
            ModelId = null;
            BindMotion();
            if (preferLocalNtrAnimations) SetUseLocalNtrAnimations(true);
        }

        private static void ReleaseVisual(GameObject visual)
        {
            if (visual == null) return;
            visual.SetActive(false);
            if (Application.isPlaying) Destroy(visual); else DestroyImmediate(visual);
        }

        private void Update()
        {
            if (controller == null || SoraDemoCore.Instance == null) return;
            Vector3 intended = Vector3.zero;
            float speed = 0f;
            bool wantsJump = false;
            float pivot = 0;
            Vector3? facing = null;
            bool blocked = SoraDemoCore.Instance.IsChoosingModels ||
                (isPlayer && (SoraDemoCore.Instance.IsDialogue || SoraDemoCore.Instance.ShiftSummary));
            if (blocked) { aiRetargetAt = 0; jumpBufferedUntil = -10; }
            else if (isPlayer)
            {
                float x = Input.GetAxisRaw("Horizontal");
                float z = Input.GetAxisRaw("Vertical");
                Camera cam = Camera.main;
                Vector3 forward = cam != null ? cam.transform.forward : Vector3.forward;
                Vector3 right = cam != null ? cam.transform.right : Vector3.right;
                forward.y = 0; right.y = 0;
                forward.Normalize(); right.Normalize();
                if (cam != null && cam.TryGetComponent(out SoraThirdPersonCamera follow) && follow.FirstPerson)
                    facing = forward;
                intended = (right * x + forward * z).normalized;
                if (Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl)) walking = !walking;
                speed = Input.GetKey(KeyCode.LeftShift) ? 5f : walking ? 1.25f : facing.HasValue ? 1.62f : 3.05f;
                wantsJump = Input.GetKeyDown(KeyCode.Space);
                pivot = (Input.GetKey(KeyCode.R) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
            }
            else
            {
                if (aiWorking)
                {
                    aiTimer -= Time.deltaTime;
                    if (aiTimer <= 0f)
                    {
                        aiWorking = false;
                        aiStationIndex = (aiStationIndex + Random.Range(1, WorkStations.Length)) % WorkStations.Length;
                        aiTarget = WorkStations[aiStationIndex].Position;
                        aiTravelDeadline = Time.time + 6f;
                    }
                }
                else
                {
                    if (aiTravelDeadline <= 0f)
                    {
                        aiStationIndex = NearestStationIndex();
                        aiTarget = WorkStations[aiStationIndex].Position;
                        aiTravelDeadline = Time.time + 6f;
                    }
                    Vector3 delta = aiTarget - transform.position;
                    delta.y = 0;
                    if (delta.sqrMagnitude <= 0.25f)
                    {
                        var station = WorkStations[aiStationIndex];
                        aiWorking = true;
                        aiTimer = Random.Range(3.5f, 6.5f);
                        if (station.Activity != CharacterActivity.None) PerformActivity(station.Activity, station.LookAt);
                        else if (station.Gesture != CharacterGesture.None) PerformGesture(station.Gesture, station.LookAt);
                    }
                    else if (Time.time >= aiTravelDeadline)
                    {
                        aiStationIndex = (aiStationIndex + 1) % WorkStations.Length;
                        aiTarget = WorkStations[aiStationIndex].Position;
                        aiTravelDeadline = Time.time + 6f;
                    }
                    else
                    {
                        intended = delta.normalized;
                        speed = 1.25f;
                    }
                }
            }
            Move(intended, speed, wantsJump, pivot, Time.deltaTime, blocked, facing);
        }

        // Shared by player input, worker AI and the scripted Play Mode acceptance routes.
        public void Move(Vector3 intended, float speed, bool jumpPressed, float pivot, float deltaTime, bool blocked = false, Vector3? facing = null)
        {
            if (controller == null || !controller.enabled || deltaTime <= 0 || !float.IsFinite(deltaTime)) return;
            if (!float.IsFinite(intended.x) || !float.IsFinite(intended.y) || !float.IsFinite(intended.z) ||
                !float.IsFinite(speed) || !float.IsFinite(pivot)) return;
            deltaTime = Mathf.Min(deltaTime, .333f);
            motionTime += deltaTime;
            intended.y = 0;
            intended = Vector3.ClampMagnitude(intended, 1);
            if (IsSitting)
            {
                if (intended.sqrMagnitude > .001f || jumpPressed || blocked) StandUp();
                else
                {
                    planarVelocity = Vector3.zero;
                    pivot = 0f;
                    jumpPressed = false;
                }
            }
            if (blocked) { intended = planarVelocity = Vector3.zero; pivot = 0; jumpPressed = false; jumpBufferedUntil = -10; }
            bool groundedBefore = controller.isGrounded;
            if (groundedBefore && fallVelocity.y <= 0)
            {
                fallVelocity.y = -2f;
                lastGroundedAt = motionTime;
                jumpConsumed = false;
            }
            if (jumpPressed) jumpBufferedUntil = motionTime + .1f;
            bool jumped = !jumpConsumed && jumpBufferedUntil >= motionTime && motionTime - lastGroundedAt <= .1f;
            if (jumped)
            {
                fallVelocity.y = JumpSpeed;
                jumpConsumed = true;
                jumpBufferedUntil = -10;
            }
            float yaw = transform.eulerAngles.y;
            if (intended.sqrMagnitude > .001f)
            {
                Quaternion desired = Quaternion.LookRotation(facing ?? intended, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, 720f * deltaTime);
            }
            else if (groundedBefore && planarVelocity.sqrMagnitude < .04f)
                transform.Rotate(0, Mathf.Clamp(pivot, -1, 1) * 150f * deltaTime, 0);
            float steeringRate = Mathf.DeltaAngle(yaw, transform.eulerAngles.y) / deltaTime;
            float turnRate = intended.sqrMagnitude < .001f ? steeringRate : 0;
            var target = intended * Mathf.Clamp(speed, 0, 5);
            planarVelocity = Vector3.MoveTowards(planarVelocity, target, (target.sqrMagnitude < .001f ? 24f : 16f) * deltaTime);
            float verticalDistance = fallVelocity.y * deltaTime + .5f * Physics.gravity.y * deltaTime * deltaTime;
            fallVelocity.y += Physics.gravity.y * deltaTime;
            Vector3 before = transform.position;
            var flags = controller.Move(planarVelocity * deltaTime + Vector3.up * verticalDistance);
            if ((flags & CollisionFlags.Above) != 0 && fallVelocity.y > 0) fallVelocity.y = 0;
            Vector3 moved = (transform.position - before) / deltaTime;
            moved.y = 0;
            bool visualGrounded = !jumped && (controller.isGrounded || (!jumpConsumed && motionTime - lastGroundedAt < .1f));
            motion?.Tick(moved.magnitude, visualGrounded, fallVelocity.y, jumped, turnRate,
                intended.sqrMagnitude > .001f || Mathf.Abs(pivot) > .01f || blocked, deltaTime,
                steeringRate, intended.sqrMagnitude > .001f, blocked);
        }
    }

    public sealed class SoraThirdPersonCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 3.6f;
        public float defaultPitch = 15f;
        public float recenterSpeed = 5.0f;
        private float yaw = 0f;
        private float pitch = 15f;
        private Vector3 velocity;
        public bool FirstPerson { get; private set; }
        private float orbitFov, orbitNear, step;
        private SoraDemoCharacter character;
        private CharacterController motor;
        private string hiddenModel;
        private readonly List<(Renderer mesh, ShadowCastingMode mode)> hidden = new();

        public void SetTarget(Transform focus)
        {
            target = focus;
            character = focus != null ? focus.GetComponent<SoraDemoCharacter>() : null;
            motor = focus != null ? focus.GetComponent<CharacterController>() : null;
            if (FirstPerson) UpdateAvatar();
            if (focus != null)
            {
                step = 0;
                SetLook(focus.eulerAngles.y, FirstPerson ? 0 : defaultPitch);
            }
            velocity = Vector3.zero;
        }

        public void SetFirstPerson(bool enabled)
        {
            if (FirstPerson == enabled) return;
            FirstPerson = enabled;
            if (TryGetComponent(out Camera lens))
            {
                if (enabled)
                {
                    orbitFov = lens.fieldOfView;
                    orbitNear = lens.nearClipPlane;
                }
                lens.fieldOfView = enabled ? 64f : orbitFov;
                lens.nearClipPlane = enabled ? .045f : orbitNear;
            }
            UpdateAvatar();
            step = 0;
            velocity = Vector3.zero;
            SetLook(yaw, enabled ? 0 : defaultPitch);
            if (!enabled && target != null && isActiveAndEnabled) Orbit(true);
        }

        private void OnDisable() => SetFirstPerson(false);

        // Hide only this twin's body. Keep shadows, animation and the held umbrella.
        private void UpdateAvatar()
        {
            foreach (var (mesh, mode) in hidden)
                if (mesh != null) mesh.shadowCastingMode = mode;
            hidden.Clear();
            if (!FirstPerson || target == null) return;
            hiddenModel = character != null ? character.ModelId : null;
            var umbrella = target.GetComponentInChildren<SoraCharacterUmbrella>()?.Prop;
            foreach (var mesh in target.GetComponentsInChildren<Renderer>())
            {
                if (umbrella != null && mesh.transform.IsChildOf(umbrella)) continue;
                hidden.Add((mesh, mesh.shadowCastingMode));
                mesh.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        public void SetLook(float yaw, float pitch)
        {
            if (!float.IsFinite(yaw) || !float.IsFinite(pitch)) return;
            this.yaw = yaw;
            this.pitch = Mathf.Clamp(pitch, -77f, 76f);
            if (FirstPerson && target != null) EyeView(0f);
        }

        private void EyeView(float speed)
        {
            step += speed * Time.deltaTime * 4.4f;
            float amount = Mathf.Clamp01(speed / 1.62f);
            float sway = Mathf.Sin(step) * amount;
            float height = character != null && character.IsSitting ? 1.14f : 1.61f;
            height += Mathf.Sin(2f * step) * .023f * amount;
            transform.SetPositionAndRotation(target.position + Vector3.up * height,
                Quaternion.Euler(pitch + Mathf.Cos(2f * step) * .155f * amount, yaw + sway * .23f, sway * .4f));
        }

        private void LateUpdate()
        {
            if (target == null) return;

            var core = SoraDemoCore.Instance;
            bool choosingModels = core != null && core.IsChoosingModels;
            bool blocked = choosingModels || (core != null && (core.IsDialogue || core.ShiftSummary));
            if (!blocked && Input.GetKeyDown(KeyCode.V)) SetFirstPerson(!FirstPerson);
            bool canLook = FirstPerson ? !blocked : !choosingModels;
            if (canLook && (Input.GetMouseButtonDown(2) || Input.GetKeyDown(KeyCode.C)))
            {
                yaw = target.eulerAngles.y;
                pitch = FirstPerson ? 0f : defaultPitch;
            }

            if (canLook && Input.GetMouseButton(1))
            {
                // RMB drag keeps the cursor available to the IMGUI panels.
                yaw += Input.GetAxis("Mouse X") * 3.1f;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2.3f, FirstPerson ? -77f : 5f, FirstPerson ? 76f : 65f);
            }
            else if (!FirstPerson)
            {
                // Smoothly return behind character when Right Mouse Button is released
                float targetYaw = target.eulerAngles.y;
                yaw = Mathf.LerpAngle(yaw, targetYaw, Time.deltaTime * recenterSpeed);
                pitch = Mathf.Lerp(pitch, defaultPitch, Time.deltaTime * recenterSpeed);
            }

            if (FirstPerson)
            {
                if (character != null && hiddenModel != character.ModelId) UpdateAvatar();
                if (canLook)
                {
                    float turn = (Input.GetKey(KeyCode.R) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
                    yaw += turn * 150f * Time.deltaTime;
                    if ((turn != 0 || Input.GetMouseButton(1)) && (character == null || !character.IsSitting))
                        target.rotation = Quaternion.Euler(0, yaw, 0);
                }
                Vector3 motion = motor != null && motor.isGrounded && !blocked ? motor.velocity : Vector3.zero;
                motion.y = 0;
                EyeView(motion.magnitude);
                return;
            }
            if (!choosingModels) distance = Mathf.Clamp(distance - Input.mouseScrollDelta.y * 0.5f, 2.0f, 6.5f);
            Orbit(false);
        }

        private void Orbit(bool snap)
        {
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);
            Vector3 focus = target.position + Vector3.up * (character != null ? character.Height * 0.82f : 1.45f);
            Vector3 wanted = focus + rotation * new Vector3(0f, 0f, -distance);

            // Prevent camera from clipping through storefront walls and shelving
            Vector3 towards = wanted - focus;
            if (Physics.SphereCast(focus, 0.18f, towards.normalized, out RaycastHit hit, towards.magnitude, ~SoraWeather.RainCoverMask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(target)) wanted = focus + towards.normalized * Mathf.Max(0.7f, hit.distance - 0.20f);
            }
            transform.position = snap ? wanted : Vector3.SmoothDamp(transform.position, wanted, ref velocity, 0.08f);
            transform.rotation = Quaternion.LookRotation(focus - transform.position, Vector3.up);
        }
    }
}

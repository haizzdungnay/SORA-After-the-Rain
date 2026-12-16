using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Sora.AfterTheRain.Demo
{
    public enum CharacterActivity { None = 0, PosScan = 1, HandOver = 2, PickUp = 3, OpenDoor = 4 }
    public enum CharacterGesture { None = 0, Wave = 1, Nod = 2, Shake = 3 }

    [RequireComponent(typeof(Animator))]
    public sealed class SoraCharacterMotion : MonoBehaviour
    {
        private static readonly int Speed = Animator.StringToHash("Speed"), Grounded = Animator.StringToHash("IsGrounded"),
            Vertical = Animator.StringToHash("VerticalSpeed"), Jump = Animator.StringToHash("Jump"), Turn = Animator.StringToHash("Turn"),
            Idle = Animator.StringToHash("IdleAction"), Variant = Animator.StringToHash("IdleVariant"), GaitRate = Animator.StringToHash("GaitRate"),
            Action = Animator.StringToHash("Action"), ActionId = Animator.StringToHash("ActionId"), Sitting = Animator.StringToHash("Sitting"),
            Gesture = Animator.StringToHash("Gesture"), GestureId = Animator.StringToHash("GestureId");
        private static readonly RaycastHit[] hits = new RaycastHit[16];
        // Anonymous Chisa roots verified against weighted hair vertices in Blender, not inferred from screenshots.
        private static readonly string[] ChisaHairRoots = { "n214", "n220", "n241", "n298", "n321", "n329", "n356" };
        private Animator animator;
        private SoraDemoCharacter owner;
        private SoraWetSurfaces wetSurfaces;
        private SoraCharacterUmbrella umbrella;
        private float speed, turn, stillTime, nextIdle = 8, airborneTime, lastStepAt = -10, pelvisOffset, balanceShift, gestureWeight;
        private bool grounded, ready, isSitting, gestureTriggered;
        private bool hadMoveIntent;
        private int lastFoot, gestureLayer = -1;
        private Vector2 lean, secondarySway;
        private Transform[] secondary = Array.Empty<Transform>();
        private Quaternion[] secondaryRest = Array.Empty<Quaternion>();
        private readonly List<(Transform root, Transform tip, Quaternion rest)> straps = new();
        private readonly Vector3[] lockedFeet = new Vector3[2];
        private readonly bool[] planted = new bool[2];
        private readonly Vector3[] footTargets = new Vector3[2], groundNormals = new Vector3[2];
        private readonly float[] footWeights = new float[2];
        public int FootstepCount { get; private set; }
        public Vector3 LastFootstepPosition { get; private set; }
        public bool LastFootstepPhysicalGrounded { get; private set; }
        public int IdleCount { get; private set; }
        public int ActivityCount { get; private set; }
        public int GestureCount { get; private set; }
        public bool IsSitting => isSitting;
        public bool GroundedNow => grounded;
        public bool IsReady => ready;
        public bool HasGaitContacts { get; private set; }
        public int SecondaryBoneCount => secondary.Length;

        public void Initialize(SoraDemoCharacter character)
        {
            owner = character;
            animator = GetComponent<Animator>();
            ready = animator.isHuman && animator.runtimeAnimatorController != null;
            if (!ready) return;
            // SORA already locks planted feet. Unity's stabilizer retains the old pose across teleports.
            if (SoraCharacterModels.IsLocalNtr(owner.ModelId)) animator.stabilizeFeet = false;
            // Older local imports have no gait events. Let SoraWetSurfaces handle their footsteps.
            HasGaitContacts = !owner.UsesNtrAnimation || Array.Exists(animator.runtimeAnimatorController.animationClips,
                clip => clip && (clip.name == "Walking" || clip.name == "KA_Walk04") &&
                    Array.Exists(clip.events, e => e.functionName == "Footstep"));
            foreach (var parameter in animator.parameters)
                if (parameter.nameHash == GaitRate)
                {
                    var source = Resources.Load<GameObject>(SoraDemoWorld.AkikoModelResource);
                    var reference = source != null ? source.GetComponent<Animator>() : null;
                    animator.SetFloat(GaitRate, reference != null ? reference.humanScale / animator.humanScale : 1);
                    gestureLayer = animator.GetLayerIndex("ActionGesture");
                    umbrella = GetComponent<SoraCharacterUmbrella>() ?? gameObject.AddComponent<SoraCharacterUmbrella>();
                    umbrella.Initialize(owner, animator);
                    CacheSecondaryBones();
                    ResetMotion();
                    return;
                }
            ready = false;
            Debug.LogWarning("SORA: rebuild character motion with SORA/Characters/5. Upgrade Motion Library.", this);
        }

        private static bool IsSitState(AnimatorStateInfo s) => s.IsName("SitDown") || s.IsName("SitIdle") || s.IsName("StandUp");
        private static bool IsActionState(AnimatorStateInfo s) => s.IsName("PosScan") || s.IsName("HandOver") || s.IsName("PickUp") || s.IsName("OpenDoor");
        private bool IsSeatedActive => ready && (isSitting || IsSitState(animator.GetCurrentAnimatorStateInfo(0)) ||
            (animator.IsInTransition(0) && IsSitState(animator.GetNextAnimatorStateInfo(0))));
        private bool IsPerformingAction => ready && (IsActionState(animator.GetCurrentAnimatorStateInfo(0)) ||
            (animator.IsInTransition(0) && IsActionState(animator.GetNextAnimatorStateInfo(0))));
        private bool IsPlayingGesture
        {
            get
            {
                if (!ready || gestureLayer < 0) return false;
                var curr = animator.GetCurrentAnimatorStateInfo(gestureLayer);
                var next = animator.GetNextAnimatorStateInfo(gestureLayer);
                return !curr.IsName("GestureIdle") || (animator.IsInTransition(gestureLayer) && !next.IsName("GestureIdle"));
            }
        }
        private bool SuppressesUmbrellaArm
        {
            get
            {
                if (!ready) return false;
                if (IsPerformingAction) return true;
                if (gestureLayer < 0) return false;
                if (gestureTriggered && animator.GetInteger(GestureId) == (int)CharacterGesture.Wave) return true;
                var curr = animator.GetCurrentAnimatorStateInfo(gestureLayer);
                var next = animator.GetNextAnimatorStateInfo(gestureLayer);
                return curr.IsName("Wave") || (animator.IsInTransition(gestureLayer) && next.IsName("Wave"));
            }
        }

        public void PlayActivity(CharacterActivity activity)
        {
            if (!ready || activity == CharacterActivity.None || isSitting) return;
            CancelIdle();
            animator.SetInteger(ActionId, (int)activity);
            animator.ResetTrigger(Action);
            animator.SetTrigger(Action);
            ActivityCount++;
        }

        public void CancelActivity()
        {
            if (!ready) return;
            animator.ResetTrigger(Action);
            animator.SetInteger(ActionId, 0);
        }

        public void PlayGesture(CharacterGesture gesture)
        {
            if (!ready || gesture == CharacterGesture.None || gestureLayer < 0) return;
            CancelIdle();
            animator.SetInteger(GestureId, (int)gesture);
            animator.ResetTrigger(Gesture);
            animator.SetTrigger(Gesture);
            gestureTriggered = true;
            gestureWeight = 1f;
            animator.SetLayerWeight(gestureLayer, 1f);
            GestureCount++;
        }

        public void CancelGesture()
        {
            gestureTriggered = false;
            if (!ready || gestureLayer < 0) return;
            animator.ResetTrigger(Gesture);
            animator.SetInteger(GestureId, 0);
        }

        public void SetSitting(bool sitting)
        {
            if (!ready || isSitting == sitting) return;
            isSitting = sitting;
            CancelIdle();
            CancelActivity();
            animator.SetBool(Sitting, sitting);
        }

        public void CancelIdle()
        {
            stillTime = 0;
            if (ready) { animator.ResetTrigger(Idle); animator.SetInteger(Variant, 0); }
        }

        public void ResetMotion()
        {
            CancelIdle();
            CancelActivity();
            CancelGesture();
            isSitting = false;
            gestureWeight = 0;
            planted[0] = planted[1] = false;
            airborneTime = 0;
            pelvisOffset = 0;
            balanceShift = 0;
            hadMoveIntent = false;
            speed = turn = 0;
            lean = secondarySway = Vector2.zero;
            RestoreSecondary();
            umbrella?.ResetMotion();
            if (!ready) return;
            animator.ResetTrigger(Jump);
            animator.SetFloat(Speed, 0);
            animator.SetFloat(Turn, 0);
            animator.ResetTrigger("MoveStart");
            animator.ResetTrigger("MoveStop");
            animator.SetBool("Moving", false);
            animator.SetBool("MotionBlocked", false);
            animator.SetBool(Sitting, false);
            animator.Play("Locomotion", 0, 0);
            if (gestureLayer >= 0)
            {
                animator.SetLayerWeight(gestureLayer, 0);
                animator.Play("GestureIdle", gestureLayer, 0);
            }
        }

        public void Tick(float horizontalSpeed, bool isGrounded, float verticalSpeed, bool jumped, float turnRate,
            bool activeInput, float deltaTime, float steeringRate = 0, bool moveIntent = false, bool blocked = false)
        {
            if (!ready) return;
            float previousSpeed = speed;
            speed = horizontalSpeed;
            turn = turnRate;
            bool landed = !grounded && isGrounded && airborneTime > .15f;
            grounded = isGrounded;
            airborneTime = grounded ? 0 : airborneTime + deltaTime;
            animator.SetFloat(Speed, speed, .05f, deltaTime);
            animator.SetBool(Grounded, grounded);
            animator.SetFloat(Vertical, verticalSpeed);
            animator.SetFloat(Turn, turn);
            animator.SetBool("Moving", moveIntent);
            animator.SetBool("MotionBlocked", blocked);
            bool stationaryTurn = grounded && speed < .8f && Mathf.Abs(turn) > 100f;
            if (stationaryTurn) animator.ResetTrigger("MoveStop");
            if (stationaryTurn && !animator.IsInTransition(0))
            {
                var currentState = animator.GetCurrentAnimatorStateInfo(0);
                if (currentState.IsName("StopLeft") || currentState.IsName("StopRight"))
                    animator.CrossFadeInFixedTime(turn > 0 ? "TurnRight" : "TurnLeft", .1f, 0);
            }
            // Never let a trigger queued during a crossfade outlive the intent that created it.
            if (moveIntent) animator.ResetTrigger("MoveStop"); else animator.ResetTrigger("MoveStart");
            if (moveIntent || jumped || !grounded || blocked)
            {
                if (isSitting) SetSitting(false);
                CancelActivity();
            }
            if (jumped || blocked || !grounded)
            {
                animator.ResetTrigger("MoveStart");
                animator.ResetTrigger("MoveStop");
            }
            else if (!moveIntent && hadMoveIntent && previousSpeed > .25f)
            {
                animator.ResetTrigger("MoveStart");
                animator.SetInteger("StopFoot", lastFoot);
                animator.SetTrigger("MoveStop");
            }
            else if (moveIntent && !hadMoveIntent && previousSpeed < .15f)
            {
                animator.ResetTrigger("MoveStop");
                animator.SetTrigger("MoveStart");
            }
            hadMoveIntent = moveIntent;
            float settle = 1 - Mathf.Exp(-10 * deltaTime);
            float acceleration = (speed - previousSpeed) / Mathf.Max(.01f, deltaTime);
            lean = Vector2.Lerp(lean, grounded ? new Vector2(Mathf.Clamp(-acceleration * .16f, -3, 3),
                Mathf.Clamp(-steeringRate * .018f, -5, 5) * Mathf.Clamp01(speed)) : Vector2.zero, settle);
            secondarySway = Vector2.Lerp(secondarySway, new Vector2(Mathf.Clamp(acceleration * .25f, -4, 4),
                Mathf.Clamp(steeringRate * .025f, -6, 6)), settle * .55f);
            bool playingGesture = IsPlayingGesture;
            if (playingGesture) gestureTriggered = false;
            bool activeGesture = gestureTriggered || playingGesture;
            if (gestureLayer >= 0)
            {
                gestureWeight = activeGesture ? 1f : Mathf.MoveTowards(gestureWeight, 0f, deltaTime * 8f);
                animator.SetLayerWeight(gestureLayer, gestureWeight);
            }
            umbrella?.Tick(grounded, blocked, deltaTime, SuppressesUmbrellaArm);
            if (jumped) { animator.ResetTrigger(Jump); animator.SetTrigger(Jump); }
            if (activeInput || !grounded || speed > .08f || Mathf.Abs(turn) > 5 || IsSeatedActive || IsPerformingAction || activeGesture)
                CancelIdle();
            else if ((stillTime += deltaTime) >= nextIdle && animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"))
            {
                stillTime = 0;
                nextIdle = Random.Range(9f, 15f);
                animator.SetInteger(Variant, umbrella != null && umbrella.IsReady && umbrella.IsCarried ? 1 : Random.Range(1, 3));
                animator.SetTrigger(Idle);
                umbrella?.AdjustGrip();
                IdleCount++;
            }
            if (landed) Contact(-1, 1.25f);
            if (!grounded) planted[0] = planted[1] = false;
        }

        // Imported clips send one event per planted foot; blended clips are filtered to avoid double hits.
        public void Footstep(AnimationEvent contact)
        {
            bool closingStep = contact.animatorStateInfo.IsName("StopLeft") || contact.animatorStateInfo.IsName("StopRight");
            if (!ready || !grounded || speed < .1f && !closingStep || contact.animatorClipInfo.weight < .35f) return;
            lastFoot = contact.intParameter;
            Contact(contact.intParameter, Mathf.Lerp(.65f, 1, speed / 5));
        }

        private void Contact(int foot, float volume)
        {
            if (owner == null || Time.time - lastStepAt < .12f) return;
            lastStepAt = Time.time;
            if (wetSurfaces == null) wetSurfaces = FindFirstObjectByType<SoraWetSurfaces>();
            var bone = foot == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot;
            Vector3 position = foot < 0 ? owner.transform.position : animator.GetBoneTransform(bone).position;
            LastFootstepPosition = position;
            LastFootstepPhysicalGrounded = owner.GetComponent<CharacterController>().isGrounded;
            wetSurfaces?.PlayFootstep(owner, position, volume);
            FootstepCount++;
        }

        private void OnAnimatorIK(int layer)
        {
            if (!ready || owner == null) return;
            if (layer == 0) { umbrella?.ApplyHandIK(); umbrella?.ApplyNtrHandPoseFallback(); }
            if (layer == 1) { umbrella?.ApplyHandIK(); umbrella?.ApplyNtrHandPoseFallback(); return; }
            if (layer != 0) return;
            var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest != null)
            {
                var offset = Quaternion.AngleAxis(lean.x, owner.transform.right) * Quaternion.AngleAxis(lean.y, owner.transform.forward);
                animator.SetBoneLocalRotation(HumanBodyBones.Chest,
                    Quaternion.Inverse(chest.parent.rotation) * offset * chest.rotation);
            }
            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0);
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0);
            animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0);
            if (!grounded || IsSeatedActive)
            {
                balanceShift = 0;
                pelvisOffset = Mathf.MoveTowards(pelvisOffset, 0, Time.deltaTime * (IsSeatedActive ? 4 : 2));
                animator.bodyPosition += Vector3.up * pelvisOffset;
                return;
            }
            float lowerBody = 0;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            var next = animator.GetNextAnimatorStateInfo(0);
            bool performingAction = IsPerformingAction;
            bool settling = performingAction || state.IsName("MoveStart") || state.IsName("StopLeft") || state.IsName("StopRight") ||
                animator.IsInTransition(0) && (next.IsName("MoveStart") || next.IsName("StopLeft") || next.IsName("StopRight"));
            for (int i = 0; i < 2; i++)
            {
                footWeights[i] = 0;
                var goal = i == 0 ? AvatarIKGoal.LeftFoot : AvatarIKGoal.RightFoot;
                Vector3 foot = animator.GetIKPosition(goal);
                float sole = i == 0 ? animator.leftFeetBottomHeight : animator.rightFeetBottomHeight;
                // Probe under the planted sole, even when the idle pose shifts over a step edge.
                Vector3 probe = foot;
                if (planted[i] && speed < .1f && !settling && Mathf.Abs(turn) < 45 &&
                    Vector3.Distance(foot, lockedFeet[i]) < .25f)
                {
                    probe.x = lockedFeet[i].x;
                    probe.z = lockedFeet[i].z;
                }
                int count = Physics.RaycastNonAlloc(probe + Vector3.up * .35f, Vector3.down, hits, .75f, ~0, QueryTriggerInteraction.Ignore);
                float nearest = float.MaxValue;
                RaycastHit ground = default;
                if (count == hits.Length) { planted[i] = false; continue; }
                for (int h = 0; h < count; h++)
                    if (!(hits[h].collider is CharacterController) && hits[h].normal.y > .65f && hits[h].distance < nearest)
                    { ground = hits[h]; nearest = ground.distance; }
                if (ground.collider == null) { planted[i] = false; continue; }
                Vector3 target = ground.point + ground.normal * sole;
                float clearance = foot.y - target.y;
                float weight = speed < .1f && !settling ? 1 : Mathf.InverseLerp(.14f, .025f, clearance);
                if (speed < .1f && !settling && Mathf.Abs(turn) < 45) lowerBody = Mathf.Min(lowerBody, -clearance);
                bool stance = weight > .8f && Mathf.Abs(turn) < 45;
                if (stance && (!planted[i] || Vector3.Distance(lockedFeet[i], target) > .3f * owner.Height / 1.65f))
                    lockedFeet[i] = target;
                planted[i] = stance;
                if (stance) { target.x = lockedFeet[i].x; target.z = lockedFeet[i].z; }
                target.y = Mathf.Clamp(target.y, foot.y - .24f, foot.y + .2f);
                footTargets[i] = target;
                groundNormals[i] = ground.normal;
                footWeights[i] = weight;
            }
            // Lower only the visual pelvis on split-height support; collision and actor root stay unchanged.
            pelvisOffset = Mathf.MoveTowards(pelvisOffset, Mathf.Clamp(lowerBody, -.22f, 0), Time.deltaTime * 1.5f);
            float balance = !performingAction && speed < .08f && !settling && Mathf.Abs(turn) < 5 ? Mathf.Sin(Time.time * .8f) * .01f * owner.Height : 0;
            balanceShift = Mathf.MoveTowards(balanceShift, balance, Time.deltaTime * .08f);
            animator.bodyPosition += Vector3.up * pelvisOffset + owner.transform.right * balanceShift;
            for (int i = 0; i < 2; i++)
            {
                var goal = i == 0 ? AvatarIKGoal.LeftFoot : AvatarIKGoal.RightFoot;
                float weight = footWeights[i];
                animator.SetIKPositionWeight(goal, weight);
                animator.SetIKRotationWeight(goal, weight);
                if (weight <= 0) continue;
                animator.SetIKPosition(goal, footTargets[i]);
                animator.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, groundNormals[i]) * animator.GetIKRotation(goal));
            }
        }

        private void CacheSecondaryBones()
        {
            RestoreSecondary();
            var human = new HashSet<Transform>();
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++) human.Add(animator.GetBoneTransform((HumanBodyBones)i));
            bool Garment(Transform bone) => bone != null && (bone.name.IndexOf("hair", StringComparison.OrdinalIgnoreCase) >= 0 ||
                bone.name.IndexOf("skirt", StringComparison.OrdinalIgnoreCase) >= 0 || bone.name.IndexOf("coat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                owner.ModelId == "Chisa" && Array.IndexOf(ChisaHairRoots, bone.name) >= 0);
            var bones = new List<Transform>();
            var skinnedBones = new HashSet<Transform>();
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>()) foreach (var bone in skin.bones) if (bone != null) skinnedBones.Add(bone);
            foreach (var bone in skinnedBones)
                if (Garment(bone) && !Garment(bone.parent) && !human.Contains(bone) && bone.childCount > 0 &&
                    bone.GetComponent<Renderer>() == null && bones.Count < 32) bones.Add(bone);
            secondary = bones.ToArray();
            secondaryRest = Array.ConvertAll(secondary, bone => bone.localRotation);
            straps.Clear();
            if (owner.ModelId == "ShinanoClothNTR")
                foreach (var root in skinnedBones)
                    if (root.name == "BeltB1.L" || root.name == "BeltB1.R")
                    {
                        var tip = root;
                        while (tip.childCount == 1) tip = tip.GetChild(0);
                        if (tip != root) straps.Add((root, tip, root.localRotation));
                    }
        }

        private void RestoreSecondary()
        {
            for (int i = 0; i < secondary.Length; i++) if (secondary[i] != null) secondary[i].localRotation = secondaryRest[i];
            foreach (var strap in straps) if (strap.root != null) strap.root.localRotation = strap.rest;
        }

        private void Update() => RestoreSecondary();

        private void LateUpdate()
        {
            if (!ready || owner == null) return;
            if (owner.ModelId == "ShinanoClothNTR")
            {
                ClearSleeve(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand, -1);
                if (!owner.HasUmbrella) ClearSleeve(HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, 1);
            }
            // ponytail: existing dedicated garment roots only; authored per-rig constraints replace this bounded sway after art QA.
            var offset = Quaternion.AngleAxis(secondarySway.x, owner.transform.right) * Quaternion.AngleAxis(secondarySway.y, owner.transform.forward);
            foreach (var bone in secondary) if (bone != null) bone.rotation = offset * bone.rotation;
            // ponytail: hang the two sweater straps from their shoulders until cloth constraints are authored.
            foreach (var (root, tip, _) in straps)
            {
                Vector3 trail = Vector3.down - owner.transform.forward * (.32f + .075f * speed);
                root.rotation = Quaternion.FromToRotation(tip.position - root.position, trail) * root.rotation;
            }
        }

        // ponytail: approximate the flared sweater hem until the rig has cloth collision.
        private void ClearSleeve(HumanBodyBones armId, HumanBodyBones handId, int side)
        {
            var arm = animator.GetBoneTransform(armId);
            var wrist = animator.GetBoneTransform(handId);
            var reach = wrist.position - arm.position;
            float down = Mathf.InverseLerp(.21f, .38f, -reach.y);
            if (down <= 0) return;
            var offset = wrist.position - animator.GetBoneTransform(HumanBodyBones.Hips).position;
            offset.y = 0;
            float clearance = Mathf.Clamp(.325f - offset.magnitude, 0, .135f) * down;
            if (clearance > 0)
                arm.rotation = Quaternion.FromToRotation(reach, reach + owner.transform.right * (side * clearance)) * arm.rotation;
        }

        private void OnDisable() { RestoreSecondary(); if (umbrella != null) umbrella.enabled = false; }
        private void OnEnable() { if (umbrella != null) umbrella.enabled = true; }
    }
}

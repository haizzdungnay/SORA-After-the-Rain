using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sora.AfterTheRain.Demo.Tests
{
    public sealed class CharacterMotionTests
    {
        private static GameObject NtrPrefab(string id)
        {
            var prefab = SoraCharacterModels.Find(id).Prefab;
            if (prefab == null) Assert.Ignore("Local NTR Master package absent: " + id);
            return prefab;
        }

        [Test]
        public void FirstPersonSwitchesTwinsAndRestoresOrbitAndVisibility()
        {
            var camera = new GameObject("camera").AddComponent<Camera>();
            var first = GameObject.CreatePrimitive(PrimitiveType.Capsule).GetComponent<Renderer>();
            var second = GameObject.CreatePrimitive(PrimitiveType.Capsule).GetComponent<Renderer>();
            try
            {
                camera.fieldOfView = 59f;
                camera.nearClipPlane = .15f;
                first.shadowCastingMode = ShadowCastingMode.TwoSided;
                second.shadowCastingMode = ShadowCastingMode.On;
                second.transform.position = new Vector3(9f, .2f, 2f);
                var follow = camera.gameObject.AddComponent<SoraThirdPersonCamera>();
                follow.SetTarget(first.transform);
                Assert.That(follow.FirstPerson, Is.False);
                follow.distance = 4.8f;
                follow.SetLook(112f, -12f);
                var heading = camera.transform.forward;
                Assert.That(Vector3.Dot(heading, Quaternion.Euler(-12f, 112f, 0) * Vector3.forward), Is.GreaterThan(.999f));
                Assert.That(first.transform.forward, Is.EqualTo(Vector3.forward));
                follow.SetFirstPerson(true);
                Assert.That(Vector3.Dot(camera.transform.forward, heading), Is.GreaterThan(.999f));
                follow.SetLook(90f, 0f);
                Assert.That(camera.fieldOfView, Is.EqualTo(64f));
                Assert.That(Vector3.Dot(camera.transform.forward, Vector3.right), Is.GreaterThan(.999f));
                Assert.That(first.shadowCastingMode, Is.EqualTo(ShadowCastingMode.ShadowsOnly));
                follow.SetTarget(second.transform);
                Assert.That(Vector3.Dot(camera.transform.forward, Vector3.right), Is.GreaterThan(.999f));
                Assert.That(camera.transform.position.y, Is.EqualTo(1.81f).Within(.001f));
                Assert.That(first.shadowCastingMode, Is.EqualTo(ShadowCastingMode.TwoSided));
                Assert.That(second.shadowCastingMode, Is.EqualTo(ShadowCastingMode.ShadowsOnly));
                follow.SetFirstPerson(false);
                Assert.That(camera.transform.position.x, Is.EqualTo(9f - 4.8f).Within(.001f));
                Assert.That(Vector3.Dot(camera.transform.forward, Vector3.right), Is.GreaterThan(.999f));
                Assert.That(second.shadowCastingMode, Is.EqualTo(ShadowCastingMode.On));
                Assert.That(camera.fieldOfView, Is.EqualTo(59f).Within(.001f));
                Assert.That(camera.nearClipPlane, Is.EqualTo(.15f).Within(.001f));
            }
            finally
            {
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(first.gameObject);
                Object.DestroyImmediate(second.gameObject);
            }
        }

        [Test]
        public void OrbitClearsCloseWallsWithoutChangingZoomOrLeavingTheTwinHidden()
        {
            var camera = new GameObject("camera").AddComponent<SoraThirdPersonCamera>();
            var actor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                actor.transform.position = new Vector3(100, 100, 100);
                var mesh = actor.GetComponent<Renderer>();
                var original = mesh.shadowCastingMode;
                wall.transform.localScale = new Vector3(2, 4, .1f);
                wall.transform.position = actor.transform.position + new Vector3(0, 1.4f, -.6f);
                Physics.SyncTransforms();
                camera.SetTarget(actor.transform);
                float zoom = camera.distance;
                camera.SetLook(0, 0);
                Assert.That(actor.transform.position.z - camera.transform.position.z, Is.InRange(.2f, .4f));
                Assert.That(camera.FirstPerson, Is.False);
                Assert.That(mesh.shadowCastingMode, Is.EqualTo(ShadowCastingMode.ShadowsOnly));
                camera.SetLook(90, 0);
                Assert.That(actor.transform.position.x - camera.transform.position.x, Is.EqualTo(zoom).Within(.001f));
                Assert.That(mesh.shadowCastingMode, Is.EqualTo(original));
            }
            finally
            {
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(actor);
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void MotionUpgradePreservesLegacySourceBlendTreeAndClipBindings()
        {
            var controller = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(
                "Assets/SORA/Characters/SweaterGirl/TeiAkiko.controller");
            Assert.That(controller, Is.Not.Null);
            Assert.That(controller.layers[0].stateMachine.defaultState.motion, Is.TypeOf<UnityEditor.Animations.BlendTree>());
            Assert.That(controller.animationClips.Select(c => c.name).Distinct(), Is.EquivalentTo(new[] { "Idle", "Walk", "Run" }));
        }

        [TestCase("Locomotion")]
        [TestCase("Land")]
        [TestCase("TurnLeft")]
        [TestCase("TurnRight")]
        [TestCase("IdleLookAround")]
        [TestCase("IdleStretch")]
        [TestCase("MoveStart")]
        [TestCase("StopLeft")]
        [TestCase("StopRight")]
        public void PhysicsApprovedJumpInterruptsGroundedActionsImmediately(string initialState)
        {
            var prefab = NtrPrefab("RenNTR");
            Assert.That(prefab, Is.Not.Null);
            var go = Object.Instantiate(prefab);
            try
            {
                var animator = go.GetComponent<Animator>();
                animator.SetInteger("IdleVariant", initialState == "IdleStretch" ? 2 : 1);
                animator.Play(initialState, 0, .1f);
                animator.Update(0);
                // Move already reports airborne on the launch frame: physics is the jump authority.
                animator.SetBool("IsGrounded", false);
                animator.SetFloat("VerticalSpeed", 4.2f);
                animator.SetTrigger("Jump");
                for (int i = 0; i < 6; i++) animator.Update(.02f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Jump"), Is.True, initialState);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase("RenNTR", "Walking", 8, 23, 0)]
        [TestCase("RenNTR", "Running", 1, 12, 1)]
        [TestCase("ShinanoClothNTR", "KA_Walk04", 10, 30, 1)]
        [TestCase("ShinanoClothNTR", "KA_Run01", 1, 12, 0)]
        public void GaitClipsCarryTwoAlternatingFootContacts(string id, string name, int first, int second, int foot)
        {
            var animator = NtrPrefab(id).GetComponent<Animator>();
            var clip = animator.runtimeAnimatorController.animationClips.First(c => c.name == name);
            var contacts = clip.events.Where(e => e.functionName == "Footstep").OrderBy(e => e.time).ToArray();
            Assert.That(contacts.Select(e => e.intParameter), Is.EqualTo(new[] { foot, 1 - foot }));
            Assert.That(contacts[0].time, Is.EqualTo(first / 30f).Within(.001f));
            Assert.That(contacts[1].time, Is.EqualTo(second / 30f).Within(.001f));
        }

        [TestCase("MoveStart", 0)]
        [TestCase("StopLeft", 1)]
        [TestCase("StopRight", 0)]
        public void StartAndClosingStepsCarryOneContact(string name, int foot)
        {
            var animator = NtrPrefab("RenNTR").GetComponent<Animator>();
            var clip = animator.runtimeAnimatorController.animationClips.First(c => c.name == name);
            var contact = clip.events.Single(e => e.functionName == "Footstep");
            Assert.That(contact.intParameter, Is.EqualTo(foot));
            Assert.That(contact.time / clip.length, Is.EqualTo(.8f).Within(.015f));
        }

        [Test]
        public void IdleVariationCancelsOnMovementAndMenuActivity()
        {
            var root = new GameObject("motion idle test");
            try
            {
                root.AddComponent<CharacterController>();
                var character = root.AddComponent<SoraDemoCharacter>();
                character.InitializeAppearance(0);
                NtrPrefab("RenNTR");
                Assert.That(character.TrySetModel("RenNTR"), Is.True);
                var motion = root.GetComponentInChildren<SoraCharacterMotion>();
                var animator = root.GetComponentInChildren<Animator>();
                animator.Rebind();
                animator.Update(0);
                motion.Tick(0, true, -2, false, 0, false, 8.1f);
                for (int i = 0; i < 15; i++) animator.Update(.02f);
                Assert.That(motion.IdleCount, Is.EqualTo(1));
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"), Is.False);
                motion.Tick(0, true, -2, false, 0, true, .02f);
                for (int i = 0; i < 8; i++) animator.Update(.02f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"), Is.True);
                motion.Tick(0, true, -2, false, 0, true, 20);
                Assert.That(motion.IdleCount, Is.EqualTo(1), "Menus/movement must not schedule another idle.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(.02f)]
        [TestCase(.1f)]
        public void JumpRejectsAirborneSecondPressAndLandsOnce(float deltaTime)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var root = new GameObject("motion physics test");
            try
            {
                floor.transform.position = new Vector3(0, -.5f, 0);
                floor.transform.localScale = new Vector3(20, 1, 20);
                var cc = root.AddComponent<CharacterController>();
                cc.height = 1.8f;
                cc.center = Vector3.up * .9f;
                cc.radius = .25f;
                var character = root.AddComponent<SoraDemoCharacter>();
                character.InitializeAppearance(0);
                Physics.SyncTransforms();
                for (int i = 0; i < 5; i++) character.Move(Vector3.zero, 0, false, 0, .02f);
                Assert.That(cc.isGrounded, Is.True);
                float peak = 0;
                for (int i = 0; i < Mathf.CeilToInt(1.6f / deltaTime); i++)
                {
                    character.Move(Vector3.zero, 0, i == 0 || i == Mathf.RoundToInt(.16f / deltaTime), 0, deltaTime);
                    peak = Mathf.Max(peak, root.transform.position.y);
                }
                Assert.That(peak, Is.InRange(.65f, 1.05f), "A second airborne press must not add jump height.");
                Assert.That(cc.isGrounded, Is.True);
                Assert.That(root.transform.position.y, Is.EqualTo(0).Within(.08f));
                Vector3 before = root.transform.position;
                character.Move(new Vector3(float.NaN, 0, 0), 5, false, 0, .02f);
                Assert.That(root.transform.position, Is.EqualTo(before), "Invalid motion must not corrupt transforms.");
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(floor); }
        }

        [TestCase("ShinanoClothNTR")]
        [TestCase("RenNTR")]
        public void UmbrellaLayerRaisesArmWithoutChangingLegsOrRoot(string model)
        {
            var go = Object.Instantiate(NtrPrefab(model));
            try
            {
                var animator = go.GetComponent<Animator>();
                var controller = (UnityEditor.Animations.AnimatorController)animator.runtimeAnimatorController;
                var upper = controller.layers[1];
                Assert.That(upper.name, Is.EqualTo("Umbrella"));
                Assert.That(upper.iKPass, Is.True);
                Assert.That(upper.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK), Is.True);
                foreach (var part in new[] { AvatarMaskBodyPart.Root, AvatarMaskBodyPart.Body, AvatarMaskBodyPart.LeftLeg, AvatarMaskBodyPart.RightLeg, AvatarMaskBodyPart.LeftArm })
                    Assert.That(upper.avatarMask.GetHumanoidBodyPartActive(part), Is.False, part.ToString());
                animator.SetFloat("Speed", 1.25f);
                animator.SetFloat("GaitRate", 1);
                animator.Play("Locomotion", 0, .3f);
                animator.Update(0);
                var left = animator.GetBoneTransform(HumanBodyBones.LeftFoot).position;
                var right = animator.GetBoneTransform(HumanBodyBones.RightFoot).position;
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
                var hand = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
                animator.SetLayerWeight(1, 1);
                animator.Play("UmbrellaHold", 1, 0);
                animator.Update(0);
                Assert.That(Vector3.Distance(left, animator.GetBoneTransform(HumanBodyBones.LeftFoot).position), Is.LessThan(.003f));
                Assert.That(Vector3.Distance(right, animator.GetBoneTransform(HumanBodyBones.RightFoot).position), Is.LessThan(.003f));
                Assert.That(Vector3.Distance(hips, animator.GetBoneTransform(HumanBodyBones.Hips).position), Is.LessThan(.003f));
                Assert.That(Vector3.Distance(hand, animator.GetBoneTransform(HumanBodyBones.RightHand).position), Is.GreaterThan(.08f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void UmbrellaStartsEmptyHandedEvenWhenItRains()
        {
            var root = new GameObject("optional umbrella test");
            try
            {
                root.AddComponent<CharacterController>();
                var character = root.AddComponent<SoraDemoCharacter>();
                character.InitializeAppearance(0);
                NtrPrefab("RenNTR");
                Assert.That(character.TrySetModel("RenNTR"), Is.True);
                var umbrella = root.GetComponentInChildren<SoraCharacterUmbrella>();
                var animator = root.GetComponentInChildren<Animator>();
                Assert.That(umbrella.IsReady, Is.True);
                Assert.That(umbrella.Prop.gameObject.activeSelf, Is.False, "No umbrella before choosing to take one at the rack.");
                umbrella.AdvanceContext(.9f, false, true, 2);
                Assert.That(umbrella.WantsOpen, Is.False, "Rain must never equip an umbrella.");
                Assert.That(animator.GetLayerWeight(1), Is.Zero, "Free right arm before pickup.");
                Assert.That(animator.GetLayerWeight(2), Is.Zero, "Free fingers before pickup.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void UmbrellaDebouncesShelterAndResetsWithoutDuplicateProps()
        {
            var root = new GameObject("umbrella lifecycle test");
            try
            {
                root.AddComponent<CharacterController>();
                var character = root.AddComponent<SoraDemoCharacter>();
                character.InitializeAppearance(0);
                NtrPrefab("RenNTR");
                Assert.That(character.TrySetModel("RenNTR"), Is.True);
                var umbrella = root.GetComponentInChildren<SoraCharacterUmbrella>();
                Assert.That(umbrella.IsReady, Is.True);
                character.SetUmbrellaCarried(true);
                umbrella.AdvanceContext(.65f, false, true, .3f);
                umbrella.AdvanceContext(.65f, false, true, .6f);
                Assert.That(umbrella.WantsOpen && umbrella.OpenAmount > .99f, Is.True);
                umbrella.AdvanceContext(.65f, true, true, .08f);
                Assert.That(umbrella.WantsOpen, Is.True, "Door-edge flicker must not close the umbrella.");
                umbrella.AdvanceContext(.65f, false, true, .08f);
                umbrella.AdvanceContext(.65f, true, true, .3f);
                umbrella.AdvanceContext(.65f, true, true, .6f);
                Assert.That(umbrella.WantsOpen || umbrella.OpenAmount > .01f, Is.False);
                Assert.That(umbrella.Prop.gameObject.activeSelf, Is.True, "Folded umbrella stays in hand.");
                Assert.That(umbrella.Prop.GetComponentsInChildren<Collider>(), Is.Empty);
                var first = umbrella.Prop;
                Assert.That(character.TrySetModel("RenNTR"), Is.True);
                character.ResetMotion();
                Assert.That(root.GetComponentsInChildren<SoraCharacterUmbrella>().Length, Is.EqualTo(1));
                Assert.That(umbrella.Prop, Is.SameAs(first));
                Assert.That(umbrella.OpenAmount, Is.Zero);
                umbrella.AdvanceContext(.65f, false, true, 1);
                umbrella.enabled = false;
                float disabledLift = umbrella.Lift;
                umbrella.AdvanceContext(.65f, false, true, 1);
                Assert.That(umbrella.Lift, Is.EqualTo(disabledLift), "Disabled visuals must not advance; actual OnDisable reset is covered in Play Mode.");
                character.ResetMotion();
                Assert.That(root.GetComponentInChildren<Animator>().GetLayerWeight(1), Is.Zero, "Reset must not revive a disabled arm override.");
                Assert.That(root.GetComponentInChildren<Animator>().GetLayerWeight(2), Is.Zero);
                umbrella.enabled = true;
                Assert.That(character.TrySetModel("KevinNTR"), Is.True);
                Assert.That(root.GetComponentsInChildren<SoraCharacterUmbrella>().Length, Is.EqualTo(1));
                umbrella = root.GetComponentInChildren<SoraCharacterUmbrella>();
                Assert.That(character.HasUmbrella && umbrella.Prop.gameObject.activeSelf, Is.True, "Model changes keep the chosen umbrella.");
                umbrella.AdvanceContext(.65f, false, true, 1);
                character.SetUmbrellaCarried(false);
                Assert.That(umbrella.WantsOpen || umbrella.Prop.gameObject.activeSelf, Is.False, "Returning an open umbrella clears the prop immediately.");
                Assert.That(root.GetComponentInChildren<Animator>().GetLayerWeight(1), Is.Zero);
                Assert.That(root.GetComponentInChildren<Animator>().GetLayerWeight(2), Is.Zero);
                character.ResetMotion();
                umbrella.AdvanceContext(.65f, false, true, 1);
                Assert.That(umbrella.WantsOpen || umbrella.Prop.gameObject.activeSelf, Is.False, "Rain/reset must not re-equip returned umbrellas.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ShelterProbeFindsNonDefaultLayerRoofAndIgnoresCharacters()
        {
            var rain = new GameObject("shelter test").AddComponent<SoraWeather>();
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                roof.layer = 8;
                roof.transform.position = new Vector3(0, 3, 0);
                roof.transform.localScale = new Vector3(3, .1f, 3);
                Physics.SyncTransforms();
                Assert.That(rain.IsSheltered(Vector3.up), Is.True);
                roof.SetActive(false);
                Physics.SyncTransforms();
                Assert.That(rain.IsSheltered(Vector3.up), Is.False);
            }
            finally { Object.DestroyImmediate(roof); Object.DestroyImmediate(rain.gameObject); }
        }

        [TestCase("StopLeft")]
        [TestCase("StopRight")]
        public void StopKeepsClosingFootMotionAndResumesOnIntent(string state)
        {
            var go = Object.Instantiate(NtrPrefab("RenNTR"));
            try
            {
                var animator = go.GetComponent<Animator>();
                animator.SetBool("IsGrounded", true);
                animator.Play(state, 0, .05f);
                animator.Update(0);
                var foot = animator.GetBoneTransform(state == "StopLeft" ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
                Vector3 first = foot.position;
                for (int i = 0; i < 10; i++) animator.Update(.02f);
                Assert.That(Vector3.Distance(first, foot.position), Is.GreaterThan(.015f), "Closing foot must keep moving after root speed reaches zero.");
                animator.SetBool("Moving", true);
                for (int i = 0; i < 5; i++) animator.Update(.02f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"), Is.True);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase("MoveStart")]
        [TestCase("StopLeft")]
        [TestCase("StopRight")]
        public void MenuInterruptsGroundedMotionDuringCrossfade(string state)
        {
            var go = Object.Instantiate(NtrPrefab("RenNTR"));
            try
            {
                var animator = go.GetComponent<Animator>();
                animator.SetBool("IsGrounded", true);
                animator.SetBool("Moving", state == "MoveStart");
                animator.Play("Locomotion", 0, .2f); animator.Update(0);
                animator.CrossFadeInFixedTime(state, .15f); animator.Update(.02f);
                animator.SetBool("MotionBlocked", true);
                for (int i = 0; i < 15; i++) animator.Update(.02f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"), Is.True);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase("ShinanoClothNTR")]
        [TestCase("ShinanoServantNTR")]
        [TestCase("KevinNTR")]
        [TestCase("RenNTR")]
        public void ExistingFingerChainsCloseWithNativeGripLayer(string model)
        {
            var go = Object.Instantiate(NtrPrefab(model));
            try
            {
                var animator = go.GetComponent<Animator>();
                var distal = animator.GetBoneTransform(HumanBodyBones.RightIndexDistal);
                Assert.That(distal, Is.Not.Null, model + " existing fingers must be mapped");
                animator.Play("Locomotion", 0, 0); animator.Update(0);
                var first = distal.position;
                var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot).position;
                animator.SetLayerWeight(2, 1);
                animator.Play("UmbrellaGrip", 2, 0); animator.Update(0);
                Assert.That(Vector3.Distance(first, distal.position), Is.GreaterThan(.003f), model + " finger muscle must close the hand");
                Assert.That(Vector3.Distance(foot, animator.GetBoneTransform(HumanBodyBones.LeftFoot).position), Is.LessThan(.003f), "Finger mask must preserve leg pose.");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase("PosScan", 1)]
        [TestCase("HandOver", 2)]
        [TestCase("PickUp", 3)]
        [TestCase("OpenDoor", 4)]
        public void ActivityClipsTriggerInterruptAndReturnToLocomotion(string state, int id)
        {
            var go = Object.Instantiate(NtrPrefab("RenNTR"));
            try
            {
                var animator = go.GetComponent<Animator>();
                animator.SetBool("IsGrounded", true);
                animator.Play("Locomotion", 0, 0);
                animator.Update(0);
                animator.SetInteger("ActionId", id);
                animator.SetTrigger("Action");
                for (int i = 0; i < 8; i++) animator.Update(.02f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName(state) ||
                    animator.GetNextAnimatorStateInfo(0).IsName(state), Is.True, state + " should enter.");
                animator.SetBool("Moving", true);
                for (int i = 0; i < 6; i++) animator.Update(.02f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"), Is.True, state + " should cancel on move.");
                animator.SetBool("Moving", false);
                animator.SetInteger("ActionId", id);
                animator.SetTrigger("Action");
                for (int i = 0; i < 8; i++) animator.Update(.02f);
                animator.SetBool("IsGrounded", false);
                animator.SetFloat("VerticalSpeed", 4.2f);
                animator.SetTrigger("Jump");
                for (int i = 0; i < 6; i++) animator.Update(.02f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Jump"), Is.True, state + " should yield to jump.");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void SitLifecycleTransitionsAndCancelsOnMovement()
        {
            var go = Object.Instantiate(NtrPrefab("ShinanoClothNTR"));
            try
            {
                var animator = go.GetComponent<Animator>();
                animator.SetBool("IsGrounded", true);
                animator.Play("Locomotion", 0, 0);
                animator.Update(0);
                animator.SetBool("Sitting", true);
                for (int i = 0; i < 10; i++) animator.Update(.02f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("SitDown") ||
                    animator.GetNextAnimatorStateInfo(0).IsName("SitDown") ||
                    animator.GetCurrentAnimatorStateInfo(0).IsName("SitIdle"), Is.True);
                for (int i = 0; i < 35; i++) animator.Update(.03f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("SitIdle"), Is.True);
                animator.SetBool("Sitting", false);
                for (int i = 0; i < 8; i++) animator.Update(.02f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("StandUp") ||
                    animator.GetNextAnimatorStateInfo(0).IsName("StandUp"), Is.True);
                for (int i = 0; i < 35; i++) animator.Update(.03f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"), Is.True);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase("Wave", 1)]
        [TestCase("Nod", 2)]
        [TestCase("Shake", 3)]
        public void ActionGestureLayerMovesUpperBodyWithoutDisturbingLegsOrRoot(string state, int id)
        {
            var go = Object.Instantiate(NtrPrefab("ShinanoClothNTR"));
            try
            {
                var animator = go.GetComponent<Animator>();
                var controller = (UnityEditor.Animations.AnimatorController)animator.runtimeAnimatorController;
                Assert.That(controller.layers[3].name, Is.EqualTo("ActionGesture"));
                var mask = controller.layers[3].avatarMask;
                Assert.That(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm), Is.True);
                Assert.That(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Head), Is.True);
                foreach (var part in new[] { AvatarMaskBodyPart.Root, AvatarMaskBodyPart.LeftLeg, AvatarMaskBodyPart.RightLeg })
                    Assert.That(mask.GetHumanoidBodyPartActive(part), Is.False, part.ToString());
                animator.Play("Locomotion", 0, 0);
                animator.Update(0);
                var left = animator.GetBoneTransform(HumanBodyBones.LeftFoot).position;
                var right = animator.GetBoneTransform(HumanBodyBones.RightFoot).position;
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
                var headRot = animator.GetBoneTransform(HumanBodyBones.Head).rotation;
                var hand = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
                animator.SetLayerWeight(3, 1);
                animator.SetInteger("GestureId", id);
                animator.SetTrigger("Gesture");
                for (int i = 0; i < 10; i++) animator.Update(.025f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(3).IsName(state) ||
                    animator.GetNextAnimatorStateInfo(3).IsName(state), Is.True, state + " active on gesture layer.");
                Assert.That(Vector3.Distance(left, animator.GetBoneTransform(HumanBodyBones.LeftFoot).position), Is.LessThan(.003f));
                Assert.That(Vector3.Distance(right, animator.GetBoneTransform(HumanBodyBones.RightFoot).position), Is.LessThan(.003f));
                Assert.That(Vector3.Distance(hips, animator.GetBoneTransform(HumanBodyBones.Hips).position), Is.LessThan(.003f));
                bool upperMoved = Vector3.Distance(hand, animator.GetBoneTransform(HumanBodyBones.RightHand).position) > .05f ||
                    Quaternion.Angle(headRot, animator.GetBoneTransform(HumanBodyBones.Head).rotation) > 4f;
                Assert.That(upperMoved, Is.True, state + " must animate upper body.");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void UmbrellaArmYieldsDuringActivityAndRestoresWithoutDroppingProp()
        {
            var root = new GameObject("umbrella activity yield test");
            try
            {
                root.AddComponent<CharacterController>();
                var character = root.AddComponent<SoraDemoCharacter>();
                character.InitializeAppearance(0);
                NtrPrefab("RenNTR");
                Assert.That(character.TrySetModel("RenNTR"), Is.True);
                var motion = root.GetComponentInChildren<SoraCharacterMotion>();
                var umbrella = root.GetComponentInChildren<SoraCharacterUmbrella>();
                var animator = root.GetComponentInChildren<Animator>();
                character.SetUmbrellaCarried(true);
                umbrella.AdvanceContext(.65f, false, true, 1f);
                Assert.That(umbrella.OpenAmount, Is.GreaterThan(.99f));
                character.PerformActivity(CharacterActivity.PosScan);
                for (int i = 0; i < 12; i++)
                {
                    motion.Tick(0, true, -2, false, 0, false, .03f);
                    animator.Update(.03f);
                }
                Assert.That(umbrella.ArmWeight, Is.LessThan(.05f));
                Assert.That(umbrella.Prop.gameObject.activeSelf, Is.True);
                for (int i = 0; i < 30; i++)
                {
                    motion.Tick(0, true, -2, false, 0, false, .03f);
                    animator.Update(.03f);
                }
                Assert.That(umbrella.ArmWeight, Is.GreaterThan(.95f));
                Assert.That(umbrella.Prop.gameObject.activeSelf, Is.True);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}

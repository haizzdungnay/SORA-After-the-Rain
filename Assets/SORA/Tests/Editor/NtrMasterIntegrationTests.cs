using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Sora.AfterTheRain.Demo.Tests
{
    public sealed class NtrMasterIntegrationTests
    {
        [Test]
        public void LocalNtrCharacterUsesGameplayControllerWithoutVisualColliders()
        {
            var prefab = Resources.Load<GameObject>(SoraCharacterModels.ResourceFolder + "ShinanoServantNTR");
            if (prefab == null) Assert.Ignore("Local NTR Master Resources prefab is not installed.");

            var root = new GameObject("NTR integration test");
            try
            {
                root.AddComponent<CharacterController>();
                var character = root.AddComponent<SoraDemoCharacter>();
                character.InitializeAppearance(1);
                Assert.That(character.TrySetModel("ShinanoServantNTR"), Is.True);
                var animator = root.GetComponentInChildren<Animator>();
                Assert.That(animator, Is.Not.Null);
                Assert.That(animator.avatar != null && animator.avatar.isHuman, Is.True);
                Assert.That(animator.runtimeAnimatorController, Is.Not.Null);
                Assert.That(animator.runtimeAnimatorController.name, Is.EqualTo("SoraNtrGameplay"));
                Assert.That(animator.runtimeAnimatorController.animationClips.Select(clip => clip.name),
                    Does.Contain("KA_Walk04"));
                Assert.That(animator.runtimeAnimatorController.animationClips.Select(clip => clip.name),
                    Does.Contain("KA_Run01"));
                animator.Play("Locomotion", 0, 0);
                animator.Update(0);
                animator.SetBool("IsGrounded", true);
                animator.SetFloat("Speed", 0f);
                animator.SetFloat("Turn", 150f);
                animator.Update(.2f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("TurnRight") ||
                    animator.GetNextAnimatorStateInfo(0).IsName("TurnRight"), Is.True,
                    "current=" + animator.GetCurrentAnimatorStateInfo(0).fullPathHash +
                    " next=" + animator.GetNextAnimatorStateInfo(0).fullPathHash +
                    " turn=" + animator.GetFloat("Turn") +
                    " grounded=" + animator.GetBool("IsGrounded"));
                var motion = root.GetComponentInChildren<SoraCharacterMotion>();
                motion.Tick(0, true, 0, false, 0, false, .02f);
                animator.SetTrigger("MoveStop");
                animator.Play("StopLeft", 0, 0);
                animator.Update(0);
                motion.Tick(0, true, 0, false, 150, true, .02f);
                animator.Update(.02f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("TurnRight") ||
                    animator.GetNextAnimatorStateInfo(0).IsName("TurnRight"), Is.True,
                    "stationary pivot must interrupt NTR stop clip");
                var umbrella = root.GetComponentInChildren<SoraCharacterUmbrella>();
                character.SetUmbrellaCarried(true);
                for (int i = 0; i < 40; i++)
                {
                    umbrella.AdvanceContext(.65f, false, true, .033f);
                    motion.Tick(1.25f, true, 0, false, 0, true, .033f, 0, true);
                    animator.Update(.033f);
                }
                umbrella.ApplyLateVisuals();
                Assert.That(Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.RightHand).position, umbrella.GripPosition), Is.LessThan(.045f),
                    "NTR umbrella IK must keep right hand on grip during walk");
                Assert.That(root.GetComponentsInChildren<Collider>(true).Count(c => c is not CharacterController), Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [TestCase("ShinanoClothNTR", "Cloth_sweater")]
        [TestCase("ShinanoServantNTR", "[SS]LS_Apron")]
        public void LocalNtrCompleteModelsContainHeadBodyHairOutfitAndUrpLitMaterials(string modelId, string expectedOutfitRenderer)
        {
            var prefab = Resources.Load<GameObject>(SoraCharacterModels.ResourceFolder + modelId);
            if (prefab == null) Assert.Ignore("Local NTR Master Resources prefab is not installed.");

            var instance = Object.Instantiate(prefab);
            try
            {
                var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var names = renderers.Select(r => r.gameObject.name).ToArray();
                Assert.That(names, Does.Contain("Body"));
                Assert.That(names, Does.Contain("Body_base"));
                Assert.That(names, Does.Contain("Hair_base"));
                Assert.That(names, Does.Contain(expectedOutfitRenderer));

                foreach (var renderer in renderers)
                {
                    Assert.That(renderer.sharedMesh, Is.Not.Null, renderer.name + " missing mesh");
                    Assert.That(renderer.bones.All(b => b != null), Is.True, renderer.name + " has null bone");
                    foreach (var mat in renderer.sharedMaterials)
                    {
                        Assert.That(mat, Is.Not.Null, renderer.name + " missing material");
                        Assert.That(mat.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"), mat.name);
                        Assert.That(mat.GetTexture("_BaseMap"), Is.Not.Null, mat.name + " missing _BaseMap");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void LocalNtrGameplayControllerHasNoBrokenClipsAndSyncsToSoraCharacters()
        {
            var controller = SoraCharacterModels.LoadLocalNtrController() as UnityEditor.Animations.AnimatorController;
            if (controller == null) Assert.Ignore("Local NTR Master gameplay controller is not installed.");

            foreach (var layer in controller.layers)
            {
                foreach (var child in layer.stateMachine.states)
                {
                    if (child.state.name == "GestureIdle") continue;
                    Assert.That(child.state.motion, Is.Not.Null, "Broken motion in state: " + child.state.name);
                }
            }

            var zhongli = Resources.Load<GameObject>(SoraCharacterModels.ResourceFolder + "Zhongli");
            if (zhongli == null) Assert.Ignore("Local Zhongli prefab is not installed.");

            var root = new GameObject("NTR sync test");
            try
            {
                root.AddComponent<CharacterController>();
                var character = root.AddComponent<SoraDemoCharacter>();
                character.InitializeAppearance(0);
                Assert.That(character.TrySetModel("Zhongli"), Is.True);
                Assert.That(character.UsesNtrAnimation, Is.False);

                Assert.That(character.SetUseLocalNtrAnimations(true), Is.True);
                Assert.That(character.UsesNtrAnimation, Is.True);
                Assert.That(root.GetComponentInChildren<Animator>().runtimeAnimatorController.name, Is.EqualTo("SoraNtrGameplay"));

                character.SetUseLocalNtrAnimations(false);
                Assert.That(character.UsesNtrAnimation, Is.False);
                Assert.That(root.GetComponentInChildren<Animator>().runtimeAnimatorController.name, Is.EqualTo("PlayableLocomotion"));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}

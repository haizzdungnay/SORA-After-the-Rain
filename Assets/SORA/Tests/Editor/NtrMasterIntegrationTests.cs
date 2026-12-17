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

        [Test]
        public void CharacterToonShaderCompilesWithoutLocalModels()
        {
            var shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/SORA/Characters/SoraCharacterToon.shader");
            Assert.That(shader, Is.Not.Null);
            Assert.That(UnityEditor.ShaderUtil.ShaderHasError(shader), Is.False);
        }

        [TestCase("ShinanoClothNTR", "Body_base", "Cloth_sweater")]
        [TestCase("ShinanoServantNTR", "Body_base", "[SS]LS_Apron")]
        [TestCase("RenNTR", "Body", "Bottom")]
        [TestCase("KevinNTR", "BodyBase", "Jacket")]
        public void LocalNtrCompleteModelsContainHeadBodyHairOutfitAndUrpMaterials(
            string modelId, string expectedBodyRenderer, string expectedOutfitRenderer)
        {
            var prefab = Resources.Load<GameObject>(SoraCharacterModels.ResourceFolder + modelId);
            if (prefab == null) Assert.Ignore("Local NTR Master Resources prefab is not installed: " + modelId);

            var instance = Object.Instantiate(prefab);
            try
            {
                var animator = instance.GetComponentInChildren<Animator>();
                Assert.That(animator, Is.Not.Null, modelId + " missing Animator");
                Assert.That(animator.avatar != null && animator.avatar.isHuman, Is.True, modelId + " not Humanoid");

                var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var byName = renderers.ToDictionary(r => r.gameObject.name);
                Assert.That(byName.ContainsKey("Body"), Is.True, modelId + " missing Body");
                Assert.That(byName.ContainsKey(expectedBodyRenderer), Is.True, modelId + " missing " + expectedBodyRenderer);
                Assert.That(byName.ContainsKey(expectedOutfitRenderer), Is.True, modelId + " missing " + expectedOutfitRenderer);

                if (modelId.StartsWith("Shinano"))
                {
                    var face = byName["Body"].sharedMaterials;
                    Assert.That(face[0].IsKeywordEnabled("_FINISH_FACE"), Is.True);
                    Assert.That(face[0].GetTexture("_AccentMask").name, Is.EqualTo("Shinano_face_emission_mask"));
                    Assert.That(face[0].GetTexture("_ShadowMask").name, Is.EqualTo("Shinano_face_Shadow_mask1"));
                    Assert.That(face[1].GetFloat("_ZWrite"), Is.Zero);
                    Assert.That(face[1].GetShaderPassEnabled("ShadowCaster"), Is.False);
                    Assert.That(byName["Hair_base"].sharedMaterial.GetTexture("_TintMask").name, Is.EqualTo("Shinano_hair_mesh_mask1"));
                    var outfit = byName[expectedOutfitRenderer].sharedMaterial;
                    Assert.That(outfit.GetFloat("_Cull"), Is.Zero);
                    Assert.That(outfit.GetTexture("_BumpMap"), Is.Not.Null);
                    if (modelId == "ShinanoClothNTR")
                    {
                        Assert.That(outfit.IsKeywordEnabled("_FINISH_CLOTH"), Is.True);
                        Assert.That(outfit.GetTexture("_RimMask").name, Is.EqualTo("Shinano_costume_lim_mask"));
                    }
                    else
                    {
                        Assert.That(outfit.IsKeywordEnabled("_FINISH_COATED"), Is.True);
                        Assert.That(outfit.GetTexture("_AccentMask").name, Is.EqualTo("LatexServant_Metallic"));
                        Assert.That(byName["Body_base"].sharedMaterial.GetTexture("_AccentMask").name,
                            Is.EqualTo("Shinano_LatexServant_Bodytex_Metallic"));
                    }
                }

                if (modelId == "ShinanoClothNTR")
                {
                    Assert.That(byName.ContainsKey("Cloth_under_bra"), Is.False);
                    Assert.That(byName.ContainsKey("Cloth_under_shorts"), Is.False);
                    var bodyBase = byName["Body_base"];
                    Assert.That(bodyBase.GetBlendShapeWeight(bodyBase.sharedMesh.GetBlendShapeIndex("Corset")), Is.GreaterThanOrEqualTo(99f));
                    Assert.That(bodyBase.GetBlendShapeWeight(bodyBase.sharedMesh.GetBlendShapeIndex("Toe_heels")), Is.GreaterThanOrEqualTo(99f));
                    Assert.That(bodyBase.GetBlendShapeWeight(bodyBase.sharedMesh.GetBlendShapeIndex("Shrink_Hip_all")), Is.GreaterThanOrEqualTo(99f));
                    Assert.That(bodyBase.GetBlendShapeWeight(bodyBase.sharedMesh.GetBlendShapeIndex("Shrink_Foot")), Is.GreaterThanOrEqualTo(99f));
                    Assert.That(bodyBase.GetBlendShapeWeight(bodyBase.sharedMesh.GetBlendShapeIndex("Nipple_ON")), Is.EqualTo(0f));

                    var support = instance.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Costume_support1.L");
                    var supportUpper = instance.GetComponentsInChildren<Transform>(true)
                        .FirstOrDefault(t => t.name == "Costume_support1.L" && t.parent != null && t.parent.name == "Upper_arm.L");
                    Assert.That(support, Is.Not.Null);
                    Assert.That(supportUpper, Is.Not.Null, "Costume_support1.L must stay under Upper_arm.L");
                }
                else if (modelId == "ShinanoServantNTR")
                {
                    var bodyBase = byName["Body_base"];
                    Assert.That(bodyBase.sharedMaterials.All(m => m != null && m.name == "Shinano_body_LatexServant"), Is.True);
                    Assert.That(bodyBase.GetBlendShapeWeight(bodyBase.sharedMesh.GetBlendShapeIndex("Nipple_ON")), Is.EqualTo(0f));
                    var buttOffset = instance.GetComponentsInChildren<Transform>(true)
                        .FirstOrDefault(t => t.name == "Butt.L_ClothOffset" && t.parent != null && t.parent.name == "Butt.L");
                    Assert.That(buttOffset, Is.Not.Null, "Butt.L_ClothOffset missing under Butt.L");
                }
                else if (modelId == "KevinNTR")
                {
                    Assert.That(byName["BodyBase"].sharedMaterial.IsKeywordEnabled("_ALPHATEST_ON"), Is.True);
                    foreach (var required in new[] { "Hair", "T-Shirt", "Trousers", "Sneaker" })
                        Assert.That(byName.ContainsKey(required), Is.True, "KevinNTR missing " + required);
                    foreach (var forbidden in new[] { "sao", "tama", "doro", "gomu", "milk" })
                        Assert.That(byName.ContainsKey(forbidden), Is.False, "KevinNTR contains prohibited mesh " + forbidden);
                }

                foreach (var renderer in renderers)
                {
                    Assert.That(renderer.sharedMesh, Is.Not.Null, renderer.name + " missing mesh");
                    Assert.That(renderer.rootBone, Is.Not.Null, renderer.name + " missing rootBone");
                    var boneWeights = renderer.sharedMesh.boneWeights;
                    var bones = renderer.bones;
                    int weightedRefs = 0;
                    for (int bwIdx = 0; bwIdx < boneWeights.Length; bwIdx++)
                    {
                        var bw = boneWeights[bwIdx];
                        if (bw.weight0 > 0f) { weightedRefs++; Assert.That(bw.boneIndex0 >= 0 && bw.boneIndex0 < bones.Length && bones[bw.boneIndex0] != null, Is.True, renderer.name + " missing weighted bone0 index " + bw.boneIndex0); }
                        if (bw.weight1 > 0f) { weightedRefs++; Assert.That(bw.boneIndex1 >= 0 && bw.boneIndex1 < bones.Length && bones[bw.boneIndex1] != null, Is.True, renderer.name + " missing weighted bone1 index " + bw.boneIndex1); }
                        if (bw.weight2 > 0f) { weightedRefs++; Assert.That(bw.boneIndex2 >= 0 && bw.boneIndex2 < bones.Length && bones[bw.boneIndex2] != null, Is.True, renderer.name + " missing weighted bone2 index " + bw.boneIndex2); }
                        if (bw.weight3 > 0f) { weightedRefs++; Assert.That(bw.boneIndex3 >= 0 && bw.boneIndex3 < bones.Length && bones[bw.boneIndex3] != null, Is.True, renderer.name + " missing weighted bone3 index " + bw.boneIndex3); }
                    }
                    Assert.That(weightedRefs, Is.GreaterThan(0), renderer.name + " has no weighted bone references");
                    Assert.That(renderer.sharedMaterials.Length, Is.EqualTo(renderer.sharedMesh.subMeshCount), renderer.name);
                    foreach (var mat in renderer.sharedMaterials)
                    {
                        Assert.That(mat, Is.Not.Null, renderer.name + " missing material");
                        string expected = mat.name == "M_Kevin_Costume_Metal" ? "Universal Render Pipeline/Lit" : "SORA/Character Toon";
                        Assert.That(mat.shader.name, Is.EqualTo(expected), mat.name + " — run SORA / NTR Master / Prepare local character materials");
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
        public void LocalNtrGameplayControllersHaveNoBrokenClips()
        {
            var femaleController = SoraCharacterModels.LoadLocalNtrController(1) as UnityEditor.Animations.AnimatorController;
            var maleController = SoraCharacterModels.LoadLocalNtrController(0) as UnityEditor.Animations.AnimatorController;
            if (femaleController == null || maleController == null) Assert.Ignore("Local NTR Master gameplay controllers are not installed.");

            AssertControllerHealthy(femaleController);
            AssertGaits(femaleController, "KA_Walk04", "KA_Run01");
            AssertGaits(maleController, "Walking", "Running");
            Assert.That(femaleController.layers.Any(l => l.name == "Expression"), Is.True, "Missing Expression layer on female controller");
            AssertControllerHealthy(maleController);
            var maleClips = maleController.animationClips.Select(c => c.name).ToArray();
            Assert.That(maleClips, Does.Contain("Walking"));
            Assert.That(maleClips, Does.Contain("Running"));
            Assert.That(maleClips, Does.Contain("mixamo.com"));
            Assert.That(
                maleController.animationClips.Select(UnityEditor.AssetDatabase.GetAssetPath),
                Has.Some.EndsWith("mixamo.com_1.anim"));
            Assert.That(maleClips, Does.Contain("left turn 90"));

            foreach (var clip in femaleController.animationClips.Concat(maleController.animationClips))
            {
                string path = UnityEditor.AssetDatabase.GetAssetPath(clip);
                if (clip.name == "UmbrellaGrip")
                {
                    Assert.That(path, Is.EqualTo(UnityEditor.AssetDatabase.GetAssetPath(femaleController))
                        .Or.EqualTo(UnityEditor.AssetDatabase.GetAssetPath(maleController)));
                    continue;
                }
                Assert.That(path, Does.StartWith("Assets/SORA/Characters/LocalImported/NTRMaster/Animations/Neutral/")
                    .Or.EqualTo("Assets/SORA/Characters/SweaterGirl/sweater_girl.fbx"), clip.name);
            }
        }

        [TestCase("ShinanoClothNTR", 1)]
        [TestCase("ShinanoServantNTR", 1)]
        [TestCase("RenNTR", 0)]
        [TestCase("KevinNTR", 0)]
        public void LocalNtrCharactersBindFacialExpressionsAndBlink(string modelId, int twinIndex)
        {
            var prefab = Resources.Load<GameObject>(SoraCharacterModels.ResourceFolder + modelId);
            if (prefab == null) Assert.Ignore("Local NTR Master prefab not installed: " + modelId);

            var root = new GameObject("NTR expression test " + modelId);
            try
            {
                root.AddComponent<CharacterController>();
                var character = root.AddComponent<SoraDemoCharacter>();
                character.InitializeAppearance(twinIndex);
                Assert.That(character.TrySetModel(modelId), Is.True);
                var animator = character.GetComponentInChildren<Animator>();
                Assert.That(animator.runtimeAnimatorController, Is.SameAs(SoraCharacterModels.LoadLocalNtrController(twinIndex)));
                Assert.That(animator.avatar.isValid, Is.True);
                Assert.That(character.HasAnimatedFootsteps, Is.True);
                Assert.That(character.Expression, Is.Not.Null);
                Assert.That(character.Expression.IsReady, Is.True);
                Assert.That(character.Expression.HasBlinkBinding, Is.True);
                Assert.That(character.Expression.HasSmileBinding, Is.True);

                character.Expression.SetExpression(CharacterExpression.Happy);
                Assert.That(character.Expression.CurrentExpression, Is.EqualTo(CharacterExpression.Happy));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void AssertGaits(UnityEditor.Animations.AnimatorController controller, string walk, string run)
        {
            var tree = (UnityEditor.Animations.BlendTree)controller.layers[0].stateMachine.defaultState.motion;
            var gaits = tree.children.Skip(1).Select(c => (AnimationClip)c.motion).ToArray();
            Assert.That(gaits.Select(c => c.name), Is.EqualTo(new[] { walk, run, run }), "Run SORA / NTR Master / Prepare local gameplay gaits");
            foreach (var clip in gaits.Distinct())
            {
                Assert.That(clip.isLooping, Is.True, clip.name);
                Assert.That(clip.events.Select(e => e.functionName), Is.EqualTo(new[] { "Footstep", "Footstep" }), clip.name);
                Assert.That(clip.events.Select(e => e.intParameter), Is.EquivalentTo(new[] { 0, 1 }), clip.name);
            }
        }

        private static void AssertControllerHealthy(UnityEditor.Animations.AnimatorController controller)
        {
            foreach (var layer in controller.layers)
            {
                foreach (var child in layer.stateMachine.states)
                {
                    if (child.state.name == "GestureIdle" || child.state.name == "ExpressionIdle") continue;
                    Assert.That(child.state.motion, Is.Not.Null, controller.name + " broken motion in state: " + child.state.name);
                }
            }
        }

        [Test]
        public void OnlyNtrCharactersCanBeSelectedOrLoadedAtRuntime()
        {
            string[] ids = { "RenNTR", "KevinNTR", "ShinanoClothNTR", "ShinanoServantNTR" };
            Assert.That(SoraCharacterModels.All.Select(m => m.Id), Is.EqualTo(ids));
            foreach (string id in new[] { "MaleRover", "Zhongli", "Chisa", "Citlali", "Lynae", "Denia" })
            {
                Assert.That(SoraCharacterModels.Find(id), Is.Null);
                Assert.That(Resources.Load<GameObject>(SoraCharacterModels.ResourceFolder + id), Is.Null);
            }
            Assert.That(Resources.Load<GameObject>("TeiAkiko"), Is.Null);
            var installed = Resources.LoadAll<GameObject>(SoraCharacterModels.ResourceFolder);
            Assert.That(installed.Select(p => p.name), Is.SubsetOf(ids));
            foreach (var prefab in installed)
            {
                var model = SoraCharacterModels.Find(prefab.name);
                var animator = prefab.GetComponentInChildren<Animator>();
                Assert.That(animator.runtimeAnimatorController, Is.Not.Null);
                Assert.That(animator.runtimeAnimatorController, Is.SameAs(SoraCharacterModels.LoadLocalNtrController(model.TwinIndex)));
                Assert.That(UnityEditor.AssetDatabase.GetAssetPath(prefab),
                    Does.StartWith("Assets/SORA/Characters/LocalImported/NTRMaster/"));
            }
        }
    }
}

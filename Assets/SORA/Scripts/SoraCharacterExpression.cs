using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Sora.AfterTheRain.Demo
{
    /// <summary>Facial expression presets driven procedurally or via NTR Master Animator layers.</summary>
    public enum CharacterExpression
    {
        Neutral = 0,
        Happy = 1,
        Shy = 2,
        Focused = 3,
        Concerned = 4,
        Relaxed = 5,
        Talking = 6,
    }

    /// <summary>Drives natural eye blinking, gameplay expressions, and Master NTR Expression Animator layer sync.</summary>
    [RequireComponent(typeof(Animator))]
    public sealed class SoraCharacterExpression : MonoBehaviour
    {
        private enum ChannelId
        {
            Blink = 0,
            SmileEye = 1,
            SmileMouth = 2,
            SadBrow = 3,
            SadMouth = 4,
            FocusedBrow = 5,
            RelaxedEye = 6,
            Blush = 7,
            TalkOpen = 8,
            TalkOh = 9,
            TalkIh = 10,
        }

        private struct ChannelBinding
        {
            public int Primary;
            public int Secondary;
            public float Current;
            public readonly bool IsBound => Primary >= 0;
        }

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int GestureLayerHash = Animator.StringToHash("GestureId");
        private static readonly int ExpressionWeightHash = Animator.StringToHash("ExpressionWeight");
        private static readonly int ExpressionTypeHash = Animator.StringToHash("ExpressionType");

        private static readonly (ChannelId Channel, string[] SingleNames, string LeftName, string RightName)[] BindingSpecs =
        {
            (ChannelId.Blink, new[] { "vrc.Blink", "VRC_Blink", "eye_close", "\u307e\u3070\u305f\u304d" }, "eyeBlinkLeft", "eyeBlinkRight"),
            (ChannelId.SmileEye, new[] { "eye_joy", "eye_happy", "\u7b11\u3044" }, "cheekSquintLeft", "cheekSquintRight"),
            (ChannelId.SmileMouth, new[] { "mouth_smile", "\u306b\u3063\u3053\u308a" }, "mouthSmileLeft", "mouthSmileRight"),
            (ChannelId.SadBrow, new[] { "eyebrow_sad1", "eyebrow_sad2", "\u56f0\u308b", "browInnerUp" }, null, null),
            (ChannelId.SadMouth, new[] { "mouth_sad" }, "mouthFrownLeft", "mouthFrownRight"),
            (ChannelId.FocusedBrow, new[] { "eyebrow_down", "\u6012\u308a" }, "browDownLeft", "browDownRight"),
            (ChannelId.RelaxedEye, new[] { "eye_nagomi1", "eye_halfclose", "eye_sleepy", "\u76ee\u3092\u7d30\u3081\u308b" }, null, null),
            (ChannelId.Blush, new[] { "other_cheek_1", "other_cheek_3", "Blush", "\u7167\u308c" }, null, null),
            (ChannelId.TalkOpen, new[] { "vrc.v_aa", "\u3042", "jawOpen" }, null, null),
            (ChannelId.TalkOh, new[] { "vrc.v_oh", "\u304a" }, null, null),
            (ChannelId.TalkIh, new[] { "vrc.v_ih", "\u3044" }, null, null),
        };

        private static readonly int ChannelCount = Enum.GetValues(typeof(ChannelId)).Length;

        private Animator animator;
        private SoraDemoCharacter owner;
        private SkinnedMeshRenderer faceRenderer;
        private readonly ChannelBinding[] bindings = new ChannelBinding[11];
        private readonly HashSet<int> ownedIndices = new HashSet<int>();
        private int expressionLayer = -1;
        private int gestureLayer = -1;
        private bool hasExpressionWeightParam;
        private bool hasExpressionTypeParam;
        private bool hasManualOverride;
        private CharacterExpression manualExpression;
        private CharacterExpression currentExpression;
        private float blinkTimer;
        private float blinkDuration = 0.14f;
        private float nextBlinkDelay = 3.2f;
        private float layerWeight;

        public bool IsReady { get; private set; }
        public SkinnedMeshRenderer FaceRenderer => faceRenderer;
        public int BlendShapeCount => faceRenderer != null && faceRenderer.sharedMesh != null ? faceRenderer.sharedMesh.blendShapeCount : 0;
        public bool HasBlinkBinding => bindings[(int)ChannelId.Blink].IsBound;
        public bool HasSmileBinding => bindings[(int)ChannelId.SmileMouth].IsBound || bindings[(int)ChannelId.SmileEye].IsBound;
        public CharacterExpression CurrentExpression => currentExpression;

        /// <summary>Discovers facial SkinnedMeshRenderer, resolves blendshape indices, and caches NTR Expression Animator parameters.</summary>
        public void Initialize(SoraDemoCharacter character = null)
        {
            owner = character != null ? character : GetComponentInParent<SoraDemoCharacter>();
            animator = GetComponent<Animator>();
            ResetBindings();
            IsReady = false;
            faceRenderer = FindFacialRenderer();
            if (faceRenderer == null || faceRenderer.sharedMesh == null) return;

            var nameToIndex = BuildBlendShapeIndexMap(faceRenderer.sharedMesh);
            foreach (var spec in BindingSpecs)
                bindings[(int)spec.Channel] = ResolveBinding(nameToIndex, spec.SingleNames, spec.LeftName, spec.RightName);

            for (int i = 0; i < ChannelCount; i++)
            {
                if (bindings[i].Primary >= 0) ownedIndices.Add(bindings[i].Primary);
                if (bindings[i].Secondary >= 0) ownedIndices.Add(bindings[i].Secondary);
            }

            CacheAnimatorExpressionLayer();
            ScheduleNextBlink();
            IsReady = ownedIndices.Count > 0;
        }

        /// <summary>Applies an explicit expression override; call ClearExpressionOverride() to resume automatic gameplay expressions.</summary>
        public void SetExpression(CharacterExpression expression)
        {
            hasManualOverride = true;
            manualExpression = expression;
            if (IsReady) ApplyWeights(expression, 0f, 1f, immediate: true);
        }

        /// <summary>Clears any manual expression override so gameplay state drives facial expression again.</summary>
        public void ClearExpressionOverride()
        {
            hasManualOverride = false;
        }

        /// <summary>Resets all owned blendshapes to zero and clears manual overrides.</summary>
        public void ResetExpression()
        {
            hasManualOverride = false;
            currentExpression = CharacterExpression.Neutral;
            layerWeight = 0f;
            for (int i = 0; i < ChannelCount; i++)
            {
                bindings[i].Current = 0f;
                WriteChannel(i, 0f);
            }
            SyncExpressionLayer(CharacterExpression.Neutral, 1f, immediate: true);
        }

        private void Awake()
        {
            if (!IsReady) Initialize(null);
        }

        private void LateUpdate()
        {
            if (!IsReady || faceRenderer == null) return;
            if (animator != null && expressionLayer < 0 && animator.runtimeAnimatorController != null)
                CacheAnimatorExpressionLayer();

            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f);
            CharacterExpression targetExpression = hasManualOverride ? manualExpression : EvaluateGameplayExpression();
            bool clipDrivesFace = !hasManualOverride && IsClipDrivingFaceBlendShapes();
            float blink = EvaluateBlinkWeight(dt);

            if (clipDrivesFace)
            {
                SyncExpressionLayer(CharacterExpression.Neutral, dt, immediate: false);
                ApplyBlinkOnlyOverClip(blink, dt);
                return;
            }

            SyncExpressionLayer(targetExpression, dt, immediate: false);
            ApplyWeights(targetExpression, blink, dt, immediate: false);
        }

        private void ResetBindings()
        {
            ownedIndices.Clear();
            for (int i = 0; i < ChannelCount; i++)
                bindings[i] = new ChannelBinding { Primary = -1, Secondary = -1, Current = 0f };
        }

        private SkinnedMeshRenderer FindFacialRenderer()
        {
            SkinnedMeshRenderer best = null;
            int bestCount = 0;
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                int count = smr.sharedMesh.blendShapeCount;
                if (count <= 0) continue;
                if (string.Equals(smr.gameObject.name, "Body", StringComparison.OrdinalIgnoreCase) && count >= 10)
                    return smr;
                if (count > bestCount)
                {
                    bestCount = count;
                    best = smr;
                }
            }
            return best;
        }

        private static Dictionary<string, int> BuildBlendShapeIndexMap(Mesh mesh)
        {
            var map = new Dictionary<string, int>(mesh.blendShapeCount, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string shapeName = mesh.GetBlendShapeName(i);
                if (!string.IsNullOrEmpty(shapeName) && !map.ContainsKey(shapeName))
                    map[shapeName] = i;
            }
            return map;
        }

        private static ChannelBinding ResolveBinding(
            Dictionary<string, int> map, string[] singleNames, string leftName, string rightName)
        {
            if (singleNames != null)
            {
                foreach (var candidate in singleNames)
                {
                    if (map.TryGetValue(candidate, out int idx))
                        return new ChannelBinding { Primary = idx, Secondary = -1, Current = 0f };
                }
            }
            if (!string.IsNullOrEmpty(leftName) && !string.IsNullOrEmpty(rightName) &&
                map.TryGetValue(leftName, out int leftIdx) && map.TryGetValue(rightName, out int rightIdx))
            {
                return new ChannelBinding { Primary = leftIdx, Secondary = rightIdx, Current = 0f };
            }
            return new ChannelBinding { Primary = -1, Secondary = -1, Current = 0f };
        }

        private void CacheAnimatorExpressionLayer()
        {
            if (animator == null) return;
            expressionLayer = animator.GetLayerIndex("Expression");
            gestureLayer = animator.GetLayerIndex("ActionGesture");
            hasExpressionWeightParam = false;
            hasExpressionTypeParam = false;
            if (animator.runtimeAnimatorController == null) return;
            foreach (var param in animator.parameters)
            {
                if (param.nameHash == ExpressionWeightHash) hasExpressionWeightParam = true;
                else if (param.nameHash == ExpressionTypeHash) hasExpressionTypeParam = true;
            }
        }

        private CharacterExpression EvaluateGameplayExpression()
        {
            var core = SoraDemoCore.Instance;
            if (core != null && owner != null && core.IsDialogue && core.ActiveCharacter == owner)
                return CharacterExpression.Talking;

            if (animator != null && gestureLayer >= 0 && animator.GetLayerWeight(gestureLayer) > 0.1f)
            {
                var gState = animator.GetCurrentAnimatorStateInfo(gestureLayer);
                int gId = animator.GetInteger(GestureLayerHash);
                if (gState.IsName("Wave") || gState.IsName("Nod") ||
                    gId == (int)CharacterGesture.Wave || gId == (int)CharacterGesture.Nod)
                    return CharacterExpression.Happy;
                if (gState.IsName("Shake") || gId == (int)CharacterGesture.Shake)
                    return CharacterExpression.Concerned;
            }

            if (owner != null && owner.IsSitting) return CharacterExpression.Relaxed;
            if (animator != null && animator.GetFloat(SpeedHash) > 3.2f) return CharacterExpression.Focused;
            return CharacterExpression.Neutral;
        }

        private bool IsClipDrivingFaceBlendShapes()
        {
            if (animator == null || owner == null || !owner.UsesNtrAnimation) return false;
            var curr = animator.GetCurrentAnimatorStateInfo(0);
            var next = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : curr;
            return curr.IsName("IdleLookAround") || curr.IsName("IdleStretch") ||
                next.IsName("IdleLookAround") || next.IsName("IdleStretch");
        }

        private float EvaluateBlinkWeight(float dt)
        {
            blinkTimer += dt;
            if (blinkTimer < nextBlinkDelay) return 0f;
            float elapsed = blinkTimer - nextBlinkDelay;
            if (elapsed >= blinkDuration)
            {
                ScheduleNextBlink();
                return 0f;
            }
            float normalized = elapsed / blinkDuration;
            return Mathf.Sin(normalized * Mathf.PI) * 100f;
        }

        private void ScheduleNextBlink()
        {
            blinkTimer = 0f;
            blinkDuration = 0.14f;
            nextBlinkDelay = Random.Range(2.6f, 5.2f);
        }

        private void SyncExpressionLayer(CharacterExpression target, float dt, bool immediate)
        {
            if (animator == null || expressionLayer < 0) return;
            bool shyActive = target == CharacterExpression.Shy;
            float desiredWeight = shyActive ? 1f : 0f;
            layerWeight = immediate ? desiredWeight : Mathf.MoveTowards(layerWeight, desiredWeight, dt * 6f);
            if (hasExpressionTypeParam) animator.SetInteger(ExpressionTypeHash, shyActive ? 1 : 0);
            if (hasExpressionWeightParam) animator.SetFloat(ExpressionWeightHash, layerWeight);
            animator.SetLayerWeight(expressionLayer, layerWeight);
        }

        private void ApplyBlinkOnlyOverClip(float blink, float dt)
        {
            if (!HasBlinkBinding) return;
            int idx = bindings[(int)ChannelId.Blink].Primary;
            float clipValue = faceRenderer.GetBlendShapeWeight(idx);
            if (clipValue > 35f) return;
            float target = Mathf.Max(clipValue, blink);
            float step = immediateStep(dt, 900f);
            bindings[(int)ChannelId.Blink].Current = Mathf.MoveTowards(bindings[(int)ChannelId.Blink].Current, target, step);
            WriteChannel((int)ChannelId.Blink, bindings[(int)ChannelId.Blink].Current);
        }

        private void ApplyWeights(CharacterExpression expression, float blink, float dt, bool immediate)
        {
            currentExpression = expression;
            Span<float> targets = stackalloc float[11];
            targets.Clear();

            switch (expression)
            {
                case CharacterExpression.Happy:
                    targets[(int)ChannelId.SmileEye] = 65f;
                    targets[(int)ChannelId.SmileMouth] = 75f;
                    targets[(int)ChannelId.Blush] = 28f;
                    break;
                case CharacterExpression.Shy:
                    targets[(int)ChannelId.SmileEye] = 20f;
                    targets[(int)ChannelId.SadBrow] = 35f;
                    targets[(int)ChannelId.SmileMouth] = 25f;
                    targets[(int)ChannelId.Blush] = 65f;
                    break;
                case CharacterExpression.Focused:
                    targets[(int)ChannelId.FocusedBrow] = 38f;
                    targets[(int)ChannelId.TalkOpen] = 8f;
                    break;
                case CharacterExpression.Concerned:
                    targets[(int)ChannelId.SadBrow] = 55f;
                    targets[(int)ChannelId.SadMouth] = 45f;
                    break;
                case CharacterExpression.Relaxed:
                    targets[(int)ChannelId.RelaxedEye] = 45f;
                    targets[(int)ChannelId.SmileMouth] = 28f;
                    break;
                case CharacterExpression.Talking:
                    float phase = Time.time * 7.5f;
                    targets[(int)ChannelId.SmileMouth] = 26f;
                    targets[(int)ChannelId.TalkOpen] = (Mathf.Sin(phase) * 0.5f + 0.5f) * 42f;
                    targets[(int)ChannelId.TalkOh] = (Mathf.Sin(phase * 0.7f + 1.1f) * 0.5f + 0.5f) * 22f;
                    targets[(int)ChannelId.TalkIh] = (Mathf.Sin(phase * 1.1f + 2.3f) * 0.5f + 0.5f) * 18f;
                    break;
                case CharacterExpression.Neutral:
                default:
                    targets[(int)ChannelId.SmileMouth] = 12f;
                    break;
            }

            targets[(int)ChannelId.Blink] = Mathf.Clamp(blink, 0f, 100f);

            for (int i = 0; i < ChannelCount; i++)
            {
                if (!bindings[i].IsBound) continue;
                float speed = i == (int)ChannelId.Blink ? 900f : 320f;
                bindings[i].Current = immediate
                    ? targets[i]
                    : Mathf.MoveTowards(bindings[i].Current, targets[i], dt * speed);
                WriteChannel(i, bindings[i].Current);
            }
        }

        private static float immediateStep(float dt, float speed) => Mathf.Max(1f, dt * speed);

        private void WriteChannel(int channelIndex, float weight)
        {
            if (faceRenderer == null) return;
            var binding = bindings[channelIndex];
            if (binding.Primary >= 0) faceRenderer.SetBlendShapeWeight(binding.Primary, weight);
            if (binding.Secondary >= 0) faceRenderer.SetBlendShapeWeight(binding.Secondary, weight);
        }
    }
}

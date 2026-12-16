using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sora.AfterTheRain.Demo
{
    // The local Shinano outfits share the hair skeleton. Only drive their skinned accessory bones.
    internal sealed class ShinanoSecondaryMotion
    {
        private enum Part { Strap, Bow, Hair, Fringe, Hem, Apron, Sleeve, Trim }

        private sealed class Joint
        {
            public Transform Bone;
            public Quaternion Rest, Offset;
            public Joint Parent;
            public Part Part;
            public float Side, Depth, Panel;
            public Vector3 Anchor;
            public Vector2 Target, Bend, Velocity;
        }

        private readonly List<Joint> joints = new();
        private readonly Transform leftThigh, rightThigh, leftKnee, rightKnee, hips, leftElbow, rightElbow;
        private Vector3 previousPosition, previousForward;
        private bool initialized;
        public int Count => joints.Count;

        public ShinanoSecondaryMotion(Animator animator, HashSet<Transform> bones, bool sweater)
        {
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            leftKnee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            rightKnee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            leftElbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rightElbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            foreach (var bone in bones)
            {
                if (!bone.parent) continue;
                string name = bone.name, parent = bone.parent.name;
                bool Is(string prefix) => name.StartsWith(prefix, StringComparison.Ordinal);
                Part part;
                if (name is "BeltB1.L" or "BeltB1.R") part = Part.Strap;
                else if (parent == "Hair_root") part = Is("Hair_back") ? Part.Hair : Part.Fringe;
                else if (parent == "Skirt_root") part = Part.Hem;
                else if (parent == "SS_LS_BackRibbon_Master" && Is("SS_LS_BackRibbon2")) part = Part.Bow;
                else if (parent == "Hips" && Is("SS_LS_Apron")) part = Part.Apron;
                else if (sweater && (Is("Costume_support2") || Is("Costume_support3"))) part = Part.Sleeve;
                else if (sweater && (parent == "Ribbon_root" || name == "BeltA1")) part = Part.Trim;
                else continue;
                float side = name.Contains(".L") ? -1 : name.Contains(".R") ? 1 : 0;
                float panel = part == Part.Apron || Is("Skirt_Front") ? 1 : Is("Skirt_Back") ? -1 :
                    Is("Skirt_SideA") ? .55f : Is("Skirt_SideD") ? -.55f : 0;
                Add(bone, null, 0);

                void Add(Transform link, Joint upstream, int depth)
                {
                    var joint = new Joint { Bone = link, Rest = link.localRotation, Parent = upstream,
                        Part = part, Side = side, Panel = panel, Depth = depth };
                    joints.Add(joint);
                    foreach (Transform child in link)
                        if (bones.Contains(child)) Add(child, joint, depth + 1);
                }
            }
        }

        public void Restore()
        {
            foreach (var joint in joints) joint.Bone.localRotation = joint.Rest;
        }

        public void Reset() => initialized = false;

        public void Step(Transform actor, float dt)
        {
            var forward = actor.forward;
            var right = actor.right;
            bool reset = !initialized || dt > .12f || (actor.position - previousPosition).sqrMagnitude > .25f ||
                         Vector3.Dot(previousForward, forward) < .5f;
            float yaw = reset || dt <= 0 ? 0 : -Vector3.Dot(previousForward, right) / dt;
            foreach (var joint in joints)
            {
                if (reset) joint.Bend = joint.Velocity = Vector2.zero;
                if (joint.Parent != null) continue;
                // Measure the animated attachment, including head bob, arm swings and braking.
                var position = joint.Bone.position;
                var v = reset || dt <= 0 ? Vector3.zero : (position - joint.Anchor) / dt;
                joint.Anchor = position;
                float pitch = Vector3.Dot(v, forward) - 1.35f * v.y;
                float sway = .4f * yaw - Vector3.Dot(v, right);
                joint.Target = new Vector2(Mathf.Clamp(pitch, -4, 8), Mathf.Clamp(sway, -4, 4));
            }
            initialized = true;
            previousPosition = actor.position;
            previousForward = forward;
            if (!reset && dt > 0) Advance(dt);

            float leftLeg = Vector3.Dot((leftKnee.position - leftThigh.position).normalized, forward);
            float rightLeg = Vector3.Dot((rightKnee.position - rightThigh.position).normalized, forward);
            foreach (var joint in joints)
            {
                var bone = joint.Bone;
                var parent = joint.Parent;
                float depth = joint.Depth;
                var bend = joint.Bend;
                if (joint.Part == Part.Strap)
                {
                    // BeltB runs along local +Y. Gravity sets its direction independently of arm rotation.
                    float top = Mathf.Clamp01(1 - depth / 4);
                    float edge = Mathf.InverseLerp(6, 9, depth);
                    float trail = Mathf.Clamp(8 + 34 * top - 12 * edge + (9 - 4 * top) * bend.x, -6 + 31 * top, 75);
                    float spread = joint.Side * (23 * top - 3) + 7 * bend.y;
                    var direction = Quaternion.AngleAxis(spread, forward) * Quaternion.AngleAxis(trail, right) * Vector3.down;
                    // ponytail: approximate the flared sweater with an elliptical guard until mesh collision is available.
                    var relative = bone.position - hips.position;
                    float side = joint.Side * Vector3.Dot(relative, right) / .355f;
                    float back = Mathf.Max(0, -Vector3.Dot(relative, forward)) / .345f;
                    float push = Mathf.SmoothStep(.62f, 0, Mathf.InverseLerp(.28f, 1, side * side + back * back));
                    var elbow = joint.Side < 0 ? leftElbow : rightElbow;
                    float gap = Vector3.Distance(bone.position, elbow.position);
                    float sleeve = Mathf.SmoothStep(.52f, 0, Mathf.InverseLerp(.08f, .19f, gap));
                    direction += right * (joint.Side * (push + sleeve * top)) - forward * (.72f * push + sleeve);
                    if (parent == null)
                    {
                        // Let the strap leave the sleeve before it turns down under gravity.
                        var shoulder = bone.parent.position;
                        var outward = Vector3.ProjectOnPlane(bone.position - shoulder, elbow.position - shoulder).normalized;
                        direction = Vector3.RotateTowards(outward, direction.normalized, 1f, 0);
                    }
                    else if (depth < 3)
                        direction = Vector3.Slerp(direction.normalized, bone.parent.up, .2f * (3 - depth));
                    bone.rotation = Quaternion.FromToRotation(bone.up, direction) * bone.rotation;
                    continue;
                }

                // Absolute bend relative to the authored shape, never add the same angle at every joint.
                float weight = Mathf.Clamp01((depth + 1) * .25f);
                switch (joint.Part)
                {
                    case Part.Hair:
                        bend = new Vector2(Mathf.Clamp(bend.x * 7.5f, -5, 44), bend.y * 7) * weight;
                        break;
                    case Part.Fringe:
                        bend = new Vector2(Mathf.Clamp(bend.x * 2, -9, 6), bend.y * 4) * weight;
                        break;
                    case Part.Bow:
                        bend = new Vector2(Mathf.Clamp(bend.x * 9, -4, 57), bend.y * 6) * Mathf.Clamp01((depth + 1) * .14f);
                        break;
                    case Part.Hem:
                    case Part.Apron:
                        float leg = joint.Side < 0 ? leftLeg : joint.Side > 0 ? rightLeg : Mathf.Max(leftLeg, rightLeg);
                        float lift = Mathf.Max(0, joint.Panel * leg - .12f);
                        float wind = Mathf.Clamp(bend.x * 2.5f, -5, 15) * (1 - Mathf.Max(0, joint.Panel));
                        bend = new Vector2(wind - joint.Panel * lift * 44, bend.y * 3) * weight;
                        break;
                    default:
                        bend = Vector2.ClampMagnitude(bend * 1.4f, 5);
                        break;
                }
                joint.Offset = Quaternion.AngleAxis(bend.x, right) * Quaternion.AngleAxis(bend.y, forward);
                var inherited = parent == null ? Quaternion.identity : parent.Offset;
                bone.rotation = joint.Offset * Quaternion.Inverse(inherited) * bone.rotation;
            }
        }

        private void Advance(float dt)
        {
            // Substep the whole chain together so a low frame rate cannot send an impulse straight to the tip.
            int steps = Mathf.CeilToInt(dt * 120);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
                foreach (var joint in joints)
                {
                    bool loose = joint.Part is Part.Strap or Part.Bow;
                    float frequency = loose ? 34 : 44;
                    float damping = loose ? 1.24f : 1.4f;
                    var target = joint.Parent == null ? joint.Target : joint.Parent.Bend;
                    joint.Velocity += ((target - joint.Bend) * frequency - damping * joint.Velocity) * (frequency * h);
                    joint.Bend += joint.Velocity * h;
                }
        }
    }
}

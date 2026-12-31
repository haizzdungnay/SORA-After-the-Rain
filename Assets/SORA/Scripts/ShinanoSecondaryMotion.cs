using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sora.AfterTheRain.Demo
{
    // The local Shinano outfits share the hair skeleton. Only drive their skinned accessory bones.
    internal sealed class ShinanoSecondaryMotion
    {
        private enum Part { Strap, Bow, Hair, Fringe, Hem, Apron, Knit, Sleeve, Trim }

        private sealed class Joint
        {
            public Transform Bone;
            public Quaternion Rest, Offset;
            public Joint Parent;
            public Part Part;
            public float Side, Depth, Panel, Contact, Rate, Gust;
            public Vector3 RestPosition, RestScale, Anchor, Direction, Swing;
            public Vector2 Target, Bend, Velocity;
            public Vector2 Outward => new(-Panel, Side);
        }

        private readonly List<Joint> joints = new();
        private readonly List<Mesh> hairMeshes = new();
        private readonly Transform leftThigh, rightThigh, leftKnee, rightKnee, hips, chest;
        private readonly Transform leftElbow, rightElbow, leftHand, rightHand;
        private readonly SoraWeather weather;
        private float exposure, probeAt;
        private Vector3 previousPosition, previousForward, drift;
        private bool initialized;
        public int Count => joints.Count;

        public ShinanoSecondaryMotion(Animator animator, HashSet<Transform> bones, bool sweater)
        {
            weather = UnityEngine.Object.FindFirstObjectByType<SoraWeather>();
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            leftKnee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            rightKnee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            leftElbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rightElbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var locks = new Dictionary<Transform, (float rate, float gust)>();
            if (Application.isPlaying)
                foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
                    if (skin.name is "Hair_back" or "Hair_bang" or "Hair_side")
                        SplitLocks(skin, bones, locks);
            foreach (var bone in bones)
            {
                if (!bone.parent) continue;
                string name = bone.name, parent = bone.parent.name;
                bool Is(string prefix) => name.StartsWith(prefix, StringComparison.Ordinal);
                Part part;
                if (name is "BeltB1.L" or "BeltB1.R") part = Part.Strap;
                else if (parent == "Hair_root") part = Is("Hair_back") ? Part.Hair : Part.Fringe;
                else if (parent == "Skirt_root") part = sweater ? Part.Knit : Part.Hem;
                else if (parent == "SS_LS_BackRibbon_Master" && Is("SS_LS_BackRibbon2")) part = Part.Bow;
                else if (parent == "Hips" && Is("SS_LS_Apron")) part = Part.Apron;
                else if (sweater && (Is("Costume_support2") || Is("Costume_support3"))) part = Part.Sleeve;
                else if (sweater && (parent == "Ribbon_root" || name == "BeltA1")) part = Part.Trim;
                else continue;
                float side = name.Contains(".L") ? -1 : name.Contains(".R") ? 1 : 0;
                locks.TryGetValue(bone, out var strand);
                // The outermost back roots are 7.3 cm off centre in this rig's local space.
                if (part == Part.Hair) side = Mathf.Clamp(bone.localPosition.x / .073f, -1, 1);
                float panel = part == Part.Apron || Is("Skirt_Front") ? 1 : Is("Skirt_Back") ? -1 :
                    Is("Skirt_SideA") ? .55f : Is("Skirt_SideD") ? -.55f : 0;
                if (part == Part.Knit)
                {
                    var radial = new Vector2(bone.localPosition.x, bone.localPosition.z).normalized;
                    side = radial.x;
                    panel = radial.y;
                }
                // Both sleeve weights pivot at the elbow, on opposite sides of the crease.
                if (part == Part.Sleeve) panel = Is("Costume_support2") ? 1 : -1;
                Add(bone, null, 0);

                void Add(Transform link, Joint upstream, int depth)
                {
                    var joint = new Joint { Bone = link, Rest = link.localRotation, Parent = upstream,
                        Part = part, Side = side, Panel = panel, Depth = depth,
                        Rate = strand.rate, Gust = strand.gust };
                    if (part == Part.Sleeve)
                    {
                        joint.RestPosition = link.localPosition;
                        joint.RestScale = link.localScale;
                    }
                    joints.Add(joint);
                    foreach (Transform child in link)
                        if (bones.Contains(child)) Add(child, joint, depth + 1);
                }
            }
        }

        // Several separate locks share a single chain in the source. Keep the largest section
        // on that chain and fork it for the smaller sections, preserving every skin weight.
        private void SplitLocks(SkinnedMeshRenderer skin, HashSet<Transform> bones,
            Dictionary<Transform, (float rate, float gust)> locks)
        {
            var source = skin.sharedMesh;
            if (!source || !source.isReadable) return;
            var vertices = source.vertices;
            var weights = source.boneWeights;
            var rig = skin.bones.ToList();
            var poses = source.bindposes.ToList();
            if (weights.Length != vertices.Length || rig.Count != poses.Count) return;

            // Keep both sides of each UV seam together. This mesh is Z-up in bind space.
            var parent = new int[vertices.Length];
            var seams = new Dictionary<Vector3Int, int>(vertices.Length);
            for (int i = 0; i < vertices.Length; i++)
            {
                var key = Vector3Int.RoundToInt(vertices[i] * 100000);
                seams.TryAdd(key, i);
                parent[i] = seams[key];
            }
            int Find(int i)
            {
                while (parent[i] != i)
                {
                    parent[i] = parent[parent[i]];
                    i = parent[i];
                }
                return i;
            }
            var triangles = source.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int root = Find(triangles[i]);
                parent[Find(triangles[i + 1])] = root;
                parent[Find(triangles[i + 2])] = root;
            }

            var roots = rig.Select(b =>
            {
                while (b && b.parent && b.parent.name != "Hair_root") b = b.parent;
                if (!b || !b.parent) return null;
                return b.name.StartsWith("Hair_back", StringComparison.Ordinal) ||
                    b.name.StartsWith("Hair_front", StringComparison.Ordinal) ||
                    skin.name == "Hair_side" && b.name == "Hair_sideC1" ? b : null;
            }).ToArray();
            var sections = Enumerable.Range(0, vertices.Length).GroupBy(Find).OrderByDescending(s => s.Count());
            foreach (var section in sections)
            {
                float length = section.Max(i => vertices[i].z) - section.Min(i => vertices[i].z);
                // Leave the braid and its fasteners intact.
                if (length < (skin.name == "Hair_side" ? .09f : .04f)) continue;
                int[] map = null;
                foreach (var root in section.Select(i => roots[weights[i].boneIndex0]).Distinct())
                {
                    if (!root || locks.TryAdd(root, default)) continue;
                    map ??= Enumerable.Range(0, roots.Length).ToArray();
                    float gust = section.Average(i => vertices[i].x) * 93 + length * 37;
                    var copy = Object.Instantiate(root, root.parent, false);
                    // Short strands recover faster. Keep all influences on one section in phase.
                    locks.Add(copy, (Mathf.Clamp(.16f / length, .85f, 1.45f) + .12f * Mathf.Sin(gust), gust));
                    var links = root.GetComponentsInChildren<Transform>();
                    var copies = copy.GetComponentsInChildren<Transform>();
                    for (int j = 0; j < links.Length; j++)
                    {
                        int index = rig.IndexOf(links[j]);
                        if (index < 0) continue;
                        var child = copies[j];
                        child.name = links[j].name + "_Lock" + section.Key;
                        bones.Add(child);
                        map[index] = rig.Count;
                        rig.Add(child);
                        poses.Add(poses[index]);
                    }
                }
                if (map == null) continue;
                foreach (int i in section)
                {
                    ref var w = ref weights[i];
                    w.boneIndex0 = map[w.boneIndex0];
                    w.boneIndex1 = map[w.boneIndex1];
                    w.boneIndex2 = map[w.boneIndex2];
                    w.boneIndex3 = map[w.boneIndex3];
                }
            }
            if (rig.Count == roots.Length) return;
            var mesh = Object.Instantiate(source);
            hairMeshes.Add(mesh);
            mesh.bindposes = poses.ToArray();
            mesh.boneWeights = weights;
            skin.bones = rig.ToArray();
            skin.sharedMesh = mesh;
        }

        public void Release()
        {
            foreach (var mesh in hairMeshes) Object.Destroy(mesh);
        }

        public void Restore()
        {
            foreach (var joint in joints)
            {
                joint.Bone.localRotation = joint.Rest;
                if (joint.Part != Part.Sleeve) continue;
                joint.Bone.localPosition = joint.RestPosition;
                joint.Bone.localScale = joint.RestScale;
            }
        }

        public void Reset() => initialized = false;

        public void Step(Transform actor, float dt)
        {
            var forward = actor.forward;
            var right = actor.right;
            var travel = actor.position - previousPosition;
            bool reset = !initialized || dt > .12f || travel.sqrMagnitude > .25f ||
                         Vector3.Dot(previousForward, forward) < .5f;
            float yaw = reset || dt <= 0 ? 0 : -Vector3.Dot(previousForward, right) / dt;
            var speed = reset || dt <= 0 ? Vector3.zero : travel / dt;
            drift = reset ? Vector3.zero : Vector3.Lerp(drift, speed, 1 - Mathf.Exp(-10 * dt));
            float leftLeg = Vector3.Dot((leftKnee.position - leftThigh.position).normalized, forward);
            float rightLeg = Vector3.Dot((rightKnee.position - rightThigh.position).normalized, forward);
            if (weather && (reset || Time.time >= probeAt))
            {
                exposure = weather.IsSheltered(hips.position) ? 0 : 1 + .35f * weather.State.rain;
                probeAt = Time.time + .2f;
            }
            float crosswind = (Mathf.PerlinNoise(Time.time * .86f, 3.5f) - .5f) * exposure * 9;
            var leftArm = leftHand.position - leftElbow.position;
            var rightArm = rightHand.position - rightElbow.position;
            foreach (var joint in joints)
            {
                if (reset) joint.Bend = joint.Velocity = Vector2.zero;
                if (joint.Parent != null && joint.Part != Part.Knit) continue;
                // Measure the animated attachment, including head bob, arm swings and braking.
                var position = joint.Bone.position;
                if (joint.Part == Part.Knit) position += joint.Bone.up * .075f;
                if (joint.Part == Part.Sleeve) position += joint.Bone.up * (.1f * joint.Panel);
                var v = reset || dt <= 0 ? Vector3.zero : (position - joint.Anchor) / dt;
                joint.Anchor = position;
                if (joint.Part is Part.Knit or Part.Sleeve)
                {
                    // Sample the animated cloth before applying offsets. Steady travel cancels out.
                    var pull = v - drift;
                    var lag = new Vector2(Vector3.Dot(pull, forward), -Vector3.Dot(pull, right));
                    if (joint.Part == Part.Sleeve)
                    {
                        lag.y += joint.Side * Mathf.Max(0, -joint.Bone.up.y);
                        joint.Target = Vector2.ClampMagnitude(lag * (6 * joint.Panel), 12);
                        continue;
                    }
                    // Press the fold nearest the forearm, including the cuff and the inside of the elbow.
                    float leg = joint.Side < 0 ? leftLeg : rightLeg;
                    float lift = 47 * Mathf.Max(0, joint.Panel * leg - .12f);
                    float wake = 3 * Mathf.Max(0, -joint.Panel) * Vector3.Dot(speed, forward);
                    var elbow = joint.Side < 0 ? leftElbow : rightElbow;
                    var arm = joint.Side < 0 ? leftArm : rightArm;
                    float gap = FromSegment(position, elbow.position, arm).magnitude;
                    joint.Contact = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.065f, .17f, gap));
                    float press = 16 * joint.Contact;
                    float flare = lift + wake + Mathf.Min(6, 2 * Mathf.Abs(yaw)) - Mathf.Clamp(v.y * 24, -17, 17) - press;
                    lag = lag * 21 + joint.Outward * flare;
                    lag.y += crosswind;
                    joint.Target = Vector2.ClampMagnitude(lag, 39);
                    continue;
                }
                float pitch = Vector3.Dot(v, forward) - 1.35f * v.y;
                float sway = .4f * yaw - Vector3.Dot(v, right);
                if (joint.Part is Part.Hair or Part.Fringe)
                {
                    // Let acceleration lift the hair without pinning every lock at its limit during a sprint.
                    pitch -= Vector3.Dot(drift, forward) * (joint.Part == Part.Hair ? .52f : .95f);
                    if (joint.Part == Part.Hair) pitch = Mathf.Max(-.5f, pitch);
                    sway += .28f * crosswind;
                    if (joint.Rate > 0)
                    {
                        // Loose tips lift clear of the underlying layer and fan out in the slipstream.
                        float breeze = (Mathf.PerlinNoise(Time.time * 1.6f, 15 + joint.Gust) - .5f) * exposure;
                        float lift = Mathf.Clamp01(drift.magnitude / 5);
                        if (joint.Part == Part.Hair)
                            pitch += .32f + lift * (.65f + .55f * Mathf.Sin(joint.Gust) + .5f * breeze);
                        sway += lift * .65f * Mathf.Cos(joint.Gust) + 1.8f * breeze;
                    }
                }
                if (joint.Part == Part.Strap && !reset && dt > 0)
                {
                    float swing = pitch - Vector3.Dot(travel, forward) / dt;
                    float breeze = Mathf.PerlinNoise(Time.time * 1.15f, 3.5f + .22f * joint.Side) - .5f;
                    sway += joint.Side * Mathf.Clamp(swing, -1.6f, 1.6f) + 2.2f * breeze * exposure;
                }
                joint.Target = new Vector2(Mathf.Clamp(pitch, -4, 8), Mathf.Clamp(sway, -4, 4));
            }
            initialized = true;
            previousPosition = actor.position;
            previousForward = forward;
            if (!reset && dt > 0) Advance(dt);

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
                    float spread = joint.Side * (23 * top - 3) + (6 + 6 * edge) * bend.y;
                    // The free strip falls inwards past the elbow, then rolls out over the hem.
                    float curl = Mathf.Sin(Mathf.InverseLerp(3, 9, depth) * 2 * Mathf.PI) / (1 + .18f * Mathf.Abs(bend.x));
                    spread -= joint.Side * 12 * curl;
                    trail += 7 * curl;
                    var direction = Quaternion.AngleAxis(spread, forward) * Quaternion.AngleAxis(trail, right) * Vector3.down;
                    if (depth >= 3) direction = SwingTail(joint, direction, travel, reset, dt);
                    // ponytail: approximate the sweater with a flared guard until mesh collision is available.
                    var relative = bone.position - hips.position;
                    float radius = .365f + .042f * Mathf.InverseLerp(.15f, 0, Mathf.Abs(relative.y + .055f));
                    float side = joint.Side * Vector3.Dot(relative, right) / radius;
                    float back = Mathf.Max(0, -Vector3.Dot(relative, forward)) / radius;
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
                    if (depth >= 3) direction = SlideAlongWall(actor, bone.position, direction.normalized, .10f);
                    bone.rotation = Quaternion.FromToRotation(bone.up, direction) * bone.rotation;
                    // Spread the roll over the strip, keeping the broad face visible below the elbow.
                    if (depth >= 3)
                        bone.rotation = Quaternion.AngleAxis(joint.Side * (depth <= 5 ? -8 : 4) + bend.y, direction) * bone.rotation;
                    continue;
                }

                // Absolute bend relative to the authored shape, never add the same angle at every joint.
                float weight = Mathf.Clamp01((depth + 1) * .25f);
                switch (joint.Part)
                {
                    case Part.Hair:
                        // Taper toward the centre except for the two locks that fall over the shoulder straps.
                        float collar = 7 + 16 * joint.Side * joint.Side;
                        float trail = Mathf.Clamp(collar + bend.x * 8, collar - 6, 44);
                        float curl = Mathf.Abs(joint.Side) > .95f ? 8 : -10 * weight;
                        bend = new Vector2(trail, bend.y * 10 + curl * joint.Side) * weight;
                        break;
                    case Part.Fringe:
                        bend = new Vector2(Mathf.Clamp(bend.x * 3, -9, 6), bend.y * 8) * weight;
                        break;
                    case Part.Bow:
                        bend = new Vector2(Mathf.Clamp(bend.x * 9, -4, 57), bend.y * 6) * Mathf.Clamp01((depth + 1) * .14f);
                        break;
                    case Part.Knit:
                        // Let folds slide along the hem even when the thigh stops inward movement.
                        var radial = joint.Outward;
                        float flare = Vector2.Dot(bend, radial);
                        var slide = Vector2.ClampMagnitude(bend - radial * flare, 14);
                        float knee = joint.Side < 0 ? leftLeg : rightLeg;
                        float clearance = Mathf.Max(-4 - depth * 4 - 7 * joint.Contact,
                            (joint.Panel * knee - .20f) * 37 - 11 * Mathf.Abs(joint.Side));
                        float drape = Mathf.Clamp(flare - 11 * weight - 7 * joint.Contact, clearance, 29);
                        bend = (slide + radial * drape) * weight;
                        break;
                    case Part.Sleeve:
                        // Ease the loose fold out as the arm closes against the side seam.
                        var waist = hips.position;
                        var offset = FromSegment(bone.position, waist, chest.position - waist);
                        float pressure = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.175f, .305f, offset.magnitude));
                        // A folded arm fills the crease. Keep both sleeve supports around the elbow.
                        var forearm = joint.Side < 0 ? leftElbow : rightElbow;
                        float freedom = Mathf.SmoothStep(.5f, 1, Mathf.InverseLerp(.1f, .85f,
                            Vector3.Dot(forearm.parent.up, forearm.up)));
                        pressure *= freedom;
                        bend *= freedom;
                        var normal = (offset + right * (.1f * joint.Side)).normalized;
                        var axis = bone.InverseTransformDirection(normal);
                        var scale = joint.RestScale;
                        scale.x *= 1 - .22f * pressure * axis.x * axis.x;
                        scale.z *= 1 - .22f * pressure * axis.z * axis.z;
                        bone.localScale = scale;
                        bone.position += normal * (.041f * pressure);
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
                if (depth >= 1 && joint.Part is (Part.Hair or Part.Knit))
                {
                    var up = bone.up;
                    var corrected = SlideAlongWall(actor, bone.position, up, .08f);
                    if (corrected != up) bone.rotation = Quaternion.FromToRotation(up, corrected) * bone.rotation;
                }
            }
        }

        // ponytail: sweep toward each free link horizontally. Overhangs need a volume test.
        private static Vector3 SlideAlongWall(Transform actor, Vector3 pivot, Vector3 direction, float length)
        {
            var tip = pivot + direction * length;
            var origin = actor.position;
            origin.y = tip.y;
            var span = tip - origin;
            const float margin = .024f;
            if (!Physics.Raycast(origin, span, out var hit, span.magnitude + margin,
                    Physics.DefaultRaycastLayers & ~SoraWeather.RainCoverMask, QueryTriggerInteraction.Ignore) ||
                hit.transform.IsChildOf(actor)) return direction;

            float push = margin - Vector3.Dot(tip - hit.point, hit.normal);
            return Vector3.RotateTowards(direction, direction * length + hit.normal * push, .42f, 0);
        }

        private static Vector3 FromSegment(Vector3 point, Vector3 start, Vector3 span)
        {
            var delta = point - start;
            return delta - span * Mathf.Clamp01(Vector3.Dot(delta, span) / Mathf.Max(span.sqrMagnitude, .000001f));
        }

        private static Vector3 SwingTail(Joint joint, Vector3 target, Vector3 travel, bool reset, float dt)
        {
            // Forward speed already drives trail. Only motion relative to the body pulls on this link.
            var pivot = joint.Bone.position;
            var displacement = pivot - joint.Anchor - travel;
            joint.Anchor = pivot;
            if (reset)
            {
                joint.Swing = Vector3.zero;
                joint.Direction = target;
            }
            else if (dt > 0)
            {
                float free = Mathf.InverseLerp(3, 9, joint.Depth);
                float frequency = Mathf.Lerp(35, 10, free);
                var drag = Vector3.ClampMagnitude(displacement / dt, 2) * Mathf.Lerp(.035f, .21f, free);
                int steps = Mathf.CeilToInt(dt * 120);
                float h = dt / steps;
                for (int i = 0; i < steps; i++)
                {
                    joint.Swing += ((target - drag - joint.Direction) * frequency - .98f * joint.Swing) * (frequency * h);
                    joint.Direction = (joint.Direction + joint.Swing * h).normalized;
                    joint.Swing = Vector3.ProjectOnPlane(joint.Swing, joint.Direction);
                }
            }
            return joint.Direction;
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
                    if (joint.Part is Part.Hair or Part.Fringe)
                    {
                        // The short outer layers settle sooner than the long locks down the back.
                        frequency = Mathf.Max(14, 31 - 6 * joint.Depth) + 5 * Mathf.Abs(joint.Side);
                        if (joint.Rate > 0) frequency *= joint.Rate;
                        damping = 1.04f;
                    }
                    if (joint.Part == Part.Knit)
                    {
                        // The back panels hang free below the button. Delay the edge more than the waist.
                        frequency = 35 - 7 * joint.Depth + 4 * Mathf.Min(0, joint.Panel);
                        damping = 1.18f;
                        target = Vector2.Lerp(target, joint.Target, .35f);
                    }
                    if (joint.Part == Part.Sleeve) frequency = joint.Panel > 0 ? 18 : 26;
                    joint.Velocity += ((target - joint.Bend) * frequency - damping * joint.Velocity) * (frequency * h);
                    joint.Bend += joint.Velocity * h;
                }
        }
    }
}

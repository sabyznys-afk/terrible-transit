using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Stations
{
    /// <summary>Bone name constants of the procedural humanoid ragdoll (16 bones). Used as child GameObject names.</summary>
    public static class RagdollBones
    {
        public const string Pelvis = "Pelvis", Spine = "Spine", Chest = "Chest", Head = "Head";
        public const string UpperArmL = "UpperArm_L", LowerArmL = "LowerArm_L", HandL = "Hand_L";
        public const string UpperArmR = "UpperArm_R", LowerArmR = "LowerArm_R", HandR = "Hand_R";
        public const string ThighL = "Thigh_L", ShinL = "Shin_L", FootL = "Foot_L";
        public const string ThighR = "Thigh_R", ShinR = "Shin_R", FootR = "Foot_R";
        public static readonly string[] All =
        {
            Pelvis, Spine, Chest, Head, UpperArmL, LowerArmL, HandL, UpperArmR, LowerArmR, HandR, ThighL, ShinL, FootL, ThighR, ShinR, FootR
        };
    }

    /// <summary>Static description of one bone: shape in root space (standing pose, root at the feet, +Y up, all bone rotations identity), mass and joint limits.</summary>
    public sealed class RagdollBoneSpec
    {
        public string Name, Parent;          // Parent == null for the pelvis (root bone)
        public Vector3 Center;               // bone centre, root space, standing pose
        public bool IsBox; public Vector3 BoxSize; public float Radius, Height;   // box or Y-aligned capsule
        public float Mass;
        public Vector3 Anchor;               // joint anchor, root space (unused for the pelvis)
        public float LowTwist, HighTwist, Swing1, Swing2;   // degrees; CharacterJoint axis = Y (limb), swing axis = X
        /// <summary>Conservative upper bound of the rotation angle (degrees) a joint can reach.</summary>
        public float MaxJointAngle => Mathf.Max(Mathf.Abs(LowTwist), Mathf.Abs(HighTwist)) + Mathf.Max(Swing1, Swing2);
    }

    /// <summary>The humanoid definition. ~75 kg total, no art assets needed. Left = -X, right = +X.</summary>
    public static class HumanoidSpec
    {
        public const float TargetTotalMassKg = 75f, MaxAdjacentMassRatio = 8f, StandingPelvisHeight = 0.95f;

        static RagdollBoneSpec Box(string n, string p, Vector3 c, Vector3 size, float m, Vector3 anchor, float lt, float ht, float s1, float s2)
            => new RagdollBoneSpec { Name = n, Parent = p, Center = c, IsBox = true, BoxSize = size, Mass = m, Anchor = anchor, LowTwist = lt, HighTwist = ht, Swing1 = s1, Swing2 = s2 };
        static RagdollBoneSpec Cap(string n, string p, Vector3 c, float r, float h, float m, Vector3 anchor, float lt, float ht, float s1, float s2)
            => new RagdollBoneSpec { Name = n, Parent = p, Center = c, Radius = r, Height = h, Mass = m, Anchor = anchor, LowTwist = lt, HighTwist = ht, Swing1 = s1, Swing2 = s2 };

        static List<RagdollBoneSpec> Build()
        {
            var l = new List<RagdollBoneSpec>
            {
                Box(RagdollBones.Pelvis, null, new Vector3(0, .95f, 0), new Vector3(.32f, .20f, .20f), 11f, Vector3.zero, 0, 0, 0, 0),
                Box(RagdollBones.Spine, RagdollBones.Pelvis, new Vector3(0, 1.15f, 0), new Vector3(.30f, .20f, .18f), 7.5f, new Vector3(0, 1.05f, 0), -20, 20, 25, 20),
                Box(RagdollBones.Chest, RagdollBones.Spine, new Vector3(0, 1.37f, 0), new Vector3(.34f, .24f, .20f), 12.5f, new Vector3(0, 1.25f, 0), -20, 20, 25, 20),
                Cap(RagdollBones.Head, RagdollBones.Chest, new Vector3(0, 1.65f, 0), .10f, .26f, 5f, new Vector3(0, 1.50f, 0), -45, 45, 45, 35),
            };
            foreach (var side in new[] { -1, 1 })
            {
                string s = side < 0 ? "_L" : "_R"; float x = .22f * side, lx = .10f * side;
                l.Add(Cap("UpperArm" + s, RagdollBones.Chest, new Vector3(x, 1.28f, 0), .05f, .30f, 2.2f, new Vector3(x, 1.43f, 0), -30, 60, 100, 70));
                l.Add(Cap("LowerArm" + s, "UpperArm" + s, new Vector3(x, 1.00f, 0), .04f, .28f, 1.6f, new Vector3(x, 1.14f, 0), -10, 10, 110, 5));
                l.Add(Box("Hand" + s, "LowerArm" + s, new Vector3(x, .79f, 0), new Vector3(.07f, .12f, .04f), .5f, new Vector3(x, .86f, 0), -20, 20, 40, 30));
                l.Add(Cap("Thigh" + s, RagdollBones.Pelvis, new Vector3(lx, .66f, 0), .08f, .44f, 8.5f, new Vector3(lx, .88f, 0), -25, 25, 80, 40));
                l.Add(Cap("Shin" + s, "Thigh" + s, new Vector3(lx, .25f, 0), .06f, .38f, 5.5f, new Vector3(lx, .44f, 0), -5, 5, 90, 5));
                l.Add(Box("Foot" + s, "Shin" + s, new Vector3(lx, .03f, .05f), new Vector3(.10f, .06f, .26f), 1.2f, new Vector3(lx, .08f, 0), -10, 10, 40, 15));
            }
            return l;
        }

        static List<RagdollBoneSpec> _cache;
        /// <summary>Bones in parent-before-child order. Do not mutate.</summary>
        public static IReadOnlyList<RagdollBoneSpec> Bones => _cache ?? (_cache = Build());
        public static float TotalMass { get { float m = 0; foreach (var b in Bones) m += b.Mass; return m; } }

        /// <summary>Largest max(parent,child)/min(parent,child) mass ratio over all joints (stability rule: keep below MaxAdjacentMassRatio).</summary>
        public static float WorstMassRatio()
        {
            var map = new Dictionary<string, float>(); foreach (var b in Bones) map[b.Name] = b.Mass;
            float worst = 1f;
            foreach (var b in Bones) { if (b.Parent == null) continue; float a = map[b.Parent], c = b.Mass; worst = Mathf.Max(worst, Mathf.Max(a, c) / Mathf.Min(a, c)); }
            return worst;
        }
    }
}

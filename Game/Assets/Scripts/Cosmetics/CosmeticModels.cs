using System;

namespace TerribleTransit.Cosmetics
{
    /// <summary>
    /// Procedural low-poly models for the 60 items: CANDIDATES, awaiting owner approval (no artist has looked at them).
    /// Plain coloured primitives, no textures, fully deterministic. Each model sits in its slot's local frame:
    /// Hat origin = top of the head, Face = eye line centre on the face surface, Body = torso centre, Back = mount point on the back (model extends to -Z),
    /// BusDecal = centre of the bus side panel (thin in X, spans Y and Z), BusOrnament = roof mount point. +Y up, +Z forward, metres.
    /// Triangle budget and bounds below are PROVISIONAL numbers, enforced by tests.
    /// </summary>
    public static class CosmeticModels
    {
        public const int TriangleBudget = 400;

        /// <summary>PROVISIONAL allowed bounds (min xyz, max xyz) per slot.</summary>
        public static void SlotBounds(CosmeticSlot s, out float[] min, out float[] max)
        {
            switch (s)
            {
                case CosmeticSlot.Hat: min = new[] { -0.4f, -0.1f, -0.4f }; max = new[] { 0.4f, 0.55f, 0.4f }; break;
                case CosmeticSlot.Face: min = new[] { -0.3f, -0.2f, -0.05f }; max = new[] { 0.3f, 0.2f, 0.25f }; break;
                case CosmeticSlot.Body: min = new[] { -0.45f, -0.5f, -0.3f }; max = new[] { 0.45f, 0.5f, 0.3f }; break;
                case CosmeticSlot.Back: min = new[] { -0.5f, -0.6f, -0.6f }; max = new[] { 0.5f, 0.6f, 0.05f }; break;
                case CosmeticSlot.BusDecal: min = new[] { -0.05f, -1.6f, -4.5f }; max = new[] { 0.1f, 1.6f, 4.5f }; break;
                default: min = new[] { -0.8f, -0.1f, -0.8f }; max = new[] { 0.8f, 1.2f, 0.8f }; break;
            }
        }

        const uint Red = 0xC0392B, Blue = 0x2E5E9E, Navy = 0x1F2D4A, Yel = 0xF2C230, Org = 0xE67E22, Grn = 0x3E8E41, Wht = 0xF2F2EC, Blk = 0x222222,
            Gry = 0x8C9096, Brn = 0x7B5233, Tan = 0xD8B98A, Pink = 0xE887B4, Prp = 0x7A4FA8, Gold = 0xE0B030, Cyn = 0x4FB3C8, Skin = 0xE8B890, Dk = 0x3A3A3A;

        public static LowPolyMesh Build(string itemId)
        {
            var b = new MeshBuilder();
            switch (itemId)
            {
                // ---- hats (origin: top of head, head radius about 0.13)
                case "hat.cap_driver": b.Cyl(0, 0.05f, 0, 0.15f, 0.14f, 0.1f, 8, Navy).Box(0, 0.0f, 0.17f, 0.2f, 0.02f, 0.14f, Navy).Box(0, 0.1f, 0, 0.04f, 0.02f, 0.04f, Yel); break;
                case "hat.beanie": b.Ball(0, 0.04f, 0, 0.15f, 0.12f, 0.15f, 8, 4, Red).Ball(0, 0.18f, 0, 0.04f, 0.04f, 0.04f, 6, 3, Wht); break;
                case "hat.bowler": b.Ball(0, 0.08f, 0, 0.14f, 0.12f, 0.14f, 8, 4, Blk).Cyl(0, 0.0f, 0, 0.22f, 0.22f, 0.02f, 10, Blk); break;
                case "hat.traffic_cone": b.Cyl(0, 0.17f, 0, 0.14f, 0, 0.34f, 8, Org).Box(0, 0.02f, 0, 0.3f, 0.03f, 0.3f, Org).Cyl(0, 0.15f, 0, 0.1f, 0.09f, 0.05f, 8, Wht); break;
                case "hat.straw": b.Cyl(0, 0.0f, 0, 0.3f, 0.3f, 0.02f, 12, Tan).Cyl(0, 0.07f, 0, 0.14f, 0.12f, 0.14f, 8, Tan).Cyl(0, 0.04f, 0, 0.145f, 0.145f, 0.03f, 8, Red); break;
                case "hat.top_hat": b.Cyl(0, 0.0f, 0, 0.2f, 0.2f, 0.02f, 10, Blk).Cyl(0, 0.17f, 0, 0.13f, 0.13f, 0.32f, 8, Blk).Cyl(0, 0.07f, 0, 0.135f, 0.135f, 0.05f, 8, Red); break;
                case "hat.hard_hat": b.Ball(0, 0.05f, 0, 0.16f, 0.14f, 0.16f, 8, 4, Yel).Box(0, 0.0f, 0.17f, 0.18f, 0.02f, 0.1f, Yel).Box(0, 0.17f, 0, 0.04f, 0.03f, 0.26f, Org); break;
                case "hat.party": b.Cyl(0, 0.17f, 0, 0.11f, 0, 0.34f, 8, Pink).Ball(0, 0.35f, 0, 0.03f, 0.03f, 0.03f, 6, 3, Yel).Cyl(0, 0.1f, 0, 0.09f, 0.08f, 0.03f, 8, Cyn); break;
                case "hat.crown": b.Cyl(0, 0.06f, 0, 0.14f, 0.14f, 0.12f, 8, Gold); for (int i = 0; i < 4; i++) { double a = Math.PI / 2 * i; b.Cyl((float)Math.Cos(a) * 0.12f, 0.17f, (float)Math.Sin(a) * 0.12f, 0.035f, 0, 0.1f, 4, Gold); } b.Ball(0, 0.1f, 0.14f, 0.025f, 0.025f, 0.025f, 6, 3, Red); break;
                case "hat.aviator": b.Ball(0, 0.04f, 0, 0.15f, 0.13f, 0.15f, 8, 4, Brn).Box(0.15f, 0.0f, 0, 0.03f, 0.1f, 0.12f, Brn).Box(-0.15f, 0.0f, 0, 0.03f, 0.1f, 0.12f, Brn).Box(0, 0.06f, 0.14f, 0.2f, 0.05f, 0.03f, Gry); break;
                // ---- faces (origin: eye line centre on the face)
                case "face.glasses": b.Ring(-0.07f, 0, 0.02f, 0.045f, 0.008f, 8, 3, Blk).Ring(0.07f, 0, 0.02f, 0.045f, 0.008f, 8, 3, Blk).Box(0, 0.02f, 0.02f, 0.04f, 0.012f, 0.012f, Blk); break;
                case "face.shades": b.Box(-0.07f, 0, 0.02f, 0.1f, 0.06f, 0.02f, Blk).Box(0.07f, 0, 0.02f, 0.1f, 0.06f, 0.02f, Blk).Box(0, 0.02f, 0.02f, 0.05f, 0.012f, 0.012f, Blk); break;
                case "face.moustache": b.Ball(-0.05f, -0.09f, 0.04f, 0.06f, 0.025f, 0.02f, 6, 3, Brn).Ball(0.05f, -0.09f, 0.04f, 0.06f, 0.025f, 0.02f, 6, 3, Brn); break;
                case "face.monocle": b.Ring(0.07f, 0, 0.02f, 0.05f, 0.008f, 10, 3, Gold).Box(0.07f, -0.1f, 0.02f, 0.006f, 0.1f, 0.006f, Gold); break;
                case "face.goggles": b.Ring(-0.075f, 0, 0.03f, 0.05f, 0.015f, 8, 3, Brn).Ring(0.075f, 0, 0.03f, 0.05f, 0.015f, 8, 3, Brn).Box(0, 0, 0.03f, 0.06f, 0.02f, 0.02f, Brn).Box(0, 0, -0.04f, 0.28f, 0.03f, 0.01f, Brn); break;
                case "face.mask": b.Box(0, -0.08f, 0.04f, 0.2f, 0.1f, 0.03f, Cyn).Box(-0.11f, -0.04f, 0.0f, 0.01f, 0.01f, 0.1f, Cyn).Box(0.11f, -0.04f, 0.0f, 0.01f, 0.01f, 0.1f, Cyn); break;
                case "face.eyepatch": b.Box(0.07f, 0, 0.03f, 0.09f, 0.07f, 0.02f, Blk).Box(0, 0.05f, 0.0f, 0.3f, 0.01f, 0.01f, Blk); break;
                case "face.clown_nose": b.Ball(0, -0.04f, 0.1f, 0.05f, 0.05f, 0.05f, 8, 4, Red); break;
                case "face.star_shades": for (int s = -1; s <= 1; s += 2) { b.Box(s * 0.07f, 0, 0.02f, 0.1f, 0.03f, 0.02f, Pink).Box(s * 0.07f, 0, 0.02f, 0.03f, 0.1f, 0.02f, Pink).Box(s * 0.07f, 0, 0.025f, 0.07f, 0.07f, 0.02f, Pink); } b.Box(0, 0.02f, 0.02f, 0.04f, 0.012f, 0.012f, Pink); break;
                case "face.golden_moustache": b.Ball(-0.06f, -0.09f, 0.04f, 0.07f, 0.03f, 0.025f, 8, 4, Gold).Ball(0.06f, -0.09f, 0.04f, 0.07f, 0.03f, 0.025f, 8, 4, Gold).Cyl(-0.12f, -0.085f, 0.04f, 0.015f, 0, 0.05f, 4, Gold, 'x').Cyl(0.12f, -0.085f, 0.04f, 0.015f, 0, 0.05f, 4, Gold, 'x'); break;
                // ---- bodies (origin: torso centre; torso about 0.4 wide, 0.5 tall, 0.22 deep)
                case "body.vest": b.Box(0, 0, 0.12f, 0.42f, 0.5f, 0.03f, Org).Box(0, 0, -0.12f, 0.42f, 0.5f, 0.03f, Org).Box(0, 0.0f, 0.14f, 0.42f, 0.04f, 0.01f, Wht).Box(-0.2f, 0.0f, 0, 0.03f, 0.5f, 0.24f, Org).Box(0.2f, 0.0f, 0, 0.03f, 0.5f, 0.24f, Org); break;
                case "body.jacket": b.Box(0, 0, 0, 0.44f, 0.5f, 0.26f, Navy).Box(0, 0.1f, 0.14f, 0.04f, 0.28f, 0.01f, Yel).Box(-0.27f, 0.0f, 0, 0.1f, 0.45f, 0.14f, Navy).Box(0.27f, 0.0f, 0, 0.1f, 0.45f, 0.14f, Navy); break;
                case "body.hoodie": b.Box(0, 0, 0, 0.44f, 0.5f, 0.26f, Gry).Ball(0, 0.27f, -0.08f, 0.14f, 0.1f, 0.1f, 8, 4, Gry).Box(0, -0.12f, 0.14f, 0.2f, 0.1f, 0.01f, Dk); break;
                case "body.raincoat": b.Box(0, -0.02f, 0, 0.46f, 0.54f, 0.28f, Yel).Box(0, 0.1f, 0.15f, 0.04f, 0.3f, 0.01f, Org).Ball(0, 0.27f, -0.06f, 0.15f, 0.08f, 0.1f, 8, 3, Yel); break;
                case "body.shirt_tie": b.Box(0, 0, 0, 0.42f, 0.5f, 0.24f, Wht).Box(0, 0.05f, 0.125f, 0.06f, 0.3f, 0.01f, Red).Box(0, 0.22f, 0.12f, 0.16f, 0.04f, 0.03f, Wht); break;
                case "body.holiday_shirt": b.Box(0, 0, 0, 0.42f, 0.5f, 0.24f, Cyn).Ball(-0.1f, 0.1f, 0.13f, 0.06f, 0.06f, 0.015f, 6, 3, Pink).Ball(0.1f, -0.1f, 0.13f, 0.06f, 0.06f, 0.015f, 6, 3, Yel).Ball(0.05f, 0.15f, 0.13f, 0.04f, 0.04f, 0.015f, 6, 3, Org); break;
                case "body.scarf": b.Cyl(0, 0.2f, 0, 0.2f, 0.17f, 0.1f, 8, Red).Box(0.12f, -0.05f, 0.14f, 0.07f, 0.5f, 0.02f, Red).Box(0.12f, -0.1f, 0.14f, 0.07f, 0.04f, 0.025f, Wht); break;
                case "body.tuxedo": b.Box(0, 0, 0, 0.44f, 0.5f, 0.26f, Blk).Box(0, 0.05f, 0.14f, 0.12f, 0.38f, 0.01f, Wht).Box(0, 0.2f, 0.145f, 0.1f, 0.04f, 0.01f, Blk).Box(-0.27f, 0, 0, 0.1f, 0.45f, 0.14f, Blk).Box(0.27f, 0, 0, 0.1f, 0.45f, 0.14f, Blk); break;
                case "body.cape": b.Box(0, 0.0f, -0.14f, 0.5f, 0.8f, 0.02f, Red).Box(0, 0.26f, -0.12f, 0.3f, 0.05f, 0.05f, Gold).Ball(0, 0.26f, 0.05f, 0.04f, 0.04f, 0.03f, 6, 3, Gold); break;
                case "body.golden_jacket": b.Box(0, 0, 0, 0.44f, 0.5f, 0.26f, Gold).Box(0, 0.0f, 0.14f, 0.03f, 0.5f, 0.01f, Wht).Box(-0.27f, 0, 0, 0.1f, 0.45f, 0.14f, Gold).Box(0.27f, 0, 0, 0.1f, 0.45f, 0.14f, Gold).Box(0, 0.22f, 0, 0.3f, 0.06f, 0.3f, Yel); break;
                // ---- backs (origin: mount point; model extends to -Z)
                case "back.satchel": b.Box(0, -0.1f, -0.1f, 0.34f, 0.26f, 0.12f, Brn).Box(0, 0.05f, -0.03f, 0.04f, 0.4f, 0.02f, Dk).Box(0, -0.06f, -0.17f, 0.12f, 0.08f, 0.02f, Tan); break;
                case "back.backpack": b.Box(0, 0, -0.12f, 0.3f, 0.42f, 0.2f, Grn).Box(0, -0.1f, -0.25f, 0.2f, 0.16f, 0.07f, Grn).Box(-0.1f, 0.08f, -0.01f, 0.04f, 0.3f, 0.02f, Dk).Box(0.1f, 0.08f, -0.01f, 0.04f, 0.3f, 0.02f, Dk); break;
                case "back.ticket_roll": b.Cyl(0, 0, -0.15f, 0.14f, 0.14f, 0.2f, 10, Wht, 'x').Cyl(0, 0, -0.15f, 0.04f, 0.04f, 0.22f, 6, Brn, 'x').Box(0, 0.0f, -0.02f, 0.05f, 0.05f, 0.03f, Dk); break;
                case "back.umbrella": b.Cyl(0, 0, -0.3f, 0.015f, 0.015f, 0.9f, 4, Dk, 'y').Box(0, 0, -0.15f, 0.03f, 0.03f, 0.3f, Dk).Cyl(0, 0.5f, -0.3f, 0.3f, 0, 0.18f, 8, Red); break;
                case "back.thermos": b.Cyl(0, -0.05f, -0.12f, 0.07f, 0.07f, 0.34f, 8, Gry).Cyl(0, 0.15f, -0.12f, 0.075f, 0.075f, 0.06f, 8, Red).Box(0, 0.0f, -0.03f, 0.03f, 0.3f, 0.02f, Dk); break;
                case "back.lantern": b.Cyl(0, 0, -0.12f, 0.09f, 0.09f, 0.2f, 6, Yel).Cyl(0, 0.13f, -0.12f, 0.1f, 0.04f, 0.06f, 6, Dk).Cyl(0, -0.13f, -0.12f, 0.1f, 0.1f, 0.04f, 6, Dk).Box(0, 0.0f, -0.03f, 0.03f, 0.2f, 0.02f, Dk); break;
                case "back.paper_wings": for (int s = -1; s <= 1; s += 2) { b.Box(s * 0.22f, 0.1f, -0.1f, 0.34f, 0.04f, 0.12f, Wht).Box(s * 0.4f, 0.0f, -0.1f, 0.12f, 0.04f, 0.1f, Wht).Box(s * 0.18f, -0.12f, -0.1f, 0.26f, 0.04f, 0.1f, Wht); } break;
                case "back.cardboard_jetpack": b.Cyl(-0.1f, 0, -0.14f, 0.08f, 0.08f, 0.4f, 8, Tan).Cyl(0.1f, 0, -0.14f, 0.08f, 0.08f, 0.4f, 8, Tan).Cyl(-0.1f, -0.27f, -0.14f, 0.06f, 0.02f, 0.14f, 6, Org).Cyl(0.1f, -0.27f, -0.14f, 0.06f, 0.02f, 0.14f, 6, Org).Box(0, 0.05f, -0.06f, 0.32f, 0.05f, 0.04f, Dk); break;
                case "back.inflatable_duck": b.Ball(0, -0.05f, -0.2f, 0.17f, 0.14f, 0.2f, 8, 4, Yel).Ball(0, 0.13f, -0.1f, 0.09f, 0.09f, 0.09f, 8, 4, Yel).Box(0, 0.12f, -0.02f, 0.06f, 0.03f, 0.06f, Org); break;
                case "back.golden_bus_model": b.Box(0, 0, -0.2f, 0.18f, 0.16f, 0.4f, Gold).Box(0, 0.07f, -0.2f, 0.16f, 0.04f, 0.3f, Yel).Cyl(-0.1f, -0.09f, -0.12f, 0.04f, 0.04f, 0.03f, 6, Dk, 'x').Cyl(0.1f, -0.09f, -0.12f, 0.04f, 0.04f, 0.03f, 6, Dk, 'x').Cyl(-0.1f, -0.09f, -0.3f, 0.04f, 0.04f, 0.03f, 6, Dk, 'x').Cyl(0.1f, -0.09f, -0.3f, 0.04f, 0.04f, 0.03f, 6, Dk, 'x'); break;
                // ---- bus decals (origin: side panel centre; X is the thin direction)
                case "decal.racing_stripe": b.Box(0, 0.1f, 0, 0.02f, 0.14f, 8f, Wht).Box(0, -0.1f, 0, 0.02f, 0.06f, 8f, Red); break;
                case "decal.flames": for (int i = 0; i < 6; i++) b.Box(0, -0.2f, -3.5f + i * 1.4f, 0.02f, 0.5f, 0.5f, i % 2 == 0 ? Org : Yel); b.Box(0, -0.45f, 0, 0.02f, 0.1f, 8f, Red); break;
                case "decal.checker_band": for (int i = 0; i < 16; i++) b.Box(0, i % 2 == 0 ? 0.1f : -0.1f, -3.75f + i * 0.5f, 0.02f, 0.2f, 0.5f, i % 2 == 0 ? Blk : Wht); break;
                case "decal.star_field": for (int i = 0; i < 8; i++) b.Cyl(0, 0.5f - (i % 3) * 0.5f, -3.4f + i * 1f, 0.16f, 0.16f, 0.02f, 5, Yel, 'x'); break;
                case "decal.flowers": for (int i = 0; i < 5; i++) { b.Cyl(0, -0.2f + (i % 2) * 0.4f, -3f + i * 1.5f, 0.18f, 0.18f, 0.02f, 6, Pink, 'x'); b.Cyl(0.02f, -0.2f + (i % 2) * 0.4f, -3f + i * 1.5f, 0.07f, 0.07f, 0.02f, 6, Yel, 'x'); } break;
                case "decal.painted_dents": for (int i = 0; i < 5; i++) b.Ball(0, -0.3f + (i * 37 % 5) * 0.2f, -3f + i * 1.5f, 0.05f, 0.25f, 0.4f, 6, 3, Gry); break;
                case "decal.lightning": for (int i = 0; i < 4; i++) { b.Box(0, 0.35f, -2.6f + i * 1.7f, 0.02f, 0.5f, 0.2f, Yel); b.Box(0, -0.05f, -2.4f + i * 1.7f, 0.02f, 0.5f, 0.2f, Yel); } break;
                case "decal.camouflage": for (int i = 0; i < 7; i++) b.Ball(0, -0.4f + (i * 3 % 4) * 0.4f, -3.6f + i * 1.2f, 0.03f, 0.35f, 0.7f, 6, 3, i % 2 == 0 ? Grn : Brn); break;
                case "decal.sunset": b.Box(0, 0.45f, 0, 0.02f, 0.3f, 8f, Org).Box(0, 0.15f, 0, 0.02f, 0.3f, 8f, Pink).Box(0, -0.15f, 0, 0.02f, 0.3f, 8f, Prp).Cyl(0, 0.05f, 2.5f, 0.25f, 0.25f, 0.02f, 8, Yel, 'x'); break;
                case "decal.gold_leaf": b.Box(0, 0, 0, 0.02f, 0.08f, 8f, Gold).Box(0, 0.45f, 0, 0.02f, 0.04f, 7f, Gold).Box(0, -0.45f, 0, 0.02f, 0.04f, 7f, Gold); for (int i = 0; i < 5; i++) b.Cyl(0.01f, 0, -3f + i * 1.5f, 0.15f, 0.15f, 0.02f, 4, Gold, 'x'); break;
                // ---- bus ornaments (origin: roof mount point)
                case "ornament.roof_flag": b.Cyl(0, 0.3f, 0, 0.012f, 0.012f, 0.6f, 4, Dk).Box(0.12f, 0.52f, 0, 0.24f, 0.16f, 0.01f, Red); break;
                case "ornament.antenna_ball": b.Cyl(0, 0.25f, 0, 0.01f, 0.01f, 0.5f, 4, Dk).Ball(0, 0.54f, 0, 0.05f, 0.05f, 0.05f, 6, 3, Yel); break;
                case "ornament.pennant": b.Cyl(0, 0.3f, 0, 0.012f, 0.012f, 0.6f, 4, Dk).Box(0.1f, 0.5f, 0, 0.2f, 0.02f, 0.01f, Blue).Box(0.05f, 0.54f, 0, 0.1f, 0.02f, 0.01f, Blue); break;
                case "ornament.toy_siren": b.Cyl(0, 0.03f, 0, 0.14f, 0.14f, 0.06f, 8, Dk).Ball(0, 0.12f, 0, 0.1f, 0.1f, 0.1f, 8, 4, Red); break;
                case "ornament.roof_sign": b.Cyl(-0.2f, 0.15f, 0, 0.012f, 0.012f, 0.3f, 4, Dk).Cyl(0.2f, 0.15f, 0, 0.012f, 0.012f, 0.3f, 4, Dk).Box(0, 0.4f, 0, 0.6f, 0.25f, 0.03f, Wht).Box(0, 0.4f, 0.02f, 0.5f, 0.05f, 0.01f, Blue); break;
                case "ornament.roof_garden": b.Box(0, 0.05f, 0, 0.6f, 0.1f, 0.4f, Brn); for (int i = 0; i < 4; i++) b.Ball(-0.22f + i * 0.15f, 0.17f, (i % 2 == 0 ? 0.08f : -0.08f), 0.07f, 0.07f, 0.07f, 6, 3, i % 2 == 0 ? Grn : Pink); break;
                case "ornament.horns": b.Cyl(-0.3f, 0.2f, 0, 0.07f, 0, 0.4f, 6, Wht).Cyl(0.3f, 0.2f, 0, 0.07f, 0, 0.4f, 6, Wht).Box(0, 0.03f, 0, 0.7f, 0.06f, 0.14f, Dk); break;
                case "ornament.disco_ball": b.Cyl(0, 0.2f, 0, 0.01f, 0.01f, 0.4f, 4, Dk).Ball(0, 0.55f, 0, 0.2f, 0.2f, 0.2f, 8, 5, Gry).Box(0, 0.55f, 0.18f, 0.06f, 0.06f, 0.04f, Wht); break;
                case "ornament.rain_cloud": b.Ball(-0.12f, 0.6f, 0, 0.18f, 0.12f, 0.15f, 8, 4, Gry).Ball(0.12f, 0.62f, 0, 0.2f, 0.14f, 0.16f, 8, 4, Gry).Ball(0, 0.7f, 0, 0.16f, 0.12f, 0.14f, 8, 4, Gry); for (int i = 0; i < 3; i++) b.Box(-0.15f + i * 0.15f, 0.35f, 0, 0.02f, 0.14f, 0.02f, Cyn); b.Cyl(0, 0.15f, 0, 0.012f, 0.012f, 0.3f, 4, Dk); break;
                case "ornament.golden_trophy": b.Box(0, 0.04f, 0, 0.3f, 0.08f, 0.3f, Dk).Cyl(0, 0.2f, 0, 0.04f, 0.04f, 0.24f, 6, Gold).Cyl(0, 0.5f, 0, 0.07f, 0.2f, 0.36f, 8, Gold).Ring(0.22f, 0.5f, 0, 0.1f, 0.02f, 8, 3, Gold).Ring(-0.22f, 0.5f, 0, 0.1f, 0.02f, 8, 3, Gold); break;
                default: throw new ArgumentException("unknown cosmetic item " + itemId, nameof(itemId));
            }
            return b.Mesh;
        }
    }
}

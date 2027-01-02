using System.Collections.Generic;
using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>What one person has on beyond their type's costume (<see cref="PassengerLook"/>), and what comes out of their pocket.</summary>
    public sealed partial class PassengerCostume
    {
        static readonly Ink[] Cloths = { Ink.Charcoal, Ink.Navy, Ink.Red, Ink.Green, Ink.Teal, Ink.Orange, Ink.Purple, Ink.Tan };
        // facial hair matches the hair painted on the model (zed's is dyed, so theirs is brown)
        static Ink HairOf(string model) => model == "brad" || model == "sid" || model == "tina" ? Ink.Black
            : model == "chad" || model == "karen" ? Ink.Tan : model == "stan" || model == "gertrude" ? Ink.Grey : model == "ian" ? Ink.Ginger : Ink.Brown;

        /// <summary>
        /// Put on what the look says. Like <see cref="Wear"/>, call it before the animator first moves the bones. Returns what was added:
        /// nothing for a plain look, and nothing on a second call.
        /// </summary>
        public static List<Renderer> Extras(PassengerFigure figure, in PassengerLook look)
        {
            var added = new List<Renderer>();
            if (figure.Accessorised || figure.Animator == null || !figure.Animator.isHuman) return added;
            figure.Accessorised = true;
            var head = look.Head; var face = look.Face; var neck = look.Neck; var carry = look.Carry; int colour = look.Colour;
            var cloth = Cloths[colour % Cloths.Length];
            if (head != HeadWear.None) Put(figure, "extra_head", (int)head, colour, m => Headgear(m, head, cloth), added);
            if (face != FaceWear.None) Put(figure, "extra_face", (int)face, colour, m => Facial(m, face, HairOf(figure.Archetype), colour % 2 == 0 ? Ink.Black : Ink.Brown), added);
            if (neck != NeckWear.None) Put(figure, "extra_neck", (int)neck, colour, m => Neckwear(m, neck, cloth), added);
            if (carry != CarryWear.None) Put(figure, "extra_carry", (int)carry, colour, m => Luggage(m, carry, cloth), added);
            if (carry == CarryWear.Tote)
            {
                figure.HandsFull = true;
                var worn = figure.GetComponent<PassengerCostume>();
                if (worn != null) foreach (var r in added) if (r.name == "extra_carry_lHand") worn.AtSide(r, -1);
            }
            return added;
        }

        /// <summary>The phone and the book, out of sight until the figure uses them.</summary>
        public static void Props(PassengerFigure figure)
        {
            if (figure.Phone != null || figure.Animator == null || !figure.Animator.isHuman) return;
            var worn = figure.GetComponent<PassengerCostume>();
            if (worn != null && (worn.Id == "stan" || worn.Id == "karen" || worn.Id == "sid")) figure.HandsFull = true;     // clipboard, handbag, parcel
            var phone = new List<Renderer>(); var book = new List<Renderer>();
            Put(figure, "prop_phone", 0, 0, m =>
            {
                var at = m.Held("lHand", 0.07f);
                m.On("lHand").Box(at, new Vector3(0.15f, 0.015f, 0.075f), Ink.Black);
                m.Box(at + new Vector3(0f, 0.009f, 0f), new Vector3(0.13f, 0.004f, 0.062f), Ink.Silver);
            }, phone);
            Put(figure, "prop_book", 0, 0, m =>
            {
                var at = m.Held("lHand", 0.08f);
                m.On("lHand").Box(at, new Vector3(0.22f, 0.04f, 0.16f), Ink.Red);
                m.Box(at, new Vector3(0.20f, 0.046f, 0.14f), Ink.Cream);
            }, book);
            figure.Phone = phone.Count > 0 ? phone[0].gameObject : null;
            figure.Book = book.Count > 0 ? book[0].gameObject : null;
            if (figure.Phone != null) figure.Phone.SetActive(false);
            if (figure.Book != null) figure.Book.SetActive(false);
        }

        static void Put(PassengerFigure figure, string slot, int what, int colour, System.Action<Maker> recipe, List<Renderer> added)
        {
            var root = figure.transform; var bones = Bones(figure.Animator);
            var worn = figure.GetComponent<PassengerCostume>();                // its head and arm sizes change where things go
            var built = Build("extra/" + (worn != null ? worn.Id : "") + "/" + figure.Archetype + "/" + slot + what + "/" + colour, figure.Archetype, root, bones, recipe);
            var material = CostumeMaterial(figure.PaletteA);
            var renderers = new List<Renderer>();
            foreach (var piece in built.Pieces)
            {
                var parent = bones.TryGetValue(piece.Bucket, out var bone) && bone != null ? bone : root;
                var go = new GameObject(slot + "_" + piece.Bucket); go.layer = figure.gameObject.layer;
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = piece.Mesh;
                var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
                renderers.Add(renderer);
            }
            CullWithBody(figure, renderers);
            added.AddRange(renderers);
        }

        static void Headgear(Maker m, HeadWear what, Ink cloth)
        {
            var head = m.HeadCentre; float r = m.HeadR;
            m.On("head");
            switch (what)
            {
                case HeadWear.Beanie:
                    m.Ball(head + new Vector3(0f, r * 0.74f, -0.01f), new Vector3(r * 1.12f, r * 0.62f, r * 1.12f), cloth, 10);
                    m.Hoop(head + new Vector3(0f, r * 0.58f, -0.01f), r * 1.04f, 0.022f, Quaternion.identity, cloth);
                    break;
                case HeadWear.Cap:
                    m.Hat(cloth, r * 0.98f, r * 0.45f, 0f, cloth);
                    m.Box(head + new Vector3(0f, r * 0.68f, r * 1.14f), new Vector3(r * 1.15f, 0.02f, 0.09f), cloth);
                    break;
                case HeadWear.BucketHat:
                    m.Hat(cloth, r * 0.9f, r * 0.6f, r * 1.36f, Ink.Black);
                    break;
                case HeadWear.Headphones:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 6f, b = (i + 1) * Mathf.PI / 6f, out_ = r * 1.14f;
                        m.Rod(head + new Vector3(Mathf.Cos(a) * out_, Mathf.Sin(a) * out_, 0f), head + new Vector3(Mathf.Cos(b) * out_, Mathf.Sin(b) * out_, 0f), 0.014f, 0.014f, Ink.Black, 4);
                    }
                    for (int k = -1; k <= 1; k += 2) m.Ball(head + new Vector3(k * r * 1.12f, 0f, 0f), new Vector3(0.03f, 0.055f, 0.048f), cloth);
                    break;
                case HeadWear.Headband:
                    m.Hoop(head + new Vector3(0f, r * 0.46f, 0f), r * 1.03f, 0.018f, Quaternion.identity, cloth);
                    break;
            }
        }

        static void Facial(Maker m, FaceWear what, Ink hair, Ink frame)
        {
            var head = m.HeadCentre; float r = m.HeadR;
            m.On("head");
            switch (what)
            {
                case FaceWear.Glasses: m.Specs(frame, r * 0.27f, 0f); break;
                case FaceWear.Sunglasses:
                    for (int k = -1; k <= 1; k += 2) m.Box(head + new Vector3(k * r * 0.38f, 0.005f, r * 1.05f), new Vector3(r * 0.58f, r * 0.34f, 0.016f), Ink.Black);
                    m.Box(head + new Vector3(0f, 0.02f, r * 1.05f), new Vector3(r * 0.3f, 0.012f, 0.012f), Ink.Black);
                    break;
                case FaceWear.Beard:
                    m.Ball(head + new Vector3(0f, -r * 0.66f, r * 0.68f), new Vector3(r * 0.66f, r * 0.44f, r * 0.4f), hair, 10);
                    break;
                case FaceWear.Moustache:
                    for (int k = -1; k <= 1; k += 2) m.Ball(head + new Vector3(k * r * 0.24f, -r * 0.4f, r * 0.99f), new Vector3(r * 0.3f, r * 0.12f, r * 0.13f), hair, 6);
                    break;
            }
        }

        static void Neckwear(Maker m, NeckWear what, Ink cloth)
        {
            m.On("chest");
            if (what == NeckWear.Scarf) { m.Scarf(cloth); return; }
            for (int k = -1; k <= 1; k += 2) m.Rod(new Vector3(k * 0.07f, m.Y(0.765f), m.Front * 0.55f), new Vector3(0f, m.Y(0.675f), m.Front + 0.025f), 0.008f, 0.008f, cloth, 4);
            m.Box(new Vector3(0f, m.Y(0.655f), m.Front + 0.03f), new Vector3(0.085f, 0.105f, 0.012f), Ink.White);
            m.Box(new Vector3(0f, m.Y(0.665f), m.Front + 0.038f), new Vector3(0.055f, 0.035f, 0.006f), cloth);
        }

        static void Luggage(Maker m, CarryWear what, Ink cloth)
        {
            float w = m.Width;
            if (what == CarryWear.Backpack)
            {
                m.On("chest").Box(new Vector3(0f, m.Y(0.65f), -(m.Back + 0.09f)), new Vector3(0.28f, 0.36f, 0.15f), cloth);
                m.Box(new Vector3(0f, m.Y(0.61f), -(m.Back + 0.18f)), new Vector3(0.20f, 0.14f, 0.04f), Ink.Charcoal);
                for (int k = -1; k <= 1; k += 2) m.Rod(new Vector3(k * w * 0.62f, m.Y(0.75f), m.Front * 0.5f), new Vector3(k * w * 0.66f, m.Y(0.62f), m.Front * 0.85f), 0.018f, 0.018f, cloth, 4);
            }
            else if (what == CarryWear.Satchel)
            {
                m.On("hips").Box(new Vector3(w + 0.08f, m.Y(0.51f), 0f), new Vector3(0.09f, 0.21f, 0.27f), cloth);
                m.On("chest").Rod(new Vector3(w + 0.05f, m.Y(0.57f), m.Front * 0.3f), new Vector3(-w * 0.55f, m.Y(0.765f), m.Front * 0.3f), 0.014f, 0.014f, Ink.Black, 4);
            }
            else
            {
                m.On("lHand").Box(m.Held("lHand", 0.22f), new Vector3(0.24f, 0.09f, 0.28f), cloth);
                m.Hoop(m.Held("lHand", 0.06f), 0.065f, 0.01f, Quaternion.identity, Ink.Black, 8);
            }
        }
    }
}

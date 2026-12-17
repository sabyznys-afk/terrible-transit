using System;
using System.Collections.Generic;

namespace TerribleTransit.Cosmetics
{
    /// <summary>
    /// The cosmetic set as data: 60 items (6 slots x 10) and 8 emotes. 30 items and 5 emotes are marked early access (F-097).
    /// Rarity, unlock ranks and level counts are PROVISIONAL (the design defines no lists; K-tasks and the owner decide).
    /// Achievement ids refer to Achievements.AchievementCatalog; a test checks they exist. Nothing here is for sale.
    /// </summary>
    public sealed class CosmeticCatalog
    {
        public const int SlotCount = 6, ItemsPerSlot = 10, ItemCount = 60, EmoteCount = 8, EarlyAccessItems = 30;
        /// <summary>PROVISIONAL size of the emote wheel (equipped emotes a player can pick from in play).</summary>
        public const int WheelSize = 4;

        readonly List<CosmeticItem> _items; readonly List<EmoteDefinition> _emotes;
        readonly Dictionary<string, CosmeticItem> _itemById = new Dictionary<string, CosmeticItem>(StringComparer.Ordinal);
        readonly Dictionary<string, EmoteDefinition> _emoteById = new Dictionary<string, EmoteDefinition>(StringComparer.Ordinal);

        public IReadOnlyList<CosmeticItem> Items => _items;
        public IReadOnlyList<EmoteDefinition> Emotes => _emotes;

        /// <summary>Builds a catalogue; throws on duplicate or malformed ids or an item whose id is not "slottag.name".</summary>
        public CosmeticCatalog(IEnumerable<CosmeticItem> items, IEnumerable<EmoteDefinition> emotes)
        {
            _items = new List<CosmeticItem>(items); _emotes = new List<EmoteDefinition>(emotes);
            foreach (var i in _items)
            {
                CheckId(i.Id);
                if (!i.Id.StartsWith(CosmeticKeys.SlotTag(i.Slot) + ".", StringComparison.Ordinal)) throw new ArgumentException("item id must start with its slot tag: " + i.Id);
                if (_itemById.ContainsKey(i.Id) || _emoteById.ContainsKey(i.Id)) throw new ArgumentException("duplicate id " + i.Id);
                _itemById.Add(i.Id, i);
            }
            foreach (var e in _emotes)
            {
                CheckId(e.Id);
                if (!e.Id.StartsWith("emote.", StringComparison.Ordinal)) throw new ArgumentException("emote id must start with emote.: " + e.Id);
                if (_itemById.ContainsKey(e.Id) || _emoteById.ContainsKey(e.Id)) throw new ArgumentException("duplicate id " + e.Id);
                _emoteById.Add(e.Id, e);
            }
        }

        static void CheckId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 40) throw new ArgumentException("bad id");
            foreach (char c in id) if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.')) throw new ArgumentException("bad id " + id);
        }

        public bool TryGetItem(string id, out CosmeticItem item) { if (id == null) { item = null; return false; } return _itemById.TryGetValue(id, out item); }
        public bool TryGetEmote(string id, out EmoteDefinition emote) { if (id == null) { emote = null; return false; } return _emoteById.TryGetValue(id, out emote); }

        public IEnumerable<CosmeticItem> InSlot(CosmeticSlot slot) { foreach (var i in _items) if (i.Slot == slot) yield return i; }

        static CosmeticCatalog _default;
        public static CosmeticCatalog Default => _default ?? (_default = Build());

        static UnlockRule A() => UnlockRule.Always();
        static UnlockRule R(int n) => UnlockRule.Rank(n);
        static UnlockRule L(int n) => UnlockRule.Levels(n);
        static UnlockRule H(string id) => UnlockRule.Achievement(id);

        static CosmeticCatalog Build()
        {
            const Rarity C = Rarity.Common, U = Rarity.Uncommon, Ra = Rarity.Rare, G = Rarity.Legendary;
            const CosmeticSlot Ht = CosmeticSlot.Hat, Fc = CosmeticSlot.Face, Bd = CosmeticSlot.Body, Bk = CosmeticSlot.Back, Dc = CosmeticSlot.BusDecal, Or = CosmeticSlot.BusOrnament;
            var items = new List<CosmeticItem>();
            void I(string id, CosmeticSlot s, Rarity r, UnlockRule u, bool ea) => items.Add(new CosmeticItem(id, s, r, u, ea));
            // hats
            I("hat.cap_driver", Ht, C, A(), true); I("hat.beanie", Ht, C, A(), true); I("hat.bowler", Ht, C, R(2), true); I("hat.traffic_cone", Ht, U, L(3), true);
            I("hat.straw", Ht, C, R(3), false); I("hat.top_hat", Ht, U, R(5), false); I("hat.hard_hat", Ht, U, H("first_upgrade"), true); I("hat.party", Ht, Ra, H("five_stars"), false);
            I("hat.crown", Ht, G, R(10), false); I("hat.aviator", Ht, Ra, L(10), false);
            // faces
            I("face.glasses", Fc, C, A(), true); I("face.shades", Fc, C, R(2), true); I("face.moustache", Fc, C, A(), true); I("face.monocle", Fc, U, R(4), false);
            I("face.goggles", Fc, U, L(2), true); I("face.mask", Fc, C, H("first_shift"), true); I("face.eyepatch", Fc, U, R(6), false); I("face.clown_nose", Fc, U, H("calm_under_fire"), false);
            I("face.star_shades", Fc, Ra, R(8), false); I("face.golden_moustache", Fc, G, H("shifts_200"), false);
            // bodies
            I("body.vest", Bd, C, A(), true); I("body.jacket", Bd, C, A(), true); I("body.hoodie", Bd, C, R(2), true); I("body.raincoat", Bd, C, L(2), true);
            I("body.shirt_tie", Bd, C, R(3), true); I("body.holiday_shirt", Bd, U, L(5), false); I("body.scarf", Bd, U, R(4), false); I("body.tuxedo", Bd, Ra, R(7), false);
            I("body.cape", Bd, Ra, H("survived_the_drop"), false); I("body.golden_jacket", Bd, G, H("hundred_thousand"), false);
            // backs
            I("back.satchel", Bk, C, A(), true); I("back.backpack", Bk, C, A(), true); I("back.ticket_roll", Bk, C, R(2), true); I("back.umbrella", Bk, C, L(3), true);
            I("back.thermos", Bk, U, R(3), true); I("back.lantern", Bk, U, L(4), false); I("back.paper_wings", Bk, Ra, H("nobody_left_behind"), false); I("back.cardboard_jetpack", Bk, Ra, R(6), false);
            I("back.inflatable_duck", Bk, U, H("back_on_the_bus"), false); I("back.golden_bus_model", Bk, G, L(20), false);
            // bus decals
            I("decal.racing_stripe", Dc, C, A(), true); I("decal.flames", Dc, C, R(2), true); I("decal.checker_band", Dc, C, A(), true); I("decal.star_field", Dc, U, L(3), true);
            I("decal.flowers", Dc, C, R(3), true); I("decal.painted_dents", Dc, U, H("dented_not_dead"), false); I("decal.lightning", Dc, U, R(5), false); I("decal.camouflage", Dc, U, L(6), false);
            I("decal.sunset", Dc, Ra, R(8), false); I("decal.gold_leaf", Dc, G, H("spotless_bus"), false);
            // bus ornaments
            I("ornament.roof_flag", Or, C, A(), true); I("ornament.antenna_ball", Or, C, A(), true); I("ornament.pennant", Or, C, R(2), true); I("ornament.toy_siren", Or, U, L(3), true);
            I("ornament.roof_sign", Or, C, R(3), true); I("ornament.roof_garden", Or, U, L(5), false); I("ornament.horns", Or, U, R(5), false); I("ornament.disco_ball", Or, Ra, R(7), false);
            I("ornament.rain_cloud", Or, Ra, H("events_25"), false); I("ornament.golden_trophy", Or, G, H("all_stations"), false);

            var emotes = new List<EmoteDefinition>
            {
                new EmoteDefinition("emote.wave", C, A(), true, 1.5), new EmoteDefinition("emote.point", C, A(), true, 1.0), new EmoteDefinition("emote.thumbs_up", C, A(), true, 1.2),
                new EmoteDefinition("emote.shrug", C, R(2), true, 1.4), new EmoteDefinition("emote.cheer", U, R(3), true, 2.0), new EmoteDefinition("emote.bow", U, R(4), false, 1.8),
                new EmoteDefinition("emote.honk", U, H("first_event"), false, 1.0), new EmoteDefinition("emote.dance", Ra, L(8), false, 3.0),
            };
            return new CosmeticCatalog(items, emotes);
        }
    }
}

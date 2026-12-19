using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using TerribleTransit.Achievements;
using TerribleTransit.Save;
using TerribleTransit.TestSupport;

namespace TerribleTransit.Cosmetics.Tests
{
    /// <summary>G09 (60 items + 8 emotes, equip/unequip, persist) and C07 (customisation persisted through the profile save).</summary>
    public sealed class CosmeticsTests
    {
        static CosmeticCatalog Cat => CosmeticCatalog.Default;

        static UnlockProgress Everything()
        {
            var p = new UnlockProgress { Rank = 10, LevelsCompleted = 40 };
            foreach (var a in AchievementCatalog.All) p.GrantAchievement(a.Id);
            return p;
        }

        static UnlockProgress Fresh() => new UnlockProgress { Rank = 1, LevelsCompleted = 0 };

        // ---- the set --------------------------------------------------------------------------------------

        [Test] public void Catalogue_has_60_items_and_8_emotes_and_passes_the_validator()
        {
            Assert.AreEqual(60, Cat.Items.Count); Assert.AreEqual(8, Cat.Emotes.Count);
            var problems = CosmeticValidator.Validate(Cat, id => AchievementCatalog.TryGet(id, out _));
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test] public void Ten_items_in_each_of_six_slots_and_thirty_early_access()
        {
            for (int s = 0; s < CosmeticCatalog.SlotCount; s++) Assert.AreEqual(10, Cat.InSlot((CosmeticSlot)s).Count());
            Assert.AreEqual(30, Cat.Items.Count(i => i.EarlyAccess));
        }

        [Test] public void Everyone_can_dress_from_the_start_in_every_slot_and_fill_most_of_the_wheel()
        {
            var fresh = Fresh();
            for (int s = 0; s < CosmeticCatalog.SlotCount; s++) Assert.GreaterOrEqual(Cat.InSlot((CosmeticSlot)s).Count(i => i.Unlock.IsMetBy(fresh)), 2);
            Assert.GreaterOrEqual(Cat.Emotes.Count(e => e.Unlock.IsMetBy(fresh)), 3);
        }

        [Test] public void Every_item_unlocks_with_full_progress_and_none_unlocks_by_money()
        {
            var all = Everything();
            foreach (var i in Cat.Items) Assert.IsTrue(i.Unlock.IsMetBy(all), i.Id);
            foreach (var e in Cat.Emotes) Assert.IsTrue(e.Unlock.IsMetBy(all), e.Id);
            Assert.IsFalse(Enum.GetNames(typeof(UnlockKind)).Any(n => n.IndexOf("money", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("purchase", StringComparison.OrdinalIgnoreCase) >= 0));
        }

        [Test] public void Unlock_rules_follow_progress()
        {
            var p = Fresh();
            Assert.IsFalse(UnlockRule.Rank(3).IsMetBy(p)); p.Rank = 3; Assert.IsTrue(UnlockRule.Rank(3).IsMetBy(p));
            Assert.IsFalse(UnlockRule.Levels(2).IsMetBy(p)); p.LevelsCompleted = 2; Assert.IsTrue(UnlockRule.Levels(2).IsMetBy(p));
            Assert.IsFalse(UnlockRule.Achievement("first_shift").IsMetBy(p)); p.GrantAchievement("first_shift"); Assert.IsTrue(UnlockRule.Achievement("first_shift").IsMetBy(p));
            Assert.IsTrue(UnlockRule.Always().IsMetBy(null)); Assert.IsFalse(UnlockRule.Rank(2).IsMetBy(null));
        }

        [Test] public void Catalogue_rejects_duplicate_and_malformed_ids()
        {
            var a = new CosmeticItem("hat.a", CosmeticSlot.Hat, Rarity.Common, UnlockRule.Always(), false);
            Assert.Throws<ArgumentException>(() => new CosmeticCatalog(new[] { a, a }, new EmoteDefinition[0]));
            Assert.Throws<ArgumentException>(() => new CosmeticCatalog(new[] { new CosmeticItem("Hat.A", CosmeticSlot.Hat, Rarity.Common, UnlockRule.Always(), false) }, new EmoteDefinition[0]));
            Assert.Throws<ArgumentException>(() => new CosmeticCatalog(new[] { new CosmeticItem("body.a", CosmeticSlot.Hat, Rarity.Common, UnlockRule.Always(), false) }, new EmoteDefinition[0]));
        }

        [Test] public void Localisation_keys_are_unique_lower_case_and_one_name_per_item()
        {
            var keys = CosmeticKeys.All(Cat);
            Assert.AreEqual(keys.Count, keys.Distinct().Count());
            Assert.AreEqual(60 + 8 + 6 + 4 + 4, keys.Count);
            foreach (var k in keys) Assert.AreEqual(k.ToLowerInvariant(), k);
            foreach (var i in Cat.Items) Assert.IsTrue(keys.Contains("cos." + i.Id + ".name"));
        }

        // ---- equip and unequip ----------------------------------------------------------------------------

        [Test] public void Each_of_the_60_items_equips_and_unequips()
        {
            var all = Everything();
            foreach (var item in Cat.Items)
            {
                var l = new CosmeticLoadout(Cat);
                Assert.AreEqual(EquipResult.Ok, l.Equip(item.Id, all), item.Id);
                Assert.IsTrue(l.IsWorn(item.Id)); Assert.AreSame(item, l.Worn(item.Slot));
                Assert.IsTrue(l.Unequip(item.Id), item.Id);
                Assert.IsFalse(l.IsWorn(item.Id)); Assert.IsNull(l.Worn(item.Slot));
                Assert.IsFalse(l.Unequip(item.Slot));
            }
        }

        [Test] public void Locked_and_unknown_items_are_refused_and_change_nothing()
        {
            var l = new CosmeticLoadout(Cat); var fresh = Fresh();
            Assert.AreEqual(EquipResult.Locked, l.Equip("hat.crown", fresh));
            Assert.AreEqual(EquipResult.UnknownItem, l.Equip("hat.nonexistent", fresh));
            Assert.AreEqual(EquipResult.UnknownItem, l.Equip(null, fresh));
            Assert.AreEqual(EquipResult.UnknownItem, l.Equip("emote.wave", fresh));
            Assert.AreEqual("1", l.Write());
        }

        [Test] public void Equipping_replaces_the_item_in_the_same_slot_only()
        {
            var l = new CosmeticLoadout(Cat); var all = Everything();
            l.Equip("hat.beanie", all); l.Equip("face.glasses", all); l.Equip("hat.crown", all);
            Assert.IsFalse(l.IsWorn("hat.beanie")); Assert.IsTrue(l.IsWorn("hat.crown")); Assert.IsTrue(l.IsWorn("face.glasses"));
        }

        [Test] public void Emote_wheel_equips_moves_and_clears()
        {
            var l = new CosmeticLoadout(Cat); var all = Everything();
            Assert.AreEqual(EquipResult.Ok, l.SetEmote(0, "emote.wave", all));
            Assert.AreEqual(EquipResult.Ok, l.SetEmote(2, "emote.wave", all)); // moves
            Assert.IsNull(l.WheelEmote(0)); Assert.AreEqual("emote.wave", l.WheelEmote(2).Id);
            Assert.AreEqual(EquipResult.BadWheelSlot, l.SetEmote(4, "emote.bow", all)); Assert.AreEqual(EquipResult.BadWheelSlot, l.SetEmote(-1, "emote.bow", all));
            Assert.AreEqual(EquipResult.Locked, l.SetEmote(1, "emote.dance", Fresh()));
            Assert.AreEqual(EquipResult.UnknownItem, l.SetEmote(1, "hat.crown", all));
            Assert.IsTrue(l.ClearEmote(2)); Assert.IsFalse(l.ClearEmote(2)); Assert.IsFalse(l.ClearEmote(9));
        }

        [Test] public void Revalidate_removes_what_progress_no_longer_unlocks_and_keeps_unknown_ids()
        {
            var all = Everything();
            var l = CosmeticLoadout.Parse(Cat, "1;body=body.future_coat;face=face.star_shades;wheel=emote.dance,emote.wave,,", out _);
            Assert.AreEqual(EquipResult.Ok, l.Equip("hat.crown", all)); l.Equip("face.star_shades", all);
            int removed = l.Revalidate(Fresh());
            Assert.AreEqual(3, removed); // crown, star shades, dance
            Assert.IsNull(l.Worn(CosmeticSlot.Hat)); Assert.AreEqual("body.future_coat", l.Raw(CosmeticSlot.Body)); Assert.AreEqual("emote.wave", l.WheelEmote(1).Id);
        }

        // ---- persistence: text ----------------------------------------------------------------------------

        [Test] public void Write_and_parse_round_trip_for_every_item_and_emote()
        {
            var all = Everything();
            foreach (var item in Cat.Items)
            {
                var l = new CosmeticLoadout(Cat); l.Equip(item.Id, all);
                var back = CosmeticLoadout.Parse(Cat, l.Write(), out var st);
                Assert.AreEqual(LoadoutParseStatus.Ok, st); Assert.IsTrue(l.SameAs(back), item.Id); Assert.AreEqual(l.Write(), back.Write());
            }
            for (int w = 0; w < 4; w++)
                foreach (var e in Cat.Emotes)
                {
                    var l = new CosmeticLoadout(Cat); l.SetEmote(w, e.Id, all);
                    Assert.IsTrue(l.SameAs(CosmeticLoadout.Parse(Cat, l.Write(), out _)), e.Id);
                }
        }

        [Test] public void Write_is_stable_single_line_and_exact_for_a_known_loadout()
        {
            var l = new CosmeticLoadout(Cat); var all = Everything();
            l.Equip("ornament.golden_trophy", all); l.Equip("hat.crown", all); l.SetEmote(2, "emote.bow", all); l.SetEmote(0, "emote.wave", all);
            Assert.AreEqual("1;hat=hat.crown;ornament=ornament.golden_trophy;wheel=emote.wave,,emote.bow,", l.Write());
            Assert.AreEqual("1", new CosmeticLoadout(Cat).Write());
        }

        [Test] public void Unknown_ids_survive_a_round_trip_but_are_not_worn()
        {
            const string text = "1;hat=hat.from_the_future;back=body.vest;wheel=emote.wave,emote.unknown_dance,,;mystery=abc;face=face.glasses";
            var l = CosmeticLoadout.Parse(Cat, text, out var st);
            Assert.AreEqual(LoadoutParseStatus.Ok, st); Assert.AreEqual(0, l.DroppedOnParse);
            Assert.IsNull(l.Worn(CosmeticSlot.Hat)); Assert.AreEqual("hat.from_the_future", l.Raw(CosmeticSlot.Hat));
            Assert.IsNull(l.Worn(CosmeticSlot.Back)); // a known item in the wrong slot is not worn either
            Assert.IsNotNull(l.Worn(CosmeticSlot.Face)); Assert.IsNotNull(l.WheelEmote(0)); Assert.IsNull(l.WheelEmote(1)); Assert.AreEqual("emote.unknown_dance", l.RawEmote(1));
            Assert.AreEqual(1, l.ExtraTokenCount);
            var again = CosmeticLoadout.Parse(Cat, l.Write(), out _);
            Assert.IsTrue(l.SameAs(again));
            StringAssert.Contains("hat=hat.from_the_future", l.Write()); StringAssert.Contains("mystery=abc", l.Write());
            // wearing something real in the slot replaces the unknown id
            l.Equip("hat.beanie", Fresh()); StringAssert.DoesNotContain("from_the_future", l.Write());
        }

        [Test] public void Bad_input_never_throws_and_gives_a_usable_loadout()
        {
            var inputs = new[] { null, "", "x", "0", "-1", "1;;;", "1;=", "1;hat=", "1;=hat.x", "1;hat=HAT.X", "1;hat=a b", "1;wheel=a,b", "99;hat=hat.crown", "1;hat=hat.beanie;hat=hat.bowler", "1;wheel=emote.wave,emote.wave,,", new string('1', 5000), "1;hat=hat.beanie\nface=face.glasses", "\u00e9", "1;hat=hat.cr\0own" };
            foreach (var s in inputs)
            {
                var l = CosmeticLoadout.Parse(Cat, s, out var st);
                Assert.IsNotNull(l); Assert.That(l.Write(), Does.StartWith("1"));
                var re = CosmeticLoadout.Parse(Cat, l.Write(), out var st2);
                Assert.AreEqual(LoadoutParseStatus.Ok, st2); Assert.IsTrue(l.SameAs(re), "round trip of " + s);
            }
            Assert.AreEqual(LoadoutParseStatus.Empty, ParseStatus(null)); Assert.AreEqual(LoadoutParseStatus.Malformed, ParseStatus("x")); Assert.AreEqual(LoadoutParseStatus.FutureVersion, ParseStatus("2;hat=hat.crown"));
            var dup = CosmeticLoadout.Parse(Cat, "1;hat=hat.beanie;hat=hat.bowler", out _);
            Assert.AreEqual("hat.beanie", dup.Raw(CosmeticSlot.Hat)); Assert.AreEqual(1, dup.DroppedOnParse);
            var dupEmote = CosmeticLoadout.Parse(Cat, "1;wheel=emote.wave,emote.wave,,", out _);
            Assert.IsNotNull(dupEmote.WheelEmote(0)); Assert.IsNull(dupEmote.WheelEmote(1));
        }

        static LoadoutParseStatus ParseStatus(string s) { CosmeticLoadout.Parse(Cat, s, out var st); return st; }

        [Test] public void Future_version_keeps_what_it_understands()
        {
            var l = CosmeticLoadout.Parse(Cat, "2;hat=hat.crown;newslot=thing", out var st);
            Assert.AreEqual(LoadoutParseStatus.FutureVersion, st); Assert.AreEqual("hat.crown", l.Raw(CosmeticSlot.Hat)); Assert.AreEqual(1, l.ExtraTokenCount);
        }

        [Test] public void Parse_bounds_the_number_of_kept_unknown_tokens()
        {
            var sb = new StringBuilder("1");
            for (int i = 0; i < 60; i++) sb.Append(";k").Append(i).Append("=v");
            var l = CosmeticLoadout.Parse(Cat, sb.ToString(), out _);
            Assert.AreEqual(CosmeticLoadout.MaxExtraTokens, l.ExtraTokenCount); Assert.AreEqual(60 - CosmeticLoadout.MaxExtraTokens, l.DroppedOnParse);
        }

        // ---- persistence: through the profile save (C07 verify "Save test") --------------------------------
        static string SaveFixtureDir([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
            System.IO.Path.Combine(System.IO.Path.GetDirectoryName(here), "..", "..", "..", "Save", "Tests", "EditMode", "Fixtures");

        [Test] public void Golden_Company_Save_Takes_A_Loadout_Without_Losing_Its_Other_Fields()
        {
            using (var dir = TempDirFixture.Create("cosmetics_golden"))
            {
                var store = new CompanySaveStore(dir.Path);
                System.IO.File.WriteAllBytes(store.PrimaryPath, new GoldenFile(SaveFixtureDir()).Bytes("company_v1_unknown_fields.ttsave"));
                Assert.AreEqual(CompanySaveStore.LoadStatus.Loaded, store.Load(out var doc));
                string company = doc.Get("company"), skin = doc.Get("future.depot_skin"), counter = doc.Get("future_counter");
                Assert.IsNotNull(company); Assert.IsNotNull(skin); Assert.IsNotNull(counter);
                Assert.IsNull(doc.Get(CosmeticLoadout.SaveKey), "the old fixture has no loadout yet");

                var empty = CosmeticLoadout.Parse(Cat, doc.Get(CosmeticLoadout.SaveKey), out var before);
                Assert.AreEqual(LoadoutParseStatus.Empty, before);
                var mine = CosmeticLoadout.Parse(Cat, "1;future_slot=new_thing", out _);
                doc.Set(CosmeticLoadout.SaveKey, mine.Write());
                Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, store.Save(doc));

                Assert.AreEqual(CompanySaveStore.LoadStatus.Loaded, new CompanySaveStore(dir.Path).Load(out var again));
                Assert.AreEqual(company, again.Get("company"));
                Assert.AreEqual(skin, again.Get("future.depot_skin"));
                Assert.AreEqual(counter, again.Get("future_counter"));
                Assert.IsTrue(mine.SameAs(CosmeticLoadout.Parse(Cat, again.Get(CosmeticLoadout.SaveKey), out _)));
                Assert.IsFalse(mine.SameAs(empty));
            }
        }


        [Test] public void Loadout_survives_the_save_document_bytes()
        {
            var all = Everything(); var l = new CosmeticLoadout(Cat);
            foreach (var s in new[] { "hat.crown", "face.glasses", "body.tuxedo", "back.satchel", "decal.sunset", "ornament.disco_ball" }) l.Equip(s, all);
            l.SetEmote(1, "emote.dance", all); l.SetEmote(3, "emote.honk", all);
            var doc = new SaveDocument(SaveFormat.CurrentVersion); doc.Set("other", "1"); doc.Set(CosmeticLoadout.SaveKey, l.Write());
            var bytes = SaveFormat.Serialize(doc);
            Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(bytes, out var read));
            var back = CosmeticLoadout.Parse(Cat, read.Get(CosmeticLoadout.SaveKey), out var st);
            Assert.AreEqual(LoadoutParseStatus.Ok, st); Assert.IsTrue(l.SameAs(back));
            Assert.IsTrue(SaveFormat.IsValidKey(CosmeticLoadout.SaveKey));
        }

        [Test] public void Loadout_survives_the_company_save_store_and_a_missing_field_gives_an_empty_loadout()
        {
            using (var dir = TempDirFixture.Create("cosmetics"))
            {
                var store = new CompanySaveStore(dir.Path); var all = Everything();
                var l = new CosmeticLoadout(Cat); l.Equip("hat.party", all); l.Equip("decal.gold_leaf", all); l.SetEmote(0, "emote.cheer", all);
                var doc = new SaveDocument(SaveFormat.CurrentVersion); doc.Set(CosmeticLoadout.SaveKey, l.Write());
                Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, store.Save(doc));
                var fresh = new CompanySaveStore(dir.Path);
                Assert.AreEqual(CompanySaveStore.LoadStatus.Loaded, fresh.Load(out var loaded));
                Assert.IsTrue(l.SameAs(CosmeticLoadout.Parse(Cat, loaded.Get(CosmeticLoadout.SaveKey), out _)));
                var none = CosmeticLoadout.Parse(Cat, new SaveDocument(1).Get(CosmeticLoadout.SaveKey), out var st);
                Assert.AreEqual(LoadoutParseStatus.Empty, st); Assert.AreEqual("1", none.Write());
            }
        }

        // ---- 1000 random operations -----------------------------------------------------------------------

        static bool Unlocked(UnlockRule r, int rank, int levels, HashSet<string> ach)
        {
            switch (r.Kind)
            {
                case UnlockKind.Always: return true;
                case UnlockKind.Rank: return rank >= r.Amount;
                case UnlockKind.LevelsCompleted: return levels >= r.Amount;
                default: return ach.Contains(r.AchievementId);
            }
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void Equip_unequip_persist_over_1000_random_operations(int seed)
        {
            var rng = SeededRng.Create(seed);
            var items = Cat.Items.ToArray(); var emotes = Cat.Emotes.ToArray(); var achIds = AchievementCatalog.All.Select(a => a.Id).ToArray();
            int rank = 1, levels = 0; var ach = new HashSet<string>(); var progress = Fresh();
            var slots = new string[6]; var wheel = new string[4];       // oracle
            var live = new CosmeticLoadout(Cat);
            int persists = 0, equips = 0, refusals = 0;

            for (int step = 0; step < 1000; step++)
            {
                switch (rng.Next(10))
                {
                    case 0: case 1: case 2: // equip a real item
                        {
                            var it = items[rng.Next(items.Length)]; bool ok = Unlocked(it.Unlock, rank, levels, ach);
                            var r = live.Equip(it.Id, progress);
                            Assert.AreEqual(ok ? EquipResult.Ok : EquipResult.Locked, r, it.Id + " step " + step);
                            if (ok) { slots[(int)it.Slot] = it.Id; equips++; } else refusals++;
                            break;
                        }
                    case 3: // equip garbage
                        Assert.AreEqual(EquipResult.UnknownItem, live.Equip("zzz." + rng.Next(100), progress)); break;
                    case 4: { int s = rng.Next(6); bool had = slots[s] != null; Assert.AreEqual(had, live.Unequip((CosmeticSlot)s)); slots[s] = null; break; }
                    case 5: { var it = items[rng.Next(items.Length)]; bool had = slots[(int)it.Slot] == it.Id; Assert.AreEqual(had, live.Unequip(it.Id)); if (had) slots[(int)it.Slot] = null; break; }
                    case 6: // emote
                        {
                            int w = rng.Next(5) - 0; var e = emotes[rng.Next(emotes.Length)];
                            var r = live.SetEmote(w, e.Id, progress);
                            if (w >= 4) { Assert.AreEqual(EquipResult.BadWheelSlot, r); break; }
                            if (Unlocked(e.Unlock, rank, levels, ach)) { Assert.AreEqual(EquipResult.Ok, r); for (int i = 0; i < 4; i++) if (wheel[i] == e.Id) wheel[i] = null; wheel[w] = e.Id; }
                            else Assert.AreEqual(EquipResult.Locked, r);
                            break;
                        }
                    case 7: { int w = rng.Next(4); Assert.AreEqual(wheel[w] != null, live.ClearEmote(w)); wheel[w] = null; break; }
                    case 8: // progress changes, sometimes shrinks, then revalidate
                        {
                            if (rng.Next(3) == 0) { rank = 1 + rng.Next(10); levels = rng.Next(25); ach.Clear(); }
                            else { rank = Math.Min(10, rank + rng.Next(3)); levels += rng.Next(3); ach.Add(achIds[rng.Next(achIds.Length)]); }
                            progress = new UnlockProgress { Rank = rank, LevelsCompleted = levels }; foreach (var a in ach) progress.GrantAchievement(a);
                            int expected = 0;
                            for (int s = 0; s < 6; s++) if (slots[s] != null && Cat.TryGetItem(slots[s], out var it) && !Unlocked(it.Unlock, rank, levels, ach)) { slots[s] = null; expected++; }
                            for (int i = 0; i < 4; i++) if (wheel[i] != null && Cat.TryGetEmote(wheel[i], out var e) && !Unlocked(e.Unlock, rank, levels, ach)) { wheel[i] = null; expected++; }
                            Assert.AreEqual(expected, live.Revalidate(progress), "revalidate step " + step);
                            break;
                        }
                    default: // persist: through text, or through the save bytes; the reloaded loadout replaces the live one
                        {
                            string text = live.Write();
                            if (rng.Next(2) == 0)
                            {
                                var doc = new SaveDocument(1); doc.Set(CosmeticLoadout.SaveKey, text);
                                Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(SaveFormat.Serialize(doc), out var d2));
                                text = d2.Get(CosmeticLoadout.SaveKey);
                            }
                            var back = CosmeticLoadout.Parse(Cat, text, out var st);
                            Assert.AreEqual(LoadoutParseStatus.Ok, st); Assert.AreEqual(0, back.DroppedOnParse);
                            Assert.IsTrue(live.SameAs(back), "persist step " + step); Assert.AreEqual(live.Write(), back.Write());
                            live = back; persists++; break;
                        }
                }
                for (int s = 0; s < 6; s++) Assert.AreEqual(slots[s], live.Raw((CosmeticSlot)s), "slot " + s + " step " + step);
                for (int i = 0; i < 4; i++) Assert.AreEqual(wheel[i], live.RawEmote(i), "wheel " + i + " step " + step);
                for (int s = 0; s < 6; s++) { var w = live.Worn((CosmeticSlot)s); Assert.AreEqual(slots[s], w == null ? null : w.Id); }
            }
            Assert.Greater(persists, 50); Assert.Greater(equips, 100); Assert.Greater(refusals, 20);
        }

        // ---- procedural models (candidates, awaiting owner approval) --------------------------------------

        [Test] public void Every_item_has_a_valid_deterministic_distinct_low_poly_model()
        {
            var hashes = new HashSet<string>();
            foreach (var item in Cat.Items)
            {
                var m = CosmeticModels.Build(item.Id);
                Assert.Greater(m.TriangleCount, 12, item.Id); Assert.LessOrEqual(m.TriangleCount, CosmeticModels.TriangleBudget, item.Id);
                Assert.AreEqual(m.VertexCount * 3, m.Positions.Count); Assert.AreEqual(0, m.Triangles.Count % 3);
                foreach (int t in m.Triangles) Assert.That(t, Is.InRange(0, m.VertexCount - 1), item.Id);
                foreach (float f in m.Positions) Assert.IsFalse(float.IsNaN(f) || float.IsInfinity(f), item.Id);
                Assert.AreEqual(m.ToObj(item.Id), CosmeticModels.Build(item.Id).ToObj(item.Id), item.Id + " is not deterministic");
                Assert.IsTrue(hashes.Add(m.ToObj("x")), item.Id + " has the same model as another item");
                Assert.That(SignedVolume(m), Is.GreaterThan(0.0), item.Id + " has inside-out faces");
            }
            Assert.Throws<ArgumentException>(() => CosmeticModels.Build("hat.nope"));
        }

        static double SignedVolume(LowPolyMesh m)
        {
            double v = 0;
            for (int i = 0; i < m.Triangles.Count; i += 3)
            {
                int a = m.Triangles[i] * 3, b = m.Triangles[i + 1] * 3, c = m.Triangles[i + 2] * 3; var p = m.Positions;
                v += (p[a] * (p[b + 1] * p[c + 2] - p[b + 2] * p[c + 1]) - p[a + 1] * (p[b] * p[c + 2] - p[b + 2] * p[c]) + p[a + 2] * (p[b] * p[c + 1] - p[b + 1] * p[c])) / 6.0;
            }
            return v;
        }

        [Test] public void Primitives_are_closed_and_outward_facing()
        {
            foreach (var m in new[] { new MeshBuilder().Box(0, 0, 0, 1, 2, 3, 0).Mesh, new MeshBuilder().Cyl(0, 0, 0, 1, 1, 2, 8, 0).Mesh, new MeshBuilder().Cyl(0, 0, 0, 1, 0, 2, 8, 0, 'x').Mesh,
                                      new MeshBuilder().Ball(0, 0, 0, 1, 1, 1, 8, 4, 0).Mesh, new MeshBuilder().Ring(0, 0, 0, 1, 0.2f, 8, 4, 0).Mesh })
            {
                Assert.Greater(SignedVolume(m), 0.0);
                var edges = new Dictionary<(int, int), int>();
                // vertices are duplicated per face in Box, so closure is checked on position-welded edges
                var key = new Func<int, int>(i => 0);
                var weld = new Dictionary<(long, long, long), int>(); var id = new int[m.VertexCount];
                for (int i = 0; i < m.VertexCount; i++)
                {
                    var k = ((long)Math.Round(m.Positions[i * 3] * 1000), (long)Math.Round(m.Positions[i * 3 + 1] * 1000), (long)Math.Round(m.Positions[i * 3 + 2] * 1000));
                    if (!weld.TryGetValue(k, out id[i])) { id[i] = weld.Count; weld[k] = id[i]; }
                }
                for (int t = 0; t < m.Triangles.Count; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = id[m.Triangles[t + e]], b = id[m.Triangles[t + (e + 1) % 3]];
                        edges[(a, b)] = edges.TryGetValue((a, b), out int n) ? n + 1 : 1;
                    }
                foreach (var kv in edges) Assert.AreEqual(1, kv.Value, "edge used twice in the same direction");
                foreach (var kv in edges) Assert.IsTrue(edges.ContainsKey((kv.Key.Item2, kv.Key.Item1)), "open edge");
            }
        }

        [Test] public void Obj_export_is_marked_as_a_candidate_and_well_formed()
        {
            var obj = CosmeticModels.Build("hat.crown").ToObj("hat.crown");
            StringAssert.StartsWith("# procedural candidate, awaiting owner approval", obj);
            Assert.IsFalse(obj.Contains("\r"));
            Assert.AreEqual(CosmeticModels.Build("hat.crown").VertexCount, obj.Split('\n').Count(l => l.StartsWith("v ")));
        }
    }
}

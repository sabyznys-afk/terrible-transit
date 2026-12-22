using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Save;

namespace TerribleTransit.Tutorial.Tests
{
    public class TutorialTests
    {
        // ---- scripted bot: plays every step in simulated time ----

        // PROVISIONAL action times of a competent bot, seconds. A human is slower, so the total is a LOWER bound only.
        static double ActionSeconds(TutorialStep s)
        {
            switch (s.Trigger)
            {
                case TutorialEvent.Acknowledged: return 0.5;
                case TutorialEvent.Moved: return 1.0;
                case TutorialEvent.StationEntered: return 6.0;   // walk to the seat and enter
                case TutorialEvent.Drove: return 15.0;            // 150 m at 10 m/s
                case TutorialEvent.StoppedAtStop: return 8.0;
                default: return 4.0;                              // one station action
            }
        }

        static double RunBot(TutorialFlow flow, double dt = 0.1)
        {
            double t = 0;
            Assert.IsTrue(flow.Start());
            int guard = 0;
            while (flow.State == TutorialState.Active)
            {
                Assert.Less(guard++, 100000, "bot is stuck");
                var step = flow.Current;
                double acted = 0, need = ActionSeconds(step);
                while (acted < need - 1e-9) { flow.Tick(dt); acted += dt; t += dt; }
                var st = step.Station;
                bool counted = flow.Notify(step.Trigger, st, step.Target);
                Assert.IsTrue(counted, "bot's event was not accepted for step " + step.Id);
                // the step may still wait for its dwell time
                while (flow.Current == step) { flow.Tick(dt); t += dt; Assert.Less(guard++, 100000, "dwell never ended on " + step.Id); }
            }
            return t;
        }

        [Test]
        public void Bot_completes_every_step_at_one_player_in_simulated_time_under_ten_minutes()
        {
            var flow = new TutorialFlow(TutorialSteps.All);
            double t = RunBot(flow);
            Assert.AreEqual(TutorialState.Completed, flow.State);
            Assert.AreEqual(TutorialSteps.All.Count, flow.StepIndex);
            // lower bound: a machine that never hesitates needs at least the forced dwell, and still far less than 10 minutes
            Assert.GreaterOrEqual(t, TutorialSteps.TotalDwellSeconds(TutorialSteps.All));
            Assert.Less(t, 600.0, "lower bound of the 1 player tutorial is " + t + " s");
            TestContext.WriteLine("bot lower bound, 1 player, all stations: " + t.ToString("F1") + " s");
        }

        [Test]
        public void Design_budget_for_a_first_time_player_is_inside_ten_minutes_even_alone()
        {
            Assert.LessOrEqual(TutorialSteps.TotalExpectedSeconds(TutorialSteps.All), 600.0);
            // a group of four needs far less: shared steps plus one station each, in parallel
            double worst = 0;
            foreach (var group in Groups4())
            {
                var plan = TutorialSteps.ForStations(group);
                worst = Math.Max(worst, TutorialSteps.TotalExpectedSeconds(plan));
            }
            Assert.LessOrEqual(worst, 300.0);
        }

        static IEnumerable<StationId[]> Groups4()
        {
            yield return new[] { StationId.Driver };
            yield return new[] { StationId.Navigator };
            yield return new[] { StationId.Conductor, StationId.DoorOperator };
            yield return new[] { StationId.Mechanic, StationId.RoofOperator };
        }

        [Test]
        public void Four_players_each_with_own_station_finish_in_parallel_faster_than_one_player_alone()
        {
            double alone = RunBot(new TutorialFlow(TutorialSteps.All));
            double slowest = 0;
            foreach (var g in Groups4())
            {
                double t = RunBot(new TutorialFlow(TutorialSteps.ForStations(g)));
                slowest = Math.Max(slowest, t);
            }
            Assert.Less(slowest, alone);
            Assert.Less(slowest, 600.0);
        }

        // ---- state machine ----

        [Test]
        public void Steps_cover_every_station_and_driving_and_ids_are_unique()
        {
            var seen = new HashSet<string>();
            var stations = new HashSet<StationId>();
            foreach (var s in TutorialSteps.All)
            {
                Assert.IsTrue(seen.Add(s.Id), "duplicate id " + s.Id);
                if (s.Station.HasValue) stations.Add(s.Station.Value);
            }
            Assert.AreEqual(Enum.GetValues(typeof(StationId)).Length, stations.Count);
            Assert.IsTrue(seen.Contains("drive") && seen.Contains("stop"));
        }

        [Test]
        public void Step_needs_both_trigger_and_dwell_and_ignores_events_for_other_steps()
        {
            var flow = new TutorialFlow(TutorialSteps.All);
            flow.Start();
            Assert.AreEqual("tutorial.step.welcome", flow.CurrentPromptKey);
            Assert.IsFalse(flow.Notify(TutorialEvent.Drove, null, 500), "a later step's event must not count");
            Assert.IsTrue(flow.Notify(TutorialEvent.Acknowledged));
            Assert.AreEqual("welcome", flow.Current.Id, "dwell not over yet");
            flow.Tick(1.0);
            Assert.AreEqual("welcome", flow.Current.Id);
            flow.Tick(2.5);
            Assert.AreEqual("walk", flow.Current.Id);
            flow.Tick(10);
            Assert.AreEqual("walk", flow.Current.Id, "time alone never completes a step");
        }

        [Test]
        public void Station_entered_must_match_the_station_and_partial_progress_counts()
        {
            var flow = new TutorialFlow(TutorialSteps.Plan(null, false));
            flow.Start();
            Advance(flow, "driver_seat");
            Assert.IsFalse(flow.Notify(TutorialEvent.StationEntered, StationId.Navigator));
            Assert.IsTrue(flow.Notify(TutorialEvent.StationEntered, StationId.Driver));
            flow.Tick(5);
            Assert.AreEqual("drive", flow.Current.Id);
            flow.Notify(TutorialEvent.Drove, null, 60);
            flow.Tick(5);
            Assert.AreEqual("drive", flow.Current.Id);
            Assert.AreEqual(0.4, flow.StepProgress, 1e-9);
            flow.Notify(TutorialEvent.Drove, null, 90);
            flow.Tick(0.1);
            Assert.AreEqual("stop", flow.Current.Id);
        }

        static void Advance(TutorialFlow flow, string untilId)
        {
            int guard = 0;
            while (flow.Current != null && flow.Current.Id != untilId)
            {
                Assert.Less(guard++, 100);
                var s = flow.Current;
                flow.Notify(s.Trigger, s.Station, s.Target);
                flow.Tick(s.DwellSeconds + 0.01);
            }
        }

        [Test]
        public void Skip_is_possible_before_and_during_and_not_after_completion()
        {
            var a = new TutorialFlow(TutorialSteps.All);
            Assert.IsTrue(a.ShouldOffer);
            Assert.IsTrue(a.Skip());
            Assert.AreEqual(TutorialState.Skipped, a.State);
            Assert.IsFalse(a.ShouldOffer);
            Assert.IsFalse(a.Skip());
            Assert.IsFalse(a.Start(), "a skipped tutorial does not restart by itself");

            var b = new TutorialFlow(TutorialSteps.All);
            b.Start(); Advance(b, "drive");
            Assert.IsTrue(b.Skip());
            Assert.IsNull(b.Current);
            Assert.IsFalse(b.Notify(TutorialEvent.Drove, null, 150));

            var c = new TutorialFlow(TutorialSteps.All);
            RunBot(c);
            Assert.IsFalse(c.Skip());
            Assert.AreEqual(TutorialState.Completed, c.State);
        }

        [Test]
        public void Replay_restarts_from_the_first_step_from_every_state()
        {
            foreach (var setup in new Action<TutorialFlow>[] { f => { }, f => f.Skip(), f => RunBot(f), f => { f.Start(); Advance(f, "nav_route"); } })
            {
                var flow = new TutorialFlow(TutorialSteps.All);
                setup(flow);
                int before = flow.ReplayCount;
                flow.Replay();
                Assert.AreEqual(TutorialState.Active, flow.State);
                Assert.AreEqual("welcome", flow.Current.Id);
                Assert.AreEqual(before + 1, flow.ReplayCount);
                Assert.AreEqual(0.0, flow.ActiveSeconds);
            }
        }

        [Test]
        public void Changed_event_fires_on_start_advance_skip()
        {
            var flow = new TutorialFlow(TutorialSteps.All);
            int n = 0; flow.Changed += _ => n++;
            flow.Start(); Assert.AreEqual(1, n);
            flow.Notify(TutorialEvent.Acknowledged); flow.Tick(5);
            Assert.GreaterOrEqual(n, 2);
            int before = n; flow.Skip(); Assert.AreEqual(before + 1, n);
        }

        // ---- persistence ----

        [Test]
        public void Progress_roundtrips_through_a_single_line_string_for_every_state_and_step()
        {
            foreach (var s in TutorialSteps.All)
            {
                var f = new TutorialFlow(TutorialSteps.All);
                f.Start(); Advance(f, s.Id);
                string text = f.Serialize();
                Assert.IsFalse(text.Contains("\n"));
                var g = new TutorialFlow(TutorialSteps.All);
                Assert.IsTrue(g.Restore(text));
                Assert.AreEqual(TutorialState.Active, g.State);
                Assert.AreEqual(s.Id, g.Current.Id);
            }
            var done = new TutorialFlow(TutorialSteps.All); RunBot(done); done.Replay(); done.Skip();
            var r = new TutorialFlow(TutorialSteps.All);
            Assert.IsTrue(r.Restore(done.Serialize()));
            Assert.AreEqual(TutorialState.Skipped, r.State);
            Assert.AreEqual(1, r.ReplayCount);
            var fin = new TutorialFlow(TutorialSteps.All); RunBot(fin);
            var r2 = new TutorialFlow(TutorialSteps.All);
            Assert.IsTrue(r2.Restore(fin.Serialize()));
            Assert.AreEqual(TutorialState.Completed, r2.State);
        }

        [Test]
        public void Restore_handles_missing_damaged_and_unknown_data()
        {
            var f = new TutorialFlow(TutorialSteps.All);
            f.Start();
            Assert.IsTrue(f.Restore(null));
            Assert.AreEqual(TutorialState.NotStarted, f.State);
            f.Start();
            foreach (var bad in new[] { "garbage", "v2;Active;walk;0", "v1;Bogus;walk;0", "v1;Active;walk;-1", "v1;Active;walk", "v1;7;walk;0" })
            {
                Assert.IsFalse(f.Restore(bad), bad);
                Assert.AreEqual(TutorialState.Active, f.State, "a damaged field must change nothing: " + bad);
            }
            Assert.IsTrue(f.Restore("v1;Active;removed_step;2"));
            Assert.AreEqual("welcome", f.Current.Id);
            Assert.AreEqual(2, f.ReplayCount);
        }

        [Test]
        public void Progress_survives_a_save_file_roundtrip_and_unknown_fields_are_kept()
        {
            var doc = new SaveDocument(SaveFormat.CurrentVersion);
            doc.Set("other.field", "keep");
            var f = new TutorialFlow(TutorialSteps.All);
            f.Start(); Advance(f, "cond_fare");
            TutorialSave.Store(doc, f);
            var bytes = SaveFormat.Serialize(doc);
            Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(bytes, out var back));
            var g = new TutorialFlow(TutorialSteps.All);
            Assert.IsTrue(TutorialSave.Load(back, g));
            Assert.AreEqual("cond_fare", g.Current.Id);
            Assert.AreEqual("keep", back.Get("other.field"));
            Assert.IsTrue(TutorialSave.Load(new SaveDocument(SaveFormat.CurrentVersion), g), "a save without the field means not started");
            Assert.AreEqual(TutorialState.NotStarted, g.State);
        }

        // ---- text: keys, parity, no hard-coded text ----

        static string FindUpwards(string relative)
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppDomain.CurrentDomain.BaseDirectory, TestContext.CurrentContext.TestDirectory })
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                {
                    var path = Path.Combine(dir.FullName, relative);
                    if (File.Exists(path)) return path;
                }
            throw new FileNotFoundException(relative);
        }

        static Dictionary<string, string> Load(string lang)
        {
            var d = new Dictionary<string, string>();
            foreach (var line in File.ReadAllLines(FindUpwards(Path.Combine("Game", "Assets", "Scripts", "Tutorial", "Strings", "tutorial." + lang + ".txt"))))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf(" = ", StringComparison.Ordinal);
                Assert.Greater(eq, 0, line);
                Assert.IsTrue(d.TryAdd(line.Substring(0, eq), line.Substring(eq + 3)), "duplicate key " + line);
            }
            return d;
        }

        static string Placeholders(string s)
        {
            var m = Regex.Matches(s, @"\{\d+\}"); var l = new List<string>();
            foreach (Match x in m) l.Add(x.Value);
            l.Sort(StringComparer.Ordinal);
            return string.Join(",", l);
        }

        // ---- first run: auto start, skip, manual gear step, prompts that name keys ----

        [Test]
        public void Auto_start_policy_is_true_only_on_day_one_when_not_started()
        {
            Assert.IsTrue(TutorialPolicy.ShouldAutoStart(TutorialState.NotStarted, 0, 1));
            Assert.IsTrue(TutorialPolicy.ShouldAutoStart(TutorialState.NotStarted, 0, 0), "a game without levels");
            foreach (var st in new[] { TutorialState.Active, TutorialState.Completed, TutorialState.Skipped })
                Assert.IsFalse(TutorialPolicy.ShouldAutoStart(st, 0, 1), st.ToString());
            Assert.IsFalse(TutorialPolicy.ShouldAutoStart(TutorialState.NotStarted, 1, 1), "a shift was finished already");
            Assert.IsFalse(TutorialPolicy.ShouldAutoStart(TutorialState.NotStarted, 0, 2), "not day 1");
        }

        [Test]
        public void Skip_before_start_roundtrips_and_blocks_auto_start()
        {
            var a = new TutorialFlow(TutorialSteps.All);
            Assert.IsTrue(a.Skip());
            var b = new TutorialFlow(TutorialSteps.All);
            Assert.IsTrue(b.Restore(a.Serialize()));
            Assert.AreEqual(TutorialState.Skipped, b.State);
            Assert.IsFalse(TutorialPolicy.ShouldAutoStart(b.State, 0, 1));
        }

        [Test]
        public void Replay_after_skip_and_after_completion_counts_and_restarts()
        {
            var a = new TutorialFlow(TutorialSteps.All); a.Skip(); a.Replay();
            Assert.AreEqual(TutorialState.Active, a.State); Assert.AreEqual(1, a.ReplayCount);
            var b = new TutorialFlow(TutorialSteps.All); RunBot(b); b.Replay();
            Assert.AreEqual(TutorialState.Active, b.State); Assert.AreEqual("welcome", b.Current.Id); Assert.AreEqual(1, b.ReplayCount);
            b.Skip(); b.Replay(); Assert.AreEqual(2, b.ReplayCount);
        }

        [Test]
        public void Manual_gear_step_is_only_in_the_manual_plan_and_both_plans_finish_under_ten_minutes()
        {
            var auto = TutorialSteps.Plan(null, false); var manual = TutorialSteps.Plan(null, true);
            Assert.AreEqual(TutorialSteps.All.Count - 1, auto.Count);
            Assert.AreEqual(TutorialSteps.All.Count, manual.Count);
            foreach (var s in auto) Assert.IsFalse(s.RequiresManual, s.Id);
            int gearSteps = 0; foreach (var s in manual) if (s.RequiresManual) { gearSteps++; Assert.AreEqual("drive_gears", s.Id); Assert.AreEqual(StationId.Driver, s.Station); }
            Assert.AreEqual(1, gearSteps);
            Assert.Less(RunBot(new TutorialFlow(auto)), 600.0);
            Assert.Less(RunBot(new TutorialFlow(manual)), 600.0);
            Assert.LessOrEqual(TutorialSteps.TotalExpectedSeconds(manual), 600.0);
            // a crew plan keeps the gear step only for the driver and only when manual
            Assert.IsFalse(Contains(TutorialSteps.Plan(new[] { StationId.Navigator }, true), "drive_gears"));
            Assert.IsTrue(Contains(TutorialSteps.Plan(new[] { StationId.Driver }, true), "drive_gears"));
            Assert.IsFalse(Contains(TutorialSteps.Plan(new[] { StationId.Driver }, false), "drive_gears"));
            // the gear step sits between "drive" and "stop"
            int d = IndexOf(manual, "drive"), g = IndexOf(manual, "drive_gears"), st = IndexOf(manual, "stop");
            Assert.AreEqual(d + 1, g); Assert.AreEqual(g + 1, st);
        }

        static bool Contains(IReadOnlyList<TutorialStep> l, string id) => IndexOf(l, id) >= 0;
        static int IndexOf(IReadOnlyList<TutorialStep> l, string id) { for (int i = 0; i < l.Count; i++) if (l[i].Id == id) return i; return -1; }

        [Test]
        public void Shifted_event_only_counts_on_the_gear_step_and_needs_two_shifts()
        {
            var flow = new TutorialFlow(TutorialSteps.Plan(null, true));
            flow.Start();
            Assert.IsFalse(flow.Notify(TutorialEvent.Shifted, StationId.Driver), "not the current step");
            Advance(flow, "drive_gears");
            Assert.AreEqual("drive_gears", flow.Current.Id);
            Assert.IsFalse(flow.Notify(TutorialEvent.Drove, StationId.Driver, 500), "other events do not count");
            Assert.IsTrue(flow.Notify(TutorialEvent.Shifted, StationId.Driver));
            flow.Tick(5);
            Assert.AreEqual("drive_gears", flow.Current.Id, "one shift is not enough");
            Assert.AreEqual(0.5, flow.StepProgress, 1e-9);
            Assert.IsTrue(flow.Notify(TutorialEvent.Shifted, StationId.Driver));
            flow.Tick(0.1);
            Assert.AreEqual("stop", flow.Current.Id);
        }

        [Test]
        public void PassStep_moves_on_without_the_event_and_completes_after_the_last_step()
        {
            var flow = new TutorialFlow(TutorialSteps.All);
            Assert.IsFalse(flow.PassStep(), "not active");
            flow.Start();
            int n = 0; Assert.IsTrue(flow.PassStep()); Assert.AreEqual("walk", flow.Current.Id);
            flow.Changed += _ => n++;
            while (flow.State == TutorialState.Active) Assert.IsTrue(flow.PassStep());
            Assert.AreEqual(TutorialState.Completed, flow.State);
            Assert.GreaterOrEqual(n, TutorialSteps.All.Count - 2);
            Assert.IsFalse(flow.PassStep());
        }

        [Test]
        public void A_saved_gear_step_restores_in_a_plan_without_it_at_the_first_step()
        {
            var manual = new TutorialFlow(TutorialSteps.Plan(null, true)); manual.Start(); Advance(manual, "drive_gears");
            var auto = new TutorialFlow(TutorialSteps.Plan(null, false));
            Assert.IsTrue(auto.Restore(manual.Serialize()));
            Assert.AreEqual("welcome", auto.Current.Id, "an unknown step id restarts safely");
        }

        // the keys a prompt may name: every one of them is an action id or a group KeyText knows (checked against KeyText in the game's own EditMode tests)
        public static readonly string[] KnownTokens =
        {
            "walk", "stations", "station.seat", "station.action", "station.second", "drive.throttle", "drive.left", "drive.right", "drive.brake",
            "drive.shift_up", "drive.shift_down", "crew.climb",
        };

        [Test]
        public void Every_prompt_names_only_known_keys_and_placeholders_are_only_in_the_progress_line()
        {
            foreach (var lang in new[] { "en", "cs" })
            {
                var d = Load(lang);
                foreach (var kv in d)
                {
                    foreach (Match m in Regex.Matches(kv.Value, @"\[\[([a-z0-9_.]+)\]\]"))
                        CollectionAssert.Contains(KnownTokens, m.Groups[1].Value, lang + " " + kv.Key);
                    Assert.IsFalse(Regex.IsMatch(kv.Value.Replace("[[", "").Replace("]]", ""), @"\[|\]"), lang + " stray bracket in " + kv.Key);
                    if (kv.Key != TutorialKeys.Progress) Assert.AreEqual("", Placeholders(kv.Value), lang + " " + kv.Key);
                }
            }
        }

        [Test]
        public void Prompts_teach_the_controls()
        {
            var en = Load("en");
            StringAssert.Contains("[[drive.throttle]]", en["tutorial.step.drive"]);
            StringAssert.Contains("[[drive.brake]]", en["tutorial.step.drive"]);
            StringAssert.Contains("[[station.seat]]", en["tutorial.step.driver_seat"]);
            StringAssert.Contains("[[drive.shift_up]]", en["tutorial.step.drive_gears"]);
            StringAssert.Contains("[[drive.shift_down]]", en["tutorial.step.drive_gears"]);
            StringAssert.Contains(TutorialKeys.SkipKeyName, en[TutorialKeys.SkipHint]);
            StringAssert.Contains(TutorialKeys.SkipKeyName, Load("cs")[TutorialKeys.SkipHint]);
            foreach (var s in TutorialSteps.All)
                if (s.Station.HasValue && s.Trigger != TutorialEvent.StationEntered)
                    StringAssert.Contains("[[", en[s.PromptKey], s.Id + " names no key");
        }

        static readonly string[] AllLangs = { "en", "cs", "de", "es", "fr", "pt-BR", "ru", "zh-Hans" };

        static Dictionary<string, string> LoadTable(string lang)
        {
            var d = new Dictionary<string, string>();
            foreach (var line in File.ReadAllLines(FindUpwards(Path.Combine("Game", "Assets", "UI", "Localization", "Tables", lang + ".txt"))))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf(" = ", StringComparison.Ordinal);
                if (eq > 0) d[line.Substring(0, eq)] = line.Substring(eq + 3);
            }
            return d;
        }

        [Test]
        public void All_8_tables_have_every_tutorial_key_with_the_same_placeholders_and_key_tokens()
        {
            var en = Load("en");
            foreach (var lang in AllLangs)
            {
                var t = LoadTable(lang);
                foreach (var k in TutorialSteps.AllKeys())
                {
                    Assert.IsTrue(t.ContainsKey(k) && t[k].Length > 0, lang + " missing " + k);
                    Assert.AreEqual(Placeholders(en[k]), Placeholders(t[k]), lang + " " + k);
                    Assert.AreEqual(Tokens(en[k]), Tokens(t[k]), lang + " key tokens of " + k);
                }
            }
        }

        [Test]
        public void The_en_and_cs_tables_carry_exactly_the_text_of_the_tutorial_files()
        {
            foreach (var lang in new[] { "en", "cs" })
            {
                var file = Load(lang); var table = LoadTable(lang);
                foreach (var kv in file) Assert.AreEqual(kv.Value, table[kv.Key], lang + " " + kv.Key);
            }
        }

        static string Tokens(string s)
        {
            var l = new List<string>(); foreach (Match m in Regex.Matches(s, @"\[\[[a-z0-9_.]+\]\]")) l.Add(m.Value);
            l.Sort(StringComparer.Ordinal); return string.Join(",", l);
        }

        [Test]
        public void Every_key_has_an_en_and_cs_text_with_the_same_placeholders_and_nothing_else()
        {
            var en = Load("en"); var cs = Load("cs");
            var keys = TutorialSteps.AllKeys();
            Assert.AreEqual(keys.Count, new HashSet<string>(keys).Count);
            foreach (var k in keys)
            {
                Assert.IsTrue(en.ContainsKey(k) && en[k].Length > 0, "en missing " + k);
                Assert.IsTrue(cs.ContainsKey(k) && cs[k].Length > 0, "cs missing " + k);
                Assert.AreEqual(Placeholders(en[k]), Placeholders(cs[k]), k);
            }
            Assert.AreEqual(keys.Count, en.Count, "en has keys the tutorial does not use");
            Assert.AreEqual(keys.Count, cs.Count, "cs has keys the tutorial does not use");
            Assert.AreEqual("{0},{1}", Placeholders(en[TutorialKeys.Progress]));
        }
    }
}

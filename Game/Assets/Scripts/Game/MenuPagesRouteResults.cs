using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TerribleTransit.Levels;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game
{
    public sealed partial class MenuController
    {
        /// <summary>
        /// The result of a shift as a printed ticket: the verdict on the top half (passed: teal band, tick, stars; failed: dark
        /// band, cross, barrier tape and the reason; night shift: moon), the figures below the perforation and the money on the
        /// stub; the choices stand beside it.
        /// </summary>
        sealed class ResultsPage : FlowPage
        {
            static readonly Regex Gaps = new Regex(@"\s{3,}");

            enum Verdict { Shift, Night, Passed, Failed }

            sealed class Figures
            {
                public readonly List<KeyValuePair<string, string>> Rows = new List<KeyValuePair<string, string>>();
                public readonly List<KeyValuePair<string, UiIcon?>> Notes = new List<KeyValuePair<string, UiIcon?>>();
                public string Reason = "", Stars = "", Money = "";
            }

            public override string Signature() => M.ResultsBody();

            Verdict Judge()
            {
                if (Game.Run != null && Game.LevelOver) return Game.Run.Status == LevelStatus.Passed ? Verdict.Passed : Verdict.Failed;
                var view = Game.View;
                if (Game.Run == null && view.LevelNumber > 0 && (LevelStatus)view.LevelState != LevelStatus.Running)     // a client is told the verdict
                    return (LevelStatus)view.LevelState == LevelStatus.Passed ? Verdict.Passed : Verdict.Failed;
                return Game.Shift != null && Game.Shift.Night != null ? Verdict.Night : Verdict.Shift;
            }

            Figures Read(Verdict verdict)
            {
                var f = new Figures();
                var goals = new Dictionary<string, UiIcon>();
                if (Game.ActiveContract != null && Game.Run != null)
                    foreach (var goal in Game.ActiveContract.Goals)
                    {
                        bool met = goal.Met(Game.Run);
                        goals[string.Format(T(met ? "contract.goal.met" : "contract.goal.unmet"), Game.GoalText(goal), goal.Bonus)] = met ? UiIcon.Check : UiIcon.Cross;
                    }
                // the company's next step is a sentence with several numbers: it stays one (the HUD words it the same way)
                var sentences = new HashSet<string>();
                var view = Game.View;
                if (view.CompanyStage >= 0 && view.CompanyStage < Progression.Stages.Length)
                {
                    var stage = Progression.Stages[view.CompanyStage];
                    sentences.Add(string.Format(T("game.result.stage"), view.CompanyStage + 1, view.CompanyShifts, stage.MinShifts, view.CompanyCash, stage.CashGate));
                    sentences.Add(string.Format(T("game.result.rule"), stage.StarsNeeded, view.GoodShifts, Progression.GoodShiftsNeeded, Progression.Window));
                    sentences.Add(string.Format(T("game.result.last"), view.CompanyStage + 1, view.CompanyShifts));
                }
                string stars = Prefix("game.result.stars"), money = Prefix("game.result.cash");
                var lines = M.ResultsBody().Split('\n').Where(l => l.Trim().Length > 0).ToList();
                if (verdict == Verdict.Failed && lines.Count > 0) { f.Reason = lines[0]; lines.RemoveAt(0); }
                foreach (var line in lines)
                {
                    if (goals.TryGetValue(line, out var mark)) { f.Notes.Add(new KeyValuePair<string, UiIcon?>(line, mark)); continue; }
                    if (sentences.Contains(line)) { f.Notes.Add(new KeyValuePair<string, UiIcon?>(line, null)); continue; }
                    foreach (var piece in Gaps.Split(line))
                    {
                        if (piece.StartsWith(stars, System.StringComparison.Ordinal)) { f.Stars = piece; continue; }
                        if (piece.StartsWith(money, System.StringComparison.Ordinal)) { f.Money = piece; continue; }
                        var parts = piece.Split(new[] { " · " }, System.StringSplitOptions.RemoveEmptyEntries);
                        foreach (var part in parts)
                        {
                            // the quality sum ("… = …") is a sentence, not a figure
                            if (part.IndexOf('=') < 0 && Split(part, out var label, out var value)) f.Rows.Add(new KeyValuePair<string, string>(label, value));
                            else f.Notes.Add(new KeyValuePair<string, UiIcon?>(part, null));
                        }
                    }
                }
                return f;
            }

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                var verdict = Judge();
                var figures = Read(verdict);
                float margin = Short ? 16f : 32f, hints = 36f, gap = 24f;
                float actions = 300f;
                float width = Mathf.Min(660f, W - margin * 2f - actions - gap);
                float x = Mathf.Round((W - width - actions - gap) / 2f);
                float available = H - margin * 2f - hints;
                float head = Short ? 126f : 176f;
                float stub = figures.Money.Length > 0 ? (Short ? 56f : 84f) : 16f;
                float pad = Short ? 8f : 16f, rowHeight = Short ? 23f : 30f, noteHeight = Short ? 20f : 26f;

                // the body first, to know how tall the ticket is; positions are set afterwards
                var lower = UiKit.Node(Decor, "Figures", UiKit.TopLeft, Vector2.zero, new Vector2(width, 100f));
                var back = lower.gameObject.AddComponent<Image>();
                back.sprite = UiArt.Ticket(true); back.type = Image.Type.Sliced; back.color = UiKit.Tok(UiPalette.Cream); back.raycastTarget = false;

                var notes = new List<Text>(); var heights = new List<float>();
                float notesHeight = 0f, inner = width - 48f;
                foreach (var note in figures.Notes)
                {
                    float left = note.Value.HasValue ? 26f : 0f;
                    var text = Words(lower, 24f + left, 0f, inner - left, noteHeight, UiFace.Regular, Short ? UiTypeScale.Caption : UiTypeScale.Label, UiPalette.Ink, TextAnchor.UpperLeft, "Note");
                    text.text = note.Key;
                    float high = Mathf.Max(noteHeight, Needed(text, inner - left));
                    notes.Add(text); heights.Add(high); notesHeight += high;
                }
                float room = available - head - stub - pad * 2f;
                int count = figures.Rows.Count;
                int columns = count > 1 && count * rowHeight + notesHeight > room || count > 8 ? 2 : 1;
                int perColumn = Mathf.Max(1, (count + columns - 1) / columns);
                if (count > 0) rowHeight = Mathf.Clamp((room - notesHeight) / perColumn, 18f, rowHeight);
                float squeeze = Mathf.Min(1f, Mathf.Max(0.4f, (room - (count > 0 ? perColumn * rowHeight : 0f)) / Mathf.Max(1f, notesHeight)));
                float body = pad * 2f + (count > 0 ? perColumn * rowHeight : 0f) + notesHeight * squeeze;
                float lowerHeight = Mathf.Min(available - head, Mathf.Max(body + stub, Short ? 150f : 240f));
                float y = Mathf.Round(margin + (available - head - lowerHeight) / 2f);

                Place(lower, x, y + head, width, lowerHeight);
                var shadow = UiKit.Shadow(lower);
                Lines(lower, figures, width, pad, rowHeight, columns, perColumn, notes, heights, squeeze);
                if (figures.Money.Length > 0) Stub(lower, figures.Money, width, lowerHeight - stub, stub);
                Head(x, y, width, head, verdict, figures);
                UiKit.Dashes(Decor, UiKit.TopLeft, new Vector2(x + 14f, -(y + head - 1f)), width - 28f, UiPalette.MutedOnCream);

                float ax = x + width + gap, ay = y;
                for (int i = 0; i < items.Count; i++)
                {
                    bool first = i == 0 && items[i].Id != "title";
                    float high = first ? (Short ? 56f : 72f) : (Short ? 40f : 50f);
                    var row = Choice(items[i], ax, ay, actions, high, IconOf(items[i].Id), first ? Kind.Primary : Kind.Plain);
                    if (items[i].Id == "waiting") row.Rest = UiPalette.InkSunken;
                    ay += high + (Short ? 8f : 12f);
                }
                Hints(x, y + head + lowerHeight + 10f, width);
            }

            static UiIcon IconOf(string id)
            {
                switch (id)
                {
                    case "next": return UiIcon.Right;
                    case "again": return UiIcon.Play;
                    case "levels": return UiIcon.Route;
                    case "depot": return UiIcon.Home;
                    case "contracts": return UiIcon.Ticket;
                    case "waiting": return UiIcon.Clock;
                    default: return UiIcon.Left;
                }
            }

            // the figures in one or two columns, then the remarks
            void Lines(RectTransform lower, Figures figures, float width, float pad, float rowHeight, int columns, int perColumn, List<Text> notes, List<float> heights, float squeeze)
            {
                float column = (width - 48f - (columns - 1) * 28f) / columns;
                int font = rowHeight >= 28f ? UiTypeScale.Body : rowHeight >= 22f ? UiTypeScale.Label : UiTypeScale.Caption;
                for (int i = 0; i < figures.Rows.Count; i++)
                {
                    float cx = 24f + i / perColumn * (column + 28f), cy = pad + i % perColumn * rowHeight;
                    // the value takes what it needs, the label all the rest
                    var value = Words(lower, cx, cy, column, rowHeight, UiFace.Bold, font, UiPalette.Ink, TextAnchor.MiddleRight, "Value");
                    value.text = figures.Rows[i].Value;
                    float wide = Mathf.Min(UiKit.Width(value) + 4f, Mathf.Round(column * 0.55f));
                    Place(value.rectTransform, cx + column - wide, cy, wide, rowHeight);
                    Words(lower, cx, cy, column - wide - 6f, rowHeight, UiFace.Regular, font, UiPalette.MutedOnCream, TextAnchor.MiddleLeft, "Label").text = figures.Rows[i].Key;
                    At(lower, "Rule", cx, cy + rowHeight - 1f, column, 1f, UiPalette.CreamDim, 0);
                }
                float y = pad + (figures.Rows.Count > 0 ? perColumn * rowHeight + 4f : 0f);
                for (int i = 0; i < notes.Count; i++)
                {
                    float high = Mathf.Floor(heights[i] * squeeze);
                    var rt = notes[i].rectTransform;
                    Place(rt, rt.anchoredPosition.x, y, rt.sizeDelta.x, high);
                    var mark = figures.Notes[i].Value;
                    if (mark.HasValue) Icon(lower, 24f, y + 1f, 18f, mark.Value, UiPalette.TealDeep);
                    y += high;
                }
            }

            // the money earned, large, on the stub
            void Stub(RectTransform lower, string money, float width, float y, float h)
            {
                Split(money, out var label, out var amount);
                At(lower, "Line", 24f, y, width - 48f, 2f, UiPalette.Ink, 0);
                float coin = Mathf.Min(40f, h - 20f);
                Icon(lower, 24f, y + (h - coin) / 2f, coin, UiIcon.Coin, UiPalette.TealDeep);
                Words(lower, 36f + coin, y + 4f, width * 0.45f, h - 8f, UiFace.Bold, UiTypeScale.Title, UiPalette.Ink, TextAnchor.MiddleLeft, "Earned").text = label;
                Words(lower, width * 0.55f, y + 2f, width * 0.45f - 24f, h - 4f, UiFace.SignHeavy, Short ? 44 : 64, UiPalette.Ink, TextAnchor.MiddleRight, "Money").text = amount;
            }

            // the top half: what happened, in one glance
            void Head(float x, float y, float w, float h, Verdict verdict, Figures figures)
            {
                var paper = UiKit.Node(Decor, "Head", UiKit.TopLeft, new Vector2(x, -y), new Vector2(w, h));
                var sheet = paper.gameObject.AddComponent<Image>();
                sheet.sprite = UiArt.Ticket(false); sheet.type = Image.Type.Sliced; sheet.color = UiKit.Tok(UiPalette.Cream); sheet.raycastTarget = false;
                uint colour = verdict == Verdict.Failed ? UiPalette.Ink : verdict == Verdict.Night ? UiPalette.InkSunken : UiPalette.TealDeep;
                float bw = w - 20f, bh = h - 24f;
                var band = At(paper, "Band", 10f, 10f, bw, bh, colour, UiMetrics.RadiusMedium);
                if (verdict == Verdict.Failed) Tape(band, 0f, bh - 10f, bw, 10f, UiPalette.Cream, UiTokens.Danger);
                if (verdict == Verdict.Night)
                    foreach (var star in new[] { new Vector3(bw - 30f, 12f, 5f), new Vector3(bw - 70f, 34f, 3f), new Vector3(bw - 120f, 14f, 3f), new Vector3(bw - 46f, bh - 24f, 3f), new Vector3(bw - 180f, 28f, 2.5f) })
                        Dot(band, star.x, star.y, star.z, UiPalette.Cream, "Star");

                float disc = Short ? 60f : 88f;
                var seal = Dot(band, 16f, (bh - disc) / 2f - (verdict == Verdict.Failed ? 5f : 0f), disc, verdict == Verdict.Failed ? UiTokens.Danger : UiPalette.Cream, "Seal");
                var sign = verdict == Verdict.Passed ? UiIcon.Check : verdict == Verdict.Failed ? UiIcon.Cross : verdict == Verdict.Night ? UiIcon.Moon : UiIcon.Flag;
                UiKit.Icon(seal.rectTransform, UiKit.Centre, Vector2.zero, disc * 0.64f, sign, UiPalette.Ink);

                string results = T(HeadingKey(Screen.Results));
                string title = verdict == Verdict.Night ? T("level.night")
                    : verdict == Verdict.Shift || Game.ShiftHud.LevelTitle.Length == 0 ? results : Game.ShiftHud.LevelTitle;
                string under = verdict == Verdict.Failed ? figures.Reason : figures.Stars;
                float tx = disc + 32f, tw = bw - tx - 14f;
                float caption = title == results ? 0f : (Short ? 20f : 26f);
                float line = under.Length == 0 ? 0f : (Short ? 24f : 34f);
                float big = Short ? 46f : 62f;
                float top = Mathf.Max(2f, Mathf.Round((bh - (verdict == Verdict.Failed ? 10f : 0f) - caption - big - line) / 2f));
                if (caption > 0f) Words(band, tx, top, tw, caption, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleLeft, "Caption").text = results;
                Words(band, tx, top + caption, tw, big, UiFace.SignHeavy, Short ? 38 : 52, UiPalette.Cream, TextAnchor.MiddleLeft, "Verdict").text = title;
                if (line <= 0f) return;
                float ly = top + caption + big;
                if (verdict == Verdict.Failed) { Words(band, tx, ly, tw, line, UiFace.Bold, Short ? UiTypeScale.Body : UiTypeScale.Title, UiPalette.Cream, TextAnchor.MiddleLeft, "Reason").text = under; return; }
                float size = Short ? 20f : 28f;
                int earned = Game.ShiftStars > 0 ? Game.ShiftStars : Game.View.Stars;
                var stars = UiKit.Stars(band, UiKit.TopLeft, new Vector2(tx, -(ly + (line - size) / 2f)), size, earned, 5, UiPalette.Cream, UiPalette.Muted);
                float after = tx + stars.sizeDelta.x + 14f;
                Words(band, after, ly, bw - after - 12f, line, UiFace.Regular, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleLeft, "Stars").text = under;
            }
        }
    }
}

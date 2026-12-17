using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TerribleTransit.Cosmetics
{
    public enum EquipResult { Ok, UnknownItem, Locked, BadWheelSlot }
    public enum LoadoutParseStatus { Ok, Empty, FutureVersion, Malformed }

    /// <summary>
    /// What one player wears: one item per slot and an emote wheel of <see cref="CosmeticCatalog.WheelSize"/> places.
    /// Persistence is one single-line text value for the profile save (save key <see cref="SaveKey"/>):
    /// <c>1;hat=hat.crown;body=body.vest;wheel=emote.wave,,emote.bow,</c>. Ids the catalogue does not know (a newer game, a removed item)
    /// are kept as they are and written back, so nothing is lost, but they are not worn (<see cref="Worn"/> returns null for them).
    /// Whether an item may be worn is checked on equip and by <see cref="Revalidate"/>, not on parse.
    /// </summary>
    public sealed class CosmeticLoadout
    {
        public const string SaveKey = "cosmetics";
        public const int FormatVersion = 1;
        public const int MaxTextLength = 1024, MaxExtraTokens = 32;

        readonly CosmeticCatalog _catalog;
        readonly string[] _slots = new string[CosmeticCatalog.SlotCount];
        readonly string[] _wheel = new string[CosmeticCatalog.WheelSize];
        readonly List<string> _extras = new List<string>(); // tokens this version does not understand, kept in order
        /// <summary>Tokens dropped by the last <see cref="Parse"/> because they were malformed.</summary>
        public int DroppedOnParse { get; private set; }

        public CosmeticLoadout(CosmeticCatalog catalog) { _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog)); }

        /// <summary>Raw id in a slot (may be one this game does not know), or null.</summary>
        public string Raw(CosmeticSlot slot) => _slots[(int)slot];
        /// <summary>The known item worn in a slot, or null (empty, or only an unknown id).</summary>
        public CosmeticItem Worn(CosmeticSlot slot)
        {
            var raw = _slots[(int)slot];
            return raw != null && _catalog.TryGetItem(raw, out var it) && it.Slot == slot ? it : null;
        }
        public string RawEmote(int wheelIndex) => wheelIndex >= 0 && wheelIndex < _wheel.Length ? _wheel[wheelIndex] : null;
        public EmoteDefinition WheelEmote(int wheelIndex)
        {
            var raw = RawEmote(wheelIndex);
            return raw != null && _catalog.TryGetEmote(raw, out var e) ? e : null;
        }
        public int ExtraTokenCount => _extras.Count;

        public bool IsWorn(string itemId)
        {
            if (!_catalog.TryGetItem(itemId, out var it)) return false;
            return Worn(it.Slot) == it;
        }

        public EquipResult Equip(string itemId, UnlockProgress progress)
        {
            if (!_catalog.TryGetItem(itemId, out var it)) return EquipResult.UnknownItem;
            if (!it.Unlock.IsMetBy(progress)) return EquipResult.Locked;
            _slots[(int)it.Slot] = it.Id; // replaces whatever was there, unknown ids included
            return EquipResult.Ok;
        }

        /// <summary>Empties a slot (an unknown id in it is dropped too). True if the slot held anything.</summary>
        public bool Unequip(CosmeticSlot slot)
        {
            bool had = _slots[(int)slot] != null; _slots[(int)slot] = null; return had;
        }

        public bool Unequip(string itemId)
        {
            if (!_catalog.TryGetItem(itemId, out var it) || Worn(it.Slot) != it) return false;
            _slots[(int)it.Slot] = null; return true;
        }

        /// <summary>Puts an emote on the wheel. The same emote can be on the wheel once: it moves from its old place.</summary>
        public EquipResult SetEmote(int wheelIndex, string emoteId, UnlockProgress progress)
        {
            if (wheelIndex < 0 || wheelIndex >= _wheel.Length) return EquipResult.BadWheelSlot;
            if (!_catalog.TryGetEmote(emoteId, out var e)) return EquipResult.UnknownItem;
            if (!e.Unlock.IsMetBy(progress)) return EquipResult.Locked;
            for (int i = 0; i < _wheel.Length; i++) if (_wheel[i] == e.Id) _wheel[i] = null;
            _wheel[wheelIndex] = e.Id; return EquipResult.Ok;
        }

        public bool ClearEmote(int wheelIndex)
        {
            if (wheelIndex < 0 || wheelIndex >= _wheel.Length) return false;
            bool had = _wheel[wheelIndex] != null; _wheel[wheelIndex] = null; return had;
        }

        /// <summary>Takes off every known item and emote the progress does not unlock (progress can shrink, e.g. a reset). Returns how many were removed. Unknown ids stay.</summary>
        public int Revalidate(UnlockProgress progress)
        {
            int n = 0;
            for (int s = 0; s < _slots.Length; s++)
            {
                var it = Worn((CosmeticSlot)s);
                if (it != null && !it.Unlock.IsMetBy(progress)) { _slots[s] = null; n++; }
            }
            for (int i = 0; i < _wheel.Length; i++)
            {
                var e = WheelEmote(i);
                if (e != null && !e.Unlock.IsMetBy(progress)) { _wheel[i] = null; n++; }
            }
            return n;
        }

        public void Clear()
        {
            Array.Clear(_slots, 0, _slots.Length); Array.Clear(_wheel, 0, _wheel.Length); _extras.Clear(); DroppedOnParse = 0;
        }

        // ---- persistence -------------------------------------------------------------------------------------

        /// <summary>The save text. Deterministic: slots in enum order, then the wheel, then the unknown tokens in their old order.</summary>
        public string Write()
        {
            var sb = new StringBuilder();
            sb.Append(FormatVersion.ToString(CultureInfo.InvariantCulture));
            for (int s = 0; s < _slots.Length; s++)
                if (_slots[s] != null) sb.Append(';').Append(CosmeticKeys.SlotTag((CosmeticSlot)s)).Append('=').Append(_slots[s]);
            bool any = false; foreach (var w in _wheel) if (w != null) any = true;
            if (any)
            {
                sb.Append(";wheel=");
                for (int i = 0; i < _wheel.Length; i++) { if (i > 0) sb.Append(','); if (_wheel[i] != null) sb.Append(_wheel[i]); }
            }
            foreach (var x in _extras) sb.Append(';').Append(x);
            return sb.ToString();
        }

        /// <summary>
        /// Reads save text. Never throws. Null or empty gives an empty loadout (Empty). A missing or non-numeric version gives an empty loadout (Malformed).
        /// A newer version is read as far as it is understood (FutureVersion). Single bad tokens are dropped and counted in <see cref="DroppedOnParse"/>.
        /// </summary>
        public static CosmeticLoadout Parse(CosmeticCatalog catalog, string text, out LoadoutParseStatus status)
        {
            var l = new CosmeticLoadout(catalog);
            if (string.IsNullOrEmpty(text)) { status = LoadoutParseStatus.Empty; return l; }
            if (text.Length > MaxTextLength) { status = LoadoutParseStatus.Malformed; return l; }
            var parts = text.Split(';');
            if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int version) || version < 1) { status = LoadoutParseStatus.Malformed; return l; }
            status = version > FormatVersion ? LoadoutParseStatus.FutureVersion : LoadoutParseStatus.Ok;
            for (int p = 1; p < parts.Length; p++)
            {
                var tok = parts[p];
                int eq = tok.IndexOf('=');
                if (eq <= 0 || eq == tok.Length - 1 || !SafeToken(tok)) { l.DroppedOnParse++; continue; }
                var key = tok.Substring(0, eq); var value = tok.Substring(eq + 1);
                if (key == "wheel") { l.ParseWheel(value, tok); continue; }
                if (CosmeticKeys.TryParseSlotTag(key, out var slot) && IsId(value))
                {
                    if (l._slots[(int)slot] != null) { l.DroppedOnParse++; continue; } // duplicate slot token: first wins
                    l._slots[(int)slot] = value; continue;
                }
                l.KeepExtra(tok);
            }
            return l;
        }

        void ParseWheel(string value, string token)
        {
            var ids = value.Split(',');
            if (ids.Length != _wheel.Length) { KeepExtra(token); return; } // a wheel of another size (newer game): keep untouched, do not use
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i].Length == 0) continue;
                if (!IsId(ids[i]) || !seen.Add(ids[i])) { DroppedOnParse++; continue; }
                _wheel[i] = ids[i];
            }
        }

        void KeepExtra(string token)
        {
            if (_extras.Count >= MaxExtraTokens) { DroppedOnParse++; return; }
            _extras.Add(token);
        }

        static bool IsId(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 40) return false;
            foreach (char c in s) if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.')) return false;
            return true;
        }

        static bool SafeToken(string s)
        {
            if (s.Length > 120) return false;
            foreach (char c in s) if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == '=' || c == ',' || c == '-')) return false;
            return true;
        }

        /// <summary>True when both loadouts hold exactly the same raw slots, wheel and kept tokens.</summary>
        public bool SameAs(CosmeticLoadout o)
        {
            if (o == null) return false;
            for (int i = 0; i < _slots.Length; i++) if (_slots[i] != o._slots[i]) return false;
            for (int i = 0; i < _wheel.Length; i++) if (_wheel[i] != o._wheel[i]) return false;
            if (_extras.Count != o._extras.Count) return false;
            for (int i = 0; i < _extras.Count; i++) if (_extras[i] != o._extras[i]) return false;
            return true;
        }
    }
}

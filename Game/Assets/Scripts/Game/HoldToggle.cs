namespace TerribleTransit.Game
{
    /// <summary>
    /// F05: a held action can be made a toggle (press once to switch on, press again to switch off) for players who cannot hold a key.
    /// Pure logic with no engine types. Off by default (<see cref="Enabled"/>, PlayerPrefs "tt.holdToggle"), then <see cref="Update"/> just returns the held state.
    /// <see cref="Update"/> may be called several times in one frame (same <c>frame</c>): it counts that frame once.
    /// </summary>
    public sealed class HoldToggle
    {
        /// <summary>The setting: held actions that use a HoldToggle behave as toggles. Set from GameSettings.ApplyControls.</summary>
        public static bool Enabled;

        bool _on, _was; int _frame = int.MinValue;

        /// <summary>Whether the action is on now (toggle state, or the held state when the setting is off).</summary>
        public bool On => _on;

        /// <summary>Feed the physical key state once per frame; returns whether the action counts as held.</summary>
        public bool Update(bool held, int frame) => Update(held, frame, Enabled);

        public bool Update(bool held, int frame, bool toggleMode)
        {
            if (!toggleMode) { _on = held; _was = held; _frame = frame; return held; }
            if (frame != _frame)
            {
                _frame = frame;
                if (held && !_was) _on = !_on;       // the press edge flips it
                _was = held;
            }
            return _on;
        }

        /// <summary>Forget the state (a menu opened, the player left the seat, the mode was switched).</summary>
        public void Reset() { _on = false; _was = false; _frame = int.MinValue; }
    }
}

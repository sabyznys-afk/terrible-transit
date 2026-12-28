using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.UI
{
    /// <summary>
    /// F03 layout data of the station HUDs, the Needs Board and the ping wheel at the 1280x800 reference resolution. One line per text element,
    /// in a fixed one-line format that Tools/Validation/check_station_hud.py parses: keep it that way when editing.
    /// All positions, sizes and the texts' keys are PROVISIONAL and awaiting a visual review. The data fields behind the lines belong to the
    /// station tasks (C11-C17) and are not wired: see StationHudModel.
    /// </summary>
    public static class HudCatalogue
    {
        public const string DriverId = "driver", NeedsBoardId = "needs", PingWheelId = "ping";
        public const int PingCx = 640, PingCy = 330, PingOuterR = 144, PingInnerR = 48, PingLabelR = 120;

        /// <summary>Areas other layers already use (ShiftHud route, crew list, alerts, station box; caption strip). Station plates, the board and the wheel must stay out.</summary>
        public static readonly IReadOnlyList<HudRect> KeepOut = new[]
        {
            new HudRect(64, 40, 380, 188), new HudRect(952, 40, 264, 216), new HudRect(320, 40, 640, 40), new HudRect(380, 656, 520, 104), new HudRect(190, 510, 900, 140),
        };

        public static bool IsStation(string panelId) => panelId != NeedsBoardId && panelId != PingWheelId;

        public static string PanelIdFor(StationId s)
        {
            switch (s)
            {
                case StationId.Driver: return DriverId;
                case StationId.Navigator: return "navigator";
                case StationId.Conductor: return "conductor";
                case StationId.DoorOperator: return "door";
                case StationId.Mechanic: return "mechanic";
                case StationId.RoofOperator: return "roof";
                case StationId.Entertainer: return "entertainer";
                default: return "supervisor";
            }
        }

        public static HudPanelSpec PanelFor(StationId s)
        {
            string id = PanelIdFor(s);
            foreach (var p in Panels) if (p.Id == id) return p;
            return null;
        }

        public static HudPanelSpec NeedsBoard => Find(NeedsBoardId);
        public static HudPanelSpec PingWheel => Find(PingWheelId);
        static HudPanelSpec Find(string id) { foreach (var p in Panels) if (p.Id == id) return p; return null; }

        /// <summary>Panel lines: [station panels...], needs board, ping wheel. The driver panel is the compact DriverHudView (C10) transcribed, not rebuilt.</summary>
        public static readonly IReadOnlyList<HudPanelSpec> Panels = new[]
        {
            new HudPanelSpec("driver", new HudRect(0, 0, 0, 0), true, new[]
            {
                new HudElementSpec("driver.speed", "hud.speed", 5, UiTokens.Text, new HudRect(32, 672, 360, 56)),
                new HudElementSpec("driver.limit", "hud.driver.limit", 3, UiTokens.TextMuted, new HudRect(32, 736, 360, 32)),
                new HudElementSpec("driver.over", "hud.driver.over_limit", 4, UiTokens.Danger, new HudRect(360, 80, 560, 40), "warn"),
                new HudElementSpec("driver.near", "hud.driver.near_limit", 4, UiTokens.Accent, new HudRect(360, 80, 560, 40), "warn"),
                new HudElementSpec("driver.degraded", "hud.driver.degraded", 4, UiTokens.Danger, new HudRect(360, 124, 560, 40)),
                new HudElementSpec("driver.gear", "hud.gear.neutral", 3, UiTokens.Accent, new HudRect(32, 616, 320, 48), "gear"),
                new HudElementSpec("driver.gear.alert", "hud.gear.stalled", 3, UiTokens.Danger, new HudRect(32, 616, 320, 48), "gear"),
            }),
            new HudPanelSpec("navigator", new HudRect(64, 236, 336, 192), false, new[]
            {
                new HudElementSpec("navigator.title", "hud.role.navigator", 3, UiTokens.Text, new HudRect(116, 244, 272, 32)),
                new HudElementSpec("navigator.primary", "hud.st.navigator.dist", 4, UiTokens.Text, new HudRect(80, 284, 304, 36)),
                new HudElementSpec("navigator.secondary", "hud.st.navigator.name", 2, UiTokens.TextMuted, new HudRect(80, 322, 304, 24)),
                new HudElementSpec("navigator.warn", "hud.st.navigator.warn", 4, UiTokens.Danger, new HudRect(108, 349, 276, 36)),
                new HudElementSpec("navigator.hint", "hud.navigator", 1, UiTokens.TextMuted, new HudRect(102, 388, 286, 22)),
            }),
            new HudPanelSpec("conductor", new HudRect(64, 236, 336, 192), false, new[]
            {
                new HudElementSpec("conductor.title", "hud.role.conductor", 3, UiTokens.Text, new HudRect(116, 244, 272, 32)),
                new HudElementSpec("conductor.primary", "hud.st.conductor.fares", 4, UiTokens.Text, new HudRect(80, 284, 304, 36)),
                new HudElementSpec("conductor.secondary", "hud.st.conductor.till", 2, UiTokens.TextMuted, new HudRect(80, 322, 304, 24)),
                new HudElementSpec("conductor.warn", "hud.st.conductor.warn", 4, UiTokens.Danger, new HudRect(108, 349, 276, 36)),
                new HudElementSpec("conductor.hint", "hud.st.conductor.hint", 1, UiTokens.TextMuted, new HudRect(102, 388, 286, 22)),
            }),
            new HudPanelSpec("door", new HudRect(64, 236, 336, 192), false, new[]
            {
                new HudElementSpec("door.title", "hud.role.door", 3, UiTokens.Text, new HudRect(116, 244, 272, 32)),
                new HudElementSpec("door.primary", "hud.st.door.state", 4, UiTokens.Text, new HudRect(80, 284, 304, 36)),
                new HudElementSpec("door.secondary", "hud.st.door.queue", 2, UiTokens.TextMuted, new HudRect(80, 322, 304, 24)),
                new HudElementSpec("door.warn", "hud.st.door.warn", 4, UiTokens.Danger, new HudRect(108, 349, 276, 36)),
                new HudElementSpec("door.hint", "hud.st.door.hint", 1, UiTokens.TextMuted, new HudRect(102, 388, 286, 22)),
            }),
            new HudPanelSpec("mechanic", new HudRect(64, 236, 336, 192), false, new[]
            {
                new HudElementSpec("mechanic.title", "hud.role.mechanic", 3, UiTokens.Text, new HudRect(116, 244, 272, 32)),
                new HudElementSpec("mechanic.primary", "hud.st.mechanic.damage", 4, UiTokens.Text, new HudRect(80, 284, 304, 36)),
                new HudElementSpec("mechanic.secondary", "hud.st.mechanic.heat", 2, UiTokens.TextMuted, new HudRect(80, 322, 304, 24)),
                new HudElementSpec("mechanic.warn", "hud.st.mechanic.warn", 4, UiTokens.Danger, new HudRect(108, 349, 276, 36)),
                new HudElementSpec("mechanic.hint", "hud.st.mechanic.hint", 1, UiTokens.TextMuted, new HudRect(102, 388, 286, 22)),
            }),
            new HudPanelSpec("roof", new HudRect(64, 236, 336, 192), false, new[]
            {
                new HudElementSpec("roof.title", "hud.role.roof", 3, UiTokens.Text, new HudRect(116, 244, 272, 32)),
                new HudElementSpec("roof.primary", "hud.st.roof.loose", 4, UiTokens.Text, new HudRect(80, 284, 304, 36)),
                new HudElementSpec("roof.secondary", "hud.st.roof.cases", 2, UiTokens.TextMuted, new HudRect(80, 322, 304, 24)),
                new HudElementSpec("roof.warn", "hud.st.roof.warn", 4, UiTokens.Danger, new HudRect(108, 349, 276, 36)),
                new HudElementSpec("roof.hint", "hud.st.roof.hint", 1, UiTokens.TextMuted, new HudRect(102, 388, 286, 22)),
            }),
            new HudPanelSpec("entertainer", new HudRect(64, 236, 336, 192), false, new[]
            {
                new HudElementSpec("entertainer.title", "hud.role.entertainer", 3, UiTokens.Text, new HudRect(116, 244, 272, 32)),
                new HudElementSpec("entertainer.primary", "hud.st.entertainer.volume", 4, UiTokens.Text, new HudRect(80, 284, 304, 36)),
                new HudElementSpec("entertainer.secondary", "hud.st.entertainer.mood", 2, UiTokens.TextMuted, new HudRect(80, 322, 304, 24)),
                new HudElementSpec("entertainer.warn", "hud.st.entertainer.warn", 4, UiTokens.Danger, new HudRect(108, 349, 276, 36)),
                new HudElementSpec("entertainer.hint", "hud.st.entertainer.hint", 1, UiTokens.TextMuted, new HudRect(102, 388, 286, 22)),
            }),
            new HudPanelSpec("supervisor", new HudRect(64, 236, 336, 192), false, new[]
            {
                new HudElementSpec("supervisor.title", "hud.role.supervisor", 3, UiTokens.Text, new HudRect(116, 244, 272, 32)),
                new HudElementSpec("supervisor.primary", "hud.st.supervisor.complaints", 4, UiTokens.Text, new HudRect(80, 284, 304, 36)),
                new HudElementSpec("supervisor.secondary", "hud.st.supervisor.rule", 2, UiTokens.TextMuted, new HudRect(80, 322, 304, 24)),
                new HudElementSpec("supervisor.warn", "hud.st.supervisor.warn", 4, UiTokens.Danger, new HudRect(108, 349, 276, 36)),
                new HudElementSpec("supervisor.hint", "hud.supervisor", 1, UiTokens.TextMuted, new HudRect(102, 388, 286, 22)),
            }),
            new HudPanelSpec("needs", new HudRect(880, 272, 336, 236), false, new[]
            {
                new HudElementSpec("needs.title", "hud.needs.title", 3, UiTokens.Text, new HudRect(920, 281, 288, 28)),
                new HudElementSpec("needs.row0.main", "hud.needs.row", 2, UiTokens.Text, new HudRect(920, 316, 280, 24), "body0"),
                new HudElementSpec("needs.row0.sub", "hud.needs.helper", 1, UiTokens.TextMuted, new HudRect(920, 340, 280, 22)),
                new HudElementSpec("needs.row1.main", "hud.needs.row", 2, UiTokens.Text, new HudRect(920, 368, 280, 24)),
                new HudElementSpec("needs.row1.sub", "hud.needs.helper", 1, UiTokens.TextMuted, new HudRect(920, 392, 280, 22)),
                new HudElementSpec("needs.row2.main", "hud.needs.row", 2, UiTokens.Text, new HudRect(920, 420, 280, 24)),
                new HudElementSpec("needs.row2.sub", "hud.needs.helper", 1, UiTokens.TextMuted, new HudRect(920, 444, 280, 22)),
                new HudElementSpec("needs.empty", "hud.needs.empty", 2, UiTokens.TextMuted, new HudRect(920, 316, 280, 24), "body0"),
                new HudElementSpec("needs.more", "hud.needs.more", 1, UiTokens.TextMuted, new HudRect(896, 472, 304, 22)),
            }),
            new HudPanelSpec("ping", new HudRect(462, 154, 356, 352), false, new[]
            {
                new HudElementSpec("ping.go", "hud.ping.go", 1, UiTokens.Text, new HudRect(592, 210, 96, 34)),
                new HudElementSpec("ping.look", "hud.ping.look", 1, UiTokens.Text, new HudRect(677, 245, 96, 34)),
                new HudElementSpec("ping.danger", "hud.ping.danger", 1, UiTokens.Text, new HudRect(712, 330, 96, 34)),
                new HudElementSpec("ping.help", "hud.ping.help", 1, UiTokens.Text, new HudRect(677, 415, 96, 34)),
                new HudElementSpec("ping.stop", "hud.ping.stop", 1, UiTokens.Text, new HudRect(592, 450, 96, 34)),
                new HudElementSpec("ping.thanks", "hud.ping.thanks", 1, UiTokens.Text, new HudRect(507, 415, 96, 34)),
                new HudElementSpec("ping.wait", "hud.ping.wait", 1, UiTokens.Text, new HudRect(472, 330, 96, 34)),
                new HudElementSpec("ping.cheer", "hud.ping.cheer", 1, UiTokens.Text, new HudRect(507, 245, 96, 34)),
            }),
        };
    }
}

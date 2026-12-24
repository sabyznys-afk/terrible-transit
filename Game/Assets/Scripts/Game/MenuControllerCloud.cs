using TerribleTransit.Save;
using Screen = TerribleTransit.UI.Screen;
using TerribleTransit.UI;

namespace TerribleTransit.Game
{
    /// <summary>E07: the page that asks which company to keep when this PC and the cloud both changed.</summary>
    public sealed partial class MenuController
    {
        bool _cloudAsked, _cloudRow;
        string _cloudSays = "";

        void ShapeCloud()
        {
            Flow.Define(Screen.CloudConflict,
                MenuFlow.Bk("cloud.later", "menu.cloud.later"),
                MenuFlow.A("cloud.local", "menu.cloud.keep_local", () => ChooseCloud(ConflictChoice.KeepLocal)),
                MenuFlow.A("cloud.remote", "menu.cloud.keep_remote", () => ChooseCloud(ConflictChoice.KeepRemote)));
        }

        // asked once by itself at the title; afterwards the title keeps a row for it until it is settled
        void PollCloud()
        {
            if (_unattended) return;
            if (_game.CloudConflict != _cloudRow)        // a save during play can raise it: the title gets or loses its row
            {
                _cloudRow = _game.CloudConflict; if (!_cloudRow) _cloudAsked = false;
                ShapeTitle(); _dirty = true;
            }
            if (!_cloudRow || _cloudAsked || !Open || Flow.Current != Screen.Title) return;
            _cloudAsked = true;
            ShowCloudConflict();
        }

        void ShowCloudConflict() { _cloudSays = ""; Flow.ShowFromSession(Screen.CloudConflict); }

        void ChooseCloud(ConflictChoice choice)
        {
            if (_game.ResolveCloud(choice)) { ShapeTitle(); Flow.ShowFromSession(Screen.Title); }
            else _cloudSays = T("menu.cloud.failed");
            _dirty = true;
        }

        string CloudBody()
        {
            var lines = T("menu.cloud.body");
            if (_game.Storage != null && _game.Storage.PeekCloud(out var here, out var there))
                lines += "\n\n" + Side("menu.cloud.this_pc", CloudSide.Of(here)) + "\n" + Side("menu.cloud.in_cloud", CloudSide.Of(there));
            return _cloudSays.Length > 0 ? lines + "\n\n" + _cloudSays : lines;
        }

        string Side(string name, CloudSide side) => string.Format(T("menu.cloud.side"), T(name), side.Days, side.Cash, side.Rank, side.Shifts);
    }
}

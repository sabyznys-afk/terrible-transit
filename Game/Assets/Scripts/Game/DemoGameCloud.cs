using TerribleTransit.Save;

namespace TerribleTransit.Game
{
    /// <summary>
    /// E07 wiring: the company save and its cloud copy. The cloud is the platform service's (<see cref="DemoGame.Platform"/>):
    /// Steam's once there is an adapter, or the folder given with <see cref="DemoGame.CloudDirArg"/>, or none. It is synced when the
    /// company is loaded and after every save. When both copies changed nothing is overwritten: the menu asks the player.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>This PC's company and the cloud's both changed; the player has to choose.</summary>
        public bool CloudConflict => Storage != null && Storage.CloudConflict;

        /// <summary>Put the cloud behind the loaded company and sync once.</summary>
        public void StartCloud()
        {
            if (Storage == null) return;
            Storage.UseCloud(Platform.CloudBackend);
            SyncCloud();
        }

        void SyncCloud()
        {
            if (Storage?.SyncCloud()?.Outcome == SyncOutcome.PulledRemote) ReloadCompany();
        }

        bool _cloudSyncDue;

        // after a save that a worker wrote: the cloud is brought up to date once the file is there
        void SyncCloudWhenWritten()
        {
            if (!_cloudSyncDue || Storage == null || Storage.Writing) return;
            _cloudSyncDue = false;
            // a write that failed leaves the file as it was: syncing then could take the cloud's copy over what is in play
            if (!Storage.BackgroundWriteFailed) SyncCloud();
        }

        /// <summary>The player's choice. False when it could not be carried out: then nothing was lost and the question stands.</summary>
        public bool ResolveCloud(ConflictChoice choice)
        {
            if (Storage?.ResolveCloud(choice) == null || Storage.CloudConflict) return false;
            if (Storage.LastSync.Outcome == SyncOutcome.PulledRemote) { ReloadCompany(); UseCompanyBus(); Restart(); }
            return true;
        }

        // the file under us was replaced: nothing held in memory may be written over it
        void ReloadCompany()
        {
            Run = null; _runContract = null; SelectedContract = null;
            LoadCompany();
            Menu?.Reshape();
        }
    }
}

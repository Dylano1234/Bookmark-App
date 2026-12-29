namespace Bookmark_App.CloudSync
{
    public static class SyncStateManager
    {
        public static SyncState Current { get; private set; } = SyncStateStore.LoadOrCreate();

        public static event Action? Changed;

        public static void Reload()
        {
            Current = SyncStateStore.LoadOrCreate();
            Changed?.Invoke();
        }

        internal static void MarkLocalChange()
        {
            Current.LastLocalChangeUtc = DateTime.UtcNow;
            Current.IsLocalDirty = true;
            Save();
            if (SyncCoordinator.AutoSyncEnabled)
                SyncCoordinator.NotifyDbChanged?.Invoke();
        }

        public static void Save()
        {
            SyncStateStore.Save(Current);
            Changed?.Invoke();
        }
    }
}

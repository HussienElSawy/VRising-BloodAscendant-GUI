using BloodAscendant.Shared;

namespace Unity.Entities
{
    internal sealed class World { }
}

namespace BloodAscendant.Client
{
    internal sealed class Plugin
    {
        internal static Plugin Instance { get; } = new();
        internal TestLog Log { get; } = new();
        internal bool RemoveBloodMoonTint { get; set; }
    }

    internal sealed class TestLog
    {
        internal void LogError(string message) { }
        internal void LogWarning(string message) { }
    }
}

namespace BloodAscendant.Client.UI
{
    internal static class ClientNetwork
    {
        internal static readonly List<string> Frames = new();
        internal static void Send(Unity.Entities.World? world, string frame) => Frames.Add(frame);
    }

    internal static class FamiliarCollectionPanel
    {
        internal static string? Error;
        internal static void MarkSyncEnabled() { }
        internal static void MarkActionsEnabled() { }
        internal static void SetActionsEnabled(bool enabled) { }
        internal static void MarkActionPending() { }
        internal static int FamiliarControlRefreshes;
        internal static void RefreshFamiliarControls() => FamiliarControlRefreshes++;
        internal static string? FamiliarWarning;
        internal static void SetFamiliarWarning(string warning) => FamiliarWarning = warning;
        internal static void MarkSyncLoading() { }
        internal static void MarkSyncError(string? status = null) => Error = status;
        internal static void SetEntries(IReadOnlyList<FamiliarCollectionEntry> entries, bool preservePage = false) { }
        internal static void SetFamiliarProgress(IReadOnlyList<BloodAscendant.Shared.FamiliarProgressView> entries) { }
    }

    internal static class ProgressionPanel
    {
        internal static bool IsVisible;
        internal static void SyncAvailable() { }
        internal static void Loading() { }
        internal static void Failed() { }
        internal static void SetProgress(ProgressionView? view) { }
        internal static CharacterStatsView? CharacterStats;
        internal static void SetCharacterStats(CharacterStatsView? view) => CharacterStats = view;
        internal static void SetGlyphBonuses(SigilBonusesView? bonuses, bool effectsApplied = false) { }
    }

    internal static class HudProgressPanel
    {
        internal static bool IsVisible;
        internal static bool NeedsPreference => IsVisible && Status?.Familiar == HudFamiliarState.None &&
            !CollectionSync.PreferenceKnown;
        internal static HudStatusView? Status;
        internal static FamiliarProgressView? Progress;
        internal static void Unavailable() { Status = null; Progress = null; }
        internal static void PreferenceChanged() { }
        internal static void FamiliarDied()
        {
            if (Status is HudStatusView status) Status = status with { Familiar = HudFamiliarState.None, PrefabId = null, FamiliarPowerBasisPoints = 0, FamiliarStats = null };
            Progress = null;
        }
        internal static void ActionStatus(string message)
        {
            if (Status is HudStatusView status)
                Status = status with { Familiar = HudFamiliarState.Unavailable, PrefabId = null, FamiliarPowerBasisPoints = 0, FamiliarStats = null };
            Progress = null;
        }
        internal static void SetSnapshot(HudStatusView status, FamiliarProgressView? progress)
        {
            Status = status;
            Progress = progress;
        }
    }

    internal static class BoardPanel
    {
        internal static bool IsVisible;
        internal static int Page => 0;
        internal static string? Error;
        internal static BoardSnapshotView? Snapshot;
        internal static int AvailabilityRefreshes;
        internal static void Available() { }
        internal static void RefreshAvailability() => AvailabilityRefreshes++;
        internal static void Pending(bool action) { }
        internal static void Unavailable(string message, bool resetPage = false) => Error = message;
        internal static void SetSnapshot(BoardSnapshotView snapshot) => Snapshot = snapshot;
    }

    internal static class SigilPanel
    {
        internal static bool IsVisible => false;
        internal static int Page => 0;
        internal static string? Error;
        internal static int AvailabilityRefreshes;
        internal static void Available() { }
        internal static void RefreshAvailability() => AvailabilityRefreshes++;
        internal static void Pending(bool action) { }
        internal static void Unavailable(string message, bool resetPage = false) => Error = message;
        internal static void SetSnapshot(SigilSnapshotView snapshot) { }
    }
}

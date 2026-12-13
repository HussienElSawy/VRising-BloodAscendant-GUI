using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal sealed record FamiliarCollectionEntry(
    int PrefabId, string Name, bool Captured, bool Favorite, bool Selected,
    FamiliarProgressView? Progress = null);

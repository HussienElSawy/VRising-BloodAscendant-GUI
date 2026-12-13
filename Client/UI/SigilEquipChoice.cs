using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal readonly record struct SigilEquipChoice(string Label, bool Enabled, int Slot, int? SigilId)
{
    internal static SigilEquipChoice For(SigilSnapshotView snapshot, SigilItemView item, int selectedSlot)
    {
        if (selectedSlot < 0 || selectedSlot >= snapshot.Equipped.Count)
            throw new ArgumentOutOfRangeException(nameof(selectedSlot));
        if (item.Rank == 0) return new("LOCKED", false, selectedSlot, null);
        if (item.EquippedSlot >= 0)
            return new("UNEQUIP", true, item.EquippedSlot, null);
        return new(snapshot.Equipped[selectedSlot].HasValue ? "REPLACE" : "EQUIP",
            item.CanEquip, selectedSlot, item.Id);
    }
}

internal readonly record struct SigilListPresentation(
    bool Locked, string State, SigilEquipChoice Equip, bool CanEquip, string UpgradeLabel, bool CanUpgrade)
{
    internal static SigilListPresentation For(SigilSnapshotView snapshot, SigilItemView item, bool pending)
    {
        bool locked = item.Rank == 0;
        string state = locked ? "NOT UNLOCKED" :
            $"RANK {item.Rank} / {item.MaxRank}" + (item.EquippedSlot >= 0 ? "  |  EQUIPPED" : "");
        SigilEquipChoice equip = SigilEquipChoice.For(snapshot, item, 0);
        string upgrade = locked ? "LOCKED" : item.Rank >= item.MaxRank ? "MAX RANK" :
            $"UPGRADE {item.NextUpgradeCost:N0}";
        return new(locked, state, equip, !pending && equip.Enabled, upgrade,
            !pending && !locked && item.CanUpgrade);
    }
}

internal sealed class BoardGlyphState
{
    private int? _id;
    private string? _name;
    internal bool Known { get; private set; }
    internal bool Empty => Known && _id is null;
    internal string Label { get; private set; } = "GLYPH\n...";
    internal SigilBonusesView? Bonuses { get; private set; }
    internal bool EffectsApplied { get; private set; }
    internal string Summary => !Known ? "Glyph unavailable" : Empty ? "Glyph empty" : "Glyph " + Label.Replace('\n', ' ');

    internal void Update(SigilSnapshotView snapshot)
    {
        if (snapshot.Equipped.Count != 1)
            throw new InvalidDataException("The board requires exactly one glyph socket.");
        int? id = snapshot.Equipped[0];
        if (_id != id) _name = null;
        _id = id;
        Known = true;
        Bonuses = snapshot.Bonuses;
        EffectsApplied = snapshot.EffectsApplied;
        SigilItemView? item = snapshot.Items.Where(candidate => candidate.Id == id)
            .Select(candidate => (SigilItemView?)candidate).FirstOrDefault();
        if (item.HasValue) _name = item.Value.Name;
        Label = id is null ? "" : _name ?? $"#{id}";
    }

    internal void Unavailable()
    {
        _id = null;
        _name = null;
        Known = false;
        Bonuses = null;
        Label = "GLYPH\n?";
        EffectsApplied = false;
    }

    internal void Reset()
    {
        _id = null;
        _name = null;
        Known = false;
        Bonuses = null;
        Label = "GLYPH\n...";
        EffectsApplied = false;
    }
}

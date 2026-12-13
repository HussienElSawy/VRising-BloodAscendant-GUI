using System.Globalization;
using System.Text;

namespace BloodAscendant.Shared;

internal enum SigilActionKind { View, Equip, Upgrade }
internal readonly record struct SigilAction(SigilActionKind Kind, int? SigilId, int Slot, int Page);
internal readonly record struct SigilItemView(
    int Id, string Name, int Rank, int MaxRank, long NextUpgradeCost, int EquippedSlot, bool CanEquip, bool CanUpgrade);
internal readonly record struct SigilBonusesView(
    int CharacterExperience, int VBloodExperience, int CaptureChance, int TrialReward);
internal sealed record SigilSnapshotView(
    IReadOnlyList<SigilItemView> Items, IReadOnlyList<int?> Equipped, int Page, int PageCount,
    int TotalSigils, long UpgradePoints, bool EffectsApplied, SigilBonusesView Bonuses = default);
internal readonly record struct SigilSlotView(int Slot, int? SigilId);
internal sealed record SigilSnapshotPart(
    int Page, int PageCount, int TotalSigils, int SlotCount, long UpgradePoints, bool EffectsApplied,
    IReadOnlyList<SigilItemView> Items, IReadOnlyList<SigilSlotView> Slots, SigilBonusesView Bonuses = default);

internal static class SigilProtocol
{
    internal const string Prefix = "[BloodAscendantSigil:2]";
    internal const string EnabledAnnouncement = "[Blood Ascendant] Experimental sigil inventory synchronization v2 enabled.";
    internal const int PageSize = 8;
    internal const int MaximumSigils = 10000;
    internal const int MaximumSlots = 64;
    private const int SlotsPerPart = 16;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static bool Hex(string? value, int length) =>
        value is not null && value.Length == length && value.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F');
    private static bool Int(string value, out int result) =>
        int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out result) &&
        value == result.ToString(CultureInfo.InvariantCulture);
    private static bool Long(string value, out long result) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result) &&
        value == result.ToString(CultureInfo.InvariantCulture);
    private static bool Page(int page) => page >= 0 && page < (MaximumSigils + PageSize - 1) / PageSize;
    private static void Envelope(string nonce, int page, string credential)
    {
        if (!Hex(nonce, 16) || !Hex(credential, 32) || !Page(page))
            throw new ArgumentException("Invalid sigil request envelope.");
    }

    internal static string CreateCredential(string credential)
    {
        if (!Hex(credential, 32)) throw new ArgumentException("Invalid sigil credential.", nameof(credential));
        return $"{Prefix}|K|{credential}";
    }

    internal static bool TryReadCredential(string message, out string credential)
    {
        credential = "";
        string prefix = Prefix + "|K|";
        if (!message.StartsWith(prefix, StringComparison.Ordinal) || !Hex(message.Substring(prefix.Length), 32)) return false;
        credential = message.Substring(prefix.Length);
        return true;
    }

    internal static string CreateRequest(string nonce, int page, string credential)
    {
        Envelope(nonce, page, credential);
        return $"{Prefix}|Q|{nonce}|{page.ToString(CultureInfo.InvariantCulture)}|{credential}";
    }

    internal static string CreateEquip(string nonce, int slot, int? sigilId, int page, string credential)
    {
        Envelope(nonce, page, credential);
        if (slot is < 0 or >= MaximumSlots || sigilId == 0) throw new ArgumentException("Invalid sigil equipment request.");
        return $"{Prefix}|E|{nonce}|{slot.ToString(CultureInfo.InvariantCulture)}|{(sigilId ?? 0).ToString(CultureInfo.InvariantCulture)}|{page.ToString(CultureInfo.InvariantCulture)}|{credential}";
    }

    internal static string CreateUpgrade(string nonce, int sigilId, int page, string credential)
    {
        Envelope(nonce, page, credential);
        if (sigilId == 0) throw new ArgumentOutOfRangeException(nameof(sigilId));
        return $"{Prefix}|U|{nonce}|{sigilId.ToString(CultureInfo.InvariantCulture)}|{page.ToString(CultureInfo.InvariantCulture)}|{credential}";
    }

    internal static bool TryReadRequest(string message, out string nonce, out SigilAction action, out string credential)
    {
        nonce = credential = "";
        action = default;
        if (message.Length > 120) return false;
        string[] f = message.Split('|');
        if (f.Length is < 5 or > 7 || f[0] != Prefix || !Hex(f[2], 16) || !Hex(f[^1], 32) ||
            !Int(f[^2], out int page) || !Page(page)) return false;
        if (f[1] == "Q" && f.Length == 5) action = new(SigilActionKind.View, null, -1, page);
        else if (f[1] == "E" && f.Length == 7 && Int(f[3], out int slot) && slot is >= 0 and < MaximumSlots &&
            Int(f[4], out int equipId)) action = new(SigilActionKind.Equip, equipId == 0 ? null : equipId, slot, page);
        else if (f[1] == "U" && f.Length == 6 && Int(f[3], out int upgradeId) && upgradeId != 0)
            action = new(SigilActionKind.Upgrade, upgradeId, -1, page);
        else return false;
        nonce = f[2];
        credential = f[^1];
        return true;
    }

    internal static string CreateError(string nonce, string code)
    {
        if (!Hex(nonce, 16) || code is not ("REJECTED" or "UNAVAILABLE" or "BUSY" or "FAILED"))
            throw new ArgumentException("Invalid sigil error.");
        return $"{Prefix}|X|{nonce}|{code}";
    }

    internal static bool TryReadError(string message, out string nonce, out string code)
    {
        nonce = code = "";
        if (message.Length > 80) return false;
        string[] f = message.Split('|');
        if (f.Length != 4 || f[0] != Prefix || f[1] != "X" || !Hex(f[2], 16) ||
            f[3] is not ("REJECTED" or "UNAVAILABLE" or "BUSY" or "FAILED")) return false;
        nonce = f[2];
        code = f[3];
        return true;
    }

    internal static IReadOnlyList<string> CreateParts(string nonce, SigilSnapshotView snapshot)
    {
        if (!Hex(nonce, 16) || !ValidSnapshot(snapshot)) throw new ArgumentException("Invalid sigil snapshot.");
        int total = snapshot.Items.Count + (snapshot.Equipped.Count + SlotsPerPart - 1) / SlotsPerPart;
        var frames = new List<string>(total);
        for (int part = 0; part < total; part++)
        {
            string kind;
            string payload;
            if (part < snapshot.Items.Count)
            {
                kind = "I";
                SigilItemView item = snapshot.Items[part];
                payload = string.Join(":", item.Id.ToString(CultureInfo.InvariantCulture),
                    Convert.ToBase64String(Utf8.GetBytes(item.Name)), item.Rank.ToString(CultureInfo.InvariantCulture),
                    item.MaxRank.ToString(CultureInfo.InvariantCulture), item.NextUpgradeCost.ToString(CultureInfo.InvariantCulture),
                    item.EquippedSlot.ToString(CultureInfo.InvariantCulture), item.CanEquip ? "1" : "0", item.CanUpgrade ? "1" : "0");
            }
            else
            {
                kind = "L";
                int start = (part - snapshot.Items.Count) * SlotsPerPart;
                payload = string.Join(",", Enumerable.Range(start, Math.Min(SlotsPerPart, snapshot.Equipped.Count - start))
                    .Select(slot => $"{slot.ToString(CultureInfo.InvariantCulture)}:{(snapshot.Equipped[slot] ?? 0).ToString(CultureInfo.InvariantCulture)}"));
            }
            string effects = string.Join(",", new[] { snapshot.EffectsApplied ? 1 : 0,
                snapshot.Bonuses.CharacterExperience, snapshot.Bonuses.VBloodExperience,
                snapshot.Bonuses.CaptureChance, snapshot.Bonuses.TrialReward }
                .Select(value => value.ToString(CultureInfo.InvariantCulture)));
            string frame = $"{Prefix}|{kind}|{nonce}|{part.ToString(CultureInfo.InvariantCulture)}|{total.ToString(CultureInfo.InvariantCulture)}|" +
                $"{snapshot.Page.ToString(CultureInfo.InvariantCulture)}|{snapshot.PageCount.ToString(CultureInfo.InvariantCulture)}|" +
                $"{snapshot.TotalSigils.ToString(CultureInfo.InvariantCulture)}|{snapshot.Equipped.Count.ToString(CultureInfo.InvariantCulture)}|" +
                $"{snapshot.UpgradePoints.ToString(CultureInfo.InvariantCulture)}|{effects}|{payload}";
            if (frame.Length > 500) throw new InvalidOperationException("Sigil frame exceeds the chat limit.");
            frames.Add(frame);
        }
        return frames;
    }

    internal static bool TryReadPart(string message, out string nonce, out int part, out int total, out SigilSnapshotPart? snapshot)
    {
        nonce = "";
        part = total = 0;
        snapshot = null;
        if (message.Length > 500) return false;
        string[] f = message.Split('|');
        if (f.Length != 12 || f[0] != Prefix || f[1] is not ("I" or "L") || !Hex(f[2], 16)) return false;
        var numbers = new int[6];
        for (int i = 0; i < numbers.Length; i++) if (!Int(f[i + 3], out numbers[i])) return false;
        if (!Long(f[9], out long points)) return false;
        string[] effectFields = f[10].Split(',');
        if (effectFields.Length != 5 || effectFields[0] is not ("0" or "1")) return false;
        var effects = new int[4];
        for (int i = 0; i < effects.Length; i++)
            if (!Int(effectFields[i + 1], out effects[i]) || effects[i] is < 0 or > 10000) return false;
        part = numbers[0];
        total = numbers[1];
        var header = new SigilSnapshotPart(numbers[2], numbers[3], numbers[4], numbers[5], points, effectFields[0] == "1",
            Array.Empty<SigilItemView>(), Array.Empty<SigilSlotView>(), new(effects[0], effects[1], effects[2], effects[3]));
        if (!ValidHeader(header) || total != ItemCount(header) + (header.SlotCount + SlotsPerPart - 1) / SlotsPerPart ||
            part < 0 || part >= total) return false;
        if (f[1] == "I")
        {
            if (part >= ItemCount(header)) return false;
            string[] item = f[11].Split(':');
            if (item.Length != 8 || !Int(item[0], out int id) || !Int(item[2], out int rank) ||
                !Int(item[3], out int maxRank) || !Long(item[4], out long cost) || !Int(item[5], out int slot) ||
                item[6] is not ("0" or "1") || item[7] is not ("0" or "1") || !TryName(item[1], out string name)) return false;
            var value = new SigilItemView(id, name, rank, maxRank, cost, slot, item[6] == "1", item[7] == "1");
            if (!ValidItem(value, header.SlotCount, points)) return false;
            snapshot = header with { Items = new[] { value } };
        }
        else
        {
            if (part < ItemCount(header)) return false;
            int start = (part - ItemCount(header)) * SlotsPerPart;
            string[] values = f[11].Split(',');
            if (values.Length != Math.Min(SlotsPerPart, header.SlotCount - start)) return false;
            var slots = new SigilSlotView[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                string[] value = values[i].Split(':');
                if (value.Length != 2 || !Int(value[0], out int slot) || slot != start + i || !Int(value[1], out int id)) return false;
                slots[i] = new SigilSlotView(slot, id == 0 ? null : id);
            }
            snapshot = header with { Slots = slots };
        }
        nonce = f[2];
        return true;
    }

    internal static bool ValidName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 64 || name.Any(char.IsControl)) return false;
        try { return Utf8.GetByteCount(name) <= 192; }
        catch (EncoderFallbackException) { return false; }
    }

    private static bool TryName(string encoded, out string name)
    {
        name = "";
        if (encoded.Length > 256) return false;
        try
        {
            byte[] bytes = Convert.FromBase64String(encoded);
            if (Convert.ToBase64String(bytes) != encoded) return false;
            name = Utf8.GetString(bytes);
            return ValidName(name);
        }
        catch (Exception exception) when (exception is FormatException or DecoderFallbackException) { return false; }
    }

    internal static bool ValidSnapshot(SigilSnapshotView? snapshot)
    {
        if (snapshot is null) return false;
        var header = new SigilSnapshotPart(snapshot.Page, snapshot.PageCount, snapshot.TotalSigils, snapshot.Equipped.Count,
            snapshot.UpgradePoints, snapshot.EffectsApplied, snapshot.Items, Array.Empty<SigilSlotView>(), snapshot.Bonuses);
        if (!ValidHeader(header) || snapshot.Items.Count != ItemCount(header) ||
            snapshot.Items.Any(item => !ValidItem(item, header.SlotCount, header.UpgradePoints)) ||
            snapshot.Items.Select(i => i.Id).Distinct().Count() != snapshot.Items.Count ||
            snapshot.Equipped.Any(id => id == 0) ||
            snapshot.Equipped.Where(id => id.HasValue).Distinct().Count() != snapshot.Equipped.Count(id => id.HasValue))
            return false;
        return snapshot.Items.All(item => item.EquippedSlot == -1
            ? !snapshot.Equipped.Contains(item.Id)
            : snapshot.Equipped[item.EquippedSlot] == item.Id);
    }

    private static bool ValidHeader(SigilSnapshotPart header) =>
        header.TotalSigils is >= 1 and <= MaximumSigils &&
        header.PageCount == (header.TotalSigils + PageSize - 1) / PageSize &&
        header.Page >= 0 && header.Page < header.PageCount &&
        header.SlotCount is >= 1 and <= MaximumSlots && header.UpgradePoints >= 0 &&
        header.Bonuses.CharacterExperience is >= 0 and <= 10000 &&
        header.Bonuses.VBloodExperience is >= 0 and <= 10000 &&
        header.Bonuses.CaptureChance is >= 0 and <= 10000 &&
        header.Bonuses.TrialReward is >= 0 and <= 10000;
    private static int ItemCount(SigilSnapshotPart header) => Math.Min(PageSize, header.TotalSigils - header.Page * PageSize);
    private static bool ValidItem(SigilItemView item, int slots, long points) =>
        item.Id != 0 && ValidName(item.Name) && item.MaxRank is >= 1 and <= 1000 &&
        item.Rank >= 0 && item.Rank <= item.MaxRank && item.EquippedSlot >= -1 && item.EquippedSlot < slots &&
        (item.Rank == 0 ? item.NextUpgradeCost == 0 && item.EquippedSlot == -1 && !item.CanEquip && !item.CanUpgrade :
            item.Rank == item.MaxRank ? item.NextUpgradeCost == 0 && !item.CanUpgrade : item.NextUpgradeCost > 0) &&
        (!item.CanEquip || item.Rank > 0 && item.EquippedSlot == -1) &&
        (!item.CanUpgrade || item.Rank > 0 && item.Rank < item.MaxRank && item.NextUpgradeCost <= points);
}

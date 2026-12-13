using System.Buffers.Binary;
using System.Globalization;

namespace BloodAscendant.Shared;

internal readonly record struct FamiliarProgressView(int PrefabId, int Level, long Experience, long RequiredExperience);
internal enum HudFamiliarState { Unavailable, None, Active }
internal readonly record struct HudSkillStatusView(int OffensiveSkillId, int DefensiveSkillId,
    int OffensiveCooldownMilliseconds, int DefensiveCooldownMilliseconds,
    int OffensiveActiveMilliseconds, int DefensiveActiveMilliseconds, int ReadySkillMask);
internal readonly record struct FamiliarStatsView(float Health, float MaximumHealth, float PhysicalPower,
    float SpellPower, float MovementSpeed);
internal readonly record struct HudStatusView(ProgressionView? Progression, HudFamiliarState Familiar, int? PrefabId,
    HudSkillStatusView? Skills = null, int FamiliarPowerBasisPoints = 0, FamiliarStatsView? FamiliarStats = null);

internal static class FamiliarProgressProtocol
{
    private const int EntrySize = 21;
    private const int ItemsPerPart = 16;
    private const int MaximumParts = (CollectionProtocol.MaximumItems + ItemsPerPart - 1) / ItemsPerPart;
    internal const string RequestPrefix = CollectionProtocol.Prefix + "|J|";
    internal const string ResponsePrefix = CollectionProtocol.Prefix + "|H|";
    internal const string HudRequestPrefix = CollectionProtocol.Prefix + "|R4|";
    internal const string HudResponsePrefix = CollectionProtocol.Prefix + "|T4|";

    internal static string CreateHudRequest(string nonce)
    {
        CollectionProtocol.ValidateNonce(nonce);
        return HudRequestPrefix + nonce;
    }

    internal static bool TryReadHudRequest(string message, out string nonce)
    {
        nonce = "";
        if (!message.StartsWith(HudRequestPrefix, StringComparison.Ordinal)) return false;
        string value = message.Substring(HudRequestPrefix.Length);
        if (!CollectionProtocol.IsNonce(value)) return false;
        nonce = value;
        return true;
    }

    internal static string CreateHudStatus(string nonce, HudStatusView status)
    {
        CollectionProtocol.ValidateNonce(nonce);
        if (!Enum.IsDefined(status.Familiar) ||
            (status.Familiar == HudFamiliarState.Active ? !status.PrefabId.HasValue || status.PrefabId == 0 : status.PrefabId.HasValue) ||
            (status.Progression.HasValue && !CollectionProtocol.IsValidProgression(status.Progression.Value)) ||
            (status.Skills.HasValue && !ValidSkills(status.Skills.Value)) ||
            !ValidPower(status.Familiar, status.FamiliarPowerBasisPoints) ||
            (status.FamiliarStats.HasValue && (status.Familiar != HudFamiliarState.Active ||
                !ValidStats(status.FamiliarStats.Value))))
            throw new ArgumentException("Invalid HUD status.", nameof(status));
        string progress = status.Progression is ProgressionView p
            ? string.Join(",", new long[] { p.CharacterLevel, p.CharacterMaxLevel, p.CharacterExperience,
                p.CharacterRequiredExperience, p.ParagonLevel, p.ParagonMaxLevel, p.ParagonExperience,
                p.ParagonRequiredExperience }.Select(value => value.ToString(CultureInfo.InvariantCulture)))
            : "-";
        string skills = status.Skills is HudSkillStatusView s
            ? string.Join(",", new[] { s.OffensiveSkillId, s.DefensiveSkillId, s.OffensiveCooldownMilliseconds,
                s.DefensiveCooldownMilliseconds, s.OffensiveActiveMilliseconds, s.DefensiveActiveMilliseconds,
                s.ReadySkillMask }.Select(value => value.ToString(CultureInfo.InvariantCulture))) : "-";
        string stats = status.FamiliarStats is FamiliarStatsView f
            ? string.Join(",", new[] { f.Health, f.MaximumHealth, f.PhysicalPower, f.SpellPower, f.MovementSpeed }
                .Select(value => value.ToString("R", CultureInfo.InvariantCulture))) : "-";
        string frame = $"{HudResponsePrefix}{nonce}|{(int)status.Familiar}|{(status.PrefabId ?? 0).ToString(CultureInfo.InvariantCulture)}|{progress}|{skills}|{status.FamiliarPowerBasisPoints.ToString(CultureInfo.InvariantCulture)}|{stats}";
        if (frame.Length > 500) throw new InvalidOperationException("HUD status exceeds the chat limit.");
        return frame;
    }

    internal static bool TryReadHudStatus(string message, out string nonce, out HudStatusView status)
    {
        nonce = "";
        status = default;
        if (message.Length > 500) return false;
        string[] fields = message.Split('|');
        if (fields.Length != 9 || fields[0] != CollectionProtocol.Prefix || fields[1] != "T4" ||
            !CollectionProtocol.IsNonce(fields[2]) ||
            !int.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out int state) ||
            fields[3] != state.ToString(CultureInfo.InvariantCulture) ||
            !Enum.IsDefined(typeof(HudFamiliarState), state) ||
            !int.TryParse(fields[4], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int id) ||
            fields[4] != id.ToString(CultureInfo.InvariantCulture)) return false;
        HudFamiliarState familiar = (HudFamiliarState)state;
        if ((familiar == HudFamiliarState.Active) != (id != 0)) return false;
        if (!int.TryParse(fields[7], NumberStyles.None, CultureInfo.InvariantCulture, out int power) ||
            fields[7] != power.ToString(CultureInfo.InvariantCulture) || !ValidPower(familiar, power)) return false;
        ProgressionView? progress = null;
        if (fields[5] != "-")
        {
            string[] values = fields[5].Split(',');
            if (values.Length != 8) return false;
            var numbers = new long[8];
            for (int i = 0; i < values.Length; i++)
                if (!long.TryParse(values[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]) ||
                    values[i] != numbers[i].ToString(CultureInfo.InvariantCulture)) return false;
            if (numbers[0] > int.MaxValue || numbers[1] > int.MaxValue ||
                numbers[4] > int.MaxValue || numbers[5] > int.MaxValue) return false;
            var value = new ProgressionView((int)numbers[0], (int)numbers[1], numbers[2], numbers[3],
                (int)numbers[4], (int)numbers[5], numbers[6], numbers[7]);
            if (!CollectionProtocol.IsValidProgression(value)) return false;
            progress = value;
        }
        HudSkillStatusView? skills = null;
        if (fields[6] != "-")
        {
            string[] values = fields[6].Split(',');
            if (values.Length != 7) return false;
            var numbers = new int[7];
            for (int i = 0; i < values.Length; i++)
                if (!int.TryParse(values[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]) ||
                    values[i] != numbers[i].ToString(CultureInfo.InvariantCulture)) return false;
            var value = new HudSkillStatusView(numbers[0], numbers[1], numbers[2], numbers[3], numbers[4], numbers[5], numbers[6]);
            if (!ValidSkills(value)) return false;
            skills = value;
        }
        FamiliarStatsView? stats = null;
        if (fields[8] != "-")
        {
            if (familiar != HudFamiliarState.Active) return false;
            string[] values = fields[8].Split(',');
            if (values.Length != 5) return false;
            var numbers = new float[5];
            for (int index = 0; index < values.Length; index++)
                if (!float.TryParse(values[index], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[index]) ||
                    values[index] != numbers[index].ToString("R", CultureInfo.InvariantCulture)) return false;
            var value = new FamiliarStatsView(numbers[0], numbers[1], numbers[2], numbers[3], numbers[4]);
            if (!ValidStats(value)) return false;
            stats = value;
        }
        nonce = fields[2];
        status = new HudStatusView(progress, familiar, id == 0 ? null : id, skills, power, stats);
        return true;
    }

    internal static bool ValidStats(FamiliarStatsView stats) =>
        float.IsFinite(stats.Health) && stats.Health >= 0 &&
        float.IsFinite(stats.MaximumHealth) && stats.MaximumHealth > 0 &&
        float.IsFinite(stats.PhysicalPower) && stats.PhysicalPower >= 0 &&
        float.IsFinite(stats.SpellPower) && stats.SpellPower >= 0 &&
        float.IsFinite(stats.MovementSpeed) && stats.MovementSpeed >= 0;

    private static bool ValidPower(HudFamiliarState familiar, int power) =>
        power == 0 || familiar == HudFamiliarState.Active && power is >= 100 and <= 1000;

    private static bool ValidSkills(HudSkillStatusView skills) =>
        (skills.OffensiveSkillId == 0 || BoardSkillCatalog.IsAvailable(skills.OffensiveSkillId, BoardSkillSide.Offensive)) &&
        (skills.DefensiveSkillId == 0 || BoardSkillCatalog.IsAvailable(skills.DefensiveSkillId, BoardSkillSide.Defensive)) &&
        skills.OffensiveCooldownMilliseconds is >= 0 and <= 86400000 &&
        skills.DefensiveCooldownMilliseconds is >= 0 and <= 86400000 &&
        skills.OffensiveActiveMilliseconds is >= 0 and <= 60000 &&
        skills.DefensiveActiveMilliseconds is >= 0 and <= 60000 &&
        (skills.OffensiveSkillId != 0 || skills.OffensiveCooldownMilliseconds == 0 && skills.OffensiveActiveMilliseconds == 0) &&
        (skills.DefensiveSkillId != 0 || skills.DefensiveCooldownMilliseconds == 0 && skills.DefensiveActiveMilliseconds == 0) &&
        skills.ReadySkillMask is >= 0 and <= BoardSkillCatalog.MaximumSkillMask;

    internal static string CreateRequest(string nonce)
    {
        CollectionProtocol.ValidateNonce(nonce);
        return RequestPrefix + nonce;
    }

    internal static bool TryReadRequest(string message, out string nonce)
    {
        nonce = "";
        if (!message.StartsWith(RequestPrefix, StringComparison.Ordinal)) return false;
        string value = message.Substring(RequestPrefix.Length);
        if (!CollectionProtocol.IsNonce(value)) return false;
        nonce = value;
        return true;
    }

    internal static IReadOnlyList<string> CreateParts(string nonce, IEnumerable<FamiliarProgressView> entries)
    {
        CollectionProtocol.ValidateNonce(nonce);
        ArgumentNullException.ThrowIfNull(entries);
        FamiliarProgressView[] values = entries.Take(CollectionProtocol.MaximumItems + 1).ToArray();
        if (values.Length > CollectionProtocol.MaximumItems || values.Any(value => !Valid(value)) ||
            values.Select(value => value.PrefabId).Distinct().Count() != values.Length)
            throw new ArgumentException("Invalid familiar progression snapshot.", nameof(entries));

        int total = Math.Max(1, (values.Length + ItemsPerPart - 1) / ItemsPerPart);
        var frames = new List<string>(total);
        for (int part = 0; part < total; part++)
        {
            FamiliarProgressView[] batch = values.Skip(part * ItemsPerPart).Take(ItemsPerPart).ToArray();
            var bytes = new byte[batch.Length * EntrySize];
            for (int index = 0; index < batch.Length; index++)
            {
                Span<byte> data = bytes.AsSpan(index * EntrySize, EntrySize);
                BinaryPrimitives.WriteInt32LittleEndian(data, batch[index].PrefabId);
                data[4] = checked((byte)batch[index].Level);
                BinaryPrimitives.WriteInt64LittleEndian(data.Slice(5), batch[index].Experience);
                BinaryPrimitives.WriteInt64LittleEndian(data.Slice(13), batch[index].RequiredExperience);
            }
            string payload = bytes.Length == 0 ? "-" : Convert.ToBase64String(bytes);
            string frame = $"{ResponsePrefix}{nonce}|{part}|{total}|{payload}";
            if (frame.Length > 500) throw new InvalidOperationException("Familiar progression frame exceeds the chat limit.");
            frames.Add(frame);
        }
        return frames.AsReadOnly();
    }

    internal static bool TryReadPart(string message, out string nonce, out int part, out int total,
        out FamiliarProgressView[] entries)
    {
        nonce = "";
        part = total = 0;
        entries = Array.Empty<FamiliarProgressView>();
        if (message.Length > 500) return false;
        string[] fields = message.Split('|');
        if (fields.Length != 6 || fields[0] != CollectionProtocol.Prefix || fields[1] != "H" ||
            !CollectionProtocol.IsNonce(fields[2]) ||
            !int.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out part) ||
            !int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out total) ||
            fields[3] != part.ToString(CultureInfo.InvariantCulture) ||
            fields[4] != total.ToString(CultureInfo.InvariantCulture) ||
            total < 1 || total > MaximumParts || part < 0 || part >= total)
            return false;
        byte[] bytes;
        if (fields[5] == "-")
        {
            if (part != 0 || total != 1) return false;
            bytes = Array.Empty<byte>();
        }
        else
        {
            try { bytes = Convert.FromBase64String(fields[5]); }
            catch (FormatException) { return false; }
            if (bytes.Length == 0 || bytes.Length % EntrySize != 0 || bytes.Length > ItemsPerPart * EntrySize ||
                fields[5] != Convert.ToBase64String(bytes)) return false;
        }
        var result = new FamiliarProgressView[bytes.Length / EntrySize];
        for (int index = 0; index < result.Length; index++)
        {
            ReadOnlySpan<byte> data = bytes.AsSpan(index * EntrySize, EntrySize);
            result[index] = new FamiliarProgressView(BinaryPrimitives.ReadInt32LittleEndian(data), data[4],
                BinaryPrimitives.ReadInt64LittleEndian(data.Slice(5)), BinaryPrimitives.ReadInt64LittleEndian(data.Slice(13)));
            if (!Valid(result[index])) return false;
        }
        if (result.Select(value => value.PrefabId).Distinct().Count() != result.Length) return false;
        nonce = fields[2];
        entries = result;
        return true;
    }

    private static bool Valid(FamiliarProgressView value) =>
        value.PrefabId != 0 && value.Level is >= 1 and <= 90 && value.Experience >= 0 &&
        (value.Level == 90 ? value.Experience == 0 && value.RequiredExperience == 0 :
            value.RequiredExperience > 0 && value.Experience < value.RequiredExperience);
}

internal sealed class FamiliarProgressAssembler
{
    private readonly string _nonce;
    private FamiliarProgressView[]?[]? _parts;

    internal FamiliarProgressAssembler(string nonce)
    {
        CollectionProtocol.ValidateNonce(nonce);
        _nonce = nonce;
    }

    internal bool TryAdd(string message, out IReadOnlyList<FamiliarProgressView>? snapshot)
    {
        snapshot = null;
        if (!message.StartsWith(FamiliarProgressProtocol.ResponsePrefix + _nonce + "|", StringComparison.Ordinal))
            return false;
        if (!FamiliarProgressProtocol.TryReadPart(message, out _, out int part, out int total, out var entries))
            throw new InvalidDataException("Invalid familiar progression frame.");
        _parts ??= new FamiliarProgressView[total][];
        if (_parts.Length != total || _parts[part] is not null)
            throw new InvalidDataException("Inconsistent or duplicate familiar progression frame.");
        _parts[part] = entries;
        if (_parts.Any(value => value is null)) return false;
        FamiliarProgressView[] values = _parts.SelectMany(value => value!).ToArray();
        if (values.Length > CollectionProtocol.MaximumItems ||
            values.Select(value => value.PrefabId).Distinct().Count() != values.Length)
            throw new InvalidDataException("Invalid familiar progression snapshot.");
        snapshot = Array.AsReadOnly(values);
        return true;
    }
}

internal sealed class HudSnapshotAssembler
{
    private readonly string _nonce;
    private readonly FamiliarProgressAssembler _progress;
    private HudStatusView? _status;
    private IReadOnlyList<FamiliarProgressView>? _entries;

    internal HudSnapshotAssembler(string nonce)
    {
        CollectionProtocol.ValidateNonce(nonce);
        _nonce = nonce;
        _progress = new FamiliarProgressAssembler(nonce);
    }

    internal bool TryAdd(string message, out HudStatusView status, out FamiliarProgressView? familiar)
    {
        status = default;
        familiar = null;
        if (message.StartsWith(FamiliarProgressProtocol.HudResponsePrefix + _nonce + "|", StringComparison.Ordinal))
        {
            if (_status.HasValue || !FamiliarProgressProtocol.TryReadHudStatus(message, out _, out HudStatusView parsed))
                throw new InvalidDataException("Invalid or duplicate HUD status.");
            _status = parsed;
        }
        else if (message.StartsWith(FamiliarProgressProtocol.ResponsePrefix + _nonce + "|", StringComparison.Ordinal))
        {
            if (_entries is not null) throw new InvalidDataException("Duplicate HUD familiar progress.");
            if (_progress.TryAdd(message, out IReadOnlyList<FamiliarProgressView>? entries)) _entries = entries;
        }
        else return false;
        if (!_status.HasValue || _entries is null) return false;
        status = _status.Value;
        if (_entries.Count > 1 || (_entries.Count == 1 &&
            (status.Familiar != HudFamiliarState.Active || _entries[0].PrefabId != status.PrefabId)))
            throw new InvalidDataException("HUD familiar progress does not match the active familiar.");
        familiar = _entries.Count == 1 ? _entries[0] : null;
        return true;
    }
}

using System.Globalization;
using System.Buffers.Binary;

namespace BloodAscendant.Shared;

internal readonly record struct CollectionItem(int PrefabId, bool Captured, bool Favorite, bool Selected);
internal readonly record struct ProgressionView(
    int CharacterLevel, int CharacterMaxLevel, long CharacterExperience, long CharacterRequiredExperience,
    int ParagonLevel, int ParagonMaxLevel, long ParagonExperience, long ParagonRequiredExperience);
internal enum CollectionActionKind { Select, Favorite }
internal readonly record struct CollectionAction(CollectionActionKind Kind, int? PrefabId, bool Favorite);

internal static class CollectionProtocol
{
    internal const string Prefix = "[BloodAscendant:4]";
    internal const string EnabledAnnouncement = "[Blood Ascendant] Experimental collection synchronization v4 enabled.";
    internal const int MaximumItems = 512;
    internal const int MaximumFamiliarOffers = 80;
    internal const int MaximumFamiliarCooldownMilliseconds = 30_000;
    internal const string FamiliarCooldownPrefix = Prefix + "|E|Z|";
    private const int ItemsPerPart = 24;
    private const int MaximumParts = (MaximumItems + ItemsPerPart - 1) / ItemsPerPart;

    internal static string CreateRequest(string nonce)
    {
        ValidateNonce(nonce);
        return $"{Prefix}|Q|{nonce}";
    }

    internal static bool TryReadRequest(string message, out string nonce)
    {
        nonce = "";
        string prefix = Prefix + "|Q|";
        if (!message.StartsWith(prefix, StringComparison.Ordinal)) return false;
        string candidate = message.Substring(prefix.Length);
        if (!IsNonce(candidate)) return false;
        nonce = candidate;
        return true;
    }

    internal static string CreateActionCredential(string credential)
    {
        ValidateCredential(credential);
        return $"{Prefix}|K|{credential}";
    }

    internal static bool TryReadActionCredential(string message, out string credential)
    {
        credential = "";
        string prefix = Prefix + "|K|";
        if (!message.StartsWith(prefix, StringComparison.Ordinal)) return false;
        string candidate = message.Substring(prefix.Length);
        if (!IsCredential(candidate)) return false;
        credential = candidate;
        return true;
    }

    internal static string CreateSelect(string nonce, int? prefabId, string credential)
    {
        ValidateNonce(nonce);
        ValidateCredential(credential);
        if (prefabId == 0) throw new ArgumentOutOfRangeException(nameof(prefabId));
        return $"{Prefix}|S|{nonce}|{(prefabId ?? 0).ToString(CultureInfo.InvariantCulture)}|{credential}";
    }

    internal static string CreateFavorite(string nonce, int prefabId, bool favorite, string credential)
    {
        ValidateNonce(nonce);
        ValidateCredential(credential);
        if (prefabId == 0) throw new ArgumentOutOfRangeException(nameof(prefabId));
        return $"{Prefix}|F|{nonce}|{prefabId.ToString(CultureInfo.InvariantCulture)}|{(favorite ? 1 : 0)}|{credential}";
    }

    internal static string CreateSummon(string nonce, int prefabId, string credential)
    {
        ValidateNonce(nonce);
        ValidateCredential(credential);
        if (prefabId == 0) throw new ArgumentOutOfRangeException(nameof(prefabId));
        return $"{Prefix}|U|{nonce}|{prefabId.ToString(CultureInfo.InvariantCulture)}|{credential}";
    }

    internal static string CreateDismiss(string nonce, string credential)
    {
        ValidateNonce(nonce);
        ValidateCredential(credential);
        return $"{Prefix}|D|{nonce}|{credential}";
    }

    internal static bool TryReadFamiliarCommand(string message, out string nonce, out int? prefabId, out string credential)
    {
        nonce = credential = "";
        prefabId = null;
        if (message.Length > 100) return false;
        string[] fields = message.Split('|');
        if (fields.Length is not (4 or 5) || fields[0] != Prefix || !IsNonce(fields[2]) ||
            !IsCredential(fields[fields.Length - 1])) return false;
        if (fields[1] == "U" && fields.Length == 5)
        {
            if (!int.TryParse(fields[3], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int id) ||
                id == 0 || fields[3] != id.ToString(CultureInfo.InvariantCulture)) return false;
            prefabId = id;
        }
        else if (fields[1] != "D" || fields.Length != 4) return false;
        nonce = fields[2];
        credential = fields[fields.Length - 1];
        return true;
    }

    internal static string CreateFamiliarReceipt(string nonce, int? prefabId)
    {
        ValidateNonce(nonce);
        if (prefabId == 0) throw new ArgumentOutOfRangeException(nameof(prefabId));
        return $"{Prefix}|L|{nonce}|{(prefabId ?? 0).ToString(CultureInfo.InvariantCulture)}";
    }

    internal static string CreateFamiliarCooldown(int milliseconds)
    {
        if (milliseconds < 0 || milliseconds > MaximumFamiliarCooldownMilliseconds)
            throw new ArgumentOutOfRangeException(nameof(milliseconds));
        return FamiliarCooldownPrefix + milliseconds.ToString(CultureInfo.InvariantCulture);
    }

    internal static bool TryReadFamiliarCooldown(string message, out int milliseconds)
    {
        milliseconds = 0;
        if (!message.StartsWith(FamiliarCooldownPrefix, StringComparison.Ordinal)) return false;
        string value = message.Substring(FamiliarCooldownPrefix.Length);
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out milliseconds) &&
            milliseconds is >= 0 and <= MaximumFamiliarCooldownMilliseconds &&
            value == milliseconds.ToString(CultureInfo.InvariantCulture);
    }

    internal static bool TryReadFamiliarReceipt(string message, out string nonce, out int? prefabId)
    {
        nonce = "";
        prefabId = null;
        if (message.Length > 100) return false;
        string[] fields = message.Split('|');
        if (fields.Length != 4 || fields[0] != Prefix || fields[1] != "L" || !IsNonce(fields[2]) ||
            !int.TryParse(fields[3], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int id) ||
            fields[3] != id.ToString(CultureInfo.InvariantCulture))
            return false;
        nonce = fields[2];
        prefabId = id == 0 ? null : id;
        return true;
    }

    internal static string CreateFamiliarAvailabilityRequest(string nonce, string credential)
    {
        ValidateNonce(nonce);
        ValidateCredential(credential);
        return $"{Prefix}|A|{nonce}|{credential}";
    }

    internal static bool TryReadFamiliarAvailabilityRequest(string message, out string nonce, out string credential)
    {
        nonce = credential = "";
        if (message.Length > 100) return false;
        string[] fields = message.Split('|');
        if (fields.Length != 4 || fields[0] != Prefix || fields[1] != "A" ||
            !IsNonce(fields[2]) || !IsCredential(fields[3])) return false;
        nonce = fields[2];
        credential = fields[3];
        return true;
    }

    internal static string CreateFamiliarAvailability(string nonce, IReadOnlyCollection<int> prefabIds)
    {
        ValidateNonce(nonce);
        ArgumentNullException.ThrowIfNull(prefabIds);
        if (prefabIds.Count > MaximumFamiliarOffers || prefabIds.Contains(0) || prefabIds.Distinct().Count() != prefabIds.Count)
            throw new ArgumentException("Invalid familiar availability.", nameof(prefabIds));
        if (prefabIds.Count > 16)
        {
            byte[] bytes = new byte[prefabIds.Count * sizeof(int)];
            int offset = 0;
            foreach (int id in prefabIds.OrderBy(id => id))
            {
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset, sizeof(int)), id);
                offset += sizeof(int);
            }
            string frame = $"{Prefix}|W|{nonce}|{Convert.ToBase64String(bytes)}";
            if (frame.Length > 500) throw new InvalidOperationException("Familiar offer exceeds the chat message limit.");
            return frame;
        }
        string payload = prefabIds.Count == 0 ? "-" :
            string.Join(",", prefabIds.OrderBy(id => id).Select(id => id.ToString(CultureInfo.InvariantCulture)));
        return $"{Prefix}|V|{nonce}|{payload}";
    }

    internal static bool TryReadFamiliarAvailability(string message, out string nonce, out int[] prefabIds)
    {
        nonce = "";
        prefabIds = Array.Empty<int>();
        if (message.Length > 500) return false;
        string[] fields = message.Split('|');
        if (fields.Length != 4 || fields[0] != Prefix || !IsNonce(fields[2])) return false;
        if (fields[1] == "W")
        {
            Span<byte> bytes = stackalloc byte[MaximumFamiliarOffers * sizeof(int)];
            if (!Convert.TryFromBase64String(fields[3], bytes, out int length) ||
                length == 0 || length % sizeof(int) != 0 ||
                Convert.ToBase64String(bytes[..length]) != fields[3]) return false;
            var ids = new HashSet<int>();
            for (int offset = 0; offset < length; offset += sizeof(int))
            {
                int id = BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(offset, sizeof(int)));
                if (id == 0 || !ids.Add(id)) return false;
            }
            prefabIds = ids.ToArray();
            nonce = fields[2];
            return true;
        }
        if (fields[1] != "V") return false;
        if (fields[3] != "-")
        {
            string[] values = fields[3].Split(',');
            if (values.Length > 16) return false;
            var ids = new HashSet<int>();
            foreach (string value in values)
            {
                if (!int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int id) ||
                    id == 0 || value != id.ToString(CultureInfo.InvariantCulture) || !ids.Add(id))
                    return false;
            }
            prefabIds = ids.ToArray();
        }
        nonce = fields[2];
        return true;
    }

    internal static bool TryReadAction(string message, out string nonce, out CollectionAction action, out string credential)
    {
        nonce = "";
        action = default;
        credential = "";
        if (message.Length > 100) return false;
        string[] fields = message.Split('|');
        if ((fields.Length != 5 && fields.Length != 6) || fields[0] != Prefix || !IsNonce(fields[2]) ||
            !IsCredential(fields[fields.Length - 1]) ||
            !int.TryParse(fields[3], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int id) ||
            fields[3] != id.ToString(CultureInfo.InvariantCulture))
            return false;
        if (fields[1] == "S" && fields.Length == 5)
            action = new CollectionAction(CollectionActionKind.Select, id == 0 ? null : id, false);
        else if (fields[1] == "F" && fields.Length == 6 && id != 0 && (fields[4] == "0" || fields[4] == "1"))
            action = new CollectionAction(CollectionActionKind.Favorite, id, fields[4] == "1");
        else
            return false;
        nonce = fields[2];
        credential = fields[fields.Length - 1];
        return true;
    }

    internal static string CreateError(string nonce, string code)
    {
        ValidateNonce(nonce);
        if (code is not ("REJECTED" or "UNAVAILABLE" or "BUSY" or "FAILED" or "COOLDOWN"))
            throw new ArgumentException("Invalid collection error code.", nameof(code));
        return $"{Prefix}|E|{nonce}|{code}";
    }

    internal static bool TryReadError(string message, out string nonce, out string code)
    {
        nonce = code = "";
        string[] fields = message.Split('|');
        if (fields.Length != 4 || fields[0] != Prefix || fields[1] != "E" || !IsNonce(fields[2]) ||
            fields[3] is not ("REJECTED" or "UNAVAILABLE" or "BUSY" or "FAILED" or "COOLDOWN")) return false;
        nonce = fields[2];
        code = fields[3];
        return true;
    }

    internal static IReadOnlyList<string> CreateParts(
        string nonce, IEnumerable<CollectionItem> items, ProgressionView? progression = null)
    {
        ValidateNonce(nonce);
        if (progression.HasValue && !IsValidProgression(progression.Value))
            throw new ArgumentException("Invalid progression snapshot.", nameof(progression));
        string progress = progression.HasValue
            ? string.Join(",", new long[] { progression.Value.CharacterLevel, progression.Value.CharacterMaxLevel,
                progression.Value.CharacterExperience, progression.Value.CharacterRequiredExperience,
                progression.Value.ParagonLevel, progression.Value.ParagonMaxLevel,
                progression.Value.ParagonExperience, progression.Value.ParagonRequiredExperience }
                .Select(value => value.ToString(CultureInfo.InvariantCulture)))
            : "-";
        CollectionItem[] values = items.ToArray();
        if (values.Length > MaximumItems || values.Any(i => i.PrefabId == 0 ||
            (!i.Captured && i.Selected)) ||
            values.Select(i => i.PrefabId).Distinct().Count() != values.Length ||
            values.Count(i => i.Selected) > 1)
            throw new ArgumentException("Invalid collection snapshot.", nameof(items));

        int total = Math.Max(1, (values.Length + ItemsPerPart - 1) / ItemsPerPart);
        var result = new List<string>(total);
        for (int part = 0; part < total; part++)
        {
            string payload = string.Join(",", values.Skip(part * ItemsPerPart).Take(ItemsPerPart)
                .Select(i => $"{i.PrefabId.ToString(CultureInfo.InvariantCulture)}:{(i.Captured ? 1 : 0) | (i.Favorite ? 2 : 0) | (i.Selected ? 4 : 0)}"));
            string frame = $"{Prefix}|C|{nonce}|{part}|{total}|{payload}|{progress}";
            if (frame.Length > 500) throw new InvalidOperationException("Collection frame exceeds the chat message limit.");
            result.Add(frame);
        }
        return result;
    }

    internal static bool TryReadPart(string message, out string nonce, out int part, out int total,
        out CollectionItem[] items, out ProgressionView? progression)
    {
        nonce = "";
        part = total = 0;
        items = Array.Empty<CollectionItem>();
        progression = null;
        if (message.Length > 500) return false;
        string[] fields = message.Split('|');
        if (fields.Length != 7 || fields[0] != Prefix || fields[1] != "C" || !IsNonce(fields[2]) ||
            !int.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out part) ||
            !int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out total) ||
            total < 1 || total > MaximumParts || part < 0 || part >= total)
            return false;
        if (fields[6] != "-")
        {
            string[] values = fields[6].Split(',');
            if (values.Length != 8 ||
                !int.TryParse(values[0], NumberStyles.None, CultureInfo.InvariantCulture, out int characterLevel) ||
                !int.TryParse(values[1], NumberStyles.None, CultureInfo.InvariantCulture, out int characterMaxLevel) ||
                !long.TryParse(values[2], NumberStyles.None, CultureInfo.InvariantCulture, out long characterExperience) ||
                !long.TryParse(values[3], NumberStyles.None, CultureInfo.InvariantCulture, out long characterRequired) ||
                !int.TryParse(values[4], NumberStyles.None, CultureInfo.InvariantCulture, out int paragonLevel) ||
                !int.TryParse(values[5], NumberStyles.None, CultureInfo.InvariantCulture, out int paragonMaxLevel) ||
                !long.TryParse(values[6], NumberStyles.None, CultureInfo.InvariantCulture, out long paragonExperience) ||
                !long.TryParse(values[7], NumberStyles.None, CultureInfo.InvariantCulture, out long paragonRequired))
                return false;
            var view = new ProgressionView(characterLevel, characterMaxLevel, characterExperience, characterRequired,
                paragonLevel, paragonMaxLevel, paragonExperience, paragonRequired);
            if (!IsValidProgression(view)) return false;
            progression = view;
        }
        var result = new List<CollectionItem>();
        if (fields[5].Length != 0)
        {
            foreach (string value in fields[5].Split(','))
            {
                string[] item = value.Split(':');
                if (item.Length != 2 || !int.TryParse(item[0], NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out int id) || id == 0 ||
                    !int.TryParse(item[1], NumberStyles.None, CultureInfo.InvariantCulture, out int flags) ||
                    flags < 0 || flags > 7 || ((flags & 1) == 0 && (flags & 4) != 0))
                    return false;
                result.Add(new CollectionItem(id, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0));
                if (result.Count > ItemsPerPart) return false;
            }
        }
        nonce = fields[2];
        items = result.ToArray();
        return true;
    }

    internal static void ValidateNonce(string nonce)
    {
        if (!IsNonce(nonce)) throw new ArgumentException("Nonce must be 16 uppercase hexadecimal digits.", nameof(nonce));
    }

    internal static bool IsNonce(string? nonce) =>
        nonce is { Length: 16 } && nonce.All(c => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F'));

    private static void ValidateCredential(string credential)
    {
        if (!IsCredential(credential)) throw new ArgumentException("Credential must be 32 uppercase hexadecimal digits.", nameof(credential));
    }

    private static bool IsCredential(string? credential) =>
        credential is { Length: 32 } && credential.All(c => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F'));

    internal static bool IsValidProgression(ProgressionView view) =>
        view.CharacterMaxLevel is >= 1 and <= 10000 &&
        view.CharacterLevel >= 1 && view.CharacterLevel <= view.CharacterMaxLevel &&
        view.ParagonMaxLevel is >= 0 and <= 10000 &&
        view.ParagonLevel >= 0 && view.ParagonLevel <= view.ParagonMaxLevel &&
        ValidExperience(view.CharacterLevel, view.CharacterMaxLevel, view.CharacterExperience, view.CharacterRequiredExperience) &&
        ValidExperience(view.ParagonLevel, view.ParagonMaxLevel, view.ParagonExperience, view.ParagonRequiredExperience) &&
        (view.CharacterLevel == view.CharacterMaxLevel || (view.ParagonLevel == 0 && view.ParagonExperience == 0));

    private static bool ValidExperience(int level, int maxLevel, long experience, long required) =>
        level == maxLevel ? experience == 0 && required == 0
            : experience >= 0 && required > 0 && experience < required;
}

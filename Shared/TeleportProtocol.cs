using System.Globalization;
using System.Text;

namespace BloodAscendant.Shared;

internal enum TeleportActionKind { View, Save, Visibility, Delete, Travel }
internal sealed record TeleportAction(TeleportActionKind Kind, string Id = "", string Name = "", bool Visible = false);
internal sealed record TeleportItem(string Id, string Name, bool Visible, bool IsPublic = false);
internal sealed record TeleportSnapshot(int Limit, int CooldownSeconds, IReadOnlyList<TeleportItem> Items);
internal sealed record TeleportPart(string Nonce, int Index, int Total, int Limit, int CooldownSeconds, TeleportItem? Item);

internal static class TeleportProtocol
{
    internal const string Prefix = "[BloodAscendantTeleport:1]";
    internal const int MaximumPlaces = 100;
    internal const int MaximumSnapshotPlaces = MaximumPlaces * 2;
    // Older clients already suppress uncorrelated response-family messages.
    internal const string Invalidation = Prefix + "|R|PUBLIC-CHANGED";
    private static readonly UTF8Encoding Utf8 = new(false, true);
    internal static bool ValidId(string? value) => value is { Length: 32 } && Guid.TryParseExact(value, "N", out _) &&
        value == value.ToLowerInvariant();
    internal static bool ValidName(string? value) => value is { Length: >= 1 and <= 32 } && value == value.Trim() &&
        value.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '\'') && Utf8.GetByteCount(value) <= 64;
    private static bool Hex(string value, int length) =>
        value.Length == length && value.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F');
    private static bool Int(string value, out int number) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) &&
        value == number.ToString(CultureInfo.InvariantCulture);

    internal static string CreateRequest(string nonce, string credential, TeleportAction action)
    {
        if (!Hex(nonce, 16) || !Hex(credential, 32)) throw new ArgumentException("Invalid teleport envelope.");
        (string kind, string payload) = action.Kind switch
        {
            TeleportActionKind.View => ("Q", "-"),
            TeleportActionKind.Save when ValidName(action.Name) => ("S", Convert.ToBase64String(Utf8.GetBytes(action.Name))),
            TeleportActionKind.Visibility when ValidId(action.Id) => ("V", $"{action.Id}:{(action.Visible ? 1 : 0)}"),
            TeleportActionKind.Delete when ValidId(action.Id) => ("D", action.Id),
            TeleportActionKind.Travel when ValidId(action.Id) => ("T", action.Id),
            _ => throw new ArgumentException("Invalid teleport action.")
        };
        return $"{Prefix}|{kind}|{nonce}|{credential}|{payload}";
    }

    internal static bool TryReadRequest(string text, out string nonce, out string credential, out TeleportAction? action)
    {
        nonce = credential = "";
        action = null;
        if (text.Length > 240) return false;
        string[] fields = text.Split('|');
        if (fields.Length != 5 || fields[0] != Prefix || !Hex(fields[2], 16) || !Hex(fields[3], 32)) return false;
        if (fields[1] == "Q" && fields[4] == "-") action = new(TeleportActionKind.View);
        else if (fields[1] == "S" && TryName(fields[4], out string name)) action = new(TeleportActionKind.Save, Name: name);
        else if (fields[1] is "D" or "T" && ValidId(fields[4]))
            action = new(fields[1] == "D" ? TeleportActionKind.Delete : TeleportActionKind.Travel, fields[4]);
        else if (fields[1] == "V")
        {
            string[] item = fields[4].Split(':');
            if (item.Length != 2 || !ValidId(item[0]) || item[1] is not ("0" or "1")) return false;
            action = new(TeleportActionKind.Visibility, item[0], Visible: item[1] == "1");
        }
        else return false;
        nonce = fields[2];
        credential = fields[3];
        return true;
    }

    internal static IReadOnlyList<string> CreateParts(string nonce, TeleportSnapshot snapshot)
    {
        if (!Hex(nonce, 16) || !ValidSnapshot(snapshot)) throw new ArgumentException("Invalid teleport snapshot.");
        var frames = new List<string>();
        for (int i = 0; i <= snapshot.Items.Count; i++)
        {
            TeleportItem? item = i == 0 ? null : snapshot.Items[i - 1];
            string payload = item is null ? "-" : $"{item.Id}:{Convert.ToBase64String(Utf8.GetBytes(item.Name))}:{(item.Visible ? 1 : 0)}";
            if (item?.IsPublic == true) payload += ":P";
            frames.Add(FormattableString.Invariant($"{Prefix}|R|{nonce}|{i}|{snapshot.Items.Count + 1}|{snapshot.Limit}|{snapshot.CooldownSeconds}|{payload}"));
        }
        return frames;
    }

    internal static bool TryReadPart(string text, out TeleportPart? part)
    {
        part = null;
        if (text.Length > 300) return false;
        string[] f = text.Split('|');
        if (f.Length != 8 || f[0] != Prefix || f[1] != "R" || !Hex(f[2], 16) ||
            !Int(f[3], out int index) || !Int(f[4], out int total) || !Int(f[5], out int limit) ||
            !Int(f[6], out int cooldown) || total is < 1 or > MaximumSnapshotPlaces + 1 ||
            index < 0 || index >= total || limit is < 0 or > MaximumPlaces || cooldown is < 0 or > 86400) return false;
        TeleportItem? item = null;
        if (index == 0)
        {
            if (f[7] != "-") return false;
        }
        else
        {
            string[] values = f[7].Split(':');
            if (values.Length is not (3 or 4) || values.Length == 4 && values[3] != "P" ||
                !ValidId(values[0]) || !TryName(values[1], out string name) ||
                values[2] is not ("0" or "1")) return false;
            item = new(values[0], name, values[2] == "1", values.Length == 4);
        }
        part = new(f[2], index, total, limit, cooldown, item);
        return true;
    }

    internal static bool ValidSnapshot(TeleportSnapshot snapshot) =>
        snapshot.Limit is >= 0 and <= MaximumPlaces && snapshot.CooldownSeconds is >= 0 and <= 86400 &&
        snapshot.Items.Count <= MaximumSnapshotPlaces &&
        snapshot.Items.Count(item => item.IsPublic) <= MaximumPlaces &&
        snapshot.Items.Count(item => !item.IsPublic) <= MaximumPlaces &&
        snapshot.Items.All(item => ValidId(item.Id) && ValidName(item.Name)) &&
        snapshot.Items.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() == snapshot.Items.Count &&
        snapshot.Items.Select(item => (item.IsPublic ? "public:" : "personal:") + item.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count() == snapshot.Items.Count;

    private static bool TryName(string encoded, out string name)
    {
        name = "";
        try
        {
            byte[] bytes = Convert.FromBase64String(encoded);
            name = Utf8.GetString(bytes);
            return Convert.ToBase64String(bytes) == encoded && ValidName(name);
        }
        catch (Exception exception) when (exception is FormatException or DecoderFallbackException) { return false; }
    }

    private static bool ErrorCode(string code) => code is "BUSY" or "FAILED" or "UNAVAILABLE" or "LIMIT" or
        "DUPLICATE" or "MISSING" or "COOLDOWN" or "COMBAT" or "DEAD" or "BLOCKED" or "FORBIDDEN";
    internal static string CreateError(string nonce, string code)
    {
        if (!Hex(nonce, 16) || !ErrorCode(code)) throw new ArgumentException("Invalid teleport error.");
        return $"{Prefix}|X|{nonce}|{code}";
    }
    internal static bool TryReadError(string text, out string nonce, out string code)
    {
        nonce = code = "";
        if (text.Length > 100) return false;
        string[] f = text.Split('|');
        if (f.Length != 4 || f[0] != Prefix || f[1] != "X" || !Hex(f[2], 16) || !ErrorCode(f[3])) return false;
        nonce = f[2];
        code = f[3];
        return true;
    }
}

internal sealed class TeleportAssembler
{
    private readonly string _nonce;
    private readonly Dictionary<int, (string Frame, TeleportPart Part)> _parts = new();
    private TeleportPart? _header;
    internal TeleportAssembler(string nonce) => _nonce = nonce;
    internal bool TryAdd(string frame, out TeleportSnapshot? snapshot)
    {
        snapshot = null;
        if (!frame.StartsWith(TeleportProtocol.Prefix + "|R|" + _nonce + "|", StringComparison.Ordinal)) return false;
        if (!TeleportProtocol.TryReadPart(frame, out TeleportPart? part) || part is null)
            throw new InvalidDataException("Malformed teleport response.");
        if (_header is not null && (_header.Total != part.Total || _header.Limit != part.Limit ||
            _header.CooldownSeconds != part.CooldownSeconds)) throw new InvalidDataException("Teleport response changed while loading.");
        _header ??= part;
        if (_parts.TryGetValue(part.Index, out var previous) && previous.Frame != frame)
            throw new InvalidDataException("Conflicting teleport response part.");
        _parts[part.Index] = (frame, part);
        if (_parts.Count != part.Total) return false;
        var items = Enumerable.Range(1, part.Total - 1).Select(index => _parts[index].Part.Item
            ?? throw new InvalidDataException("Missing teleport destination.")).ToArray();
        snapshot = new(part.Limit, part.CooldownSeconds, items);
        if (!TeleportProtocol.ValidSnapshot(snapshot)) throw new InvalidDataException("Invalid teleport destination list.");
        return true;
    }
}

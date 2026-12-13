using System.Globalization;

namespace BloodAscendant.Shared;

internal sealed record ShardBossView(int PrefabId, int Level, int HealthMultiplierBasisPoints,
    int MovementMultiplierBasisPoints)
{
    internal string Summary => $"HP x{(HealthMultiplierBasisPoints / 10000d).ToString("0.##", CultureInfo.InvariantCulture)} | " +
        $"Movement x{(MovementMultiplierBasisPoints / 10000d).ToString("0.##", CultureInfo.InvariantCulture)}";
}

internal static class ShardBossProtocol
{
    internal const string Prefix = "[BA_SHARD1]";
    internal const string EnabledAnnouncement = Prefix + "|ENABLED";
    internal const string ResponsePrefix = Prefix + "|R|";
    internal const int MaximumLength = 500;

    internal static string CreateRequest(string nonce)
    { CollectionProtocol.ValidateNonce(nonce); return Prefix + "|Q|" + nonce; }

    internal static bool TryReadRequest(string text, out string nonce)
    {
        nonce = "";
        if (!text.StartsWith(Prefix + "|Q|", StringComparison.Ordinal)) return false;
        string value = text.Substring((Prefix + "|Q|").Length);
        if (!CollectionProtocol.IsNonce(value)) return false;
        nonce = value;
        return true;
    }

    internal static string CreateResponse(string nonce, IReadOnlyList<ShardBossView> bosses)
    {
        CollectionProtocol.ValidateNonce(nonce);
        if (!Valid(bosses)) throw new ArgumentException("Invalid shard-boss menu settings.", nameof(bosses));
        string payload = string.Join(";", bosses.Select(boss => string.Join(",",
            new[] { boss.PrefabId, boss.Level, boss.HealthMultiplierBasisPoints, boss.MovementMultiplierBasisPoints }
                .Select(value => value.ToString(CultureInfo.InvariantCulture)))));
        return ResponsePrefix + nonce + "|" + payload;
    }

    internal static bool TryReadResponse(string text, out string nonce, out IReadOnlyList<ShardBossView> bosses)
    {
        nonce = "";
        bosses = Array.Empty<ShardBossView>();
        if (text.Length > MaximumLength || !text.StartsWith(ResponsePrefix, StringComparison.Ordinal)) return false;
        string[] fields = text.Substring(ResponsePrefix.Length).Split('|');
        if (fields.Length != 2 || !CollectionProtocol.IsNonce(fields[0])) return false;
        var parsed = new List<ShardBossView>();
        if (fields[1].Length != 0)
            foreach (string item in fields[1].Split(';'))
            {
                string[] values = item.Split(',');
                var numbers = new int[4];
                if (values.Length != 4) return false;
                for (int i = 0; i < 4; i++)
                    if (!int.TryParse(values[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out numbers[i]) ||
                        numbers[i].ToString(CultureInfo.InvariantCulture) != values[i]) return false;
                parsed.Add(new(numbers[0], numbers[1], numbers[2], numbers[3]));
            }
        if (!Valid(parsed)) return false;
        nonce = fields[0];
        bosses = parsed;
        return true;
    }

    private static bool Valid(IReadOnlyList<ShardBossView> bosses) =>
        bosses.Count <= 5 && bosses.Select(boss => boss.PrefabId).Distinct().Count() == bosses.Count &&
        bosses.All(boss => boss.PrefabId != 0 && boss.Level is >= 0 and <= 255 &&
            boss.HealthMultiplierBasisPoints is >= 10000 and <= 100000 &&
            boss.MovementMultiplierBasisPoints is >= 10000 and <= 30000);
}

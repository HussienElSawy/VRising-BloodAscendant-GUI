using System.Globalization;

namespace BloodAscendant.Shared;

internal enum BoardActionKind { View, Allocate, Respec, Refund, SelectSkill, ClearSkill, TestSkill }
internal readonly record struct BoardAction(BoardActionKind Kind, int? NodeId, int Page, int Points = 1,
    int SkillId = 0, BoardSkillSide? SkillSide = null);
internal enum BoardStatView
{
    MaximumHealth, PhysicalPower, SpellPower, AttackSpeed, MovementSpeed,
    DamageReduction, SpellResistance, PhysicalResistance, SpellCooldownReduction,
    WeaponCooldownReduction, UltimatePower, UltimateCooldownReduction,
    PhysicalCritChance, PhysicalCritDamage, SpellCritChance, SpellCritDamage,
    FlatMaximumHealth, FlatPhysicalPower, FlatSpellPower, FlatMovementSpeed,
    PhysicalCrit, SpellCrit, PhysicalPowerAndSpeed, SpellPowerAndSpeed, HealthAndReduction, Resistances
}
internal readonly record struct BoardNodeView(
    int Id, int Lane, int Rank, BoardStatView Stat, int BonusBasisPoints, int PointCost, bool Allocated, bool CanAllocate,
    int Points = 0, int RefundablePoints = 0);
internal sealed record BoardSnapshotView(
    IReadOnlyList<BoardNodeView> Nodes, int Page, int PageCount, int TotalNodes,
    int SpentPoints, int AvailablePoints, bool RespecAvailable, bool EffectsApplied,
    int OffensiveSkillId = 0, int DefensiveSkillId = 0, bool SkillTestAvailable = false,
    string SkillTestError = "UNSUPPORTED_TEST", int PassiveSkillMask = 0);

internal static class BoardStatEffects
{
    internal static bool IsPaired(BoardStatView stat) => stat is >= BoardStatView.PhysicalCrit and <= BoardStatView.Resistances;

    internal static IReadOnlyList<(BoardStatView Stat, int BasisPoints)> Expand(BoardStatView stat, int amount) => stat switch
    {
        BoardStatView.PhysicalCrit => new[] { (BoardStatView.PhysicalCritChance, amount), (BoardStatView.PhysicalCritDamage, checked(amount * 3)) },
        BoardStatView.SpellCrit => new[] { (BoardStatView.SpellCritChance, amount), (BoardStatView.SpellCritDamage, checked(amount * 3)) },
        BoardStatView.PhysicalPowerAndSpeed => new[] { (BoardStatView.FlatPhysicalPower, checked(amount * 100)), (BoardStatView.FlatMovementSpeed, checked(amount * 10)) },
        BoardStatView.SpellPowerAndSpeed => new[] { (BoardStatView.FlatSpellPower, checked(amount * 100)), (BoardStatView.FlatMovementSpeed, checked(amount * 10)) },
        BoardStatView.HealthAndReduction => new[] { (BoardStatView.FlatMaximumHealth, checked(amount * 1000)), (BoardStatView.DamageReduction, amount) },
        BoardStatView.Resistances => new[] { (BoardStatView.SpellResistance, amount), (BoardStatView.PhysicalResistance, amount) },
        _ => new[] { (stat, amount) }
    };
}

internal static class BoardProtocol
{
    internal const string Prefix = "[BloodAscendantBoard:9]";
    internal const string EnabledAnnouncement = "[Blood Ascendant] Experimental passive board synchronization v9 enabled.";
    internal const int MaximumNodes = 10000;
    internal const int PageSize = 24;
    private const int ItemsPerPart = 8;
    private static bool Hex(string? value, int length) =>
        value is not null && value.Length == length && value.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F');
    private static bool Number(string value, out int result) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result) &&
        value == result.ToString(CultureInfo.InvariantCulture);
    private static bool ValidPage(int page) => page >= 0 && page < (MaximumNodes + PageSize - 1) / PageSize;
    private static void Validate(string nonce, string credential, int page)
    {
        if (!Hex(nonce, 16) || !Hex(credential, 32) || !ValidPage(page))
            throw new ArgumentException("Invalid board request envelope.");
    }

    internal static string CreateCredential(string credential)
    {
        if (!Hex(credential, 32)) throw new ArgumentException("Invalid board credential.", nameof(credential));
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
        Validate(nonce, credential, page);
        return $"{Prefix}|Q|{nonce}|{page.ToString(CultureInfo.InvariantCulture)}|{credential}";
    }

    internal static string CreateAllocate(string nonce, int nodeId, int page, string credential, int points = 1)
    {
        Validate(nonce, credential, page);
        if (nodeId < 1 || nodeId > MaximumNodes) throw new ArgumentOutOfRangeException(nameof(nodeId));
        if (points is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(points));
        return $"{Prefix}|A|{nonce}|{nodeId.ToString(CultureInfo.InvariantCulture)}|{points.ToString(CultureInfo.InvariantCulture)}|{page.ToString(CultureInfo.InvariantCulture)}|{credential}";
    }

    internal static string CreateRespec(string nonce, int page, string credential)
    {
        Validate(nonce, credential, page);
        return $"{Prefix}|R|{nonce}|{page.ToString(CultureInfo.InvariantCulture)}|{credential}";
    }

    internal static string CreateRefund(string nonce, int nodeId, int points, int page, string credential)
    {
        Validate(nonce, credential, page);
        if (nodeId < 1 || nodeId > MaximumNodes) throw new ArgumentOutOfRangeException(nameof(nodeId));
        if (points is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(points));
        return $"{Prefix}|F|{nonce}|{nodeId.ToString(CultureInfo.InvariantCulture)}|{points.ToString(CultureInfo.InvariantCulture)}|{page.ToString(CultureInfo.InvariantCulture)}|{credential}";
    }

    internal static string CreateSelectSkill(string nonce, int skillId, int page, string credential) =>
        CreateSkillRequest("S", nonce, skillId, page, credential);

    internal static string CreateTestSkill(string nonce, int skillId, int page, string credential) =>
        CreateSkillRequest("T", nonce, skillId, page, credential);

    private static string CreateSkillRequest(string kind, string nonce, int skillId, int page, string credential)
    {
        Validate(nonce, credential, page);
        BoardSkillCatalog.Get(skillId);
        return $"{Prefix}|{kind}|{nonce}|{skillId.ToString(CultureInfo.InvariantCulture)}|{page.ToString(CultureInfo.InvariantCulture)}|{credential}";
    }

    internal static string CreateClearSkill(string nonce, BoardSkillSide side, int page, string credential)
    {
        Validate(nonce, credential, page);
        BoardSkillCatalog.SocketNode(side);
        return $"{Prefix}|C|{nonce}|{((int)side).ToString(CultureInfo.InvariantCulture)}|{page.ToString(CultureInfo.InvariantCulture)}|{credential}";
    }

    internal static bool TryReadRequest(string message, out string nonce, out BoardAction action, out string credential)
    {
        nonce = credential = "";
        action = default;
        if (message.Length > 110) return false;
        string[] fields = message.Split('|');
        if (fields.Length is not (5 or 6 or 7) || fields[0] != Prefix || !Hex(fields[2], 16) ||
            !Hex(fields[^1], 32) || !Number(fields[^2], out int page) || !ValidPage(page)) return false;
        if (fields[1] == "A" && fields.Length == 7 && Number(fields[3], out int id) && id is >= 1 and <= MaximumNodes &&
            Number(fields[4], out int allocatedPoints) && allocatedPoints is >= 1 and <= 10)
            action = new BoardAction(BoardActionKind.Allocate, id, page, allocatedPoints);
        else if (fields[1] == "F" && fields.Length == 7 && Number(fields[3], out int refundId) &&
            refundId is >= 1 and <= MaximumNodes && Number(fields[4], out int points) && points is >= 1 and <= 10)
            action = new BoardAction(BoardActionKind.Refund, refundId, page, points);
        else if (fields.Length == 5 && fields[1] is "Q" or "R")
            action = new BoardAction(fields[1] == "Q" ? BoardActionKind.View : BoardActionKind.Respec, null, page);
        else if (fields.Length == 6 && fields[1] is "S" or "T" &&
            Number(fields[3], out int skillId) && BoardSkillCatalog.IsAvailable(skillId))
            action = new BoardAction(fields[1] == "S" ? BoardActionKind.SelectSkill : BoardActionKind.TestSkill,
                null, page, SkillId: skillId);
        else if (fields.Length == 6 && fields[1] == "C" && Number(fields[3], out int side) && side is 0 or 1)
            action = new BoardAction(BoardActionKind.ClearSkill, null, page, SkillSide: (BoardSkillSide)side);
        else return false;
        nonce = fields[2];
        credential = fields[^1];
        return true;
    }

    internal static string CreateError(string nonce, string code)
    {
        if (!Hex(nonce, 16) || code is not ("REJECTED" or "UNAVAILABLE" or "BUSY" or "FAILED" or "UNSUPPORTED_TEST"))
            throw new ArgumentException("Invalid board error.");
        return $"{Prefix}|E|{nonce}|{code}";
    }

    internal static bool TryReadError(string message, out string nonce, out string code)
    {
        nonce = code = "";
        if (message.Length > 80) return false;
        string[] fields = message.Split('|');
        if (fields.Length != 4 || fields[0] != Prefix || fields[1] != "E" || !Hex(fields[2], 16) ||
            fields[3] is not ("REJECTED" or "UNAVAILABLE" or "BUSY" or "FAILED" or "UNSUPPORTED_TEST")) return false;
        nonce = fields[2];
        code = fields[3];
        return true;
    }

    internal static IReadOnlyList<string> CreateParts(string nonce, BoardSnapshotView snapshot)
    {
        if (!Hex(nonce, 16) || !ValidSnapshot(snapshot)) throw new ArgumentException("Invalid board snapshot.");
        int total = Math.Max(1, (snapshot.Nodes.Count + ItemsPerPart - 1) / ItemsPerPart);
        var frames = new List<string>(total);
        for (int part = 0; part < total; part++)
        {
            string payload = string.Join(",", snapshot.Nodes.Skip(part * ItemsPerPart).Take(ItemsPerPart).Select(n =>
                string.Join(":", new[] { n.Id, n.Lane, n.Rank, (int)n.Stat, n.BonusBasisPoints, n.PointCost,
                    n.Allocated ? 1 : 0, n.CanAllocate ? 1 : 0, n.Points, n.RefundablePoints }.Select(v => v.ToString(CultureInfo.InvariantCulture)))));
            string header = string.Join("|", new[] { part, total, snapshot.Page, snapshot.PageCount, snapshot.TotalNodes,
                snapshot.SpentPoints, snapshot.AvailablePoints, snapshot.RespecAvailable ? 1 : 0,
                snapshot.EffectsApplied ? 1 : 0 }.Select(v => v.ToString(CultureInfo.InvariantCulture)));
            string skills = string.Join("|", snapshot.OffensiveSkillId.ToString(CultureInfo.InvariantCulture),
                snapshot.DefensiveSkillId.ToString(CultureInfo.InvariantCulture), snapshot.SkillTestAvailable ? "1" : "0",
                snapshot.SkillTestError, snapshot.PassiveSkillMask.ToString(CultureInfo.InvariantCulture));
            string frame = $"{Prefix}|B|{nonce}|{header}|{skills}|{payload}";
            if (frame.Length > 500) throw new InvalidOperationException("Board frame exceeds the chat limit.");
            frames.Add(frame);
        }
        return frames;
    }

    internal static bool TryReadPart(string message, out string nonce, out int part, out int total, out BoardSnapshotView? snapshot)
    {
        nonce = "";
        part = total = 0;
        snapshot = null;
        if (message.Length > 500) return false;
        string[] fields = message.Split('|');
        if (fields.Length != 18 || fields[0] != Prefix || fields[1] != "B" || !Hex(fields[2], 16)) return false;
        var values = new int[9];
        for (int i = 0; i < values.Length; i++) if (!Number(fields[i + 3], out values[i])) return false;
        part = values[0];
        total = values[1];
        if (total is < 1 or > 3 || part < 0 || part >= total || values[7] > 1 || values[8] > 1) return false;
        var nodes = new List<BoardNodeView>();
        if (!Number(fields[12], out int offense) || !Number(fields[13], out int defense) ||
            !Number(fields[14], out int testAvailable) || testAvailable > 1 ||
            !Number(fields[16], out int passiveMask)) return false;
        string testError = fields[15];
        foreach (string item in fields[^1].Split(','))
        {
            string[] data = item.Split(':');
            if (data.Length != 10 || nodes.Count >= ItemsPerPart) return false;
            var numbers = new int[10];
            for (int i = 0; i < numbers.Length; i++) if (!Number(data[i], out numbers[i])) return false;
            if (numbers[6] > 1 || numbers[7] > 1) return false;
            nodes.Add(new BoardNodeView(numbers[0], numbers[1], numbers[2], (BoardStatView)numbers[3],
                numbers[4], numbers[5], numbers[6] == 1, numbers[7] == 1, numbers[8], numbers[9]));
        }
        var candidate = new BoardSnapshotView(nodes, values[2], values[3], values[4], values[5], values[6],
            values[7] == 1, values[8] == 1, offense, defense, testAvailable == 1, testError, passiveMask);
        if (!ValidHeader(candidate) || nodes.Any(n => !ValidNode(n, candidate)) ||
            nodes.Select(n => n.Id).Distinct().Count() != nodes.Count) return false;
        nonce = fields[2];
        snapshot = candidate;
        return true;
    }

    internal static bool ValidSnapshot(BoardSnapshotView? snapshot) =>
        snapshot is not null && ValidHeader(snapshot) &&
        snapshot.Nodes.Count == Math.Min(PageSize, snapshot.TotalNodes - snapshot.Page * PageSize) &&
        snapshot.Nodes.All(n => ValidNode(n, snapshot)) &&
        snapshot.Nodes.Sum(n => (long)n.PointCost * n.Points) <= snapshot.SpentPoints &&
        snapshot.Nodes.Select(n => n.Id).Distinct().Count() == snapshot.Nodes.Count;

    private static bool ValidHeader(BoardSnapshotView snapshot) =>
        snapshot.TotalNodes is >= 1 and <= MaximumNodes &&
        snapshot.PageCount == (snapshot.TotalNodes + PageSize - 1) / PageSize &&
        snapshot.Page >= 0 && snapshot.Page < snapshot.PageCount &&
        snapshot.SpentPoints >= 0 && snapshot.AvailablePoints >= 0 &&
        (long)snapshot.SpentPoints + snapshot.AvailablePoints <= MaximumNodes &&
        (snapshot.OffensiveSkillId == 0 || BoardSkillCatalog.IsAvailable(snapshot.OffensiveSkillId, BoardSkillSide.Offensive)) &&
        (snapshot.DefensiveSkillId == 0 || BoardSkillCatalog.IsAvailable(snapshot.DefensiveSkillId, BoardSkillSide.Defensive)) &&
        !snapshot.SkillTestAvailable && snapshot.SkillTestError == "UNSUPPORTED_TEST" &&
        snapshot.PassiveSkillMask is >= 0 and <= BoardSkillCatalog.MaximumSkillMask;

    private static bool ValidNode(BoardNodeView n, BoardSnapshotView snapshot) =>
        n.Id > snapshot.Page * PageSize && n.Id <= Math.Min((snapshot.Page + 1) * PageSize, snapshot.TotalNodes) &&
        n.Lane is >= 0 and <= 4 && n.Rank is >= 1 and <= 2000 && Enum.IsDefined(typeof(BoardStatView), n.Stat) &&
        n.BonusBasisPoints is >= 0 and <= 10000 && n.PointCost is >= 1 and <= MaximumNodes &&
        n.Points is >= 0 and <= 10 && n.Allocated == (n.Points > 0) &&
        n.RefundablePoints >= 0 && n.RefundablePoints <= n.Points &&
        (!n.CanAllocate || n.Points < 10 && n.PointCost <= snapshot.AvailablePoints);
}

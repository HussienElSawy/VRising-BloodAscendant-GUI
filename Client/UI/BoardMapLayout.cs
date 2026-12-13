using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal readonly record struct BoardMapEdge(int First, int Second);
internal readonly record struct BoardMapPoint(float X, float Y);
internal enum BoardGridNodeKind { Normal, PowerfulStat, ExtraSkill }

internal static class BoardMapLayout
{
    internal const int Lanes = 5;
    internal const int RanksPerStrip = 20;
    private const float StepX = 105, StepY = 72, StripGap = 80, PaddingX = 50, PaddingY = 90;

    internal static BoardMapPoint Position(int id)
    {
        if (id < 1 || id > BoardMapAssembler.MaximumMapNodes) throw new ArgumentOutOfRangeException(nameof(id));
        int rank = (id - 1) / Lanes;
        int strip = rank / RanksPerStrip;
        int row = rank % RanksPerStrip;
        if (strip % 2 != 0) row = RanksPerStrip - 1 - row;
        return new BoardMapPoint(PaddingX + strip * (Lanes * StepX + StripGap) + (id - 1) % Lanes * StepX,
            PaddingY + row * StepY);
    }

    internal static BoardMapPoint Position(int id, int count)
    {
        if (count != 50) return Position(id);
        if (id < 1 || id > 50) throw new ArgumentOutOfRangeException(nameof(id));
        int index = (id - 1) % 25;
        int column = index % 5 + (id > 25 ? 6 : 0);
        return new BoardMapPoint(48 + column * 72, 48 + (4 - index / 5) * 72);
    }

    internal static BoardMapPoint GlyphPosition => new(408, 192);

    internal static bool IsPathOpen(int firstPoints, int secondPoints, bool ranked, int firstId = 0, int secondId = 0) =>
        firstPoints >= (ranked && !BoardSkillCatalog.IsSocketNode(firstId) ? 5 : 1) ||
        secondPoints >= (ranked && !BoardSkillCatalog.IsSocketNode(secondId) ? 5 : 1) ||
        (firstPoints > 0 && secondPoints > 0);

    internal static BoardGridNodeKind NodeKind(int id)
    {
        if (id < 1 || id > 50) throw new ArgumentOutOfRangeException(nameof(id));
        int index = (id - 1) % 25;
        if (index == 12) return BoardGridNodeKind.ExtraSkill;
        int row = index / 5, column = index % 5;
        return (row is 0 or 4) && (column is 0 or 4)
            ? BoardGridNodeKind.PowerfulStat : BoardGridNodeKind.Normal;
    }

    internal static BoardMapPoint[] Route(BoardMapEdge edge)
    {
        BoardMapPoint first = Position(edge.First), second = Position(edge.Second);
        int firstStrip = (edge.First - 1) / Lanes / RanksPerStrip;
        int secondStrip = (edge.Second - 1) / Lanes / RanksPerStrip;
        if (firstStrip == secondStrip) return new[] { first, second };
        if (secondStrip != firstStrip + 1 || edge.Second - edge.First != Lanes)
            throw new ArgumentException("Invalid board strip connection.", nameof(edge));
        int lane = (edge.First - 1) % Lanes;
        float offset = 25 + lane * 10;
        float y = first.Y + (firstStrip % 2 == 0 ? offset : -offset);
        return new[] { first, new BoardMapPoint(first.X, y), new BoardMapPoint(second.X, y), second };
    }

    internal static BoardMapPoint[] Route(BoardMapEdge edge, int count) =>
        count == 50 ? new[] { Position(edge.First, count), Position(edge.Second, count) } : Route(edge);

    internal static BoardMapPoint Size(int nodeCount)
    {
        if (nodeCount < 1 || nodeCount > BoardMapAssembler.MaximumMapNodes)
            throw new ArgumentOutOfRangeException(nameof(nodeCount));
        if (nodeCount == 50) return new BoardMapPoint(816, 384);
        int strips = ((nodeCount - 1) / Lanes) / RanksPerStrip + 1;
        int rows = Math.Min(RanksPerStrip, (nodeCount - 1) / Lanes + 1);
        return new BoardMapPoint(2 * PaddingX + (strips - 1) * (Lanes * StepX + StripGap) + (Lanes - 1) * StepX,
            2 * PaddingY + (rows - 1) * StepY);
    }

    internal static IReadOnlyList<BoardMapEdge> Connections(int nodeCount)
    {
        if (nodeCount < 1 || nodeCount > BoardMapAssembler.MaximumMapNodes)
            throw new ArgumentOutOfRangeException(nameof(nodeCount));
        var result = new List<BoardMapEdge>();
        for (int id = 1; id <= nodeCount; id++)
        {
            int index = nodeCount == 50 ? (id - 1) % 25 : id - 1;
            if (index >= Lanes) result.Add(new BoardMapEdge(id - Lanes, id));
            if (index % Lanes != 0) result.Add(new BoardMapEdge(id - 1, id));
        }
        return result.AsReadOnly();
    }
}

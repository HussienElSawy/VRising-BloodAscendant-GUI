using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal sealed class BoardMapAssembler
{
    internal const int MaximumMapNodes = 300;
    private readonly List<BoardNodeView> _nodes = new();
    private BoardSnapshotView? _first;

    internal int NextPage => _first is null ? 0 : _nodes.Count / BoardProtocol.PageSize;

    internal bool TryAdd(BoardSnapshotView page, out BoardSnapshotView? board)
    {
        board = null;
        if (!BoardProtocol.ValidSnapshot(page) || page.TotalNodes > MaximumMapNodes ||
            page.Page != NextPage || page.Nodes.Any(node =>
                node.Lane != (node.Id - 1) % 5 || node.Rank != (node.Id - 1) / 5 + 1))
            throw new InvalidDataException("Invalid or out-of-order board page.");
        if (_first is null) _first = page;
        else if (page.TotalNodes != _first.TotalNodes || page.PageCount != _first.PageCount ||
            page.SpentPoints != _first.SpentPoints || page.AvailablePoints != _first.AvailablePoints ||
            page.RespecAvailable != _first.RespecAvailable ||
            page.OffensiveSkillId != _first.OffensiveSkillId || page.DefensiveSkillId != _first.DefensiveSkillId)
            throw new InvalidDataException("Board changed while loading; refresh to try again.");
        _nodes.AddRange(page.Nodes.OrderBy(node => node.Id));
        if (_nodes.Count < page.TotalNodes) return false;
        if (_nodes.Count != page.TotalNodes || _nodes.Select(node => node.Id).Distinct().Count() != _nodes.Count ||
            _nodes.Sum(node => (long)node.PointCost * node.Points) > page.SpentPoints)
            throw new InvalidDataException("Incomplete or duplicate board nodes.");
        // Native effects can settle between pages; report their latest status.
        board = new BoardSnapshotView(Array.AsReadOnly(_nodes.ToArray()), 0, 1, page.TotalNodes,
            page.SpentPoints, page.AvailablePoints, page.RespecAvailable, page.EffectsApplied,
            page.OffensiveSkillId, page.DefensiveSkillId, page.SkillTestAvailable, page.SkillTestError, page.PassiveSkillMask);
        return true;
    }
}

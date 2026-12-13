using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal sealed class BoardInspection
{
    private BoardSnapshotView? _snapshot;
    private BoardNodeView _node;
    private bool _reset;
    internal int DraftPoints { get; private set; }
    internal bool Saving { get; private set; }

    internal bool Select(BoardSnapshotView? snapshot, int index, bool pending)
    {
        if (pending || snapshot is null || index < 0 || index >= snapshot.Nodes.Count) return false;
        _snapshot = snapshot;
        _node = snapshot.Nodes[index];
        _reset = false;
        DraftPoints = _node.Points;
        Saving = false;
        return true;
    }

    internal bool TryGet(BoardSnapshotView? snapshot, out BoardNodeView node)
    {
        node = _node;
        return !_reset && snapshot is not null && ReferenceEquals(snapshot, _snapshot) &&
            snapshot.Nodes.Any(candidate => candidate == _node);
    }

    internal bool SelectReset(BoardSnapshotView? snapshot, bool pending)
    {
        if (pending || snapshot?.RespecAvailable != true) return false;
        Clear();
        _snapshot = snapshot;
        _reset = true;
        return true;
    }

    internal bool IsReset(BoardSnapshotView? snapshot) =>
        _reset && snapshot?.RespecAvailable == true && ReferenceEquals(snapshot, _snapshot);

    internal bool TryTakeReset(BoardSnapshotView? snapshot, bool canRequest)
    {
        if (!canRequest || !IsReset(snapshot)) return false;
        Clear();
        return true;
    }

    internal static int MaximumRank(BoardSnapshotView snapshot, int nodeId) =>
        snapshot.TotalNodes == 50 && !BoardSkillCatalog.IsSocketNode(nodeId) ? 10 : 1;

    internal bool CanChange(BoardSnapshotView? snapshot, int delta, bool canRequest)
    {
        if (!canRequest || Saving || delta is not (1 or -1) || !TryGet(snapshot, out var node)) return false;
        int next = DraftPoints + delta;
        int maximum = node.Points + (node.CanAllocate
            ? Math.Min(MaximumRank(snapshot!, node.Id) - node.Points, snapshot!.AvailablePoints / node.PointCost) : 0);
        return next >= node.Points - node.RefundablePoints && next <= maximum;
    }

    internal bool Change(BoardSnapshotView? snapshot, int delta, bool canRequest)
    {
        if (!CanChange(snapshot, delta, canRequest)) return false;
        DraftPoints += delta;
        return true;
    }

    internal bool TryBeginSave(BoardSnapshotView? snapshot, bool canRequest, out BoardNodeView node, out int delta)
    {
        delta = DraftPoints - _node.Points;
        if (!TryGet(snapshot, out node) || !canRequest || Saving || delta == 0) return false;
        Saving = true;
        return true;
    }

    internal void Clear()
    {
        _snapshot = null;
        _node = default;
        _reset = false;
        DraftPoints = 0;
        Saving = false;
    }
}

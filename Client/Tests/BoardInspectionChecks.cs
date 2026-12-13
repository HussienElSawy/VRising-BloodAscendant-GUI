using BloodAscendant.Client.UI;
using BloodAscendant.Shared;

internal static class BoardInspectionChecks
{
    internal static void Run()
    {
        var node = new BoardNodeView(15, 4, 3, BoardStatView.PhysicalPower, 35, 1, true, true, 4, 2);
        var snapshot = new BoardSnapshotView(new[] { node }, 0, 3, 50, 4, 3, true, false);
        var inspection = new BoardInspection();
        Check(!inspection.Select(null, 0, false) && !inspection.Select(snapshot, -1, false) &&
            !inspection.Select(snapshot, 1, false) && !inspection.Select(snapshot, 0, true),
            "invalid and pending selections are rejected");
        Check(inspection.Select(snapshot, 0, false) && inspection.DraftPoints == 4 &&
            !inspection.TryBeginSave(snapshot, true, out _, out _),
            "opening an editor starts at the saved rank and cannot save an unchanged draft");
        Check(inspection.Change(snapshot, 1, true) && inspection.Change(snapshot, 1, true) &&
            inspection.Change(snapshot, 1, true) && !inspection.Change(snapshot, 1, true) &&
            inspection.DraftPoints == 7 && snapshot.Nodes[0].Points == 4 && snapshot.AvailablePoints == 3,
            "draft increases stop at the available budget without mutating the board");
        Check(!inspection.Change(snapshot, -1, false) && !inspection.Change(snapshot, 2, true) &&
            !inspection.Change(snapshot with { Nodes = new[] { node } }, -1, true) &&
            !inspection.TryBeginSave(snapshot, false, out _, out _) &&
            !inspection.TryBeginSave(snapshot with { Nodes = new[] { node } }, true, out _, out _),
            "draft edits and saves require current data and available transport");
        inspection.Clear();
        Check(!inspection.TryGet(snapshot, out _) && inspection.Select(snapshot, 0, false) &&
            inspection.DraftPoints == 4, "Back discards the local draft");
        Check(inspection.Change(snapshot, -1, true) && inspection.Change(snapshot, -1, true) &&
            !inspection.Change(snapshot, -1, true) && inspection.DraftPoints == 2 &&
            inspection.Change(snapshot, 1, true),
            "draft refunds protect server-confirmed prerequisites and can be undone locally");
        Check(inspection.TryBeginSave(snapshot, true, out var selected, out int delta) &&
            selected.Id == 15 && delta == -1 && inspection.Saving &&
            inspection.TryGet(snapshot, out _) && !inspection.Change(snapshot, 1, true) &&
            !inspection.TryBeginSave(snapshot, true, out _, out _),
            "Save keeps the editor visible, freezes the draft and prevents duplicate submission");
        var saved = snapshot with { Nodes = new[] { node with { Points = 3 } } };
        Check(inspection.Select(saved, 0, false) && !inspection.Saving && inspection.DraftPoints == 3,
            "a confirmed save reopens the same editor at its authoritative rank");
        var capped = snapshot with { Nodes = new[] { node with { Points = 9 } }, AvailablePoints = 20 };
        Check(inspection.Select(capped, 0, false) && inspection.Change(capped, 1, true) &&
            !inspection.Change(capped, 1, true), "the editor cannot exceed ten ranks");
        foreach (int socketId in new[] { 13, 38 })
        {
            var socket = snapshot with { Nodes = new[] { node with { Id = socketId, Points = 0 } }, AvailablePoints = 20 };
            Check(inspection.Select(socket, 0, false) && inspection.Change(socket, 1, true) &&
                !inspection.Change(socket, 1, true) && inspection.DraftPoints == 1,
                "skill sockets accept exactly one point even with spare Paragon points");
        }
        var expensive = snapshot with { Nodes = new[] { node with { PointCost = 2 } } };
        Check(inspection.Select(expensive, 0, false) && inspection.Change(expensive, 1, true) &&
            !inspection.Change(expensive, 1, true), "draft affordability uses point cost, not just rank count");
        var locked = snapshot with { Nodes = new[] { node with { CanAllocate = false, RefundablePoints = 0 } } };
        Check(inspection.Select(locked, 0, false) && !inspection.Change(locked, 1, true) &&
            !inspection.Change(locked, -1, true), "server-locked nodes remain read-only");
        Check(inspection.SelectReset(snapshot, false) && inspection.IsReset(snapshot) &&
            !inspection.TryGet(snapshot, out _) && !inspection.TryTakeReset(snapshot, false) &&
            !inspection.TryTakeReset(snapshot with { Nodes = new[] { node } }, true) &&
            inspection.TryTakeReset(snapshot, true) && !inspection.TryTakeReset(snapshot, true),
            "reset confirmation still requires current data and is consumed exactly once");

        const string credential = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
        BoardSync.Reset();
        ClientNetwork.Frames.Clear();
        BoardSync.Enable();
        BoardSync.SetCredential(credential);
        Check(inspection.Select(snapshot, 0, false) &&
            inspection.Change(snapshot, 1, true) && inspection.Change(snapshot, 1, true) &&
            ClientNetwork.Frames.Count == 0, "plus and minus never send board mutations");
        Check(inspection.TryBeginSave(snapshot, BoardSync.CanRequest, out selected, out delta) && delta == 2,
            "Save captures the complete rank difference");
        BoardSync.Allocate(selected.Id, 0, delta);
        Check(ClientNetwork.Frames.Count == 1 &&
            BoardProtocol.TryReadRequest(ClientNetwork.Frames[0], out _, out var action, out string token) &&
            action.Kind == BoardActionKind.Allocate && action.NodeId == 15 && action.Points == 2 && token == credential,
            "a multi-rank save sends exactly one authenticated mutation");
        BoardSync.Reset();
        Console.WriteLine("Client board draft editing checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}

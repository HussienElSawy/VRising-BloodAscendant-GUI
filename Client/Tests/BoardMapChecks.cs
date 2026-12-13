using System.Diagnostics;
using System.Reflection;
using BloodAscendant.Client.UI;
using BloodAscendant.Shared;

internal static class BoardMapChecks
{
    private const string Credential = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    internal static void Run()
    {
        BoardSnapshotView first = Page(0, 0), second = Page(1, 0);
        var map = new BoardMapAssembler();
        Check(!map.TryAdd(first, out _) && map.NextPage == 1, "first page remains incomplete");
        Check(map.TryAdd(second, out BoardSnapshotView? completed) &&
            completed!.Nodes.Select(node => node.Id).SequenceEqual(Enumerable.Range(1, 25)),
            "pages form one ordered board");
        foreach (bool initiallyApplied in new[] { false, true })
        {
            map = new BoardMapAssembler();
            map.TryAdd(first with { EffectsApplied = initiallyApplied }, out _);
            Check(map.TryAdd(second with { EffectsApplied = !initiallyApplied }, out completed) &&
                completed!.EffectsApplied == !initiallyApplied && completed.Nodes.Count == 25,
                "live effect status may change between pages without invalidating the board");
        }
        Throws(() => new BoardMapAssembler().TryAdd(second, out _));
        map = new BoardMapAssembler();
        map.TryAdd(first, out _);
        Throws(() => map.TryAdd(second with { AvailablePoints = 1 }, out _));
        var skillNodes = Enumerable.Range(1, 50).Select(id =>
            new BoardNodeView(id, (id - 1) % 5, (id - 1) / 5 + 1, BoardStatView.SpellPower, 35, 1,
                id is 13 or 38, true, id is 13 or 38 ? 1 : 0)).ToArray();
        BoardSnapshotView SkillPage(int page) => new(skillNodes.Skip(page * 24).Take(24).ToArray(),
            page, 3, 50, 2, 20, true, false, 1, 13, PassiveSkillMask: 1 | (1 << 12));
        map = new BoardMapAssembler();
        map.TryAdd(SkillPage(0), out _);
        Throws(() => map.TryAdd(SkillPage(1) with { OffensiveSkillId = 2 }, out _));
        map = new BoardMapAssembler();
        map.TryAdd(SkillPage(0), out _);
        map.TryAdd(SkillPage(1), out _);
        Check(map.TryAdd(SkillPage(2), out var skillsBoard) &&
            skillsBoard!.OffensiveSkillId == 1 && skillsBoard.DefensiveSkillId == 13 &&
            skillsBoard.PassiveSkillMask == (1 | (1 << 12)),
            "complete board retains authoritative skill choices/capability and rejects changes between pages");
        map = new BoardMapAssembler();
        BoardSnapshotView inconsistent = Page(0, 1);
        var allocated = inconsistent.Nodes.ToArray();
        allocated[0] = allocated[0] with { Allocated = true, Points = 1 };
        map.TryAdd(inconsistent with { Nodes = allocated }, out _);
        Throws(() => map.TryAdd(Page(1, 1), out _));
        var edges = BoardMapLayout.Connections(25);
        Check(edges.Contains(new BoardMapEdge(19, 24)) && edges.Contains(new BoardMapEdge(20, 25)) &&
            !edges.Contains(new BoardMapEdge(20, 21)), "connections follow the server graph across page boundaries");
        BoardMapPoint[] turn = BoardMapLayout.Route(new BoardMapEdge(96, 101));
        BoardMapPoint[] returnTurn = BoardMapLayout.Route(new BoardMapEdge(196, 201));
        Check(turn.Length == 4 && turn[1].Y > turn[0].Y &&
            returnTurn.Length == 4 && returnTurn[1].Y < returnTurn[0].Y &&
            BoardMapLayout.Size(300).X > BoardMapLayout.Position(300).X,
            "one compact board routes the original connections outside folded rows");
        BoardMapPoint size = BoardMapLayout.Size(300);
        BoardMapPoint[] points = Enumerable.Range(1, 300).Select(id => BoardMapLayout.Position(id)).ToArray();
        IReadOnlyList<BoardMapEdge> full = BoardMapLayout.Connections(300);
        Check(points.Distinct().Count() == 300 && full.Count == 535 &&
            full.All(edge =>
            {
                BoardMapPoint[] route = BoardMapLayout.Route(edge);
                return route[0] == points[edge.First - 1] && route[^1] == points[edge.Second - 1] &&
                    route.All(point => point.X >= 0 && point.X <= size.X && point.Y >= 0 && point.Y <= size.Y);
            }), "all 300 nodes and every server connection fit inside one board");
        BoardMapPoint[] grid = Enumerable.Range(1, 50).Select(id => BoardMapLayout.Position(id, 50)).ToArray();
        BoardMapPoint glyph = BoardMapLayout.GlyphPosition;
        IReadOnlyList<BoardMapEdge> gridEdges = BoardMapLayout.Connections(50);
        Check(grid.Distinct().Count() == 50 && gridEdges.Count == 80 &&
            grid.Take(25).All(point => point.X < glyph.X) &&
            grid.Skip(25).All(point => point.X > glyph.X) &&
            grid[14].Y == glyph.Y && grid[35].Y == glyph.Y &&
            gridEdges.All(edge => edge.First <= 25 == (edge.Second <= 25)),
            "two 5x5 grids surround one centered glyph socket");
        int[] corners = { 1, 5, 21, 25, 26, 30, 46, 50 };
        Check(!BoardMapLayout.IsPathOpen(4, 0, true) && BoardMapLayout.IsPathOpen(5, 0, true) &&
            BoardMapLayout.IsPathOpen(1, 1, true) && BoardMapLayout.IsPathOpen(1, 0, false),
            "bonds unlock at five points while preserving existing invested paths and legacy one-point boards");
        Check(BoardMapLayout.IsPathOpen(1, 0, true, 13, 8) &&
            BoardMapLayout.IsPathOpen(0, 1, true, 33, 38) &&
            !BoardMapLayout.IsPathOpen(1, 0, true, 14, 9),
            "one-point skill sockets open adjacent paths without lowering normal-node unlock ranks");
        int[] centers = { 13, 38 };
        Check(Enumerable.Range(1, 50).Where(id => BoardMapLayout.NodeKind(id) == BoardGridNodeKind.PowerfulStat)
                .SequenceEqual(corners) &&
            Enumerable.Range(1, 50).Where(id => BoardMapLayout.NodeKind(id) == BoardGridNodeKind.ExtraSkill)
                .SequenceEqual(centers),
            "each grid has four powerful-stat corners and one central skill node");
        var paired = new[]
        {
            (1, BoardStatView.PhysicalCrit, "+10%/+30%"),
            (21, BoardStatView.SpellCrit, "+10%/+30%"),
            (5, BoardStatView.PhysicalPowerAndSpeed, "+10/+1"),
            (25, BoardStatView.SpellPowerAndSpeed, "+10/+1"),
            (26, BoardStatView.HealthAndReduction, "+100/+10%"),
            (50, BoardStatView.HealthAndReduction, "+100/+10%"),
            (30, BoardStatView.Resistances, "+10%/+10%"),
            (46, BoardStatView.Resistances, "+10%/+10%")
        };
        foreach (var (id, stat, maximum) in paired)
        {
            var node = new BoardNodeView(id, (id - 1) % 5, (id - 1) / 5 + 1, stat, 100, 1, false, true);
            Check(BoardStatsDisplay.Bonuses(stat, 1000) == maximum &&
                BoardStatsDisplay.NodeLabel(node).Contains(maximum) &&
                BoardStatsDisplay.NodeLabel(node).EndsWith("MAX | 0/10"),
                "empty yellow nodes advertise their full-rank pair without claiming allocated stats");
            int page = (id - 1) / 24;
            var nodes = Enumerable.Range(page * 24 + 1, Math.Min(24, 50 - page * 24)).Select(value =>
                value == id ? node : new BoardNodeView(value, (value - 1) % 5, (value - 1) / 5 + 1,
                    BoardStatView.SpellPower, 35, 1, false, true)).ToArray();
            var snapshot = new BoardSnapshotView(nodes, page, 3, 50, 0, 300, true, false);
            Check(BoardProtocol.CreateParts("0123456789ABCDEF", snapshot).All(frame =>
                frame.Length <= 500 && BoardProtocol.TryReadPart(frame, out _, out _, out _, out var part) &&
                part!.Nodes.All(item => nodes.Contains(item))),
                "authoritative paired stat nodes round-trip without exceeding native chat limits");
        }
        Check(BoardMapLayout.Position(1, 50).Y > BoardMapLayout.Position(21, 50).Y &&
            BoardMapLayout.Position(5, 50).X > BoardMapLayout.Position(1, 50).X &&
            BoardMapLayout.Position(26, 50).Y > BoardMapLayout.Position(46, 50).Y,
            "yellow node assignments match visible top/bottom and left/right positions");
        Check(BoardStatsDisplay.Bonuses(BoardStatView.PhysicalCrit, 500) == "+5%/+15%" &&
            BoardStatsDisplay.Bonuses(BoardStatView.PhysicalPowerAndSpeed, 500) == "+5/+0.5" &&
            BoardStatsDisplay.Bonuses(BoardStatView.HealthAndReduction, 500) == "+50/+5%",
            "inspection displays actual draft ranks rather than granting the maximum bonus early");
        var statsNodes = new[]
        {
            new BoardNodeView(13, 2, 3, BoardStatView.SpellPower, 35, 1, true, false, 1),
            new BoardNodeView(1, 0, 1, BoardStatView.SpellPower, 70, 1, true, true, 2),
            new BoardNodeView(36, 0, 8, BoardStatView.MaximumHealth, 50, 1, true, true, 3)
        };
        var statsSnapshot = new BoardSnapshotView(statsNodes, 0, 3, 50, 6, 5, false, false);
        var glyphState = new BoardGlyphState();
        glyphState.Update(new SigilSnapshotView(new[] { new SigilItemView(1001, "Sanguine", 2, 4, 4, 0, false, true) },
            new int?[] { 1001 }, 0, 1, 1, 4, false, new(300, 0, 0, 0)));
        string stats = BoardStatsDisplay.Totals(statsSnapshot, glyphState);
        Check(stats.Contains("Spell power  +1.75%") && stats.Contains("Vitality  +1.5%") &&
            stats.Contains("Character XP  +3%") && BoardStatsDisplay.NodeLabel(statsNodes[1]) == "SPL\n+1.4%\n2/10",
            "board stats total all ranks including center/corner investments and equipped glyph bonuses");
        glyphState.Update(new SigilSnapshotView(Array.Empty<SigilItemView>(), new int?[] { null },
            0, 1, 1, 4, false));
        Check(BoardStatsDisplay.Totals(statsSnapshot, glyphState).Contains("Character XP  +0%"),
            "unequipping the glyph removes its contribution from the stats panel");

        BoardSync.Reset();
        BoardPanel.Snapshot = null;
        ClientNetwork.Frames.Clear();
        BoardSync.Enable();
        BoardSync.SetCredential(Credential);
        BoardSync.Request(0);
        Reply(first);
        Check(BoardPanel.Snapshot is null && BoardSync.IsPending, "partial board is not displayed");
        AgeAndUpdate();
        Reply(second);
        Check(BoardPanel.Snapshot?.Nodes.Count == 25 && !BoardSync.IsPending, "full board is displayed");
        BoardSync.Allocate(25, 1);
        AgeAndUpdate();
        Check(BoardProtocol.TryReadRequest(ClientNetwork.Frames[^1], out _, out BoardAction action, out _) &&
            action.Kind == BoardActionKind.Allocate && action.NodeId == 25 && action.Page == 1,
            "allocation uses the selected node's server page");
        Reply(Page(1, 1));
        AgeAndUpdate();
        Reply(Page(0, 1));
        AgeAndUpdate();
        Reply(Page(1, 1) with { EffectsApplied = true });
        Check(BoardPanel.Snapshot?.Nodes.Single(node => node.Id == 25).Allocated == true &&
            BoardPanel.Snapshot.EffectsApplied && !BoardSync.IsPending,
            "allocation refreshes the entire board even when native effects settle between pages");
        BoardSync.Refund(25, 1, 1);
        AgeAndUpdate();
        Check(BoardProtocol.TryReadRequest(ClientNetwork.Frames[^1], out _, out action, out _) &&
            action.Kind == BoardActionKind.Refund && action.NodeId == 25 && action.Points == 1,
            "refund sends the requested node and quantity");
        Reply(Page(1, 0));
        AgeAndUpdate();
        Reply(Page(0, 0));
        AgeAndUpdate();
        Reply(Page(1, 0));
        Check(BoardPanel.Snapshot?.SpentPoints == 0 && !BoardSync.IsPending,
            "successful refunds refresh every board page");
        BoardSync.ResetBoard(0);
        AgeAndUpdate();
        Check(BoardProtocol.TryReadRequest(ClientNetwork.Frames[^1], out _, out action, out _) &&
            action.Kind == BoardActionKind.Respec && action.NodeId is null,
            "full reset uses the authenticated reset action");
        Reply(Page(0, 0));
        AgeAndUpdate();
        Reply(Page(0, 0));
        AgeAndUpdate();
        Reply(Page(1, 0));
        Check(BoardPanel.Snapshot?.AvailablePoints == 2 && !BoardSync.IsPending,
            "full reset refreshes the complete board and restored budget");
        BoardSync.Reset();
        Console.WriteLine("Client single-board synchronization checks passed.");
    }

    private static BoardSnapshotView Page(int page, int spent)
    {
        BoardNodeView[] nodes = Enumerable.Range(page * 24 + 1, page == 0 ? 24 : 1)
            .Select(id => new BoardNodeView(id, (id - 1) % 5, (id - 1) / 5 + 1,
                (BoardStatView)((id - 1) % 5), 10, 1, spent == 1 && id == 25, false,
                spent == 1 && id == 25 ? 1 : 0)).ToArray();
        return new BoardSnapshotView(nodes, page, 2, 25, spent, 2 - spent, false, false);
    }

    private static void Reply(BoardSnapshotView snapshot)
    {
        Check(BoardProtocol.TryReadRequest(ClientNetwork.Frames[^1], out string nonce, out BoardAction action, out _) &&
            action.Page == snapshot.Page, "request page");
        foreach (string part in BoardProtocol.CreateParts(nonce, snapshot)) BoardSync.Receive(part);
    }

    private static void AgeAndUpdate()
    {
        typeof(BoardSync).GetField("_lastSend", BindingFlags.Static | BindingFlags.NonPublic)!
            .SetValue(null, Stopwatch.GetTimestamp() - Stopwatch.Frequency);
        BoardSync.Update();
    }

    private static void Throws(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Invalid board page was accepted.");
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
}

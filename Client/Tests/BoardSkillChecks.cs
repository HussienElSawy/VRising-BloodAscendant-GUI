using BloodAscendant.Client.UI;
using BloodAscendant.Shared;

internal static class BoardSkillChecks
{
    internal static void Run()
    {
        Check(BoardSkillCatalog.All.Count(skill => skill.Side == BoardSkillSide.Offensive) == 10 &&
            BoardSkillCatalog.All.Count(skill => skill.Side == BoardSkillSide.Defensive) == 10,
            "the selectable catalogue must contain exactly ten choices on each side");
        var masks = BoardSkillCatalog.All.Select(skill => string.Concat(
            Enumerable.Range(0, 64 * 64).Select(pixel =>
                BoardSkillIconShape.Contains(skill.Id, pixel % 64 * 24f / 64, pixel / 64 * 24f / 64) ? '1' : '0'))).ToArray();
        Check(masks.All(mask => mask.Count(c => c == '1') > 50) &&
            masks.Distinct().Count() == masks.Length, "every remaining skill has a distinct, nonempty dedicated icon");
        var nodes = Enumerable.Range(1, 50).Select(id =>
            new BoardNodeView(id, (id - 1) % 5, (id - 1) / 5 + 1, BoardStatView.SpellPower, 35, 1,
                id is 13 or 38, true, id is 13 or 38 ? 1 : 0)).ToArray();
        var snapshot = new BoardSnapshotView(nodes, 0, 3, 50, 2, 20, true, false, 1, 13, false, "UNSUPPORTED_TEST", 1 | (1 << 12));
        Check(BoardSkillUiState.For(snapshot, 1, false, true) == new BoardSkillUiState(true, true, false, true, true) &&
            BoardSkillUiState.For(snapshot, 2, false, true) == new BoardSkillUiState(false, true, true, true, false) &&
            BoardSkillUiState.SelectedId(snapshot, BoardSkillSide.Defensive) == 13,
            "authoritative selections and passive capability mask drive their matching socket");
        Check(!BoardSkillUiState.For(snapshot, 1, true, true).CanClear &&
            !BoardSkillUiState.For(snapshot, 2, false, false).CanSelect &&
            !BoardSkillUiState.For(snapshot with { PassiveSkillMask = 0 }, 1, false, true).PassiveReady &&
            !BoardSkillUiState.For(null, 2, false, true).CanSelect,
            "pending, unauthorized and unknown states cannot edit; unsupported effects are not shown ready");
        var newIds = snapshot with { OffensiveSkillId = 25, DefensiveSkillId = 30,
            PassiveSkillMask = (1 << 24) | (1 << 29) };
        Check(BoardSkillUiState.For(newIds, 25, false, true).Selected &&
            BoardSkillUiState.For(newIds, 25, false, true).PassiveReady &&
            BoardSkillUiState.For(newIds, 30, false, true).Selected &&
            BoardSkillUiState.For(newIds, 30, false, true).PassiveReady,
            "new highest skill IDs and their capability bits must drive both sockets");
        nodes = nodes.Select(node => node.Id == 13 ? node with { Points = 0, Allocated = false } : node).ToArray();
        Check(!BoardSkillUiState.For(snapshot with { Nodes = nodes, OffensiveSkillId = 0 }, 2, false, true).CanSelect &&
            BoardSkillUiState.For(snapshot with { Nodes = nodes }, 13, false, true).Unlocked,
            "each side requires investment in its own orange socket, not the other side");

        var glyph = new BoardGlyphState();
        Check(!glyph.Known && !glyph.Empty, "an unknown glyph is not falsely shown as an empty socket");
        var empty = new SigilSnapshotView(Array.Empty<SigilItemView>(), new int?[] { null }, 0, 1, 1, 4, false);
        glyph.Update(empty);
        Check(glyph.Known && glyph.Empty && glyph.Label == "", "a confirmed empty glyph uses a hollow socket instead of text");
        glyph.Update(empty with { Equipped = new int?[] { 1001 },
            Items = new[] { new SigilItemView(1001, "Sanguine", 1, 4, 4, 0, false, true) } });
        Check(!glyph.Empty && glyph.Label == "Sanguine", "an equipped glyph replaces its empty socket with its name");
        glyph.Update(empty with { Equipped = new int?[] { 1001 } });
        Check(glyph.Label == "Sanguine", "an off-page equipped glyph retains its confirmed name");
        glyph.Update(empty with { Equipped = new int?[] { 1002 } });
        Check(glyph.Label == "#1002", "a changed glyph cannot retain the previous glyph's name");
        glyph.Unavailable();
        Check(!glyph.Known && !glyph.Empty, "unavailable glyph data is distinct from a confirmed empty socket");
        Console.WriteLine("Boss skill icon, socket and selection checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}

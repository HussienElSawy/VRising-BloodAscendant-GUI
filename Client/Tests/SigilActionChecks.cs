using BloodAscendant.Client.UI;
using BloodAscendant.Shared;

internal static class SigilActionChecks
{
    internal static void Run()
    {
        var locked = new SigilItemView(1, "Locked", 0, 2, 0, -1, false, false);
        var owned = new SigilItemView(2, "Owned", 1, 2, 1, -1, true, true);
        var equipped = new SigilItemView(3, "Equipped", 1, 2, 1, 1, false, true);
        var snapshot = new SigilSnapshotView(new[] { locked, owned, equipped },
            new int?[] { null, 3 }, 0, 1, 3, 5, false);

        Check(SigilEquipChoice.For(snapshot, locked, 0), "LOCKED", false, 0, null);
        Check(SigilEquipChoice.For(snapshot, owned, 0), "EQUIP", true, 0, 2);
        Check(SigilEquipChoice.For(snapshot, owned, 1), "REPLACE", true, 1, 2);
        Check(SigilEquipChoice.For(snapshot, equipped, 0), "UNEQUIP", true, 1, null);
        Check(SigilEquipChoice.For(snapshot, owned with { CanEquip = false }, 0),
            "EQUIP", false, 0, 2);
        SigilListPresentation lockedView = SigilListPresentation.For(snapshot, locked, false);
        SigilListPresentation ownedView = SigilListPresentation.For(snapshot, owned, false);
        SigilListPresentation pendingView = SigilListPresentation.For(snapshot, owned, true);
        if (!lockedView.Locked || lockedView.CanEquip || lockedView.CanUpgrade ||
            ownedView.Locked || !ownedView.CanEquip || !ownedView.CanUpgrade ||
            pendingView.CanEquip || pendingView.CanUpgrade)
            throw new Exception("The glyph list must distinguish locked, owned and pending actions.");

        var glyph = new BoardGlyphState();
        var equippedSingle = snapshot with { Equipped = new int?[] { 2 }, Items = new[] { owned with { EquippedSlot = 0, CanEquip = false } } };
        glyph.Update(equippedSingle);
        if (glyph.Label != "Owned") throw new Exception("The board must show the equipped glyph name.");
        glyph.Update(equippedSingle with { Items = new[] { locked } });
        if (glyph.Label != "Owned") throw new Exception("Changing list pages must preserve the equipped glyph name.");
        glyph.Update(equippedSingle with { Equipped = new int?[] { 4 }, Items = new[] { locked } });
        if (glyph.Label != "#4") throw new Exception("A replacement must not retain the old glyph name.");
        glyph.Unavailable();
        if (glyph.Label != "GLYPH\n?") throw new Exception("Unavailable inventory must not show stale equipment.");

        SigilSync.Reset();
        SigilSync.Enable();
        SigilSync.SetCredential("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA");
        ClientNetwork.Frames.Clear();
        SigilEquipChoice choice = SigilEquipChoice.For(snapshot, equipped, 0);
        SigilSync.Equip(choice.Slot, choice.SigilId, snapshot.Page);
        if (ClientNetwork.Frames.Count != 1 ||
            !SigilProtocol.TryReadRequest(ClientNetwork.Frames[0], out _, out SigilAction action, out _) ||
            action.Kind != SigilActionKind.Equip || action.Slot != 1 || action.SigilId is not null)
            throw new Exception("Unequipping an item must target its actual slot.");
        SigilSync.Reset();
        SigilSync.Enable();
        SigilSync.SetCredential("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA");
        ClientNetwork.Frames.Clear();
        choice = SigilEquipChoice.For(snapshot, owned, 1);
        SigilSync.Equip(choice.Slot, choice.SigilId, snapshot.Page);
        if (ClientNetwork.Frames.Count != 1 ||
            !SigilProtocol.TryReadRequest(ClientNetwork.Frames[0], out _, out action, out _) ||
            action.Kind != SigilActionKind.Equip || action.Slot != 1 || action.SigilId != 2)
            throw new Exception("Replacing an equipped sigil must target the selected slot.");
        if (!SigilProtocol.TryReadRequest(ClientNetwork.Frames[0], out string nonce, out _, out _))
            throw new Exception("Missing sigil request nonce.");
        SigilPanel.Error = null;
        foreach (string part in SigilProtocol.CreateParts(nonce, snapshot)) SigilSync.Receive(part);
        if (SigilSync.IsPending || SigilPanel.Error is null || !SigilPanel.Error.Contains("STATUS UNKNOWN"))
            throw new Exception("A two-slot response to a mutation must be rejected without claiming the mutation failed.");
        SigilSync.Reset();
        BoardPanel.IsVisible = true;
        ClientNetwork.Frames.Clear();
        SigilSync.Enable();
        SigilSync.SetCredential("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA");
        if (ClientNetwork.Frames.Count != 1 ||
            !SigilProtocol.TryReadRequest(ClientNetwork.Frames[0], out _, out action, out _) ||
            action.Kind != SigilActionKind.View || action.Page != 0)
            throw new Exception("The visible board must refresh its glyph when credentials become available.");
        BoardPanel.IsVisible = false;
        SigilSync.Reset();
        Console.WriteLine("Client sigil equip and unequip checks passed.");
    }

    private static void Check(SigilEquipChoice choice, string label, bool enabled, int slot, int? id)
    {
        if (choice.Label != label || choice.Enabled != enabled || choice.Slot != slot || choice.SigilId != id)
            throw new Exception($"Unexpected sigil action for {label}.");
    }
}

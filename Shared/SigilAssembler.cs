namespace BloodAscendant.Shared;

internal sealed class SigilAssembler
{
    private readonly string _nonce;
    private SigilSnapshotPart? _header;
    private SigilSnapshotPart?[]? _parts;

    internal SigilAssembler(string nonce)
    {
        SigilProtocol.CreateRequest(nonce, 0, new string('0', 32));
        _nonce = nonce;
    }

    internal bool TryAdd(string message, out SigilSnapshotView? snapshot)
    {
        snapshot = null;
        if (!(message.StartsWith($"{SigilProtocol.Prefix}|I|{_nonce}|", StringComparison.Ordinal) ||
            message.StartsWith($"{SigilProtocol.Prefix}|L|{_nonce}|", StringComparison.Ordinal))) return false;
        if (!SigilProtocol.TryReadPart(message, out _, out int part, out int total, out SigilSnapshotPart? incoming))
            throw new InvalidDataException("Invalid sigil response.");
        if (_header is not null && (_header.Page != incoming!.Page || _header.PageCount != incoming.PageCount ||
            _header.TotalSigils != incoming.TotalSigils || _header.SlotCount != incoming.SlotCount ||
            _header.UpgradePoints != incoming.UpgradePoints || _header.EffectsApplied != incoming.EffectsApplied ||
            _header.Bonuses != incoming.Bonuses))
            throw new InvalidDataException("Inconsistent sigil response headers.");
        _header ??= incoming;
        _parts ??= new SigilSnapshotPart[total];
        if (_parts.Length != total || _parts[part] is not null)
            throw new InvalidDataException("Duplicate or inconsistent sigil response parts.");
        _parts[part] = incoming;
        if (_parts.Any(p => p is null)) return false;
        SigilSnapshotPart header = _header!;
        var slots = _parts.SelectMany(p => p!.Slots).OrderBy(s => s.Slot).ToArray();
        if (slots.Length != header.SlotCount || slots.Where((s, i) => s.Slot != i).Any())
            throw new InvalidDataException("Incomplete sigil equipment slots.");
        var result = new SigilSnapshotView(_parts.SelectMany(p => p!.Items).OrderBy(i => i.Id).ToArray(),
            slots.Select(s => s.SigilId).ToArray(), header.Page, header.PageCount, header.TotalSigils,
            header.UpgradePoints, header.EffectsApplied, header.Bonuses);
        if (!SigilProtocol.ValidSnapshot(result)) throw new InvalidDataException("Invalid complete sigil snapshot.");
        snapshot = result;
        return true;
    }
}

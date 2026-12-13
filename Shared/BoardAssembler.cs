namespace BloodAscendant.Shared;

internal sealed class BoardAssembler
{
    private readonly string _nonce;
    private BoardSnapshotView? _header;
    private BoardSnapshotView?[]? _parts;

    internal BoardAssembler(string nonce)
    {
        BoardProtocol.CreateRequest(nonce, 0, new string('0', 32));
        _nonce = nonce;
    }

    internal bool TryAdd(string message, out BoardSnapshotView? snapshot)
    {
        snapshot = null;
        if (!message.StartsWith($"{BoardProtocol.Prefix}|B|{_nonce}|", StringComparison.Ordinal)) return false;
        if (!BoardProtocol.TryReadPart(message, out _, out int part, out int total, out BoardSnapshotView? incoming))
            throw new InvalidDataException("Invalid board response.");
        if (_header is not null && (_header.Page != incoming!.Page || _header.PageCount != incoming.PageCount ||
            _header.TotalNodes != incoming.TotalNodes || _header.SpentPoints != incoming.SpentPoints ||
            _header.AvailablePoints != incoming.AvailablePoints || _header.RespecAvailable != incoming.RespecAvailable ||
            _header.EffectsApplied != incoming.EffectsApplied || _header.OffensiveSkillId != incoming.OffensiveSkillId ||
            _header.DefensiveSkillId != incoming.DefensiveSkillId ||
            _header.SkillTestAvailable != incoming.SkillTestAvailable || _header.SkillTestError != incoming.SkillTestError ||
            _header.PassiveSkillMask != incoming.PassiveSkillMask))
            throw new InvalidDataException("Inconsistent board response headers.");
        _header ??= incoming;
        _parts ??= new BoardSnapshotView[total];
        if (_parts.Length != total || _parts[part] is not null) throw new InvalidDataException("Duplicate or inconsistent board part.");
        _parts[part] = incoming;
        if (_parts.Any(p => p is null)) return false;
        BoardSnapshotView result = _header! with { Nodes = _parts.SelectMany(p => p!.Nodes).OrderBy(n => n.Id).ToArray() };
        if (!BoardProtocol.ValidSnapshot(result)) throw new InvalidDataException("Invalid complete board snapshot.");
        snapshot = result;
        return true;
    }
}

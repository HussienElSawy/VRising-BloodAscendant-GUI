namespace BloodAscendant.Shared;

internal sealed class CollectionAssembler
{
    private readonly string _nonce;
    private CollectionItem[]?[]? _parts;
    internal ProgressionView? Progression { get; private set; }

    internal CollectionAssembler(string nonce)
    {
        CollectionProtocol.CreateRequest(nonce);
        _nonce = nonce;
    }

    internal bool TryAdd(string message, out IReadOnlyList<CollectionItem>? snapshot)
    {
        snapshot = null;
        // Ignore frames for other requests before parsing their untrusted payloads.
        if (!message.StartsWith($"{CollectionProtocol.Prefix}|C|{_nonce}|", StringComparison.Ordinal))
            return false;
        if (!CollectionProtocol.TryReadPart(message, out string nonce, out int part, out int total, out CollectionItem[] items,
            out ProgressionView? progression))
            throw new InvalidDataException("Invalid collection synchronization frame.");
        if (!string.Equals(nonce, _nonce, StringComparison.Ordinal)) return false;
        if (_parts is not null && Progression != progression)
            throw new InvalidDataException("Inconsistent progression synchronization frames.");
        Progression = progression;
        _parts ??= new CollectionItem[total][];
        if (_parts.Length != total || _parts[part] is not null)
            throw new InvalidDataException("Inconsistent or duplicate collection synchronization frame.");
        _parts[part] = items;
        if (_parts.Any(value => value is null)) return false;
        CollectionItem[] all = _parts.SelectMany(value => value!).ToArray();
        if (all.Length > CollectionProtocol.MaximumItems ||
            all.Select(item => item.PrefabId).Distinct().Count() != all.Length ||
            all.Count(item => item.Selected) > 1)
            throw new InvalidDataException("Invalid collection synchronization snapshot.");
        snapshot = all;
        return true;
    }
}

namespace BloodAscendant.Client.UI;

// A familiar receipt acknowledges the server-observed outcome only at the moment it was sent.
internal static class FamiliarReceipts
{
    internal const string SummonAcknowledged =
        "SUMMON ACKNOWLEDGED AT RECEIPT - MAY LATER DIE, EXPIRE OR DISAPPEAR";
    internal const string DismissAcknowledged = "DISMISS ACKNOWLEDGED AT RECEIPT";

    // Dismissals expect no prefab; summons expect exactly the requested prefab.
    internal static bool Matches(string? pendingNonce, bool dismiss, int? requestedPrefab, string nonce, int? receiptPrefab)
    {
        if (pendingNonce is null || !string.Equals(pendingNonce, nonce, StringComparison.Ordinal)) return false;
        return dismiss
            ? receiptPrefab is null
            : requestedPrefab is int requested && requested != 0 && receiptPrefab == requested;
    }
}
namespace BloodAscendant.Shared;

[Flags]
internal enum CredentialCapabilities
{
    None = 0,
    CollectionActions = 1,
    PassiveBoard = 2,
    SigilInventory = 4,
    SavedTeleports = 8
}

internal readonly record struct CredentialHandshakeReply(
    string Challenge, string Credential, CredentialCapabilities Capabilities, string Error)
{
    public override string ToString() => "Credential handshake reply (sensitive payload omitted).";
}

// Experimental wire contract. Correlation does not prove an actual connection epoch or native
// queue boundary; isolated runtime verification is still required.
internal static class CredentialHandshakeProtocol
{
    internal const string Prefix = "[BloodAscendantCredential:1]";
    internal const string EnabledAnnouncement = "[Blood Ascendant] Experimental credential challenge synchronization v1 enabled.";
    internal const int MinimumIntervalMilliseconds = 1000;
    internal const int MaximumAgeMilliseconds = 5000;

    internal static bool IsChallenge(string? value) => IsHex(value);

    internal static string CreateRequest(string challenge)
    {
        ValidateHex(challenge, nameof(challenge));
        return $"{Prefix}|Q|{challenge}";
    }

    internal static bool TryReadRequest(string message, out string challenge)
    {
        challenge = "";
        string prefix = Prefix + "|Q|";
        if (message is null || message.Length != prefix.Length + 32 ||
            !message.StartsWith(prefix, StringComparison.Ordinal)) return false;
        string candidate = message.Substring(prefix.Length);
        if (!IsHex(candidate)) return false;
        challenge = candidate;
        return true;
    }

    internal static string CreateReply(string challenge, string credential, CredentialCapabilities capabilities)
    {
        ValidateHex(challenge, nameof(challenge));
        ValidateHex(credential, nameof(credential));
        if ((int)capabilities is < 1 or > 15)
            throw new ArgumentOutOfRangeException(nameof(capabilities));
        return $"{Prefix}|K|{challenge}|{credential}|{(int)capabilities}";
    }

    internal static string CreateError(string challenge, string error)
    {
        ValidateHex(challenge, nameof(challenge));
        if (error is not ("BUSY" or "UNAVAILABLE" or "FAILED"))
            throw new ArgumentException("Invalid credential handshake error.", nameof(error));
        return $"{Prefix}|E|{challenge}|{error}";
    }

    internal static bool TryReadReply(string message, out CredentialHandshakeReply reply)
    {
        reply = default;
        if (message is null || message.Length > 120) return false;
        string[] fields = message.Split('|');
        if (fields.Length is not (4 or 5) || fields[0] != Prefix || !IsHex(fields[2])) return false;
        if (fields.Length == 5 && fields[1] == "K" && IsHex(fields[3]) &&
            int.TryParse(fields[4], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture,
                out int capabilities) && capabilities is >= 1 and <= 15 &&
            fields[4] == capabilities.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            reply = new(fields[2], fields[3], (CredentialCapabilities)capabilities, "");
            return true;
        }
        if (fields.Length != 4 || fields[1] != "E" || fields[3] is not ("BUSY" or "UNAVAILABLE" or "FAILED")) return false;
        reply = new(fields[2], "", CredentialCapabilities.None, fields[3]);
        return true;
    }

    private static bool IsHex(string? value) =>
        value is { Length: 32 } && value.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F');

    private static void ValidateHex(string value, string parameter)
    {
        if (!IsHex(value)) throw new ArgumentException("Expected 32 uppercase hexadecimal characters.", parameter);
    }
}

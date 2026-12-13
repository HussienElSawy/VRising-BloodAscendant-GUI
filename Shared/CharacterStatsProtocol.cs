using System.Buffers.Binary;

namespace BloodAscendant.Shared;

internal enum CharacterStat
{
    CurrentHealth, MaximumHealth, MovementSpeed, HealthRegen, HealthRecovery,
    PhysicalPower, SpellPower, PrimaryAttackSpeed, AbilityAttackSpeed,
    CooldownRecovery, SpellCooldownRecovery, WeaponCooldownRecovery, UltimateCooldownRecovery, UltimatePower,
    PhysicalCritChance, PhysicalCritDamage, SpellCritChance, SpellCritDamage,
    DamageReduction, PhysicalResistance, SpellResistance, FireResistance, HolyResistance,
    SilverResistance, SunResistance, GarlicResistance, CrowdControlReduction,
    ResourcePower, SiegePower, ResourceYield, TravelCooldownRecovery, FeedCooldownRecovery,
    PrimaryCooldownRecovery, PrimaryLifeLeech, PhysicalLifeLeech, SpellLifeLeech, MinionDamage,
    DamageVsUndeads, DamageVsHumans, DamageVsDemons, DamageVsMechanical, DamageVsBeasts,
    DamageVsCastleObjects, DamageVsVampires, DamageVsWood, DamageVsMineral, DamageVsVegetation,
    DamageVsLightArmor, DamageVsVBloods, DamageVsMagic, ResistVsUndeads, ResistVsHumans,
    ResistVsDemons, ResistVsMechanical, ResistVsBeasts, ResistVsVampires, CorruptionDamageReduction,
    HealingReceived, ReducedBloodDrain, BloodDrainMultiplier, BloodEfficiency, SilverCoinResistance,
    PvPResilience, BonusPhysicalPower, BonusSpellPower, BonusMaxHealth, BonusMovementSpeed,
    BonusShapeshiftMovementSpeed, ReducedResourceDurabilityLoss, IncreasedShieldEfficiency,
    BloodMendHealEfficiency, DemountProtection, WeaponSkillPower, SpellFreeCast, WeaponFreeCast,
    InventorySlots, PassiveSlots, BloodDrain, BonusMountMovementSpeed
}

internal sealed record CharacterStatsView(IReadOnlyList<float?> Values)
{
    internal CharacterStatsView(IReadOnlyList<float> values) : this(values.Select(value => (float?)value).ToArray()) { }
    internal float? this[CharacterStat stat] => Values[(int)stat];
}

internal static class CharacterStatsProtocol
{
    internal const string RequestPrefix = CollectionProtocol.Prefix + "|D|";
    internal const string ResponsePrefix = CollectionProtocol.Prefix + "|S|";
    internal static readonly int StatCount = Enum.GetValues<CharacterStat>().Length;
    internal const int MaximumResponseLength = 500;
    private const int Unavailable = 0x7fc00000;

    internal static string CreateRequest(string nonce)
    {
        CollectionProtocol.ValidateNonce(nonce);
        return RequestPrefix + nonce;
    }

    internal static bool TryReadRequest(string message, out string nonce)
    {
        nonce = "";
        if (!message.StartsWith(RequestPrefix, StringComparison.Ordinal)) return false;
        string value = message.Substring(RequestPrefix.Length);
        if (!CollectionProtocol.IsNonce(value)) return false;
        nonce = value;
        return true;
    }

    internal static string CreateResponse(string nonce, CharacterStatsView view)
    {
        CollectionProtocol.ValidateNonce(nonce);
        if (view.Values.Count != StatCount || view.Values.Any(value => !ValidValue(value)))
            throw new ArgumentException("Invalid effective character stats.", nameof(view));
        var bytes = new byte[StatCount * 4];
        for (int i = 0; i < StatCount; i++)
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * 4), view.Values[i].HasValue
                ? BitConverter.SingleToInt32Bits(view.Values[i]!.Value) : Unavailable);
        return ResponsePrefix + nonce + "|" + Convert.ToBase64String(bytes);
    }

    internal static bool TryReadResponse(string message, out string nonce, out CharacterStatsView? view)
    {
        nonce = "";
        view = null;
        if (message.Length > MaximumResponseLength || !message.StartsWith(ResponsePrefix, StringComparison.Ordinal)) return false;
        string[] fields = message.Substring(ResponsePrefix.Length).Split('|');
        if (fields.Length != 2 || !CollectionProtocol.IsNonce(fields[0])) return false;
        Span<byte> bytes = stackalloc byte[StatCount * 4];
        if (!Convert.TryFromBase64String(fields[1], bytes, out int written) || written != bytes.Length ||
            Convert.ToBase64String(bytes) != fields[1]) return false;
        var values = new float?[StatCount];
        for (int i = 0; i < StatCount; i++)
        {
            int bits = BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(i * 4));
            values[i] = bits == Unavailable ? null : BitConverter.Int32BitsToSingle(bits);
            if (!ValidValue(values[i])) return false;
        }
        nonce = fields[0];
        view = new(values);
        return true;
    }

    private static bool ValidValue(float? value) => !value.HasValue ||
        (float.IsFinite(value.Value) && Math.Abs(value.Value) <= 1_000_000_000);
}

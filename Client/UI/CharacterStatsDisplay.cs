using System.Globalization;
using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal static class CharacterStatsDisplay
{
    internal static readonly (CharacterStat Stat, string Label, bool Percent)[] Main =
    {
        (CharacterStat.CurrentHealth, "Current health", false),
        (CharacterStat.MaximumHealth, "Maximum health", false),
        (CharacterStat.MovementSpeed, "Movement speed", false),
        (CharacterStat.HealthRegen, "Health regeneration", false),
        (CharacterStat.HealthRecovery, "Health recovery", true),
        (CharacterStat.BonusMaxHealth, "Maximum health bonus", true),
        (CharacterStat.BonusMovementSpeed, "Movement speed bonus", true),
        (CharacterStat.BonusShapeshiftMovementSpeed, "Shapeshift speed bonus", true),
        (CharacterStat.BonusMountMovementSpeed, "Mount speed multiplier", true),
        (CharacterStat.ResourcePower, "Resource power", false),
        (CharacterStat.ResourceYield, "Resource yield", true),
        (CharacterStat.ReducedResourceDurabilityLoss, "Reduced tool durability loss", true),
        (CharacterStat.BloodEfficiency, "Blood efficiency", true),
        (CharacterStat.BloodDrain, "Blood drain per second", false),
        (CharacterStat.ReducedBloodDrain, "Reduced blood drain", true),
        (CharacterStat.BloodDrainMultiplier, "Blood drain multiplier", true),
        (CharacterStat.BloodMendHealEfficiency, "Blood Mend efficiency", true),
        (CharacterStat.InventorySlots, "Extra inventory slots", false),
        (CharacterStat.PassiveSlots, "Passive skill slots", false)
    };

    internal static readonly (CharacterStat Stat, string Label, bool Percent)[] Offensive =
    {
        (CharacterStat.PhysicalPower, "Physical power", false),
        (CharacterStat.SpellPower, "Spell power", false),
        (CharacterStat.SiegePower, "Siege power", false),
        (CharacterStat.BonusPhysicalPower, "Physical power bonus", true),
        (CharacterStat.BonusSpellPower, "Spell power bonus", true),
        (CharacterStat.PrimaryAttackSpeed, "Primary attack speed", true),
        (CharacterStat.AbilityAttackSpeed, "Ability attack speed", true),
        (CharacterStat.CooldownRecovery, "Global cooldown recovery", true),
        (CharacterStat.PrimaryCooldownRecovery, "Primary cooldown recovery", true),
        (CharacterStat.SpellCooldownRecovery, "Spell cooldown recovery", true),
        (CharacterStat.WeaponCooldownRecovery, "Weapon cooldown recovery", true),
        (CharacterStat.TravelCooldownRecovery, "Travel cooldown recovery", true),
        (CharacterStat.UltimateCooldownRecovery, "Ultimate cooldown recovery", true),
        (CharacterStat.FeedCooldownRecovery, "Feed cooldown recovery", true),
        (CharacterStat.UltimatePower, "Ultimate power", true),
        (CharacterStat.WeaponSkillPower, "Weapon skill power", true),
        (CharacterStat.PhysicalCritChance, "Physical critical chance", true),
        (CharacterStat.PhysicalCritDamage, "Physical critical damage", true),
        (CharacterStat.SpellCritChance, "Spell critical chance", true),
        (CharacterStat.SpellCritDamage, "Spell critical damage", true),
        (CharacterStat.PrimaryLifeLeech, "Primary attack life leech", true),
        (CharacterStat.PhysicalLifeLeech, "Physical life leech", true),
        (CharacterStat.SpellLifeLeech, "Spell life leech", true),
        (CharacterStat.MinionDamage, "Minion damage", true),
        (CharacterStat.SpellFreeCast, "Spell free-cast chance", true),
        (CharacterStat.WeaponFreeCast, "Weapon free-cast chance", true),
        (CharacterStat.DamageVsUndeads, "Damage vs undead", true),
        (CharacterStat.DamageVsHumans, "Damage vs humans", true),
        (CharacterStat.DamageVsDemons, "Damage vs demons", true),
        (CharacterStat.DamageVsMechanical, "Damage vs constructs", true),
        (CharacterStat.DamageVsBeasts, "Damage vs beasts", true),
        (CharacterStat.DamageVsCastleObjects, "Damage vs castle objects", true),
        (CharacterStat.DamageVsVampires, "Damage vs vampires", true),
        (CharacterStat.DamageVsWood, "Damage vs wood", true),
        (CharacterStat.DamageVsMineral, "Damage vs minerals", true),
        (CharacterStat.DamageVsVegetation, "Damage vs vegetation", true),
        (CharacterStat.DamageVsLightArmor, "Damage vs light armor", true),
        (CharacterStat.DamageVsVBloods, "Damage vs V Bloods", true),
        (CharacterStat.DamageVsMagic, "Damage vs magic", true)
    };

    internal static readonly (CharacterStat Stat, string Label, bool Percent)[] Defensive =
    {
        (CharacterStat.DamageReduction, "Damage reduction", true),
        (CharacterStat.PhysicalResistance, "Physical resistance", false),
        (CharacterStat.SpellResistance, "Spell resistance", false),
        (CharacterStat.FireResistance, "Fire resistance", false),
        (CharacterStat.HolyResistance, "Holy resistance", false),
        (CharacterStat.SilverResistance, "Silver resistance", false),
        (CharacterStat.SunResistance, "Sun resistance", false),
        (CharacterStat.GarlicResistance, "Garlic resistance", false),
        (CharacterStat.SilverCoinResistance, "Silver coin resistance", false),
        (CharacterStat.CrowdControlReduction, "Crowd control resistance", false),
        (CharacterStat.PvPResilience, "PvP resilience", false),
        (CharacterStat.CorruptionDamageReduction, "Corruption damage reduction", true),
        (CharacterStat.HealingReceived, "Healing received", true),
        (CharacterStat.IncreasedShieldEfficiency, "Shield efficiency", true),
        (CharacterStat.DemountProtection, "Dismount protection", true),
        (CharacterStat.ResistVsUndeads, "Resistance vs undead", true),
        (CharacterStat.ResistVsHumans, "Resistance vs humans", true),
        (CharacterStat.ResistVsDemons, "Resistance vs demons", true),
        (CharacterStat.ResistVsMechanical, "Resistance vs constructs", true),
        (CharacterStat.ResistVsBeasts, "Resistance vs beasts", true),
        (CharacterStat.ResistVsVampires, "Resistance vs vampires", true)
    };

    internal static string MainStats(CharacterStatsView s, SigilBonusesView? glyphs = null,
        Func<CharacterStat, float, string?>? nativeFormat = null, bool glyphEffectsApplied = false) =>
        Table(s, Main, nativeFormat) + "\n\n<color=#BFB08B>GLYPH REWARD BONUSES</color>\n" +
        (glyphs.HasValue ? glyphEffectsApplied ? "ACTIVE\n\n" : "ALLOCATED - NOT ACTIVE\n\n" : "\n") +
        (glyphs is not SigilBonusesView g ? "Unavailable" :
            $"Character XP  +{BasisPoints(g.CharacterExperience)}\n\nV Blood XP  +{BasisPoints(g.VBloodExperience)}" +
            $"\n\nCapture chance  +{BasisPoints(g.CaptureChance)}\n\nTrial rewards  +{BasisPoints(g.TrialReward)}") +
        "\n\n<size=12>Effective native values include equipment and active effects. " +
        "Allocated board bonuses are included only when server stat effects are enabled. " +
        "Scroll each column to see all attributes.</size>";

    internal static string Offense(CharacterStatsView s, Func<CharacterStat, float, string?>? nativeFormat = null) =>
        Table(s, Offensive, nativeFormat);
    internal static string Defense(CharacterStatsView s, Func<CharacterStat, float, string?>? nativeFormat = null) =>
        Table(s, Defensive, nativeFormat);

    internal static string FormatNative(float value, string? format, bool multiplyBy100)
    {
        float display = multiplyBy100 ? value * 100 : value;
        return format is not null && format.Contains("{0", StringComparison.Ordinal)
            ? string.Format(CultureInfo.CurrentCulture, format, display)
            : display.ToString(format, CultureInfo.CurrentCulture);
    }

    private static string Table(CharacterStatsView s, IEnumerable<(CharacterStat Stat, string Label, bool Percent)> rows,
        Func<CharacterStat, float, string?>? nativeFormat) =>
        string.Join("\n\n", rows.Select(row => $"{row.Label}  <color=#BFB08B>" +
            (s[row.Stat] is not float value ? "Unavailable" : nativeFormat?.Invoke(row.Stat, value) ??
                (row.Percent ? Number(value * 100) + "%" : Number(value))) + "</color>"));

    private static string BasisPoints(int value) => (value / 100m).ToString("0.##", CultureInfo.InvariantCulture) + "%";
    private static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}

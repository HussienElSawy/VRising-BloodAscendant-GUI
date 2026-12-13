using System.Globalization;
using System.Text;
using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal static class BoardStatsDisplay
{
    internal static string Name(BoardStatView stat) => stat switch
    {
        BoardStatView.MaximumHealth => "Vitality",
        BoardStatView.PhysicalPower => "Physical power",
        BoardStatView.SpellPower => "Spell power",
        BoardStatView.AttackSpeed => "Attack speed",
        BoardStatView.MovementSpeed => "Speed",
        BoardStatView.DamageReduction => "Damage reduction",
        BoardStatView.SpellResistance => "Spell resistance",
        BoardStatView.PhysicalResistance => "Physical resistance",
        BoardStatView.SpellCooldownReduction => "Spell cooldown reduction",
        BoardStatView.WeaponCooldownReduction => "Weapon cooldown reduction",
        BoardStatView.UltimatePower => "Ultimate power",
        BoardStatView.UltimateCooldownReduction => "Ultimate cooldown reduction",
        BoardStatView.PhysicalCritChance => "Physical crit chance",
        BoardStatView.PhysicalCritDamage => "Physical crit damage",
        BoardStatView.SpellCritChance => "Spell crit chance",
        BoardStatView.SpellCritDamage => "Spell crit damage",
        BoardStatView.FlatMaximumHealth => "HP (flat)",
        BoardStatView.FlatPhysicalPower => "Physical power (flat)",
        BoardStatView.FlatSpellPower => "Spell power (flat)",
        BoardStatView.FlatMovementSpeed => "Movement speed (flat)",
        BoardStatView.PhysicalCrit => "Physical crit chance / damage",
        BoardStatView.SpellCrit => "Spell crit chance / damage",
        BoardStatView.PhysicalPowerAndSpeed => "Physical power / movement speed",
        BoardStatView.SpellPowerAndSpeed => "Spell power / movement speed",
        BoardStatView.HealthAndReduction => "HP / damage reduction",
        BoardStatView.Resistances => "Spell / physical damage reduction",
        _ => throw new ArgumentOutOfRangeException(nameof(stat))
    };

    internal static string Percent(int basisPoints) =>
        "+" + (basisPoints / 100d).ToString("0.##", CultureInfo.InvariantCulture) + "%";

    internal static string Value(BoardStatView stat, int basisPoints) =>
        stat is >= BoardStatView.FlatMaximumHealth and <= BoardStatView.FlatMovementSpeed
            ? "+" + (basisPoints / 10000d).ToString("0.##", CultureInfo.InvariantCulture)
            : Percent(basisPoints);

    internal static string Bonuses(BoardStatView stat, int basisPoints) =>
        string.Join("/", BoardStatEffects.Expand(stat, basisPoints).Select(effect => Value(effect.Stat, effect.BasisPoints)));

    internal static string NodeLabel(BoardNodeView node)
    {
        string abbreviation = node.Stat switch
        {
            BoardStatView.MaximumHealth => "VIT",
            BoardStatView.PhysicalPower => "PHY",
            BoardStatView.SpellPower => "SPL",
            BoardStatView.AttackSpeed => "ATK",
            BoardStatView.MovementSpeed => "SPD",
            BoardStatView.DamageReduction => "DR",
            BoardStatView.SpellResistance => "SR",
            BoardStatView.PhysicalResistance => "PR",
            BoardStatView.SpellCooldownReduction => "SCD",
            BoardStatView.WeaponCooldownReduction => "WCD",
            BoardStatView.UltimatePower => "ULT",
            BoardStatView.UltimateCooldownReduction => "UCD",
            BoardStatView.PhysicalCrit => "PCRIT",
            BoardStatView.SpellCrit => "SCRIT",
            BoardStatView.PhysicalPowerAndSpeed => "PHY/SPD",
            BoardStatView.SpellPowerAndSpeed => "SPL/SPD",
            BoardStatView.HealthAndReduction => "HP/DR",
            BoardStatView.Resistances => "SR/PR",
            _ => throw new ArgumentOutOfRangeException(nameof(node))
        };
        return BoardStatEffects.IsPaired(node.Stat)
            ? $"{abbreviation}\n{Bonuses(node.Stat, checked(node.BonusBasisPoints * 10))}\nMAX | {node.Points}/10"
            : $"{abbreviation}\n{Percent(checked(node.BonusBasisPoints * node.Points))}\n{node.Points}/10";
    }

    internal static string Totals(BoardSnapshotView snapshot, BoardGlyphState glyph)
    {
        var totals = snapshot.Nodes.SelectMany(node =>
            BoardStatEffects.Expand(node.Stat, checked(node.BonusBasisPoints * node.Points)))
            .GroupBy(effect => effect.Stat).ToDictionary(group => group.Key, group => group.Sum(effect => effect.BasisPoints));
        var text = new StringBuilder("OFFENSE\n");
        foreach (BoardStatView stat in new[] { BoardStatView.PhysicalPower, BoardStatView.SpellPower,
            BoardStatView.SpellCooldownReduction, BoardStatView.WeaponCooldownReduction,
            BoardStatView.UltimatePower, BoardStatView.UltimateCooldownReduction,
            BoardStatView.PhysicalCritChance, BoardStatView.PhysicalCritDamage,
            BoardStatView.SpellCritChance, BoardStatView.SpellCritDamage,
            BoardStatView.FlatPhysicalPower, BoardStatView.FlatSpellPower })
            text.AppendLine($"{Name(stat)}  {Value(stat, totals.GetValueOrDefault(stat))}");
        text.Append("\nDEFENSE\n");
        foreach (BoardStatView stat in new[] { BoardStatView.MaximumHealth, BoardStatView.MovementSpeed,
            BoardStatView.DamageReduction, BoardStatView.SpellResistance, BoardStatView.PhysicalResistance,
            BoardStatView.FlatMaximumHealth, BoardStatView.FlatMovementSpeed })
            text.AppendLine($"{Name(stat)}  {Value(stat, totals.GetValueOrDefault(stat))}");
        if (totals.TryGetValue(BoardStatView.AttackSpeed, out int attack))
            text.AppendLine($"{Name(BoardStatView.AttackSpeed)}  {Percent(attack)}");
        text.Append("\n").AppendLine(glyph.Summary);
        if (glyph.Bonuses is SigilBonusesView b)
            text.AppendLine($"Character XP  {Percent(b.CharacterExperience)}")
                .AppendLine($"V Blood XP  {Percent(b.VBloodExperience)}")
                .AppendLine($"Capture chance  {Percent(b.CaptureChance)}")
                .AppendLine($"Trial rewards  {Percent(b.TrialReward)}")
                .AppendLine(glyph.EffectsApplied ? "Glyph effects active" : "Glyph effects not active");
        else text.AppendLine("Glyph bonuses unavailable");
        return text.ToString();
    }
}

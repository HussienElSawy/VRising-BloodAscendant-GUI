using BloodAscendant.Shared;
using ProjectM;
using ProjectM.UI;
using UnityEngine;

namespace BloodAscendant.Client.UI;

internal static class NativeCharacterAttributes
{
    private static AttributeSettings? _settings;
    private static float _retryAfter;
    private static bool _warned;
    private static readonly HashSet<UnitStatType> FormatFailures = new();

    internal static string? Format(CharacterStat stat, float value)
    {
        if (_settings == null && Time.realtimeSinceStartup >= _retryAfter)
        {
            _retryAfter = Time.realtimeSinceStartup + 5;
            _settings = Resources.FindObjectsOfTypeAll<AttributeSettings>()
                .FirstOrDefault(candidate => candidate.Settings is not null && candidate.Settings.Count > 0);
            if (_settings == null && !_warned)
            {
                _warned = true;
                Plugin.Instance.Log.LogWarning("Native Attributes display settings are not loaded; using explicit stat units until available.");
            }
        }
        if (_settings == null) return null;
        string? nativeName = NativeName(stat);
        if (nativeName is null || !Enum.TryParse(nativeName, out UnitStatType nativeStat)) return null;
        var settings = _settings.Settings;
        for (int i = 0; i < settings.Count; i++)
        {
            AttributeSetting setting = settings[i];
            if (setting.UnitStatType != nativeStat) continue;
            try { return CharacterStatsDisplay.FormatNative(value, setting.ValueFormat, setting.MultiplyBy100); }
            catch (FormatException exception)
            {
                if (FormatFailures.Add(nativeStat))
                    Plugin.Instance.Log.LogError($"Invalid native Attributes format for {nativeStat}: {exception}");
                return "FORMAT ERROR";
            }
        }
        return null;
    }

    internal static void Reset()
    {
        _settings = null;
        _retryAfter = 0;
        _warned = false;
        FormatFailures.Clear();
    }

    private static string? NativeName(CharacterStat stat) => stat switch
    {
        CharacterStat.CurrentHealth or CharacterStat.PassiveSlots => null,
        CharacterStat.MaximumHealth => "MaxHealth",
        CharacterStat.HealthRegen => "PassiveHealthRegen",
        CharacterStat.CooldownRecovery => "CooldownRecoveryRate",
        CharacterStat.PrimaryCooldownRecovery => "PrimaryCooldownModifier",
        CharacterStat.SpellCooldownRecovery => "SpellCooldownRecoveryRate",
        CharacterStat.WeaponCooldownRecovery => "WeaponCooldownRecoveryRate",
        CharacterStat.TravelCooldownRecovery => "TravelCooldownRecoveryRate",
        CharacterStat.UltimateCooldownRecovery => "UltimateCooldownRecoveryRate",
        CharacterStat.FeedCooldownRecovery => "FeedCooldownRecoveryRate",
        CharacterStat.UltimatePower => "UltimateEfficiency",
        CharacterStat.PhysicalCritChance => "PhysicalCriticalStrikeChance",
        CharacterStat.PhysicalCritDamage => "PhysicalCriticalStrikeDamage",
        CharacterStat.SpellCritChance => "SpellCriticalStrikeChance",
        CharacterStat.SpellCritDamage => "SpellCriticalStrikeDamage",
        CharacterStat.CrowdControlReduction => "CCReduction",
        CharacterStat.ResourceYield => "ResourceYield",
        CharacterStat.InventorySlots => "InventorySlots",
        _ => stat.ToString()
    };
}

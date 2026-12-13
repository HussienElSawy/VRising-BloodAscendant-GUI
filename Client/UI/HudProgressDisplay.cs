using BloodAscendant.Shared;
using System.Globalization;

namespace BloodAscendant.Client.UI;

internal readonly record struct HudProgressTrack(string Label, int Level, long Experience, long RequiredExperience);
internal readonly record struct HudFamiliarAction(bool Dismiss, bool Enabled);
internal readonly record struct HudSkillRow(int SkillId, string Name, string Status);

internal static class HudProgressDisplay
{
    internal const float PanelHeight = 256;
    internal static string FamiliarStats(HudStatusView? status, long elapsedMilliseconds)
    {
        if (elapsedMilliseconds < 0) throw new ArgumentOutOfRangeException(nameof(elapsedMilliseconds));
        if (status?.Familiar != HudFamiliarState.Active) return "";
        if (elapsedMilliseconds >= 4000) return "STATS SYNCING";
        if (status.Value.FamiliarStats is not FamiliarStatsView stats) return "STATS UNAVAILABLE";
        return string.Create(CultureInfo.InvariantCulture,
            $"HP {stats.Health:0}/{stats.MaximumHealth:0}  PP {stats.PhysicalPower:0.#}  SP {stats.SpellPower:0.#}\nMS {stats.MovementSpeed:0.##}");
    }
    internal static HudSkillRow Skill(HudSkillStatusView? skills, BoardSkillSide side, long elapsedMilliseconds)
    {
        if (elapsedMilliseconds < 0) throw new ArgumentOutOfRangeException(nameof(elapsedMilliseconds));
        string heading = side switch
        {
            BoardSkillSide.Offensive => "OFFENSIVE SKILL",
            BoardSkillSide.Defensive => "DEFENSIVE SKILL",
            _ => throw new ArgumentOutOfRangeException(nameof(side))
        };
        if (!skills.HasValue) return new(0, heading, "UNAVAILABLE");
        var s = skills.Value;
        int id = side == BoardSkillSide.Offensive ? s.OffensiveSkillId : s.DefensiveSkillId;
        if (elapsedMilliseconds > 3500) return new(id, id == 0 ? heading : BoardSkillCatalog.Get(id).Name, "SYNCING");
        if (id == 0) return new(0, heading + ": EMPTY", "--");
        string name = BoardSkillCatalog.Get(id).Name;
        if ((s.ReadySkillMask & (1 << (id - 1))) == 0) return new(id, name, "UNAVAILABLE");
        long cooldown = Math.Max(0, (side == BoardSkillSide.Offensive ? s.OffensiveCooldownMilliseconds :
            s.DefensiveCooldownMilliseconds) - elapsedMilliseconds);
        long active = Math.Max(0, (side == BoardSkillSide.Offensive ? s.OffensiveActiveMilliseconds :
            s.DefensiveActiveMilliseconds) - elapsedMilliseconds);
        return new(id, name, cooldown > 0 ? $"CD {(cooldown + 999) / 1000}s" :
            active > 0 ? $"ACTIVE {(active + 999) / 1000}s" : "READY");
    }
    internal static HudFamiliarAction Action(HudStatusView? status, bool canRequest, bool summonAvailable,
        bool dismissAvailable, bool previouslyActive)
    {
        bool dismiss = status?.Familiar switch
        {
            HudFamiliarState.Active => true,
            HudFamiliarState.None => false,
            _ => previouslyActive
        };
        bool enabled = canRequest && (dismiss
            ? status?.Familiar == HudFamiliarState.Active && dismissAvailable
            : status?.Familiar == HudFamiliarState.None && summonAvailable);
        return new(dismiss, enabled);
    }
    internal static string Title(ProgressionView progress)
    {
        HudProgressTrack track = Track(progress);
        return $"{(track.Label == "PARAGON" ? "Paragon" : "Level")} {track.Level}";
    }

    internal static float TopOffset(float screenHeight, float scale, float nativeBottom) =>
        Math.Clamp((screenHeight - nativeBottom) / scale + 16, 16,
            Math.Max(16, screenHeight / scale - PanelHeight - 16));

    internal static HudProgressTrack Track(ProgressionView progress) =>
        progress.CharacterLevel == progress.CharacterMaxLevel
            ? new("PARAGON", progress.ParagonLevel, progress.ParagonExperience, progress.ParagonRequiredExperience)
            : new("LEVEL", progress.CharacterLevel, progress.CharacterExperience, progress.CharacterRequiredExperience);

    internal static int? Preferred(HudStatusView? status, bool preferenceKnown, int? preferred) =>
        status?.Familiar == HudFamiliarState.None && preferenceKnown ? preferred : null;
}

using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal readonly record struct BoardSkillUiState(bool Selected, bool Unlocked, bool CanSelect, bool CanClear, bool PassiveReady)
{
    internal static BoardSkillUiState For(BoardSnapshotView? snapshot, int skillId, bool pending, bool canRequest)
    {
        BoardSkillDefinition skill = BoardSkillCatalog.Get(skillId);
        int selected = snapshot is null ? 0 : SelectedId(snapshot, skill.Side);
        bool unlocked = snapshot?.Nodes.Any(node => node.Id == BoardSkillCatalog.SocketNode(skill.Side) && node.Points > 0) == true;
        bool editable = !pending && canRequest && unlocked;
        return new(selected == skillId, unlocked, editable && selected != skillId,
            editable && selected != 0, snapshot is not null && (snapshot.PassiveSkillMask & (1 << (skillId - 1))) != 0);
    }

    internal static int SelectedId(BoardSnapshotView snapshot, BoardSkillSide side) => side switch
    {
        BoardSkillSide.Offensive => snapshot.OffensiveSkillId,
        BoardSkillSide.Defensive => snapshot.DefensiveSkillId,
        _ => throw new ArgumentOutOfRangeException(nameof(side))
    };
}

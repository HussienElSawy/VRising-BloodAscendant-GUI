using BloodAscendant.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal sealed class BoardSkillPanel
{
    private readonly GameObject _root;
    private readonly BoardSkillSide _side;
    private readonly TextMeshProUGUI _status;
    private readonly List<(BoardSkillDefinition Skill, Button Button, Image Image)> _icons = new();

    internal BoardSkillPanel(Transform parent, BoardSkillSide side, float left, float right, Action<int> inspect)
    {
        _side = side;
        _root = TeleportSettingsPanel.Element(side + "Skills", parent, left, 0.015f, right, 0.21f);
        Image background = _root.AddComponent<Image>();
        background.color = AscendantTheme.Surface;
        AscendantArt.Button(background);
        TextMeshProUGUI heading = TeleportSettingsPanel.Label(_root.transform, "Title",
            side == BoardSkillSide.Offensive ? "OFFENSIVE SKILLS" : "DEFENSIVE SKILLS", 12, 0.04f, 0.80f, 0.96f, 0.98f);
        heading.alignment = TextAlignmentOptions.Center;
        _status = TeleportSettingsPanel.Label(_root.transform, "Status", "", 10, 0.04f, 0.01f, 0.96f, 0.18f);
        _status.alignment = TextAlignmentOptions.Center;
        _status.enableWordWrapping = false;
        _status.overflowMode = TextOverflowModes.Ellipsis;
        _status.richText = false;
        int index = 0;
        foreach (BoardSkillDefinition skill in BoardSkillCatalog.All.Where(skill => skill.Side == side))
        {
            int column = index % 6, row = index / 6;
            float bottom = 0.20f + (1 - row) * 0.29f;
            Button button = TeleportSettingsPanel.Button(_root.transform, "Skill_" + skill.Id,
                0.04f + column * 0.154f, bottom, 0.04f + column * 0.154f + 0.14f, bottom + 0.27f,
                () => inspect(skill.Id), out TextMeshProUGUI label);
            label.gameObject.SetActive(false);
            Image icon = TeleportSettingsPanel.Element("Icon", button.transform, 0.10f, 0.10f, 0.90f, 0.90f).AddComponent<Image>();
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            _icons.Add((skill, button, icon));
            index++;
        }
    }

    internal void SetVisible(bool visible) => _root.SetActive(visible);

    internal void Render(BoardSnapshotView snapshot, bool pending, bool inspecting)
    {
        int selected = _side == BoardSkillSide.Offensive ? snapshot.OffensiveSkillId : snapshot.DefensiveSkillId;
        bool unlocked = snapshot.Nodes.Any(node => node.Id == BoardSkillCatalog.SocketNode(_side) && node.Points > 0);
        _status.text = selected != 0 ? BoardSkillCatalog.Get(selected).Name :
            unlocked ? "EMPTY - CHOOSE ONE SKILL" : "LOCKED - INVEST IN ORANGE NODE";
        foreach (var entry in _icons)
        {
            entry.Image.sprite = BoardSkillVisuals.Resolve(entry.Skill.Id);
            entry.Image.color = unlocked ? Color.white : AscendantTheme.Muted;
            entry.Button.interactable = !pending && !inspecting;
            entry.Button.GetComponent<Image>().color = selected == entry.Skill.Id
                ? AscendantTheme.Blood : AscendantTheme.Button;
        }
    }
}

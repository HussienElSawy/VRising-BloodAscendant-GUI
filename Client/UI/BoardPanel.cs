using BloodAscendant.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal static class BoardPanel
{
    private const int PageSize = BoardProtocol.PageSize;
    private static readonly List<NodeCard> Cards = new();
    private static readonly BoardInspection Inspection = new();
    private static GameObject? _panel;
    private static GameObject? _empty;
    private static TextMeshProUGUI? _emptyText;
    private static GameObject? _board;
    private static GameObject? _grid;
    private static GameObject? _navigation;
    private static BoardMapView? _map;
    private static TextMeshProUGUI? _summary;
    private static TextMeshProUGUI? _notice;
    private static TextMeshProUGUI? _statsText;
    private static BoardSkillPanel? _offensiveSkills, _defensiveSkills;
    private static GameObject? _skillInspection;
    private static Image? _skillIcon;
    private static TextMeshProUGUI? _skillDetails;
    private static Button? _selectSkill, _clearSkill;
    private static int? _inspectedSkill;
    private static float _nextSkillVisualRefresh;
    private static TextMeshProUGUI? _pageText;
    private static Button? _previous;
    private static Button? _next;
    private static Button? _refresh;
    private static GameObject? _inspection;
    private static TextMeshProUGUI? _inspectionText;
    private static TextMeshProUGUI? _inspectionCost, _inspectionRank;
    private static Button? _confirm;
    private static TextMeshProUGUI? _confirmLabel;
    private static Button? _increase, _decrease, _back, _resetBoard;
    private static int? _resumeNode;
    private static BoardSnapshotView? _snapshot;
    private static readonly BoardGlyphState Glyph = new();
    private static string _message = "PASSIVE BOARD UNAVAILABLE\n\nNo enabled board announcement received from the server.";
    private static bool _pending;
    private static string _pendingMessage = "";
    private static int _page;
    private sealed record NodeCard(GameObject Root, TextMeshProUGUI Name, TextMeshProUGUI Bonus,
        Button Action, TextMeshProUGUI ActionLabel);

    internal static bool IsVisible => _panel != null && _panel.activeInHierarchy;
    internal static int Page => _page;

    internal static void Create(Transform parent)
    {
        _panel = Element("BloodAscendant_Board", parent);
        _panel.AddComponent<RectTransform>();
        Anchors(_panel, 0, 0, 1, 1);
        GameObject boardArea = Element("BoardArea", _panel.transform);
        boardArea.AddComponent<RectTransform>();
        Anchors(boardArea, 0.20f, 0, 0.73f, 1);
        GameObject stats = Element("BoardStats", _panel.transform);
        Image statsBackground = stats.AddComponent<Image>();
        statsBackground.color = AscendantTheme.Surface;
        AscendantArt.Button(statsBackground);
        Anchors(stats, 0.005f, 0.03f, 0.185f, 0.98f);
        TextMeshProUGUI statsTitle = Text(stats.transform, "Title", "BOARD STATS", 17);
        Anchors(statsTitle.gameObject, 0.04f, 0.91f, 0.96f, 0.99f);
        _statsText = Text(stats.transform, "Totals", "", 13);
        _statsText.alignment = TextAlignmentOptions.TopLeft;
        Anchors(_statsText.gameObject, 0.06f, 0.07f, 0.94f, 0.90f);
        TextMeshProUGUI statsNote = Text(stats.transform, "Notice", "SERVER-CONFIRMED ALLOCATIONS", 9);
        Anchors(statsNote.gameObject, 0.04f, 0.01f, 0.96f, 0.07f);
        _empty = Element("Status", boardArea.transform);
        _empty.AddComponent<Image>().color = AscendantTheme.Surface;
        Anchors(_empty, 0.04f, 0.08f, 0.96f, 0.94f);
        _emptyText = Text(_empty.transform, "Message", "", 17);

        _board = Element("Nodes", boardArea.transform);
        _board.AddComponent<RectTransform>();
        Anchors(_board, 0.02f, 0.03f, 0.98f, 0.98f);
        _summary = Text(_board.transform, "Summary", "", 14);
        Anchors(_summary.gameObject, 0.02f, 0.91f, 0.98f, 0.99f);
        _notice = Text(_board.transform, "Notice", "", 11);
        Anchors(_notice.gameObject, 0.02f, 0.83f, 0.98f, 0.91f);
        _grid = Element("Grid", _board.transform);
        _grid.AddComponent<RectTransform>();
        Anchors(_grid, 0.01f, 0.12f, 0.99f, 0.82f);
        for (int i = 0; i < PageSize; i++) Cards.Add(CreateCard(_grid.transform, i));
        _map = new BoardMapView(_board.transform, Inspect, InspectSkillSide);
        _offensiveSkills = new BoardSkillPanel(_board.transform, BoardSkillSide.Offensive, 0.02f, 0.49f, InspectSkill);
        _defensiveSkills = new BoardSkillPanel(_board.transform, BoardSkillSide.Defensive, 0.51f, 0.98f, InspectSkill);
        _navigation = Element("Navigation", _board.transform);
        _navigation.AddComponent<RectTransform>();
        Anchors(_navigation, 0, 0, 1, 0.1f);
        _previous = Button(_navigation.transform, "Previous", "PREV", 0.04f, 0.26f, Previous, out _);
        _next = Button(_navigation.transform, "Next", "NEXT", 0.74f, 0.96f, Next, out _);
        _pageText = Text(_navigation.transform, "Page", "", 12);
        Anchors(_pageText.gameObject, 0.27f, 0, 0.73f, 1);
        _refresh = Button(boardArea.transform, "Refresh", "REFRESH", 0.77f, 0.97f,
            () => BoardSync.Request(_page), out _);
        Anchors(_refresh.gameObject, 0.65f, 0.91f, 0.81f, 0.99f);
        _resetBoard = Button(boardArea.transform, "ResetBoard", "RESET BOARD", 0.83f, 0.99f, InspectReset, out _);
        Anchors(_resetBoard.gameObject, 0.83f, 0.91f, 0.99f, 0.99f);
        Anchors(_summary.gameObject, 0.02f, 0.91f, 0.62f, 0.99f);
        _inspection = Element("InspectNode", _board.transform);
        _inspection.AddComponent<Image>().color = AscendantTheme.Window;
        Anchors(_inspection, 0.16f, 0.18f, 0.84f, 0.8f);
        _inspectionCost = Text(_inspection.transform, "Cost", "", 14);
        Anchors(_inspectionCost.gameObject, 0.04f, 0.82f, 0.96f, 0.96f);
        _inspectionText = Text(_inspection.transform, "Details", "", 18);
        _inspectionRank = Text(_inspection.transform, "Rank", "", 18);
        Anchors(_inspectionRank.gameObject, 0.10f, 0.36f, 0.54f, 0.52f);
        _increase = Button(_inspection.transform, "Increase", "+", 0.58f, 0.72f, () => ChangeRank(1), out var plusLabel);
        _decrease = Button(_inspection.transform, "Decrease", "-", 0.76f, 0.90f, () => ChangeRank(-1), out var minusLabel);
        foreach (Button change in new[] { _increase, _decrease })
            Anchors(change.gameObject, change == _increase ? 0.58f : 0.76f, 0.36f,
                change == _increase ? 0.72f : 0.90f, 0.52f);
        plusLabel.fontSize = plusLabel.fontSizeMax = minusLabel.fontSize = minusLabel.fontSizeMax = 22;
        _back = Button(_inspection.transform, "Back", "BACK", 0.05f, 0.45f,
            CloseInspection, out _);
        Anchors(_back.gameObject, 0.05f, 0.04f, 0.45f, 0.19f);
        _confirm = Button(_inspection.transform, "Confirm", "", 0.55f, 0.95f,
            ConfirmChange, out TextMeshProUGUI confirmLabel);
        _confirmLabel = confirmLabel;
        Anchors(_confirm.gameObject, 0.55f, 0.04f, 0.95f, 0.19f);
        _skillInspection = TeleportSettingsPanel.Element("InspectSkill", _board.transform, 0.10f, 0.24f, 0.90f, 0.81f);
        Image skillBackground = _skillInspection.AddComponent<Image>();
        skillBackground.color = AscendantTheme.Window;
        AscendantArt.Button(skillBackground);
        _skillIcon = TeleportSettingsPanel.Element("Icon", _skillInspection.transform, 0.40f, 0.72f, 0.60f, 0.94f).AddComponent<Image>();
        _skillIcon.preserveAspect = true;
        _skillIcon.raycastTarget = false;
        _skillDetails = TeleportSettingsPanel.Label(_skillInspection.transform, "Details", "", 14, 0.05f, 0.29f, 0.95f, 0.71f);
        _skillDetails.richText = false;
        _skillDetails.alignment = TextAlignmentOptions.Center;
        _selectSkill = TeleportSettingsPanel.Button(_skillInspection.transform, "Select", 0.05f, 0.09f, 0.47f, 0.24f,
            SelectSkill, out var selectLabel);
        selectLabel.text = "SELECT";
        _clearSkill = TeleportSettingsPanel.Button(_skillInspection.transform, "Clear", 0.53f, 0.09f, 0.95f, 0.24f,
            ClearSkill, out var clearLabel);
        clearLabel.text = "CLEAR";
        var closeSkill = TeleportSettingsPanel.Button(_skillInspection.transform, "Back", 0.76f, 0.82f, 0.95f, 0.95f,
            () => { _inspectedSkill = null; Render(); }, out var closeLabel);
        closeLabel.text = "BACK";
        SigilPanel.Create(_panel.transform);
        Render();
        _panel.SetActive(false);
    }

    internal static void Show()
    {
        if (_panel == null || _panel.activeSelf) return;
        _panel.SetActive(true);
        BoardSync.Request(_page);
        SigilPanel.Show();
    }

    internal static void Hide()
    {
        Inspection.Clear();
        _resumeNode = null;
        _inspectedSkill = null;
        if (_inspection != null) _inspection.SetActive(false);
        SigilPanel.Hide();
        if (_panel != null) _panel.SetActive(false);
    }

    internal static void Available()
    {
        if (!_pending && _snapshot is null)
            _message = "PASSIVE BOARD READY\n\nOpen this tab to request the board.";
        Render();
    }

    internal static void RefreshAvailability() => Render();

    internal static void Pending(bool action)
    {
        _pending = true;
        _pendingMessage = action ? "UPDATING BOARD... SERVER VALIDATION PENDING" : "LOADING BOARD...";
        Render();
    }

    internal static void Unavailable(string message, bool resetPage = false)
    {
        Inspection.Clear();
        _resumeNode = null;
        _pending = false;
        _snapshot = null;
        _inspectedSkill = null;
        if (resetPage) _page = 0;
        _message = message;
        Render();
    }

    internal static void SetSnapshot(BoardSnapshotView snapshot)
    {
        Inspection.Clear();
        _pending = false;
        _snapshot = snapshot;
        if (_resumeNode is int id)
        {
            int index = snapshot.Nodes.ToList().FindIndex(node => node.Id == id);
            Inspection.Select(snapshot, index, false);
            _resumeNode = null;
        }
        _page = snapshot.Page;
        Render();
    }

    internal static void SetGlyph(SigilSnapshotView snapshot)
    {
        Glyph.Update(snapshot);
        Render();
    }

    internal static void GlyphUnavailable()
    {
        Glyph.Unavailable();
        Render();
    }

    internal static void Reset()
    {
        DestroyView();
        _snapshot = null;
        Glyph.Reset();
        _message = "PASSIVE BOARD UNAVAILABLE\n\nNo enabled board announcement received from the server.";
        _pending = false;
        _pendingMessage = "";
        _page = 0;
    }

    internal static void DestroyView()
    {
        if (_panel != null) UnityEngine.Object.Destroy(_panel);
        _panel = null;
        _empty = null;
        _emptyText = null;
        _board = null;
        _grid = null;
        _navigation = null;
        _map = null;
        _summary = null;
        _notice = null;
        _statsText = null;
        _offensiveSkills = _defensiveSkills = null;
        _skillInspection = null;
        _skillIcon = null;
        _skillDetails = null;
        _selectSkill = _clearSkill = null;
        _inspectedSkill = null;
        _nextSkillVisualRefresh = 0;
        _pageText = null;
        _previous = null;
        _next = null;
        _refresh = null;
        Cards.Clear();
        Inspection.Clear();
        _inspection = null;
        _inspectionText = null;
        _inspectionCost = _inspectionRank = null;
        _confirm = null;
        _confirmLabel = null;
        _increase = _decrease = _back = _resetBoard = null;
        _resumeNode = null;
    }

    private static void Render()
    {
        if (_empty == null || _emptyText == null || _board == null || _summary == null ||
            _notice == null || _pageText == null || _previous == null || _next == null || _refresh == null ||
            _inspection == null || _inspectionText == null || _confirm == null || _confirmLabel == null ||
            _grid == null || _navigation == null || _map is null || _inspectionCost == null ||
            _inspectionRank == null || _increase == null || _decrease == null || _back == null) return;
        _refresh.interactable = !_pending && BoardSync.CanRequest;
        BoardSnapshotView? snapshot = _snapshot;
        _empty.SetActive(snapshot is null);
        _board.SetActive(snapshot is not null);
        _emptyText.text = _pending ? _pendingMessage : _message;
        if (_statsText != null)
            _statsText.text = snapshot is null ? "Board stats unavailable" :
                BoardStatsDisplay.Totals(snapshot, Glyph) +
                (snapshot.EffectsApplied ? "\nBoard effects active" : "\nBoard effects not active");
        bool inspecting = Inspection.TryGet(snapshot, out BoardNodeView inspected);
        bool resetting = Inspection.IsReset(snapshot);
        bool inspectingSkill = _inspectedSkill.HasValue && snapshot is not null;
        if (_skillInspection != null) _skillInspection.SetActive(inspectingSkill);
        if (inspectingSkill) RenderSkillInspection();
        _inspection.SetActive(inspecting || resetting);
        if (_resetBoard != null)
            _resetBoard.interactable = !_pending && !inspecting && !resetting && !inspectingSkill &&
                BoardSync.CanRequest && snapshot?.RespecAvailable == true;
        _inspectionCost.gameObject.SetActive(inspecting);
        _inspectionRank.gameObject.SetActive(inspecting);
        _increase.gameObject.SetActive(inspecting);
        _decrease.gameObject.SetActive(inspecting);
        _back.interactable = !_pending;
        if (snapshot is null) return;
        bool map = snapshot.TotalNodes <= BoardMapAssembler.MaximumMapNodes && snapshot.Nodes.Count == snapshot.TotalNodes;
        _grid.SetActive(!map);
        _navigation.SetActive(!map);
        _map.SetVisible(map);
        if (map) _map.Render(snapshot, _pending, inspecting || resetting || inspectingSkill, Glyph);
        bool skillPanels = map && snapshot.TotalNodes == 50;
        if (_offensiveSkills != null) _offensiveSkills.SetVisible(skillPanels);
        if (_defensiveSkills != null) _defensiveSkills.SetVisible(skillPanels);
        if (skillPanels)
        {
            _offensiveSkills?.Render(snapshot, _pending, inspecting || resetting || inspectingSkill);
            _defensiveSkills?.Render(snapshot, _pending, inspecting || resetting || inspectingSkill);
        }
        _summary.text = $"PARAGON BOARD  |  {snapshot.AvailablePoints} POINTS AVAILABLE  |  {snapshot.SpentPoints} SPENT";
        string effects = snapshot.EffectsApplied
            ? "SERVER CONFIRMS PASSIVE EFFECTS ACTIVE"
            : "EFFECTS NOT CONFIRMED BY SERVER — PLANNED BONUSES ONLY";
        _notice.text = _pending ? _pendingMessage : snapshot.TotalNodes == 50
            ? "OFFENSE  <  GLYPH  >  DEFENSE\nRANK 5 UNLOCKS NEIGHBORS  |  LIT LINKS: OPEN PATH"
            : effects + (map
            ? "  |  RED: OPEN PATH  |  SCROLL TO EXPLORE"
            : "  |  SERVER VALIDATES ALL BOARD CHANGES");
        _pageText.text = $"{snapshot.Page + 1} / {snapshot.PageCount}  |  {snapshot.TotalNodes} NODES";
        _previous.interactable = !_pending && !inspecting && !resetting && !inspectingSkill && snapshot.Page > 0;
        _next.interactable = !_pending && !inspecting && !resetting && !inspectingSkill && snapshot.Page + 1 < snapshot.PageCount;
        _refresh.interactable = _refresh.interactable && !inspecting && !resetting && !inspectingSkill;
        if (resetting)
        {
            Anchors(_inspectionText.gameObject, 0.04f, 0.30f, 0.96f, 0.96f);
            _inspectionText.text = $"RESET THE ENTIRE BOARD?\n\nRefund all {snapshot.SpentPoints} spent points.\n" +
                "Your earned points, XP and equipped glyph are kept.\n\nThis change is saved by the server.";
            _confirmLabel.text = "RESET BOARD";
            _confirm.interactable = !_pending && BoardSync.CanRequest && snapshot.RespecAvailable;
        }
        if (inspecting)
        {
            int cost = (Inspection.DraftPoints - inspected.Points) * inspected.PointCost;
            _inspectionCost.text = $"COST: {cost}  |  AVAILABLE POINTS: {snapshot.AvailablePoints - cost}";
            Anchors(_inspectionText.gameObject, 0.04f, 0.57f, 0.96f, 0.79f);
            _inspectionText.text = $"{BoardStatsDisplay.Name(inspected.Stat)}  " +
                BoardStatsDisplay.Bonuses(inspected.Stat, inspected.BonusBasisPoints * Inspection.DraftPoints) +
                (BoardStatEffects.IsPaired(inspected.Stat)
                    ? "\nAt 10/10: " + BoardStatsDisplay.Bonuses(inspected.Stat, inspected.BonusBasisPoints * 10) : "");
            _inspectionRank.text = $"Rank {Inspection.DraftPoints}/{BoardInspection.MaximumRank(snapshot, inspected.Id)}";
            bool editable = !_pending && BoardSync.CanRequest;
            _increase.interactable = Inspection.CanChange(snapshot, 1, editable);
            _decrease.interactable = Inspection.CanChange(snapshot, -1, editable);
            _confirmLabel.text = Inspection.Saving ? "SAVING..." : "SAVE";
            _confirm.interactable = editable && !Inspection.Saving && Inspection.DraftPoints != inspected.Points;
        }
        for (int index = 0; index < Cards.Count; index++)
        {
            NodeCard card = Cards[index];
            bool visible = index < snapshot.Nodes.Count;
            card.Root.SetActive(visible);
            if (!visible) continue;
            BoardNodeView node = snapshot.Nodes[index];
            card.Name.text = $"{StatName(node.Stat)} R{node.Rank} #{node.Id}";
            card.Bonus.text = "PLAN " + BoardStatsDisplay.Bonuses(node.Stat, node.BonusBasisPoints);
            card.ActionLabel.text = node.Allocated ? "ALLOCATED · INSPECT" : node.CanAllocate ? "AVAILABLE · INSPECT" : "LOCKED · INSPECT";
            card.Action.interactable = !_pending && !inspecting && !resetting && !inspectingSkill;
        }
    }

    private static string StatName(BoardStatView stat) => BoardStatsDisplay.Name(stat).ToUpperInvariant();

    internal static void UpdateSkillVisuals()
    {
        if (!IsVisible || _snapshot is null || Time.realtimeSinceStartup < _nextSkillVisualRefresh) return;
        _nextSkillVisualRefresh = Time.realtimeSinceStartup + 1;
        Render();
    }

    private static void InspectSkill(int id)
    {
        if (_pending || _snapshot is null) return;
        _ = BoardSkillCatalog.Get(id);
        Inspection.Clear();
        _inspectedSkill = id;
        Render();
    }

    private static void InspectSkillSide(BoardSkillSide side)
    {
        if (_snapshot is null) return;
        int selected = BoardSkillUiState.SelectedId(_snapshot, side);
        InspectSkill(selected != 0 ? selected : BoardSkillCatalog.All.First(skill => skill.Side == side).Id);
    }

    private static void RenderSkillInspection()
    {
        if (_inspectedSkill is not int id || _skillDetails == null || _skillIcon == null ||
            _selectSkill == null || _clearSkill == null || _snapshot is null) return;
        BoardSkillDefinition skill = BoardSkillCatalog.Get(id);
        BoardSkillUiState state = BoardSkillUiState.For(_snapshot, id, _pending, BoardSync.CanRequest);
        _skillIcon.sprite = BoardSkillVisuals.Resolve(id);
        _skillDetails.text = $"{skill.Name}\n{skill.Boss} | {skill.Side}\n{skill.Description}\n" +
            (state.Unlocked ? state.Selected ? "SELECTED" : "ONE CHOICE IN THIS SOCKET" : "LOCKED - INVEST IN ORANGE NODE") +
            "\nUNIQUE SKILL ICON" +
            (state.PassiveReady ? "\nAUTO IN COMBAT | PER-SKILL COOLDOWN\nEXPERIMENTAL PASSIVE EFFECT" :
                "\nPASSIVE EFFECTS UNAVAILABLE ON THIS SERVER");
        _selectSkill.interactable = state.CanSelect;
        _clearSkill.interactable = state.CanClear;
    }

    private static void SelectSkill()
    {
        if (_inspectedSkill is int id && BoardSkillUiState.For(_snapshot, id, _pending, BoardSync.CanRequest).CanSelect)
            BoardSync.SelectSkill(id, 0);
    }

    private static void ClearSkill()
    {
        if (_inspectedSkill is int id && BoardSkillUiState.For(_snapshot, id, _pending, BoardSync.CanRequest).CanClear)
            BoardSync.ClearSkill(BoardSkillCatalog.Get(id).Side, 0);
    }

    private static NodeCard CreateCard(Transform parent, int index)
    {
        int column = index % 5;
        int row = index / 5;
        GameObject root = Element($"Node{index}", parent);
        Image background = root.AddComponent<Image>();
        background.color = AscendantTheme.Raised;
        AscendantArt.Button(background);
        Anchors(root, column / 5f + 0.006f, 1f - (row + 1) / 5f + 0.008f,
            (column + 1) / 5f - 0.006f, 1f - row / 5f - 0.008f);
        TextMeshProUGUI name = Text(root.transform, "Name", "", 11);
        Anchors(name.gameObject, 0.02f, 0.65f, 0.98f, 0.98f);
        TextMeshProUGUI bonus = Text(root.transform, "Bonus", "", 10);
        Anchors(bonus.gameObject, 0.02f, 0.36f, 0.98f, 0.65f);
        Button button = Button(root.transform, "Allocate", "", 0.03f, 0.97f,
            () => Inspect(index), out TextMeshProUGUI label);
        Anchors(button.gameObject, 0.03f, 0.03f, 0.97f, 0.35f);
        return new NodeCard(root, name, bonus, button, label);
    }

    private static void Inspect(int index)
    {
        if (Inspection.Select(_snapshot, index, _pending)) Render();
    }

    private static void CloseInspection()
    {
        if (_pending) return;
        Inspection.Clear();
        _resumeNode = null;
        Render();
    }

    private static void ConfirmChange()
    {
        BoardSnapshotView? snapshot = _snapshot;
        if (snapshot is not null && Inspection.IsReset(snapshot))
        {
            if (!Inspection.TryTakeReset(snapshot, !_pending && BoardSync.CanRequest)) return;
            BoardSync.ResetBoard(snapshot.Page);
            return;
        }
        if (!Inspection.TryBeginSave(snapshot, !_pending && BoardSync.CanRequest, out BoardNodeView node, out int delta)) return;
        _resumeNode = node.Id;
        int page = (node.Id - 1) / BoardProtocol.PageSize;
        if (delta > 0) BoardSync.Allocate(node.Id, page, delta);
        else BoardSync.Refund(node.Id, -delta, page);
    }

    private static void InspectReset()
    {
        if (Inspection.SelectReset(_snapshot, _pending || !BoardSync.CanRequest)) Render();
    }

    private static void ChangeRank(int delta)
    {
        if (Inspection.Change(_snapshot, delta, !_pending && BoardSync.CanRequest)) Render();
    }

    private static void Previous()
    {
        if (!_pending && _snapshot is not null && _snapshot.Page > 0) BoardSync.Request(_snapshot.Page - 1);
    }

    private static void Next()
    {
        if (!_pending && _snapshot is not null && _snapshot.Page + 1 < _snapshot.PageCount)
            BoardSync.Request(_snapshot.Page + 1);
    }

    private static GameObject Element(string name, Transform parent)
    {
        GameObject element = new(name);
        element.layer = parent.gameObject.layer;
        element.transform.SetParent(parent, false);
        return element;
    }

    private static Button Button(Transform parent, string name, string text, float left, float right,
        Action click, out TextMeshProUGUI label)
    {
        GameObject root = Element(name, parent);
        Image background = root.AddComponent<Image>();
        background.color = AscendantTheme.Button;
        AscendantArt.Button(background);
        Anchors(root, left, 0, right, 1);
        label = Text(root.transform, "Label", text, 10);
        Button button = root.AddComponent<Button>();
        button.onClick.AddListener((UnityAction)(() => click()));
        return button;
    }

    private static TextMeshProUGUI Text(Transform parent, string name, string value, float size)
    {
        GameObject element = Element(name, parent);
        TextMeshProUGUI label = element.AddComponent<TextMeshProUGUI>();
        label.text = value;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = 8;
        label.fontSizeMax = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = AscendantTheme.Text;
        label.raycastTarget = false;
        Anchors(element, 0, 0, 1, 1);
        return label;
    }

    private static void Anchors(GameObject element, float left, float bottom, float right, float top)
    {
        RectTransform rect = element.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

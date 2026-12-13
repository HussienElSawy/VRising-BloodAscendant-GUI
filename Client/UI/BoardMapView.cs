using BloodAscendant.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal sealed class BoardMapView
{
    private readonly GameObject _root;
    private readonly RectTransform _content;
    private readonly ScrollRect _scroll;
    private readonly Action<int> _inspect;
    private readonly Action<BoardSkillSide> _inspectSkills;
    private readonly Dictionary<int, (Image Icon, Image Empty, Button Button)> _sockets = new();
    private readonly List<(Image Image, Button Button, TextMeshProUGUI Label)> _nodes = new();
    private readonly List<(Image Image, BoardMapEdge Edge)> _edges = new();
    private readonly List<GameObject> _socketConnections = new();
    private GameObject? _glyph;
    private TextMeshProUGUI? _glyphLabel;
    private Image? _glyphEmpty;

    internal BoardMapView(Transform parent, Action<int> inspect, Action<BoardSkillSide> inspectSkills)
    {
        _inspect = inspect;
        _inspectSkills = inspectSkills;
        _root = Element("BoardMap", parent);
        Image background = _root.AddComponent<Image>();
        background.color = AscendantTheme.Ink;
        RectTransform root = _root.GetComponent<RectTransform>();
        root.anchorMin = new Vector2(0.01f, 0.12f);
        root.anchorMax = new Vector2(0.99f, 0.82f);
        root.offsetMin = root.offsetMax = Vector2.zero;
        _root.AddComponent<RectMask2D>();
        _scroll = _root.AddComponent<ScrollRect>();
        _scroll.viewport = root;
        _scroll.horizontal = true;
        _scroll.vertical = true;
        _scroll.scrollSensitivity = 55;
        GameObject content = Element("Content", _root.transform);
        _content = content.AddComponent<RectTransform>();
        _content.anchorMin = _content.anchorMax = new Vector2(0.5f, 0.5f);
        _content.pivot = new Vector2(0.5f, 0.5f);
        _scroll.content = _content;
    }

    internal void SetVisible(bool visible) => _root.SetActive(visible);

    internal void Render(BoardSnapshotView snapshot, bool pending, bool inspecting, BoardGlyphState glyph)
    {
        _scroll.viewport.anchorMin = new Vector2(0.01f, snapshot.TotalNodes == 50 ? 0.24f : 0.12f);
        if (_nodes.Count != snapshot.Nodes.Count) Build(snapshot.Nodes.Count);
        foreach (var edge in _edges)
            edge.Image.color = BoardMapLayout.IsPathOpen(snapshot.Nodes[edge.Edge.First - 1].Points,
                snapshot.Nodes[edge.Edge.Second - 1].Points, snapshot.TotalNodes == 50, edge.Edge.First, edge.Edge.Second)
                ? AscendantTheme.Blood
                : AscendantTheme.Border;
        for (int i = 0; i < _nodes.Count; i++)
        {
            BoardNodeView node = snapshot.Nodes[i];
            BoardGridNodeKind kind = snapshot.TotalNodes == 50
                ? BoardMapLayout.NodeKind(node.Id) : BoardGridNodeKind.Normal;
            _nodes[i].Image.color = kind switch
            {
                BoardGridNodeKind.PowerfulStat => new Color(0.90f, 0.70f, 0.19f, 1),
                BoardGridNodeKind.ExtraSkill => new Color(0.88f, 0.36f, 0.10f, 1),
                _ => AscendantTheme.Raised
            };
            _nodes[i].Label.color = kind == BoardGridNodeKind.Normal ? Color.white : Color.black;
            _nodes[i].Button.interactable = !pending && !inspecting;
            if (snapshot.TotalNodes == 50)
                _nodes[i].Label.text = kind == BoardGridNodeKind.ExtraSkill ? $"{node.Points}/1" : BoardStatsDisplay.NodeLabel(node);
            if (_sockets.TryGetValue(node.Id, out var socket))
            {
                BoardSkillSide side = node.Id == 13 ? BoardSkillSide.Offensive : BoardSkillSide.Defensive;
                int selected = BoardSkillUiState.SelectedId(snapshot, side);
                socket.Empty.color = selected == 0 ? Color.grey : Color.clear;
                socket.Icon.gameObject.SetActive(selected != 0);
                if (selected != 0) socket.Icon.sprite = BoardSkillVisuals.Resolve(selected);
                socket.Button.interactable = !pending && !inspecting;
                socket.Button.enabled = node.Points > 0;
            }
        }
        if (_glyph != null) _glyph.SetActive(snapshot.TotalNodes == 50);
        if (_glyphLabel != null) _glyphLabel.text = glyph.Empty ? "" : glyph.Label;
        if (_glyphEmpty != null) _glyphEmpty.gameObject.SetActive(glyph.Empty);
        if (snapshot.TotalNodes == 50)
        {
            Rect viewport = _scroll.viewport.rect;
            BoardMapPoint size = BoardMapLayout.Size(50);
            if (viewport.width > 0 && viewport.height > 0)
                _content.localScale = Vector3.one * Mathf.Min(1, Mathf.Min(viewport.width / size.X, viewport.height / size.Y));
        }
        else _content.localScale = Vector3.one;
    }

    private void Build(int count)
    {
        foreach (var node in _nodes) UnityEngine.Object.Destroy(node.Image.gameObject);
        foreach (var edge in _edges) UnityEngine.Object.Destroy(edge.Image.gameObject);
        foreach (GameObject line in _socketConnections) UnityEngine.Object.Destroy(line);
        _socketConnections.Clear();
        _sockets.Clear();
        if (_glyph != null) UnityEngine.Object.Destroy(_glyph);
        _glyph = null;
        _glyphLabel = null;
        _glyphEmpty = null;
        _nodes.Clear();
        _edges.Clear();
        BoardMapPoint size = BoardMapLayout.Size(count);
        _content.sizeDelta = new Vector2(size.X, size.Y);
        if (count == 50)
        {
            foreach (int id in new[] { 15, 36 })
            {
                BoardMapPoint from = BoardMapLayout.Position(id, count);
                BoardMapPoint to = BoardMapLayout.GlyphPosition;
                GameObject line = Element("SocketConnection", _content);
                Image image = line.AddComponent<Image>();
                image.color = AscendantTheme.Blood;
                image.raycastTarget = false;
                Place(line.GetComponent<RectTransform>(), new Vector2((from.X + to.X) / 2, from.Y),
                    new Vector2(Mathf.Abs(from.X - to.X), 3));
                _socketConnections.Add(line);
            }
        }
        foreach (BoardMapEdge edge in BoardMapLayout.Connections(count))
        {
            BoardMapPoint[] route = BoardMapLayout.Route(edge, count);
            for (int segment = 1; segment < route.Length; segment++)
            {
                Vector2 a = new(route[segment - 1].X, route[segment - 1].Y);
                Vector2 b = new(route[segment].X, route[segment].Y), delta = b - a;
                GameObject line = Element("Connection", _content);
                Image image = line.AddComponent<Image>();
                image.raycastTarget = false;
                RectTransform rect = line.GetComponent<RectTransform>();
                Place(rect, (a + b) * 0.5f, new Vector2(delta.magnitude, 3));
                rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                _edges.Add((image, edge));
            }
        }
        for (int i = 0; i < count; i++)
        {
            int index = i;
            GameObject node = Element("Node" + (i + 1), _content);
            Image image = node.AddComponent<Image>();
            BoardGridNodeKind kind = count == 50 ? BoardMapLayout.NodeKind(i + 1) : BoardGridNodeKind.Normal;
            if (kind == BoardGridNodeKind.Normal) AscendantArt.Node(image);
            else AscendantArt.Button(image);
            RectTransform rect = node.GetComponent<RectTransform>();
            BoardMapPoint point = BoardMapLayout.Position(i + 1, count);
            float nodeSize = count == 50 ? kind == BoardGridNodeKind.Normal ? 52 : 56 : 36;
            Place(rect, new Vector2(point.X, point.Y), new Vector2(nodeSize, nodeSize));
            rect.localRotation = Quaternion.Euler(0, 0, count == 50 ? 0 : 45);
            Button button = node.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener((UnityAction)(() => _inspect(index)));
            GameObject textObject = Element("Label", node.transform);
            TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
            text.text = "HPSAM"[i % BoardMapLayout.Lanes].ToString();
            text.fontSize = count == 50 ? 10 : 14;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            RectTransform label = textObject.GetComponent<RectTransform>();
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = label.offsetMax = Vector2.zero;
            label.localRotation = Quaternion.Euler(0, 0, count == 50 ? 0 : -45);
            if (kind == BoardGridNodeKind.ExtraSkill)
            {
                label.anchorMax = new Vector2(1, 0.23f);
                BoardSkillSide side = i + 1 == 13 ? BoardSkillSide.Offensive : BoardSkillSide.Defensive;
                GameObject socket = TeleportSettingsPanel.Element("SkillSocket", node.transform, 0.16f, 0.28f, 0.84f, 0.96f);
                Image empty = socket.AddComponent<Image>();
                AscendantArt.EmptySocket(empty);
                empty.color = Color.grey;
                Image icon = TeleportSettingsPanel.Element("SelectedIcon", socket.transform, 0, 0, 1, 1).AddComponent<Image>();
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                icon.gameObject.SetActive(false);
                Button choose = socket.AddComponent<Button>();
                choose.transition = Selectable.Transition.None;
                empty.raycastTarget = true;
                choose.targetGraphic = empty;
                choose.onClick.AddListener((UnityAction)(() => _inspectSkills(side)));
                _sockets.Add(i + 1, (icon, empty, choose));
            }
            _nodes.Add((image, button, text));
        }
        if (count == 50)
        {
            _glyph = Element("GlyphSocket", _content);
            Image glyphImage = _glyph.AddComponent<Image>();
            AscendantArt.Button(glyphImage);
            glyphImage.color = AscendantTheme.Blood;
            glyphImage.raycastTarget = false;
            BoardMapPoint point = BoardMapLayout.GlyphPosition;
            Place(_glyph.GetComponent<RectTransform>(), new Vector2(point.X, point.Y), new Vector2(68, 68));
            _glyphEmpty = TeleportSettingsPanel.Element("EmptySocket", _glyph.transform, 0.14f, 0.14f, 0.86f, 0.86f).AddComponent<Image>();
            AscendantArt.EmptySocket(_glyphEmpty);
            _glyphEmpty.color = Color.grey;
            GameObject label = Element("Label", _glyph.transform);
            _glyphLabel = label.AddComponent<TextMeshProUGUI>();
            _glyphLabel.fontSize = 10;
            _glyphLabel.enableAutoSizing = true;
            _glyphLabel.fontSizeMin = 7;
            _glyphLabel.fontSizeMax = 10;
            _glyphLabel.richText = false;
            _glyphLabel.overflowMode = TextOverflowModes.Ellipsis;
            _glyphLabel.alignment = TextAlignmentOptions.Center;
            _glyphLabel.color = Color.white;
            _glyphLabel.raycastTarget = false;
            RectTransform rect = label.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        _scroll.verticalNormalizedPosition = count == 50 ? 0.5f : 0;
        _scroll.horizontalNormalizedPosition = count == 50 ? 0.5f : 0;
        AscendantMenu.ApplyTypography(_content);
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static GameObject Element(string name, Transform parent)
    {
        var element = new GameObject(name);
        element.layer = parent.gameObject.layer;
        element.transform.SetParent(parent, false);
        return element;
    }
}

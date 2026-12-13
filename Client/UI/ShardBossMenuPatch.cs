using BloodAscendant.Shared;
using HarmonyLib;
using ProjectM.UI;
using TMPro;
using UnityEngine;

namespace BloodAscendant.Client.UI;

[HarmonyPatch]
internal static class ShardBossMenuPatch
{
    private sealed class Label
    {
        private TextMeshProUGUI? _text;
        private string? _original, _written;
        internal void Apply(TextMeshProUGUI text, Func<string, string> format)
        {
            if (_text != text) { Restore(); _text = text; }
            if (_written is null || text.text != _written) _original = text.text;
            string value = format(_original!);
            if (text.text != value) text.text = value;
            _written = value;
        }
        internal void Restore()
        {
            if (_text != null && _written is not null && _text.text == _written) _text.text = _original!;
            _text = null;
            _original = _written = null;
        }
    }
    private static readonly Label Level = new(), Description = new();
    private static readonly Dictionary<IntPtr, (VBloodTrackingUnitEntry Entry, GameObject Root, TextMeshProUGUI Text)> Badges = new();
    private static bool _warned;
    private static float _nextBadges;

    [HarmonyPostfix]
    [HarmonyPatch(typeof(VBloodTrackingMenuMapperSystem), nameof(VBloodTrackingMenuMapperSystem.OnUpdate))]
    private static void Update(VBloodTrackingMenuMapperSystem __instance)
    {
        try
        {
            if (!ClientLifecycle.HasGameWorld || !ClientLifecycle.AcceptChatWorld(__instance.World)) return;
            VBloodTrackingMenu? menu = __instance.Menu;
            if (menu == null || !menu.gameObject.activeInHierarchy) return;
            ShardBossMenuSync.Request();
            ShardBossView? boss = ShardBossMenuSync.State.Find(__instance._SelectedVBloodUnit.GuidHash);
            if (boss is not null && menu.SelectedUnitLevelText != null && menu.SelectedUnitDescText != null)
            {
                Level.Apply(menu.SelectedUnitLevelText.Text, text => ShardBossMenuState.LevelLabel(text, boss.Level));
                if (ShardBossMenuState.HasVisibleLevel(menu.SelectedUnitLevelText.Text.text))
                    Description.Apply(menu.SelectedUnitDescText.Text, text =>
                        text + "\n\nBlood Ascendant\n" + boss.Summary);
                else Description.Restore();
            }
            else { Level.Restore(); Description.Restore(); }
            if (Time.realtimeSinceStartup >= _nextBadges)
            {
                _nextBadges = Time.realtimeSinceStartup + .25f;
                RefreshBadges(menu);
            }
            _warned = false;
        }
        catch (Exception exception)
        {
            if (!_warned) Plugin.Instance.Log.LogError($"Could not update V Blood menu tuning display: {exception}");
            _warned = true;
        }
    }

    private static void RefreshBadges(VBloodTrackingMenu menu)
    {
        foreach (var pair in Badges.Where(pair => pair.Value.Entry == null || pair.Value.Root == null).ToArray())
        {
            if (pair.Value.Root != null) UnityEngine.Object.Destroy(pair.Value.Root);
            Badges.Remove(pair.Key);
        }
        foreach (VBloodTrackingUnitEntry entry in menu.GetComponentsInChildren<VBloodTrackingUnitEntry>(true))
        {
            ShardBossView? boss = ShardBossMenuSync.State.Find(entry.UnitPrefabGuid.GuidHash);
            bool visible = boss is not null && entry.UnitState != VBloodUnitTrackingState.Hidden && boss.Level != 0;
            if (!Badges.TryGetValue(entry.Pointer, out var badge))
            {
                if (!visible || entry.NameText == null || entry.NameText.Text == null) continue;
                var root = new GameObject("BloodAscendant_ShardLevel") { layer = entry.gameObject.layer };
                RectTransform rect = root.AddComponent<RectTransform>();
                rect.SetParent(entry.transform, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 1);
                rect.anchoredPosition = new Vector2(-4, -4);
                rect.sizeDelta = new Vector2(70, 22);
                var text = root.AddComponent<TextMeshProUGUI>();
                text.font = entry.NameText.Text.font;
                text.fontSize = 14;
                text.color = AscendantTheme.Gold;
                text.alignment = TextAlignmentOptions.TopRight;
                text.raycastTarget = false;
                badge = (entry, root, text);
                Badges.Add(entry.Pointer, badge);
            }
            badge.Root.SetActive(visible);
            if (visible) badge.Text.text = "Lv. " + boss!.Level;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(VBloodTrackingMenuMapperSystem), nameof(VBloodTrackingMenuMapperSystem.OnMenuDisabled))]
    internal static void Reset()
    {
        Level.Restore();
        Description.Restore();
        foreach (var badge in Badges.Values)
            if (badge.Root != null) UnityEngine.Object.Destroy(badge.Root);
        Badges.Clear();
        _nextBadges = 0;
        _warned = false;
    }
}

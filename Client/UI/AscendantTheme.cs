using UnityEngine;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal static class AscendantTheme
{
    internal static readonly Color Ink = new(0.006f, 0.008f, 0.012f, 1);
    internal static readonly Color Window = new(0.008f, 0.011f, 0.016f, 0.99f);
    internal static readonly Color Header = new(0.006f, 0.008f, 0.012f, 1);
    internal static readonly Color Surface = new(0.025f, 0.035f, 0.050f, 1);
    internal static readonly Color Raised = new(0.040f, 0.058f, 0.078f, 1);
    internal static readonly Color Button = new(0.055f, 0.090f, 0.125f, 1);
    internal static readonly Color Active = new(0.36f, 0.045f, 0.060f, 1);
    internal static readonly Color Border = new(0.31f, 0.35f, 0.38f, 1);
    internal static readonly Color Gold = new(0.69f, 0.59f, 0.43f, 1);
    internal static readonly Color Text = new(0.90f, 0.88f, 0.85f, 1);
    internal static readonly Color Muted = new(0.59f, 0.60f, 0.61f, 1);
    internal static readonly Color Progress = new(0.56f, 0.11f, 0.14f, 1);
    internal static readonly Color Blood = new(0.78f, 0.055f, 0.085f, 1);
    internal static readonly Color Danger = new(0.32f, 0.055f, 0.070f, 1);
    internal static readonly Color HudBackground = new(0.015f, 0.020f, 0.028f, 0.88f);
    internal static readonly Color CapturedCard = new(0.14f, 0.19f, 0.24f, 1);
    internal static readonly Color LockedCard = new(0.06f, 0.07f, 0.08f, 1);

    internal static void Outline(GameObject element)
    {
        UnityEngine.UI.Outline outline = element.AddComponent<UnityEngine.UI.Outline>();
        outline.effectColor = Border;
        outline.effectDistance = new Vector2(1, -1);
    }
}

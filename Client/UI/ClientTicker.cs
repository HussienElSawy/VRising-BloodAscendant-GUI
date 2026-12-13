using UnityEngine;
using BloodAscendant.Client.Visuals;

namespace BloodAscendant.Client.UI;

// Drives per-frame interface updates independently of game UI system callbacks.
public sealed class ClientTicker : MonoBehaviour
{
    public ClientTicker(IntPtr handle) : base(handle) { }

    public void Update() => ClientLifecycle.Tick();

    public void LateUpdate() => BloodMoonTint.Update(ClientLifecycle.HasGameWorld);
}
using System.Security.Cryptography;
using BloodAscendant.Shared;
using Unity.Entities;

namespace BloodAscendant.Client.UI;

internal static class ShardBossMenuSync
{
    internal static readonly ShardBossMenuState State = new();
    private static World? _world;
    private static bool _enabled;
    private static int _attempts;
    private static long _nextAttempt;
    internal static void SetWorld(World world) => _world = world;
    internal static void Enable() { _enabled = true; _attempts = 0; _nextAttempt = 0; }
    internal static void Request()
    {
        long now = Environment.TickCount64;
        if (State.Expire(now)) Plugin.Instance.Log.LogWarning("Shard menu settings request timed out; keeping native display.");
        if (!_enabled || _world is null || State.Ready || State.Pending || _attempts >= 3 || now < _nextAttempt) return;
        _attempts++;
        _nextAttempt = now + 1000;
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        try
        {
            ClientNetwork.Send(_world, ShardBossProtocol.CreateRequest(nonce));
            State.Begin(nonce, now);
        }
        catch (Exception exception) { Plugin.Instance.Log.LogWarning($"Could not request shard menu settings: {exception.Message}"); }
    }
    internal static void Receive(string text)
    {
        if (!State.Receive(text, Environment.TickCount64))
            Plugin.Instance.Log.LogWarning("Ignored malformed, expired or unsolicited shard menu settings.");
    }
    internal static void Reset()
    { State.Reset(); _world = null; _enabled = false; _attempts = 0; _nextAttempt = 0; }
}

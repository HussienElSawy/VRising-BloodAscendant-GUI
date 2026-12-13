using HarmonyLib;
using BloodAscendant.Shared;
using ProjectM.Network;
using ProjectM.UI;
using Unity.Collections;
using Unity.Entities;

namespace BloodAscendant.Client.UI;

[HarmonyPatch(typeof(ClientChatSystem), nameof(ClientChatSystem.OnUpdate))]
internal static class ServerAnnouncementPatch
{
    private const string Announcement =
        "[Blood Ascendant] Server connected. Combat summoning is unavailable.";
    private const string LegacyAnnouncement =
        "[Blood Ascendant] Server connected. Familiar collection is not available yet.";
    private static bool _warnedRejected;

    internal static void Reset() => _warnedRejected = false;

    private static bool IsZeroId(NetworkId id) =>
        id.Type == NetworkIdType.None && id.Normal_Index == 0 && id.MegaStatic_PrefabGUID == 0;

    private static void Prefix(ClientChatSystem __instance)
    {
        try
        {
            if (!ClientLifecycle.AcceptChatWorld(__instance.World) ||
                __instance._ReceiveChatMessagesQuery.IsEmpty)
            {
                return;
            }
            NativeArray<Entity> messages = __instance._ReceiveChatMessagesQuery.ToEntityArray(Allocator.Temp);
            try
            {
                EntityManager entities = __instance.EntityManager;
                foreach (Entity entity in messages)
                {
                    if (!entities.HasComponent<ChatMessageServerEvent>(entity))
                    {
                        continue;
                    }

                    ChatMessageServerEvent message = entities.GetComponentData<ChatMessageServerEvent>(entity);
                    if (message.MessageType != ServerChatMessageType.System) continue;
                    string text = message.MessageText.Value;
                    bool announcement = string.Equals(text, Announcement, StringComparison.Ordinal) ||
                        string.Equals(text, LegacyAnnouncement, StringComparison.Ordinal);
                    bool enabled = string.Equals(text, CollectionProtocol.EnabledAnnouncement, StringComparison.Ordinal);
                    bool credentialFrame = text.StartsWith(CollectionProtocol.Prefix + "|K|", StringComparison.Ordinal);
                    bool collectionFrame = text.StartsWith(CollectionProtocol.Prefix + "|C|", StringComparison.Ordinal);
                    bool familiarProgress = text.StartsWith(FamiliarProgressProtocol.ResponsePrefix, StringComparison.Ordinal);
                    bool hudStatus = text.StartsWith(FamiliarProgressProtocol.HudResponsePrefix, StringComparison.Ordinal);
                    bool characterStats = text.StartsWith(CharacterStatsProtocol.ResponsePrefix, StringComparison.Ordinal);
                    bool shardEnabled = text == ShardBossProtocol.EnabledAnnouncement;
                    bool shardSettings = text.StartsWith(ShardBossProtocol.ResponsePrefix, StringComparison.Ordinal);
                    bool errorFrame = text.StartsWith(CollectionProtocol.Prefix + "|E|", StringComparison.Ordinal);
                    bool familiarReceipt = text.StartsWith(CollectionProtocol.Prefix + "|L|", StringComparison.Ordinal);
                    bool familiarCooldown = text.StartsWith(CollectionProtocol.FamiliarCooldownPrefix, StringComparison.Ordinal);
                    bool familiarAvailability = text.StartsWith(CollectionProtocol.Prefix + "|V|", StringComparison.Ordinal) ||
                        text.StartsWith(CollectionProtocol.Prefix + "|W|", StringComparison.Ordinal);
                    bool boardEnabled = string.Equals(text, BoardProtocol.EnabledAnnouncement, StringComparison.Ordinal);
                    bool boardCredential = text.StartsWith(BoardProtocol.Prefix + "|K|", StringComparison.Ordinal);
                    bool boardFrame = text.StartsWith(BoardProtocol.Prefix + "|B|", StringComparison.Ordinal);
                    bool boardError = text.StartsWith(BoardProtocol.Prefix + "|E|", StringComparison.Ordinal);
                    bool sigilEnabled = string.Equals(text, SigilProtocol.EnabledAnnouncement, StringComparison.Ordinal);
                    bool sigilCredential = text.StartsWith(SigilProtocol.Prefix + "|K|", StringComparison.Ordinal);
                    bool sigilItem = text.StartsWith(SigilProtocol.Prefix + "|I|", StringComparison.Ordinal);
                    bool sigilSlots = text.StartsWith(SigilProtocol.Prefix + "|L|", StringComparison.Ordinal);
                    bool sigilError = text.StartsWith(SigilProtocol.Prefix + "|X|", StringComparison.Ordinal);
                    bool challengeEnabled = string.Equals(text, CredentialHandshakeProtocol.EnabledAnnouncement, StringComparison.Ordinal);
                    bool teleport = text.StartsWith(TeleportProtocol.Prefix + "|R|", StringComparison.Ordinal);
                    bool teleportError = text.StartsWith(TeleportProtocol.Prefix + "|X|", StringComparison.Ordinal);
                    bool teleportInvalidation = text == TeleportProtocol.Invalidation;
                    bool challengeReply = text.StartsWith(CredentialHandshakeProtocol.Prefix + "|K|", StringComparison.Ordinal) ||
                        text.StartsWith(CredentialHandshakeProtocol.Prefix + "|E|", StringComparison.Ordinal);
                    if (!announcement && !enabled && !credentialFrame && !collectionFrame && !familiarProgress && !hudStatus && !characterStats && !shardEnabled && !shardSettings && !errorFrame && !familiarReceipt && !familiarAvailability && !familiarCooldown &&
                        !boardEnabled && !boardCredential && !boardFrame && !boardError &&
                        !sigilEnabled && !sigilCredential && !sigilItem && !sigilSlots && !sigilError &&
                        !challengeEnabled && !challengeReply && !teleport && !teleportError && !teleportInvalidation) continue;

                    if (!entities.HasComponent<ReceiveNetworkEventTag>(entity) ||
                        !IsZeroId(message.FromUser) || !IsZeroId(message.FromCharacter))
                    {
                        if (!_warnedRejected)
                        {
                            Plugin.Instance.Log.LogWarning("Ignored a Blood Ascendant system message with unexpected network event metadata.");
                            _warnedRejected = true;
                        }
                        entities.DestroyEntity(entity);
                        continue;
                    }

                    if (shardEnabled || shardSettings)
                    {
                        if (shardEnabled) ShardBossMenuSync.Enable();
                        else ShardBossMenuSync.Receive(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (teleport || teleportError || teleportInvalidation)
                    {
                        if (teleportInvalidation) TeleportSync.Invalidate();
                        else if (teleport) TeleportSync.Receive(text);
                        else TeleportSync.ReceiveError(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (announcement)
                    {
                        FamiliarCollectionPanel.MarkServerConnected();
                        entities.DestroyEntity(entity);
                    }
                    else if (enabled)
                    {
                        CollectionSync.Enable();
                        CredentialSync.FeatureAnnounced();
                        entities.DestroyEntity(entity);
                    }
                    else if (credentialFrame)
                    {
                        // Unsolicited credentials cannot be bound to a verified connection generation.
                        entities.DestroyEntity(entity);
                    }
                    else if (collectionFrame)
                    {
                        CollectionSync.Receive(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (familiarProgress)
                    {
                        CollectionSync.ReceiveFamiliarProgress(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (characterStats)
                    {
                        CollectionSync.ReceiveCharacterStats(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (hudStatus)
                    {
                        CollectionSync.ReceiveHud(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (familiarCooldown)
                    {
                        CollectionSync.ReceiveCooldown(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (errorFrame)
                    {
                        CollectionSync.ReceiveError(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (familiarReceipt)
                    {
                        CollectionSync.ReceiveFamiliarReceipt(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (familiarAvailability)
                    {
                        CollectionSync.ReceiveFamiliarAvailability(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (boardEnabled)
                    {
                        BoardSync.Enable();
                        CredentialSync.FeatureAnnounced();
                        entities.DestroyEntity(entity);
                    }
                    else if (boardCredential)
                    {
                        entities.DestroyEntity(entity);
                    }
                    else if (boardFrame)
                    {
                        BoardSync.Receive(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (boardError)
                    {
                        BoardSync.ReceiveError(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (sigilEnabled)
                    {
                        SigilSync.Enable();
                        CredentialSync.FeatureAnnounced();
                        entities.DestroyEntity(entity);
                    }
                    else if (sigilCredential)
                    {
                        entities.DestroyEntity(entity);
                    }
                    else if (sigilItem || sigilSlots)
                    {
                        SigilSync.Receive(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (sigilError)
                    {
                        SigilSync.ReceiveError(text);
                        entities.DestroyEntity(entity);
                    }
                    else if (challengeEnabled)
                    {
                        CredentialSync.Enable();
                        entities.DestroyEntity(entity);
                    }
                    else if (challengeReply)
                    {
                        CredentialSync.Receive(text);
                        entities.DestroyEntity(entity);
                    }
                }
            }
            finally
            {
                messages.Dispose();
            }
        }
        catch (Exception exception)
        {
            Plugin.Instance.Log.LogError($"Could not process Blood Ascendant server announcement: {exception}");
        }
    }
}

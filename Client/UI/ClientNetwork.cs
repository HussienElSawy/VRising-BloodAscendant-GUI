using Il2CppInterop.Runtime;
using ProjectM;
using ProjectM.Network;
using Unity.Collections;
using Unity.Entities;

namespace BloodAscendant.Client.UI;

internal static class ClientNetwork
{
    internal static void Send(World? world, string frame)
    {
        if (world is null || !world.IsCreated ||
            !ConsoleShared.TryGetLocalUserInCurrentWorld(out Entity user, world) ||
            !ConsoleShared.TryGetLocalCharacterInCurrentWorld(out Entity character, world) ||
            user == Entity.Null || character == Entity.Null)
            throw new InvalidOperationException("The local player is not available yet.");
        EntityManager entities = world.EntityManager;
        if (!entities.Exists(user) || !entities.Exists(character) || !entities.HasComponent<NetworkId>(user))
            throw new InvalidOperationException("The local player network identity is not available yet.");
        var message = new ChatMessageEvent
        {
            MessageText = new FixedString512Bytes(frame),
            MessageType = ChatMessageType.Local,
            ReceiverEntity = entities.GetComponentData<NetworkId>(user)
        };
        ComponentType[] components =
        {
            ComponentType.ReadOnly(Il2CppType.Of<FromCharacter>()),
            ComponentType.ReadOnly(Il2CppType.Of<NetworkEventType>()),
            ComponentType.ReadOnly(Il2CppType.Of<SendNetworkEventTag>()),
            ComponentType.ReadOnly(Il2CppType.Of<ChatMessageEvent>())
        };
        Entity outgoing = entities.CreateEntity(components);
        try
        {
            entities.SetComponentData(outgoing, new FromCharacter { User = user, Character = character });
            entities.SetComponentData(outgoing, new NetworkEventType
            {
                EventId = NetworkEvents.EventId_ChatMessageEvent,
                IsAdminEvent = false,
                IsDebugEvent = false
            });
            entities.SetComponentData(outgoing, message);
        }
        catch
        {
            entities.DestroyEntity(outgoing);
            throw;
        }
    }
}

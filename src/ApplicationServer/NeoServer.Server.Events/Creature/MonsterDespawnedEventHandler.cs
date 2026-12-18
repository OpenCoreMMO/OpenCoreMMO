using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Creatures.Events.Monster;

namespace NeoServer.Server.Events.Creature;

/// <summary>
///     Takes a despawned monster off the map. A monster from a spawn then waits for its spawn time, the same as after a
///     death, before its spawn brings it back.
/// </summary>
public class MonsterDespawnedEventHandler(IMap map, ICreatureGameInstance creatureGameInstance)
    : IApplicationEventHandler<MonsterDespawnedEvent>
{
    public void Handle(MonsterDespawnedEvent @event)
    {
        if (@event is null) return;

        var monster = @event.Monster;

        map.RemoveCreature(monster);

        // Monsters without a spawn, such as summons, are not kept for a respawn
        creatureGameInstance.AddKilledMonsters(monster);
    }
}

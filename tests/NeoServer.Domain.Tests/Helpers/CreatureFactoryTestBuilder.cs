using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Creatures.Factories;
using NeoServer.Domain.Creatures.Monster;
using NeoServer.Domain.Tests.Server;
using NeoServer.Domain.World.Services;
using Serilog.Core;
using PathFinder = NeoServer.Domain.World.Map.PathFinder;

namespace NeoServer.Domain.Tests.Helpers;

/// <summary>
///     Builds the real creature factory, backed by real monster and NPC factories that know only the given types.
/// </summary>
public static class CreatureFactoryTestBuilder
{
    public static ICreatureFactory Build(IMap map, ICreatureGameInstance creatureGameInstance,
        IMonsterType[] monsterTypes = null, INpcType[] npcTypes = null)
    {
        var monsterTypeStore = new MonsterTypeStore();
        foreach (var monsterType in monsterTypes ?? [])
        {
            monsterTypeStore.AddOrUpdate(monsterType.Name, monsterType);
        }

        var npcTypeStore = new NpcTypeStore();
        foreach (var npcType in npcTypes ?? [])
        {
            npcTypeStore.AddOrUpdate(npcType.Name, npcType);
        }

        var mapTool = new MapTool(map, new PathFinder(map));

        var monsterFactory = new MonsterFactory(monsterTypeStore, Logger.None, mapTool, MonsterSpawnArea.Default);
        var npcFactory = new NpcFactory(Logger.None, ItemFactoryTestBuilder.Build(), npcTypeStore,
            new CoinTypeStore(), mapTool);

        return new CreatureFactory(monsterFactory, [], npcFactory, creatureGameInstance);
    }
}

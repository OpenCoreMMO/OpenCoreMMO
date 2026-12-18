using Moq;
using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Factories;
using NeoServer.Domain.Creatures.Monster;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.World.Models.Spawns;
using NeoServer.Domain.World.Services;
using Serilog;
using PathFinder = NeoServer.Domain.World.Map.PathFinder;

namespace NeoServer.Domain.Tests.Creature.Monster;

public class MonsterFactoryTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_from_a_spawn_roams_the_spawn_area_the_factory_was_configured_with()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var monsterTypeStore = new MonsterTypeStore();
        monsterTypeStore.AddOrUpdate("Rat", MonsterTestDataBuilder.Build(map: map, name: "Rat").Metadata);

        var monsterFactory = new MonsterFactory(monsterTypeStore, new Mock<ILogger>().Object,
            new MapTool(map, new PathFinder(map)), new MonsterSpawnArea(Radius: 10, FloorRange: 1));

        // Act
        var monster = monsterFactory.Create("Rat", new SpawnPoint(new Location(200, 200, 7), 60));

        // Assert
        monster.IsInsideSpawnArea(new Location(210, 200, 7)).Should().BeTrue();
        monster.IsInsideSpawnArea(new Location(211, 200, 7)).Should().BeFalse();
    }
}

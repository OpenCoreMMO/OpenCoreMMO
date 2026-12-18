using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Events;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.World.Models.Spawns;

namespace NeoServer.Domain.Tests.Creature.Monster;

public class MonsterSpawnAreaWalkTests
{
    private static readonly Location SpawnLocation = new(200, 200, 7);
    private static readonly Location EdgeOfSpawnArea = new(250, 200, 7);
    private static readonly Location OutsideSpawnArea = new(251, 200, 7);
    private static readonly Location InsideSpawnArea = new(249, 200, 7);

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Monster_does_not_take_a_random_step_out_of_its_spawn_area()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(EdgeOfSpawnArea),
            MapTestDataBuilder.CreateTile(OutsideSpawnArea));
        var monster = BuildMonsterAt(map, EdgeOfSpawnArea);

        // Act
        monster.DoRandomStep();

        // Assert
        monster.HasNextStep.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Monster_takes_a_random_step_that_stays_inside_its_spawn_area()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(EdgeOfSpawnArea),
            MapTestDataBuilder.CreateTile(InsideSpawnArea));
        var monster = BuildMonsterAt(map, EdgeOfSpawnArea);

        // Act
        monster.DoRandomStep();

        // Assert
        monster.HasNextStep.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Monster_does_not_flee_out_of_its_spawn_area()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(InsideSpawnArea),
            MapTestDataBuilder.CreateTile(EdgeOfSpawnArea), MapTestDataBuilder.CreateTile(OutsideSpawnArea));
        var monster = BuildMonsterAt(map, EdgeOfSpawnArea);
        SetEnemyAt(map, monster, InsideSpawnArea);

        // Act
        monster.Escape();

        // Assert
        monster.HasNextStep.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Monster_flees_inside_its_spawn_area()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(InsideSpawnArea),
            MapTestDataBuilder.CreateTile(EdgeOfSpawnArea), MapTestDataBuilder.CreateTile(OutsideSpawnArea));
        var monster = BuildMonsterAt(map, EdgeOfSpawnArea);
        SetEnemyAt(map, monster, OutsideSpawnArea);

        // Act
        monster.Escape();

        // Assert
        monster.HasNextStep.Should().BeTrue();
    }

    private static IMonster BuildMonsterAt(IMap map, Location location)
    {
        // Start from a fresh event aggregator so walking handlers left by other tests do not move the monster
        EventAggregatorTestHelper.SetupEventAggregator<CreatureStartedWalkingEvent>(_ => { });

        var monster = MonsterTestDataBuilder.Build(map: map, spawn: new SpawnPoint(SpawnLocation, 60));
        monster.SetNewLocation(location);
        map.PlaceCreature(monster);
        return monster;
    }

    private static void SetEnemyAt(IMap map, IMonster monster, Location location)
    {
        var enemy = PlayerTestDataBuilder.Build();
        enemy.SetNewLocation(location);
        map.PlaceCreature(enemy);

        monster.SetAttackTarget(enemy);
        monster.SetAsEnemy(enemy);
    }
}

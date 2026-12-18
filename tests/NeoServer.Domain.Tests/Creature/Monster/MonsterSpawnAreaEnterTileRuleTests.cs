using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.World.Models.Spawns;

namespace NeoServer.Domain.Tests.Creature.Monster;

public class MonsterSpawnAreaEnterTileRuleTests
{
    private static readonly Location SpawnLocation = new(200, 200, 7);
    private static readonly Location EdgeOfSpawnArea = new(250, 200, 7);
    private static readonly Location OutsideSpawnArea = new(251, 200, 7);
    private static readonly Location InsideSpawnArea = new(249, 200, 7);

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Spawn_area_does_not_stop_a_monster_from_entering_a_free_tile_outside_it()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(EdgeOfSpawnArea),
            MapTestDataBuilder.CreateTile(OutsideSpawnArea));
        var monster = BuildMonsterAt(map, EdgeOfSpawnArea);
        var tileOutside = map[OutsideSpawnArea];
        var rule = MonsterSpawnAreaEnterTileRule.RandomStep;

        // Act
        var monsterCanEnter = rule.CanEnter(tileOutside, monster);
        var canEnterFromTheEdge = rule.CanEnter(tileOutside, EdgeOfSpawnArea);

        // Assert
        monsterCanEnter.Should().BeTrue();
        canEnterFromTheEdge.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "Validation")]
    [ThreadBlocking]
    public void Spawn_area_rule_still_refuses_a_tile_taken_by_another_creature()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(EdgeOfSpawnArea),
            MapTestDataBuilder.CreateTile(InsideSpawnArea));
        var monster = BuildMonsterAt(map, EdgeOfSpawnArea);
        var player = PlayerTestDataBuilder.Build(map: map);
        player.SetNewLocation(InsideSpawnArea);
        map.PlaceCreature(player);
        var takenTile = map[InsideSpawnArea];
        var rule = MonsterSpawnAreaEnterTileRule.RandomStep;

        // Act
        var monsterCanEnter = rule.CanEnter(takenTile, monster);
        var canEnterFromTheEdge = rule.CanEnter(takenTile, EdgeOfSpawnArea);

        // Assert
        monsterCanEnter.Should().BeFalse();
        canEnterFromTheEdge.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Spawn_area_does_not_limit_the_steps_of_a_creature_that_is_not_a_monster()
    {
        // Arrange
        var farFromAnySpawn = new Location(1000, 1000, 7);
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(farFromAnySpawn));
        var player = PlayerTestDataBuilder.Build(map: map);
        var rule = new MonsterSpawnAreaEnterTileRule(PlayerEnterTileRule.Rule);

        // Act
        var playerCanStepThere = rule.ShouldIgnore(map[farFromAnySpawn], player);

        // Assert
        playerCanStepThere.Should().BeTrue();
    }

    private static IMonster BuildMonsterAt(IMap map, Location location)
    {
        var monster = MonsterTestDataBuilder.Build(map: map, spawn: new SpawnPoint(SpawnLocation, 60));
        monster.SetNewLocation(location);
        map.PlaceCreature(monster);
        return monster;
    }
}

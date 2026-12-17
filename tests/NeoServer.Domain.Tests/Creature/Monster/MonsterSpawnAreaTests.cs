using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Monster;
using NeoServer.Domain.World.Models.Spawns;

namespace NeoServer.Domain.Tests.Creature.Monster;

public class MonsterSpawnAreaTests
{
    private static readonly SpawnPoint Spawn = new(new Location(200, 200, 7), 60);

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(210, 200, 7)]
    [InlineData(190, 200, 7)]
    [InlineData(200, 210, 7)]
    [InlineData(200, 190, 7)]
    [InlineData(200, 200, 6)]
    [InlineData(200, 200, 8)]
    public void Location_within_the_configured_radius_and_floor_range_is_inside_the_area(ushort x, ushort y, byte z)
    {
        // Arrange
        var spawnArea = new MonsterSpawnArea(Radius: 10, FloorRange: 1);

        // Act
        var isInside = spawnArea.Contains(Spawn, new Location(x, y, z));

        // Assert
        isInside.Should().BeTrue();
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(211, 200, 7)]
    [InlineData(189, 200, 7)]
    [InlineData(200, 211, 7)]
    [InlineData(200, 189, 7)]
    [InlineData(200, 200, 5)]
    [InlineData(200, 200, 9)]
    public void Location_past_the_configured_radius_or_floor_range_is_outside_the_area(ushort x, ushort y, byte z)
    {
        // Arrange
        var spawnArea = new MonsterSpawnArea(Radius: 10, FloorRange: 1);

        // Act
        var isInside = spawnArea.Contains(Spawn, new Location(x, y, z));

        // Assert
        isInside.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Radius_of_zero_turns_the_distance_limit_off()
    {
        // Arrange
        var spawnArea = new MonsterSpawnArea(Radius: 0, FloorRange: 2);

        // Act
        var isInside = spawnArea.Contains(Spawn, new Location(1000, 1000, 7));

        // Assert
        isInside.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Radius_of_zero_keeps_the_floor_limit()
    {
        // Arrange
        var spawnArea = new MonsterSpawnArea(Radius: 0, FloorRange: 2);

        // Act
        var isInside = spawnArea.Contains(Spawn, new Location(200, 200, 10));

        // Assert
        isInside.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Floor_range_of_zero_turns_the_floor_limit_off()
    {
        // Arrange
        var spawnArea = new MonsterSpawnArea(Radius: 50, FloorRange: 0);

        // Act
        var isInside = spawnArea.Contains(Spawn, new Location(200, 200, 15));

        // Assert
        isInside.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Default_spawn_area_is_50_sqm_and_2_floors()
    {
        // Act
        var spawnArea = MonsterSpawnArea.Default;

        // Assert
        spawnArea.Should().Be(new MonsterSpawnArea(Radius: 50, FloorRange: 2));
    }
}

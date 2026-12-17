using System.Collections.Generic;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NeoServer.Domain.Common;
using NeoServer.Domain.Creatures.Monster;
using NeoServer.Server.Standalone.IoC.Modules;
using Xunit;

namespace NeoServer.Server.Tests.Configurations;

public class MonsterSpawnAreaSettingsTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public void Server_reads_the_monster_spawn_area_from_the_game_settings()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json")
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["game:monsterSpawnArea:radius"] = "30",
                ["game:monsterSpawnArea:floorRange"] = "1"
            })
            .Build();

        // Act
        var services = new ServiceCollection().AddConfigurations(configuration).BuildServiceProvider();

        // Assert
        services.GetRequiredService<MonsterSpawnArea>().Should().Be(new MonsterSpawnArea(Radius: 30, FloorRange: 1));
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Server_settings_file_sets_the_monster_spawn_area_to_50_sqm_and_2_floors()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().AddJsonFile("appsettings.json").Build();

        // Act
        var services = new ServiceCollection().AddConfigurations(configuration).BuildServiceProvider();

        // Assert
        services.GetRequiredService<GameConfiguration>().MonsterSpawnArea.Should()
            .Be(new MonsterSpawnArea(Radius: 50, FloorRange: 2));
    }
}

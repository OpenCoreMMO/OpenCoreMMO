using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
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

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Server_uses_the_default_monster_spawn_area_when_the_game_settings_leave_it_out()
    {
        // Arrange
        var settings = JsonNode.Parse(File.ReadAllText("appsettings.json"),
            documentOptions: new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
        settings["game"].AsObject().Remove("monsterSpawnArea");

        using var settingsWithoutSpawnArea = new MemoryStream(Encoding.UTF8.GetBytes(settings.ToJsonString()));
        var configuration = new ConfigurationBuilder().AddJsonStream(settingsWithoutSpawnArea).Build();

        // Act
        var services = new ServiceCollection().AddConfigurations(configuration).BuildServiceProvider();

        // Assert
        services.GetRequiredService<GameConfiguration>().MonsterSpawnArea.Should().BeNull();
        services.GetRequiredService<MonsterSpawnArea>().Should().Be(MonsterSpawnArea.Default);
    }
}

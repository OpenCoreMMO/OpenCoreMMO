using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NeoServer.Domain.Common;
using NeoServer.Domain.Creatures.Services;
using NeoServer.Server.Standalone.IoC.Modules;
using Xunit;

namespace NeoServer.Server.Tests.Configurations;

public class ExperienceStagesSettingsTests
{
    private const string StagesWithAnOpenEndedLastStage = """
        {
          "enabled": true,
          "stages": [
            { "minLevel": 1, "maxLevel": 10, "multiplier": 5.5 },
            { "minLevel": 20, "multiplier": 3 }
          ]
        }
        """;

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Server_reads_the_experience_stages_from_the_game_settings()
    {
        // Arrange
        var configuration = ConfigurationWithGameSettings(game =>
            game["experienceStages"] = JsonNode.Parse(StagesWithAnOpenEndedLastStage));

        // Act
        var services = new ServiceCollection().AddConfigurations(configuration).BuildServiceProvider();

        // Assert
        services.GetRequiredService<GameConfiguration>().ExperienceStages.Should().BeEquivalentTo(
            new ExperienceStagesConfiguration(true,
            [
                new ExperienceStageConfiguration(1, 10, 5.5m),
                new ExperienceStageConfiguration(20, null, 3)
            ]));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Server_gives_each_level_the_multiplier_of_the_stage_read_from_the_game_settings()
    {
        // Arrange
        var configuration = ConfigurationWithGameSettings(game =>
        {
            game["experienceRate"] = 2;
            game["experienceStages"] = JsonNode.Parse(StagesWithAnOpenEndedLastStage);
        });
        var services = new ServiceCollection().AddConfigurations(configuration).BuildServiceProvider();
        var stageService = new ExperienceStageService(services.GetRequiredService<GameConfiguration>());

        // Act
        var multipliers = new[]
        {
            stageService.GetMultiplier(10), stageService.GetMultiplier(15), stageService.GetMultiplier(20),
            stageService.GetMultiplier(300)
        };

        // Assert: level 15 falls in the gap between both stages, so it keeps the flat rate.
        multipliers.Should().Equal(5.5m, 2m, 3m, 3m);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Server_leaves_the_experience_stages_out_when_the_game_settings_do_not_configure_them()
    {
        // Arrange
        var configuration = ConfigurationWithGameSettings(game =>
        {
            game["experienceRate"] = 3;
            game.Remove("experienceStages");
        });

        // Act
        var services = new ServiceCollection().AddConfigurations(configuration).BuildServiceProvider();

        // Assert
        var gameConfiguration = services.GetRequiredService<GameConfiguration>();
        gameConfiguration.ExperienceStages.Should().BeNull();
        new ExperienceStageService(gameConfiguration).GetMultiplier(50).Should().Be(3);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Server_settings_file_ships_the_experience_stages_disabled_with_stages_to_start_from()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().AddJsonFile("appsettings.json").Build();

        // Act
        var services = new ServiceCollection().AddConfigurations(configuration).BuildServiceProvider();

        // Assert
        var experienceStages = services.GetRequiredService<GameConfiguration>().ExperienceStages;
        experienceStages.Enabled.Should().BeFalse();
        experienceStages.Stages.Should().NotBeEmpty();
    }

    [Fact]
    [Trait("Category", "Validation")]
    public void Server_settings_file_ships_experience_stages_that_are_valid_once_enabled()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().AddJsonFile("appsettings.json").Build();
        var services = new ServiceCollection().AddConfigurations(configuration).BuildServiceProvider();
        var gameConfiguration = services.GetRequiredService<GameConfiguration>();
        var enabledConfiguration = gameConfiguration with
        {
            ExperienceStages = gameConfiguration.ExperienceStages with { Enabled = true }
        };

        // Act
        var create = () => new ExperienceStageService(enabledConfiguration);

        // Assert
        create.Should().NotThrow();
    }

    private static IConfigurationRoot ConfigurationWithGameSettings(Action<JsonObject> changeGameSettings)
    {
        var settings = JsonNode.Parse(File.ReadAllText("appsettings.json"),
            documentOptions: new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
        changeGameSettings(settings["game"].AsObject());

        using var changedSettings = new MemoryStream(Encoding.UTF8.GetBytes(settings.ToJsonString()));
        return new ConfigurationBuilder().AddJsonStream(changedSettings).Build();
    }
}

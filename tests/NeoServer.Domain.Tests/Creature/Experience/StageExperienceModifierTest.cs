using System.Globalization;
using FluentAssertions;
using NeoServer.Domain.Common;
using NeoServer.Domain.Creatures.Experience;
using NeoServer.Domain.Creatures.Services;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Experience;

public class StageExperienceModifierTest
{
    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(5, 350)]
    [InlineData(15, 300)]
    [InlineData(150, 150)]
    public void Modifier_multiplies_the_base_experience_by_the_stage_of_the_player_level(ushort level,
        uint expectedExperience)
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build(level: level);
        var monster = MonsterTestDataBuilder.Build(experience: 50);
        var modifier = CreateModifier(new GameConfiguration(ExperienceStages: new ExperienceStagesConfiguration(true,
        [
            new ExperienceStageConfiguration(1, 8, 7),
            new ExperienceStageConfiguration(9, 20, 6),
            new ExperienceStageConfiguration(21, null, 3)
        ])));

        // Act
        var experience = modifier.GetModifiedBaseExperience(player, monster, monster.Experience);

        // Assert
        experience.Should().Be(expectedExperience);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Modifier_multiplies_the_base_experience_by_the_flat_rate_when_stages_are_disabled()
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build(level: 5);
        var monster = MonsterTestDataBuilder.Build(experience: 50);
        var modifier = CreateModifier(new GameConfiguration(ExperienceRate: 4));

        // Act
        var experience = modifier.GetModifiedBaseExperience(player, monster, monster.Experience);

        // Assert
        experience.Should().Be(200);
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(100, "4.35", 435)]
    [InlineData(5, "1.5", 7)]
    [InlineData(10, "0.5", 5)]
    [InlineData(10, "0", 0)]
    public void Modifier_keeps_fractional_multipliers_exact_and_drops_the_fraction_of_the_result(uint baseExperience,
        string multiplier, uint expectedExperience)
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build();
        var monster = MonsterTestDataBuilder.Build(experience: baseExperience);
        var modifier = CreateModifier(new GameConfiguration(
            ExperienceRate: decimal.Parse(multiplier, CultureInfo.InvariantCulture)));

        // Act
        var experience = modifier.GetModifiedBaseExperience(player, monster, baseExperience);

        // Assert
        experience.Should().Be(expectedExperience);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Modifier_keeps_experience_beyond_what_a_single_reward_can_hold_so_the_damage_share_is_taken_from_it()
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build();
        var monster = MonsterTestDataBuilder.Build(experience: uint.MaxValue);
        var modifier = CreateModifier(new GameConfiguration(ExperienceRate: 20000));

        // Act
        var experience = modifier.GetModifiedBaseExperience(player, monster, monster.Experience);

        // Assert
        experience.Should().Be(85_899_345_900_000);
    }

    private static StageExperienceModifier CreateModifier(GameConfiguration configuration)
    {
        return new StageExperienceModifier(new ExperienceStageService(configuration));
    }
}

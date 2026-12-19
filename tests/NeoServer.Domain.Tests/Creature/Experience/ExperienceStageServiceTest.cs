using FluentAssertions;
using NeoServer.Domain.Common;
using NeoServer.Domain.Creatures.Services;

namespace NeoServer.Domain.Tests.Creature.Experience;

public class ExperienceStageServiceTest
{
    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(1, 7)]
    [InlineData(8, 7)]
    [InlineData(9, 6)]
    [InlineData(20, 6)]
    [InlineData(21, 5)]
    [InlineData(50, 5)]
    [InlineData(51, 4)]
    [InlineData(100, 4)]
    [InlineData(101, 3)]
    [InlineData(ushort.MaxValue, 3)]
    public void Service_uses_the_multiplier_of_the_stage_that_contains_the_level(ushort level, int expectedMultiplier)
    {
        // Arrange
        var service = new ExperienceStageService(new GameConfiguration(ExperienceStages: EnabledStages(ExampleStages())));

        // Act
        var multiplier = service.GetMultiplier(level);

        // Assert
        multiplier.Should().Be(expectedMultiplier);
    }

    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(ushort.MaxValue)]
    public void Service_uses_the_flat_rate_when_stages_are_disabled(ushort level)
    {
        // Arrange
        var configuration = new GameConfiguration(ExperienceRate: 2.5m,
            ExperienceStages: new ExperienceStagesConfiguration(false, ExampleStages()));
        var service = new ExperienceStageService(configuration);

        // Act
        var multiplier = service.GetMultiplier(level);

        // Assert
        multiplier.Should().Be(2.5m);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Service_uses_the_flat_rate_when_no_stages_are_configured()
    {
        // Arrange
        var service = new ExperienceStageService(new GameConfiguration(ExperienceRate: 3));

        // Act
        var multiplier = service.GetMultiplier(120);

        // Assert
        multiplier.Should().Be(3);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Service_uses_the_flat_rate_when_stages_are_enabled_without_any_stage()
    {
        // Arrange
        var configuration = new GameConfiguration(ExperienceRate: 3, ExperienceStages: EnabledStages([]));
        var service = new ExperienceStageService(configuration);

        // Act
        var multiplier = service.GetMultiplier(120);

        // Assert
        multiplier.Should().Be(3);
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(1)]
    [InlineData(9)]
    [InlineData(21)]
    [InlineData(ushort.MaxValue)]
    public void Service_uses_the_flat_rate_for_levels_that_no_stage_covers(ushort level)
    {
        // Arrange
        var configuration = new GameConfiguration(ExperienceRate: 2,
            ExperienceStages: EnabledStages([new ExperienceStageConfiguration(10, 20, 4)]));
        var service = new ExperienceStageService(configuration);

        // Act
        var multiplier = service.GetMultiplier(level);

        // Assert
        multiplier.Should().Be(2);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Service_finds_the_stage_when_stages_are_configured_out_of_order()
    {
        // Arrange
        var stages = ExampleStages();
        stages.Reverse();
        var service = new ExperienceStageService(new GameConfiguration(ExperienceStages: EnabledStages(stages)));

        // Act
        var multipliers = new[] { service.GetMultiplier(5), service.GetMultiplier(30), service.GetMultiplier(500) };

        // Assert
        multipliers.Should().Equal(7, 5, 3);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Service_accepts_a_zero_multiplier_to_stop_experience_gain_at_a_level()
    {
        // Arrange
        var configuration = new GameConfiguration(ExperienceRate: 5, ExperienceStages: EnabledStages(
        [
            new ExperienceStageConfiguration(1, 99, 2),
            new ExperienceStageConfiguration(100, null, 0)
        ]));
        var service = new ExperienceStageService(configuration);

        // Act
        var multiplier = service.GetMultiplier(100);

        // Assert
        multiplier.Should().Be(0);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Service_accepts_fractional_multipliers()
    {
        // Arrange
        var configuration = new GameConfiguration(
            ExperienceStages: EnabledStages([new ExperienceStageConfiguration(1, null, 1.35m)]));
        var service = new ExperienceStageService(configuration);

        // Act
        var multiplier = service.GetMultiplier(10);

        // Assert
        multiplier.Should().Be(1.35m);
    }

    [Theory]
    [Trait("Category", "Validation")]
    [InlineData(1, 10, 10, 20)]
    [InlineData(1, 20, 5, 8)]
    [InlineData(1, null, 50, 60)]
    public void Service_rejects_stages_that_overlap(int firstMinLevel, int? firstMaxLevel, int secondMinLevel,
        int secondMaxLevel)
    {
        // Arrange
        var configuration = new GameConfiguration(ExperienceStages: EnabledStages(
        [
            new ExperienceStageConfiguration(secondMinLevel, secondMaxLevel, 2),
            new ExperienceStageConfiguration(firstMinLevel, firstMaxLevel, 3)
        ]));

        // Act
        var create = () => new ExperienceStageService(configuration);

        // Assert
        create.Should().Throw<InvalidOperationException>().WithMessage("*experienceStages*overlap*");
    }

    [Fact]
    [Trait("Category", "Validation")]
    public void Service_rejects_a_stage_that_starts_below_level_one()
    {
        // Arrange
        var configuration = new GameConfiguration(
            ExperienceStages: EnabledStages([new ExperienceStageConfiguration(0, 10, 2)]));

        // Act
        var create = () => new ExperienceStageService(configuration);

        // Assert
        create.Should().Throw<InvalidOperationException>().WithMessage("*experienceStages*minLevel*");
    }

    [Fact]
    [Trait("Category", "Validation")]
    public void Service_rejects_a_stage_that_ends_before_it_starts()
    {
        // Arrange
        var configuration = new GameConfiguration(
            ExperienceStages: EnabledStages([new ExperienceStageConfiguration(20, 10, 2)]));

        // Act
        var create = () => new ExperienceStageService(configuration);

        // Assert
        create.Should().Throw<InvalidOperationException>().WithMessage("*experienceStages*maxLevel*");
    }

    [Fact]
    [Trait("Category", "Validation")]
    public void Service_rejects_a_stage_with_a_negative_multiplier()
    {
        // Arrange
        var configuration = new GameConfiguration(
            ExperienceStages: EnabledStages([new ExperienceStageConfiguration(1, null, -1)]));

        // Act
        var create = () => new ExperienceStageService(configuration);

        // Assert
        create.Should().Throw<InvalidOperationException>().WithMessage("*experienceStages*negative*");
    }

    [Fact]
    [Trait("Category", "Validation")]
    public void Service_rejects_a_negative_flat_rate()
    {
        // Arrange
        var configuration = new GameConfiguration(ExperienceRate: -1);

        // Act
        var create = () => new ExperienceStageService(configuration);

        // Assert
        create.Should().Throw<InvalidOperationException>().WithMessage("*experienceRate*negative*");
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Service_ignores_invalid_stages_while_stages_are_disabled()
    {
        // Arrange
        var configuration = new GameConfiguration(ExperienceRate: 2, ExperienceStages: new ExperienceStagesConfiguration(
            false, [new ExperienceStageConfiguration(0, 10, -1), new ExperienceStageConfiguration(5, 8, 1)]));

        // Act
        var create = () => new ExperienceStageService(configuration);

        // Assert
        create.Should().NotThrow().Which.GetMultiplier(6).Should().Be(2);
    }

    private static ExperienceStagesConfiguration EnabledStages(List<ExperienceStageConfiguration> stages)
    {
        return new ExperienceStagesConfiguration(true, stages);
    }

    private static List<ExperienceStageConfiguration> ExampleStages()
    {
        return
        [
            new ExperienceStageConfiguration(1, 8, 7),
            new ExperienceStageConfiguration(9, 20, 6),
            new ExperienceStageConfiguration(21, 50, 5),
            new ExperienceStageConfiguration(51, 100, 4),
            new ExperienceStageConfiguration(101, null, 3)
        ];
    }
}

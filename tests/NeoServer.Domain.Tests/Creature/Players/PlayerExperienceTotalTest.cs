using FluentAssertions;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Players;

public class PlayerExperienceTotalTest
{
    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_counts_the_whole_stamina_bonus_when_a_kill_is_worth_the_most_a_reward_can_hold()
    {
        // Arrange: a premium player with enough stamina earns 50% on top of whatever they gain.
        var player = PlayerTestDataBuilder.Build(premiumTime: 30, experience: 0);

        // Act
        player.GainExperience(uint.MaxValue);

        // Assert: 4,294,967,295 plus 50% is 6,442,450,942, which does not fit in a uint.
        player.Experience.Should().Be(6_442_450_942);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_keeps_adding_experience_after_the_total_passes_what_a_uint_can_hold()
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build(experience: 0);

        // Act
        player.GainExperience(uint.MaxValue);
        player.GainExperience(uint.MaxValue);

        // Assert
        player.Experience.Should().Be(8_589_934_590);
    }
}

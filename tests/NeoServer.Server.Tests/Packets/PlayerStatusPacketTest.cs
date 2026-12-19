using System;
using System.Collections.Generic;
using FluentAssertions;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Creatures.Player;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Networking.Packets.Messages;
using NeoServer.Networking.Packets.Outgoing.Player;
using Xunit;

namespace NeoServer.Server.Tests.Packets;

public class PlayerStatusPacketTest
{
    // The packet starts with its type (1 byte), health (2), maximum health (2) and free capacity (4).
    private const int ExperienceOffset = 9;

    private const uint MaxExperienceShownByClient = 2_147_483_647;

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Status_packet_shows_the_experience_of_a_player_who_is_below_the_limit_of_the_client()
    {
        // Arrange
        var player = CreatePlayerWithExperience(1_000_000);

        // Act
        var shownExperience = ReadExperience(player);

        // Assert
        shownExperience.Should().Be(1_000_000);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Status_packet_shows_the_experience_of_a_player_who_is_exactly_at_the_limit_of_the_client()
    {
        // Arrange
        var player = CreatePlayerWithExperience(MaxExperienceShownByClient);

        // Act
        var shownExperience = ReadExperience(player);

        // Assert
        shownExperience.Should().Be(MaxExperienceShownByClient);
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(2_147_483_648L)]
    [InlineData(4_294_967_295L)]
    [InlineData(6_442_450_942L)]
    [InlineData(8_589_934_590L)]
    public void Status_packet_shows_the_limit_of_the_client_when_a_player_has_earned_more_than_it(long experience)
    {
        // Arrange
        var player = CreatePlayerWithExperience(experience);

        // Act
        var shownExperience = ReadExperience(player);

        // Assert: a total that does not fit in 32 bits must not wrap around to a small number.
        shownExperience.Should().Be(MaxExperienceShownByClient);
    }

    private static IPlayer CreatePlayerWithExperience(double experience)
    {
        ushort level = 1;
        while (Skill.CalculateExpByLevel(level + 1) <= experience)
        {
            level++;
        }

        return PlayerTestDataBuilder.Build(
            inventoryMap: new(),
            skills: new Dictionary<SkillType, Skill>
            {
                { SkillType.Level, new Skill(SkillType.Level, level, experience) },
                { SkillType.Magic, new Skill(SkillType.Magic) { GetIncreaseRate = () => 1 } }
            });
    }

    private static uint ReadExperience(IPlayer player)
    {
        var message = new NetworkMessage();
        new PlayerStatusPacket(player).WriteToMessage(message);

        return BitConverter.ToUInt32(message.GetMessageInBytes().ToArray(), ExperienceOffset);
    }
}

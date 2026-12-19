using FluentAssertions;
using Moq;
using NeoServer.Domain.Common.Combat;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Creatures.Experience;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Experience;

public class ProportionalExperienceModifierTest
{
    [InlineData(1, 10, 50, 5)]
    [InlineData(2, 10, 50, 10)]
    [InlineData(3, 10, 50, 15)]
    [InlineData(4, 10, 50, 20)]
    [InlineData(5, 10, 50, 25)]
    [InlineData(6, 10, 50, 30)]
    [InlineData(7, 10, 50, 35)]
    [InlineData(8, 10, 50, 40)]
    [InlineData(9, 10, 50, 45)]
    [InlineData(10, 10, 50, 50)]
    [Theory]
    public void GetModifiedBaseExperience(int playerDamage, int totalDamage, uint monsterExperience,
        uint expectedResult)
    {
        var player = PlayerTestDataBuilder.Build();
        var otherCreatures = PlayerTestDataBuilder.Build(2);

        var damages = new DamageRecordList();
        damages.AddOrUpdateDamage(player, (ushort)playerDamage, false);
        damages.AddOrUpdateDamage(otherCreatures, (ushort)(totalDamage - playerDamage), false);

        var monsterMock = new Mock<IMonster>();
        monsterMock.Setup(x => x.ReceivedDamages).Returns(damages);
        monsterMock.Setup(x => x.Experience).Returns(monsterExperience);

        var modifier = new ProportionalExperienceModifier();

        Assert.Equal(expectedResult, modifier.GetModifiedBaseExperience(player, monsterMock.Object, monsterExperience));
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Modifier_takes_the_damage_share_of_experience_beyond_what_fits_in_a_uint()
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build();
        var otherPlayer = PlayerTestDataBuilder.Build(2);
        var monster = MonsterTestDataBuilder.Build();
        monster.ReceivedDamages.AddOrUpdateDamage(player, 100, false);
        monster.ReceivedDamages.AddOrUpdateDamage(otherPlayer, 900, false);
        var modifier = new ProportionalExperienceModifier();

        // Act
        var experience = modifier.GetModifiedBaseExperience(player, monster, 20_000_000_000);

        // Assert
        experience.Should().Be(2_000_000_000);
    }
}
using FluentAssertions;
using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Creatures.Player.Vocation;
using NeoServer.Domain.Creatures.Services;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Experience;

public class ExperienceSharingServiceStagesTest
{
    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(5, 700)]
    [InlineData(15, 600)]
    [InlineData(60, 400)]
    [InlineData(150, 300)]
    public void Player_earns_the_experience_of_the_stage_of_their_level_when_a_monster_dies(ushort level,
        uint expectedExperience)
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build(level: level);
        var monster = MonsterTestDataBuilder.Build(experience: 100);
        monster.ReceivedDamages.AddOrUpdateDamage(player, 100, false);
        var service = CreateService(new GameConfiguration(ExperienceStages: ExampleStages()));
        var experienceBefore = player.Experience;

        // Act
        service.Share(monster);

        // Assert
        (player.Experience - experienceBefore).Should().Be(expectedExperience);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_earns_the_flat_rate_when_a_monster_dies_and_stages_are_disabled()
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build(level: 5);
        var monster = MonsterTestDataBuilder.Build(experience: 100);
        monster.ReceivedDamages.AddOrUpdateDamage(player, 100, false);
        var service = CreateService(new GameConfiguration(ExperienceRate: 3));
        var experienceBefore = player.Experience;

        // Act
        service.Share(monster);

        // Assert
        (player.Experience - experienceBefore).Should().Be(300);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Players_in_different_stages_earn_their_own_share_of_the_same_monster()
    {
        // Arrange
        var lowLevelPlayer = PlayerTestDataBuilder.Build(level: 5);
        var highLevelPlayer = PlayerTestDataBuilder.Build(2, level: 60);
        var monster = MonsterTestDataBuilder.Build(experience: 100);
        monster.ReceivedDamages.AddOrUpdateDamage(lowLevelPlayer, 100, false);
        monster.ReceivedDamages.AddOrUpdateDamage(highLevelPlayer, 100, false);
        var service = CreateService(new GameConfiguration(ExperienceStages: ExampleStages()));
        var lowLevelExperienceBefore = lowLevelPlayer.Experience;
        var highLevelExperienceBefore = highLevelPlayer.Experience;

        // Act
        service.Share(monster);

        // Assert
        (lowLevelPlayer.Experience - lowLevelExperienceBefore).Should().Be(350);
        (highLevelPlayer.Experience - highLevelExperienceBefore).Should().Be(200);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Party_members_earn_the_shared_experience_bonus_on_top_of_the_stage_of_their_level()
    {
        // Arrange
        var vocationStore = CreateVocationStore(1, 2);
        var partyMemberOne = PlayerTestDataBuilder.Build(vocationType: 1, vocationStore: vocationStore, level: 10);
        var partyMemberTwo = PlayerTestDataBuilder.Build(2, vocationType: 2, vocationStore: vocationStore, level: 10);
        var soloPlayer = PlayerTestDataBuilder.Build(3, vocationType: 3, vocationStore: vocationStore, level: 10);

        var party = PartyTestDataBuilder.Build(null, partyMemberOne, partyMemberTwo);
        party.IsSharedExperienceEnabled = true;

        var monster = MonsterTestDataBuilder.Build(experience: 100);
        monster.ReceivedDamages.AddOrUpdateDamage(partyMemberOne, 200, false);
        monster.ReceivedDamages.AddOrUpdateDamage(partyMemberTwo, 100, false);
        monster.ReceivedDamages.AddOrUpdateDamage(soloPlayer, 100, false);

        var service = CreateService(new GameConfiguration(ExperienceStages: ExampleStages()));
        var experienceBefore = new[] { partyMemberOne.Experience, partyMemberTwo.Experience, soloPlayer.Experience };

        // Act
        service.Share(monster);

        // Assert: level 10 is in the 6x stage, so the monster is worth 600 before each player's share of the damage
        // (50%, 25% and 25%) and the 20% bonus of a party with two vocations.
        (partyMemberOne.Experience - experienceBefore[0]).Should().Be(360);
        (partyMemberTwo.Experience - experienceBefore[1]).Should().Be(180);
        (soloPlayer.Experience - experienceBefore[2]).Should().Be(150);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Party_member_earns_the_experience_cap_when_the_shared_bonus_would_exceed_it()
    {
        // Arrange
        var vocationStore = CreateVocationStore(1, 2);
        var killer = PlayerTestDataBuilder.Build(vocationType: 1, vocationStore: vocationStore, level: 10);
        var partyMember = PlayerTestDataBuilder.Build(2, vocationType: 2, vocationStore: vocationStore, level: 10);

        var party = PartyTestDataBuilder.Build(null, killer, partyMember);
        party.IsSharedExperienceEnabled = true;

        // At the shipped flat rate a monster this strong is worth more than a single kill can grant.
        var monster = MonsterTestDataBuilder.Build(experience: 1_000_000);
        monster.ReceivedDamages.AddOrUpdateDamage(killer, 900, false);
        monster.ReceivedDamages.AddOrUpdateDamage(partyMember, 100, false);

        var service = CreateService(new GameConfiguration(ExperienceRate: 20000));
        var experienceBefore = killer.Experience;

        // Act
        service.Share(monster);

        // Assert: 90% of the capped experience plus the 20% bonus of a party with two vocations is still above the
        // cap, so the killer earns the cap instead of a wrapped-around small amount.
        (killer.Experience - experienceBefore).Should().Be(uint.MaxValue);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_earns_their_share_of_the_full_experience_when_the_monster_is_worth_more_than_the_cap()
    {
        // Arrange
        var contributor = PlayerTestDataBuilder.Build(level: 10);
        var mainDamageDealer = PlayerTestDataBuilder.Build(2, level: 10);

        // At the shipped flat rate this monster is worth 20,000,000,000, far more than a single reward can hold.
        var monster = MonsterTestDataBuilder.Build(experience: 1_000_000);
        monster.ReceivedDamages.AddOrUpdateDamage(contributor, 100, false);
        monster.ReceivedDamages.AddOrUpdateDamage(mainDamageDealer, 900, false);

        var service = CreateService(new GameConfiguration(ExperienceRate: 20000));
        var experienceBefore = contributor.Experience;

        // Act
        service.Share(monster);

        // Assert: 10% of the full amount fits in a reward, so the cap must not shrink it to 10% of the cap.
        (contributor.Experience - experienceBefore).Should().Be(2_000_000_000);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_counts_the_whole_stamina_bonus_on_top_of_a_kill_worth_the_experience_cap()
    {
        // Arrange: a premium player with enough stamina earns 50% on top of what a kill grants.
        var player = PlayerTestDataBuilder.Build(premiumTime: 30, level: 10);

        // At the shipped flat rate this monster is worth far more than a single reward can hold.
        var monster = MonsterTestDataBuilder.Build(experience: 1_000_000);
        monster.ReceivedDamages.AddOrUpdateDamage(player, 100, false);

        var service = CreateService(new GameConfiguration(ExperienceRate: 20000));
        var experienceBefore = player.Experience;

        // Act
        service.Share(monster);

        // Assert: the capped 4,294,967,295 plus 50% is 6,442,450,942, which a uint cannot hold.
        (player.Experience - experienceBefore).Should().Be(6_442_450_942);
    }

    private static ExperienceSharingService CreateService(GameConfiguration configuration)
    {
        return new ExperienceSharingService(new ExperienceStageService(configuration));
    }

    private static ExperienceStagesConfiguration ExampleStages()
    {
        return new ExperienceStagesConfiguration(true,
        [
            new ExperienceStageConfiguration(1, 8, 7),
            new ExperienceStageConfiguration(9, 20, 6),
            new ExperienceStageConfiguration(21, 100, 4),
            new ExperienceStageConfiguration(101, null, 3)
        ]);
    }

    private static IVocationStore CreateVocationStore(params byte[] vocations)
    {
        var vocationStore = new VocationStore();

        foreach (var vocationId in vocations)
        {
            var vocation = new Vocation { Id = vocationId, Name = vocationId.ToString() };
            vocationStore.AddOrUpdate(vocation.VocationType, vocation);
        }

        return vocationStore;
    }
}

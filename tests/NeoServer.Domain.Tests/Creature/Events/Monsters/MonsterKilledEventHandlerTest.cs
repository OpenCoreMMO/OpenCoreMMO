using Moq;
using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Combat;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Creatures;
using NeoServer.Domain.Creatures.Player.Vocation;
using NeoServer.Domain.Creatures.Services;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Events.Monsters;

public class MonsterKilledEventHandlerTest
{
    [Fact]
    public void Execute_GrantsMonsterExperience_WhenMonsterKilledByOnePlayer()
    {
        var player = PlayerTestDataBuilder.Build();

        var damages = new DamageRecordList();
        damages.AddOrUpdateDamage(player, 100, false);

        var monsterMock = new Mock<IMonster>();
        monsterMock.Setup(x => x.Experience).Returns(100);
        monsterMock.Setup(x => x.ReceivedDamages).Returns(damages);

        var experienceSharingService = CreateExperienceSharingService();

        var before = player.Experience;
        experienceSharingService.Share(monsterMock.Object);
        var after = player.Experience;

        Assert.Equal(before + 100, after);
    }

    [Fact]
    public void Execute_GrantsProportionalMonsterExperience_WhenMonsterKilledByTwoPlayers()
    {
        var playerOne = PlayerTestDataBuilder.Build();
        var playerTwo = PlayerTestDataBuilder.Build(2);

        var damages = new DamageRecordList();
        damages.AddOrUpdateDamage(playerOne, 100, false);
        damages.AddOrUpdateDamage(playerTwo, 100, false);

        var monsterMock = new Mock<IMonster>();
        monsterMock.Setup(x => x.Experience).Returns(100);
        monsterMock.Setup(x => x.ReceivedDamages).Returns(damages);

        var experienceSharingService = CreateExperienceSharingService();

        var playerOneBefore = playerOne.Experience;
        var playerTwoBefore = playerTwo.Experience;
        experienceSharingService.Share(monsterMock.Object);
        var playerOneAfter = playerOne.Experience;
        var playerTwoAfter = playerTwo.Experience;

        Assert.Equal(playerOneBefore + 50, playerOneAfter);
        Assert.Equal(playerTwoBefore + 50, playerTwoAfter);
    }

    [Fact]
    public void Execute_ConsidersSummonDamageAsMasterDamage_WhenCalculatingExperienceProportionally()
    {
        var playerOne = PlayerTestDataBuilder.Build();
        var playerTwo = PlayerTestDataBuilder.Build(2);
        var playerOneSummon = MockSummon(playerOne);

        var damages = new DamageRecordList();
        damages.AddOrUpdateDamage(playerOne, 100, false);
        damages.AddOrUpdateDamage(playerTwo, 100, false);
        damages.AddOrUpdateDamage(playerOneSummon, 200, false);

        var monsterMock = new Mock<IMonster>();
        monsterMock.Setup(x => x.Experience).Returns(300);
        monsterMock.Setup(x => x.ReceivedDamages).Returns(damages);

        var experienceSharingService = CreateExperienceSharingService();

        var playerOneBefore = playerOne.Experience;
        var playerTwoBefore = playerTwo.Experience;
        experienceSharingService.Share(monsterMock.Object);
        var playerOneAfter = playerOne.Experience;
        var playerTwoAfter = playerTwo.Experience;


        Assert.Equal(playerOneBefore + 75, playerOneAfter);
        Assert.Equal(playerTwoBefore + 75, playerTwoAfter);
    }

    [Fact]
    public void Execute_GrantsProportionalMonsterExperience_WhenSharedExperienceIsDisabled()
    {
        var playerOne = PlayerTestDataBuilder.Build();
        var playerTwo = PlayerTestDataBuilder.Build(2);
        var party = PartyTestDataBuilder.Build(null, playerOne, playerTwo);

        var damages = new DamageRecordList();
        damages.AddOrUpdateDamage(playerOne, 300, false);
        damages.AddOrUpdateDamage(playerTwo, 100, false);

        var monsterMock = new Mock<IMonster>();
        monsterMock.Setup(x => x.Experience).Returns(100);
        monsterMock.Setup(x => x.ReceivedDamages).Returns(damages);

        var experienceSharingService = CreateExperienceSharingService();

        var playerOneBefore = playerOne.Experience;
        var playerTwoBefore = playerTwo.Experience;
        experienceSharingService.Share(monsterMock.Object);
        var playerOneAfter = playerOne.Experience;
        var playerTwoAfter = playerTwo.Experience;

        Assert.Equal(playerOneBefore + 75, playerOneAfter);
        Assert.Equal(playerTwoBefore + 25, playerTwoAfter);
    }

    [Fact]
    public void Execute_GrantsProportionalMonsterExperienceAndBonus_WhenSharedExperienceIsEnabled()
    {
        var vocationStore = MockVocations(1, 2);

        // p1 and p2 will be in a party. p3 will be solo.
        var playerOne = PlayerTestDataBuilder.Build(vocationType: 1, vocationStore: vocationStore);
        var playerTwo = PlayerTestDataBuilder.Build(2, vocationType: 2, vocationStore: vocationStore);
        var playerThree = PlayerTestDataBuilder.Build(3, vocationType: 3, vocationStore: vocationStore);

        var party = PartyTestDataBuilder.Build(null, playerOne, playerTwo);
        party.IsSharedExperienceEnabled = true;

        var heals = new Dictionary<IPlayer, DateTime>();

        var damages = new DamageRecordList();
        damages.AddOrUpdateDamage(playerOne, 200, false);
        damages.AddOrUpdateDamage(playerTwo, 100, false);
        damages.AddOrUpdateDamage(playerThree, 100, false);

        var monsterMock = new Mock<IMonster>();
        monsterMock.Setup(x => x.Experience).Returns(100);
        monsterMock.Setup(x => x.ReceivedDamages).Returns(damages);

        var experienceSharingService = CreateExperienceSharingService();

        var playerOneBefore = playerOne.Experience;
        var playerTwoBefore = playerTwo.Experience;
        var playerThreeBefore = playerThree.Experience;
        experienceSharingService.Share(monsterMock.Object);
        var playerOneAfter = playerOne.Experience;
        var playerTwoAfter = playerTwo.Experience;
        var playerThreeAfter = playerThree.Experience;

        Assert.Equal(playerOneBefore + 60, playerOneAfter);
        Assert.Equal(playerTwoBefore + 30, playerTwoAfter);
        Assert.Equal(playerThreeBefore + 25, playerThreeAfter);
    }

    /// <summary>
    ///     Creates the service with the default game configuration, which has a flat experience rate of 1 and no stages.
    /// </summary>
    private static ExperienceSharingService CreateExperienceSharingService()
    {
        return new ExperienceSharingService(new ExperienceStageService(new GameConfiguration()));
    }

    /// <summary>
    ///     Mocks a summon for the specified player.
    /// </summary>
    /// <param name="player">The master of the summon.</param>
    private Domain.Creatures.Monster.Summon.Summon MockSummon(IPlayer player)
    {
        var monsterTypeMock = new Mock<IMonsterType>();
        var mapTool = new Mock<IMapTool>();
        monsterTypeMock.Setup(x => x.Name).Returns("Test Summon");
        monsterTypeMock.Setup(x => x.Look).Returns(new Dictionary<LookType, ushort>
        {
            { LookType.Type, 0 },
            { LookType.Body, 0 },
            { LookType.Feet, 0 },
            { LookType.Head, 0 },
            { LookType.Legs, 0 }
        });

        return new Domain.Creatures.Monster.Summon.Summon(monsterTypeMock.Object, mapTool.Object, player);
    }

    /// <summary>
    ///     Mocks and loads a vocation matching each number (VocationType byte).
    /// </summary>
    private IVocationStore MockVocations(params int[] vocations)
    {
        var vocationStore = new VocationStore();
        var mockedVocations = vocations.Select(x => new Vocation
        {
            Id = (byte)x,
            Name = x.ToString()
        });

        foreach (var vocation in mockedVocations) vocationStore.AddOrUpdate(vocation.VocationType, vocation);

        return vocationStore;
    }
}
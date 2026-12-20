using FluentAssertions;
using Moq;
using NeoServer.Data.Interfaces;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Contracts.Services;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Creatures.Services;
using NeoServer.Domain.Items.Services;
using NeoServer.Domain.Locker;
using NeoServer.Domain.Repositories;
using NeoServer.Domain.SafeTrade;
using NeoServer.Domain.SafeTrade.Operations;
using NeoServer.Domain.SafeTrade.Validations;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.Tests.Server;
using NeoServer.Domain.World.Models.Tiles;
using NeoServer.Server.Commands.Player;
using NeoServer.Server.Common.Contracts;
using Xunit;
using IPlayerRepository = NeoServer.Data.Interfaces.IPlayerRepository;

namespace NeoServer.Server.Tests.Commands;

public class PlayerLogOutCommandTest
{
    [Fact]
    public void Execute_When_Player_Is_Dead_Should_Not_Logout_Player()
    {
        // Arrange
        var gameServer = new Mock<IGameServer>();
        var playerRepository = new Mock<IPlayerRepository>();
        var playerDepotItemRepository = new Mock<IPlayerDepotRepository>();
        var playerMailItemRepository = new Mock<IPlayerMailItemRepository>();
        var lockerManager = new Mock<LockerManager>();
        var tradeService = new Mock<ITradeService>();
        var chatChannelStore = new Mock<IChatChannelStore>();
        var playerChannelService = new PlayerChannelService(chatChannelStore.Object);
        var map = new Mock<IMap>();

        var player = new Mock<IPlayer>();
        player.Setup(p => p.IsDead).Returns(true);

        var command = new PlayerLogOutCommand(
            gameServer.Object,
            playerRepository.Object,
            playerDepotItemRepository.Object,
            playerMailItemRepository.Object,
            lockerManager.Object,
            tradeService.Object,
            playerChannelService,
            map.Object);

        // Act
        command.Execute(player.Object);

        // Assert
        player.Verify(p => p.Logout(It.IsAny<bool>()), Times.Never);
        gameServer.Verify(g => g.CreatureManager.RemovePlayer(It.IsAny<IPlayer>()), Times.Never);
    }

    [Fact]
    public void Execute_When_Player_Logout_Returns_False_And_Not_Forced_Should_Not_Continue()
    {
        // Arrange
        var gameServer = new Mock<IGameServer>();
        var playerRepository = new Mock<IPlayerRepository>();
        var playerDepotItemRepository = new Mock<IPlayerDepotRepository>();
        var playerMailItemRepository = new Mock<IPlayerMailItemRepository>();
        var lockerManager = new Mock<LockerManager>();
        var tradeService = new Mock<ITradeService>();
        var chatChannelStore = new Mock<IChatChannelStore>();
        var playerChannelService = new PlayerChannelService(chatChannelStore.Object);
        var map = new Mock<IMap>();

        var player = new Mock<IPlayer>();
        player.Setup(p => p.IsDead).Returns(false);
        player.Setup(p => p.Logout(false)).Returns(false);

        var command = new PlayerLogOutCommand(
            gameServer.Object,
            playerRepository.Object,
            playerDepotItemRepository.Object,
            playerMailItemRepository.Object,
            lockerManager.Object,
            tradeService.Object,
            playerChannelService,
            map.Object);

        // Act
        command.Execute(player.Object);

        // Assert
        player.Verify(p => p.Logout(false), Times.Once);
        gameServer.Verify(g => g.CreatureManager.RemovePlayer(It.IsAny<IPlayer>()), Times.Never);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Execute_cancels_the_trade_when_the_requested_player_logs_out_before_acknowledging_it()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);
        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var playerRequesting = PlayerTestDataBuilder.Build(hp: 10, map: map);
        var playerRequested = PlayerTestDataBuilder.Build(hp: 10, map: map);

        ((DynamicTile)map[100, 100, 7]).AddCreature(playerRequested);
        ((DynamicTile)map[101, 100, 7]).AddCreature(playerRequesting);

        var item = ItemTestDataBuilder.CreateWeaponItem(1);
        ((DynamicTile)map[101, 100, 7]).AddItem(item);

        tradeSystem.Request(playerRequesting, playerRequested, item).Should().Be(SafeTradeError.None);

        var command = new PlayerLogOutCommand(
            GameServerTestBuilder.Build(map),
            new Mock<IPlayerRepository>().Object,
            new Mock<IPlayerDepotRepository>().Object,
            new Mock<IPlayerMailItemRepository>().Object,
            new LockerManager(),
            tradeSystem,
            new PlayerChannelService(new Mock<IChatChannelStore>().Object),
            map);

        // Act
        command.Execute(playerRequested);

        // Assert
        SafeTradeSystem.GetTradedItems(playerRequesting).Should().BeEmpty();
    }
}
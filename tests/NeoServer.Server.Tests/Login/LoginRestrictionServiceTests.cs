using System;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using NeoServer.Data.Entities;
using NeoServer.Data.Interfaces;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Server;
using NeoServer.Server.Commands.Player;
using NeoServer.Server.Common.Contracts;
using NeoServer.Server.Common.Enums;
using Xunit;

namespace NeoServer.Server.Tests.Login;

public class LoginRestrictionServiceTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public async Task Connection_may_log_in_when_the_server_is_open_and_its_ip_is_not_banished()
    {
        // Arrange
        var game = BuildGameServer(GameState.Opened);
        var ipBansRepository = new Mock<IIpBansRepository>();
        var service = new LoginRestrictionService(game, ipBansRepository.Object);

        // Act
        var message = await service.GetRestrictionMessage("127.0.0.1:12345");

        // Assert
        message.Should().BeNull();
    }

    [Theory]
    [Trait("Category", "ErrorCondition")]
    [InlineData(GameState.Opening, "Gameworld is starting up. Please wait.")]
    [InlineData(GameState.Maintaining, "Gameworld is under maintenance. Please re-connect in a while.")]
    [InlineData(GameState.Closed, "Server is currently closed. Please try again later.")]
    public async Task Connection_is_refused_when_the_server_is_not_open(GameState state, string expectedMessage)
    {
        // Arrange
        var game = BuildGameServer(state);
        var ipBansRepository = new Mock<IIpBansRepository>();
        var service = new LoginRestrictionService(game, ipBansRepository.Object);

        // Act
        var message = await service.GetRestrictionMessage("127.0.0.1:12345");

        // Assert
        message.Should().Be(expectedMessage);
    }

    [Fact]
    [Trait("Category", "ErrorCondition")]
    public async Task Connection_is_refused_when_its_ip_is_banished()
    {
        // Arrange
        var game = BuildGameServer(GameState.Opened);
        var ipBansRepository = new Mock<IIpBansRepository>();
        ipBansRepository.Setup(repository => repository.ExistBan("127.0.0.1"))
            .ReturnsAsync(new IpBanEntity { Ip = "127.0.0.1", Reason = "Test ban", ExpiresAt = new DateTime(2100, 9, 17) });
        var service = new LoginRestrictionService(game, ipBansRepository.Object);

        // Act
        var message = await service.GetRestrictionMessage("127.0.0.1:12345");

        // Assert
        message.Should().Be("Your IP address 127.0.0.1 has been banished until 09/17/2100.\nReason: Test ban");
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public async Task Ip_ban_is_looked_up_without_the_port_of_the_connection()
    {
        // Arrange
        var game = BuildGameServer(GameState.Opened);
        var ipBansRepository = new Mock<IIpBansRepository>();
        var service = new LoginRestrictionService(game, ipBansRepository.Object);

        // Act
        await service.GetRestrictionMessage("10.20.30.40:54321");

        // Assert
        ipBansRepository.Verify(repository => repository.ExistBan("10.20.30.40"), Times.Once);
    }

    [Fact]
    [Trait("Category", "ErrorCondition")]
    public async Task Ip_ban_is_not_looked_up_when_the_server_is_not_open()
    {
        // Arrange
        var game = BuildGameServer(GameState.Closed);
        var ipBansRepository = new Mock<IIpBansRepository>();
        var service = new LoginRestrictionService(game, ipBansRepository.Object);

        // Act
        await service.GetRestrictionMessage("127.0.0.1:12345");

        // Assert
        ipBansRepository.Verify(repository => repository.ExistBan(It.IsAny<string>()), Times.Never);
    }

    private static IGameServer BuildGameServer(GameState state)
    {
        var game = GameServerTestBuilder.Build(MapTestDataBuilder.Build());

        // The state can only be changed through Open and Close, which cover just two of its values.
        typeof(GameServer).GetProperty(nameof(IGameServer.State))!.SetValue(game, state);

        return game;
    }
}

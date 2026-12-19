using System;
using FluentAssertions;
using NeoServer.Data.Entities;
using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Creatures;
using NeoServer.Domain.Creatures.Player;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Server.Commands.WaitingInLine;
using Serilog.Core;
using Xunit;

namespace NeoServer.Server.Tests.Login;

public class WaitingQueueManagerTests
{
    private const byte RegularGroupId = 1;
    private const uint OnlinePlayerId = 100;

    // A client retries when it is told to, up to this much later: its own timer, connection and login take time.
    private static readonly TimeSpan RetryLateness = TimeSpan.FromSeconds(10);

    [Theory]
    [Trait("Category", "ErrorCondition")]
    [InlineData(false)]
    [InlineData(true)]
    public void Newcomer_is_queued_behind_the_waiting_player_when_a_seat_frees_up_after_the_retry_time(
        bool waitingPlayerIsPremium)
    {
        // Arrange
        var clock = new ManualTimeProvider();
        var creatures = CreateFullServer();
        var queue = CreateQueue(creatures, clock);
        var waitingPlayer = CreatePlayer(id: 1, waitingPlayerIsPremium);
        var newcomer = CreatePlayer(id: 2);
        queue.CanLogin(waitingPlayer, out _);

        // Act
        clock.Advance(ClientRetryDelay(queue, slot: 1));
        creatures.TryRemoveFromLoggedPlayers(OnlinePlayerId);
        var canLogin = queue.CanLogin(newcomer, out var currentSlot);

        // Assert
        canLogin.Should().BeFalse();
        currentSlot.Should().Be(2);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Waiting_player_keeps_the_place_in_line_when_the_client_retries_while_the_server_is_still_full()
    {
        // Arrange
        var clock = new ManualTimeProvider();
        var creatures = CreateFullServer();
        var queue = CreateQueue(creatures, clock);
        var waitingPlayer = CreatePlayer(id: 1);
        var newcomer = CreatePlayer(id: 2);
        queue.CanLogin(waitingPlayer, out _);

        // Act
        clock.Advance(ClientRetryDelay(queue, slot: 1));
        queue.CanLogin(waitingPlayer, out _);

        // The second wait ends after the place's original expiry, so only the retry above can keep it alive.
        clock.Advance(ClientRetryDelay(queue, slot: 1));
        creatures.TryRemoveFromLoggedPlayers(OnlinePlayerId);
        var canLogin = queue.CanLogin(newcomer, out var currentSlot);

        // Assert
        canLogin.Should().BeFalse();
        currentSlot.Should().Be(2);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Newcomer_takes_a_freed_seat_when_the_waiting_player_never_retries()
    {
        // Arrange
        var clock = new ManualTimeProvider();
        var creatures = CreateFullServer();
        var queue = CreateQueue(creatures, clock);
        var waitingPlayer = CreatePlayer(id: 1);
        var newcomer = CreatePlayer(id: 2);
        queue.CanLogin(waitingPlayer, out _);

        // Act
        clock.Advance(TimeSpan.FromHours(1));
        creatures.TryRemoveFromLoggedPlayers(OnlinePlayerId);
        var canLogin = queue.CanLogin(newcomer, out _);

        // Assert
        canLogin.Should().BeTrue();
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(1, 5)]
    [InlineData(4, 5)]
    [InlineData(5, 10)]
    [InlineData(9, 10)]
    [InlineData(10, 20)]
    [InlineData(19, 20)]
    [InlineData(20, 60)]
    [InlineData(49, 60)]
    [InlineData(50, 120)]
    [InlineData(500, 120)]
    public void Client_is_told_to_retry_after_the_wait_set_for_its_place_in_line(int slot, int expectedSeconds)
    {
        // Arrange
        var queue = CreateQueue(new CreatureGameInstance(Logger.None), new ManualTimeProvider());

        // Act
        var retryTime = queue.GetTime((uint)slot);

        // Assert
        retryTime.Should().Be(expectedSeconds);
    }

    private static TimeSpan ClientRetryDelay(IWaitingQueueManager queue, uint slot)
    {
        return TimeSpan.FromSeconds(queue.GetTime(slot)) + RetryLateness;
    }

    /// <summary>
    ///     A server with room for a single player, already taken by one online player.
    /// </summary>
    private static CreatureGameInstance CreateFullServer()
    {
        var creatures = new CreatureGameInstance(Logger.None);
        creatures.AddPlayer(PlayerTestDataBuilder.Build(id: OnlinePlayerId));
        return creatures;
    }

    private static WaitingQueueManager CreateQueue(CreatureGameInstance creatures, TimeProvider clock)
    {
        var groups = new GroupStore();
        groups.AddOrUpdate(RegularGroupId, new Group { Id = RegularGroupId, Name = "Player" });

        return new WaitingQueueManager(creatures, groups, clock);
    }

    private static PlayerEntity CreatePlayer(int id, bool isPremium = false)
    {
        return new PlayerEntity
        {
            Id = id,
            Group = RegularGroupId,
            World = new WorldEntity { MaxCapacity = 1 },
            Account = new AccountEntity { PremiumTimeEndAt = isPremium ? new DateTime(2100, 1, 1) : null }
        };
    }
}

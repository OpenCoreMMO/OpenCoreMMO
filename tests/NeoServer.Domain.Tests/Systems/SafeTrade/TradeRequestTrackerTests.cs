using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.SafeTrade.Request;
using NeoServer.Domain.SafeTrade.Trackers;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Systems.SafeTrade;

public sealed class TradeRequestTrackerTests : IDisposable
{
    private readonly List<IPlayer> _requestingPlayers = [];

    // The tracker is static, so every request a test tracks is untracked again once the test ends.
    public void Dispose()
    {
        foreach (var requestingPlayer in _requestingPlayers)
        {
            TradeRequestTracker.Untrack(requestingPlayer);
        }
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Tracker_finds_the_request_addressed_to_a_player_that_started_no_request()
    {
        //arrange
        var requestingPlayer = PlayerTestDataBuilder.Build();
        var requestedPlayer = PlayerTestDataBuilder.Build();
        var tradeRequest = Track(requestingPlayer, requestedPlayer);

        //act
        var addressedTradeRequests = TradeRequestTracker.GetTradeRequestsAddressedTo(requestedPlayer);

        //assert
        addressedTradeRequests.Should().ContainSingle().Which.Should().BeSameAs(tradeRequest);
        TradeRequestTracker.GetTradeRequest(requestedPlayer).Should().BeNull("the requested player offered nothing back");
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Tracker_finds_every_request_addressed_to_the_same_player()
    {
        //arrange
        var requestedPlayer = PlayerTestDataBuilder.Build();
        var firstTradeRequest = Track(PlayerTestDataBuilder.Build(), requestedPlayer);
        var secondTradeRequest = Track(PlayerTestDataBuilder.Build(), requestedPlayer);

        //act
        var addressedTradeRequests = TradeRequestTracker.GetTradeRequestsAddressedTo(requestedPlayer);

        //assert
        addressedTradeRequests.Should().HaveCount(2).And.Contain(firstTradeRequest).And.Contain(secondTradeRequest);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Tracker_does_not_find_requests_addressed_to_other_players()
    {
        //arrange
        var requestedPlayer = PlayerTestDataBuilder.Build();
        Track(PlayerTestDataBuilder.Build(), PlayerTestDataBuilder.Build());

        //act
        var addressedTradeRequests = TradeRequestTracker.GetTradeRequestsAddressedTo(requestedPlayer);

        //assert
        addressedTradeRequests.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Tracker_does_not_find_the_request_started_by_the_player_itself()
    {
        //arrange
        var requestingPlayer = PlayerTestDataBuilder.Build();
        Track(requestingPlayer, PlayerTestDataBuilder.Build());

        //act
        var addressedTradeRequests = TradeRequestTracker.GetTradeRequestsAddressedTo(requestingPlayer);

        //assert
        addressedTradeRequests.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Tracker_forgets_the_request_addressed_to_a_player_once_it_is_untracked()
    {
        //arrange
        var requestingPlayer = PlayerTestDataBuilder.Build();
        var requestedPlayer = PlayerTestDataBuilder.Build();
        Track(requestingPlayer, requestedPlayer);

        //act
        TradeRequestTracker.Untrack(requestingPlayer);

        //assert
        TradeRequestTracker.GetTradeRequestsAddressedTo(requestedPlayer).Should().BeEmpty();
    }

    private TradeRequest Track(IPlayer requestingPlayer, IPlayer requestedPlayer)
    {
        var tradeRequest = new TradeRequest(requestingPlayer, requestedPlayer,
            [ItemTestDataBuilder.CreateWeaponItem(1)]);

        TradeRequestTracker.Track(tradeRequest);
        _requestingPlayers.Add(requestingPlayer);

        return tradeRequest;
    }
}

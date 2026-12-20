using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.SafeTrade.Request;

namespace NeoServer.Domain.SafeTrade.Trackers;

internal static class TradeRequestTracker
{
    private static readonly Dictionary<IPlayer, TradeRequest> TradeRequests = new();

    public static void Track(TradeRequest tradeRequest)
    {
        TradeRequests[tradeRequest.PlayerRequesting] = tradeRequest;
    }

    public static bool Untrack(IPlayer player)
    {
        return player is not null && TradeRequests.Remove(player);
    }

    /// <summary>
    ///     Gets the trade request that the given player started.
    /// </summary>
    /// <remarks>
    ///     A player that was only invited to trade has not started a request yet, so this returns null for them.
    ///     Use <see cref="GetTradeRequestsAddressedTo" /> to find the requests that were started with that player.
    /// </remarks>
    public static TradeRequest GetTradeRequest(IPlayer player)
    {
        return TradeRequests.TryGetValue(player, out var tradeRequest) ? tradeRequest : null;
    }

    /// <summary>
    ///     Gets the trade request that the requested player made back to the requesting player of the given trade request.
    /// </summary>
    /// <remarks>
    ///     The requested player can also hold a trade request they started with someone else. That one belongs to
    ///     another trade, so it is not returned. The result is null when nothing was offered back.
    /// </remarks>
    public static TradeRequest GetTradeRequestOfferedBack(TradeRequest tradeRequest)
    {
        var tradeRequestOfferedBack = GetTradeRequest(tradeRequest.PlayerRequested);

        if (tradeRequestOfferedBack is null ||
            tradeRequestOfferedBack.PlayerRequested.CreatureId != tradeRequest.PlayerRequesting.CreatureId)
        {
            return null;
        }

        return tradeRequestOfferedBack;
    }

    /// <summary>
    ///     Gets the trade requests that other players started with the given player.
    /// </summary>
    /// <remarks>
    ///     The result is a snapshot, so the requests can be cancelled while iterating over it.
    ///     It is empty when nobody started a trade with the player.
    /// </remarks>
    public static IReadOnlyList<TradeRequest> GetTradeRequestsAddressedTo(IPlayer player)
    {
        List<TradeRequest> tradeRequests = null;

        foreach (var tradeRequest in TradeRequests.Values)
        {
            if (tradeRequest.PlayerRequested.CreatureId != player.CreatureId)
            {
                continue;
            }

            tradeRequests ??= [];
            tradeRequests.Add(tradeRequest);
        }

        if (tradeRequests is null)
        {
            return Array.Empty<TradeRequest>();
        }

        return tradeRequests;
    }
}
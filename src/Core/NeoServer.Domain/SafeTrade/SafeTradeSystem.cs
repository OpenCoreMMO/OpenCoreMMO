using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Contracts.Services;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Helpers;
using NeoServer.Domain.Common.Services;
using NeoServer.Domain.SafeTrade.Operations;
using NeoServer.Domain.SafeTrade.Request;
using NeoServer.Domain.SafeTrade.Trackers;
using NeoServer.Domain.SafeTrade.Validations;

namespace NeoServer.Domain.SafeTrade;

/// <summary>
///     Provides functionality for trading items between two players.
/// </summary>
public class SafeTradeSystem : ITradeService
{
    private readonly TradeItemExchanger _tradeItemExchanger;
    private readonly TradeRequestValidation _tradeRequestValidation;

    public SafeTradeSystem(TradeItemExchanger tradeItemExchanger, IMap map)
    {
        _tradeItemExchanger = tradeItemExchanger;
        _tradeRequestValidation = new TradeRequestValidation(map);

        TradeRequestEventHandler.Init(Cancel);
    }

    /// <summary>
    ///     Cancels and closes the trades of a player, whether the player started them or was only invited to them.
    /// </summary>
    /// <param name="playerCanceling">The player that cancelled the trade or left the game.</param>
    public void Cancel(IPlayer playerCanceling)
    {
        // Cancelling the trade the player started also closes the one the partner offered back.
        Cancel(TradeRequestTracker.GetTradeRequest(playerCanceling));

        // A player that was only invited to trade owns no request until they offer something back,
        // so the trades waiting for them are found through the player they were started with.
        var addressedTradeRequests = TradeRequestTracker.GetTradeRequestsAddressedTo(playerCanceling);

        for (var i = 0; i < addressedTradeRequests.Count; i++)
        {
            Cancel(addressedTradeRequests[i]);
        }
    }

    /// <summary>
    ///     Requests a trade between two players.
    /// </summary>
    /// <param name="player">The player requesting the trade.</param>
    /// <param name="secondPlayer">The player being asked to trade.</param>
    /// <param name="item">The item being offered for trade.</param>
    public SafeTradeError Request(IPlayer player, IPlayer secondPlayer, IItem item)
    {
        if (Guard.AnyNull(player, secondPlayer, item)) return SafeTradeError.InvalidParameters;

        var items = GetItems(item);

        var result = _tradeRequestValidation.IsValid(player, secondPlayer, items);

        if (result is not SafeTradeError.None) return result;

        // Create a new trade request object.
        var tradeRequest = new TradeRequest(player, secondPlayer, items);

        // Track trade request
        TradeRequestTracker.Track(tradeRequest);

        //Track all items in the trade
        ItemTradedTracker.TrackItems(items, tradeRequest);

        // Subscribe both players to the trade request event.
        TradeRequestEventHandler.Subscribe(player, items);

        OnTradeRequest?.Invoke(tradeRequest);

        return SafeTradeError.None;
    }

    public void Cancel(TradeRequest tradeRequest)
    {
        if (tradeRequest is null) return;

        var playerRequested = tradeRequest.PlayerRequested;
        var playerRequesting = tradeRequest.PlayerRequesting;

        Close(tradeRequest);

        const string message = "Trade is cancelled.";
        OperationFailService.Send(playerRequested.CreatureId, message);
        OperationFailService.Send(playerRequesting.CreatureId, message);
    }

    /// <summary>
    ///     Accepts a trade request and initiates the item exchange.
    /// </summary>
    /// <param name="player">The player accepting the trade request.</param>
    public SafeTradeError AcceptTrade(IPlayer player)
    {
        var tradeRequest = TradeRequestTracker.GetTradeRequest(player);

        if (tradeRequest is null) return SafeTradeError.None;

        tradeRequest.Accept();

        // The requested player only answered when they offered something back to this player.
        // A trade they started with someone else says nothing about this one.
        var lastTradeRequest = TradeRequestTracker.GetTradeRequestOfferedBack(tradeRequest);

        if (lastTradeRequest is null || !lastTradeRequest.Accepted) return SafeTradeError.None;

        var exchangeResult = _tradeItemExchanger.Exchange(tradeRequest);

        // Close the trade request even if trade fails
        Close(tradeRequest);

        if (exchangeResult is not SafeTradeError.None) OnTradeAccepted?.Invoke(tradeRequest);

        return exchangeResult;
    }

    /// <summary>
    ///     Closes a trade request and cleans up any event subscriptions.
    /// </summary>
    /// <param name="tradeRequest">The trade request to close.</param>
    private void Close(TradeRequest tradeRequest)
    {
        if (Guard.IsNull(tradeRequest)) return;

        // Only what the requested player offered back to the requesting player belongs to this trade.
        // A trade the requested player started with someone else is left open.
        var tradeFromPlayerRequested = TradeRequestTracker.GetTradeRequestOfferedBack(tradeRequest);

        var itemFromPlayerRequesting = tradeRequest.Items;
        var itemFromPlayerRequested = tradeFromPlayerRequested?.Items ?? [];

        CancelHouseTransfers(itemFromPlayerRequesting);
        CancelHouseTransfers(itemFromPlayerRequested);

        // Unsubscribe the players of this trade from the trade request event.

        TradeRequestEventHandler.Unsubscribe(tradeRequest.PlayerRequesting, itemFromPlayerRequesting);

        ItemTradedTracker.UntrackItems(itemFromPlayerRequesting.Concat(itemFromPlayerRequested));

        // Reset the LastTradeRequest property for the players of this trade.
        TradeRequestTracker.Untrack(tradeRequest.PlayerRequesting);

        if (tradeFromPlayerRequested is not null)
        {
            TradeRequestEventHandler.Unsubscribe(tradeRequest.PlayerRequested, itemFromPlayerRequested);
            TradeRequestTracker.Untrack(tradeRequest.PlayerRequested);
        }

        OnClosed?.Invoke(tradeRequest);
    }

    private static void CancelHouseTransfers(IItem[] items)
    {
        if (items is null)
        {
            return;
        }

        foreach (var item in items)
        {
            if (item is Houses.HouseTransferItem transferItem)
            {
                transferItem.Cancel();
            }
        }
    }

    private static IItem[] GetItems(IItem item)
    {
        var items = new List<IItem> { item };
        if (item is IContainer container) items.AddRange(container.RecursiveItems);
        return items.ToArray();
    }

    public static IItem[] GetTradedItems(IPlayer player)
    {
        return TradeRequestTracker.GetTradeRequest(player)?.Items ?? [];
    }

    #region Events

    public event CloseTrade OnClosed;
    public event RequestTrade OnTradeRequest;
    public event TradeAccept OnTradeAccepted;

    #endregion
}

public delegate void CloseTrade(TradeRequest tradeRequest);

public delegate void RequestTrade(TradeRequest tradeRequest);

public delegate void TradeAccept(TradeRequest tradeRequest);
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Helpers;
using NeoServer.Domain.Common.Services;
using NeoServer.Domain.SafeTrade.Trackers;
using NeoServer.Domain.World.Algorithms;

namespace NeoServer.Domain.SafeTrade.Validations;

internal class TradeRequestValidation
{
    private readonly IMap _map;

    public TradeRequestValidation(IMap map)
    {
        _map = map;
    }

    public SafeTradeError IsValid(IPlayer firstPlayer, IPlayer secondPlayer, IItem[] items)
    {
        if (Guard.AnyNull(firstPlayer, secondPlayer)) return SafeTradeError.InvalidParameters;

        // Ensure that the two players are not the same
        if (BothPlayersAreTheSame(firstPlayer, secondPlayer)) return SafeTradeError.BothPlayersAreTheSame;

        if (PlayerIsAlreadyTrading(firstPlayer, secondPlayer)) return SafeTradeError.PlayerAlreadyTrading;

        if (TradeHasNoItems(firstPlayer, items)) return SafeTradeError.TradeHasNoItems;

        if (PlayerCannotTradeItem(firstPlayer, items)) return SafeTradeError.PlayerCannotTradeItem;

        if (HasNonPickupableItem(firstPlayer, items)) return SafeTradeError.NonPickupableItem;

        if (TradeHasMoreThan255Items(firstPlayer, items)) return SafeTradeError.MoreThan255Items;

        if (ItemIsAlreadyBeingTraded(firstPlayer, items)) return SafeTradeError.ItemAlreadyBeingTraded;

        var isHouseTransfer = items[0] is Houses.HouseTransferItem;

        if (!isHouseTransfer && PlayerIsNotNextToItem(firstPlayer, items)) return SafeTradeError.PlayerNotCloseToItem;

        // Ensure that both players are close enough to each other
        if (PlayerIsNotCloseEnough(firstPlayer, secondPlayer)) return SafeTradeError.PlayersNotCloseToEachOther;

        if (!isHouseTransfer && !HasSightClearToSecondPlayer(firstPlayer, secondPlayer))
            return SafeTradeError.HasNoSightClearToPlayer;

        // Ensure that the second player is not already in a trade with someone else
        if (SecondPlayerIsAlreadyTrading(firstPlayer, secondPlayer)) return SafeTradeError.SecondPlayerAlreadyTrading;

        return SafeTradeError.None;
    }

    private static bool PlayerCannotTradeItem(IPlayer firstPlayer, IItem[] items)
    {
        if (items[0].Owner is not IPlayer owner) return false;
        return owner != firstPlayer;
    }

    private static bool HasNonPickupableItem(IPlayer player, IItem[] items)
    {
        foreach (var tradedItem in items)
            if (!tradedItem.IsPickupable)
            {
                OperationFailService.Send(player.CreatureId, "Item cannot be traded.");
                return true;
            }

        return false;
    }

    private bool HasSightClearToSecondPlayer(IPlayer firstPlayer, IPlayer secondPlayer)
    {
        var isSightClear = SightClear
            .IsSightClear(_map,
                firstPlayer.Location,
                secondPlayer.Location, false);

        if (isSightClear) return true;

        OperationFailService.Send(firstPlayer.CreatureId, $"{secondPlayer.Name} tells you to move close.");
        return false;
    }

    private static bool PlayerIsNotCloseEnough(IPlayer firstPlayer, IPlayer secondPlayer)
    {
        if (TradeRange.AreTooFarApart(firstPlayer, secondPlayer))
        {
            OperationFailService.Send(firstPlayer.CreatureId, $"{secondPlayer.Name} tells you to move close.");
            return true;
        }

        return false;
    }

    private static bool TradeHasMoreThan255Items(IPlayer player, IItem[] items)
    {
        if (items.Length > 255)
        {
            OperationFailService.Send(player.CreatureId, "You cannot trade more than 255 items at once.");
            return true;
        }

        return false;
    }

    private static bool PlayerIsAlreadyTrading(IPlayer firstPlayer, IPlayer secondPlayer)
    {
        // A player that was invited to trade can only answer the player who invited them.
        if (TradeRequestTracker.GetTradeRequest(firstPlayer) is not null ||
            HasTradeRequestFromAnotherPlayer(firstPlayer, secondPlayer))
        {
            OperationFailService.Send(firstPlayer.CreatureId, "You are already trading.");
            return true;
        }

        return false;
    }

    private static bool BothPlayersAreTheSame(IPlayer firstPlayer, IPlayer secondPlayer)
    {
        if (firstPlayer == secondPlayer)
        {
            OperationFailService.Send(firstPlayer.CreatureId, "Select a player to trade with.");
            return true;
        }

        return false;
    }

    private static bool SecondPlayerIsAlreadyTrading(IPlayer firstPlayer, IPlayer secondPlayer)
    {
        var tradeRequest = TradeRequestTracker.GetTradeRequest(secondPlayer);

        var isTradingWithAnotherPlayer = tradeRequest is not null &&
                                         tradeRequest.PlayerRequested.CreatureId != firstPlayer.CreatureId;

        // The second player can also be busy answering the invitation of someone else.
        if (isTradingWithAnotherPlayer || HasTradeRequestFromAnotherPlayer(secondPlayer, firstPlayer))
        {
            OperationFailService.Send(firstPlayer.CreatureId, "This person is already trading.");
            return true;
        }

        return false;
    }

    /// <summary>
    ///     Whether a player other than the allowed one started a trade with the given player.
    /// </summary>
    private static bool HasTradeRequestFromAnotherPlayer(IPlayer player, IPlayer allowedRequestingPlayer)
    {
        var addressedTradeRequests = TradeRequestTracker.GetTradeRequestsAddressedTo(player);

        for (var i = 0; i < addressedTradeRequests.Count; i++)
        {
            if (addressedTradeRequests[i].PlayerRequesting.CreatureId != allowedRequestingPlayer.CreatureId)
            {
                return true;
            }
        }

        return false;
    }

    private static bool PlayerIsNotNextToItem(IPlayer player, IItem[] items)
    {
        if (!player.Location.IsNextTo(items[0].Location))
        {
            OperationFailService.Send(player.CreatureId, "You are not close to the item.");
            return true;
        }

        return false;
    }

    private static bool TradeHasNoItems(IPlayer player, IItem[] items)
    {
        if (items is null || items.Length == 0)
        {
            OperationFailService.Send(player.CreatureId, "You must select an item to trade.");
            return true;
        }

        return false;
    }

    private static bool ItemIsAlreadyBeingTraded(IPlayer firstPlayer, IItem[] items)
    {
        foreach (var item in items)
            if (ItemTradedTracker.GetTradeRequest(item) is not null)
            {
                OperationFailService.Send(firstPlayer.CreatureId, "This item is already being traded.");
                return true;
            }

        return false;
    }
}
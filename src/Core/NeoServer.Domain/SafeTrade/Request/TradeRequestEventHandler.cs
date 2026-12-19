using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.SafeTrade.Trackers;

namespace NeoServer.Domain.SafeTrade.Request;

public static class TradeRequestEventHandler
{
    private const int MaxDistanceToTradedItem = 1;
    private const int MaxDistanceBetweenPlayers = 2;

    private static Action<TradeRequest> CancelTradeAction { get; set; }
    private static HashSet<uint> PlayerEventSubscription { get; } = new();

    /// <summary>
    ///     Initializes the TradeRequestEventHandler with the cancelTradeAction.
    /// </summary>
    public static void Init(Action<TradeRequest> cancelTradeAction)
    {
        CancelTradeAction = cancelTradeAction;
    }

    /// <summary>
    ///     Subscribes to the events of the given player and item, if they exist.
    /// </summary>
    public static void Subscribe(IPlayer player, IItem[] items)
    {
        if (player is not null && !PlayerEventSubscription.Contains(player.CreatureId))
        {
            // Add player ID to the HashSet to prevent multiple subscriptions
            PlayerEventSubscription.Add(player.CreatureId);
        }

        if (items is null) return;

        SubscribeToItems(items);
    }

    private static void SubscribeToItems(IItem[] items)
    {
        foreach (var item in items)
        {
            if (item is null) continue;

            item.OnDeleted += ItemDeleted;
            item.OnRemoved += ItemRemoved;

            switch (item)
            {
                case ICumulative cumulative:
                    cumulative.OnReduced += ItemReduced;
                    break;
                case IContainer container:
                    container.OnItemAdded += ItemAddedToContainer;
                    container.OnItemUpdated += OnItemUpdatedOnContainer;
                    break;
            }
        }
    }

    /// <summary>
    ///     Unsubscribes from the events of the given player and item, if they exist.
    /// </summary>
    public static void Unsubscribe(IPlayer player, IItem[] items)
    {
        if (player is not null)
        {
            // Remove player ID from the HashSet to allow future subscriptions
            PlayerEventSubscription.Remove(player.CreatureId);
        }

        if (items is null) return;

        UnsubscribeFromItems(items);
    }

    private static void UnsubscribeFromItems(IItem[] items)
    {
        foreach (var item in items)
        {
            if (item is null) continue;

            item.OnDeleted -= ItemDeleted;
            item.OnRemoved -= ItemRemoved;

            switch (item)
            {
                case ICumulative cumulative:
                    cumulative.OnReduced -= ItemReduced;
                    break;
                case IContainer container:
                    container.OnItemAdded -= ItemAddedToContainer;
                    container.OnItemUpdated -= OnItemUpdatedOnContainer;
                    break;
            }
        }
    }

    private static void ItemAddedToContainer(IItem item, IContainer container)
    {
        var tradeRequest = ItemTradedTracker.GetTradeRequest(container);
        if (tradeRequest is null) return;

        CancelTradeAction?.Invoke(tradeRequest);
    }

    private static void OnItemUpdatedOnContainer(IContainer onContainer, byte slotIndex, IItem item, sbyte amount)
    {
        var tradeRequest = ItemTradedTracker.GetTradeRequest(onContainer);
        if (tradeRequest is null) return;

        CancelTradeAction?.Invoke(tradeRequest);
    }


    //Cancel the trade if a trading player moves too far away from the traded item or from the other player
    public static void OnPlayerMoved(IWalkableCreature creature, Location fromLocation, Location toLocation,
        ICylinderSpectator[] spectators)
    {
        if (creature is not IPlayer player) return;

        var tradeRequest = TradeRequestTracker.GetTradeRequest(player);

        if (tradeRequest is not null && IsFarFromTradedItemOrPartner(player, tradeRequest))
        {
            CancelTradeAction?.Invoke(tradeRequest);
            return;
        }

        // A player that was only invited to trade owns no request, but still has to stay next to who invited them.
        CancelTradesWithPlayersTooFarAway(player);
    }

    private static bool IsFarFromTradedItemOrPartner(IPlayer player, TradeRequest tradeRequest)
    {
        var item = tradeRequest.Items[0];

        var itemLocation = item.Owner?.Location ?? item.Location;
        var isFarFromItem = item.Owner is not IPlayer &&
                            player.Location.GetMaxSqmDistance(itemLocation) > MaxDistanceToTradedItem;

        return isFarFromItem || IsFarFromPlayer(player, tradeRequest.PlayerRequested);
    }

    private static void CancelTradesWithPlayersTooFarAway(IPlayer player)
    {
        var addressedTradeRequests = TradeRequestTracker.GetTradeRequestsAddressedTo(player);

        for (var i = 0; i < addressedTradeRequests.Count; i++)
        {
            var addressedTradeRequest = addressedTradeRequests[i];

            if (!IsFarFromPlayer(player, addressedTradeRequest.PlayerRequesting))
            {
                continue;
            }

            CancelTradeAction?.Invoke(addressedTradeRequest);
        }
    }

    private static bool IsFarFromPlayer(IPlayer player, IPlayer otherPlayer)
    {
        var otherPlayerLocation = otherPlayer.Location;

        // Another floor is out of trading range, however close the players are on the map.
        return !player.Location.SameFloorAs(otherPlayerLocation) ||
               player.Location.GetMaxSqmDistance(otherPlayerLocation) > MaxDistanceBetweenPlayers;
    }

    private static void ItemRemoved(IItem item, IThing _)
    {
        CancelTrade(item);
    }

    private static void ItemDeleted(IItem item)
    {
        CancelTrade(item);
    }

    private static void ItemReduced(ICumulative item, byte amount)
    {
        CancelTrade(item);
    }

    private static void CancelTrade(IItem item)
    {
        var tradeRequest = ItemTradedTracker.GetTradeRequest(item);
        if (tradeRequest is null) return;

        CancelTradeAction?.Invoke(tradeRequest);
    }
}
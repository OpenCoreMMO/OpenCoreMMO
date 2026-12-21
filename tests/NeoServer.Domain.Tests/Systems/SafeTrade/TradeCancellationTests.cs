using Moq;
using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Combat.Player;
using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Contracts.Services;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Common.Services;
using NeoServer.Domain.Creatures.Events;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Creatures.Services;
using NeoServer.Domain.Items;
using NeoServer.Domain.Items.Services;
using NeoServer.Domain.SafeTrade;
using NeoServer.Domain.SafeTrade.Operations;
using NeoServer.Domain.SafeTrade.Request;
using NeoServer.Domain.SafeTrade.Trackers;
using NeoServer.Domain.SafeTrade.Validations;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.Tests.Helpers.Services;
using NeoServer.Domain.Tests.Server;
using NeoServer.Domain.World.Map;
using NeoServer.Domain.World.Models.Tiles;

namespace NeoServer.Domain.Tests.Systems.SafeTrade;

public class TradeCancellationTests
{
    private void AssertTradeIsCancelled(SafeTradeSystem tradeSystem, IMap map, IPlayer player)
    {
        var secondPlayer = PlayerTestDataBuilder.Build(map: map);

        var x = (ushort)(player.Location.X + 1);

        var tile = (DynamicTile)map[x, player.Location.Y, player.Location.Z];
        tile.AddCreature(secondPlayer);
        var item = ItemTestDataBuilder.CreateWeaponItem(1);

        tile.AddItem(item);

        var result = tradeSystem.Request(player, secondPlayer, item);

        result.Should().Be(SafeTradeError.None, "trade is not cancelled");
    }

    private void AssertTradeIsCancelled(SafeTradeSystem tradeSystem, IMap map, IPlayer requestingPlayer,
        IPlayer requestedPlayer, IItem tradedItem)
    {
        SafeTradeSystem.GetTradedItems(requestingPlayer).Should().BeEmpty("the trade is closed");
        ItemTradedTracker.GetTradeRequest(tradedItem).Should().BeNull("the item is not traded anymore");

        AssertTradeIsCancelled(tradeSystem, map, requestedPlayer);
    }

    private static void RequestTradeAndAssertItIsOpen(SafeTradeSystem tradeSystem, IPlayer requestingPlayer,
        IPlayer requestedPlayer, IItem item)
    {
        tradeSystem.Request(requestingPlayer, requestedPlayer, item).Should().Be(SafeTradeError.None);
        SafeTradeSystem.GetTradedItems(requestingPlayer).Should().NotBeEmpty("the trade is open before the item changes");
    }

    // The item factory refuses to create items with a server id below 100.
    private const ushort ExpireTargetId = 102;

    /// <summary>
    ///     Creates a weapon that has already used up its whole duration, so the decay manager decays it as soon as it
    ///     is asked to, without waiting. It turns into the item with the given expire target id or, when there is
    ///     none, disappears.
    /// </summary>
    private static IItem CreateExpiredDecayingItem(ushort expireTarget = 0)
    {
        return ItemTestDataBuilder.CreateWeaponItem(1, itemTypeAttributes:
        [
            (ItemTypeAttribute.Duration, 1),
            (ItemTypeAttribute.DecayElapsed, 1),
            (ItemTypeAttribute.ExpireTarget, expireTarget)
        ]);
    }

    /// <summary>
    ///     Creates a bag, the kind a player can carry and trade, that has already used up its whole duration, so the
    ///     decay manager decays it as soon as it is asked to. It turns into the item with the given expire target id
    ///     or, when there is none, disappears.
    /// </summary>
    private static IContainer CreateExpiredDecayingBag(ushort expireTarget = 0)
    {
        return ItemTestDataBuilder.CreateBackpack(3, itemTypeAttributes:
        [
            (ItemTypeAttribute.Duration, 1),
            (ItemTypeAttribute.DecayElapsed, 1),
            (ItemTypeAttribute.ExpireTarget, expireTarget)
        ]);
    }

    private static IItemTypeStore CreateItemTypeStoreWithExpireTarget(ItemGroup? group = null)
    {
        var expireTarget = ItemTestDataBuilder.CreateWeaponItem(ExpireTargetId);

        // The item types of the tests have no group, so a group makes the expire target a different one.
        if (group.HasValue)
        {
            ((ItemType)expireTarget.Metadata).SetGroup((byte)group.Value);
        }

        return ItemTestDataBuilder.GetItemTypeStore(expireTarget.Metadata);
    }

    #region Player event cancellation

    [Fact]
    public void Trade_is_cancelled_when_player_moves_2_tiles_away_from_second_player()
    {
        //arrange

        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build();
        var secondPlayer = PlayerTestDataBuilder.Build();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var item = ItemTestDataBuilder.CreateWeaponItem(1);
        ((DynamicTile)map[102, 100, 7]).AddItem(item);

        //act
        tradeSystem.Request(player, secondPlayer, item);

        EventAggregatorTestHelper.SetupEventAggregator<CreatureMovedEvent>(e =>
            TradeRequestEventHandler.OnPlayerMoved(e.Creature, e.FromLocation, e.ToLocation, e.Spectators));

        player.WalkTo(new Location(104, 100, 7));
        var staticToDynamicTileServiceMock = new Mock<IStaticToDynamicTileService>();
        var creatureMovementService =
            new CreatureMovementService(map, new CylinderOperation(map), new CreatureMovementValidation(map),
                staticToDynamicTileServiceMock.Object);

        //player will walk 2 steps
        creatureMovementService.MoveCreature(player);
        creatureMovementService.MoveCreature(player);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, player);
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_player_moves_away_from_the_traded_item()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10);
        var secondPlayer = PlayerTestDataBuilder.Build();

        ((DynamicTile)map[101, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[100, 100, 7]).AddCreature(player);

        var item = ItemTestDataBuilder.CreateWeaponItem(1);
        ((DynamicTile)map[100, 100, 7]).AddItem(item);
        var staticToDynamicTileServiceMock = new Mock<IStaticToDynamicTileService>();
        var creatureMovementService =
            new CreatureMovementService(map, new CylinderOperation(map), new CreatureMovementValidation(map),
                staticToDynamicTileServiceMock.Object);

        //act
        tradeSystem.Request(player, secondPlayer, item);

        EventAggregatorTestHelper.SetupEventAggregator<CreatureMovedEvent>(e =>
            TradeRequestEventHandler.OnPlayerMoved(e.Creature, e.FromLocation, e.ToLocation, e.Spectators));

        player.WalkTo(Direction.East, Direction.East);

        creatureMovementService.MoveCreature(player);
        creatureMovementService.MoveCreature(player);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    #endregion

    #region Player leaving the trade cancellation

    // Logout, forced logout, death and the removal of a player by a script all cancel the player's trade
    // through ITradeService.Cancel(IPlayer), so those tests call it the way those flows do.
    // Walking, being pushed, teleporting and taking stairs all end in TradeRequestEventHandler.OnPlayerMoved,
    // so the movement tests drive the real movement service.

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Trade_window_is_closed_when_requested_player_leaves_before_acknowledging_the_trade()
    {
        //arrange
        var trade = StartTrade();

        //act
        trade.TradeSystem.Cancel(trade.PlayerRequested);

        //assert
        trade.ClosedTrades.Should().ContainSingle().Which.PlayerRequesting.Should().Be(trade.PlayerRequesting);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Item_is_released_when_requested_player_leaves_before_acknowledging_the_trade()
    {
        //arrange
        var trade = StartTrade();

        //act
        trade.TradeSystem.Cancel(trade.PlayerRequested);

        //assert
        SafeTradeSystem.GetTradedItems(trade.PlayerRequesting).Should().BeEmpty();
        ItemTradedTracker.GetTradeRequest(trade.Item).Should().BeNull("the item is no longer locked in a trade");
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Requesting_player_can_start_a_new_trade_when_requested_player_leaves_before_acknowledging_the_trade()
    {
        //arrange
        var trade = StartTrade();

        var thirdPlayer = PlayerTestDataBuilder.Build(hp: 10, map: trade.Map);
        ((DynamicTile)trade.Map[102, 100, 7]).AddCreature(thirdPlayer);

        var anotherItem = ItemTestDataBuilder.CreateWeaponItem(1);
        ((DynamicTile)trade.Map[101, 100, 7]).AddItem(anotherItem);

        //act
        trade.TradeSystem.Cancel(trade.PlayerRequested);
        var result = trade.TradeSystem.Request(trade.PlayerRequesting, thirdPlayer, anotherItem);

        //assert
        result.Should().Be(SafeTradeError.None);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Requesting_player_is_notified_when_requested_player_leaves_before_acknowledging_the_trade()
    {
        //arrange
        var trade = StartTrade();

        //act
        var messages = CaptureMessagesSentTo(() => trade.TradeSystem.Cancel(trade.PlayerRequested),
            trade.PlayerRequesting);

        //assert
        messages[trade.PlayerRequesting.CreatureId].Should().Equal("Trade is cancelled.");
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Trade_is_cancelled_when_requesting_player_leaves_the_game()
    {
        //arrange
        var trade = StartTrade();

        //act
        trade.TradeSystem.Cancel(trade.PlayerRequesting);

        //assert
        AssertTradeIsClosed(trade);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Trade_is_cancelled_when_requested_player_leaves_after_acknowledging_the_trade()
    {
        //arrange
        var trade = StartTrade();
        AcknowledgeTrade(trade);

        //act
        trade.TradeSystem.Cancel(trade.PlayerRequested);

        //assert
        AssertTradeIsClosed(trade);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Trade_is_closed_once_when_requesting_player_leaves_after_the_trade_was_acknowledged()
    {
        //arrange
        var trade = StartTrade();
        AcknowledgeTrade(trade);

        //act
        trade.TradeSystem.Cancel(trade.PlayerRequesting);

        //assert
        AssertTradeIsClosed(trade);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Every_trade_addressed_to_a_player_is_cancelled_when_the_player_leaves_the_game()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);
        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var closedTrades = new List<TradeRequest>();
        tradeSystem.OnClosed += closedTrades.Add;

        var leavingPlayer = PlayerTestDataBuilder.Build(map: map);
        var firstRequestingPlayer = PlayerTestDataBuilder.Build(map: map);
        var secondRequestingPlayer = PlayerTestDataBuilder.Build(map: map);

        TradeRequestTracker.Track(new TradeRequest(firstRequestingPlayer, leavingPlayer,
            [ItemTestDataBuilder.CreateWeaponItem(1)]));
        TradeRequestTracker.Track(new TradeRequest(secondRequestingPlayer, leavingPlayer,
            [ItemTestDataBuilder.CreateWeaponItem(1)]));

        //act
        tradeSystem.Cancel(leavingPlayer);

        //assert
        closedTrades.Should().HaveCount(2);
        SafeTradeSystem.GetTradedItems(firstRequestingPlayer).Should().BeEmpty();
        SafeTradeSystem.GetTradedItems(secondRequestingPlayer).Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Trade_is_cancelled_when_requested_player_moves_away_before_acknowledging_the_trade()
    {
        //arrange
        var trade = StartTrade();

        //act
        WalkAndNotifyTrade(trade.Map, trade.PlayerRequested, Direction.South, Direction.South, Direction.South);

        //assert
        trade.PlayerRequested.Location.Y.Should().Be(103, "the player must be 3 tiles away from the requesting player");
        SafeTradeSystem.GetTradedItems(trade.PlayerRequesting).Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Trade_is_kept_when_requested_player_moves_but_stays_within_trading_distance()
    {
        //arrange
        var trade = StartTrade();

        //act
        WalkAndNotifyTrade(trade.Map, trade.PlayerRequested, Direction.South, Direction.South);

        //assert
        trade.PlayerRequested.Location.Y.Should().Be(102, "the player must be 2 tiles away from the requesting player");
        SafeTradeSystem.GetTradedItems(trade.PlayerRequesting).Should().NotBeEmpty();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Trade_is_cancelled_when_requested_player_changes_floor_before_acknowledging_the_trade()
    {
        //arrange
        var trade = StartTrade();

        //act
        TeleportAndNotifyTrade(trade.Map, trade.PlayerRequested, new Location(100, 100, 8));

        //assert
        trade.PlayerRequested.Location.Z.Should().Be(8);
        trade.PlayerRequested.Location.GetMaxSqmDistance(trade.PlayerRequesting.Location).Should()
            .BeLessThanOrEqualTo(2, "only the floor takes the player out of trading range");
        SafeTradeSystem.GetTradedItems(trade.PlayerRequesting).Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Trade_is_cancelled_when_requesting_player_changes_floor()
    {
        //arrange
        var trade = StartTrade();

        //act
        TeleportAndNotifyTrade(trade.Map, trade.PlayerRequesting, new Location(101, 100, 8));

        //assert
        trade.PlayerRequesting.Location.Z.Should().Be(8);
        trade.PlayerRequested.Location.GetMaxSqmDistance(trade.PlayerRequesting.Location).Should()
            .BeLessThanOrEqualTo(2, "only the floor takes the player out of trading range");
        SafeTradeSystem.GetTradedItems(trade.PlayerRequesting).Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Both_players_are_notified_when_the_trade_is_cancelled_because_a_player_moved_out_of_range()
    {
        //arrange
        var trade = StartTrade();

        //act
        var messages = CaptureMessagesSentTo(
            () => WalkAndNotifyTrade(trade.Map, trade.PlayerRequested, Direction.South, Direction.South,
                Direction.South),
            trade.PlayerRequesting, trade.PlayerRequested);

        //assert
        messages[trade.PlayerRequesting.CreatureId].Should().Equal("Trade is cancelled.");
        messages[trade.PlayerRequested.CreatureId].Should().Equal("Trade is cancelled.");
    }

    private sealed record StartedTrade(
        SafeTradeSystem TradeSystem,
        IMap Map,
        IPlayer PlayerRequesting,
        IPlayer PlayerRequested,
        IItem Item,
        List<TradeRequest> ClosedTrades);

    /// <summary>
    ///     The requesting player offers an item to the requested player, who has not offered anything back yet.
    /// </summary>
    private static StartedTrade StartTrade()
    {
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);
        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var closedTrades = new List<TradeRequest>();
        tradeSystem.OnClosed += closedTrades.Add;

        var playerRequesting = PlayerTestDataBuilder.Build(hp: 10, map: map);
        var playerRequested = PlayerTestDataBuilder.Build(hp: 10, map: map);

        ((DynamicTile)map[100, 100, 7]).AddCreature(playerRequested);
        ((DynamicTile)map[101, 100, 7]).AddCreature(playerRequesting);

        var item = ItemTestDataBuilder.CreateWeaponItem(1);
        ((DynamicTile)map[101, 100, 7]).AddItem(item);

        tradeSystem.Request(playerRequesting, playerRequested, item).Should().Be(SafeTradeError.None);

        return new StartedTrade(tradeSystem, map, playerRequesting, playerRequested, item, closedTrades);
    }

    /// <summary>
    ///     The requested player answers with an item of their own, which acknowledges the trade.
    /// </summary>
    private static void AcknowledgeTrade(StartedTrade trade)
    {
        var item = ItemTestDataBuilder.CreateWeaponItem(1);
        ((DynamicTile)trade.Map[100, 100, 7]).AddItem(item);

        trade.TradeSystem.Request(trade.PlayerRequested, trade.PlayerRequesting, item).Should()
            .Be(SafeTradeError.None);
    }

    private static void AssertTradeIsClosed(StartedTrade trade)
    {
        trade.ClosedTrades.Should().ContainSingle("the trade is closed once, whoever offered something");
        SafeTradeSystem.GetTradedItems(trade.PlayerRequesting).Should().BeEmpty();
        SafeTradeSystem.GetTradedItems(trade.PlayerRequested).Should().BeEmpty();
    }

    private static void WalkAndNotifyTrade(IMap map, IPlayer player, params Direction[] directions)
    {
        var creatureMovementService = CreateMovementServiceNotifyingTrades(map);

        player.WalkTo(directions);

        foreach (var _ in directions)
        {
            creatureMovementService.MoveCreature(player);
        }
    }

    /// <summary>
    ///     Moves the player the way teleport tiles, stairs and scripts do, without walking there.
    /// </summary>
    private static void TeleportAndNotifyTrade(IMap map, IPlayer player, Location destination)
    {
        var creatureMovementService = CreateMovementServiceNotifyingTrades(map);

        creatureMovementService.MoveCreature(player, destination, forced: true, isTeleport: true).Should().BeTrue();
    }

    private static CreatureMovementService CreateMovementServiceNotifyingTrades(IMap map)
    {
        EventAggregatorTestHelper.SetupEventAggregator<CreatureMovedEvent>(e =>
            TradeRequestEventHandler.OnPlayerMoved(e.Creature, e.FromLocation, e.ToLocation, e.Spectators));

        return new CreatureMovementService(map, new CylinderOperation(map), new CreatureMovementValidation(map),
            new Mock<IStaticToDynamicTileService>().Object);
    }

    /// <summary>
    ///     Runs the action and returns the messages each of the given players was sent meanwhile.
    /// </summary>
    private static Dictionary<uint, List<string>> CaptureMessagesSentTo(Action action, params IPlayer[] players)
    {
        var messagesByPlayerId = new Dictionary<uint, List<string>>();

        foreach (var player in players)
        {
            messagesByPlayerId[player.CreatureId] = [];
        }

        void OnOperationFailed(uint playerId, string message, EffectT effect)
        {
            if (messagesByPlayerId.TryGetValue(playerId, out var messages))
            {
                messages.Add(message);
            }
        }

        OperationFailService.OnOperationFailed += OnOperationFailed;

        try
        {
            action();
        }
        finally
        {
            OperationFailService.OnOperationFailed -= OnOperationFailed;
        }

        return messagesByPlayerId;
    }

    #endregion

    #region Other trades of the same player

    // The tests below track the trades directly, so a player holds an invitation and a trade of their own at once.
    // Closing one trade must not touch the other one, whatever way the player got there.

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Other_trade_of_the_requested_player_stays_open_when_a_trade_is_cancelled()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);
        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var closedTrades = new List<TradeRequest>();
        tradeSystem.OnClosed += closedTrades.Add;

        var requestingPlayer = PlayerTestDataBuilder.Build(map: map);
        var requestedPlayer = PlayerTestDataBuilder.Build(map: map);
        var otherPartner = PlayerTestDataBuilder.Build(map: map);

        var cancelledTrade = TrackTrade(requestingPlayer, requestedPlayer, ItemTestDataBuilder.CreateWeaponItem(1));
        var otherTrade = TrackTrade(requestedPlayer, otherPartner, ItemTestDataBuilder.CreateWeaponItem(1));

        //act
        tradeSystem.Cancel(cancelledTrade);

        //assert
        closedTrades.Should().ContainSingle().Which.Should().BeSameAs(cancelledTrade);
        SafeTradeSystem.GetTradedItems(requestingPlayer).Should().BeEmpty();
        SafeTradeSystem.GetTradedItems(requestedPlayer).Should().Equal(otherTrade.Items);
        ItemTradedTracker.GetTradeRequest(otherTrade.Items[0]).Should().BeSameAs(otherTrade);

        tradeSystem.Cancel(otherTrade);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Other_trade_stays_open_when_invited_player_moves_away_from_the_inviter_but_not_from_the_other_partner()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);
        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inviter = PlayerTestDataBuilder.Build(map: map);
        var invitedPlayer = PlayerTestDataBuilder.Build(map: map);
        var otherPartner = PlayerTestDataBuilder.Build(map: map);

        ((DynamicTile)map[100, 100, 7]).AddCreature(inviter);
        ((DynamicTile)map[102, 100, 7]).AddCreature(invitedPlayer);
        ((DynamicTile)map[105, 100, 7]).AddCreature(otherPartner);

        var inviterItem = ItemTestDataBuilder.CreateWeaponItem(1);
        ((DynamicTile)map[100, 100, 7]).AddItem(inviterItem);

        var invitedPlayerItem = ItemTestDataBuilder.CreateWeaponItem(1);
        ((DynamicTile)map[102, 100, 7]).AddItem(invitedPlayerItem);

        TrackTrade(inviter, invitedPlayer, inviterItem);
        var otherTrade = TrackTrade(invitedPlayer, otherPartner, invitedPlayerItem);

        //act
        WalkAndNotifyTrade(map, invitedPlayer, Direction.East);

        //assert
        invitedPlayer.Location.X.Should().Be(103, "that is 3 tiles from the inviter and 2 from the other partner");
        SafeTradeSystem.GetTradedItems(inviter).Should().BeEmpty("the invitation is out of range");
        SafeTradeSystem.GetTradedItems(invitedPlayer).Should().Equal(otherTrade.Items);
        ItemTradedTracker.GetTradeRequest(invitedPlayerItem).Should().BeSameAs(otherTrade);

        tradeSystem.Cancel(otherTrade);
    }

    /// <summary>
    ///     Tracks a trade without going through the request validation, so a player can hold an invitation
    ///     and a trade of their own at the same time.
    /// </summary>
    private static TradeRequest TrackTrade(IPlayer requestingPlayer, IPlayer requestedPlayer, IItem item)
    {
        var tradeRequest = new TradeRequest(requestingPlayer, requestedPlayer, [item]);

        TradeRequestTracker.Track(tradeRequest);
        ItemTradedTracker.TrackItems(tradeRequest.Items, tradeRequest);

        return tradeRequest;
    }

    #endregion

    #region Item movement cancellation

    [Fact]
    public void Trade_is_cancelled_when_item_is_removed_from_tile()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10, map: map);
        var secondPlayer = PlayerTestDataBuilder.Build(map: map);

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var item = ItemTestDataBuilder.CreateWeaponItem(1);

        ((DynamicTile)map[101, 100, 7]).AddItem(item);

        //act
        tradeSystem.Request(player, secondPlayer, item);
        ((DynamicTile)map[101, 100, 7]).RemoveItem(item);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_is_removed_from_inventory()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue, inventoryMap: inventory);
        var secondPlayer = PlayerTestDataBuilder.Build();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var item = inventory[Slot.Left].Item;

        //act
        tradeSystem.Request(player, secondPlayer, item);
        player.Inventory.RemoveItem(Slot.Left, 1);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_is_removed_from_inventory_backpack()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue, inventoryMap: inventory);
        var secondPlayer = PlayerTestDataBuilder.Build();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var backpack = (IContainer)inventory[Slot.Backpack].Item;
        var item = ItemTestDataBuilder.CreateWeaponItem(1);

        backpack.AddItem(item);

        //act
        tradeSystem.Request(player, secondPlayer, backpack);
        backpack.RemoveItem(item, 1);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, player);
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_is_added_to_traded_backpack()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue, inventoryMap: inventory);
        var secondPlayer = PlayerTestDataBuilder.Build();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var backpack = (IContainer)inventory[Slot.Backpack].Item;
        var item = ItemTestDataBuilder.CreateWeaponItem(1);
        var item3 = ItemTestDataBuilder.CreateWeaponItem(1);

        backpack.AddItem(item);

        //act
        tradeSystem.Request(player, secondPlayer, backpack);
        backpack.AddItem(item3, 1);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, player);
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_is_joined_to_traded_backpack()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue, inventoryMap: inventory);
        var secondPlayer = PlayerTestDataBuilder.Build();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var backpack = (IContainer)inventory[Slot.Backpack].Item;
        var item = ItemTestDataBuilder.CreateFood(1, 2);
        var item2 = ItemTestDataBuilder.CreateFood(1, 3);

        backpack.AddItem(item);

        //act
        tradeSystem.Request(player, secondPlayer, backpack);
        backpack.AddItem(item2);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, player);
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_is_added_to_inner_bag_on_traded_backpack()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue, inventoryMap: inventory);
        var secondPlayer = PlayerTestDataBuilder.Build();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var backpack = (IContainer)inventory[Slot.Backpack].Item;
        var item = ItemTestDataBuilder.CreateWeaponItem(1);
        var item3 = ItemTestDataBuilder.CreateWeaponItem(1);

        var innerBag = ItemTestDataBuilder.CreateBackpack();

        backpack.AddItem(innerBag);
        backpack.AddItem(item);

        //act
        tradeSystem.Request(player, secondPlayer, backpack);
        innerBag.AddItem(item3, 1);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, player);
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_is_added_to_traded_backpack_in_the_ground()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var backpack = ItemTestDataBuilder.CreateBackpack();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);
        ((DynamicTile)map[100, 100, 7]).AddItem(backpack);

        var item = ItemTestDataBuilder.CreateWeaponItem(1);
        var item3 = ItemTestDataBuilder.CreateWeaponItem(1);

        backpack.AddItem(item);

        //act
        tradeSystem.Request(player, secondPlayer, backpack);
        backpack.AddItem(item3, 1);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, player);
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_is_removed_from_traded_backpack_in_the_ground()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var backpack = ItemTestDataBuilder.CreateBackpack();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);
        ((DynamicTile)map[100, 100, 7]).AddItem(backpack);

        var item = ItemTestDataBuilder.CreateWeaponItem(1);

        backpack.AddItem(item);

        //act
        tradeSystem.Request(player, secondPlayer, backpack);
        backpack.RemoveItem(item, 1);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, player);
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    #endregion

    #region Item consumption cancellation

    [Fact]
    public void Trade_is_cancelled_when_item_is_consumed_from_tile()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10);
        var secondPlayer = PlayerTestDataBuilder.Build();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var item = ItemTestDataBuilder.CreateFood(1, 5);

        ((DynamicTile)map[101, 100, 7]).AddItem(item);

        //act
        tradeSystem.Request(player, secondPlayer, item);
        player.Use(item, player);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_is_consumed_from_container_in_the_ground()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10);
        var secondPlayer = PlayerTestDataBuilder.Build();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var backpack = ItemTestDataBuilder.CreateBackpack();
        var item = ItemTestDataBuilder.CreateFood(1, 5);

        backpack.AddItem(item);

        ((DynamicTile)map[101, 100, 7]).AddItem(backpack);

        //act
        tradeSystem.Request(player, secondPlayer, backpack);
        player.Use(item, player);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_is_consumed_from_inventory()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        var player = PlayerTestDataBuilder.Build(hp: 10, inventoryMap: inventory, capacity: uint.MaxValue);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var monster = MonsterTestDataBuilder.Build();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);
        ((DynamicTile)map[102, 100, 7]).AddCreature(monster);

        var backpack = (IContainer)player.Inventory[Slot.Backpack];
        var innerBackpack = ItemTestDataBuilder.CreateBackpack();

        var food = ItemTestDataBuilder.CreateFood(1, 5);

        innerBackpack.AddItem(food);
        backpack.AddItem(innerBackpack);

        //act
        tradeSystem.Request(player, secondPlayer, backpack);
        player.Use(food, player);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_is_split_inside_inventory_backpack()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        var player = PlayerTestDataBuilder.Build(hp: 10, inventoryMap: inventory, capacity: uint.MaxValue);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var monster = MonsterTestDataBuilder.Build();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);
        ((DynamicTile)map[102, 100, 7]).AddCreature(monster);

        var backpack = (IContainer)player.Inventory[Slot.Backpack];
        var innerBackpack = ItemTestDataBuilder.CreateBackpack();

        var food = ItemTestDataBuilder.CreateFood(1, 5);

        innerBackpack.AddItem(food);
        backpack.AddItem(innerBackpack);

        //act
        tradeSystem.Request(player, secondPlayer, backpack);
        innerBackpack.RemoveItem(0, 3, out var removed);
        innerBackpack.AddItem(removed);

        //assert
        AssertTradeIsCancelled(tradeSystem, map, secondPlayer);
    }

    [Fact]
    public void Trade_is_cancelled_when_equipped_throwing_weapon_is_used_up()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        // A thrown weapon is only used up when throwing weapons are not infinite.
        var attackService = AttackServiceTestBuilder.Build(map, combatConfig: new CombatConfiguration
        {
            InfiniteAmmo = false,
            InfiniteThrowingWeapon = false
        });

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var monster = MonsterTestDataBuilder.Build();

        var distanceWeapon = ItemTestDataBuilder.CreateThrowableDistanceItem(10, 10, breakChance: 100);

        player.Inventory.AddItem(distanceWeapon, (byte)Slot.Left);

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);
        ((DynamicTile)map[102, 100, 7]).AddCreature(monster);

        RequestTradeAndAssertItIsOpen(tradeSystem, player, secondPlayer, distanceWeapon);

        //act
        attackService.Execute(new AttackInput(player, monster, PlayerCombatParameterBuilder.Build(player, monster)));

        //assert
        distanceWeapon.Amount.Should().BeLessThan(10, "the throw used up a weapon");
        AssertTradeIsCancelled(tradeSystem, map, player, secondPlayer, distanceWeapon);
    }

    #endregion

    #region Item decay cancellation

    [Fact]
    public void Trade_is_cancelled_when_item_decays_in_the_ground()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var item = CreateExpiredDecayingItem();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);
        ((DynamicTile)map[101, 100, 7]).AddItem(item);

        var decayableItemManager = DecayableItemManagerTestBuilder.Build(map, new ItemTypeStore());
        decayableItemManager.Add(item);

        RequestTradeAndAssertItIsOpen(tradeSystem, player, secondPlayer, item);

        //act
        decayableItemManager.DecayExpiredItems();

        //assert
        AssertTradeIsCancelled(tradeSystem, map, player, secondPlayer, item);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_decays_inside_a_backpack_on_ground()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var backpack = ItemTestDataBuilder.CreateBackpack();
        var item = CreateExpiredDecayingItem();
        backpack.AddItem(item);

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);
        ((DynamicTile)map[101, 100, 7]).AddItem(backpack);

        var decayableItemManager = DecayableItemManagerTestBuilder.Build(map, new ItemTypeStore());
        decayableItemManager.Add(item);

        RequestTradeAndAssertItIsOpen(tradeSystem, player, secondPlayer, backpack);

        //act
        decayableItemManager.DecayExpiredItems();

        //assert
        AssertTradeIsCancelled(tradeSystem, map, player, secondPlayer, backpack);
    }

    [Fact]
    public void Trade_is_cancelled_when_item_decays_inside_the_inventory_backpack()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue, inventoryMap: inventory);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var backpack = (IContainer)player.Inventory[Slot.Backpack];
        var item = CreateExpiredDecayingItem();
        backpack.AddItem(item);

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var decayableItemManager = DecayableItemManagerTestBuilder.Build(map, new ItemTypeStore());
        decayableItemManager.Add(item);

        RequestTradeAndAssertItIsOpen(tradeSystem, player, secondPlayer, backpack);

        //act
        decayableItemManager.DecayExpiredItems();

        //assert
        AssertTradeIsCancelled(tradeSystem, map, player, secondPlayer, backpack);
    }

    [Fact]
    public void Trade_is_cancelled_when_traded_item_turns_into_its_expire_target_inside_a_backpack_on_ground()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var backpack = ItemTestDataBuilder.CreateBackpack();
        var item = CreateExpiredDecayingItem(ExpireTargetId);
        backpack.AddItem(item);

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);
        ((DynamicTile)map[101, 100, 7]).AddItem(backpack);

        var decayableItemManager = DecayableItemManagerTestBuilder.Build(map, CreateItemTypeStoreWithExpireTarget());
        decayableItemManager.Add(item);

        // The item is offered, not the backpack, so the trade does not watch the backpack.
        RequestTradeAndAssertItIsOpen(tradeSystem, player, secondPlayer, item);

        //act
        decayableItemManager.DecayExpiredItems();

        //assert
        item.ServerId.Should().Be(ExpireTargetId, "the item turned into its expire target");
        AssertTradeIsCancelled(tradeSystem, map, player, secondPlayer, item);
    }

    [Fact]
    public void Trade_is_cancelled_when_traded_item_turns_into_its_expire_target_inside_the_inventory_backpack()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue, inventoryMap: inventory);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var backpack = (IContainer)player.Inventory[Slot.Backpack];
        var item = CreateExpiredDecayingItem(ExpireTargetId);
        backpack.AddItem(item);

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var decayableItemManager = DecayableItemManagerTestBuilder.Build(map, CreateItemTypeStoreWithExpireTarget());
        decayableItemManager.Add(item);

        // The item is offered, not the backpack, so the trade does not watch the backpack.
        RequestTradeAndAssertItIsOpen(tradeSystem, player, secondPlayer, item);

        //act
        decayableItemManager.DecayExpiredItems();

        //assert
        item.ServerId.Should().Be(ExpireTargetId, "the item turned into its expire target");
        AssertTradeIsCancelled(tradeSystem, map, player, secondPlayer, item);
    }

    [Fact]
    public void Trade_is_cancelled_when_traded_item_is_replaced_by_an_item_of_another_group_inside_a_backpack_on_ground()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var backpack = ItemTestDataBuilder.CreateBackpack();
        var item = CreateExpiredDecayingItem(ExpireTargetId);
        backpack.AddItem(item);

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);
        ((DynamicTile)map[101, 100, 7]).AddItem(backpack);

        var decayableItemManager = DecayableItemManagerTestBuilder.Build(map,
            CreateItemTypeStoreWithExpireTarget(ItemGroup.MeleeWeapon));
        decayableItemManager.Add(item);

        RequestTradeAndAssertItIsOpen(tradeSystem, player, secondPlayer, item);

        //act
        decayableItemManager.DecayExpiredItems();

        //assert
        backpack.Items.Should().ContainSingle().Which.Should().NotBeSameAs(item, "another item took the slot");
        AssertTradeIsCancelled(tradeSystem, map, player, secondPlayer, item);
    }

    [Fact]
    public void Trade_is_cancelled_when_inventory_item_decays()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var item = CreateExpiredDecayingItem();

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        inventory[Slot.Left] = (item, 1);

        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue, inventoryMap: inventory);
        var secondPlayer = PlayerTestDataBuilder.Build();

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);

        var decayableItemManager = DecayableItemManagerTestBuilder.Build(map, new ItemTypeStore());
        decayableItemManager.Add(item);

        RequestTradeAndAssertItIsOpen(tradeSystem, player, secondPlayer, item);

        //act
        decayableItemManager.DecayExpiredItems();

        //assert
        AssertTradeIsCancelled(tradeSystem, map, player, secondPlayer, item);
    }

    [Fact]
    public void Trade_is_cancelled_when_the_bag_that_holds_the_traded_item_disappears()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var backpack = ItemTestDataBuilder.CreateBackpack();
        var expiredBag = CreateExpiredDecayingBag();
        var item = ItemTestDataBuilder.CreateWeaponItem(4);
        expiredBag.AddItem(item);
        backpack.AddItem(expiredBag);

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);
        ((DynamicTile)map[101, 100, 7]).AddItem(backpack);

        var decayableItemManager = DecayableItemManagerTestBuilder.Build(map, new ItemTypeStore());
        decayableItemManager.Add(expiredBag);

        RequestTradeAndAssertItIsOpen(tradeSystem, player, secondPlayer, item);

        //act
        decayableItemManager.DecayExpiredItems();

        //assert
        backpack.Items.Should().BeEmpty("the bag disappeared");
        AssertTradeIsCancelled(tradeSystem, map, player, secondPlayer, item);
    }

    [Fact]
    public void Trade_is_cancelled_when_the_bag_that_holds_the_traded_item_is_replaced_by_an_item_of_another_group()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(hp: 10, capacity: uint.MaxValue);
        var secondPlayer = PlayerTestDataBuilder.Build();

        var backpack = ItemTestDataBuilder.CreateBackpack();
        var expiredBag = CreateExpiredDecayingBag(ExpireTargetId);
        var item = ItemTestDataBuilder.CreateWeaponItem(4);
        expiredBag.AddItem(item);
        backpack.AddItem(expiredBag);

        ((DynamicTile)map[100, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(player);
        ((DynamicTile)map[101, 100, 7]).AddItem(backpack);

        var decayableItemManager = DecayableItemManagerTestBuilder.Build(map,
            CreateItemTypeStoreWithExpireTarget(ItemGroup.MeleeWeapon));
        decayableItemManager.Add(expiredBag);

        RequestTradeAndAssertItIsOpen(tradeSystem, player, secondPlayer, item);

        //act
        decayableItemManager.DecayExpiredItems();

        //assert
        backpack.Items.Should().ContainSingle().Which.Should().NotBeSameAs(expiredBag, "another item took the slot");
        AssertTradeIsCancelled(tradeSystem, map, player, secondPlayer, item);
    }

    #endregion
}
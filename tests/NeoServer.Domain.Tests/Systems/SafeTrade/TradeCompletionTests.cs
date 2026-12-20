using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Items.Services;
using NeoServer.Domain.SafeTrade;
using NeoServer.Domain.SafeTrade.Operations;
using NeoServer.Domain.SafeTrade.Request;
using NeoServer.Domain.SafeTrade.Trackers;
using NeoServer.Domain.SafeTrade.Validations;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.World.Models.Tiles;

namespace NeoServer.Domain.Tests.Systems.SafeTrade;

public class TradeCompletionTests
{
    [Fact]
    public void Trade_completes_when_both_players_have_capacity()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var player = PlayerTestDataBuilder.Build(capacity: 100);
        var secondPlayer = PlayerTestDataBuilder.Build(capacity: 100);

        var item1 = ItemTestDataBuilder.CreateWeaponItem(1, weight: 100);
        var item2 = ItemTestDataBuilder.CreateWeaponItem(1, weight: 100);

        ((DynamicTile)map[100, 100, 7]).AddCreature(player);
        ((DynamicTile)map[101, 100, 7]).AddCreature(secondPlayer);

        player.Inventory.AddItem(item1, Slot.Left);
        secondPlayer.Inventory.AddItem(item2, Slot.Left);

        tradeSystem.Request(player, secondPlayer, item1);
        tradeSystem.Request(secondPlayer, player, item2);

        //act
        tradeSystem.AcceptTrade(player);
        var result = tradeSystem.AcceptTrade(secondPlayer);

        //assert
        result.Should().Be(SafeTradeError.None);

        player.Inventory[Slot.Left].Should().Be(item2);
        secondPlayer.Inventory[Slot.Left].Should().Be(item1);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Trade_is_not_completed_when_requested_player_accepted_a_trade_with_someone_else()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var requestingPlayer = PlayerTestDataBuilder.Build(capacity: 100);
        var requestedPlayer = PlayerTestDataBuilder.Build(capacity: 100);
        var otherPartner = PlayerTestDataBuilder.Build(capacity: 100);

        var requestingPlayerItem = ItemTestDataBuilder.CreateWeaponItem(1, weight: 100);
        var requestedPlayerItem = ItemTestDataBuilder.CreateWeaponItem(1, weight: 100);

        ((DynamicTile)map[100, 100, 7]).AddCreature(requestingPlayer);
        ((DynamicTile)map[101, 100, 7]).AddCreature(requestedPlayer);
        ((DynamicTile)map[102, 100, 7]).AddCreature(otherPartner);

        requestingPlayer.Inventory.AddItem(requestingPlayerItem, Slot.Left);
        requestedPlayer.Inventory.AddItem(requestedPlayerItem, Slot.Left);

        // The requested player offered nothing back to the requesting player, but accepted a trade with someone else.
        var invitation = TrackTrade(requestingPlayer, requestedPlayer, requestingPlayerItem);
        var otherTrade = TrackTrade(requestedPlayer, otherPartner, requestedPlayerItem);
        otherTrade.Accept();

        //act
        var result = tradeSystem.AcceptTrade(requestingPlayer);

        //assert
        result.Should().Be(SafeTradeError.None);

        requestingPlayer.Inventory[Slot.Left].Should().Be(requestingPlayerItem);
        requestedPlayer.Inventory[Slot.Left].Should().Be(requestedPlayerItem);

        SafeTradeSystem.GetTradedItems(requestingPlayer).Should().Equal(requestingPlayerItem);
        SafeTradeSystem.GetTradedItems(requestedPlayer).Should().Equal(requestedPlayerItem);

        tradeSystem.Cancel(invitation);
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

    [Fact]
    [ThreadBlocking]
    public void Trade_completes_when_both_players_have_free_slots()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        var player = PlayerTestDataBuilder.Build(capacity: 1000, inventoryMap: inventory, map: map);
        var secondPlayer = PlayerTestDataBuilder.Build(capacity: 1000, map: map);

        var item1 = ItemTestDataBuilder.CreateWeaponItem(20, weight: 100);
        var item2 = ItemTestDataBuilder.CreateWeaponItem(21, weight: 100);

        ((DynamicTile)map[100, 100, 7]).AddCreature(player);
        ((DynamicTile)map[101, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[100, 100, 7]).AddItem(item1);
        ((DynamicTile)map[101, 100, 7]).AddItem(item2);

        tradeSystem.Request(player, secondPlayer, item1);
        tradeSystem.Request(secondPlayer, player, item2);

        //act
        tradeSystem.AcceptTrade(player);
        var result = tradeSystem.AcceptTrade(secondPlayer);

        //assert
        result.Should().Be(SafeTradeError.None);

        ((DynamicTile)map[100, 100, 7]).TopDownItemOnStack.Should().NotBe(item1);
        ((DynamicTile)map[101, 100, 7]).TopDownItemOnStack.Should().NotBe(item2);

        player.Inventory.BackpackSlot.Items[0].Should().Be(item2);
        secondPlayer.Inventory.Weapon.Should().Be(item1);
    }

    [Fact]
    public void Trade_completes_when_both_players_trade_their_own_backpack()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        var inventory2 = InventoryTestDataBuilder.GenerateInventory();

        var player = PlayerTestDataBuilder.Build(capacity: 1000, inventoryMap: inventory);
        var secondPlayer = PlayerTestDataBuilder.Build(capacity: 1000, inventoryMap: inventory2);

        var backpackFromPlayer1 = player.Inventory.BackpackSlot;
        var backpackFromPlayer2 = secondPlayer.Inventory.BackpackSlot;

        ((DynamicTile)map[100, 100, 7]).AddCreature(player);
        ((DynamicTile)map[101, 100, 7]).AddCreature(secondPlayer);

        tradeSystem.Request(player, secondPlayer, backpackFromPlayer1);
        tradeSystem.Request(secondPlayer, player, backpackFromPlayer2);

        //act
        tradeSystem.AcceptTrade(player);
        var result = tradeSystem.AcceptTrade(secondPlayer);

        //assert
        result.Should().Be(SafeTradeError.None);

        player.Inventory.BackpackSlot.Should().Be(backpackFromPlayer2);
        secondPlayer.Inventory.BackpackSlot.Should().Be(backpackFromPlayer1);
    }

    [Fact]
    public void Trade_completes_when_both_players_have_free_slots_to_join_cumulative_item()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);

        var tradeSystem = new SafeTradeSystem(new TradeItemExchanger(new ItemRemoveService(map)), map);

        var inventory = InventoryTestDataBuilder.GenerateInventory();
        inventory[Slot.Left] = (ItemTestDataBuilder.CreateThrowableDistanceItem(1, 50, 1), 1);

        var player = PlayerTestDataBuilder.Build(capacity: 1000, inventoryMap: inventory, map: map);
        var secondPlayer = PlayerTestDataBuilder.Build(capacity: 1000, map: map);

        player.Inventory.RemoveItem(Slot.Backpack, 1);

        var item1 = ItemTestDataBuilder.CreateWeaponItem(1, weight: 100);
        var item2 = ItemTestDataBuilder.CreateThrowableDistanceItem(1, 50, 1);

        ((DynamicTile)map[100, 100, 7]).AddCreature(player);
        ((DynamicTile)map[101, 100, 7]).AddCreature(secondPlayer);
        ((DynamicTile)map[100, 100, 7]).AddItem(item1);
        ((DynamicTile)map[101, 100, 7]).AddItem(item2);

        tradeSystem.Request(player, secondPlayer, item1);
        tradeSystem.Request(secondPlayer, player, item2);

        //act
        tradeSystem.AcceptTrade(player);
        var result = tradeSystem.AcceptTrade(secondPlayer);

        //assert
        result.Should().Be(SafeTradeError.None);

        ((DynamicTile)map[100, 100, 7]).TopDownItemOnStack.Should().NotBe(item1);
        ((DynamicTile)map[101, 100, 7]).TopDownItemOnStack.Should().NotBe(item2);

        player.Inventory.Weapon.ServerId.Should().Be(1);
        player.Inventory.Weapon.Amount.Should().Be(100);

        secondPlayer.Inventory.Weapon.Should().Be(item1);
    }
}
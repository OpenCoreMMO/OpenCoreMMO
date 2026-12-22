using LuaNET;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Contracts.World.Tiles;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Items;
using NeoServer.Domain.Items.Bases;
using NeoServer.Domain.Items.Services;
using NeoServer.Domain.Items.Services.ItemTransform;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.World.Events;
using NeoServer.Scripts.LuaJIT;
using NeoServer.Scripts.LuaJIT.Functions;

namespace NeoServer.Domain.Tests.Server;

public class LuaItemTransformAndDecayTests : IDisposable
{
    private const ushort GoldCoinId = 2148;
    private const ushort PlatinumCoinId = 2152;
    private const ushort ArrowId = 2544;
    private const ushort OpenDoorId = 1000;
    private const ushort ClosedDoorId = 1001;
    private const ushort LockedDoorId = 1002;
    private const ushort RubbleId = 1003;

    private static readonly Location TileLocation = new(105, 105, 7);

    private readonly LuaState _luaState = Lua.NewState();

    public void Dispose()
    {
        Lua.Close(_luaState);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    [InlineData(80, 80)]
    [InlineData(20, 20)]
    [InlineData(250, 100)]
    public void Item_transform_sets_the_count_of_a_stack_in_a_container(int count, int expectedAmount)
    {
        // Arrange
        var goldCoins = ItemTestDataBuilder.CreateCumulativeItem(GoldCoinId, 50);
        var backpack = ItemTestDataBuilder.CreateBackpack(items: [goldCoins]);
        SetUpItemFunctions(null, goldCoins);

        // Act
        Transform(goldCoins, GoldCoinId, count);

        // Assert
        backpack.Items.Should().ContainSingle().Which.Amount.Should().Be((byte)expectedAmount);
        backpack.Weight.Should().Be(20 + expectedAmount);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Item_transform_removes_a_stack_when_the_count_is_zero()
    {
        // Arrange
        var goldCoins = ItemTestDataBuilder.CreateCumulativeItem(GoldCoinId, 50);
        var backpack = ItemTestDataBuilder.CreateBackpack(items: [goldCoins]);
        SetUpItemFunctions(null, goldCoins);

        // Act
        Transform(goldCoins, GoldCoinId, 0);

        // Assert
        backpack.Items.Should().BeEmpty();
        backpack.Weight.Should().Be(20);
    }

    [Fact]
    [Trait("Category", "Validation")]
    [ThreadBlocking]
    public void Item_transform_keeps_the_item_when_the_new_id_does_not_exist()
    {
        // Arrange
        var goldCoins = ItemTestDataBuilder.CreateCumulativeItem(GoldCoinId, 50);
        var backpack = ItemTestDataBuilder.CreateBackpack(items: [goldCoins]);
        SetUpItemFunctions(null, goldCoins);

        LuaScriptInterface.PushUserdata(_luaState, goldCoins);
        Lua.PushNumber(_luaState, PlatinumCoinId);

        // Act
        ItemFunctions.LuaItemTransform(_luaState);

        // Assert
        Lua.IsNil(_luaState, -1).Should().BeTrue();
        backpack.Items.Should().ContainSingle().Which.ServerId.Should().Be(GoldCoinId);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    [InlineData(1, 100)]
    [InlineData(100, 1)]
    public void Item_transform_gives_a_stack_of_another_type_the_requested_count(byte amount, int count)
    {
        // Arrange
        var goldCoins = ItemTestDataBuilder.CreateCumulativeItem(GoldCoinId, amount);
        var platinumCoins = ItemTestDataBuilder.CreateCumulativeItem(PlatinumCoinId);
        var backpack = ItemTestDataBuilder.CreateBackpack(items: [goldCoins]);
        SetUpItemFunctions(null, goldCoins, platinumCoins);

        // Act
        Transform(goldCoins, PlatinumCoinId, count);

        // Assert
        var stack = backpack.Items.Should().ContainSingle().Which;
        stack.ServerId.Should().Be(PlatinumCoinId);
        stack.Amount.Should().Be((byte)count);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    [InlineData(30)]
    [InlineData(4)]
    public void Item_transform_updates_the_carried_weight_of_a_stack_in_a_slot(int count)
    {
        // Arrange
        var arrows = (ICumulative)ItemTestDataBuilder.CreateAmmo(ArrowId, 10);
        var player = PlayerTestDataBuilder.Build(inventoryMap: new Dictionary<Slot, (IItem Item, ushort Id)>
        {
            [Slot.Ammo] = (arrows, ArrowId)
        });
        var weightBefore = player.Inventory.TotalWeight;
        SetUpItemFunctions(null, arrows);

        // Act
        Transform(arrows, ArrowId, count);

        // Assert
        arrows.Amount.Should().Be((byte)count);
        player.Inventory.TotalWeight.Should().Be(weightBefore + (count - 10));
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Item_transform_tells_clients_the_new_count_of_a_stack_on_the_ground()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var goldCoins = ItemTestDataBuilder.CreateCumulativeItem(GoldCoinId, 50);
        ((IDynamicTile)map[TileLocation]).AddItem(goldCoins);
        SetUpItemFunctions(map, goldCoins);

        IItem updatedItem = null;
        EventAggregatorTestHelper.SetupEventAggregator<TileChangedEvent>(@event => updatedItem = @event.Item);

        // Act
        Transform(goldCoins, GoldCoinId, 80);

        // Assert
        goldCoins.Amount.Should().Be(80);
        updatedItem.Should().BeSameAs(goldCoins);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Item_decay_with_a_target_changes_only_that_item()
    {
        // Arrange
        var doorType = CreateDecayingType(OpenDoorId, ClosedDoorId);
        var scriptedDoor = new Item(doorType, TileLocation);
        var otherDoor = new Item(doorType, TileLocation);
        SetUpItemFunctions(null, scriptedDoor);
        EventAggregatorTestHelper.SetupEmptyEventAggregator();

        // Act
        Decay(scriptedDoor, LockedDoorId);

        // Assert
        scriptedDoor.Decay.DecaysTo.Should().Be(LockedDoorId);
        otherDoor.Decay.DecaysTo.Should().Be(ClosedDoorId);
        doorType.Attributes.HasAttribute(ItemTypeAttribute.DecayTo).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Item_decays_into_the_script_target_and_then_follows_the_type_of_the_new_item()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        IItem door = new Item(CreateDecayingType(OpenDoorId, ClosedDoorId), TileLocation);
        IItem lockedDoor = new Item(CreateDecayingType(LockedDoorId, RubbleId), TileLocation);
        ((IDynamicTile)map[TileLocation]).AddItem(door);
        var transformService = SetUpItemFunctions(map, door, lockedDoor);
        EventAggregatorTestHelper.SetupEmptyEventAggregator();

        // Act
        Decay(door, LockedDoorId);
        new DecayService(transformService).Decay(door);

        // Assert
        door.ServerId.Should().Be(LockedDoorId);
        door.Decay.DecaysTo.Should().Be(RubbleId);
    }

    /// <summary>
    ///     Gives the Lua item functions a transform service that knows the types of the given items
    /// </summary>
    private static ItemTransformService SetUpItemFunctions(IMap map, params IItem[] items)
    {
        var itemTypeStore = ItemTypeStoreTestBuilder.Build(items);
        var transformService = new ItemTransformService(ItemFactoryTestBuilder.Build(itemTypeStore), map,
            itemTypeStore, null, null);

        _ = new ItemFunctions(transformService, itemTypeStore, map, null);

        return transformService;
    }

    private void Transform(IItem item, ushort itemId, int count)
    {
        LuaScriptInterface.PushUserdata(_luaState, item);
        Lua.PushNumber(_luaState, itemId);
        Lua.PushNumber(_luaState, count);

        ItemFunctions.LuaItemTransform(_luaState);
    }

    private void Decay(IItem item, ushort decayTo)
    {
        LuaScriptInterface.PushUserdata(_luaState, item);
        Lua.PushNumber(_luaState, decayTo);

        ItemFunctions.LuaItemDecay(_luaState);
    }

    private static ItemType CreateDecayingType(ushort id, ushort decaysTo)
    {
        var itemType = new ItemType();
        itemType.SetId(id);
        itemType.SetClientId(id);
        itemType.SetName("door");
        itemType.Attributes.SetAttribute(ItemTypeAttribute.Duration, (ushort)600);
        itemType.Attributes.SetAttribute(ItemTypeAttribute.ExpireTarget, decaysTo);
        return itemType;
    }
}

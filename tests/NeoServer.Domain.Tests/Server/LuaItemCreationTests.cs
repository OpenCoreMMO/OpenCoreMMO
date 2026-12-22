using LuaNET;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Items;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Scripts.LuaJIT;
using NeoServer.Scripts.LuaJIT.Functions;

namespace NeoServer.Domain.Tests.Server;

/// <summary>
///     Calls the item functions the way a script does, with the arguments on a Lua stack. The function classes keep
///     their services in static fields, so these tests do not run alongside other blocking tests.
/// </summary>
public class LuaItemCreationTests : IDisposable
{
    private const ushort StackableItemId = 3492;

    private readonly LuaState _luaState = Lua.NewState();

    public void Dispose()
    {
        Lua.Close(_luaState);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    [InlineData(5, new[] { 5 })]
    [InlineData(250, new[] { 100, 100, 50 })]
    public void Container_add_item_adds_the_requested_count_in_stacks_of_up_to_100(int count, int[] expectedAmounts)
    {
        // Arrange
        var itemTypeStore = ItemTypeStoreTestBuilder.Build(CreateStackableType());
        _ = new ContainerFunctions(itemTypeStore, ItemFactoryTestBuilder.Build(itemTypeStore));
        var container = ItemTestDataBuilder.CreateContainer();

        LuaScriptInterface.PushUserdata<IContainer>(_luaState, container);
        Lua.PushNumber(_luaState, StackableItemId);
        Lua.PushNumber(_luaState, count);

        // Act
        ContainerFunctions.LuaContainerAddItem(_luaState);

        // Assert
        container.Items.Select(item => (int)item.Amount).Should().BeEquivalentTo(expectedAmounts);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    [InlineData(250, null, null)] // player:addItem(id, 250)
    [InlineData(250, true, null)] // player:addItem(id, 250, true)
    [InlineData(3, true, 250)] // player:addItem(id, 3, true, 250)
    public void Player_add_item_gives_the_requested_count_in_stacks_of_up_to_100(int count, bool? canDropOnMap,
        int? subType)
    {
        // Arrange
        var itemTypeStore = ItemTypeStoreTestBuilder.Build(CreateStackableType());
        _ = new PlayerFunctions(null, ItemFactoryTestBuilder.Build(itemTypeStore), itemTypeStore, null, null, null,
            null, null, null);

        var backpack = ItemTestDataBuilder.CreateBackpack();
        var player = PlayerTestDataBuilder.Build(inventoryMap: new Dictionary<Slot, (IItem Item, ushort Id)>
        {
            [Slot.Backpack] = (backpack, backpack.Metadata.ServerId)
        });

        LuaScriptInterface.PushUserdata(_luaState, player);
        Lua.PushNumber(_luaState, StackableItemId);
        Lua.PushNumber(_luaState, count);
        if (canDropOnMap is not null)
        {
            Lua.PushBoolean(_luaState, canDropOnMap.Value);
        }

        if (subType is not null)
        {
            Lua.PushNumber(_luaState, subType.Value);
        }

        // Act
        PlayerFunctions.LuaPlayerAddItem(_luaState);

        // Assert
        ReturnedItems().Select(item => (int)item.Amount).Should().Equal(100, 100, 50);
        backpack.Items.Sum(item => item.Amount).Should().Be(250);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    [InlineData(50, new[] { 50 })]
    [InlineData(250, new[] { 100, 100, 50 })]
    public void Game_create_item_returns_the_requested_count_in_stacks_of_up_to_100(int count, int[] expectedAmounts)
    {
        // Arrange
        var itemTypeStore = ItemTypeStoreTestBuilder.Build(CreateStackableType());
        _ = new GameFunctions(itemTypeStore, ItemFactoryTestBuilder.Build(itemTypeStore), null, null, null, null, null,
            null);

        Lua.PushNumber(_luaState, StackableItemId);
        Lua.PushNumber(_luaState, count);

        // Act
        GameFunctions.LuaGameCreateItem(_luaState);

        // Assert
        ReturnedItems().Select(item => (int)item.Amount).Should().Equal(expectedAmounts);
    }

    /// <summary>
    ///     A script gets one item back as userdata and several as a table.
    /// </summary>
    private List<IItem> ReturnedItems()
    {
        var items = new List<IItem>();

        if (Lua.IsUserData(_luaState, -1))
        {
            items.Add(LuaScriptInterface.GetUserdata<IItem>(_luaState, -1));
            return items;
        }

        // indexing anything but a table crashes the test host, so fail the test first
        Lua.IsTable(_luaState, -1).Should().BeTrue("the call returns an item or a table of items");

        for (var i = 1;; i++)
        {
            Lua.RawGetI(_luaState, -1, i);
            if (Lua.IsNil(_luaState, -1)) return items;

            items.Add(LuaScriptInterface.GetUserdata<IItem>(_luaState, -1));
            Lua.Pop(_luaState, 1);
        }
    }

    private static IItemType CreateStackableType()
    {
        var itemType = new ItemType();
        itemType.SetId(StackableItemId);
        itemType.SetClientId(StackableItemId);
        itemType.SetName("worm");
        itemType.SetFlag(ItemFlag.Stackable);
        itemType.SetFlag(ItemFlag.Pickupable);
        itemType.SetFlag(ItemFlag.Movable);
        return itemType;
    }
}

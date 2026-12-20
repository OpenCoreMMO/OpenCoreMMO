using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Contracts.World.Tiles;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Items;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.Tests.Server;
using NeoServer.Server.Managers;

namespace NeoServer.Domain.Tests.Items.Decay;

public class DecayInsideContainerTests
{
    // The item factory refuses to create items with a server id below 100.
    private const ushort ExpiringItemId = 101;
    private const ushort ExpireTargetId = 102;
    private const ushort BystanderItemId = 103;
    private const ushort InnerBackpackId = 104;

    #region Items that disappear

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Expired_item_is_removed_from_container_when_container_is_on_the_ground()
    {
        // Arrange
        var map = CreateMap();
        var backpack = CreateBackpackOnTheGround(map);
        var expiredItem = CreateExpiredItem();
        backpack.AddItem(expiredItem);

        var manager = CreateManager(map, expiredItem);

        // Act
        manager.DecayExpiredItems();

        // Assert
        backpack.Items.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Expired_item_is_removed_from_container_when_container_is_the_player_backpack()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var expiredItem = CreateExpiredItem();
        backpack.AddItem(expiredItem);

        var manager = CreateManager(CreateMap(), expiredItem);

        // Act
        manager.DecayExpiredItems();

        // Assert
        backpack.Items.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Expired_item_is_removed_from_inner_container_when_outer_container_is_the_player_backpack()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var bystander = ItemTestDataBuilder.CreateWeaponItem(BystanderItemId);
        var innerBackpack = ItemTestDataBuilder.CreateBackpack(InnerBackpackId);
        var expiredItem = CreateExpiredItem();

        backpack.AddItem(bystander);
        backpack.AddItem(innerBackpack);
        innerBackpack.AddItem(expiredItem);

        var manager = CreateManager(CreateMap(), expiredItem);

        // Act
        manager.DecayExpiredItems();

        // Assert
        innerBackpack.Items.Should().BeEmpty();
        backpack.Items.Should().Equal(innerBackpack, bystander);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Expired_item_that_already_left_its_container_does_not_change_what_the_player_sees_in_it()
    {
        // Arrange
        var player = CreatePlayerWithBackpack();
        var backpack = player.Inventory.BackpackSlot;
        var bystander = ItemTestDataBuilder.CreateWeaponItem(BystanderItemId);
        var expiredItem = CreateExpiredItem(ExpireTargetId);

        backpack.AddItem(bystander);
        backpack.AddItem(expiredItem);

        // The item is gone (consumed, sold...) but its decay timer is still queued, and the item still remembers the
        // container and the slot it was in, which now belongs to the bystander.
        backpack.RemoveItem(expiredItem, expiredItem.Amount);

        var updatedItems = new List<IItem>();
        player.Containers.UpdateItemAction = (_, _, _, item, _) => updatedItems.Add(item);
        player.Containers.OpenContainerAt(backpack, 0);

        var manager = CreateManager(CreateMap(), expiredItem, CreateItemTypeStoreWithExpireTarget());

        // Act
        manager.DecayExpiredItems();

        // Assert
        updatedItems.Should().BeEmpty();
        backpack.Items.Should().Equal(bystander);
        bystander.ServerId.Should().Be(BystanderItemId);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Expired_item_is_marked_as_deleted_when_it_disappears_from_a_container()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var expiredItem = CreateExpiredItem();
        backpack.AddItem(expiredItem);

        var manager = CreateManager(CreateMap(), expiredItem);

        // Act
        manager.DecayExpiredItems();

        // Assert
        expiredItem.IsDeleted.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Expired_item_raises_its_deleted_event_when_it_disappears_from_a_container()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var expiredItem = CreateExpiredItem();
        backpack.AddItem(expiredItem);

        var deletedItems = new List<IItem>();
        expiredItem.OnDeleted += deletedItems.Add;

        var manager = CreateManager(CreateMap(), expiredItem);

        // Act
        manager.DecayExpiredItems();

        // Assert
        deletedItems.Should().Equal(expiredItem);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Expired_item_raises_its_removed_event_when_it_disappears_from_a_container()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var expiredItem = CreateExpiredItem();
        backpack.AddItem(expiredItem);

        var removedItems = new List<IItem>();
        expiredItem.OnRemoved += (item, _) => removedItems.Add(item);

        var manager = CreateManager(CreateMap(), expiredItem);

        // Act
        manager.DecayExpiredItems();

        // Assert
        removedItems.Should().Equal(expiredItem);
    }

    #endregion

    #region Items that turn into another item

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Expired_item_becomes_its_expire_target_when_container_is_on_the_ground()
    {
        // Arrange
        var map = CreateMap();
        var backpack = CreateBackpackOnTheGround(map);
        var expiredItem = CreateExpiredItem(ExpireTargetId);
        backpack.AddItem(expiredItem);

        var manager = CreateManager(map, expiredItem, CreateItemTypeStoreWithExpireTarget());

        // Act
        manager.DecayExpiredItems();

        // Assert
        backpack.Items.Should().ContainSingle().Which.ServerId.Should().Be(ExpireTargetId);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Expired_item_becomes_its_expire_target_when_container_is_the_player_backpack()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var expiredItem = CreateExpiredItem(ExpireTargetId);
        backpack.AddItem(expiredItem);

        var manager = CreateManager(CreateMap(), expiredItem, CreateItemTypeStoreWithExpireTarget());

        // Act
        manager.DecayExpiredItems();

        // Assert
        backpack.Items.Should().ContainSingle().Which.ServerId.Should().Be(ExpireTargetId);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Expired_item_is_replaced_by_its_expire_target_when_the_expire_target_is_of_another_group()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var expiredItem = CreateExpiredItem(ExpireTargetId);
        backpack.AddItem(expiredItem);

        var manager = CreateManager(CreateMap(), expiredItem, CreateItemTypeStoreWithExpireTarget(ItemGroup.MeleeWeapon));

        // Act
        manager.DecayExpiredItems();

        // Assert
        var replacement = backpack.Items.Should().ContainSingle().Which;
        replacement.ServerId.Should().Be(ExpireTargetId);
        replacement.Should().NotBeSameAs(expiredItem);
    }

    #endregion

    #region Players that have the container open

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_sees_the_item_leave_the_open_backpack_when_it_disappears()
    {
        // Arrange
        var player = CreatePlayerWithBackpack();
        var backpack = player.Inventory.BackpackSlot;
        var expiredItem = CreateExpiredItem();
        backpack.AddItem(expiredItem);

        var removals = new List<(byte ContainerId, byte SlotIndex, IItem Item)>();
        player.Containers.RemoveItemAction = (_, containerId, slotIndex, item) =>
            removals.Add((containerId, slotIndex, item));
        player.Containers.OpenContainerAt(backpack, 0);

        var manager = CreateManager(CreateMap(), expiredItem);

        // Act
        manager.DecayExpiredItems();

        // Assert
        removals.Should().ContainSingle();
        removals[0].ContainerId.Should().Be(0);
        removals[0].SlotIndex.Should().Be(0);
        removals[0].Item.Should().BeSameAs(expiredItem);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_sees_the_item_change_in_the_open_backpack_when_it_becomes_its_expire_target()
    {
        // Arrange
        var player = CreatePlayerWithBackpack();
        var backpack = player.Inventory.BackpackSlot;
        var expiredItem = CreateExpiredItem(ExpireTargetId);
        backpack.AddItem(expiredItem);

        var updates = new List<(byte ContainerId, byte SlotIndex, IItem Item)>();
        player.Containers.UpdateItemAction = (_, containerId, slotIndex, item, _) =>
            updates.Add((containerId, slotIndex, item));
        player.Containers.OpenContainerAt(backpack, 0);

        var manager = CreateManager(CreateMap(), expiredItem, CreateItemTypeStoreWithExpireTarget());

        // Act
        manager.DecayExpiredItems();

        // Assert
        updates.Should().ContainSingle();
        updates[0].ContainerId.Should().Be(0);
        updates[0].SlotIndex.Should().Be(0);
        updates[0].Item.ServerId.Should().Be(ExpireTargetId);
    }

    #endregion

    #region Helpers

    /// <summary>
    ///     Creates a weapon that has already used up its whole duration, so the decay manager decays it as soon as it
    ///     is asked to, without waiting. It turns into the item with the given expire target id or, when there is
    ///     none, disappears.
    /// </summary>
    private static IItem CreateExpiredItem(ushort expireTarget = 0)
    {
        return ItemTestDataBuilder.CreateWeaponItem(ExpiringItemId, itemTypeAttributes:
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
        if (group.HasValue) ((ItemType)expireTarget.Metadata).SetGroup((byte)group.Value);

        return ItemTestDataBuilder.GetItemTypeStore(expireTarget.Metadata);
    }

    private static IMap CreateMap()
    {
        return MapTestDataBuilder.Build(100, 101, 100, 101, 7, 7);
    }

    private static IContainer CreateBackpackOnTheGround(IMap map)
    {
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var tile = (IDynamicTile)map.GetTile(new Location(100, 100, 7));
        tile.AddItem(backpack);
        return backpack;
    }

    private static IPlayer CreatePlayerWithBackpack()
    {
        return PlayerTestDataBuilder.Build(inventoryMap: InventoryTestDataBuilder.GenerateInventory());
    }

    private static DecayableItemManager CreateManager(IMap map, IItem item, IItemTypeStore itemTypeStore = null)
    {
        var manager = DecayableItemManagerTestBuilder.Build(map, itemTypeStore ?? new ItemTypeStore());
        manager.Add(item);
        return manager;
    }

    #endregion
}

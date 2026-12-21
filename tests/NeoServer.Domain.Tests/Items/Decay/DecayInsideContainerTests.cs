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

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Expired_item_keeps_its_slot_when_it_is_replaced_by_its_expire_target_of_another_group()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var firstBystander = ItemTestDataBuilder.CreateWeaponItem(BystanderItemId);
        var secondBystander = ItemTestDataBuilder.CreateWeaponItem(BystanderItemId);
        var expiredItem = CreateExpiredItem(ExpireTargetId);

        // Items are added at the front, so the backpack ends up with the first bystander, the expired item and the
        // second bystander in that order.
        backpack.AddItem(secondBystander);
        backpack.AddItem(expiredItem);
        backpack.AddItem(firstBystander);

        var manager = CreateManager(CreateMap(), expiredItem, CreateItemTypeStoreWithExpireTarget(ItemGroup.MeleeWeapon));

        // Act
        manager.DecayExpiredItems();

        // Assert
        backpack.Items.Should().HaveCount(3);
        backpack.Items[0].Should().BeSameAs(firstBystander);
        backpack.Items[1].ServerId.Should().Be(ExpireTargetId);
        backpack.Items[2].Should().BeSameAs(secondBystander);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Expired_item_is_replaced_by_its_expire_target_of_another_group_when_the_container_is_full()
    {
        // Arrange
        var map = CreateMap();
        var backpack = CreateBackpackOnTheGround(map, capacity: 2);
        var bystander = ItemTestDataBuilder.CreateWeaponItem(BystanderItemId);
        var expiredItem = CreateExpiredItem(ExpireTargetId);

        backpack.AddItem(expiredItem);
        backpack.AddItem(bystander);
        backpack.IsFull.Should().BeTrue("the expire target must not need a free slot");

        var manager = CreateManager(map, expiredItem, CreateItemTypeStoreWithExpireTarget(ItemGroup.MeleeWeapon));

        // Act
        manager.DecayExpiredItems();

        // Assert
        backpack.Items.Should().HaveCount(2);
        backpack.Items[0].Should().BeSameAs(bystander);
        backpack.Items[1].ServerId.Should().Be(ExpireTargetId);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Expire_target_of_another_group_belongs_to_the_owner_of_the_container()
    {
        // Arrange
        var player = CreatePlayerWithBackpack();
        var backpack = player.Inventory.BackpackSlot;
        var expiredItem = CreateExpiredItem(ExpireTargetId);
        backpack.AddItem(expiredItem);

        var manager = CreateManager(CreateMap(), expiredItem, CreateItemTypeStoreWithExpireTarget(ItemGroup.MeleeWeapon));

        // Act
        manager.DecayExpiredItems();

        // Assert
        var replacement = backpack.Items.Should().ContainSingle().Which;
        replacement.Owner.Should().BeSameAs(player);
        replacement.Parent.Should().BeSameAs(backpack);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Weight_of_the_container_follows_the_difference_when_the_expired_item_becomes_its_expire_target()
    {
        // Arrange
        var map = CreateMap();
        var backpack = CreateBackpackOnTheGround(map);
        var expiredItem = CreateExpiredItem(ExpireTargetId);
        backpack.AddItem(expiredItem);
        backpack.Weight.Should().Be(60, "the backpack weighs 20 and the expired item 40");

        var manager = CreateManager(map, expiredItem, CreateItemTypeStoreWithExpireTarget(weight: 10));

        // Act
        manager.DecayExpiredItems();

        // Assert
        backpack.Weight.Should().Be(30);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Weight_of_the_container_follows_the_expire_target_when_it_is_of_another_group()
    {
        // Arrange
        var map = CreateMap();
        var backpack = CreateBackpackOnTheGround(map);
        var expiredItem = CreateExpiredItem(ExpireTargetId);
        backpack.AddItem(expiredItem);
        backpack.Weight.Should().Be(60, "the backpack weighs 20 and the expired item 40");

        var manager = CreateManager(map, expiredItem,
            CreateItemTypeStoreWithExpireTarget(ItemGroup.MeleeWeapon, weight: 10));

        // Act
        manager.DecayExpiredItems();

        // Assert
        backpack.Weight.Should().Be(30);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_carries_the_difference_in_weight_when_an_item_in_the_backpack_becomes_its_expire_target()
    {
        // Arrange
        var player = CreatePlayerWithBackpack();
        var backpack = player.Inventory.BackpackSlot;
        var expiredItem = CreateExpiredItem(ExpireTargetId);
        backpack.AddItem(expiredItem);
        var weightBeforeDecay = player.Inventory.TotalWeight;

        var manager = CreateManager(CreateMap(), expiredItem, CreateItemTypeStoreWithExpireTarget(weight: 10));

        // Act
        manager.DecayExpiredItems();

        // Assert
        player.Inventory.TotalWeight.Should().Be(weightBeforeDecay - 30);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Weight_of_the_backpack_follows_the_difference_when_an_expired_bag_becomes_a_lighter_bag()
    {
        // Arrange
        var map = CreateMap();
        var backpack = CreateBackpackOnTheGround(map);
        var expiredBag = CreateExpiredBag(ExpireTargetId);
        expiredBag.AddItem(ItemTestDataBuilder.CreateWeaponItem(BystanderItemId, weight: 40));
        backpack.AddItem(expiredBag);
        backpack.Weight.Should().Be(68, "the backpack weighs 20, the bag 8 and what is in the bag 40");

        var manager = CreateManager(map, expiredBag, CreateItemTypeStoreWithBagExpireTarget(weight: 3));

        // Act
        manager.DecayExpiredItems();

        // Assert
        expiredBag.Weight.Should().Be(43);
        backpack.Weight.Should().Be(63);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_carries_the_difference_in_weight_when_a_bag_in_the_backpack_becomes_a_lighter_bag()
    {
        // Arrange
        var player = CreatePlayerWithBackpack();
        var backpack = player.Inventory.BackpackSlot;
        var expiredBag = CreateExpiredBag(ExpireTargetId);
        backpack.AddItem(expiredBag);
        var weightBeforeDecay = player.Inventory.TotalWeight;

        var manager = CreateManager(CreateMap(), expiredBag, CreateItemTypeStoreWithBagExpireTarget(weight: 3));

        // Act
        manager.DecayExpiredItems();

        // Assert
        player.Inventory.TotalWeight.Should().Be(weightBeforeDecay - 5);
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

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_sees_the_slot_update_when_the_expired_item_is_replaced_by_its_expire_target_of_another_group()
    {
        // Arrange
        var player = CreatePlayerWithBackpack();
        var backpack = player.Inventory.BackpackSlot;
        var bystander = ItemTestDataBuilder.CreateWeaponItem(BystanderItemId);
        var expiredItem = CreateExpiredItem(ExpireTargetId);

        // The bystander is added last, so it takes the first slot and the expired item the second one.
        backpack.AddItem(expiredItem);
        backpack.AddItem(bystander);

        var updates = new List<(byte SlotIndex, IItem Item)>();
        var removedSlots = new List<byte>();
        var addedItems = new List<IItem>();
        player.Containers.UpdateItemAction = (_, _, slotIndex, item, _) => updates.Add((slotIndex, item));
        player.Containers.RemoveItemAction = (_, _, slotIndex, _) => removedSlots.Add(slotIndex);
        player.Containers.AddItemAction = (_, _, item) => addedItems.Add(item);
        player.Containers.OpenContainerAt(backpack, 0);

        var manager = CreateManager(CreateMap(), expiredItem, CreateItemTypeStoreWithExpireTarget(ItemGroup.MeleeWeapon));

        // Act
        manager.DecayExpiredItems();

        // Assert
        updates.Should().ContainSingle();
        updates[0].SlotIndex.Should().Be(1);
        updates[0].Item.ServerId.Should().Be(ExpireTargetId);
        removedSlots.Should().BeEmpty();
        addedItems.Should().BeEmpty();
    }

    #endregion

    #region Containers that expire

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Window_of_the_expired_bag_closes_when_the_bag_disappears()
    {
        // Arrange
        var player = CreatePlayerWithBackpack();
        var backpack = player.Inventory.BackpackSlot;
        var expiredBag = CreateExpiredBag(expireTarget: 0);
        backpack.AddItem(expiredBag);
        player.Containers.OpenContainerAt(backpack, 0);
        player.Containers.OpenContainerAt(expiredBag, 1);

        var manager = CreateManager(CreateMap(), expiredBag);

        // Act
        manager.DecayExpiredItems();

        // Assert
        player.Containers.IsOpened(1).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Window_of_the_expired_bag_closes_when_the_bag_is_replaced_by_an_item_of_another_group()
    {
        // Arrange
        var player = CreatePlayerWithBackpack();
        var backpack = player.Inventory.BackpackSlot;
        var expiredBag = CreateExpiredBag(ExpireTargetId);
        backpack.AddItem(expiredBag);
        player.Containers.OpenContainerAt(backpack, 0);
        player.Containers.OpenContainerAt(expiredBag, 1);

        var manager = CreateManager(CreateMap(), expiredBag,
            CreateItemTypeStoreWithExpireTarget(ItemGroup.MeleeWeapon));

        // Act
        manager.DecayExpiredItems();

        // Assert
        player.Containers.IsOpened(1).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Windows_of_the_bags_inside_the_expired_bag_close_with_it()
    {
        // Arrange
        var player = CreatePlayerWithBackpack();
        var backpack = player.Inventory.BackpackSlot;
        var expiredBag = CreateExpiredBag(expireTarget: 0);
        var bagInsideExpiredBag = ItemTestDataBuilder.CreateContainer();
        expiredBag.AddItem(bagInsideExpiredBag);
        backpack.AddItem(expiredBag);
        player.Containers.OpenContainerAt(backpack, 0);
        player.Containers.OpenContainerAt(expiredBag, 1);
        player.Containers.OpenContainerAt(bagInsideExpiredBag, 2);

        var manager = CreateManager(CreateMap(), expiredBag);

        // Act
        manager.DecayExpiredItems();

        // Assert
        player.Containers.IsOpened(2).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Items_inside_the_expired_bag_are_deleted_when_the_bag_disappears()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var expiredBag = CreateExpiredBag(expireTarget: 0);
        var itemInsideBag = ItemTestDataBuilder.CreateWeaponItem(BystanderItemId);
        expiredBag.AddItem(itemInsideBag);
        backpack.AddItem(expiredBag);

        var manager = CreateManager(CreateMap(), expiredBag);

        // Act
        manager.DecayExpiredItems();

        // Assert
        itemInsideBag.IsDeleted.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Items_inside_the_expired_bag_are_deleted_when_the_bag_is_replaced_by_an_item_of_another_group()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var expiredBag = CreateExpiredBag(ExpireTargetId);
        var itemInsideBag = ItemTestDataBuilder.CreateWeaponItem(BystanderItemId);
        expiredBag.AddItem(itemInsideBag);
        backpack.AddItem(expiredBag);

        var manager = CreateManager(CreateMap(), expiredBag,
            CreateItemTypeStoreWithExpireTarget(ItemGroup.MeleeWeapon));

        // Act
        manager.DecayExpiredItems();

        // Assert
        itemInsideBag.IsDeleted.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Window_of_the_expired_bag_stays_open_when_the_bag_becomes_another_bag()
    {
        // Arrange
        var player = CreatePlayerWithBackpack();
        var backpack = player.Inventory.BackpackSlot;
        var expiredBag = CreateExpiredBag(ExpireTargetId);
        backpack.AddItem(expiredBag);
        player.Containers.OpenContainerAt(backpack, 0);
        player.Containers.OpenContainerAt(expiredBag, 1);

        var manager = CreateManager(CreateMap(), expiredBag, CreateItemTypeStoreWithBagExpireTarget(weight: 3));

        // Act
        manager.DecayExpiredItems();

        // Assert
        player.Containers.IsOpened(1).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Items_inside_the_expired_bag_are_not_deleted_when_the_bag_becomes_another_bag()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var expiredBag = CreateExpiredBag(ExpireTargetId);
        var itemInsideBag = ItemTestDataBuilder.CreateWeaponItem(BystanderItemId);
        expiredBag.AddItem(itemInsideBag);
        backpack.AddItem(expiredBag);

        var manager = CreateManager(CreateMap(), expiredBag, CreateItemTypeStoreWithBagExpireTarget(weight: 3));

        // Act
        manager.DecayExpiredItems();

        // Assert
        itemInsideBag.IsDeleted.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Window_of_an_expired_container_on_the_ground_closes_when_it_disappears()
    {
        // Arrange
        var map = CreateMap();
        var expiredContainer = ItemTestDataBuilder.CreateBackpack(ExpiringItemId, itemTypeAttributes:
        [
            (ItemTypeAttribute.Duration, 1),
            (ItemTypeAttribute.DecayElapsed, 1),
            (ItemTypeAttribute.ExpireTarget, 0)
        ]);
        ((IDynamicTile)map.GetTile(new Location(100, 100, 7))).AddItem(expiredContainer);

        var player = CreatePlayerWithBackpack();
        player.Containers.OpenContainerAt(expiredContainer, 0);
        player.Containers.IsOpened(0).Should().BeTrue("the player stands next to the container");

        var manager = CreateManager(map, expiredContainer);

        // Act
        manager.DecayExpiredItems();

        // Assert
        player.Containers.IsOpened(0).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Item_that_was_deleted_does_not_decay_when_its_timer_ran_out()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var expiredItem = CreateExpiredItem();
        backpack.AddItem(expiredItem);
        expiredItem.MarkAsDeleted();

        var manager = CreateManager(CreateMap(), expiredItem);

        // Act
        manager.DecayExpiredItems();

        // Assert
        backpack.Items.Should().Equal(expiredItem);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Item_inside_the_expired_bag_does_not_decay_after_the_bag_disappears()
    {
        // Arrange
        var backpack = CreatePlayerWithBackpack().Inventory.BackpackSlot;
        var expiredBag = CreateExpiredBag(expireTarget: 0);
        var expiredItemInsideBag = CreateExpiredItem();
        expiredBag.AddItem(expiredItemInsideBag);
        backpack.AddItem(expiredBag);

        // The bag was added first, so it is the first one to decay. Both of them have used up their duration.
        var manager = CreateManager(CreateMap(), expiredBag);
        manager.Add(expiredItemInsideBag);

        // Act
        manager.DecayExpiredItems();

        // Assert
        expiredBag.Items.Should().Equal(expiredItemInsideBag);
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

    /// <summary>
    ///     Creates a bag that weighs 8 and has already used up its whole duration, so it turns into the item with
    ///     the given expire target id as soon as the decay manager is asked to decay it.
    /// </summary>
    private static IContainer CreateExpiredBag(ushort expireTarget)
    {
        return ItemTestDataBuilder.CreateContainer(weight: 8, id: ExpiringItemId, itemTypeAttributes:
        [
            (ItemTypeAttribute.Duration, 1),
            (ItemTypeAttribute.DecayElapsed, 1),
            (ItemTypeAttribute.ExpireTarget, expireTarget)
        ]);
    }

    private static IItemTypeStore CreateItemTypeStoreWithBagExpireTarget(float weight)
    {
        var expireTarget = ItemTestDataBuilder.CreateContainer(weight: weight, id: ExpireTargetId);

        return ItemTestDataBuilder.GetItemTypeStore(expireTarget.Metadata);
    }

    private static IItemTypeStore CreateItemTypeStoreWithExpireTarget(ItemGroup? group = null, float weight = 40)
    {
        var expireTarget = ItemTestDataBuilder.CreateWeaponItem(ExpireTargetId, weight: weight);

        // The item types of the tests have no group, so a group makes the expire target a different one.
        if (group.HasValue)
        {
            ((ItemType)expireTarget.Metadata).SetGroup((byte)group.Value);
        }

        return ItemTestDataBuilder.GetItemTypeStore(expireTarget.Metadata);
    }

    private static IMap CreateMap()
    {
        return MapTestDataBuilder.Build(100, 101, 100, 101, 7, 7);
    }

    private static IContainer CreateBackpackOnTheGround(IMap map, byte capacity = 20)
    {
        var backpack = ItemTestDataBuilder.CreateBackpack(itemTypeAttributes: [(ItemTypeAttribute.Capacity, capacity)]);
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

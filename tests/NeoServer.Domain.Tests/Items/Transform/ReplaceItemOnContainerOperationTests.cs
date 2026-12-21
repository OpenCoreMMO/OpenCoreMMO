using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Items;
using NeoServer.Domain.Items.Services.ItemTransform.Operations;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.Tests.Server;

namespace NeoServer.Domain.Tests.Items.Transform;

public class ReplaceItemOnContainerOperationTests
{
    // The item factory refuses to create items with a server id below 100.
    private const ushort ItemId = 101;
    private const ushort NewItemId = 102;

    [Fact]
    [Trait("Category", "Validation")]
    public void Operation_does_not_apply_when_the_item_is_not_in_a_container()
    {
        // Arrange
        var item = ItemTestDataBuilder.CreateWeaponItem(ItemId);
        var newItemType = ItemTestDataBuilder.CreateWeaponItem(NewItemId).Metadata;
        var itemFactory = ItemFactoryTestBuilder.Build();

        // Act
        var result = ReplaceItemOnContainerOperation.Execute(null, itemFactory, item, newItemType);

        // Assert
        result.IsNotApplicable.Should().BeTrue();
        item.ServerId.Should().Be(ItemId);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Operation_finds_the_container_the_player_has_open_when_the_item_has_no_parent()
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build(inventoryMap: InventoryTestDataBuilder.GenerateInventory());
        var backpack = player.Inventory.BackpackSlot;
        var item = ItemTestDataBuilder.CreateWeaponItem(ItemId);
        var newItemType = ItemTestDataBuilder.CreateWeaponItem(NewItemId).Metadata;
        var itemFactory = ItemFactoryTestBuilder.Build();

        backpack.AddItem(item);
        item.SetParent(null);
        player.Containers.OpenContainerAt(backpack, 0);

        // Act
        var result = ReplaceItemOnContainerOperation.Execute(player, itemFactory, item, newItemType);

        // Assert
        result.Value.Should().BeSameAs(item);
        item.ServerId.Should().Be(NewItemId);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Operation_finds_the_container_through_the_owner_when_the_item_has_no_parent_and_no_player_takes_part()
    {
        // Arrange
        // A container that is not inside anything is the owner of the items in it.
        var container = ItemTestDataBuilder.CreateContainer(id: 200);
        var item = ItemTestDataBuilder.CreateWeaponItem(ItemId);
        var newItemType = ItemTestDataBuilder.CreateWeaponItem(NewItemId).Metadata;
        var itemFactory = ItemFactoryTestBuilder.Build();

        container.AddItem(item);
        item.SetParent(null);

        // Act
        var result = ReplaceItemOnContainerOperation.Execute(null, itemFactory, item, newItemType);

        // Assert
        result.Value.Should().BeSameAs(item);
        item.ServerId.Should().Be(NewItemId);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Operation_does_not_apply_when_an_item_that_cannot_be_moved_is_held_by_no_container()
    {
        // Arrange
        // An item that cannot be moved never gets an owner, so the container can only be found through its parent.
        IItem item = ItemTestDataBuilder.CreateRegularItem(ItemId);
        var newItemType = ItemTestDataBuilder.CreateWeaponItem(NewItemId).Metadata;
        var itemFactory = ItemFactoryTestBuilder.Build();

        item.SetNewLocation(Location.Container(0, 0), force: true);

        // Act
        var result = ReplaceItemOnContainerOperation.Execute(null, itemFactory, item, newItemType);

        // Assert
        result.IsNotApplicable.Should().BeTrue();
        item.ServerId.Should().Be(ItemId);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Operation_does_not_apply_when_the_owner_container_no_longer_holds_the_item()
    {
        // Arrange
        // The item still reports a container as its owner and a container location, but the container let it go.
        var formerContainer = ItemTestDataBuilder.CreateContainer(id: 200);
        var item = ItemTestDataBuilder.CreateWeaponItem(ItemId);
        var newItemType = ItemTestDataBuilder.CreateWeaponItem(NewItemId).Metadata;
        var itemFactory = ItemFactoryTestBuilder.Build();

        item.SetNewLocation(Location.Container(0, 0));
        item.SetOwner(formerContainer);

        // Act
        var result = ReplaceItemOnContainerOperation.Execute(null, itemFactory, item, newItemType);

        // Assert
        result.IsNotApplicable.Should().BeTrue();
        item.ServerId.Should().Be(ItemId);
        formerContainer.Items.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "ErrorCondition")]
    public void Operation_removes_the_item_when_the_new_item_cannot_be_created()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var item = ItemTestDataBuilder.CreateWeaponItem(ItemId);
        var deprecatedItemType = ItemTestDataBuilder.CreateWeaponItem(NewItemId).Metadata;
        var itemFactory = ItemFactoryTestBuilder.Build();

        // The item factory does not create deprecated items, and an item cannot change into one of another group.
        ((ItemType)deprecatedItemType).SetGroup((byte)ItemGroup.Deprecated);
        backpack.AddItem(item);

        // Act
        var result = ReplaceItemOnContainerOperation.Execute(null, itemFactory, item, deprecatedItemType);

        // Assert
        result.IsNotApplicable.Should().BeFalse();
        result.Value.Should().BeNull();
        backpack.Items.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "ErrorCondition")]
    public void Operation_marks_the_item_as_deleted_when_the_new_item_cannot_be_created()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var item = ItemTestDataBuilder.CreateWeaponItem(ItemId);
        var deprecatedItemType = ItemTestDataBuilder.CreateWeaponItem(NewItemId).Metadata;
        var itemFactory = ItemFactoryTestBuilder.Build();

        ((ItemType)deprecatedItemType).SetGroup((byte)ItemGroup.Deprecated);
        backpack.AddItem(item);

        // Act
        ReplaceItemOnContainerOperation.Execute(null, itemFactory, item, deprecatedItemType);

        // Assert
        item.IsDeleted.Should().BeTrue();
    }
}

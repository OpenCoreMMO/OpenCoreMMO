using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Items.Container;

public class ContainerReplaceItemTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public void Replacement_takes_the_slot_of_the_replaced_item_when_the_container_has_other_items()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var first = ItemTestDataBuilder.CreateWeaponItem(2);
        var second = ItemTestDataBuilder.CreateWeaponItem(3);
        var third = ItemTestDataBuilder.CreateWeaponItem(4);
        var replacement = ItemTestDataBuilder.CreateWeaponItem(5);

        // Items are added at the front, so the container ends up with first, second and third in that order.
        backpack.AddItem(third);
        backpack.AddItem(second);
        backpack.AddItem(first);

        // Act
        var replaced = backpack.ReplaceItem(second, replacement);

        // Assert
        replaced.Should().BeTrue();
        backpack.Items.Should().Equal(first, replacement, third);
        backpack.SlotsUsed.Should().Be(3);
        replacement.Location.ContainerSlot.Should().Be(1);
        replacement.Parent.Should().BeSameAs(backpack);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Replacement_fits_when_the_container_is_full()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack(itemTypeAttributes: [(ItemTypeAttribute.Capacity, 2)]);
        var first = ItemTestDataBuilder.CreateWeaponItem(2);
        var second = ItemTestDataBuilder.CreateWeaponItem(3);
        var replacement = ItemTestDataBuilder.CreateWeaponItem(4);

        backpack.AddItem(second);
        backpack.AddItem(first);
        backpack.IsFull.Should().BeTrue("the replacement must not need a free slot");

        // Act
        var replaced = backpack.ReplaceItem(second, replacement);

        // Assert
        replaced.Should().BeTrue();
        backpack.Items.Should().Equal(first, replacement);
        backpack.IsFull.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Replaced_item_raises_its_removed_event()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var item = ItemTestDataBuilder.CreateWeaponItem(2);
        backpack.AddItem(item);

        var removedItems = new List<IItem>();
        item.OnRemoved += (removedItem, _) => removedItems.Add(removedItem);

        // Act
        backpack.ReplaceItem(item, ItemTestDataBuilder.CreateWeaponItem(3));

        // Assert
        removedItems.Should().Equal(item);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Container_tells_a_single_update_of_the_slot_when_an_item_is_replaced()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var first = ItemTestDataBuilder.CreateWeaponItem(2);
        var second = ItemTestDataBuilder.CreateWeaponItem(3);
        var replacement = ItemTestDataBuilder.CreateWeaponItem(4);

        backpack.AddItem(second);
        backpack.AddItem(first);

        var updates = new List<(byte SlotIndex, IItem Item)>();
        var addedItems = new List<IItem>();
        var removedSlots = new List<byte>();
        backpack.OnItemUpdated += (_, slotIndex, item, _) => updates.Add((slotIndex, item));
        backpack.OnItemAdded += (item, _) => addedItems.Add(item);
        backpack.OnItemRemovedEvent += (_, slotIndex, _, _) => removedSlots.Add(slotIndex);

        // Act
        backpack.ReplaceItem(second, replacement);

        // Assert
        updates.Should().ContainSingle();
        updates[0].SlotIndex.Should().Be(1);
        updates[0].Item.Should().BeSameAs(replacement);
        addedItems.Should().BeEmpty();
        removedSlots.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Nothing_is_replaced_when_the_item_is_not_in_the_container()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var itemInContainer = ItemTestDataBuilder.CreateWeaponItem(2);
        var itemOutsideContainer = ItemTestDataBuilder.CreateWeaponItem(3);
        backpack.AddItem(itemInContainer);

        var events = new List<string>();
        backpack.OnItemUpdated += (_, _, _, _) => events.Add("updated");
        backpack.OnItemAdded += (_, _) => events.Add("added");
        backpack.OnItemRemovedEvent += (_, _, _, _) => events.Add("removed");

        // Act
        var replaced = backpack.ReplaceItem(itemOutsideContainer, ItemTestDataBuilder.CreateWeaponItem(4));

        // Assert
        replaced.Should().BeFalse();
        backpack.Items.Should().Equal(itemInContainer);
        events.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Nothing_is_replaced_when_the_replacement_is_the_item_itself()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var item = ItemTestDataBuilder.CreateWeaponItem(2);
        backpack.AddItem(item);

        var removedItems = new List<IItem>();
        item.OnRemoved += (removedItem, _) => removedItems.Add(removedItem);

        // Act
        var replaced = backpack.ReplaceItem(item, item);

        // Assert
        replaced.Should().BeFalse();
        backpack.Items.Should().Equal(item);
        removedItems.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Item_is_not_updated_when_it_is_not_in_the_container()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var itemOutsideContainer = ItemTestDataBuilder.CreateWeaponItem(2);
        var newType = ItemTestDataBuilder.CreateWeaponItem(3).Metadata;

        var updates = new List<IItem>();
        backpack.OnItemUpdated += (_, _, item, _) => updates.Add(item);

        // Act
        var updated = backpack.UpdateItem(itemOutsideContainer, newType);

        // Assert
        updated.Should().BeFalse();
        itemOutsideContainer.ServerId.Should().Be(2);
        updates.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "Validation")]
    public void Nothing_is_replaced_when_the_item_is_null()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var itemInContainer = ItemTestDataBuilder.CreateWeaponItem(2);
        backpack.AddItem(itemInContainer);

        // Act
        var replaced = backpack.ReplaceItem(null, ItemTestDataBuilder.CreateWeaponItem(3));

        // Assert
        replaced.Should().BeFalse();
        backpack.Items.Should().Equal(itemInContainer);
    }

    [Fact]
    [Trait("Category", "Validation")]
    public void Nothing_is_replaced_when_the_replacement_is_null()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var item = ItemTestDataBuilder.CreateWeaponItem(2);
        backpack.AddItem(item);

        var removedItems = new List<IItem>();
        item.OnRemoved += (removedItem, _) => removedItems.Add(removedItem);

        // Act
        var replaced = backpack.ReplaceItem(item, null);

        // Assert
        replaced.Should().BeFalse();
        backpack.Items.Should().Equal(item);
        removedItems.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Replacement_stack_leaves_the_container_when_it_is_used_up()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var item = ItemTestDataBuilder.CreateWeaponItem(2);
        var replacementStack = ItemTestDataBuilder.CreateCumulativeItem(3, amount: 1);

        backpack.AddItem(item);
        backpack.ReplaceItem(item, replacementStack);

        // Act
        replacementStack.Reduce();

        // Assert
        backpack.Items.Should().BeEmpty();
        backpack.SlotsUsed.Should().Be(0);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Replaced_stack_does_not_change_the_container_when_it_is_reduced()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var stack = ItemTestDataBuilder.CreateCumulativeItem(2, amount: 5);
        var replacement = ItemTestDataBuilder.CreateWeaponItem(3);

        backpack.AddItem(stack);
        backpack.ReplaceItem(stack, replacement);

        var updatedItems = new List<IItem>();
        backpack.OnItemUpdated += (_, _, updatedItem, _) => updatedItems.Add(updatedItem);

        // Act
        stack.Reduce(2);

        // Assert
        updatedItems.Should().BeEmpty();
        backpack.Items.Should().Equal(replacement);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Replaced_container_is_detached_from_the_container()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var bag = ItemTestDataBuilder.CreateContainer(id: 200);
        backpack.AddItem(bag);

        // Act
        backpack.ReplaceItem(bag, ItemTestDataBuilder.CreateContainer(id: 201));

        // Assert
        bag.Parent.Should().BeNull();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Replacement_container_is_attached_to_the_container()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateBackpack();
        var item = ItemTestDataBuilder.CreateWeaponItem(2);
        var replacementBag = ItemTestDataBuilder.CreateContainer(id: 200);
        backpack.AddItem(item);

        // Act
        backpack.ReplaceItem(item, replacementBag);

        // Assert
        replacementBag.Parent.Should().BeSameAs(backpack);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Replacement_takes_the_owner_of_the_container_when_it_can_be_moved()
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build(inventoryMap: InventoryTestDataBuilder.GenerateInventory());
        var backpack = player.Inventory.BackpackSlot;
        var item = ItemTestDataBuilder.CreateWeaponItem(2);
        var replacement = ItemTestDataBuilder.CreateWeaponItem(3);
        backpack.AddItem(item);

        // Act
        backpack.ReplaceItem(item, replacement);

        // Assert
        replacement.Owner.Should().BeSameAs(player);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Replacement_gets_no_owner_when_it_cannot_be_moved()
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build(inventoryMap: InventoryTestDataBuilder.GenerateInventory());
        var backpack = player.Inventory.BackpackSlot;
        var item = ItemTestDataBuilder.CreateWeaponItem(2);
        var unmovableReplacement = ItemTestDataBuilder.CreateRegularItem(3);
        backpack.AddItem(item);

        // Act
        backpack.ReplaceItem(item, unmovableReplacement);

        // Assert
        unmovableReplacement.Owner.Should().BeNull();
    }
}

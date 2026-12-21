using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Tests.Helpers;

namespace NeoServer.Domain.Tests.Items.Container;

public class ContainerDeletionTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public void Container_is_marked_as_deleted_when_it_is_deleted()
    {
        // Arrange
        var bag = ItemTestDataBuilder.CreateContainer();

        // Act
        bag.MarkAsDeleted();

        // Assert
        bag.IsDeleted.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Items_inside_a_container_are_marked_as_deleted_when_it_is_deleted()
    {
        // Arrange
        var bag = ItemTestDataBuilder.CreateContainer();
        var firstItem = ItemTestDataBuilder.CreateRegularItem(100);
        var secondItem = ItemTestDataBuilder.CreateRegularItem(101);
        bag.AddItem(firstItem);
        bag.AddItem(secondItem);

        // Act
        bag.MarkAsDeleted();

        // Assert
        firstItem.IsDeleted.Should().BeTrue();
        secondItem.IsDeleted.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Items_inside_the_containers_of_a_container_are_marked_as_deleted_when_it_is_deleted()
    {
        // Arrange
        var bag = ItemTestDataBuilder.CreateContainer();
        var innerBag = ItemTestDataBuilder.CreateContainer();
        var deepestBag = ItemTestDataBuilder.CreateContainer();
        var deepestItem = ItemTestDataBuilder.CreateRegularItem(100);
        bag.AddItem(innerBag);
        innerBag.AddItem(deepestBag);
        deepestBag.AddItem(deepestItem);

        // Act
        bag.MarkAsDeleted();

        // Assert
        innerBag.IsDeleted.Should().BeTrue();
        deepestBag.IsDeleted.Should().BeTrue();
        deepestItem.IsDeleted.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Every_item_raises_its_deleted_event_once_when_the_container_it_is_in_is_deleted()
    {
        // Arrange
        var bag = ItemTestDataBuilder.CreateContainer();
        var innerBag = ItemTestDataBuilder.CreateContainer();
        var item = ItemTestDataBuilder.CreateRegularItem(100);
        bag.AddItem(innerBag);
        innerBag.AddItem(item);

        var deletedItems = new List<IItem>();
        bag.OnDeleted += deletedItems.Add;
        innerBag.OnDeleted += deletedItems.Add;
        item.OnDeleted += deletedItems.Add;

        // Act
        bag.MarkAsDeleted();

        // Assert
        deletedItems.Should().HaveCount(3);
        deletedItems.Should().Contain(bag).And.Contain(innerBag).And.Contain(item);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Items_inside_a_container_are_not_marked_as_deleted_when_it_only_leaves_the_container_it_was_in()
    {
        // Arrange
        var backpack = ItemTestDataBuilder.CreateContainer();
        var bag = ItemTestDataBuilder.CreateContainer();
        var item = ItemTestDataBuilder.CreateRegularItem(100);
        backpack.AddItem(bag);
        bag.AddItem(item);

        // Act
        backpack.RemoveItem(bag, 1);

        // Assert
        bag.IsDeleted.Should().BeFalse();
        item.IsDeleted.Should().BeFalse();
    }
}

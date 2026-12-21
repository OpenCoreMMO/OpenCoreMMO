using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Players;

public class PlayerContainerListDeletionTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public void Window_closes_when_the_container_it_shows_is_deleted()
    {
        // Arrange
        var (player, backpack) = CreatePlayerWithBackpack();
        var bag = ItemTestDataBuilder.CreateContainer();
        backpack.AddItem(bag);
        player.Containers.OpenContainerAt(backpack, 0);
        player.Containers.OpenContainerAt(bag, 1);

        // Act
        bag.MarkAsDeleted();

        // Assert
        player.Containers.IsOpened(1).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Window_of_the_container_around_the_deleted_one_stays_open()
    {
        // Arrange
        var (player, backpack) = CreatePlayerWithBackpack();
        var bag = ItemTestDataBuilder.CreateContainer();
        backpack.AddItem(bag);
        player.Containers.OpenContainerAt(backpack, 0);
        player.Containers.OpenContainerAt(bag, 1);

        // Act
        bag.MarkAsDeleted();

        // Assert
        player.Containers.IsOpened(0).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_is_told_that_the_window_closed_when_the_container_it_shows_is_deleted()
    {
        // Arrange
        var (player, backpack) = CreatePlayerWithBackpack();
        var bag = ItemTestDataBuilder.CreateContainer();
        backpack.AddItem(bag);
        player.Containers.OpenContainerAt(backpack, 0);
        player.Containers.OpenContainerAt(bag, 1);

        var closedWindows = new List<byte>();
        player.Containers.OnClosedContainer += (_, containerId, _) => closedWindows.Add(containerId);

        // Act
        bag.MarkAsDeleted();

        // Assert
        closedWindows.Should().Equal([(byte)1]);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Windows_of_the_containers_inside_the_deleted_container_close_with_it()
    {
        // Arrange
        var (player, backpack) = CreatePlayerWithBackpack();
        var bag = ItemTestDataBuilder.CreateContainer();
        var innerBag = ItemTestDataBuilder.CreateContainer();
        backpack.AddItem(bag);
        bag.AddItem(innerBag);
        player.Containers.OpenContainerAt(backpack, 0);
        player.Containers.OpenContainerAt(bag, 1);
        player.Containers.OpenContainerAt(innerBag, 2);

        // Act
        bag.MarkAsDeleted();

        // Assert
        player.Containers.IsOpened(2).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Deleting_a_container_does_not_close_the_window_that_shows_another_container_now()
    {
        // Arrange
        var (player, backpack) = CreatePlayerWithBackpack();
        var firstBag = ItemTestDataBuilder.CreateContainer();
        var secondBag = ItemTestDataBuilder.CreateContainer();
        backpack.AddItem(firstBag);
        backpack.AddItem(secondBag);
        player.Containers.OpenContainerAt(backpack, 0);
        player.Containers.OpenContainerAt(firstBag, 1);

        // Opening the second bag in the same window takes the window over from the first one.
        player.Containers.OpenContainerAt(secondBag, 1);

        // Act
        firstBag.MarkAsDeleted();

        // Assert
        player.Containers.IsOpened(1).Should().BeTrue();
    }

    private static (IPlayer Player, IContainer Backpack) CreatePlayerWithBackpack()
    {
        var player = PlayerTestDataBuilder.Build(inventoryMap: InventoryTestDataBuilder.GenerateInventory());

        return (player, player.Inventory.BackpackSlot);
    }
}

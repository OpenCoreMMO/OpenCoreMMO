using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Items;
using NeoServer.Domain.Tests.Server;

namespace NeoServer.Domain.Tests.Items.Factories;

public class ItemFactoryStackCountTests
{
    private const ushort StackableItemId = 3492;

    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(1, 1)]
    [InlineData(50, 50)]
    [InlineData(250, 100)]
    [InlineData(0, 1)]
    public void ItemFactory_creates_a_stack_with_the_requested_count_up_to_a_full_stack(int count, byte expectedAmount)
    {
        // Arrange
        var itemFactory = ItemFactoryTestBuilder.Build(CreateStackableType());

        // Act
        var stack = (ICumulative)itemFactory.Create(StackableItemId, Location.Inventory(Slot.Backpack), count);

        // Assert
        stack.Amount.Should().Be(expectedAmount);
    }

    private static IItemType CreateStackableType()
    {
        var itemType = new ItemType();
        itemType.SetId(StackableItemId);
        itemType.SetClientId(StackableItemId);
        itemType.SetName("worm");
        itemType.SetFlag(ItemFlag.Stackable);
        return itemType;
    }
}

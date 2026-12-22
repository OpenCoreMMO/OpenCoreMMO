using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Items;
using NeoServer.Domain.Items.Factories;
using NeoServer.Domain.Items.Items.Cumulatives;
using NeoServer.Domain.Tests.Server;

namespace NeoServer.Domain.Tests.Items.Factories;

/// <summary>
///     Every item with the same id shares one item type, so what belongs to a single item must stay on that item.
/// </summary>
public class ItemFactorySharedItemTypeTests
{
    private const ushort MightRingId = 2164;
    private const ushort StealthRingId = 2165;
    private const ushort StackableItemId = 3492;

    [Fact]
    [Trait("Category", "HappyPath")]
    public void ItemFactory_creates_brand_new_stealth_ring_when_a_partly_used_one_was_loaded()
    {
        // Arrange - an unworn ring has no duration of its own, it keeps the one it got while worn
        var stealthRing = CreateRingType(StealthRingId, (ItemTypeAttribute.ShowDuration, (ushort)1));
        var itemFactory = ItemFactoryTestBuilder.Build(ItemTypeStoreTestBuilder.Build(stealthRing));

        var savedState = new Dictionary<ItemTypeAttribute, IConvertible>
        {
            { ItemTypeAttribute.DecayElapsed, 100u },
            { ItemTypeAttribute.Duration, 600u }
        };

        // Act
        var loadedRing = itemFactory.Create(StealthRingId, Location.Inventory(Slot.Ring), savedState);
        var newRing = itemFactory.Create(StealthRingId, Location.Inventory(Slot.Ring), null);

        // Assert
        loadedRing.Decay.Elapsed.Should().Be(100);
        loadedRing.Decay.Remaining.Should().Be(500);
        newRing.Decay.Elapsed.Should().Be(0);
        newRing.Decay.Duration.Should().Be(0);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void ItemFactory_creates_fully_charged_might_ring_when_a_used_one_was_loaded()
    {
        // Arrange
        var mightRing = CreateRingType(MightRingId,
            (ItemTypeAttribute.Charges, (ushort)20),
            (ItemTypeAttribute.ShowCharges, (ushort)1));
        var itemFactory = ItemFactoryTestBuilder.Build(ItemTypeStoreTestBuilder.Build(mightRing));

        var savedState = new Dictionary<ItemTypeAttribute, IConvertible>
        {
            { ItemTypeAttribute.Charges, (ushort)3 }
        };

        // Act
        var loadedRing = itemFactory.Create(MightRingId, Location.Inventory(Slot.Ring), savedState);
        var newRing = itemFactory.Create(MightRingId, Location.Inventory(Slot.Ring), null);

        // Assert
        loadedRing.Charges.Amount.Should().Be(3);
        newRing.Charges.Amount.Should().Be(20);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Item_GetSubType_returns_its_own_amount_when_item_is_stackable()
    {
        // Arrange
        var stackableType = CreateStackableType();
        var itemFactory = CreateStackFactory(stackableType);

        var smallStack = (ICumulative)itemFactory.Create(StackableItemId, Location.Inventory(Slot.Backpack), 1);
        smallStack.SetAmount(25);

        // Act - creating another stack must not change what the first one reports
        itemFactory.Create(StackableItemId, Location.Inventory(Slot.Backpack), 90);
        var subType = ((IItem)smallStack).GetSubType();

        // Assert
        subType.Should().Be(25);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void ItemFactory_keeps_the_type_count_when_creating_a_stack()
    {
        // Arrange - Lua add and create functions split a requested amount using the type's count
        var stackableType = CreateStackableType();
        var itemFactory = CreateStackFactory(stackableType);

        // Act
        itemFactory.Create(StackableItemId, Location.Inventory(Slot.Backpack), 90);

        // Assert
        stackableType.Count.Should().Be(1);
    }

    private static ItemType CreateStackableType()
    {
        var itemType = new ItemType();
        itemType.SetId(StackableItemId);
        itemType.SetClientId(StackableItemId);
        itemType.SetName("worm");
        itemType.SetFlag(ItemFlag.Stackable);
        return itemType;
    }

    private static ItemFactory CreateStackFactory(ItemType stackableType)
    {
        return new ItemFactory(null, null, null, null, null, null, new CumulativeFactory(), null,
            ItemTypeStoreTestBuilder.Build(stackableType), null);
    }

    private static ItemType CreateRingType(ushort id, params (ItemTypeAttribute, IConvertible)[] attributes)
    {
        var itemType = new ItemType();
        itemType.SetId(id);
        itemType.SetClientId(id);
        itemType.SetName("ring");
        itemType.Attributes.SetAttribute(ItemTypeAttribute.BodyPosition, "ring");

        foreach (var (attribute, value) in attributes)
        {
            itemType.Attributes.SetAttribute(attribute, value);
        }

        itemType.SetGroupIfNone();
        return itemType;
    }
}

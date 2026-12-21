using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Tests.Helpers;

namespace NeoServer.Domain.Tests.Items.Items;

public class ItemMetadataUpdateTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public void Item_raises_its_metadata_updated_event_when_it_turns_into_another_item_type()
    {
        // Arrange
        var item = ItemTestDataBuilder.CreateWeaponItem(1);
        var newType = ItemTestDataBuilder.CreateWeaponItem(2).Metadata;

        var updatedItems = new List<IItem>();
        item.OnMetadataUpdated += updatedItems.Add;

        // Act
        item.UpdateMetadata(newType);

        // Assert
        updatedItems.Should().Equal(item);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Item_already_is_the_new_item_type_when_it_raises_its_metadata_updated_event()
    {
        // Arrange
        var item = ItemTestDataBuilder.CreateWeaponItem(1);
        var newType = ItemTestDataBuilder.CreateWeaponItem(2).Metadata;

        ushort serverIdSeenByHandler = 0;
        item.OnMetadataUpdated += updatedItem => serverIdSeenByHandler = updatedItem.ServerId;

        // Act
        item.UpdateMetadata(newType);

        // Assert
        serverIdSeenByHandler.Should().Be(2);
    }
}

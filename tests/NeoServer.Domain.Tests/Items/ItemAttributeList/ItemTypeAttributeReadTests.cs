using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Items;

namespace NeoServer.Domain.Tests.Items.ItemAttributeList;

public class ItemTypeAttributeReadTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public void Item_type_reports_the_id_it_turns_into_when_destroyed()
    {
        // arrange
        var itemType = new ItemType();
        itemType.Attributes.SetAttribute(ItemTypeAttribute.DestroyTo, "2252");

        // act
        var destroyTo = itemType.DestroyTo;

        // assert
        destroyTo.Should().Be(2252);
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void Item_type_reads_a_flag_written_as_text(string value, bool expected)
    {
        // arrange
        var itemType = new ItemType();
        itemType.Attributes.SetAttribute(ItemTypeAttribute.Invisible, value);

        // act
        var flag = itemType.Attributes.GetAttribute<bool>(ItemTypeAttribute.Invisible);
        itemType.Attributes.TryGetAttribute<bool>(ItemTypeAttribute.Invisible, out var triedFlag);

        // assert
        flag.Should().Be(expected);
        triedFlag.Should().Be(expected);
    }
}

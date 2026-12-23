using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Items.Inspection;
using NeoServer.Domain.Tests.Helpers;

namespace NeoServer.Domain.Tests.Items.Inspection;

public class InspectionTextBuilderTest
{
    [Theory]
    [InlineData("You see item.")]
    [InlineData("You see item.\nIt can only be wielded properly by knights and paladins.", "knight", "paladin")]
    [InlineData("You see item.\nIt can only be wielded properly by knights.", "knight")]
    [InlineData("You see item.\nIt can only be wielded properly by knights, paladins and sorcerers.", "knight",
        "paladin", "sorcerer")]
    [InlineData("You see item.\nIt can only be wielded properly by knights, paladins, sorcerers and druids.", "knight",
        "paladin", "sorcerer", "druid")]
    public void Add_HasVocations_ReturnText(string expected, params string[] vocations)
    {
        var item = ItemTestDataBuilder.CreateDefenseEquipmentItem(1);
        item.Metadata.Attributes.SetAttribute(ItemTypeAttribute.VocationNames, vocations);

        //act
        var actual = InspectionTextBuilder.Build(item);

        //assert
        actual.Should().Be(expected);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Item_shows_a_single_space_before_its_name_when_it_has_no_article()
    {
        //arrange
        var item = ItemTestDataBuilder.CreateDefenseEquipmentItem(7457, charges: 0,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.Armor, 2),
                (ItemTypeAttribute.Speed, -12)
            ]);
        item.Metadata.SetName("fur boots");

        //act
        var actual = InspectionTextBuilder.Build(item);

        //assert
        actual.Should().Be("You see fur boots (Arm: 2, speed -12).");
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Item_shows_the_article_of_its_type()
    {
        //arrange
        var item = ItemTestDataBuilder.CreateContainer();

        //act
        var actual = InspectionTextBuilder.Build(item);

        //assert
        actual.Should().Be("You see a bag (Vol: 6).");
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Item_shows_its_own_article_instead_of_the_one_of_its_type()
    {
        //arrange
        var item = ItemTestDataBuilder.CreateContainer(itemAttributes:
        [
            (ItemAttribute.Article, "an"),
            (ItemAttribute.Name, "old bag")
        ]);

        //act
        var actual = InspectionTextBuilder.Build(item);

        //assert
        actual.Should().Be("You see an old bag (Vol: 6).");
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Item_shows_no_article_when_its_own_article_is_empty()
    {
        //arrange
        var item = ItemTestDataBuilder.CreateContainer(itemAttributes:
        [
            (ItemAttribute.Article, ""),
            (ItemAttribute.Name, "Pandora's box")
        ]);

        //act
        var actual = InspectionTextBuilder.Build(item);

        //assert
        actual.Should().Be("You see Pandora's box (Vol: 6).");
    }
}
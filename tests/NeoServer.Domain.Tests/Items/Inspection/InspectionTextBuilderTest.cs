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
    [Trait("Category", "EdgeCase")]
    public void Item_shows_a_speed_above_what_a_skill_bonus_holds()
    {
        //arrange
        var item = ItemTestDataBuilder.CreateDefenseEquipmentItem(12541, charges: 0,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.Speed, "600")
            ]);

        //act
        var actual = InspectionTextBuilder.Build(item);

        //assert
        actual.Should().Be("You see item (speed +600).");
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

    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData("cherry", "cherries", "You see 5 cherries.")]
    [InlineData("fish", "fish", "You see 5 fish.")]
    [InlineData("gold coin", null, "You see 5 gold coins.")]
    [InlineData("crab pincers", null, "You see 5 crab pincers.")]
    public void Item_shows_its_count_and_plural_name_when_stacked(string name, string plural, string expected)
    {
        //arrange
        var item = ItemTestDataBuilder.CreateCumulativeItem(1, 5, name,
            itemTypeAttributes: [(ItemTypeAttribute.PluralName, plural)]);

        //act
        var actual = InspectionTextBuilder.Build(item);

        //assert
        actual.Should().Be(expected);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Item_shows_its_own_plural_name_instead_of_the_one_of_its_type()
    {
        //arrange
        var item = ItemTestDataBuilder.CreateCumulativeItem(1, 5, "cherry",
            itemTypeAttributes: [(ItemTypeAttribute.PluralName, "cherries")],
            itemAttributes: [(ItemAttribute.PluralName, "sour cherries")]);

        //act
        var actual = InspectionTextBuilder.Build(item);

        //assert
        actual.Should().Be("You see 5 sour cherries.");
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Item_shows_the_plural_of_its_new_name_when_it_was_renamed()
    {
        //arrange
        var item = ItemTestDataBuilder.CreateCumulativeItem(1, 5, "cherry",
            itemTypeAttributes: [(ItemTypeAttribute.PluralName, "cherries")],
            itemAttributes: [(ItemAttribute.Name, "magic fruit")]);

        //act
        var actual = InspectionTextBuilder.Build(item);

        //assert
        actual.Should().Be("You see 5 magic fruits.");
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Item_shows_only_its_name_when_stacked_and_its_type_hides_the_count()
    {
        //arrange
        var item = ItemTestDataBuilder.CreateCumulativeItem(1, 5, "iron ore",
            itemTypeAttributes: [(ItemTypeAttribute.ShowCount, "0")]);

        //act
        var actual = InspectionTextBuilder.Build(item);

        //assert
        actual.Should().Be("You see iron ore.");
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(1, "1", "You see a cherry.\nIt weighs 0.20 oz.")]
    [InlineData(5, "1", "You see 5 cherries.\nThey weigh 1.00 oz.")]
    [InlineData(5, "0", "You see cherries.\nIt weighs 1.00 oz.")]
    public void Item_says_they_weigh_only_when_it_shows_how_many_there_are(byte amount, string showCount,
        string expected)
    {
        //arrange
        var item = ItemTestDataBuilder.CreateCumulativeItem(1, amount, "cherry", weight: 0.2f,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.Article, "a"),
                (ItemTypeAttribute.PluralName, "cherries"),
                (ItemTypeAttribute.ShowCount, showCount)
            ]);

        //act
        var actual = InspectionTextBuilder.Build(item, isClose: true);

        //assert
        actual.Should().Be(expected);
    }
}
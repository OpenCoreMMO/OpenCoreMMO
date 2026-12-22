using System;
using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Items;
using NeoServer.Loaders.Items.Parsers;
using Serilog.Core;
using Xunit;

namespace NeoServer.Loaders.Tests.Items;

public class ItemTypeXmlParserTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public void Parser_applies_a_definition_to_every_item_of_its_id_range()
    {
        var itemTypes = CreateItemTypes(100, 101, 102);

        Parse(itemTypes, """<item fromid="100" toid="101" article="a" name="sword" plural="swords" />""");

        itemTypes[100].Name.Should().Be("sword");
        itemTypes[101].FullName.Should().Be("a sword");
        itemTypes[101].Plural.Should().Be("swords");
        itemTypes[102].Name.Should().BeNull();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Parser_keeps_the_first_definition_when_an_item_is_defined_twice()
    {
        var itemTypes = CreateItemTypes(100);

        Parse(itemTypes, """
                         <item id="100" name="first"><attribute key="attack" value="10" /></item>
                         <item id="100" name="second"><attribute key="attack" value="20" /></item>
                         """);

        itemTypes[100].Name.Should().Be("first");
        itemTypes[100].AttackPower.Should().Be(10);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Item_that_is_worth_something_is_a_coin()
    {
        var itemTypes = CreateItemTypes(2148);
        ((ItemType)itemTypes[2148]).SetFlag(ItemFlag.Stackable);

        Parse(itemTypes,
            """<item id="2148" name="gold coin"><attribute key="worth" value="1" /></item>""");

        itemTypes[2148].Group.Should().Be(ItemGroup.Coin);
    }

    [Theory]
    [InlineData("", 8)]
    [InlineData("""<attribute key="containerSize" value="20" />""", 20)]
    [Trait("Category", "HappyPath")]
    public void Container_holds_eight_items_unless_it_has_a_size(string sizeAttribute, int expectedCapacity)
    {
        var itemTypes = CreateItemTypes(1987);
        ((ItemType)itemTypes[1987]).SetGroup((byte)ItemGroup.Container);

        Parse(itemTypes, $"""<item id="1987" name="bag">{sizeAttribute}</item>""");

        itemTypes[1987].Attributes.GetAttribute<byte>(ItemTypeAttribute.Capacity).Should().Be((byte)expectedCapacity);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Field_deals_initial_damage_and_then_repeats_each_damage_count_times()
    {
        var itemTypes = CreateItemTypes(1487);

        Parse(itemTypes, """
                         <item id="1487" name="fire">
                             <attribute key="field" value="fire">
                                 <attribute key="initdamage" value="20" />
                                 <attribute key="ticks" value="10000" />
                                 <attribute key="count" value="3" />
                                 <attribute key="damage" value="10" />
                             </attribute>
                         </item>
                         """);

        var field = itemTypes[1487].Attributes.GetInnerAttributes(ItemTypeAttribute.Field);

        itemTypes[1487].Group.Should().Be(ItemGroup.MagicField);
        field.GetAttribute<uint>(ItemTypeAttribute.Ticks).Should().Be(10000);
        field.GetAttribute<ushort>(ItemTypeAttribute.InitialDamage).Should().Be(20);
        field.GetAttributeArray<ushort>(ItemTypeAttribute.Damage).Should().Equal(10, 10, 10);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Field_with_a_start_damage_fades_until_it_adds_up_to_the_damage()
    {
        var itemTypes = CreateItemTypes(1490);

        Parse(itemTypes, """
                         <item id="1490" name="poison gas">
                             <attribute key="field" value="poison">
                                 <attribute key="ticks" value="5000" />
                                 <attribute key="start" value="5" />
                                 <attribute key="damage" value="100" />
                             </attribute>
                         </item>
                         """);

        var field = itemTypes[1490].Attributes.GetInnerAttributes(ItemTypeAttribute.Field);
        var damages = field.GetAttributeArray<ushort>(ItemTypeAttribute.Damage);

        field.GetAttribute<ushort>(ItemTypeAttribute.InitialDamage).Should().Be(0);
        damages.Should().BeInDescendingOrder().And.StartWith((ushort)5).And.EndWith((ushort)1);

        var total = 0;
        foreach (var damage in damages)
        {
            total += damage;
        }

        total.Should().BeInRange(95, 105);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Duration_range_keeps_both_the_shortest_and_the_longest_duration()
    {
        var itemTypes = CreateItemTypes(1497);

        Parse(itemTypes, """
                         <item id="1497" name="magic wall">
                             <attribute key="duration" minvalue="14" maxvalue="20" />
                         </item>
                         """);

        itemTypes[1497].Attributes.GetAttribute<uint>(ItemTypeAttribute.Duration).Should().Be(14);
        itemTypes[1497].Attributes.GetAttribute<uint>(ItemTypeAttribute.DurationMax).Should().Be(20);
    }

    private static Dictionary<ushort, IItemType> CreateItemTypes(params ushort[] ids)
    {
        var itemTypes = new Dictionary<ushort, IItemType>();

        foreach (var id in ids)
        {
            var itemType = new ItemType();
            itemType.SetId(id);
            itemTypes[id] = itemType;
        }

        return itemTypes;
    }

    private static void Parse(Dictionary<ushort, IItemType> itemTypes, string items)
    {
        var filePath = Path.Combine(Path.GetTempPath(), $"items-{Guid.NewGuid()}.xml");
        File.WriteAllText(filePath, $"<items>{items}</items>");

        try
        {
            new ItemTypeXmlParser(itemTypes, Logger.None).Parse(filePath);
        }
        finally
        {
            File.Delete(filePath);
        }
    }
}

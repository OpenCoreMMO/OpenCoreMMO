using System.Collections.Generic;
using System.Text.Json;
using FluentAssertions;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Items;
using NeoServer.Loaders.Helpers;
using NeoServer.Loaders.Items;
using NeoServer.Loaders.Items.Parsers;
using Xunit;

namespace NeoServer.Loaders.Tests.Items;

public class ItemTypeMetadataParserTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public void Item_worth_money_is_a_coin()
    {
        var itemType = Parse("""{"id":"2148","name":"gold coin","attributes":[{"key":"worth","value":"1"}]}""");

        itemType.Attributes.GetAttribute(ItemTypeAttribute.Type).Should().Be("coin");
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Duration_written_as_a_range_lasts_as_long_as_the_range_allows()
    {
        var itemType = Parse("""
                             {"id":"1497","name":"magic wall","attributes":[
                                 {"key":"duration","minvalue":"14","maxvalue":"20"}
                             ]}
                             """);

        itemType.Attributes.GetAttribute<int>(ItemTypeAttribute.Duration).Should().Be(20);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Field_initial_damage_is_read_along_with_the_field()
    {
        var itemType = Parse("""
                             {"id":"1487","name":"fire field","attributes":[
                                 {"key":"field","value":"fire","attributes":[{"key":"initdamage","value":"20"}]}
                             ]}
                             """);

        itemType.Attributes.GetInnerAttributes(ItemTypeAttribute.Field)
            .GetAttribute<ushort>(ItemTypeAttribute.InitialDamage).Should().Be(20);
    }

    private static IItemType Parse(string json)
    {
        var metadata = JsonSerializer.Deserialize<ItemTypeMetadata>(json, JsonSettings.Options);
        var itemType = new ItemType();
        itemType.SetId(metadata.Id.Value);

        var itemTypes = new Dictionary<ushort, IItemType> { [itemType.ServerId] = itemType };
        new ItemTypeMetadataParser(itemTypes).AddMetadata(metadata, itemType.ServerId);

        return itemType;
    }
}

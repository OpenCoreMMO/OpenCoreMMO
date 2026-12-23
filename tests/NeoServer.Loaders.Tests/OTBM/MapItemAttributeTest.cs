using System;
using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Items;
using NeoServer.Domain.Items.Factories;
using NeoServer.Domain.Items.Factories.AttributeFactory;
using NeoServer.Domain.World.Factories;
using NeoServer.Loaders.OTB.Enums;
using NeoServer.Loaders.OTB.Parsers;
using NeoServer.Loaders.OTBM.Enums;
using NeoServer.Loaders.OTBM.Loaders;
using NeoServer.Loaders.World;
using NeoServer.Server.Configurations;
using Serilog;
using Xunit;

namespace NeoServer.Loaders.Tests.OTBM;

public class MapItemAttributeTest
{
    private const ushort SwordId = 2376;

    [Theory]
    [InlineData(5)]
    [InlineData(-2)]
    [Trait("Category", "Integration")]
    public void Map_item_keeps_its_extra_defense_and_the_armor_stored_after_it(int extraDefense)
    {
        var sword = LoadSwordFromMap(attributes =>
        {
            attributes.Write((byte)ItemNodeAttribute.ExtraDefense);
            attributes.Write(extraDefense);
            attributes.Write((byte)ItemNodeAttribute.Armor);
            attributes.Write(7);
        });

        sword.ExtraDefense.Should().Be((short)extraDefense);
        sword.Armor.Should().Be(7);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Map_item_keeps_its_hit_chance_its_shoot_range_and_the_attribute_stored_after_them()
    {
        var sword = LoadSwordFromMap(attributes =>
        {
            attributes.Write((byte)ItemNodeAttribute.HitChance);
            attributes.Write((sbyte)-10);
            attributes.Write((byte)ItemNodeAttribute.ShootRange);
            attributes.Write((byte)6);
            attributes.Write((byte)ItemNodeAttribute.DecayTo);
            attributes.Write(2377);
        });

        sword.ExtraHitChance.Should().Be(-10);
        sword.Range.Should().Be(6);
        sword.Attributes.GetAttribute<int>(ItemAttribute.DecayTo).Should().Be(2377);
    }

    private static IItem LoadSwordFromMap(Action<BinaryWriter> writeAttributes)
    {
        var swordType = new ItemType();
        swordType.SetId(SwordId);
        swordType.SetClientId(SwordId);
        swordType.SetName("sword");
        swordType.SetGroup((byte)ItemGroup.MeleeWeapon);
        swordType.SetFlag(ItemFlag.Movable);

        var itemTypeStore = new ItemTypeStore();
        itemTypeStore.AddOrUpdate(SwordId, swordType);

        var itemFactory = new ItemFactory(null, null, new WeaponFactory(new ChargeCounterFactory(), itemTypeStore),
            null, null, null, null, null, itemTypeStore, null);
        var logger = new LoggerConfiguration().CreateLogger();
        var configuration = new ServerConfiguration(860, 860, "map.otbm", "items.otb", "data", "OpenCore",
            "127.0.0.1", "extensions", 7171, 7172, false, false, null);
        var world = new NeoServer.Domain.World.World();
        var loader = new WorldLoader(world, logger, itemFactory, configuration, new TileFactory(logger),
            itemTypeStore);

        var rootNode = OtbBinaryTreeBuilder.Deserialize(BuildMapWithOneItem(writeAttributes));
        loader.Load(new OTBMNodeParser().Parse(rootNode));

        var location = new Location(100, 100, 7);
        world.TryGetTile(ref location, out var tile).Should().BeTrue();

        return tile.AllItems.Should().ContainSingle().Subject;
    }

    private static byte[] BuildMapWithOneItem(Action<BinaryWriter> writeAttributes)
    {
        using var itemData = new MemoryStream();
        using var writer = new BinaryWriter(itemData);
        writer.Write(SwordId);
        writeAttributes(writer);

        // File identifier, skipped by the tree builder
        var map = new List<byte> { 0, 0, 0, 0 };

        // Header: version, width, height, major items version, padding and minor items version
        StartNode(map, NodeType.RootVersion1, new byte[16]);
        StartNode(map, NodeType.MapData, []);
        StartNode(map, NodeType.TileArea, [100, 0, 100, 0, 7]); // x = 100, y = 100, z = 7
        StartNode(map, NodeType.NormalTile, [0, 0]); // offset from the tile area
        StartNode(map, NodeType.Item, itemData.ToArray());

        // Ends the five nodes started above
        for (var i = 0; i < 5; i++)
        {
            map.Add((byte)OtbMarkupByte.End);
        }

        return map.ToArray();
    }

    private static void StartNode(List<byte> map, NodeType type, byte[] data)
    {
        map.Add((byte)OtbMarkupByte.Start);
        map.Add((byte)type);

        foreach (var value in data)
        {
            // Data bytes that look like markup are escaped
            if (value >= (byte)OtbMarkupByte.Escape)
            {
                map.Add((byte)OtbMarkupByte.Escape);
            }

            map.Add(value);
        }
    }
}

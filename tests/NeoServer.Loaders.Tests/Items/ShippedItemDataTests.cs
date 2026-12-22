using System;
using System.IO;
using FluentAssertions;
using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Common.Item;
using NeoServer.Loaders.Items;
using NeoServer.Server.Configurations;
using Serilog.Core;
using Xunit;

namespace NeoServer.Loaders.Tests.Items;

/// <summary>
///     Loads the item files in the data folder
/// </summary>
public class ShippedItemDataTests
{
    [Fact]
    [Trait("Category", "Integration")]
    public void Shipped_items_have_their_names_coins_containers_and_fields()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var serverConfiguration = new ServerConfiguration(860, 860, null, "items.otb", dataPath, null, null, null, 0, 0,
            false, false, null);
        var itemTypeStore = new ItemTypeStore();
        var coinTypeStore = new CoinTypeStore();

        new ItemTypeLoader(Logger.None, serverConfiguration, itemTypeStore, new ItemClientServerIdMapStore(),
            coinTypeStore).Load();

        itemTypeStore.Get(2148).Name.Should().Be("gold coin");
        coinTypeStore.Map.Keys.Should().BeEquivalentTo(new ushort[] { 2148, 2152, 2160 });
        coinTypeStore.Get(2160).Group.Should().Be(ItemGroup.Coin);
        coinTypeStore.Get(2160).Attributes.GetAttribute<uint>(ItemTypeAttribute.Worth).Should().Be(10000);

        itemTypeStore.Get(1988).Group.Should().Be(ItemGroup.Container);
        itemTypeStore.Get(1988).Attributes.GetAttribute<byte>(ItemTypeAttribute.Capacity).Should().Be(20);

        itemTypeStore.Get(2589).Attributes.GetAttribute(ItemTypeAttribute.Type).Should().Be("depot");
        itemTypeStore.Get(1487).Group.Should().Be(ItemGroup.MagicField);
    }
}

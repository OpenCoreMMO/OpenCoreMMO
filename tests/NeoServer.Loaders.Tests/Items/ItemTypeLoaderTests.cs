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

public class ItemTypeLoaderTests
{
    private const ushort LeverId = 1945;

    [Fact]
    [Trait("Category", "Integration")]
    public void Values_added_to_the_item_types_that_were_read_count_towards_their_group()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var serverConfiguration = new ServerConfiguration(860, 860, null, "items.otb", dataPath, null, null, null, 0, 0,
            false, false, null);

        var itemTypeStore = new ItemTypeStore();
        var loader = new ItemTypeLoader(Logger.None, serverConfiguration, itemTypeStore,
            new ItemClientServerIdMapStore(), new CoinTypeStore());

        loader.OnItemTypesRead += itemTypes =>
            itemTypes[LeverId].Attributes.SetAttribute(ItemTypeAttribute.Type, "teleport");

        loader.Load();

        itemTypeStore.Get(LeverId).Group.Should().Be(ItemGroup.Teleport);
    }
}

using System.Collections.Generic;
using FluentAssertions;
using NeoServer.Data.Entities;
using NeoServer.Data.Parsers;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Items;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Server;
using Xunit;

namespace NeoServer.Server.Tests.Data;

public class ItemEntityParserTest
{
    [Fact]
    [Trait("Category", "Integration")]
    public void Unworn_ring_keeps_its_decay_progress_when_saved_and_loaded_again()
    {
        // Arrange - the unworn ring type has no duration, only the saved item does
        const ushort stealthRingId = 2165;

        var stealthRing = new ItemType();
        stealthRing.SetId(stealthRingId);
        stealthRing.SetClientId(stealthRingId);
        stealthRing.SetName("stealth ring");
        stealthRing.Attributes.SetAttribute(ItemTypeAttribute.BodyPosition, "ring");
        stealthRing.Attributes.SetAttribute(ItemTypeAttribute.ShowDuration, (ushort)1);
        stealthRing.SetGroupIfNone();

        var itemFactory = ItemFactoryTestBuilder.Build(ItemTypeStoreTestBuilder.Build(stealthRing));

        var savedRing = new PlayerItemEntity
        {
            ServerId = stealthRingId, Amount = 1, DecayDuration = 600, DecayElapsed = 100
        };

        // Act
        var firstLogin = Load(savedRing, itemFactory);
        var savedAgain = ItemEntityParser.ToPlayerItemEntity<PlayerItemEntity>(firstLogin);
        var secondLogin = Load(savedAgain, itemFactory);

        // Assert
        secondLogin.Decay.Elapsed.Should().Be(100);
        secondLogin.Decay.Remaining.Should().Be(500);
    }

    private static IItem Load(PlayerItemEntity savedItem, IItemFactory itemFactory)
    {
        var backpack = (IContainer)ItemTestDataBuilder.CreateContainer();

        ItemEntityParser.BuildContainer(backpack, new List<PlayerItemEntity> { savedItem },
            Location.Inventory(Slot.Backpack), itemFactory);

        return backpack.Items[0];
    }
}

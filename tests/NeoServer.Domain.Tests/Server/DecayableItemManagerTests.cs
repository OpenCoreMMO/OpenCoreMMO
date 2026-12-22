using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Items.Items.Attributes;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Server.Managers;

namespace NeoServer.Domain.Tests.Server;

public class DecayableItemManagerTests : IDisposable
{
    private const ushort SoftBootsId = 1;
    private const ushort ActiveSoftBootsId = 2;
    private const ushort WornSoftBootsId = 3;
    private const ushort StealthRingId = 4;
    private const ushort ActiveStealthRingId = 5;
    private const ushort PowerRingId = 6;
    private const ushort TimedAmuletId = 7;
    private const ushort TimedRingId = 8;

    private DecayableItemManager _decayableItemManager;

    public void Dispose()
    {
        if (_decayableItemManager is null) return;

        DecayTracker.OnStarted -= _decayableItemManager.Add;
    }

    [Fact]
    [ThreadBlocking]
    [Trait("Category", "Integration")]
    public async Task Player_keeps_worn_soft_boots_when_boots_that_were_put_on_again_expire()
    {
        // Arrange
        var itemTypeStore = ItemTestDataBuilder.GetItemTypeStore();
        var activeSoftBoots = CreateEquipment(ActiveSoftBootsId, "feet", itemTypeStore,
            (ItemTypeAttribute.Duration, 1),
            (ItemTypeAttribute.ExpireTarget, WornSoftBootsId),
            (ItemTypeAttribute.TransformDequipTo, SoftBootsId));
        var wornSoftBoots = CreateEquipment(WornSoftBootsId, "feet", itemTypeStore);
        var softBoots = CreateEquipment(SoftBootsId, "feet", itemTypeStore,
            (ItemTypeAttribute.TransformEquipTo, ActiveSoftBootsId),
            (ItemTypeAttribute.StopDecaying, 1),
            (ItemTypeAttribute.ShowDuration, 1));
        ItemTestDataBuilder.AddItemTypeStore(itemTypeStore, activeSoftBoots.Metadata, wornSoftBoots.Metadata,
            softBoots.Metadata);

        var player = PlayerTestDataBuilder.Build();
        var decayableItemManager = StartDecayableItemManager(itemTypeStore);

        player.Inventory.AddItem(softBoots, Slot.Feet);
        player.Inventory.RemoveItem(Slot.Feet, 1);
        player.Inventory.AddItem(softBoots, Slot.Feet);

        // Act
        await Task.Delay(1100);
        decayableItemManager.DecayExpiredItems();

        // Assert
        player.Inventory[Slot.Feet].Should().NotBeNull();
        player.Inventory[Slot.Feet].Metadata.ServerId.Should().Be(WornSoftBootsId);
    }

    [Fact]
    [ThreadBlocking]
    [Trait("Category", "Integration")]
    public async Task Player_keeps_new_ring_when_another_players_ring_expires_after_both_were_put_on_again()
    {
        // Arrange
        var itemTypeStore = ItemTestDataBuilder.GetItemTypeStore();
        var firstRing = CreateStealthRing(itemTypeStore);
        var secondRing = CreateStealthRing(itemTypeStore);
        var powerRing = CreateEquipment(PowerRingId, "ring", itemTypeStore);

        var firstPlayer = PlayerTestDataBuilder.Build(1);
        var secondPlayer = PlayerTestDataBuilder.Build(2);
        var decayableItemManager = StartDecayableItemManager(itemTypeStore);

        firstPlayer.Inventory.AddItem(firstRing, Slot.Ring);
        secondPlayer.Inventory.AddItem(secondRing, Slot.Ring);
        firstPlayer.Inventory.RemoveItem(Slot.Ring, 1);
        firstPlayer.Inventory.AddItem(firstRing, Slot.Ring);

        // the second ring stays off for a while, so it expires after the first one
        secondPlayer.Inventory.RemoveItem(Slot.Ring, 1);
        await Task.Delay(1500);
        secondPlayer.Inventory.AddItem(secondRing, Slot.Ring);

        decayableItemManager.DecayExpiredItems();
        firstPlayer.Inventory[Slot.Ring].Should().BeNull();
        firstPlayer.Inventory.AddItem(powerRing, Slot.Ring);

        // Act
        await Task.Delay(1500);
        decayableItemManager.DecayExpiredItems();

        // Assert
        secondPlayer.Inventory[Slot.Ring].Should().BeNull();
        firstPlayer.Inventory[Slot.Ring].Should().BeSameAs(powerRing);
    }

    [Fact]
    [ThreadBlocking]
    [Trait("Category", "Integration")]
    public async Task Item_decays_on_time_when_an_earlier_item_was_put_on_again()
    {
        // Arrange
        var itemTypeStore = ItemTestDataBuilder.GetItemTypeStore();
        var stealthRing = CreateStealthRing(itemTypeStore);
        var timedAmulet = CreateEquipment(TimedAmuletId, "necklace", itemTypeStore,
            (ItemTypeAttribute.Duration, 2));

        var player = PlayerTestDataBuilder.Build();
        var decayableItemManager = StartDecayableItemManager(itemTypeStore);

        player.Inventory.AddItem(stealthRing, Slot.Ring);
        player.Inventory.RemoveItem(Slot.Ring, 1);
        player.Inventory.AddItem(timedAmulet, Slot.Necklace);

        await Task.Delay(1500);
        player.Inventory.AddItem(stealthRing, Slot.Ring);

        // Act
        decayableItemManager.DecayExpiredItems();

        // Assert
        player.Inventory[Slot.Necklace].Should().BeNull();
        player.Inventory[Slot.Ring].Should().BeSameAs(stealthRing);
    }

    [Fact]
    [ThreadBlocking]
    [Trait("Category", "EdgeCase")]
    public async Task Player_keeps_new_ring_when_a_removed_ring_expires()
    {
        // Arrange
        var itemTypeStore = ItemTestDataBuilder.GetItemTypeStore();
        var timedRing = CreateEquipment(TimedRingId, "ring", itemTypeStore, (ItemTypeAttribute.Duration, 1));
        var powerRing = CreateEquipment(PowerRingId, "ring", itemTypeStore);

        var player = PlayerTestDataBuilder.Build();
        var decayableItemManager = StartDecayableItemManager(itemTypeStore);

        // a ring with no "off" form keeps decaying after it leaves the slot
        player.Inventory.AddItem(timedRing, Slot.Ring);
        player.Inventory.RemoveItem(Slot.Ring, 1);
        player.Inventory.AddItem(powerRing, Slot.Ring);

        // Act
        await Task.Delay(1100);
        decayableItemManager.DecayExpiredItems();

        // Assert
        player.Inventory[Slot.Ring].Should().BeSameAs(powerRing);
    }

    private DecayableItemManager StartDecayableItemManager(IItemTypeStore itemTypeStore)
    {
        _decayableItemManager = DecayableItemManagerTestBuilder.Build(null, itemTypeStore);
        DecayTracker.OnStarted += _decayableItemManager.Add;

        return _decayableItemManager;
    }

    private static IEquipment CreateStealthRing(IItemTypeStore itemTypeStore)
    {
        var activeStealthRing = CreateEquipment(ActiveStealthRingId, "ring", itemTypeStore,
            (ItemTypeAttribute.Duration, 2),
            (ItemTypeAttribute.TransformDequipTo, StealthRingId));
        var stealthRing = CreateEquipment(StealthRingId, "ring", itemTypeStore,
            (ItemTypeAttribute.TransformEquipTo, ActiveStealthRingId),
            (ItemTypeAttribute.StopDecaying, 1),
            (ItemTypeAttribute.ShowDuration, 1));
        ItemTestDataBuilder.AddItemTypeStore(itemTypeStore, activeStealthRing.Metadata, stealthRing.Metadata);

        return stealthRing;
    }

    private static IEquipment CreateEquipment(ushort id, string slot, IItemTypeStore itemTypeStore,
        params (ItemTypeAttribute, IConvertible)[] attributes)
    {
        return ItemTestDataBuilder.CreateDefenseEquipmentItem(id, slot, 0, attributes, null, itemTypeStore.Get);
    }
}

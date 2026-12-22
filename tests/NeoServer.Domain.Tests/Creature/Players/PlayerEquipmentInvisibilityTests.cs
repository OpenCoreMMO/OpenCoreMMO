using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Conditions.Implementations;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Players;

public class PlayerEquipmentInvisibilityTests
{
    private const ushort OutfitLookType = 128;
    private const ushort DisguiseLookType = 75;

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_becomes_invisible_when_equipping_a_stealth_ring()
    {
        // arrange
        var player = CreatePlayer();

        // act
        player.Inventory.AddItem(CreateStealthRing(), Slot.Ring);

        // assert
        player.IsInvisible.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_becomes_visible_again_when_removing_a_stealth_ring()
    {
        // arrange
        var player = CreatePlayer();
        player.Inventory.AddItem(CreateStealthRing(), Slot.Ring);

        // act
        player.Inventory.RemoveItem(Slot.Ring, 1);

        // assert
        player.IsInvisible.Should().BeFalse();
        player.Outfit.LookType.Should().Be(OutfitLookType);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_stays_invisible_when_the_spell_ends_while_wearing_a_stealth_ring()
    {
        // arrange
        var player = CreatePlayer();
        var spell = new ConditionInvisible(10_000);
        player.AddCondition(spell);
        player.Inventory.AddItem(CreateStealthRing(), Slot.Ring);

        // act
        player.RemoveCondition(spell);

        // assert
        player.IsInvisible.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_stays_invisible_when_removing_a_stealth_ring_while_the_spell_is_active()
    {
        // arrange
        var player = CreatePlayer();
        player.Inventory.AddItem(CreateStealthRing(), Slot.Ring);
        player.AddCondition(new ConditionInvisible(10_000));

        // act
        player.Inventory.RemoveItem(Slot.Ring, 1);

        // assert
        player.IsInvisible.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_gets_the_outfit_back_after_both_the_ring_and_the_spell_are_gone()
    {
        // arrange
        var player = CreatePlayer();
        var spell = new ConditionInvisible(10_000);
        player.Inventory.AddItem(CreateStealthRing(), Slot.Ring);
        player.AddCondition(spell);

        // act
        player.Inventory.RemoveItem(Slot.Ring, 1);
        player.RemoveCondition(spell);

        // assert
        player.IsInvisible.Should().BeFalse();
        player.Outfit.LookType.Should().Be(OutfitLookType);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_keeps_the_outfit_when_turned_visible_without_being_invisible()
    {
        // arrange
        var player = CreatePlayer();

        // act
        player.TurnVisible();

        // assert
        player.Outfit.LookType.Should().Be(OutfitLookType);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_keeps_the_outfit_when_a_disguise_ends_while_wearing_a_stealth_ring()
    {
        // arrange
        var player = CreatePlayer();
        var disguise = new OutfitCondition(10_000, DisguiseLookType, 0, 0, 0, 0, 0);
        player.AddCondition(disguise);
        player.Inventory.AddItem(CreateStealthRing(), Slot.Ring);

        // act
        player.RemoveCondition(disguise);
        player.Inventory.RemoveItem(Slot.Ring, 1);

        // assert
        player.Outfit.LookType.Should().Be(OutfitLookType);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_keeps_the_outfit_when_a_disguise_starts_and_ends_while_wearing_a_stealth_ring()
    {
        // arrange
        var player = CreatePlayer();
        player.Inventory.AddItem(CreateStealthRing(), Slot.Ring);
        var disguise = new OutfitCondition(10_000, DisguiseLookType, 0, 0, 0, 0, 0);
        player.AddCondition(disguise);

        // act
        player.RemoveCondition(disguise);
        player.Inventory.RemoveItem(Slot.Ring, 1);

        // assert
        player.Outfit.LookType.Should().Be(OutfitLookType);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_shows_the_disguise_when_removing_a_stealth_ring_before_the_disguise_ends()
    {
        // arrange
        var player = CreatePlayer();
        player.Inventory.AddItem(CreateStealthRing(), Slot.Ring);
        player.AddCondition(new OutfitCondition(10_000, DisguiseLookType, 0, 0, 0, 0, 0));
        var lookTypeWhileHidden = player.Outfit.LookType;

        // act
        player.Inventory.RemoveItem(Slot.Ring, 1);

        // assert
        lookTypeWhileHidden.Should().Be(0);
        player.Outfit.LookType.Should().Be(DisguiseLookType);
    }

    private static IPlayer CreatePlayer()
    {
        var player = PlayerTestDataBuilder.Build();
        player.Outfit.Change(OutfitLookType, 0, 0, 0, 0, 0);
        return player;
    }

    /// <summary>
    ///     Item data writes flags as "1", and the ring turns into its worn form when equipped.
    /// </summary>
    private static IItem CreateStealthRing()
    {
        var worn = ItemTestDataBuilder.CreateDefenseEquipmentItem(2202, "ring", charges: 0,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.Invisible, "1"),
                (ItemTypeAttribute.TransformDequipTo, 2165)
            ]).Metadata;

        IItemType unworn = null;
        var ring = ItemTestDataBuilder.CreateDefenseEquipmentItem(2165, "ring", charges: 0,
            itemTypeAttributes: [(ItemTypeAttribute.TransformEquipTo, 2202)],
            itemTypeFinder: id => id == 2202 ? worn : unworn);
        unworn = ring.Metadata;

        return ring;
    }
}

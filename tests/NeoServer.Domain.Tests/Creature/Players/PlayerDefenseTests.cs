using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Players;

/// <summary>
///     The built player has shielding 10 and fights in attack mode, so each point of defense stops half a point of
///     damage.
/// </summary>
public class PlayerDefenseTests
{
    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(0, 80)]
    [InlineData(10, 75)]
    [InlineData(-10, 85)]
    public void Player_blocks_with_a_weapon_alone_counting_its_extra_defense(int extraDefense, int expectedDamage)
    {
        // Arrange
        var player = CreatePlayer((Slot.Left, CreateWeapon(40, extraDefense)));
        var attack = new CombatDamage(100, DamageType.Melee);

        // Act
        var result = player.ReduceDamage(attack);

        // Assert
        result.Damage.Should().Be((ushort)expectedDamage);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_does_not_block_when_the_weapon_held_alone_has_no_defense()
    {
        // Arrange
        var player = CreatePlayer((Slot.Left, CreateWeapon(0, 0)), (Slot.Body, CreateArmor(20)));

        // Act
        var canBlock = ((Domain.Creatures.Player.Player)player).CanBlock(DamageType.Melee);

        // Assert
        canBlock.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_takes_no_extra_damage_when_armor_outweighs_the_defense()
    {
        // Arrange
        var player = CreatePlayer((Slot.Left, CreateWeapon(2, 0)), (Slot.Body, CreateArmor(20)));

        // Act
        var damage = player.DefendUsingShield(100);

        // Assert
        damage.Should().Be(100);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_trains_shielding_when_a_shield_blocks_the_whole_attack()
    {
        // Arrange
        var player = CreatePlayer((Slot.Right, CreateShield(40)));
        var countBefore = player.Skills[SkillType.Shielding].Count;

        // Act
        player.ReduceDamage(new CombatDamage(10, DamageType.Melee));

        // Assert
        player.Skills[SkillType.Shielding].Count.Should().BeGreaterThan(countBefore);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_does_not_train_shielding_when_a_weapon_alone_blocks_the_whole_attack()
    {
        // Arrange
        var player = CreatePlayer((Slot.Left, CreateWeapon(40, 0)));
        var countBefore = player.Skills[SkillType.Shielding].Count;

        // Act
        var result = player.ReduceDamage(new CombatDamage(10, DamageType.Melee));

        // Assert
        result.Damage.Should().Be(0);
        player.Skills[SkillType.Shielding].Count.Should().Be(countBefore);
    }

    private static IPlayer CreatePlayer(params (Slot Slot, IItem Item)[] equipment)
    {
        var inventory = new Dictionary<Slot, (IItem Item, ushort Id)>();

        foreach (var (slot, item) in equipment)
        {
            inventory[slot] = (item, item.Metadata.ServerId);
        }

        return PlayerTestDataBuilder.Build(capacity: 1000, inventoryMap: inventory);
    }

    private static IItem CreateWeapon(int defense, int extraDefense)
    {
        return ItemTestDataBuilder.CreateWeaponItem(1,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.Defense, defense),
                (ItemTypeAttribute.ExtraDefense, extraDefense)
            ]);
    }

    private static IItem CreateShield(int defense)
    {
        return ItemTestDataBuilder.CreateDefenseEquipmentItem(2,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.BodyPosition, "shield"),
                (ItemTypeAttribute.Defense, defense)
            ]);
    }

    private static IItem CreateArmor(int armor)
    {
        return ItemTestDataBuilder.CreateBodyEquipmentItem(3, "body",
            itemTypeAttributes:
            [
                (ItemTypeAttribute.Armor, armor)
            ]);
    }
}

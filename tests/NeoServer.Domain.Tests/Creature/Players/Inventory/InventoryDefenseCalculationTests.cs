using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Players.Inventory;

public class InventoryDefenseCalculationTests
{
    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(0, 40)]
    [InlineData(1, 41)]
    [InlineData(-3, 37)]
    public void Inventory_total_defense_is_the_shield_defense_plus_the_weapon_extra_defense(int extraDefense,
        int expectedDefense)
    {
        //arrange
        var inventory = InventoryTestDataBuilder.Build();

        //act
        inventory.AddItem(CreateWeapon(21, extraDefense));
        inventory.AddItem(CreateShield(40), (byte)Slot.Right);

        //assert
        inventory.TotalDefense.Should().Be((ushort)expectedDefense);
    }

    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(0, 21)]
    [InlineData(1, 22)]
    [InlineData(-3, 18)]
    public void Inventory_total_defense_is_the_weapon_defense_and_extra_defense_when_no_shield_is_held(
        int extraDefense, int expectedDefense)
    {
        //arrange
        var inventory = InventoryTestDataBuilder.Build();

        //act
        inventory.AddItem(CreateWeapon(21, extraDefense));

        //assert
        inventory.TotalDefense.Should().Be((ushort)expectedDefense);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Inventory_total_defense_is_the_shield_defense_when_no_weapon_is_held()
    {
        //arrange
        var inventory = InventoryTestDataBuilder.Build();

        //act
        inventory.AddItem(CreateShield(40), (byte)Slot.Right);

        //assert
        inventory.TotalDefense.Should().Be(40);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Inventory_total_defense_is_zero_when_negative_extra_defense_outweighs_the_weapon_defense()
    {
        //arrange
        var inventory = InventoryTestDataBuilder.Build();

        //act
        inventory.AddItem(CreateWeapon(2, -3));

        //assert
        inventory.TotalDefense.Should().Be(0);
    }

    [Fact]
    public void Inventory_total_armor_is_the_sum_of_armor_value_equipment()
    {
        //arrange
        var inventory = InventoryTestDataBuilder.Build();
        var legs = ItemTestDataBuilder.CreateDefenseEquipmentItem(1,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.BodyPosition, "legs"),
                (ItemTypeAttribute.Armor, 10)
            ]);

        var helmet = ItemTestDataBuilder.CreateDefenseEquipmentItem(1,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.BodyPosition, "head"),
                (ItemTypeAttribute.Armor, 40)
            ]);

        inventory.AddItem(legs);
        inventory.AddItem(helmet);

        //assert
        inventory.TotalArmor.Should().Be(50);
    }

    [Fact]
    public void Inventory_total_defense_reads_the_item_attributes_over_the_item_type()
    {
        //arrange
        var inventory = InventoryTestDataBuilder.Build();
        var weapon = ItemTestDataBuilder.CreateWeaponItem(1,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.ExtraDefense, 1)
            ],
            itemAttributes:
            [
                (ItemAttribute.ExtraDefense, 5)
            ]);

        var shield = ItemTestDataBuilder.CreateDefenseEquipmentItem(1,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.BodyPosition, "shield"),
                (ItemTypeAttribute.Defense, 40)
            ],
            itemAttributes:
            [
                (ItemAttribute.Defense, 80)
            ]);

        inventory.AddItem(weapon);
        inventory.AddItem(shield, (byte)Slot.Right);

        //assert
        inventory.TotalDefense.Should().Be(85);
    }

    [Fact]
    public void Inventory_total_armor_is_the_sum_of_armor_value_equipment_with_item_attribute()
    {
        //arrange
        var inventory = InventoryTestDataBuilder.Build();
        var legs = ItemTestDataBuilder.CreateDefenseEquipmentItem(1,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.BodyPosition, "legs"),
                (ItemTypeAttribute.Armor, 10)
            ],
            itemAttributes:
            [
                (ItemAttribute.Armor, 20)
            ]);

        var helmet = ItemTestDataBuilder.CreateDefenseEquipmentItem(1,
            itemTypeAttributes:
            [
                (ItemTypeAttribute.BodyPosition, "head"),
                (ItemTypeAttribute.Armor, 40)
            ],
            itemAttributes:
            [
                (ItemAttribute.Armor, 80)
            ]);

        inventory.AddItem(legs);
        inventory.AddItem(helmet);

        //assert
        inventory.TotalArmor.Should().Be(100);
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
}
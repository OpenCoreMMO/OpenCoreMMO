using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Players;

public class PlayerEquipmentSpeedTests
{
    // what a level 10 player walks at without any item or condition
    private const int BaseSpeed = 238;

    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(-12)]
    [InlineData(40)]
    public void Player_changes_speed_when_putting_on_an_item_with_speed(int itemSpeed)
    {
        //arrange
        var player = PlayerTestDataBuilder.Build(speed: 0);
        var boots = CreateBoots(itemSpeed);

        //act
        player.Inventory.AddItem(boots);

        //assert
        player.Speed.Should().Be((ushort)(BaseSpeed + itemSpeed));
    }

    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(-12)]
    [InlineData(40)]
    public void Player_gets_the_previous_speed_back_when_taking_off_an_item_with_speed(int itemSpeed)
    {
        //arrange
        var player = PlayerTestDataBuilder.Build(speed: 0);
        var boots = CreateBoots(itemSpeed);
        player.Inventory.AddItem(boots);

        //act
        player.Inventory.RemoveItem(boots, 1, (byte)Slot.Feet, out _);

        //assert
        player.Speed.Should().Be(BaseSpeed);
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(-12)]
    [InlineData(40)]
    public void Player_keeps_the_speed_of_a_worn_item_when_advancing_a_level(int itemSpeed)
    {
        //arrange
        var player = PlayerTestDataBuilder.Build(speed: 0);
        player.Inventory.AddItem(CreateBoots(itemSpeed));

        //act
        player.GainExperience(20_000);

        //assert
        player.Level.Should().BeGreaterThan(10);
        player.Speed.Should().Be((ushort)(player.RawSpeed + itemSpeed));
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(-12)]
    [InlineData(40)]
    public void Player_keeps_the_speed_of_a_worn_item_when_losing_a_level(int itemSpeed)
    {
        //arrange
        const int experienceOfLevel10 = 9300;
        var player = PlayerTestDataBuilder.Build(speed: 0, experience: experienceOfLevel10);
        player.Inventory.AddItem(CreateBoots(itemSpeed));

        //act
        player.Skills[SkillType.Level].DecreaseLevel(lostExperience: 100);

        //assert
        player.Level.Should().Be(9);
        player.Speed.Should().Be((ushort)(player.RawSpeed + itemSpeed));
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_can_wear_an_item_with_more_speed_than_a_skill_bonus_holds()
    {
        //arrange
        var player = PlayerTestDataBuilder.Build(speed: 0);
        var helmet = ItemTestDataBuilder.CreateDefenseEquipmentItem(12541, "head",
            itemTypeAttributes: [(ItemTypeAttribute.Speed, "600")]);

        //act
        player.Inventory.AddItem(helmet);

        //assert
        player.Speed.Should().Be(BaseSpeed + 600);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_gets_no_skill_bonus_for_the_speed_of_an_item()
    {
        //arrange
        var player = PlayerTestDataBuilder.Build(speed: 0);

        //act
        player.Inventory.AddItem(CreateBoots(-12));

        //assert
        player.Skills.Should().NotContainKey(SkillType.Speed);
    }

    // item data holds its values as text
    private static IItem CreateBoots(int speed)
    {
        return ItemTestDataBuilder.CreateDefenseEquipmentItem(7457, "feet",
            itemTypeAttributes: [(ItemTypeAttribute.Speed, speed.ToString())]);
    }
}

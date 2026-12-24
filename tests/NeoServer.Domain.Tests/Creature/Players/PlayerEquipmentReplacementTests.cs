using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Conditions.Enums;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Items.Services;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.Tests.Helpers.Services;
using DomainPlayer = NeoServer.Domain.Creatures.Player.Player;

namespace NeoServer.Domain.Tests.Creature.Players;

public class PlayerEquipmentReplacementTests
{
    // what a level 10 player walks at without any item or condition
    private const int BaseSpeed = 238;

    [Fact]
    [ThreadBlocking]
    [Trait("Category", "HappyPath")]
    public void Player_loses_the_bonuses_of_a_worn_item_when_it_decays()
    {
        //arrange
        var player = BuildPlayer();
        var itemTypeStore = ItemTestDataBuilder.GetItemTypeStore();
        CreateEquipment(2, itemTypeStore);
        var shield = CreateEquipment(1, itemTypeStore,
            (ItemTypeAttribute.Duration, 1),
            (ItemTypeAttribute.ExpireTarget, 2),
            (ItemTypeAttribute.Speed, 20),
            (ItemTypeAttribute.SkillShield, 3),
            (ItemTypeAttribute.HealthGain, 1),
            (ItemTypeAttribute.HealTicks, 3000));
        player.Inventory.AddItem(shield, Slot.Ring);

        //act
        Decay(shield, itemTypeStore);

        //assert
        player.Inventory[Slot.Ring].ServerId.Should().Be(2);
        player.Speed.Should().Be(BaseSpeed);
        player.GetSkillBonus(SkillType.Shielding).Should().Be(0);
        ((DomainPlayer)player).RegenerationBonusList.Should().BeEmpty();
    }

    [Fact]
    [ThreadBlocking]
    [Trait("Category", "EdgeCase")]
    public void Player_gets_only_the_new_bonuses_when_a_worn_item_decays_into_another_with_bonuses()
    {
        //arrange
        var player = BuildPlayer();
        var itemTypeStore = ItemTestDataBuilder.GetItemTypeStore();
        CreateEquipment(2, itemTypeStore,
            (ItemTypeAttribute.Speed, 5),
            (ItemTypeAttribute.SkillShield, 1));
        var shield = CreateEquipment(1, itemTypeStore,
            (ItemTypeAttribute.Duration, 1),
            (ItemTypeAttribute.ExpireTarget, 2),
            (ItemTypeAttribute.Speed, 20),
            (ItemTypeAttribute.SkillShield, 3));
        player.Inventory.AddItem(shield, Slot.Ring);

        //act
        Decay(shield, itemTypeStore);

        //assert
        player.Speed.Should().Be(BaseSpeed + 5);
        player.GetSkillBonus(SkillType.Shielding).Should().Be(1);

        //act
        player.Inventory.RemoveItem(Slot.Ring, 1);

        //assert
        player.Speed.Should().Be(BaseSpeed);
        player.GetSkillBonus(SkillType.Shielding).Should().Be(0);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_loses_the_bonuses_of_a_worn_item_when_it_changes_into_another()
    {
        //arrange
        var player = BuildPlayer();
        var itemTypeStore = ItemTestDataBuilder.GetItemTypeStore();
        CreateEquipment(2, itemTypeStore);
        var ring = CreateEquipment(1, itemTypeStore,
            (ItemTypeAttribute.ManaShield, 1),
            (ItemTypeAttribute.Invisible, true),
            (ItemTypeAttribute.SuppressDrunk, true),
            (ItemTypeAttribute.ManaGain, 4),
            (ItemTypeAttribute.ManaTicks, 3000));
        player.Inventory.AddItem(ring, Slot.Ring);

        //act
        ItemTransformServiceTestBuilder.Build(null, itemTypeStore).Transform(ring, 2);

        //assert
        player.IsManaShieldEnabled.Should().BeFalse();
        player.IsInvisible.Should().BeFalse();
        player.GetConditionSuppressionCount(ConditionType.Drunk).Should().Be(0);
        ((DomainPlayer)player).RegenerationBonusList.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_gets_the_protection_of_the_item_a_worn_item_changes_into()
    {
        //arrange
        var player = BuildPlayer();
        var itemTypeStore = ItemTestDataBuilder.GetItemTypeStore();
        CreateEquipment(2, itemTypeStore, (ItemTypeAttribute.AbsorbPercentDrown, 100));
        var helmet = CreateEquipment(1, itemTypeStore);
        player.Inventory.AddItem(helmet, Slot.Ring);
        var damage = new CombatDamage(100, DamageType.Drown);

        //act
        ItemTransformServiceTestBuilder.Build(null, itemTypeStore).Transform(helmet, 2);

        //assert
        player.Inventory.Protect(damage);
        damage.Damage.Should().Be(0);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Player_does_not_stack_the_bonuses_of_a_worn_item_that_changes_into_itself()
    {
        //arrange
        var player = BuildPlayer();
        var itemTypeStore = ItemTestDataBuilder.GetItemTypeStore();
        var ring = CreateEquipment(1, itemTypeStore,
            (ItemTypeAttribute.Speed, 20),
            (ItemTypeAttribute.SkillShield, 3));
        player.Inventory.AddItem(ring, Slot.Ring);

        //act
        ItemTransformServiceTestBuilder.Build(null, itemTypeStore).Transform(ring, 1);

        //assert
        player.Speed.Should().Be(BaseSpeed + 20);
        player.GetSkillBonus(SkillType.Shielding).Should().Be(3);
    }

    private static IPlayer BuildPlayer()
    {
        return PlayerTestDataBuilder.Build(speed: 0, skills: PlayerTestDataBuilder.GenerateSkills(10));
    }

    private static IItem CreateEquipment(ushort id, IItemTypeStore itemTypeStore,
        params (ItemTypeAttribute, IConvertible)[] attributes)
    {
        var item = ItemTestDataBuilder.CreateDefenseEquipmentItem(id, "ring", charges: 0,
            itemTypeAttributes: attributes, itemTypeFinder: itemTypeStore.Get);
        ItemTestDataBuilder.AddItemTypeStore(itemTypeStore, item.Metadata);
        return item;
    }

    // waits out the one second duration of the item and decays it
    private static void Decay(IItem item, IItemTypeStore itemTypeStore)
    {
        Thread.Sleep(1100);
        new DecayService(ItemTransformServiceTestBuilder.Build(null, itemTypeStore)).Decay(item);
    }
}

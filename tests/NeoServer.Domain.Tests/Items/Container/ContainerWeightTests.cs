using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Tests.Helpers;

namespace NeoServer.Domain.Tests.Items.Container;

public class ContainerWeightTests
{
    [Fact]
    public void Container_weight_increases_when_items_are_added_to_it()
    {
        //arrange
        var backpack = ItemTestDataBuilder.CreateBackpack(weight: 18);

        var weapon = ItemTestDataBuilder.CreateWeaponItem(2, weight: 40);
        var fiveArrows = ItemTestDataBuilder.CreateCumulativeItem(3, 5, weight: 0.70f);
        var twoArrows = ItemTestDataBuilder.CreateCumulativeItem(3, 2, weight: 0.70f);

        //assert
        backpack.Weight.Should().Be(18);

        //act
        backpack.AddItem(weapon);

        //assert
        backpack.Weight.Should().Be(58);

        //act
        backpack.AddItem(fiveArrows);

        //assert
        backpack.Weight.Should().Be(61.5f);

        //act
        backpack.AddItem(twoArrows);

        //assert
        backpack.Weight.Should().Be(62.9f);
    }

    [Fact]
    public void Container_weight_decreases_when_items_are_removed_from_it()
    {
        //arrange

        var weapon = ItemTestDataBuilder.CreateWeaponItem(2, weight: 40);
        var twoArrows = ItemTestDataBuilder.CreateCumulativeItem(3, 2, weight: 0.70f);
        var twoMeat = ItemTestDataBuilder.CreateFood(4, 2);

        var backpack = ItemTestDataBuilder.CreateContainer(weight: 8, children: new List<IItem>
        {
            twoArrows, weapon, twoMeat
        });

        //assert
        backpack.Weight.Should().Be(75.40f);

        //act
        backpack.RemoveItem(weapon, 1);

        //assert
        backpack.Weight.Should().Be(35.4f);

        //act
        backpack.RemoveItem(twoArrows, 1);

        //assert
        backpack.Weight.Should().Be(34.7f);

        //act
        backpack.RemoveItem(twoArrows, 1);

        //assert
        backpack.Weight.Should().Be(34f);

        //act
        twoMeat.Reduce();

        //assert
        backpack.Weight.Should().Be(21f);

        //act
        twoMeat.Reduce();

        //assert
        backpack.Weight.Should().Be(8f);
    }

    [Fact]
    public void Container_weight_follows_the_difference_when_an_item_in_it_turns_into_a_lighter_item()
    {
        //arrange
        var backpack = ItemTestDataBuilder.CreateBackpack(weight: 18);
        var weapon = ItemTestDataBuilder.CreateWeaponItem(2, weight: 40);
        var lighterWeaponType = ItemTestDataBuilder.CreateWeaponItem(3, weight: 10).Metadata;

        backpack.AddItem(weapon);

        //act
        backpack.UpdateItem(weapon, lighterWeaponType);

        //assert
        backpack.Weight.Should().Be(28);
    }

    [Fact]
    public void Container_weight_follows_the_difference_when_an_item_in_it_turns_into_a_heavier_item()
    {
        //arrange
        var backpack = ItemTestDataBuilder.CreateBackpack(weight: 18);
        var weapon = ItemTestDataBuilder.CreateWeaponItem(2, weight: 40);
        var heavierWeaponType = ItemTestDataBuilder.CreateWeaponItem(3, weight: 60).Metadata;

        backpack.AddItem(weapon);

        //act
        backpack.UpdateItem(weapon, heavierWeaponType);

        //assert
        backpack.Weight.Should().Be(78);
    }

    [Fact]
    public void Weight_of_the_outer_container_follows_the_difference_when_an_item_in_an_inner_container_changes()
    {
        //arrange
        var outerBackpack = ItemTestDataBuilder.CreateBackpack(id: 4, weight: 20);
        var innerBackpack = ItemTestDataBuilder.CreateBackpack(id: 5, weight: 20);
        var weapon = ItemTestDataBuilder.CreateWeaponItem(2, weight: 40);
        var lighterWeaponType = ItemTestDataBuilder.CreateWeaponItem(3, weight: 10).Metadata;

        outerBackpack.AddItem(innerBackpack);
        innerBackpack.AddItem(weapon);

        //act
        innerBackpack.UpdateItem(weapon, lighterWeaponType);

        //assert
        innerBackpack.Weight.Should().Be(30);
        outerBackpack.Weight.Should().Be(50);
    }

    [Fact]
    public void Container_weight_follows_the_replacement_when_an_item_in_it_is_replaced()
    {
        //arrange
        var backpack = ItemTestDataBuilder.CreateBackpack(weight: 18);
        var weapon = ItemTestDataBuilder.CreateWeaponItem(2, weight: 40);
        var lighterReplacement = ItemTestDataBuilder.CreateWeaponItem(3, weight: 10);

        backpack.AddItem(weapon);

        //act
        backpack.ReplaceItem(weapon, lighterReplacement);

        //assert
        backpack.Weight.Should().Be(28);
    }

    [Fact]
    public void Container_weight_drops_by_the_content_of_a_container_that_is_replaced()
    {
        //arrange
        var backpack = ItemTestDataBuilder.CreateBackpack(weight: 20);
        var bag = ItemTestDataBuilder.CreateContainer(weight: 8, id: 200);
        var replacementBag = ItemTestDataBuilder.CreateContainer(weight: 10, id: 201);
        var weapon = ItemTestDataBuilder.CreateWeaponItem(2, weight: 40);

        bag.AddItem(weapon);
        backpack.AddItem(bag);

        //assert
        backpack.Weight.Should().Be(68);

        //act
        backpack.ReplaceItem(bag, replacementBag);

        //assert
        backpack.Weight.Should().Be(30);
    }

    [Fact]
    public void Weight_of_a_container_follows_its_type_when_the_type_changes()
    {
        //arrange
        var bag = ItemTestDataBuilder.CreateContainer(weight: 8, id: 200);
        var lighterBagType = ItemTestDataBuilder.CreateContainer(weight: 3, id: 201).Metadata;
        var weapon = ItemTestDataBuilder.CreateWeaponItem(2, weight: 40);

        bag.AddItem(weapon);

        //act
        bag.UpdateMetadata(lighterBagType);

        //assert
        bag.Weight.Should().Be(43);
    }

    [Fact]
    public void Weight_of_the_container_follows_the_difference_when_a_container_in_it_turns_into_a_lighter_container()
    {
        //arrange
        var backpack = ItemTestDataBuilder.CreateBackpack(weight: 20);
        var bag = ItemTestDataBuilder.CreateContainer(weight: 8, id: 200);
        var lighterBagType = ItemTestDataBuilder.CreateContainer(weight: 3, id: 201).Metadata;
        var weapon = ItemTestDataBuilder.CreateWeaponItem(2, weight: 40);

        bag.AddItem(weapon);
        backpack.AddItem(bag);

        //act
        backpack.UpdateItem(bag, lighterBagType);

        //assert
        bag.Weight.Should().Be(43);
        backpack.Weight.Should().Be(63);
    }

    [Fact]
    public void Weight_of_the_container_follows_the_difference_when_a_container_in_it_turns_into_a_heavier_container()
    {
        //arrange
        var backpack = ItemTestDataBuilder.CreateBackpack(weight: 20);
        var bag = ItemTestDataBuilder.CreateContainer(weight: 8, id: 200);
        var heavierBagType = ItemTestDataBuilder.CreateContainer(weight: 12, id: 201).Metadata;
        var weapon = ItemTestDataBuilder.CreateWeaponItem(2, weight: 40);

        bag.AddItem(weapon);
        backpack.AddItem(bag);

        //act
        backpack.UpdateItem(bag, heavierBagType);

        //assert
        bag.Weight.Should().Be(52);
        backpack.Weight.Should().Be(72);
    }

    [Fact]
    public void Weight_of_every_container_above_follows_the_difference_when_a_container_turns_into_a_lighter_container()
    {
        //arrange
        var outerBackpack = ItemTestDataBuilder.CreateBackpack(id: 4, weight: 20);
        var innerBackpack = ItemTestDataBuilder.CreateBackpack(id: 5, weight: 20);
        var bag = ItemTestDataBuilder.CreateContainer(weight: 8, id: 200);
        var lighterBagType = ItemTestDataBuilder.CreateContainer(weight: 3, id: 201).Metadata;

        outerBackpack.AddItem(innerBackpack);
        innerBackpack.AddItem(bag);

        //act
        innerBackpack.UpdateItem(bag, lighterBagType);

        //assert
        innerBackpack.Weight.Should().Be(23);
        outerBackpack.Weight.Should().Be(43);
    }
}
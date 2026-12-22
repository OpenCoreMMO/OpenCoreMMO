using NeoServer.Domain.Common.Location;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Items;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.World.Models.Tiles;

namespace NeoServer.Domain.Tests.World;

public class TileFlagsTests
{
    [Fact]
    [Trait("Category", "Tile")]
    public void Tile_stops_blocking_when_an_unpassable_item_turns_into_a_passable_one()
    {
        // arrange
        var tile = CreateTile();
        var barrel = ItemTestDataBuilder.CreateUnpassableItem(101);
        tile.AddItem(barrel);

        // act
        tile.UpdateItemType(barrel, CreateItemType(102));

        // assert
        tile.HasFlag(TileFlags.Unpassable).Should().BeFalse();
        tile.HasFlag(TileFlags.NoFieldBlockPath).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Tile")]
    public void Tile_keeps_blocking_when_an_item_on_top_of_an_unpassable_one_is_transformed()
    {
        // arrange
        var tile = CreateTile();
        tile.AddItem(ItemTestDataBuilder.CreateUnpassableItem(101));
        var lever = ItemTestDataBuilder.CreateRegularItem(102);
        tile.AddItem(lever);

        // act
        tile.UpdateItemType(lever, CreateItemType(103));

        // assert
        tile.HasFlag(TileFlags.Unpassable).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "Tile")]
    public void Tile_stops_blocking_when_an_unpassable_item_is_replaced_by_a_passable_one()
    {
        // arrange
        var tile = CreateTile();
        var barrel = ItemTestDataBuilder.CreateUnpassableItem(101);
        tile.AddItem(barrel);

        // act
        tile.ReplaceItem(barrel, ItemTestDataBuilder.CreateRegularItem(102));

        // assert
        tile.HasFlag(TileFlags.Unpassable).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Tile")]
    public void Tile_keeps_blocking_when_the_ground_under_an_unpassable_item_is_replaced()
    {
        // arrange
        var tile = CreateTile();
        tile.AddItem(ItemTestDataBuilder.CreateUnpassableItem(101));

        // act
        tile.ReplaceItem(tile.Ground, MapTestDataBuilder.CreateGround(tile.Location, 103));

        // assert
        tile.HasFlag(TileFlags.Unpassable).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "Tile")]
    public void Tile_describes_the_new_item_after_it_is_transformed()
    {
        // arrange
        var player = PlayerTestDataBuilder.Build();
        var tile = CreateTile();
        var lever = ItemTestDataBuilder.CreateRegularItem(101);
        tile.AddItem(lever);
        tile.GetRaw(player);

        // act
        tile.UpdateItemType(lever, CreateItemType(102));

        // assert
        byte[] expected = [..BitConverter.GetBytes((ushort)100), ..BitConverter.GetBytes((ushort)102)];
        tile.GetRaw(player).Should().Equal(expected);
    }

    private static DynamicTile CreateTile()
    {
        var ground = MapTestDataBuilder.CreateGround(new Location(100, 100, 7), 100);

        return new DynamicTile(new Coordinate(100, 100, 7), TileFlag.None, ground, [], []);
    }

    private static ItemType CreateItemType(ushort id)
    {
        var itemType = new ItemType();
        itemType.SetId(id);
        itemType.SetClientId(id);
        itemType.SetName("item");

        return itemType;
    }
}

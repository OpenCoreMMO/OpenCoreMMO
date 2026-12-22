using LuaNET;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Location;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.World.Models.Tiles;
using NeoServer.Scripts.LuaJIT;
using NeoServer.Scripts.LuaJIT.Functions;

namespace NeoServer.Domain.Tests.Items;

public class ItemMoveToScriptTests
{
    [ThreadBlocking]
    [Fact]
    [Trait("Category", "Integration")]
    public void Script_moves_an_item_out_of_a_container_onto_the_floor()
    {
        // arrange
        var apple = ItemTestDataBuilder.CreateMoveableItem(101);
        var (tile, box) = CreateTileWithContainerHolding(apple);

        // act
        MoveOntoTheFloor(apple, tile);

        // assert
        tile.DownItems.Should().Contain(apple);
        box.Items.Should().NotContain(apple);
    }

    [ThreadBlocking]
    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Script_keeps_the_whole_stack_when_moving_it_out_of_a_container()
    {
        // arrange
        var coins = ItemTestDataBuilder.CreateCumulativeItem(102, amount: 40);
        var (tile, box) = CreateTileWithContainerHolding(coins);

        // act
        MoveOntoTheFloor(coins, tile);

        // assert
        tile.DownItems.Should().Contain(coins);
        coins.Amount.Should().Be(40);
        box.Items.Should().BeEmpty();
    }

    private static (DynamicTile Tile, IContainer Container) CreateTileWithContainerHolding(IItem item)
    {
        var ground = MapTestDataBuilder.CreateGround(new Location(100, 100, 7), 100);
        var tile = new DynamicTile(new Coordinate(100, 100, 7), TileFlag.None, ground, [], []);
        var container = ItemTestDataBuilder.CreateContainer();
        tile.AddItem(container);
        container.AddItem(item);
        return (tile, container);
    }

    private static void MoveOntoTheFloor(IItem item, DynamicTile tile)
    {
        var luaState = Lua.NewState();
        Lua.OpenLibs(luaState);
        new ItemFunctions(null, null, MapTestDataBuilder.Build(tile), null).Init(luaState);
        LuaScriptInterface.PushThing(luaState, item);
        Lua.SetGlobal(luaState, "item");

        Lua.LoadString(luaState, "item:moveTo({ x = 100, y = 100, z = 7 })").Should().Be(0);
        Lua.PCall(luaState, 0, 0, 0).Should().Be(0);
    }
}

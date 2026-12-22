using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Contracts.Services;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Contracts.World.Tiles;
using NeoServer.Domain.Common.Location;
using NeoServer.Domain.Common.Results;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Items.Items.Containers.Container;
using NeoServer.Domain.Items.Services.ItemTransform.Operations;

namespace NeoServer.Domain.Items.Services.ItemTransform;

public class ItemTransformService(
    IItemFactory itemFactory,
    IMap map,
    IItemTypeStore itemTypeStore,
    IStaticToDynamicTileService staticToDynamicTileService,
    ReplaceGroundOperation replaceGroundOperation)
    : IItemTransformService
{
    private const byte MaxStackAmount = 100;

    public Result<IItem> Transform(IPlayer by, IItem fromItem, ushort toItem)
    {
        itemTypeStore.TryGetValue(toItem, out var toItemType);

        Result<IItem> result;

        switch (fromItem.Location.Type)
        {
            case LocationType.Container:
                result = ReplaceItemOnContainerOperation.Execute(by, itemFactory, fromItem, toItemType);
                if (!result.IsNotApplicable) return result;
                break;
            case LocationType.Slot:
                result = ReplaceItemOnInventoryOperation.Execute(itemFactory, fromItem, toItemType);
                if (!result.IsNotApplicable) return result;
                break;
            case LocationType.Ground:
                result =
                    ReplaceItemFromGroundOperation.Execute(map, staticToDynamicTileService, itemFactory, fromItem,
                        toItemType);
                if (!result.IsNotApplicable) return result;

                var createdItem = itemFactory.Create(toItem, fromItem.Location, null);
                result = replaceGroundOperation.Execute(fromItem, createdItem);
                if (!result.IsNotApplicable) return result;
                break;
        }

        return Result<IItem>.Ok(null);
    }

    public Result<IItem> Transform(IItem fromItem, ushort toItem)
    {
        return Transform(null, fromItem, toItem);
    }

    public void ChangeAmount(ICumulative item, int amount)
    {
        var newAmount = (byte)Math.Clamp(amount, 0, MaxStackAmount);

        if (newAmount > item.Amount)
        {
            IncreaseAmount(item, newAmount);
            return;
        }

        // reducing updates the item wherever it is, and removes it when nothing is left
        item.Reduce((byte)(item.Amount - newAmount));
    }

    private void IncreaseAmount(ICumulative item, byte amount)
    {
        switch (item.Location.Type)
        {
            case LocationType.Container when item.Parent is Container container:
                container.IncreaseAmount(item, amount);
                return;
            case LocationType.Slot when item.Owner is IPlayer { Inventory: Inventory inventory }:
                inventory.IncreaseAmount(item, amount);
                return;
        }

        item.SetAmount(amount);

        // a tile sends an item again only when told the item changed
        if (map[item.Location] is IDynamicTile tile)
        {
            tile.UpdateItemType(item, item.Metadata);
        }
    }
}
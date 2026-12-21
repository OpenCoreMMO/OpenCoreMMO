using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Location;
using NeoServer.Domain.Common.Results;

namespace NeoServer.Domain.Items.Services.ItemTransform.Operations;

internal static class ReplaceItemOnContainerOperation
{
    public static Result<IItem> Execute(IPlayer by, IItemFactory itemFactory, IItem fromItem, IItemType toItemType)
    {
        if (fromItem.Location.Type != LocationType.Container) return Result<IItem>.NotApplicable;

        var container = FindContainer(by, fromItem);

        if (container is null) return Result<IItem>.NotApplicable;

        var updated = container.UpdateItem(fromItem, toItemType);
        if (updated) return Result<IItem>.Ok(fromItem);

        if (toItemType is null)
        {
            container.RemoveItem(fromItem, fromItem.Amount);
            fromItem.MarkAsDeleted();
            return Result<IItem>.Ok(null);
        }

        var createdItem = itemFactory.Create(toItemType, fromItem.Location);

        if (createdItem is null)
        {
            container.RemoveItem(fromItem, fromItem.Amount);
            return Result<IItem>.Ok(null);
        }

        // The new item takes the slot of the old one, so it does not need any free room in the container.
        return container.ReplaceItem(fromItem, createdItem)
            ? Result<IItem>.Ok(createdItem)
            : Result<IItem>.NotApplicable;
    }

    /// <summary>
    ///     Finds the container that holds the item. The container the item reports as its parent is the first choice
    ///     because it needs no player: an item whose decay timer ran out is replaced without anyone taking part in it,
    ///     and the players that have the container open are told about the change by the container itself.
    /// </summary>
    private static IContainer FindContainer(IPlayer by, IItem fromItem)
    {
        // The parent can be left over from a container the item was moved out of, so it must still hold the item.
        if (fromItem.Parent is IContainer parent && parent.Items.Contains(fromItem)) return parent;

        var openContainer = by?.Containers[fromItem.Location.ContainerId];

        if (openContainer is not null && openContainer.Items.Contains(fromItem)) return openContainer;

        if (!fromItem.CanBeMoved) return null;

        return fromItem.Owner is IContainer owner && owner.Items.Contains(fromItem) ? owner : null;
    }
}

using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Results;

namespace NeoServer.Domain.Items.Services.ItemTransform.Operations;

internal static class ReplaceItemOnInventoryOperation
{
    public static Result<IItem> Execute(IItemFactory itemFactory, IItem fromItem, IItemType toItemType)
    {
        if (fromItem.Owner is not IPlayer player) return Result<IItem>.NotApplicable;

        // An item that left the inventory can still point at its old slot, where another item may be by now.
        var slot = fromItem.Location.Slot;
        if (player.Inventory[slot] != fromItem) return Result<IItem>.Fail(InvalidOperation.Impossible);

        var updated = player.Inventory.UpdateItem(fromItem, toItemType);
        if (updated) return Result<IItem>.Ok(fromItem);

        var result = player.Inventory.RemoveItem(slot, fromItem.Amount);
        if (result.Failed) return Result<IItem>.Fail(result.Error);

        if (toItemType is null) return Result<IItem>.Ok(null);

        var createdItem = itemFactory.Create(toItemType, fromItem.Location);

        if (createdItem is null) return Result<IItem>.Ok(null);

        var addItemResult = player.Inventory.AddItem(createdItem, slot);

        return addItemResult.Succeeded ? Result<IItem>.Ok(createdItem) : Result<IItem>.Fail(addItemResult.Error);
    }
}
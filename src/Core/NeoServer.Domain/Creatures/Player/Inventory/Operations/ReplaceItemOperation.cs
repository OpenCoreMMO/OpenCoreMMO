using NeoServer.Domain.Common.Contracts.Items;

namespace NeoServer.Domain.Creatures.Player.Inventory.Operations;

public static class ReplaceItemOperation
{
    public static bool Replace(Inventory inventory, IItem fromItem, IItemType toItemType)
    {
        if (toItemType is null) return false;
        if (fromItem.Metadata.Group != toItemType.Group) return false;

        var dressable = fromItem as IDressable;

        // the bonuses of a worn item are read from its type, so they are taken off while it still has the old one
        dressable?.UndressFrom(inventory.Owner);
        fromItem.UpdateMetadata(toItemType);
        dressable?.DressedIn(inventory.Owner);
        return true;
    }
}
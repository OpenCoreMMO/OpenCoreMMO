using NeoServer.Domain.Common.Contracts.Items;

namespace NeoServer.Domain.Creatures.Player.Inventory.Operations;

public static class ReplaceItemOperation
{
    public static bool Replace(Inventory inventory, IItem fromItem, IItemType toItemType)
    {
        if (toItemType is null) return false;
        if (fromItem.Metadata.Group != toItemType.Group) return false;

        // What the item grants as its old type is taken back while it still has that type.
        if (fromItem is IEquipment equipment)
        {
            equipment.RemoveSkillBonus(inventory.Owner);
            inventory.Owner.OnUnequippedItem(fromItem);
        }

        fromItem.UpdateMetadata(toItemType);
        if (fromItem is IDressable dressable) dressable.DressedIn(inventory.Owner);
        return true;
    }
}
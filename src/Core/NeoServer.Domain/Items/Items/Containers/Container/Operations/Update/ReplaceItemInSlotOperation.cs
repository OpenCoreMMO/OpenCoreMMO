using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;

namespace NeoServer.Domain.Items.Items.Containers.Container.Operations.Update;

/// <summary>
///     Puts an item in the slot another item of the same container is in. The slot, the number of used slots and the
///     order of the other items stay the same, and the players that have the container open are told that the slot was
///     updated, instead of an item being removed and another one added at the front.
/// </summary>
internal static class ReplaceItemInSlotOperation
{
    public static bool Replace(Container container, IItem item, IItem replacement)
    {
        if (item is null || replacement is null || ReferenceEquals(item, replacement)) return false;

        var slotIndex = container.Items.IndexOf(item);
        if (slotIndex < 0) return false;

        var weightChange = replacement.Weight - item.Weight;

        container.Items[slotIndex] = replacement;

        LeaveContainer(container, item);
        EnterContainer(container, replacement);

        ItemsLocationOperation.Update(container);

        item.OnItemRemoved(container.Owner);

        // Another item took its place, so it is gone for good, and so is everything that was inside it.
        item.MarkAsDeleted();

        if (weightChange != 0)
        {
            container.OnChildWeightUpdated(weightChange);
        }

        container.InvokeItemUpdatedEvent((byte)slotIndex, 0);

        return true;
    }

    private static void LeaveContainer(Container container, IItem item)
    {
        if (item is IContainer innerContainer)
        {
            innerContainer.SetParent(null);
        }

        if (item is ICumulative cumulative)
        {
            cumulative.OnReduced -= container.OnItemReduced;
        }
    }

    private static void EnterContainer(Container container, IItem item)
    {
        item.SetParent(container);

        if (item.CanBeMoved)
        {
            item.SetOwner(container.RootParent);
        }

        if (item is ICumulative cumulative)
        {
            cumulative.OnReduced += container.OnItemReduced;
        }
    }
}

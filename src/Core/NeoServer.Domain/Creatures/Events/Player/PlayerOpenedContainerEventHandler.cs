using NeoServer.Domain.Common.Contracts;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Creatures.Monster.Loot;

namespace NeoServer.Domain.Creatures.Events.Player;

public class PlayerOpenedContainerEventHandler(IItemFactory itemFactory) : IGameEventHandler
{
    public void Execute(IPlayer player, byte containerId, IContainer container)
    {
        if (container is not ILootContainer lootContainer || lootContainer.Loot is null) return;
        if (lootContainer.LootCreated) return;

        CreateLoot(lootContainer);
        lootContainer.MarkAsLootCreated();
    }

    private void CreateLoot(ILootContainer lootContainer)
    {
        CreateLootItems(lootContainer.Loot.Items, lootContainer);
    }

    private void CreateLootItems(LootItem[] items, IContainer container)
    {
        foreach (var item in items)
        {
            var remainingAmount = (int)item.Amount;

            do
            {
                var itemToDrop = itemFactory.Create(item.ItemType.ServerId, container.Location, null);
                if (itemToDrop is null)
                {
                    break;
                }

                remainingAmount -= FillStack(itemToDrop, remainingAmount);

                if (itemToDrop is IContainer && item.Items?.Length == 0)
                {
                    continue;
                }

                if (itemToDrop is IContainer childContainer && item.Items?.Length > 0)
                {
                    CreateLootItems(item.Items, childContainer);
                }

                container?.AddItem(itemToDrop);
            } while (remainingAmount > 0);
        }
    }

    /// <summary>
    ///     Puts as much of the amount as one stack holds on the item and returns how much of it was used
    /// </summary>
    private static int FillStack(IItem item, int amount)
    {
        if (item is not ICumulative cumulative) return amount;

        var stackSize = (byte)Math.Clamp(amount, 1, 100);
        cumulative.SetAmount(stackSize);

        return stackSize;
    }
}
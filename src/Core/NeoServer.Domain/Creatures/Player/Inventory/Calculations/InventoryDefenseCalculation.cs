using NeoServer.Domain.Common.Contracts.Items.Types.Body;
using NeoServer.Domain.Items.Items;

namespace NeoServer.Domain.Creatures.Player.Inventory.Calculations;

internal static class InventoryDefenseCalculation
{
    /// <summary>
    ///     The defense of what the hands hold. A shield counts its own defense plus the extra defense of the weapon
    ///     held with it, and a weapon held alone counts its own defense plus its extra defense.
    /// </summary>
    internal static ushort CalculateTotalDefense(this InventoryMap inventory)
    {
        var weapon = inventory.GetItem<IWeapon>(Slot.Left);
        var shield = inventory.GetItem<BodyDefenseEquipment>(Slot.Right);

        var defense = shield?.Defense ?? weapon?.Defense ?? 0;
        var extraDefense = weapon?.ExtraDefense ?? 0;

        return (ushort)Math.Clamp(defense + extraDefense, 0, ushort.MaxValue);
    }

    internal static ushort CalculateTotalArmor(this InventoryMap inventoryMap)
    {
        ushort totalArmor = 0;

        byte GetDefenseValue(Slot slot)
        {
            return (byte)(inventoryMap.GetItem<BodyDefenseEquipment>(slot)?.Defense ?? default);
        }

        totalArmor += GetDefenseValue(Slot.Necklace);
        totalArmor += GetDefenseValue(Slot.Head);
        totalArmor += GetDefenseValue(Slot.Body);
        totalArmor += GetDefenseValue(Slot.Legs);
        totalArmor += GetDefenseValue(Slot.Feet);
        totalArmor += GetDefenseValue(Slot.Ring);

        return totalArmor;
    }
}
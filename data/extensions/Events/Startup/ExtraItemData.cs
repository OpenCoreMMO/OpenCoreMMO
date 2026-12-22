using System;
using System.Collections.Generic;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Item;
using NeoServer.Server.Common.Contracts;

namespace NeoServer.Extensions.Events.Startup;

/// <summary>
///     Sets the item values that the server uses and items.xml does not carry.
/// </summary>
public class ExtraItemData(IItemTypeStore itemTypeStore, IVocationStore vocationStore) : IStartup
{
    private const ushort SnakebiteRod = 2182;
    private const ushort WandOfVortex = 2190;
    private const ushort Spear = 2389;
    private const ushort AmazonArmor = 2500;
    private const ushort TerraAmulet = 7887;

    public void Run()
    {
        if (itemTypeStore.TryGetValue(WandOfVortex, out var wandOfVortex))
        {
            wandOfVortex.Attributes.SetAttribute(ItemTypeAttribute.ManaUse, 2);
        }

        SetMaxHitChance(WandOfVortex, 17);
        SetMaxHitChance(SnakebiteRod, 17);

        if (itemTypeStore.TryGetValue(Spear, out var spear))
        {
            spear.Attributes.SetCustomAttribute("breakChance", 3.7m);
        }

        if (itemTypeStore.TryGetValue(TerraAmulet, out var terraAmulet))
        {
            terraAmulet.Attributes.SetAttribute(ItemTypeAttribute.MinimumLevel, 60);
        }

        SetRequiredVocations(AmazonArmor, "paladin");
    }

    /// <summary>A magic weapon hits for up to this value and for no less than half of it.</summary>
    private void SetMaxHitChance(ushort itemTypeId, byte maxHitChance)
    {
        if (!itemTypeStore.TryGetValue(itemTypeId, out var itemType)) return;

        itemType.Attributes.SetAttribute(ItemTypeAttribute.MaxHitChance, maxHitChance);
    }

    private void SetRequiredVocations(ushort itemTypeId, params string[] vocationNames)
    {
        if (!itemTypeStore.TryGetValue(itemTypeId, out var itemType)) return;

        var vocationTypes = new List<byte>(vocationNames.Length);
        foreach (var vocationName in vocationNames)
        {
            foreach (var vocation in vocationStore.All)
            {
                if (!vocationName.Equals(vocation.Name, StringComparison.InvariantCultureIgnoreCase)) continue;

                vocationTypes.Add(vocation.VocationType);
                break;
            }
        }

        itemType.Attributes.SetAttribute(ItemTypeAttribute.VocationNames, vocationNames);
        itemType.Attributes.SetAttribute(ItemTypeAttribute.Vocation, vocationTypes.ToArray());
    }
}

using System;
using System.Collections.Generic;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Loaders.Items;
using NeoServer.Server.Common.Contracts;

namespace NeoServer.Extensions.Events.Startup;

/// <summary>
///     Adjusts the item types after items.json is read, so that the data file stays as it is. Values the server
///     needs that the file does not carry are added here, and values it cannot act on yet are removed.
/// </summary>
public class ExtraItemData(ItemTypeLoader itemTypeLoader) : IRunBeforeLoaders
{
    public void Run()
    {
        itemTypeLoader.OnItemTypesRead += AddExtraData;
    }

    private static void AddExtraData(IReadOnlyDictionary<ushort, IItemType> itemTypes)
    {
        // levers are switched by the Lever class
        Set(itemTypes, ItemTypeAttribute.Script, "Lever", 1945, 1946);

        // stepping on these takes the creature one floor down
        Set(itemTypes, ItemTypeAttribute.FloorChange, "down", 3678, 8567, 8599, 10035);

        // grass 293 hides a pitfall that nothing opens yet, so it stays normal grass instead of dropping creatures
        Remove(itemTypes, ItemTypeAttribute.FloorChange, 293);

        // buried coffin and pile of bones hold items
        Set(itemTypes, ItemTypeAttribute.Capacity, "8", 1415);
        Set(itemTypes, ItemTypeAttribute.Capacity, "10", 3103);

        // corpses
        Set(itemTypes, ItemTypeAttribute.CorpseType, "blood", 2868, 2873, 3103, 6324, 6325, 6326, 6327);

        // piles of bones can be carried
        Set(itemTypes, ItemTypeAttribute.Weight, 7f, 3102);
        Set(itemTypes, ItemTypeAttribute.Weight, 100f, 3103);

        // the pile of bones disappears, and crystal pedestals cycle through their colors
        SetDecay(itemTypes, 3103, "0", "600");
        SetDecay(itemTypes, 9976, "9977", "15");
        SetDecay(itemTypes, 9977, "9978", "10");
        SetDecay(itemTypes, 9978, "9979", "11");
        SetDecay(itemTypes, 9979, "9976", "9");

        // snakebite rod and wand of vortex: the highest damage per hit, and the mana the wand takes
        Set(itemTypes, ItemTypeAttribute.MaxHitChance, "17", 2182, 2190);
        Set(itemTypes, ItemTypeAttribute.ManaUse, "2", 2190);

        // terra amulet can only be worn from level 60
        Set(itemTypes, ItemTypeAttribute.MinimumLevel, "60", 7887);

        // amazon armor can only be worn by paladins (3), promoted or not (7)
        SetRequiredVocations(itemTypes, 2500, "paladin", new byte[] { 3, 7 });

        // attack runes that need a target, which decides the message shown when used on anything else
        Set(itemTypes, ItemTypeAttribute.NeedTarget, true, 2271, 2287, 2292, 2295, 2302, 2308);

        SetSpearBreakChance(itemTypes);
        SetPoisonFieldDamage(itemTypes);
        SetMissingNames(itemTypes);
    }

    // the ids decide who can wear it, the name is what players read when they look at it
    private static void SetRequiredVocations(IReadOnlyDictionary<ushort, IItemType> itemTypes, ushort id,
        string vocationName, byte[] vocationIds)
    {
        if (!itemTypes.TryGetValue(id, out var itemType)) return;

        itemType.Attributes.SetAttribute(ItemTypeAttribute.Vocation, values: vocationIds);
        itemType.Attributes.SetAttribute(ItemTypeAttribute.VocationNames, values: new[] { vocationName });
    }

    // a thrown weapon with no break chance breaks on every throw
    private static void SetSpearBreakChance(IReadOnlyDictionary<ushort, IItemType> itemTypes)
    {
        if (!itemTypes.TryGetValue(2389, out var spear)) return;

        spear.Attributes.SetCustomAttribute("breakChance", "3.7");
    }

    // items.json gives this field 100 damage in total, starting at 5. The server cannot spread a total over time
    // and would deal all of it at once, so the field keeps hitting for up to 5.
    private static void SetPoisonFieldDamage(IReadOnlyDictionary<ushort, IItemType> itemTypes)
    {
        if (!itemTypes.TryGetValue(1490, out var poisonField)) return;

        poisonField.Attributes.GetInnerAttributes(ItemTypeAttribute.Field)
            ?.SetAttribute(ItemTypeAttribute.Damage, values: new ushort[] { 5, 1 });
    }

    // items on the maps that items.json does not list
    private static void SetMissingNames(IReadOnlyDictionary<ushort, IItemType> itemTypes)
    {
        SetName(itemTypes, 4343, null, "sand");
        SetName(itemTypes, 4373, null, "sand");
        SetName(itemTypes, 7585, "a", "spider egg");
        SetName(itemTypes, 8134, null, "earth");
    }

    private static void SetName(IReadOnlyDictionary<ushort, IItemType> itemTypes, ushort id, string article,
        string name)
    {
        if (!itemTypes.TryGetValue(id, out var itemType)) return;

        itemType.SetName(name);
        itemType.SetArticle(article);
    }

    private static void SetDecay(IReadOnlyDictionary<ushort, IItemType> itemTypes, ushort id, string decaysTo,
        string seconds)
    {
        Set(itemTypes, ItemTypeAttribute.ExpireTarget, decaysTo, id);
        Set(itemTypes, ItemTypeAttribute.Duration, seconds, id);
    }

    private static void Remove(IReadOnlyDictionary<ushort, IItemType> itemTypes, ItemTypeAttribute attribute,
        ushort id)
    {
        if (!itemTypes.TryGetValue(id, out var itemType)) return;

        itemType.Attributes.RemoveAttribute(attribute);
    }

    private static void Set(IReadOnlyDictionary<ushort, IItemType> itemTypes, ItemTypeAttribute attribute,
        IConvertible value, params ushort[] ids)
    {
        foreach (var id in ids)
        {
            if (itemTypes.TryGetValue(id, out var itemType))
            {
                itemType.Attributes.SetAttribute(attribute, value);
            }
        }
    }
}
